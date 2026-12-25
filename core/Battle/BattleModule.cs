using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Map;
using Praedra.Core.Ships;
using Praedra.Core.SpaceBattle;

namespace Praedra.Core.Battle;

/// <summary>
/// Battle state kept in the game state (saved and hashed): the objects that took part in a battle in the Step of <see cref="FoughtDay"/>. The
/// OnContact answer is on each fleet (<see cref="Fleets.Fleet.OnContact"/>). rule: m4-battle-classic §1.3 (per fleet, Paul 2026-11-21);
/// m4-retreat-damage-repair §5 (no repair on a battle day).
/// </summary>
public sealed class BattleState
{
    /// <summary>The Step (K) whose battles fill <see cref="Fought"/>; -1 = none yet.</summary>
    public int FoughtDay { get; set; } = -1;
    /// <summary>Object ids (ships and squadrons) that took part in a battle in Step <see cref="FoughtDay"/>, ascending. Stale after that Step: the query checks the day.</summary>
    public List<int> Fought { get; set; } = new();

    internal void CopyFrom(BattleState o)
    {
        FoughtDay = o.FoughtDay; Fought = new List<int>(o.Fought);
    }
}

/// <summary>
/// The Classic space battle in the day Step: when both sides are present at a system, step 5 (after the fleet contacts, before bombardment 5.1 and
/// assault 5.2) resolves it in full with <see cref="ClassicBattle"/>, writes hull and counters back, removes the dead, and moves a retreating side
/// (retreat, stalemate, what persists). Holds settings only; state is <see cref="BattleState"/>. The only draw from the game generator is one
/// seed per battle, taken in system-name order; the battle runs on its own <see cref="GameRng"/>.
/// rule: m4-battle-classic (whole sheet); m4-retreat-damage-repair §1 to §4.
/// </summary>
public sealed class BattleModule
{
    private readonly Game _game;
    private readonly Galaxy _galaxy;
    private readonly FleetModule _fleets;
    private readonly EconomyModule _eco;

    private readonly NewBattleData? _newData;

    public BattleParams Params { get; private set; }

    /// <summary>
    /// Leadership of a fleet's Admiral (0 if none), wired by GameHost to the characters; 0 until then, so battle tests without characters do not change.
    /// rule: m4-battle-new §8 step 4 (Admiral boosts fighters, Paul 2026-11-27).
    /// </summary>
    public Func<Fleets.Fleet, int> AdmiralLeadership { get; set; } = _ => 0;

    /// <summary>Seconds a ship (object id) cannot jump at the start of a New battle at a system, because it is hunted there; the pursuit module sets it. rule: m7-pursuit §5.</summary>
    internal Func<int, string, int> HotSeconds { get; set; } = (_, _) => 0;
    /// <summary>Who fights a battle in free flight to its end: two computer admirals of the same grade. The simulator puts itself in between to look on. rule: m7-campaign-battles §Who computes</summary>
    public Func<CampaignFight, SpaceBattle.SpaceBattle> SpaceFighter { get; set; }
    /// <summary>This side holds the system and has a shipyard there; wired by GameHost to the repairs. rule: m7-campaign-battles §Where</summary>
    internal Func<string, Side, bool> HasShipyard { get; set; } = (_, _) => false;
    /// <summary>A battle is over, written back and told; the pursuit module listens. rule: m7-pursuit §1.</summary>
    internal event Action<StepContext, BattleAftermath>? Fought;

    private readonly Lazy<CampaignPlaces>? _space;

    private BattleModule(Game game, Galaxy galaxy, FleetModule fleets, EconomyModule eco, BattleParams p, NewBattleData? newData, Lazy<CampaignPlaces>? space)
    {
        _game = game; _galaxy = galaxy; _fleets = fleets; _eco = eco; Params = p; _newData = newData; _space = space;
        SpaceFighter = fight => fight.Fight(Params.SpaceGrade);
        if (Space) fleets.SquadronsLiftBlockade = false; // rule: m7-campaign-battles §What is a battle
    }

    /// <summary>Register the SetOnContact handler and the step 5 hook. Attach after <see cref="FleetModule.Attach"/> (its contact and blockade hook runs first in slot 5).</summary>
    public static BattleModule Attach(Game game, Galaxy galaxy, FleetModule fleets, EconomyModule eco, BattleParams? p = null, NewBattleData? newData = null,
        Lazy<CampaignPlaces>? space = null)
    {
        var m = new BattleModule(game, galaxy, fleets, eco, p ?? new BattleParams(), newData, space);
        game.RegisterOrderHandler<SetOnContactOrder>(m.HandleSetOnContact);
        game.RegisterOrderHandler<SetFleetOnContactOrder>(m.HandleSetFleetOnContact);
        game.RegisterHook("5", m.Resolve);
        return m;
    }

    private BattleState B => _game.State.Battle;
    private GameState State => _game.State;
    private EconomyState E => _game.State.Economy;

    /// <summary>
    /// Retreat when the side has fleets and every one of them is set to Retreat, else Fight (the AI side always fights, with its own threshold).
    /// rule: m4-battle-classic §1.3 (per fleet, Paul 2026-11-21).
    /// </summary>
    public OnContactMode OnContactOf(Side side)
    {
        if (IsAi(side)) return OnContactMode.Fight;
        var mine = State.Fleets.Values.Where(f => f.Side == side).ToList();
        return mine.Count > 0 && mine.All(f => f.OnContact == OnContactMode.Retreat) ? OnContactMode.Retreat : OnContactMode.Fight;
    }

    /// <summary>A fleet's standing answer to the Battle Alert as the battle reads it (the AI side always fights). rule: m4-battle-classic §1.3.</summary>
    public OnContactMode OnContactOfFleet(int fleet) =>
        State.Fleets.TryGetValue(fleet, out var f) && !IsAi(f.Side) ? f.OnContact : OnContactMode.Fight;

    /// <summary>True when no human plays the side (its controller is the computer). rule: B6a §1.</summary>
    public bool IsAi(Side s) => s == Side.Hand ? Params.HandIsAi : Params.CollectiveIsAi;

    /// <summary>
    /// Set the side controllers (fixed at game start; not game state): AiMatch sets both, the Godot opponent its own side. The battle reads them at the
    /// alert. rule: B6a §1 (a side is AI when no human plays it).
    /// </summary>
    public void SetControllers(bool handAi, bool collectiveAi) => Params = Params with { HandIsAi = handAi, CollectiveIsAi = collectiveAi };

    /// <summary>
    /// The AI side's threshold at the Battle Alert, from its own view of the system (B6a §2): 0.9 unless it holds the system with a usable planet squadron;
    /// then 0 at Charter or an HQ world, else min(A / B, 0.9) with A, B the firepower of its fleets and of the other fleets there (B = 0: r = A).
    /// DEFAULT: the AI has a record of every fleet in the battle (they are at its system); the save-only flag +0x418 and "no posture yet" are not modelled.
    /// rule: B6a §2.
    /// </summary>
    public double AiThreshold(string system, Side side)
    {
        double cap = Params.AiRetreatCap;
        if (Params.AiRetreat == AiRetreatRule.Fixed) return cap;
        if (_fleets.OwnerOf(system) != side) return cap;                       // record +0x30 bit 1
        if (!_fleets.BasedSquadrons(system, side).Any()) return cap;           // planetSquadrons(P) <= 0 (Usable = completed, on the planet)
        if (system == Params.CharterSystem || system == State.Scenario.HqSystem) return 0.0; // +0x28 bit 31
        long a = 0, b = 0;
        foreach (var f in State.Fleets.Values) // sums: order does not matter
        {
            if (f.At != system || f.Transit != null) continue;
            long fp = FleetFirepower(f);
            if (f.Side == side) a += fp; else b += fp;
        }
        double r = b > 0 ? (double)a / b : a;
        return r <= cap ? r : cap;
    }

    /// <summary>A fleet's firepower: its ships (B6a §3) plus each completed squadron they carry, by alive craft. rule: B6a §3.</summary>
    public long FleetFirepower(Fleets.Fleet f)
    {
        long sum = 0;
        foreach (var id in f.Ships)
        {
            if (!E.Objects.TryGetValue(id, out var o)) continue;
            var cls = _fleets.ClassOf(o);
            if (cls == null) continue;
            int hits = o.Hits != null && o.Hits.Count > AiFirepower.WeaponsCounter ? o.Hits[AiFirepower.WeaponsCounter] : 0;
            sum += AiFirepower.Ship(cls, hits, o.Completed);
            foreach (var q in E.Objects.Values)
            {
                if (q.Category != ObjectCategory.Fighter || q.AboardShip != id) continue;
                var qc = _fleets.ClassOf(q);
                if (qc == null) continue;
                int size = ClassicRates.SquadronSize(Params, qc);
                sum += AiFirepower.Squadron(qc, size, size - q.CraftLost, q.Completed);
            }
        }
        return sum;
    }

    public long SubmitSetOnContact(Side side, OnContactMode mode) => _game.Submit(seq => new SetOnContactOrder(seq, side, mode));

    public long SubmitSetFleetOnContact(Side side, int fleet, OnContactMode mode) => _game.Submit(seq => new SetFleetOnContactOrder(seq, side, fleet, mode));

    /// <summary>
    /// True when this ship or squadron took part in a battle in the Step being run (the repair slot 6.8 reads it: no repair on a battle day).
    /// False between Steps (the day has moved on), so it is false at every save point and the list it reads is saved state.
    /// rule: m4-retreat-damage-repair §5 (not in a battle this Step).
    /// </summary>
    public bool FoughtThisStep(int objectId) => B.FoughtDay == _game.Day && B.Fought.BinarySearch(objectId) >= 0;

    // rule: m4-battle-classic §1.3 (SetOnContact {side, mode}: every fleet of the side, in id order); the AI side stays Fight
    private OrderResult HandleSetOnContact(StepContext ctx, SetOnContactOrder o)
    {
        if (!Enum.IsDefined(o.Mode)) return OrderResult.Reject(RejectReason.BadValue);
        if (IsAi(o.Side)) return OrderResult.Reject(BattleReject.AiSide);
        foreach (var f in State.Fleets.Values.Where(f => f.Side == o.Side).OrderBy(f => f.Id)) f.OnContact = o.Mode;
        return OrderResult.Accept((i, d) => new OrderAccepted(i, d, o.Sequence));
    }

    // rule: m4-battle-classic §1.3 (SetFleetOnContact {fleet, mode}: BadValue, UnknownFleet, NotYours, AiSide); the fleet may be anywhere, moving too
    private OrderResult HandleSetFleetOnContact(StepContext ctx, SetFleetOnContactOrder o)
    {
        if (!Enum.IsDefined(o.Mode)) return OrderResult.Reject(RejectReason.BadValue);
        if (!State.Fleets.TryGetValue(o.Fleet, out var f)) return OrderResult.Reject(RejectReason.UnknownFleet);
        if (f.Side != o.Side) return OrderResult.Reject(RejectReason.NotYours);
        if (IsAi(o.Side)) return OrderResult.Reject(BattleReject.AiSide);
        f.OnContact = o.Mode;
        return OrderResult.Accept((i, d) => new OrderAccepted(i, d, o.Sequence));
    }

    // ================================================================== presence

    private bool Present(string system, Side side) => Space ? ShipsAt(system, side).Any() : // rule: m7-campaign-battles §What is a battle
        State.Fleets.Values.Any(f => f.At == system && f.Side == side) || _fleets.BasedSquadrons(system, side).Any();

    private sealed class ArmedForce
    {
        public string System = "";
        public ulong Seed;
        public List<BattleUnit> Units = new();
        public HashSet<int> Fleets = new(); // lookup only
    }

    // ================================================================== the hook (step 5)

    private void Resolve(StepContext ctx)
    {
        int day = ctx.Day + 1;
        B.FoughtDay = ctx.Day; B.Fought = new List<int>();

        // rule: m4-battle-classic §1.2 (systems in ordinal name order; one battle per system per day)
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var f in State.Fleets.Values) if (f.At != null) names.Add(f.At);
        foreach (var o in E.Objects.Values) if (o.Category == ObjectCategory.Fighter && o.Completed && o.System != null && o.AboardShip == 0) names.Add(o.System);
        var systems = names.Where(s => Present(s, Side.Collective) && Present(s, Side.Hand) && (!Space || MeetInSpace(s))).ToList();
        if (systems.Count == 0) return;

        // rule: m4-battle-classic §1.4: Classic with ClassicBattleRng = Classic (DEFAULT) makes no game draw (each battle restarts its own fixed
        // generator); Game and the New ruleset take one draw per battle, in system-name order, also when none is needed. Forces are fixed now, so a
        // fleet that retreats into another battle's system this Step is not in that battle (it meets the enemy next Step).
        bool seedDraw = !Classic || Params.BattleRng == ClassicBattleRng.Game;
        var forces = new List<ArmedForce>();
        foreach (var sys in systems)
        {
            uint seed = seedDraw ? unchecked((uint)ctx.Rng.NextInt(int.MinValue, int.MaxValue)) : 0; // exactly one native draw
            forces.Add(BuildArmedForce(sys, seed));
        }

        var touched = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var force in forces) RunBattle(ctx, day, force, touched);
        foreach (var sys in touched) _fleets.RefreshBlockadeFlag(ctx, sys, day); // rule: m4-battle-classic §1.2 (blockade flags recomputed after the battle)
    }

    private ArmedForce BuildArmedForce(string sys, ulong seed)
    {
        var force = new ArmedForce { System = sys, Seed = seed };
        foreach (var side in new[] { Side.Collective, Side.Hand })
        {
            var fleets = State.Fleets.Values.Where(f => f.At == sys && f.Side == side).ToList();
            var ships = fleets.SelectMany(f => f.Ships).OrderBy(i => i).ToList();
            var shipSet = new HashSet<int>(ships);
            foreach (var f in fleets) force.Fleets.Add(f.Id);
            var squads = new SortedSet<int>(fleets.SelectMany(f => f.Squadrons));
            foreach (var o in E.Objects.Values)
                if (o.Category == ObjectCategory.Fighter && o.Completed && o.Side == side &&
                    ((o.AboardShip != 0 && shipSet.Contains(o.AboardShip)) || (o.AboardShip == 0 && o.System == sys))) squads.Add(o.Id);
            foreach (var id in ships) force.Units.Add(MakeUnit(force.Units.Count, E.Objects[id], side, true));
            // rule: m4-battle-new §8 step 4 (Admiral boosts fighters, Paul 2026-11-27): a squadron of a fleet, or aboard one of its ships, takes that
            // fleet's Admiral; a based squadron has none
            var boost = new Dictionary<int, int>(); // lookup only: squadron or ship id -> percent
            if (!Classic && Params.New.AdmiralFighterStep > 0)
                foreach (var f in fleets.OrderBy(f => f.Id))
                {
                    int pct = AdmiralLeadership(f) / Params.New.AdmiralFighterStep;
                    if (pct <= 0) continue;
                    foreach (var id in f.Ships) boost[id] = pct;
                    foreach (var id in f.Squadrons) boost[id] = pct;
                }
            foreach (var id in squads)
            {
                var u = MakeUnit(force.Units.Count, E.Objects[id], side, false);
                if (boost.TryGetValue(id, out var p) || (u.Carrier != 0 && boost.TryGetValue(u.Carrier, out p))) u.FighterBoostPercent = p;
                force.Units.Add(u);
            }
        }
        return force;
    }

    private bool Classic => Params.Ruleset == BattleRuleset.Classic;
    private bool Space => Params.Ruleset == BattleRuleset.Space;

    // rule: m4-battle-classic §5 (start state: hull and counters as stored; shields full, set by the battle). New: as its sheet (squadrons whole).
    private BattleUnit MakeUnit(int index, EconObject o, Side side, bool capital)
    {
        var cls = _fleets.ClassOf(o) ?? throw new InvalidOperationException($"No ship class '{o.Class}'.");
        var u = new BattleUnit { Index = index, ObjectId = o.Id, Side = side, Class = cls, IsCapital = capital };
        if (capital)
        {
            u.HullMax = cls.Hull; u.Hull = Math.Min(o.Hull, cls.Hull);
            if (o.Hits != null) for (int i = 0; i < u.Hits.Length && i < o.Hits.Count; i++) u.Hits[i] = o.Hits[i];
            u.Shield = cls.ShieldStrength * u.HullRatio;
            if (Classic)
            {
                // rule: m4-battle-classic §5: battle hyperdrive hits = primary (hits[4]) + backup (hits[5])
                u.Hits[ObjectRegistry.HyperdriveCounter] += u.Hits[BackupHyperdriveCounter];
                u.Hits[BackupHyperdriveCounter] = 0;
                // rule: m4-battle-classic §5 (target value): each special-forces unit aboard adds 1 (characters ride fleets, not ships: none aboard a ship)
                u.Passengers = E.Index.Aboard(o.Id).Count(x => x.Category == ObjectCategory.SpecialForce);
            }
        }
        else
        {
            u.HullMax = u.Hull = Params.SquadronHull;
            u.Shield = cls.ShieldStrength;
            u.Carrier = o.AboardShip;
            if (Classic)
            {
                // rule: m4-battle-classic §5: craft = squadron_size - craft lost; hull = craft x 8
                int size = ClassicRates.SquadronSize(Params, cls);
                u.HullMax = ClassicRates.SquadronHullMax(Params, cls);
                u.Hull = Math.Max(1, size - o.CraftLost) * Params.SquadronCraftHull;
            }
        }
        return u;
    }

    /// <summary>Index of the backup hyperdrive counter in the stored six (Classic). rule: m4-battle-classic §10 (B3 §14: hits[5] is the backup hyperdrive).</summary>
    public const int BackupHyperdriveCounter = 5;

    /// <summary>
    /// Classic write-back of the counters (absolute values): the four plain ones capped at 4 (GNPRTB 2048), the battle hyperdrive hits split into primary
    /// min(n, hyperdrive != 0) then backup min(rest, hyperdrive_if_damaged != 0). Shield is not stored. rule: m4-battle-classic §10.
    /// </summary>
    public static List<int> StoredHits(BattleParams p, ShipClass cls, int[] battleHits)
    {
        var h = new List<int>(new int[ObjectRegistry.HitCounters]);
        for (int i = 0; i < ObjectRegistry.HyperdriveCounter; i++) h[i] = Math.Min(battleHits[i], p.SubsystemCap);
        int n = battleHits[ObjectRegistry.HyperdriveCounter];
        int primary = Math.Min(n, cls.Hyperdrive != 0 ? 1 : 0);
        h[ObjectRegistry.HyperdriveCounter] = primary;
        h[BackupHyperdriveCounter] = Math.Min(n - primary, cls.HyperdriveIfDamaged != 0 ? 1 : 0);
        return h;
    }

    // ================================================================== one battle

    private void RunBattle(StepContext ctx, int day, ArmedForce force, SortedSet<string> touched)
    {
        string sys = force.System;
        var collective = force.Units.Where(u => u.Side == Side.Collective).Select(u => u.ObjectId).ToList();
        var hand = force.Units.Where(u => u.Side == Side.Hand).Select(u => u.ObjectId).ToList();
        ctx.Emit((i, _) => new BattleStarted(i, day, sys, new ValueList<int>(collective), new ValueList<int>(hand)));
        // rule: m4-battle-classic §1.3 (per fleet, Paul 2026-11-21): a unit follows its fleet's answer (a squadron aboard follows its ship's fleet), a unit in
        // no fleet fights. A side whose every unit is set to Retreat answers Retreat; a mixed side answers Fight and its Retreat units leave on their own.
        var fleetOf = new Dictionary<int, OnContactMode>(); // lookup only
        foreach (var fid in force.Fleets.OrderBy(i => i))
            if (State.Fleets.TryGetValue(fid, out var fl))
            {
                foreach (var id in fl.Ships) fleetOf[id] = fl.OnContact;
                foreach (var id in fl.Squadrons) fleetOf[id] = fl.OnContact;
            }
        var alert = new OnContactMode[2];
        foreach (var s in new[] { Side.Collective, Side.Hand })
        {
            var mine = force.Units.Where(u => u.Side == s).ToList();
            foreach (var u in mine)
                u.Elusive = !IsAi(s) && (fleetOf.TryGetValue(u.ObjectId, out var m) || (!u.IsCapital && u.Carrier != 0 && fleetOf.TryGetValue(u.Carrier, out m)))
                    && m == OnContactMode.Retreat;
            var mode = mine.Count > 0 && mine.All(u => u.Elusive) ? OnContactMode.Retreat : OnContactMode.Fight;
            if (mode == OnContactMode.Retreat) foreach (var u in mine) u.Elusive = false; // the whole side retreats at the alert
            alert[(int)s] = mode;
            ctx.Emit((i, _) => new BattleChoice(i, day, sys, s, mode));
        }

        // retreat destinations, fixed before any unit moves. rule: m4-retreat-damage-repair §3
        var dest = new Dictionary<Side, SortedDictionary<string, int>>();
        foreach (var s in new[] { Side.Collective, Side.Hand }) dest[s] = ValidRetreatSystems(sys, s);
        var has = new bool[2];
        foreach (var s in dest.Keys) has[(int)s] = dest[s].Count > 0;

        var stood = new bool[2]; // before anything moves: whose fleets were there before this day. rule: m7-pursuit §1
        foreach (var fid in force.Fleets.OrderBy(i => i))
            if (State.Fleets.TryGetValue(fid, out var fl) && !_fleets.ArrivedThisStep(fid)) stood[(int)fl.Side] = true;

        // rule: m4-battle-new §Rule (New): the second ruleset runs where Classic runs; both give the same result and steps
        ClassicBattleResult result;
        if (Params.Ruleset == BattleRuleset.New)
        {
            var battle = new NewBattle(Params, _newData ?? NewBattleData.Default, force.Units, new GameRng(force.Seed), has, alert);
            foreach (var s in new[] { Side.Collective, Side.Hand })
                battle.SetHotDrives(s, force.Units.Where(u => u.Side == s && u.IsCapital).Select(u => HotSeconds(u.ObjectId, force.System)).DefaultIfEmpty(0).Max());
            result = battle.Run();
        }
        else if (Space) result = FightInSpace(force, stood, has, alert);
        else
        {
            var ai = new bool[2];
            var aiThreshold = new double[2];
            foreach (var s in new[] { Side.Collective, Side.Hand })
            {
                ai[(int)s] = IsAi(s);
                if (ai[(int)s]) aiThreshold[(int)s] = AiThreshold(sys, s); // rule: B6a §2: once per battle, at the alert
            }
            result = new ClassicBattle(Params, force.Units, Params.BattleRng == ClassicBattleRng.Game ? new GameRng(force.Seed) : null, has, alert, ai, aiThreshold).Run();
        }

        foreach (var u in force.Units)
        {
            if (u.Destroyed) continue;
            var o = E.Objects[u.ObjectId];
            if (!Classic)
            {
                // New: stored hull = max(1, round half up); counters as they stand. rule: m4-battle-new (shared write-back)
                if (u.IsCapital) { o.Hull = (int)Math.Min(u.HullMax, Math.Max(1.0, Math.Floor(u.Hull + 0.5))); o.Hits = new List<int>(u.Hits); }
                continue;
            }
            if (u.IsCapital)
            {
                // rule: m4-battle-classic §10: survivors store trunc(max(1, hull)); counters as absolute values with the stored caps
                o.Hull = (int)Math.Min(u.HullMax, Math.Truncate(Math.Max(1.0, u.Hull)));
                o.Hits = StoredHits(Params, u.Class, u.Hits);
            }
            else
            {
                // rule: m4-battle-classic §10: a surviving squadron keeps max(1, trunc(hull / 8)) craft; the loss is kept as craft lost
                int size = ClassicRates.SquadronSize(Params, u.Class);
                int craft = Math.Max(1, (int)Math.Truncate(u.Hull / Params.SquadronCraftHull));
                o.CraftLost = Math.Max(0, size - craft);
            }
        }

        var left = new Dictionary<Side, bool> { [Side.Collective] = false, [Side.Hand] = false };
        foreach (var step in result.Steps)
        {
            switch (step)
            {
                case UnitDestroyedStep d: DestroyUnit(ctx, day, sys, d); break;
                case RetreatRefusedStep r: { var side = r.Side; var why = r.Reason; bool el = r.ElusiveOnly; ctx.Emit((i, _) => new RetreatRefused(i, day, sys, side, why, el)); break; }
                case HoldBeamHeldStep h: { int ship = h.Ship.ObjectId, holder = h.Holder.ObjectId, sec = h.Second; ctx.Emit((i, _) => new RetreatHeldByHoldBeam(i, day, sys, ship, holder, sec)); break; } // rule: m4-retreat-damage-repair §6
                case SideRetreatedStep r: left[r.Side] = true; break;
                case ElusiveLeftStep r: left[r.Side] = true; break; // only the fleets whose ships all left relocate (Relocate keeps the others)
            }
        }

        // New: a surviving squadron that docked on another carrier of its side (its own was lost) rides it. rule: m4-battle-new §10
        foreach (var u in force.Units)
            if (!u.IsCapital && !u.Destroyed && !u.Left && u.NewCarrier != 0 && E.Objects.TryGetValue(u.ObjectId, out var sq) && E.Objects.ContainsKey(u.NewCarrier))
            { sq.AboardShip = u.NewCarrier; sq.System = null; }
            else if (u.Lands && E.Objects.TryGetValue(u.ObjectId, out var down)) { down.AboardShip = 0; down.System = sys; } // rule: m7-campaign-battles §What comes out

        // relocation of retreating sides: sets were computed above, before anything moved
        touched.Add(sys);
        var fled = new List<(int Fleet, Side Side, string To)>();
        foreach (var side in new[] { Side.Collective, Side.Hand })
            if (left[side]) Relocate(ctx, day, force, side, dest[side], touched, fled);

        foreach (var u in force.Units) B.Fought.Add(u.ObjectId);
        B.Fought.Sort();

        var res = new BattleResult(sys, result.Seconds, result.CollectiveOutcome, result.HandOutcome,
            result.CollectiveLosses, result.HandLosses, result.CollectiveSurvivors, result.HandSurvivors);
        ctx.Emit((i, _) => new BattleEnded(i, day, res));
        Fought?.Invoke(ctx, new BattleAftermath(sys, force.Units, force.Fleets, stood, fled));
    }

    /// <summary>
    /// The battle in free flight, two computer admirals of the same grade leading. Who was there first defends; both came today, or both have stood there since yesterday: the holder of the system,
    /// if any does. rule: m7-campaign-battles §What goes in
    /// </summary>
    private ClassicBattleResult FightInSpace(ArmedForce force, bool[] stood, bool[] hasDestination, OnContactMode[] alert)
    {
        string sys = force.System;
        int owner = _fleets.OwnerOf(sys) is { } holder ? (int)holder : -1, defender = -1;
        foreach (var s in Sides) if (stood[(int)s] || _fleets.BasedSquadrons(sys, s).Any()) defender = defender < 0 ? (int)s : owner;
        var units = new CampaignForce(sys, force.Seed, force.Units)
        {
            Defender = defender, Owner = owner,
            Hunted = Sides.Where(s => force.Units.Any(u => u.Side == s && u.IsCapital && HotSeconds(u.ObjectId, sys) > 0)).Select(s => (int)s).DefaultIfEmpty(-1).First(),
            Shipyard = defender >= 0 && defender == owner && HasShipyard(sys, (Side)defender),
            Trapped = ImmutableArray.Create(!hasDestination[0], !hasDestination[1]),
            Leaves = ImmutableArray.Create(alert[0] == OnContactMode.Retreat, alert[1] == OnContactMode.Retreat),
            Leadership = Sides.OrderBy(s => (int)s).Select(s => force.Fleets.Where(State.Fleets.ContainsKey).Select(f => State.Fleets[f]).Where(f => f.Side == s).Select(AdmiralLeadership).DefaultIfEmpty(0).Max() is > 0 and var l ? l : -1).ToImmutableArray(),
        };
        if (CampaignFight.Unguarded(units, Places.Data) is { } lost) return lost.Write(units);
        var fight = CampaignFight.Of(units, Places);
        return (fight.IsForTable(Params.SpaceTable) ? fight.AtOnce() : fight.Outcome(SpaceFighter(fight))).Write(units);
    }

    private IEnumerable<string> ShipsAt(string system, Side side) => State.Fleets.Values.Where(f => f.At == system && f.Side == side).SelectMany(f => f.Ships).Select(id => E.Objects[id].Class);

    /// <summary>
    /// Ships of both sides are there; is it something for a battle day? A harvester alone cannot do anything, and a troop ship cannot do anything to it: then nothing happens.
    /// rule: m7-campaign-battles §The harvester
    /// </summary>
    private bool MeetInSpace(string system) => Sides.All(s => ShipsAt(system, s).Any(Places.Knows)) || Sides.Any(s => ShipsAt(system, s).Any(c => Places.Knows(c) && CampaignFight.CanDestroyIt(Places.Data[c])));

    private CampaignPlaces Places => (_space ?? throw new InvalidOperationException("The game was made without the data of the battle in free flight.")).Value;
    private static readonly Side[] Sides = { Side.Collective, Side.Hand };

    /// <summary>A destroyed unit leaves the registry, its fleet (dissolved if empty) and, for a ship, takes its regiments with it. rule: m4-battle-classic §10; m3-fleets Q6.</summary>
    private void DestroyUnit(StepContext ctx, int day, string sys, UnitDestroyedStep d)
    {
        int id = d.Unit.ObjectId, sec = d.Second; var why = d.Reason;
        if (!E.Objects.TryGetValue(id, out var obj)) return;
        if (d.Unit.IsCapital)
            foreach (var reg in E.Index.Aboard(id).Where(r => r.Category is ObjectCategory.Regiment or ObjectCategory.SpecialForce).OrderBy(r => r.Id).ToList())
            { // special forces aboard go down with the ship too (m5-missions §Spying from orbit 1, DEFAULT as regiments)
                int rid = reg.Id;
                ctx.Emit((i, _) => new UnitDestroyed(i, day, sys, rid, sec, UnitLossReason.ShipLost));
                _eco.DestroyUnit(ctx, day, reg);
            }
        ctx.Emit((i, _) => new UnitDestroyed(i, day, sys, id, sec, why));
        _eco.DestroyUnit(ctx, day, obj);
    }

    // ================================================================== retreat destinations and relocation (m4-retreat-damage-repair §3)

    /// <summary>
    /// The valid retreat systems of a side with the distance used to rank them: joined to the battle system by a lane (LaneAdjacent) or any
    /// reachable system (Nearest); owned by the side or neutral; no enemy fleet and no enemy based squadron there. Empty for NoRetreat.
    /// </summary>
    private SortedDictionary<string, int> ValidRetreatSystems(string sys, Side side)
    {
        var set = new SortedDictionary<string, int>(StringComparer.Ordinal);
        if (Params.RetreatMode == RetreatMode.NoRetreat || !_galaxy.TryFindSystem(sys, out int from)) return set;
        var dist = new SortedDictionary<string, int>(StringComparer.Ordinal);
        if (Params.RetreatMode == RetreatMode.LaneAdjacent) // since 2026-10-16: the nearby systems (m1-galaxy-data Nearby), no lanes needed
            foreach (int nb in _galaxy.NearOf(from)) dist[_galaxy.Systems[nb].Name] = BaseTo(from, nb);
        else
            dist = PathDistances(from);
        var enemy = side == Side.Collective ? Side.Hand : Side.Collective;
        foreach (var (name, d) in dist)
        {
            if (name == sys) continue;
            if (State.SystemOwners.TryGetValue(name, out var owner) && owner != side) continue;
            if (Present(name, enemy)) continue;
            set[name] = d;
        }
        return set;
    }

    private int BaseTo(int a, int b)
    {
        var sa = _galaxy.Systems[a]; var sb = _galaxy.Systems[b];
        return Praedra.Core.Travel.TravelFormula.BaseDistance(sa.MapX, sa.MapY, sb.MapX, sb.MapY);
    }

    /// <summary>Straight-line base distance from a system to every system (free travel since 2026-10-16). rule: m4-retreat-damage-repair §3 (Nearest).</summary>
    private SortedDictionary<string, int> PathDistances(int from)
    {
        int n = _galaxy.Systems.Count;
        var best = new long[n];
        for (int i = 0; i < n; i++) best[i] = BaseTo(from, i);
        var r = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < n; i++) if (best[i] != long.MaxValue && i != from) r[_galaxy.Systems[i].Name] = (int)Math.Min(best[i], int.MaxValue);
        return r;
    }

    /// <summary>Previous system if valid (LaneAdjacent), else the smallest distance, ties by ordinal name. rule: m4-retreat-damage-repair §3.</summary>
    private string Pick(SortedDictionary<string, int> set, string? previous)
    {
        if (Params.RetreatMode == RetreatMode.LaneAdjacent && previous != null && set.ContainsKey(previous)) return previous;
        string best = ""; int bd = int.MaxValue;
        foreach (var (name, d) in set) // ordinal name order, strict < keeps the smaller name on a tie
            if (d < bd) { bd = d; best = name; }
        return best;
    }

    private void Relocate(StepContext ctx, int day, ArmedForce force, Side side, SortedDictionary<string, int> set, SortedSet<string> touched,
        List<(int Fleet, Side Side, string To)> fled)
    {
        string from = force.System;
        if (set.Count == 0) return;
        foreach (var fid in force.Fleets.OrderBy(i => i))
        {
            if (!State.Fleets.TryGetValue(fid, out var f) || f.Side != side || f.At != from) continue;
            // ships still in the battle at its end (held by a Hold beam, New rules) stay at the system: the whole fleet, or split off. rule: m4-retreat-damage-repair §6
            var stay = f.Ships.Where(s => force.Units.Any(u => u.ObjectId == s && u.IsCapital && !u.Destroyed && !u.Left)).ToList();
            if (stay.Count > 0 && stay.Count == f.Ships.Count) continue;
            if (stay.Count > 0) _fleets.SplitOffHeld(ctx, day, f, stay);
            string to = Pick(set, f.PreviousSystem);
            f.At = to; f.Transit = null; f.Spare = false; f.PreviousSystem = from; // order cancelled, no forced stop, no travel
            touched.Add(to);
            int fleetId = f.Id;
            fled.Add((fleetId, side, to));
            var ships = new ValueList<int>(f.Ships.ToList());
            var squads = new ValueList<int>(E.Objects.Values.Where(o => o.Category == ObjectCategory.Fighter && o.AboardShip != 0 && f.Ships.Contains(o.AboardShip)).Select(o => o.Id).ToList());
            ctx.Emit((i, _) => new FleetRetreated(i, day, fleetId, from, to, ships, squads));
        }
        // squadrons that found a berth ride that ship; lone jumpers are based at the destination (smallest-distance rule)
        var alone = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
        foreach (var u in force.Units.Where(u => u.Side == side && u.Left && !u.IsCapital))
        {
            if (!E.Objects.TryGetValue(u.ObjectId, out var o)) continue;
            if (u.NewCarrier != 0) { o.AboardShip = u.NewCarrier; o.System = null; continue; }
            if (!u.JumpedAlone) continue;
            // rule: m4-battle-classic §10 (B3 §14): a squadron goes back into its recorded carrier when that ship is on its side (it jumped too)
            if (Classic && o.AboardShip != 0 && force.Units.Any(c => c.IsCapital && c.Left && c.ObjectId == o.AboardShip)) continue;
            string to = Pick(set, null);
            o.AboardShip = 0; o.System = to;
            if (!alone.TryGetValue(to, out var l)) alone[to] = l = new List<int>();
            l.Add(o.Id);
        }
        foreach (var (to, ids) in alone)
        {
            touched.Add(to);
            var v = new ValueList<int>(ids.OrderBy(i => i).ToList());
            ctx.Emit((i, _) => new SquadronsRelocated(i, day, v, to));
        }
    }
}
