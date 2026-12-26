using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Ships;

namespace Praedra.Core.Battle;

/// <summary>One line of the optional event log of a New battle (shots, hits, deflections, kills, retreats). rule: m4-battle-new §4 step 8, §13.</summary>
public sealed record BattleLogEntry(int T, string Kind, int Unit, int Other, string Detail);

/// <summary>
/// The New space battle: a second-by-second per-gun fight (m4-battle-new §3 to §11). Batteries fire out of arcs at exact DAT range, every gun rolls a
/// seeded draw, shields soak and deflect, squadrons launch and strafe, sides retreat on the strength measure of §12. Runs on plain
/// <see cref="BattleUnit"/>s and its own generator, exactly like <see cref="ClassicBattle"/>, and returns the same result and steps, so
/// <see cref="BattleModule"/> writes it back the same way. Nothing moves in the galaxy; the caller says only whether each side has a retreat destination.
/// One thread, fixed evaluation order, no hash iteration: the same units and seed give the same battle.
/// rule: m4-battle-new (whole sheet, with its Lead update 2026-10-12); m4-retreat-damage-repair §1 to §4 (shared retreat clauses).
/// </summary>
public sealed class NewBattle
{
    private enum St { Hangar, Active, Jumping, Leaving, Left, Dead }

    private readonly record struct Rec(NU Attacker, WeaponKind Weapon, double Damage);

    private sealed class NU
    {
        public int Id;
        public BattleUnit B = null!;
        public CombatClass C = null!;
        public Side Side;
        public bool Capital;
        public double Hull, HullMax, Shield;
        public int LastHitT = int.MinValue / 2;
        public bool Broadside;
        public int TurnTimer;
        public NU? Target;
        public int CommitUntil;
        public int Offset;
        public int[] Cooldown = Array.Empty<int>();
        public St State;
        public int TorpedoesLeft;
        public int JumpEnd;
        public NU? Carrier;          // squadron: the ship it rides (null = based, or its carrier is gone)
        public bool HadCarrier;
        public int FireFrom;         // squadron: first second it may fire
        public List<Rec> Recs = new();
        public double Assigned;      // saturation scratch
        public double Threat;
        public NU? HeldBy;           // capital ship of a retreating side held by this enemy Hold beam ship (stays on the field). rule: m4-retreat-damage-repair §6
        public double HullRatio => HullMax <= 0 ? 0 : Math.Max(0.0, Math.Min(1.0, Hull / HullMax));
        public bool OnField => State == St.Active || State == St.Jumping;
    }

    private readonly BattleParams _p;
    private readonly NewBattleParams _np;
    private readonly CombatModel _m;
    private readonly NewBattleData _data;
    private readonly GameRng _rng;
    private readonly List<NU> _u = new();
    private readonly bool[] _hasDestination = new bool[2];
    private readonly OnContactMode[] _alert = new OnContactMode[2];
    private readonly BattleTactic[] _tactic = new BattleTactic[2];
    private readonly bool[] _decided = new bool[2];      // retreat decided (once per side)
    private readonly List<BattleStep> _steps = new();
    private readonly List<BattleLogEntry>? _log;
    private readonly int[] _hotUntil = new int[2];       // the second from which a hunted side can jump; 0 = from the start. rule: m7-pursuit §5
    private bool _refusalReported;
    private double _d;                                     // fleet distance
    private Combatant[] _cmb = Array.Empty<Combatant>();
    private int _t;

    private static int I(Side s) => (int)s;
    private static Side Other(Side s) => s == Side.Collective ? Side.Hand : Side.Collective;
    private static readonly Side[] Sides = { Side.Collective, Side.Hand };

    /// <param name="units">All units of both sides. The processing order (the sheet's unit ids) is ascending <see cref="BattleUnit.ObjectId"/> (creation order), ties by list position.</param>
    /// <param name="hasDestination">Per side (by <c>(int)Side</c>): does a valid retreat system exist? rule: m4-retreat-damage-repair §1 (5).</param>
    public NewBattle(BattleParams p, NewBattleData data, IReadOnlyList<BattleUnit> units, GameRng rng, bool[] hasDestination,
        OnContactMode[]? alert = null, bool logEvents = false)
    {
        _p = p; _np = p.New; _data = data; _rng = rng; _m = new CombatModel(data, p.New);
        _hasDestination[0] = hasDestination[0]; _hasDestination[1] = hasDestination[1];
        if (alert != null) { _alert[0] = alert[0]; _alert[1] = alert[1]; }
        _tactic[0] = _tactic[1] = p.Tactic;
        if (logEvents) _log = new List<BattleLogEntry>();

        var order = units.Select((b, i) => (b, i)).OrderBy(x => x.b.ObjectId).ThenBy(x => x.i).ToList();
        foreach (var (b, _) in order)
        {
            var c = data.Class(b.Class.Name);
            var u = new NU { Id = _u.Count, B = b, C = c, Side = b.Side, Capital = b.IsCapital, State = b.IsCapital ? St.Active : St.Hangar };
            u.HullMax = b.HullMax > 0 ? b.HullMax : c.Hull;
            u.Hull = b.IsCapital ? b.Hull : (b.Hull > 0 ? Math.Min(b.Hull, u.HullMax) : u.HullMax); // a squadron is whole unless the caller says otherwise
            u.Offset = b.IsCapital ? OffsetOf(c.Size) : 0;
            u.Cooldown = new int[c.Batteries.Count]; // rule: m4-battle-new §3.4 (all batteries ready at t = 0)
            u.Shield = c.ShieldPool * u.HullRatio;   // rule: m4-battle-new §3.4, §9 (shields start at the hull-scaled cap)
            u.TorpedoesLeft = b.IsCapital ? 0 : c.Torpedoes;
            if (!b.IsCapital && b.Carrier != 0) u.Carrier = _u.FirstOrDefault(x => x.Capital && x.Side == b.Side && x.B.ObjectId == b.Carrier);
            u.HadCarrier = u.Carrier != null;
            _u.Add(u);
        }
        // a carrier listed after its squadron (unusual ids): resolve now
        foreach (var u in _u)
            if (!u.Capital && u.B.Carrier != 0 && u.Carrier == null)
            {
                u.Carrier = _u.FirstOrDefault(x => x.Capital && x.Side == u.Side && x.B.ObjectId == u.B.Carrier);
                u.HadCarrier = u.Carrier != null;
            }
    }

    /// <summary>Set the tactic of one side (DEFAULT: <see cref="BattleParams.Tactic"/> for both). rule: m4-battle-new §3.5.</summary>
    public void SetTactic(Side side, BattleTactic tactic) => _tactic[I(side)] = tactic;

    /// <summary>A side with hunted ships cannot jump in the first <paramref name="seconds"/> seconds: its drives are hot. rule: m7-pursuit §5.</summary>
    public void SetHotDrives(Side side, int seconds) => _hotUntil[I(side)] = seconds;

    /// <summary>The event log, or null when logging is off.</summary>
    public IReadOnlyList<BattleLogEntry>? Log => _log;
    public IReadOnlyList<BattleUnit> Units => _u.Select(x => x.B).ToList();
    /// <summary>Fleet distance now (for tests and the viewer).</summary>
    public double Distance => _d;
    /// <summary>The start distance D: the longest weapon range present + 10. Set when <see cref="Run"/> begins. rule: m4-battle-new Lead update 2.</summary>
    public double StartDistance { get; private set; }
    /// <summary>Called at the end of every tick (after step 7) with the tick number: the viewer's and the tests' hook to read the live state. Never changes the battle.</summary>
    public Action<int>? AfterTick { get; set; }
    /// <summary>Live shield of a unit (shields are not written back to the strategic state). rule: m4-battle-new §13.</summary>
    public double ShieldOf(BattleUnit b) => _u.First(x => x.B == b).Shield;
    /// <summary>Live hull of a unit.</summary>
    public double HullOf(BattleUnit b) => _u.First(x => x.B == b).Hull;

    private int OffsetOf(SizeClass s) => s switch
    {
        SizeClass.Huge => _np.OffsetHuge, SizeClass.Large => _np.OffsetLarge, SizeClass.Medium => _np.OffsetMedium, SizeClass.Small => _np.OffsetSmall, _ => 0,
    };

    private void Note(string kind, NU a, NU? b, string detail) => _log?.Add(new BattleLogEntry(_t, kind, a.B.ObjectId, b?.B.ObjectId ?? 0, detail));

    // ================================================================== helpers over the live state

    private static bool Targetable(NU u) => u.State == St.Active || u.State == St.Jumping;
    /// <summary>Live for strength as a target: on the field or still in a hangar (counted as if launched).</summary>
    private static bool LiveTarget(NU u) => u.State == St.Hangar || u.State == St.Active || u.State == St.Jumping;
    /// <summary>Counts as own strength: not jumping, not riding a leaving carrier. rule: m4-battle-new §12.</summary>
    private static bool OwnStrength(NU u) => u.State == St.Hangar || u.State == St.Active;
    private bool AliveShip(NU u) => u.Capital && (u.State == St.Active || u.State == St.Jumping);
    private int ShipsLive(Side s)
    {
        int n = 0;
        foreach (var u in _u) if (u.Side == s && AliveShip(u)) n++;
        return n;
    }

    /// <summary>A squadron of the planet: it never had a carrier in this battle. rule: m4-battle-new §10.</summary>
    private static bool Based(NU u) => !u.Capital && !u.HadCarrier;
    /// <summary>Has the side a based squadron that is still there to fight (not one that jumps away)? Always false with BasedSquadronsFight off. rule: m4-battle-new §11.6.</summary>
    private bool BasedStand(Side s)
    {
        if (!_np.BasedSquadronsFight) return false;
        foreach (var u in _u) if (u.Side == s && Based(u) && OwnStrength(u)) return true;
        return false;
    }
    /// <summary>
    /// The side is still in the battle: a live ship (jumping ones too), or with BasedSquadronsFight a live based squadron (one that jumps on its own
    /// too, so it gets away before the battle ends). rule: m4-battle-new §11.5, §11.6.
    /// </summary>
    private bool InBattle(Side s)
    {
        if (ShipsLive(s) > 0) return true;
        if (!_np.BasedSquadronsFight) return false;
        foreach (var u in _u) if (u.Side == s && Based(u) && LiveTarget(u)) return true;
        return false;
    }

    private int Craft(NU u) => u.Hull <= 0 ? 0 : (int)Math.Ceiling(u.Hull / _np.CraftHull);

    private Combatant Cmb(NU u) => new()
    {
        Class = u.C, HullRatio = u.HullRatio, ShieldFactor = _m.ShieldFactor(u.C, u.Shield), ShieldUp = u.Shield > 0,
        WeaponHits = u.Capital ? u.B.Hits[1] : 0, Craft = u.Capital ? 0 : Craft(u), Torpedoes = u.TorpedoesLeft,
    };

    private bool HyperdriveOk(NU u) => u.Capital
        ? u.C.Hyperdrive > 0 && ClassicRates.HyperdriveComponents(u.B.Class) - u.B.Hits[ObjectRegistry.HyperdriveCounter] > 0
        : u.C.Hyperdrive > 0;

    /// <summary>
    /// The test CanRetreat: null = can; else the first failing reason (checked in the order gravity well, hyperdrive, destination). rule: m4-battle-new §11.2; m4-retreat-damage-repair §1.
    /// <paramref name="basedStay"/>: the based squadrons stay, so their drives do not count. rule: m4-battle-new §11.6.
    /// </summary>
    private RetreatRefusal? CanRetreat(Side side, bool elusiveOnly = false, bool basedStay = false)
    {
        if (_u.Any(u => u.Side == Other(side) && AliveShip(u) && u.B.Class.GravityWellProjector > 0)) return RetreatRefusal.GravityWell;
        bool able = _u.Any(u => u.Side == side && (!elusiveOnly || u.B.Elusive) && !(basedStay && Based(u)) && (u.State == St.Active || u.State == St.Hangar) && HyperdriveOk(u)
                                && (u.Capital || u.C.Hyperdrive > 0));
        if (!able) return RetreatRefusal.NoHyperdrive;
        if (!_hasDestination[I(side)]) return RetreatRefusal.NoDestination;
        if (_t < _hotUntil[I(side)]) return RetreatRefusal.HotDrives; // last: it is the only reason that passes. rule: m7-pursuit §5
        return null;
    }

    // ---------------------------------------------------------------- Hold beams hold retreat (New only). rule: m4-retreat-damage-repair §6

    /// <summary>A capital ship with hold_beam_power &gt; 0 whose Hold beam counter is clear. Only a power of at least HoldBeamMinPower holds (DEFAULT 6, Paul 2026-11-22). rule: m4-retreat-damage-repair §6.</summary>
    private bool HoldBeamWorks(NU h) => h.Capital && h.B.Class.HoldBeamPower > 0 && h.B.Class.HoldBeamPower >= _np.HoldBeamMinPower && h.B.Hits[ObjectRegistry.HoldBeamCounter] == 0;

    /// <summary>The hold lasts while the holder is alive (on the field or jumping) with a working Hold beam. rule: m4-retreat-damage-repair §6.</summary>
    private bool HoldValid(NU held) => held.HeldBy is { } h && AliveShip(h) && HoldBeamWorks(h);

    /// <summary>
    /// The holder of a ship that tries to jump: the first enemy capital ship by unit id that is on the field (not jumping), has a working Hold beam, a
    /// larger max hull, and holds no other ship still on the field. No draw. DEFAULT (Proposal: smaller = lower max hull). rule: m4-retreat-damage-repair §6.
    /// </summary>
    private NU? FindHolder(NU ship)
    {
        if (!_np.HoldBeamsHoldRetreat || !ship.Capital) return null;
        foreach (var h in _u)
        {
            if (h.Side == ship.Side || h.State != St.Active || !HoldBeamWorks(h) || !(h.HullMax > ship.HullMax)) continue;
            bool busy = false;
            foreach (var x in _u) if (x != ship && x.HeldBy == h && x.State == St.Active) { busy = true; break; } // one ship at a time
            if (!busy) return h;
        }
        return null;
    }

    /// <summary>Try to hold a ship that is about to jump; true = it stays on the field (a <see cref="HoldBeamHeldStep"/> and a log line). rule: m4-retreat-damage-repair §6.</summary>
    private bool TryHold(NU ship)
    {
        if (HoldValid(ship)) return true; // already held (e.g. an Elusive ship held at second 0, then its side's own retreat): the hold lasts, no second report (QA-119). rule: m4-retreat-damage-repair §6
        var h = FindHolder(ship);
        if (h == null) return false;
        ship.HeldBy = h;
        _steps.Add(new HoldBeamHeldStep(ship.B, h.B, _t));
        Note("held", ship, h, "Hold beam");
        return true;
    }

    /// <summary>Ship u of a side that already retreated jumps now: hittable for the jump seconds, its squadrons in the hangar or flying go with it. rule: m4-battle-new §11.3.</summary>
    private void StartJump(NU u, string detail)
    {
        u.State = St.Jumping; u.JumpEnd = _t + _np.JumpSeconds; Note("jump", u, null, detail);
        foreach (var q in _u)
            if (!q.Capital && q.Carrier == u && (q.State == St.Hangar || q.State == St.Active)) q.State = St.Leaving;
    }

    private double PairRange(NU a, NU b)
    {
        // rule: m4-battle-new §5: range 5 between a squadron and the unit it is attacking (or that attacks it)
        if ((!a.Capital && a.Target == b) || (!b.Capital && b.Target == a)) return _np.SquadronRange;
        return _d + a.Offset + b.Offset;
    }

    // ================================================================== the battle

    /// <summary>Run the battle to its end and return the result. The units keep their final state.</summary>
    public ClassicBattleResult Run()
    {
        // rule: m4-battle-new §3.1 and the Lead update: D = the longest weapon range present in the battle + 10
        int longest = 0;
        foreach (var u in _u) longest = Math.Max(longest, u.C.LongestRange);
        _d = longest + _np.StartDistanceMargin;
        StartDistance = _d;

        _t = 0;
        LeaveAtAlert(Sides);

        var low = new double[] { double.PositiveInfinity, double.PositiveInfinity };
        var lowT = new int[2];
        int cap = _np.TickCap;
        bool ended = false;
        for (_t = 0; ; _t++)
        {
            int t = _t;
            // rule: m7-pursuit §5: hunted fleets that wanted to leave at the alert try again the second their drives are cold
            if (t > 0) LeaveAtAlert(Sides.Where(s => _hotUntil[I(s)] == t));
            RefreshCombatants();
            Movement(t);                // 1
            RefreshCombatants();
            Facing();                   // 2
            SelectTargets(t);           // 3
            Fire(t);                    // 4
            ApplyDamage(t);             // 4b
            CooldownsAndShields(t);     // 5
            SquadronHousekeeping();     // 6
            ended = RetreatAndEnd(t, low, lowT);  // 7
            // step 8 (events) is the log written as things happen
            AfterTick?.Invoke(t);
            if (ended || t >= cap + _np.JumpSeconds + 2) break;
        }
        FinishSquadrons();
        return Finish();
    }

    private void LeaveAtAlert(IEnumerable<Side> sides)
    {
        // rule: m4-battle-classic §1.3 (alert), shared: a side set to Retreat leaves at second 0 if it can; when both are set, only the Collective goes
        foreach (var side in sides)
        {
            if (_alert[I(side)] != OnContactMode.Retreat || !InBattle(side) || !InBattle(Other(side)) || _decided[I(Other(side))]) continue;
            if (CanRetreat(side) is { } r) Refuse(side, r); else ExecuteRetreat(side);
        }
        // rule: m4-battle-classic §1.3 (per fleet, Paul 2026-11-21): a fighting side's Elusive units leave at second 0 on their own if they can; the rest fights
        foreach (var side in sides)
        {
            if (_decided[I(side)] || !_u.Any(u => u.Side == side && u.B.Elusive && (u.State == St.Active || u.State == St.Hangar)) || !InBattle(Other(side))) continue; // squadrons too, with no Elusive ship (QA round 201 note 2)
            if (CanRetreat(side, elusiveOnly: true) is { } r) Refuse(side, r, elusiveOnly: true); else ExecuteRetreat(side, elusiveOnly: true);
        }
    }

    private void Refuse(Side side, RetreatRefusal reason, bool elusiveOnly = false)
    {
        if (_refusalReported) return;
        _refusalReported = true; // once per battle, at the first refusal. rule: m4-retreat-damage-repair §1
        _steps.Add(new RetreatRefusedStep(side, reason, elusiveOnly));
    }

    private void RefreshCombatants()
    {
        if (_cmb.Length != _u.Count) _cmb = new Combatant[_u.Count];
        foreach (var u in _u) if (u.State != St.Dead && u.State != St.Left) _cmb[u.Id] = Cmb(u);
    }

    // ---------------------------------------------------------------- step 1: movement

    private double Sublight(NU u) => u.C.Sublight * (4 - Math.Min(u.B.Hits[3], 4)) / 4.0;

    private double SlowestSublight(Side s)
    {
        double best = -1;
        foreach (var u in _u)
            if (u.Side == s && u.Capital && u.State == St.Active) { double v = Sublight(u); if (best < 0 || v < best) best = v; }
        return best;
    }

    /// <summary>
    /// reach_i of a side: per live capital ship, the batteries of its best facing (fore, port or starboard by dps against its targets, tie: fore) are
    /// listed with their dps against the ship's current target (no live target: the mean over the enemy capital ship classes); the largest range R
    /// such that the batteries with range >= R hold at least <see cref="NewBattleParams.ReachDpsShare"/> of the side's dps; reach = R - min(offsets, cap)
    /// - margin, at least 0. Returns -1 when the side has nothing that can hurt the enemy capital ships (no preference). Surround: the safety distance.
    /// rule: space-combat/11 section 4 (2), (7).
    /// </summary>
    public double Reach(Side s)
    {
        if (_tactic[I(s)] == BattleTactic.Surround) return _np.SurroundDistance;
        var enemies = new List<NU>();
        int offA = 0, offB = 0;
        foreach (var e in _u)
            if (e.Side != s && e.Capital && Targetable(e)) { enemies.Add(e); offB = Math.Max(offB, e.Offset); }
        if (enemies.Count == 0) return -1;
        var entries = new List<(int Range, double Dps)>();
        var reps = new List<NU>(); // enemy capital ship classes by (class, shield state), first of each in id order
        foreach (var e in enemies)
        {
            bool seen = false;
            foreach (var r in reps) if (r.C.Index == e.C.Index && _cmb[r.Id].ShieldUp == _cmb[e.Id].ShieldUp) { seen = true; break; }
            if (!seen) reps.Add(e);
        }
        var targets = new List<NU>();
        foreach (var u in _u)
        {
            if (u.Side != s || !u.Capital || u.State != St.Active) continue;
            offA = Math.Max(offA, u.Offset);
            targets.Clear();
            if (u.Target != null && u.Target.Capital && Targetable(u.Target)) targets.Add(u.Target); else targets.AddRange(reps);
            int bestMask = CombatModel.ForeMask; double bestDps = -1;
            foreach (int mask in new[] { CombatModel.ForeMask, CombatModel.PortMask, CombatModel.StarboardMask })
            {
                double d = 0;
                foreach (var t in targets) d += _m.ArcsDps(_cmb[u.Id], _cmb[t.Id], mask);
                if (d > bestDps) { bestDps = d; bestMask = mask; }
            }
            if (bestDps <= 0) continue;
            foreach (var t in targets) _m.BatteryDps(_cmb[u.Id], _cmb[t.Id], bestMask, entries, 1.0 / targets.Count);
        }
        if (entries.Count == 0) return -1;
        double total = 0;
        foreach (var e in entries) total += e.Dps;
        if (total <= 0) return -1;
        entries.Sort((x, y) => y.Range.CompareTo(x.Range)); // by range only: equal ranges are summed whole, so their order does not matter
        double cum = 0; int reachR = entries[^1].Range;
        for (int i = 0; i < entries.Count; i++)
        {
            cum += entries[i].Dps;
            if (i + 1 < entries.Count && entries[i + 1].Range == entries[i].Range) continue; // take whole ranges
            if (cum >= _np.ReachDpsShare * total - 1e-9) { reachR = entries[i].Range; break; }
        }
        return Math.Max(0, reachR - Math.Min(offA + offB, _np.ReachOffsetCap) - _np.ReachMargin);
    }

    private readonly double[] _lastReach = { -1, -1 };
    /// <summary>The reach of a side as the last movement step computed it (-1: nothing that can hurt). For tests and the viewer. rule: space-combat/11 section 4 (2).</summary>
    public double LastReach(Side s) => _lastReach[I(s)];
    private int _idle;          // seconds in a row with no armed contact (no unit with a target and a battery in range)
    private int _kiteSeconds;   // seconds a kite has lasted (for tests and the viewer)
    /// <summary>Seconds spent in a kite (the slower chaser closing at half speed inside the kiter's reach). rule: space-combat/11 section 4 (4).</summary>
    public int KiteSeconds => _kiteSeconds;
    /// <summary>The fleet distance the movement rule is heading for this tick (for tests). rule: space-combat/11 section 4 (3).</summary>
    public double TargetDistance { get; private set; }
    /// <summary>True while the no-fire safety is closing the fleets. rule: space-combat/11 section 4 (6).</summary>
    public bool SafetyClosing { get; private set; }

    private void Movement(int t)
    {
        // squadron launch at t = 5 (a squadron whose carrier died before is already lost, step 6)
        if (t == _np.LaunchSecond)
            foreach (var u in _u)
                if (!u.Capital && u.State == St.Hangar)
                {
                    u.State = St.Active; u.FireFrom = t + _np.FlightSeconds;
                    Note("launch", u, u.Carrier, "");
                }
        double sa = SlowestSublight(Side.Collective), se = SlowestSublight(Side.Hand);
        if (sa < 0 && se < 0) return;
        SafetyClosing = false;
        // rule: space-combat/11 section 4 (6): no armed contact for 20 s, both close at full speed to D = 15 (only ever closes)
        if (_idle >= _np.NoFireSeconds)
        {
            SafetyClosing = true; TargetDistance = _np.SurroundDistance;
            double both = _np.ClosingK * (Math.Max(sa, 0) + Math.Max(se, 0));
            if (_d > TargetDistance) _d = Math.Max(TargetDistance, _d - both);
            return;
        }
        double ra = sa >= 0 ? Reach(Side.Collective) : -1, re = se >= 0 ? Reach(Side.Hand) : -1;
        if (ra < 0 && re < 0) return; // nobody can hurt anybody: hold (the safety rule takes over)
        double speed, want, k = _np.ClosingK;
        if (ra < 0 || re < 0)
        {
            // one side has no weapon that can hurt: the other one closes to its own reach
            bool aSide = ra >= 0;
            want = aSide ? ra : re; speed = aSide ? sa : se;
        }
        else
        {
            // rule: space-combat/11 section 4 (3): D = min(reach_a, reach_b); the side with the smaller reach is the one that closes
            want = Math.Min(ra, re);
            bool aCloses = ra < re || (ra == re && sa >= se);
            speed = aCloses ? sa : se;
            // rule: space-combat/11 section 4 (4): kiting needs a speed edge and the larger reach; the chaser then closes at half speed
            bool aFast = sa >= se + _np.KiteSpeedEdge && ra > re, eFast = se >= sa + _np.KiteSpeedEdge && re > ra;
            if (aFast || eFast)
            {
                double reachFast = aFast ? ra : re;
                speed = aFast ? se : sa; // the chaser is the slower side
                if (_d <= reachFast) { speed *= _np.KiteChaserFactor; _kiteSeconds++; } // full speed until the kiter's reach, then half
            }
        }
        TargetDistance = want; _lastReach[I(Side.Collective)] = ra; _lastReach[I(Side.Hand)] = re;
        if (_d > want) _d = Math.Max(want, _d - k * speed); // rule: space-combat/11 section 4 (5)
    }

    /// <summary>After target selection: does any unit have a target with a battery in range now? Counts the no-fire seconds. rule: space-combat/11 section 4 (6).</summary>
    private void CountContact()
    {
        bool contact = false;
        foreach (var u in _u)
        {
            if (!u.OnField || (!u.Capital && _t < u.FireFrom)) continue;
            if (u.Target != null && Targetable(u.Target) && AnyBatteryInRange(u, u.Target)) { contact = true; break; }
        }
        _idle = contact ? 0 : _idle + 1;
    }

    // ---------------------------------------------------------------- step 2: facing

    private int ActiveMask(NU u, NU? tgt)
    {
        if (!u.Capital) return CombatModel.ForeMask;
        if (u.State == St.Jumping) return CombatModel.AftMask; // DEFAULT: a retreating ship fires its aft batteries only
        if (!u.Broadside || tgt == null) return CombatModel.ForeMask;
        return BestSideMask(u, tgt);
    }

    private int BestSideMask(NU u, NU tgt)
    {
        double range = PairRange(u, tgt);
        double port = _m.ArcsDps(_cmb[u.Id], _cmb[tgt.Id], CombatModel.PortMask, range);
        double star = _m.ArcsDps(_cmb[u.Id], _cmb[tgt.Id], CombatModel.StarboardMask, range);
        return star > port ? CombatModel.StarboardMask : CombatModel.PortMask; // tie: port
    }

    private void Facing()
    {
        foreach (var u in _u)
        {
            if (!u.Capital || u.State != St.Active || u.TurnTimer > 0) continue;
            var tgt = u.Target;
            if (tgt == null || !Targetable(tgt)) continue; // with no target the facing stays
            double range = PairRange(u, tgt);
            double fore = _m.ArcsDps(_cmb[u.Id], _cmb[tgt.Id], CombatModel.ForeMask, range);
            int sideMask = BestSideMask(u, tgt);
            double side = _m.ArcsDps(_cmb[u.Id], _cmb[tgt.Id], sideMask, range);
            bool toggle = u.Broadside ? fore > 0 && fore >= _np.FacingHysteresis * side : side > 0 && side >= _np.FacingHysteresis * fore;
            if (!toggle) continue;
            u.Broadside = !u.Broadside;
            int man = u.C.ManeuverOrOne;
            u.TurnTimer = (_np.TurnTime + man - 1) / man; // ceil(10 / maneuver)
            Note("turn", u, tgt, u.Broadside ? "broadside" : "head-on");
        }
    }

    // ---------------------------------------------------------------- step 3: target selection

    private double DpsRaw(NU u, NU tgt)
    {
        double range = u.Capital ? PairRange(u, tgt) : _np.SquadronRange;
        if (u.Capital && u.State == St.Active && u.Broadside) // the better side (tie: port, same value): one evaluation per side
            return Math.Max(_m.ArcsDps(_cmb[u.Id], _cmb[tgt.Id], CombatModel.PortMask, range), _m.ArcsDps(_cmb[u.Id], _cmb[tgt.Id], CombatModel.StarboardMask, range));
        return _m.ArcsDps(_cmb[u.Id], _cmb[tgt.Id], ActiveMask(u, tgt), range);
    }

    private bool AnyBatteryInRange(NU u, NU tgt)
    {
        if (!u.Capital) return true;
        double range = PairRange(u, tgt);
        int mask = ActiveMask(u, tgt);
        foreach (var b in u.C.Batteries)
            if ((mask & (1 << (int)b.Arc)) != 0 && b.Range >= range && _m.GunsActive(b, _cmb[u.Id]) > 0) return true;
        return false;
    }

    private void SelectTargets(int t)
    {
        // threat[u]: cost-weighted mean over the enemy units of facingDps(u, enemy) (the same function CombatStrength uses). rule: m4-battle-new §7
        var groups = new List<(Combatant Rep, double Cost)>[2];
        var weight = new double[2];
        for (int s = 0; s < 2; s++)
        {
            groups[s] = new List<(Combatant, double)>();
            foreach (var u in _u)
            {
                if (I(u.Side) != s || !LiveTarget(u)) continue;
                weight[s] += u.C.Cost;
                int g = -1;
                for (int i = 0; i < groups[s].Count; i++)
                    if (groups[s][i].Rep.Class.Index == u.C.Index && groups[s][i].Rep.ShieldUp == _cmb[u.Id].ShieldUp) { g = i; break; }
                if (g < 0) groups[s].Add((_cmb[u.Id], u.C.Cost)); else groups[s][g] = (groups[s][g].Rep, groups[s][g].Cost + u.C.Cost);
            }
        }
        foreach (var u in _u)
        {
            u.Threat = 0; u.Assigned = 0;
            if (!LiveTarget(u)) continue;
            int e = 1 - I(u.Side);
            if (weight[e] <= 0) continue;
            double d = 0;
            foreach (var (rep, cost) in groups[e]) d += cost * _m.FacingDps(_cmb[u.Id], rep) / weight[e];
            u.Threat = d;
        }

        // units that keep their target (committed) count towards saturation. rule: m4-battle-new §7 (StandOff)
        var needs = new List<NU>();
        foreach (var u in _u)
        {
            if (!(u.State == St.Active || u.State == St.Jumping) || (!u.Capital && u.State != St.Active)) continue;
            if (u.Target != null && Targetable(u.Target) && t < u.CommitUntil && AnyBatteryInRange(u, u.Target))
            {
                u.Target.Assigned += DpsRaw(u, u.Target);
                continue;
            }
            u.Target = null;
            needs.Add(u);
        }
        foreach (var u in needs) Choose(u, t);
        CountContact();
    }

    private void Choose(NU u, int t)
    {
        bool standOff = _tactic[I(u.Side)] == BattleTactic.StandOff;
        // squadrons: dogfight first. rule: m4-battle-new §7
        if (!u.Capital)
        {
            foreach (var e in _u)
                if (e.Side != u.Side && !e.Capital && Targetable(e) && DpsRaw(u, e) > 0) { Assign(u, e, DpsRaw(u, e), t); return; }
        }
        NU? best = null; double bestScore = -1, bestDps = 0;
        NU? bestFree = null; double bestFreeScore = -1, bestFreeDps = 0;
        foreach (var e in _u)
        {
            if (e.Side == u.Side || !Targetable(e)) continue;
            double torp = u.Capital ? 0 : _m.TorpedoExpected(_cmb[u.Id], _cmb[e.Id]);
            if (u.Capital && PairRange(u, e) > u.C.LongestRange) continue; // quick filter: out of reach of every weapon of the class
            if (torp <= 0 && !_m.CanHurt(u.C, _cmb[e.Id])) continue; // quick filter: no battery of the class can ever hurt it now
            double dps = DpsRaw(u, e);
            if (dps <= 0 && torp <= 0) continue; // cannot hurt it now: laser ships ignore shielded capitals and hold fire
            double remaining = e.Hull + e.Shield;
            double expected = dps * _np.ExpectedDamageHorizon + torp;
            double score = e.Threat * Math.Min(1.0, expected / remaining);
            if (score > bestScore) { bestScore = score; best = e; bestDps = dps; }
            bool saturated = e.Assigned * _np.KillWindow >= remaining;
            if (!saturated && score > bestFreeScore) { bestFreeScore = score; bestFree = e; bestFreeDps = dps; }
        }
        if (best == null && u.Capital)
        {
            // DEFAULT fallback: nothing hurtable in the current facing; look at the better facing so a ship with no fore guns can turn to a target
            foreach (var e in _u)
            {
                if (e.Side == u.Side || !Targetable(e) || !_m.CanHurt(u.C, _cmb[e.Id])) continue;
                double range = PairRange(u, e);
                if (range > u.C.LongestRange) continue;
                double dps = Math.Max(_m.ArcsDps(_cmb[u.Id], _cmb[e.Id], CombatModel.ForeMask, range),
                    Math.Max(_m.ArcsDps(_cmb[u.Id], _cmb[e.Id], CombatModel.PortMask, range), _m.ArcsDps(_cmb[u.Id], _cmb[e.Id], CombatModel.StarboardMask, range)));
                if (dps <= 0) continue;
                double score = e.Threat * Math.Min(1.0, dps * _np.ExpectedDamageHorizon / (e.Hull + e.Shield));
                if (score > bestScore) { bestScore = score; best = e; bestDps = dps; }
            }
        }
        if (best == null) return; // holds fire
        var pick = standOff && bestFree != null ? bestFree : best;
        Assign(u, pick, pick == bestFree ? bestFreeDps : bestDps, t);
    }

    private void Assign(NU u, NU target, double dps, int t)
    {
        u.Target = target; u.CommitUntil = t + _np.CommitSeconds;
        target.Assigned += dps;
        Note("target", u, target, "");
    }

    // ---------------------------------------------------------------- step 4: fire (collect)

    private void Fire(int t)
    {
        foreach (var u in _u)
        {
            if (!u.OnField) continue;
            if (!u.Capital && t < u.FireFrom) continue;
            if (u.Capital && u.TurnTimer > 0) continue; // turning: nothing fires
            var tgt = u.Target;
            if (tgt == null || !Targetable(tgt)) continue;
            double range = u.Capital ? PairRange(u, tgt) : _np.SquadronRange;
            int mask = ActiveMask(u, tgt);
            var me = _cmb[u.Id]; var him = _cmb[tgt.Id];
            double hr = u.HullRatio;
            for (int bi = 0; bi < u.C.Batteries.Count; bi++)
            {
                var b = u.C.Batteries[bi];
                if (u.Cooldown[bi] > 0) continue;
                if (u.Capital && (mask & (1 << (int)b.Arc)) == 0) continue;
                int guns = _m.GunsActive(b, me);
                if (guns <= 0 || range > b.Range) continue;
                if (_m.ShotValue(b.Weapon, b.ShotDamage, u.C, him) <= 0) continue; // holds fire, cooldown stays 0 (unboosted, like target choice: §8 step 4 item 3)
                u.Cooldown[bi] = b.Reload;
                uint thr = _data.Weapon(b.Weapon).Threshold[(int)tgt.C.Size];
                double dmg = b.ShotDamage * hr * Boost(u);
                for (int g = 0; g < guns; g++)
                {
                    bool hit = _rng.NextUInt() < thr; // one draw per gun, deflected shots included
                    if (hit) tgt.Recs.Add(new Rec(u, b.Weapon, dmg));
                    if (_log != null) Note(hit ? "hit" : "miss", u, tgt, b.Weapon.ToString());
                }
            }
            // torpedoes: one salvo, all at the same tick, at the first tick there is a capital target in torpedo range that the salvo can hurt
            if (!u.Capital && u.TorpedoesLeft > 0 && !tgt.C.IsSquadron && range <= u.C.TorpedoRange
                && _m.ShotValue(WeaponKind.Torpedo, u.C.TorpedoDamage, u.C, him) > 0)
            {
                uint thr = _data.Weapon(WeaponKind.Torpedo).Threshold[(int)tgt.C.Size];
                double dmg = u.C.TorpedoDamage * hr * Boost(u);
                int n = u.TorpedoesLeft; u.TorpedoesLeft = 0;
                for (int g = 0; g < n; g++)
                {
                    bool hit = _rng.NextUInt() < thr;
                    if (hit) tgt.Recs.Add(new Rec(u, WeaponKind.Torpedo, dmg));
                    if (_log != null) Note(hit ? "hit" : "miss", u, tgt, "Torpedo");
                }
            }
        }
    }

    // rule: m4-battle-new §8 step 4 (Admiral boosts fighters, Paul 2026-11-27): a squadron's damage x (1 + its fleet Admiral's percent / 100); ships x 1
    private static double Boost(NU u) => u.Capital || u.B.FighterBoostPercent <= 0 ? 1.0 : 1.0 + u.B.FighterBoostPercent / 100.0;

    // ---------------------------------------------------------------- step 4b: damage applied

    private void ApplyDamage(int t)
    {
        var died = new List<NU>();
        foreach (var v in _u)
        {
            if (v.Recs.Count == 0) continue;
            v.LastHitT = t; // every record, deflected or not. rule: m4-battle-new §8 step 4b.1
            double shieldLost = 0, hullLost = 0;
            if (v.Capital)
            {
                foreach (var r in v.Recs)
                {
                    var row = _data.Weapon(r.Weapon);
                    if (v.Shield > 0)
                    {
                        bool laserBlocked = r.Weapon == WeaponKind.LaserCannon && !_np.LaserPenetratesShield;
                        double x = r.Damage * row.VsShield;
                        if (laserBlocked || x <= v.C.Deflection) { if (_log != null) Note("deflect", r.Attacker, v, r.Weapon.ToString()); continue; }
                        if (x <= v.Shield) { v.Shield -= x; shieldLost += x; }
                        else
                        {
                            double part = (x - v.Shield) / x; // the share of the shot that continues to the hull
                            hullLost += r.Damage * row.VsHull * part;
                            shieldLost += v.Shield; v.Shield = 0;
                        }
                    }
                    else hullLost += r.Damage * row.VsHull;
                }
                v.Hull -= hullLost;
            }
            else
            {
                foreach (var r in v.Recs)
                {
                    var row = _data.Weapon(r.Weapon);
                    double dmg = r.Damage * row.VsFighter;
                    if (row.FighterUsesManeuverRatio) dmg *= _m.ManeuverRatio(r.Attacker.C, v.C);
                    if (dmg <= 0) continue;
                    if (v.Shield > 0) { double take = Math.Min(v.Shield, dmg); v.Shield -= take; shieldLost += take; dmg -= take; }
                    if (dmg > 0) { v.Hull -= dmg; hullLost += dmg; }
                }
            }
            if (_log != null) foreach (var r in v.Recs) Note("damage", r.Attacker, v, r.Weapon.ToString());
            v.Recs.Clear();

            bool dead = v.Hull <= 0;
            // subsystem rolls: capital ships only, once per target per tick, on the totals. rule: m4-battle-new §8 step 4b.6
            if (v.Capital && _p.SubsystemRolls)
            {
                if (shieldLost > 0)
                {
                    double pct = v.C.ShieldPool > 0 ? 100.0 * shieldLost / v.C.ShieldPool : 0;
                    int i = _rng.NextInt(0, _np.ShieldRollSides - 1);
                    if (i < Math.Max(_np.ShieldGeneratorMinPercent, pct)) Bump(v, 0);
                }
                if (hullLost > 0 && !dead)
                {
                    double score = _rng.NextInt(0, _np.HullRollSides - 1) + 100.0 * hullLost / v.HullMax;
                    if (score > _p.SubsystemScoreAbove)
                    {
                        int idx = score <= _p.ShieldGeneratorUpTo ? 0 : score <= _p.WeaponsUpTo ? 1 : score <= _p.HoldBeamUpTo ? 2 : score <= _p.SubLightUpTo ? 3 : ObjectRegistry.HyperdriveCounter;
                        Bump(v, idx);
                    }
                }
            }
            if (dead) died.Add(v);
        }
        foreach (var v in died) Kill(v, UnitLossReason.Combat); // after all records of the tick, in id order
    }

    private void Bump(NU v, int idx)
    {
        int cap = idx == ObjectRegistry.HyperdriveCounter ? ClassicRates.HyperdriveComponents(v.B.Class) : _p.SubsystemCap;
        if (v.B.Hits[idx] < cap) v.B.Hits[idx]++;
    }

    private void Kill(NU u, UnitLossReason why)
    {
        if (u.State == St.Dead || u.State == St.Left) return;
        u.State = St.Dead;
        u.B.Alive = false; u.B.Left = false; u.B.Loss = why; u.B.LostAt = _t; u.B.Hull = u.Hull;
        _steps.Add(new UnitDestroyedStep(u.B, _t, why));
        Note("kill", u, null, why.ToString());
    }

    // ---------------------------------------------------------------- step 5: cooldowns, turn timers, shield regeneration

    private void CooldownsAndShields(int t)
    {
        foreach (var u in _u)
        {
            if (u.State == St.Dead || u.State == St.Left) continue;
            for (int i = 0; i < u.Cooldown.Length; i++) u.Cooldown[i] = Math.Max(0, u.Cooldown[i] - 1);
            u.TurnTimer = Math.Max(0, u.TurnTimer - 1);
            if (u.State == St.Hangar || u.State == St.Leaving) continue;
            if (t - u.LastHitT < _np.ShieldRegenPause) continue; // rule: m4-battle-new §9 (five seconds after the last hit)
            double hr = u.HullRatio, cap = u.C.ShieldPool * hr;
            if (u.Shield >= cap) continue; // above the cap after hull loss: not lowered, it just stops regenerating
            int gh = u.Capital ? Math.Min(u.B.Hits[0], 4) : 0;
            double inc = u.C.ShieldRegen * hr * ((4 - gh) / 4.0);
            u.Shield = Math.Min(cap, u.Shield + Math.Max(0, inc));
        }
    }

    // ---------------------------------------------------------------- step 6: fighters

    private void SquadronHousekeeping()
    {
        foreach (var u in _u)
        {
            if (u.Capital || u.State == St.Dead || u.State == St.Left) continue;
            var c = u.Carrier;
            bool carrierGone = c != null && c.State == St.Dead;
            if (!carrierGone) continue;
            // rule: m4-battle-new §10: a squadron whose carrier died before launch is lost; one riding a leaving carrier that died is lost;
            // a flying one carries on without a carrier (it docks at the end)
            if (u.State == St.Hangar || u.State == St.Leaving) Kill(u, UnitLossReason.NoBerth);
            else { u.Carrier = null; u.B.Carrier = 0; }
        }
    }

    // ---------------------------------------------------------------- step 7: retreat and end checks

    private List<Combatant> OwnList(Side s)
    {
        var l = new List<Combatant>();
        foreach (var u in _u) if (u.Side == s && OwnStrength(u)) l.Add(Cmb(u));
        return l;
    }

    private List<Combatant> VersusList(Side s)
    {
        var l = new List<Combatant>();
        foreach (var u in _u) if (u.Side == s && LiveTarget(u)) l.Add(Cmb(u));
        return l;
    }

    /// <summary>CombatStrength of a side against the other with the live battle state. rule: m4-battle-new §12.</summary>
    public double Strength(Side side) => _m.Strength(OwnList(side), VersusList(Other(side)));

    private bool RetreatAndEnd(int t, double[] low, int[] lowT)
    {
        // jumps complete: a ship leaves five seconds after the call; squadrons riding it go with it
        foreach (var u in _u)
            if (u.Capital && u.State == St.Jumping && t >= u.JumpEnd) Leave(u);
        foreach (var u in _u)
            if (!u.Capital && (u.State == St.Leaving || u.State == St.Jumping))
            {
                bool carrierLeft = u.State == St.Leaving && u.Carrier != null && u.Carrier.State == St.Left;
                if (carrierLeft || (u.State == St.Jumping && t >= u.JumpEnd)) Leave(u);
            }

        // a held ship whose hold has ended (holder dead or gone, Hold beam hit) tries again: another free Hold beam ship may hold it, else it jumps;
        // with its hyperdrive knocked out meanwhile it is destroyed like any non-jumping ship of a retreating side. rule: m4-retreat-damage-repair §6, §2 (1)
        foreach (var u in _u)
        {
            if (u.HeldBy == null || u.State != St.Active || HoldValid(u)) continue;
            u.HeldBy = null;
            if (!HyperdriveOk(u)) { Kill(u, UnitLossReason.NoHyperdrive); continue; }
            if (TryHold(u)) continue;
            StartJump(u, "released");
        }

        double[] str = new double[2];
        foreach (var s in Sides) str[I(s)] = Strength(s);

        // morale retreat. rule: m4-battle-new §11.2 (ratio only when the enemy has strength; own = 0 against enemy > 0 retreats); §11.6: it is the ships that
        // run. The squadrons of the planet stay and fight on, and with no ship beside them they never run
        foreach (var s in Sides)
        {
            if (_decided[I(s)] || ShipsLive(s) == 0) continue;
            double own = str[I(s)], enemy = str[I(Other(s))];
            if (!(enemy > 0 && own / enemy < _np.RetreatThreshold)) continue;
            if (CanRetreat(s, basedStay: _np.BasedSquadronsFight) is { } r) { Refuse(s, r); continue; }
            ExecuteRetreat(s, basedStay: _np.BasedSquadronsFight);
        }

        // stalemate. rule: m4-battle-new §11.4; §11.6: at equal strength (neither can hurt the other) the side with based squadrons holds its planet and only
        // the other one is flagged; based squadrons left behind by their ships are flagged like a side that has not retreated yet
        for (int s = 0; s < 2; s++)
        {
            double rounded = Math.Floor(str[s] / _np.StalemateRounding + 0.5) * _np.StalemateRounding;
            if (rounded < low[s]) { low[s] = rounded; lowT[s] = t; }
        }
        if ((t - lowT[0] >= _np.StalemateSeconds && t - lowT[1] >= _np.StalemateSeconds) || t >= _np.TickCap)
        {
            var flagged = new List<Side>();
            bool basedC = BasedStand(Side.Collective), basedH = BasedStand(Side.Hand);
            double strC = str[I(Side.Collective)], strH = str[I(Side.Hand)];
            if (strC < strH || (strC == strH && !(basedC && !basedH))) flagged.Add(Side.Collective);
            if (strH < strC || (strC == strH && !(basedH && !basedC))) flagged.Add(Side.Hand);
            bool Done(Side s) => _decided[I(s)] && !(s == Side.Collective ? basedC : basedH);
            var can = flagged.Select(s => Done(s) ? (RetreatRefusal?)RetreatRefusal.NoDestination : CanRetreat(s)).ToList();
            for (int k = 0; k < flagged.Count; k++)
            {
                var s = flagged[k];
                if (Done(s) || !InBattle(s)) continue;
                if (can[k] is { } r)
                {
                    Refuse(s, r);
                    foreach (var u in _u.Where(x => x.Side == s && (x.State == St.Active || x.State == St.Hangar || x.State == St.Jumping || x.State == St.Leaving)).ToList())
                        Kill(u, UnitLossReason.Stalemate);
                }
                else ExecuteRetreat(s);
            }
        }

        // end: a side has no live ships (none on the field, none jumping) and no based squadron. Carried squadrons without ships count for nothing. rule: m4-battle-new §11.5, §11.6
        return !InBattle(Side.Collective) || !InBattle(Side.Hand);
    }

    private void Leave(NU u)
    {
        u.State = St.Left; u.B.Alive = false; u.B.Left = true; u.B.Hull = u.Hull;
        Note("left", u, null, "");
    }

    /// <summary>
    /// Retreat executed once per side: ships with a working hyperdrive become jumping (hittable for 5 s, then gone), the others are destroyed; squadrons
    /// riding a leaving ship go with it, one with a hyperdrive jumps alone, the rest take a free berth on a leaving ship (fighter_capacity minus the
    /// squadrons already aboard) in id order, else are destroyed. rule: m4-battle-new §11.3; m4-retreat-damage-repair §2.
    /// <paramref name="elusiveOnly"/>: the same for the side's Elusive units only; the side is not decided and fights on. rule: m4-battle-classic §1.3.
    /// <paramref name="basedStay"/>: only the ships and what they carry leave; the squadrons of the planet stay and fight on. rule: m4-battle-new §11.6.
    /// </summary>
    private void ExecuteRetreat(Side side, bool elusiveOnly = false, bool basedStay = false)
    {
        if (!elusiveOnly) _decided[I(side)] = true;
        var leaving = new List<NU>();
        foreach (var u in _u)
        {
            if (u.Side != side || !u.Capital || u.State != St.Active || (elusiveOnly && !u.B.Elusive)) continue;
            if (!HyperdriveOk(u)) { Kill(u, UnitLossReason.NoHyperdrive); continue; } // left behind (DEFAULT, open question 8)
            if (TryHold(u)) continue; // held by an enemy Hold beam: stays on the field and fights on. rule: m4-retreat-damage-repair §6
            u.State = St.Jumping; u.JumpEnd = _t + _np.JumpSeconds; leaving.Add(u); Note("jump", u, null, "");
        }
        var free = new Dictionary<int, int>(); // lookup only; read through `leaving`
        foreach (var c in leaving)
            free[c.Id] = c.C.FighterSquadrons - _u.Count(q => !q.Capital && q.Side == side && q.Carrier == c && q.State != St.Dead && q.State != St.Left);
        foreach (var q in _u)
        {
            if (q.Side != side || q.Capital || !(q.State == St.Hangar || q.State == St.Active) || (elusiveOnly && !q.B.Elusive) || (basedStay && Based(q))) continue;
            if (q.Carrier != null && q.Carrier.State == St.Jumping) { q.State = St.Leaving; continue; } // keeps its own berth
            if (q.Carrier != null && q.Carrier.HeldBy != null) continue; // stays with its held carrier (DEFAULT). rule: m4-retreat-damage-repair §6
            if (q.C.Hyperdrive > 0)
            {
                q.State = St.Jumping; q.JumpEnd = _t + _np.JumpSeconds; q.B.JumpedAlone = true; q.B.Carrier = 0; q.Carrier = null; Note("jump", q, null, "alone");
                continue;
            }
            var berth = leaving.FirstOrDefault(c => free[c.Id] > 0);
            if (berth != null)
            {
                free[berth.Id]--; q.State = St.Leaving; q.Carrier = berth; q.B.NewCarrier = berth.B.ObjectId; q.B.Carrier = berth.B.ObjectId;
                continue;
            }
            Kill(q, UnitLossReason.NoBerth);
        }
        _steps.Add(elusiveOnly ? new ElusiveLeftStep(side, _t) : new SideRetreatedStep(side, _t));
    }

    // ---------------------------------------------------------------- the end: docking and result

    /// <summary>
    /// At the end, squadrons still in the battle: a side with ships keeps each squadron of at least 6 craft (docked on its carrier if alive, else on
    /// the lowest-id friendly carrier with a free berth, else lost; based squadrons stay based); a side with no ships loses those that came with a
    /// carrier, and with BasedSquadronsFight off the based ones too. rule: m4-battle-new §10, §11.6.
    /// </summary>
    private void FinishSquadrons()
    {
        foreach (var s in Sides)
        {
            bool hasShips = ShipsLive(s) > 0;
            var squads = _u.Where(q => q.Side == s && !q.Capital && (q.State == St.Active || q.State == St.Hangar)).ToList();
            if (!hasShips) foreach (var q in squads) if (!(_np.BasedSquadronsFight && Based(q))) Kill(q, UnitLossReason.NoBerth);
            squads.RemoveAll(q => q.State == St.Dead);
            var carriers = _u.Where(c => c.Side == s && AliveShip(c) && c.C.FighterSquadrons > 0).ToList();
            var free = new Dictionary<int, int>(); // lookup only
            foreach (var c in carriers)
                free[c.Id] = c.C.FighterSquadrons - squads.Count(q => q.Carrier == c && Craft(q) >= _np.SquadronSurvivalCraft);
            foreach (var q in squads)
            {
                if (Craft(q) < _np.SquadronSurvivalCraft) { Kill(q, UnitLossReason.Combat); continue; }
                if (q.Carrier != null || !q.HadCarrier) continue; // docks on its own carrier, or was based and stays based
                var c = carriers.FirstOrDefault(x => free[x.Id] > 0);
                if (c == null) { Kill(q, UnitLossReason.NoBerth); continue; }
                free[c.Id]--; q.Carrier = c; q.B.Carrier = c.B.ObjectId; q.B.NewCarrier = c.B.ObjectId;
            }
        }
    }

    private ClassicBattleResult Finish()
    {
        foreach (var u in _u) { u.B.Hull = u.Hull; u.B.Shield = u.Shield; }
        bool aliveA = InBattle(Side.Collective), aliveE = InBattle(Side.Hand); // a based squadron that lives holds the field. rule: m4-battle-new §11.6
        bool retA = _u.Any(u => u.Side == Side.Collective && u.B.Left), retE = _u.Any(u => u.Side == Side.Hand && u.B.Left);
        BattleOutcome Outcome(bool alive, bool otherAlive, bool retreated) =>
            alive && !otherAlive ? BattleOutcome.Victorious
            : !alive && otherAlive ? (retreated ? BattleOutcome.Retreated : BattleOutcome.Annihilated)
            : BattleOutcome.Indecisive;
        int Lost(Side s) => _u.Count(u => u.Side == s && u.B.Destroyed);
        int Survived(Side s) => _u.Count(u => u.Side == s && !u.B.Destroyed);
        return new ClassicBattleResult
        {
            Seconds = _t,
            CollectiveOutcome = Outcome(aliveA, aliveE, retA), HandOutcome = Outcome(aliveE, aliveA, retE),
            CollectiveLosses = Lost(Side.Collective), HandLosses = Lost(Side.Hand),
            CollectiveSurvivors = Survived(Side.Collective), HandSurvivors = Survived(Side.Hand),
            CollectiveRetreated = retA, HandRetreated = retE,
            Draws = _rng.Draws,
            Steps = _steps,
        };
    }
}
