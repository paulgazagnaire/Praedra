namespace Praedra.Core.SpaceBattle;

/// <summary>What a side last knew of an enemy. rule: m7-space-battle §13.6</summary>
internal struct LastSeen
{
    public Motion M;
    public int Tick;
    /// <summary>It is drawn: the enemy is out of sight and its place has not been seen empty.</summary>
    public bool Shown;
    /// <summary>It has been seen, and not seen to be destroyed.</summary>
    public bool Known;
}

/// <summary>This part: who sees whom, what each side may know, and the end. rule: m7-space-battle §13, §15, §16.7</summary>
public sealed partial class SpaceBattle
{
    private const int AllSides = 7, TruthOnly = 4; // who an event is for: 1 the Hand, 2 the Collective, 4 the log and the film

    /// <summary>The sight rule of this field; the screen asks it for outlines. rule: m7-space-battle §13.2, §17.4</summary>
    public Sight Sight { get; }
    /// <summary>Null while the battle goes on.</summary>
    public SpaceResult? Result { get; private set; }
    /// <summary>The tick in which a side first saw an enemy, and in which it first fired; -1 for never.</summary>
    public int[] FirstSight { get; } = { -1, -1 };
    public int[] FirstShot { get; } = { -1, -1 };

    private readonly LastSeen[][] _marks = { Array.Empty<LastSeen>(), Array.Empty<LastSeen>() };
    private readonly List<(SpaceEvent E, int For)> _events = new(); // of the tick that is running
    private readonly List<(SpaceEvent E, int For)>[] _kept = { new(), new(), new() };
    private bool _keepEvents;
    private readonly int[] _couldHurt = new int[2]; // by side: the last tick in which it could hurt an enemy, wherever the two were
    private int _couldMeet;                         // the last tick in which somebody could hurt an enemy that it had in reach or could still get to

    private static int Bit(int side) => 1 << side;
    /// <summary>Its own side, and the log.</summary>
    private static int Own(SpaceShip s) => Bit(s.Side) | TruthOnly;
    /// <summary>Every side that sees it, and the log.</summary>
    private static int Seers(SpaceShip s) => s.SeenBy | Bit(s.Side) | TruthOnly;

    /// <summary>A ship is still there and this side sees it; its own ships it always sees.</summary>
    private static bool Seen(int side, SpaceShip x) => !x.Gone && (x.Side == side || (x.SeenBy >> side & 1) != 0);

    private void Tell(SpaceEvent e, int who) => _events.Add((e, who));

    private void CloseTick()
    {
        Log?.StepLine(this, _events.Where(e => (e.For & TruthOnly) != 0).Select(e => e.E));
        if (_keepEvents) foreach (var e in _events) for (int k = 0; k < 3; k++) if ((e.For >> k & 1) != 0) _kept[k].Add(e);
        _events.Clear();
    }

    /// <summary>What happened since the last call, as far as this side may know it; null = everything. Only in a battle created with events. rule: m7-space-battle §17.2</summary>
    public IReadOnlyList<SpaceEvent> DrainEvents(int? side = null)
    {
        var list = _kept[side ?? 2];
        var all = list.Select(e => e.E).ToArray();
        list.Clear();
        return all;
    }

    /// <summary>Both sides look round. rule: m7-space-battle §13, §Tick order 4</summary>
    private void Look()
    {
        CountFleets();
        bool fog = Data.Params.Fog;
        var eyes = new Eye[_units.Length]; var crossed = new List<SpaceShip>();
        foreach (var s in _units)
        {
            if (!s.Out) { s.InGas = false; continue; }
            eyes[s.Id] = Sight.From(s.Class, s.M.Xmm, s.M.Ymm);
            bool gas = eyes[s.Id].OwnClouds != 0;
            if (gas != s.InGas && (Tick > 0 || gas)) crossed.Add(s);
            s.InGas = gas;
        }
        for (int side = 0; side < 2; side++)
        {
            // everybody has seen where the others came out of the Deep; only the defender of a place was there before: its attackers have to find it. In a chase everybody knows it. rule: m7-space-battle §13.6
            // Who comes for a ship in its dock knows the dock. rule: m7-space-battle §31.8. And where the defender has his lamps on, he is seen from the Deep like everybody. rule: m7-space-battle §13.6, §31.1
            if (_marks[side].Length == 0) _marks[side] = _units.Select(x => x.Side == side || x.Squadron != null || x.InDeep || (fog && Scene.Attacker == side && !Scene.LampsOn && Scene.HotSide < 0 && !(Scene.Task is { Kind: SpaceTaskKind.Raid } raid && raid.Ships.Contains(x.Id))) ? default : new LastSeen { M = x.M, Tick = Tick, Shown = true }).ToArray();
            foreach (var x in _units)
            {
                if (x.Gone) continue;
                if (x.Side == side) { x.SeenBy |= Bit(side); continue; }
                bool plain = x.Out && (!fog || _allSeen || InBeam(x) || Trespasses(x) || Exposed(x)), fire = false, lit = Lit(x); // (Lit: §31.7) rule: m7-space-battle §22.4, §27.4, §31.9, §19.10
                foreach (var s in _units)
                {
                    if (plain || !x.Out) break;
                    if (!s.Out || s.Side != side) continue;
                    plain = Sight.Sees(ToSee(x, eyes[s.Id]), x.Class, x.M);
                    fire |= !plain && (Tick <= x.FiredUntil || x.JumpAt >= 0 || Shines(x)) && Sight.SeesFire(eyes[s.Id], x.Class, x.M); // a jump drive that counts down shines as guns do. rule: m7-space-battle §13.5, §19.4
                }
                bool stop = !plain && Tick <= x.ShownUntil, now = plain || fire || stop, before = (x.SeenBy & Bit(side)) != 0;
                if (lit && !plain && fire && Tick > x.FiredUntil && x.JumpAt < 0) x.LitSeen++;
                x.ShownByFire = !plain && fire; x.ShownByStop = stop && !fire;
                x.SeenBy = now ? x.SeenBy | Bit(side) : x.SeenBy & ~Bit(side);
                if (now) { _marks[side][x.Id] = new LastSeen { M = x.M, Tick = Tick, Known = true }; if (FirstSight[side] < 0) FirstSight[side] = Tick; }
                else if (before) _marks[side][x.Id].Shown = x.Squadron == null; // a squadron is long somewhere else: it leaves no mark. rule: m7-space-battle §14.12
                if (now != before) Tell(new SightChanged(Tick, side, x.Id, now), Bit(side) | TruthOnly);
                if (now && !before && x.JumpAt >= 0) Tell(new ShipJumps(Tick, x.Id, x.JumpAt), Bit(side));
            }
            // a mark goes when its place is seen and nobody is there. rule: m7-space-battle §13.6
            for (int i = 0; i < _ships.Length; i++)
                if (_marks[side][i].Shown && _units.Any(s => s.Out && s.Side == side && Sight.Sees(eyes[s.Id], _marks[side][i].M.Xmm, _marks[side][i].M.Ymm))) _marks[side][i].Shown = false;
            if (fog) Listen(side, eyes);
        }
        foreach (var s in crossed) Tell(new GasChanged(Tick, s.Id, s.InGas), Seers(s)); // told when both have looked: whoever goes out of sight as it flies in is not told of. rule: m7-space-battle §17.2
    }

    /// <summary>In a chase the drives of the hunted shine until they are cold, and those of the hunters for as long: they have just come out of the Deep behind them. A rock hides it. In a battle of the campaign the drive of a ship that leaves shines too: it charges. So does that of a ship an escort is about, in any battle. rule: m7-pursuit §C4, m7-campaign-battles §Who runs, m7-space-battle §31.7</summary>
    private bool Shines(SpaceShip x) => x.Squadron == null && (Scene.HotSide >= 0 && Tick < Data.Params.HotDriveTicks || (Scene.Charges || Guarded(x)) && Retreats(x) && CannotLeave(x) == null);
    /// <summary>The same for a ship an escort is about, and it notes since when: the card of a lost battle tells it. rule: m7-space-battle §31.7</summary>
    private bool Lit(SpaceShip x)
    {
        if (!(x.Out && Guarded(x) && Shines(x))) { x.LitAt = -1; x.LitSeen = 0; return false; }
        if (x.LitAt < 0) x.LitAt = Tick; return true;
    }
    private bool Guarded(SpaceShip x) => Data.Params.GuardedShine && Scene.Task is { Kind: SpaceTaskKind.Escort } task && task.Ships.Contains(x.Id);

    // ---- the end. rule: m7-space-battle §15

    /// <summary>Its guns can do something to this ship now, wherever the two are.</summary>
    internal bool CanHurt(SpaceShip s, SpaceShip t, bool engines = true) => HurtsFrom(s, t, engines) > 0;

    /// <summary>As <see cref="CanHurt"/>, but with the target's shield up again, if its generator still works: so it meets the hunters. rule: m7-pursuit §C1</summary>
    internal bool CanHurtRested(SpaceShip s, SpaceShip t) => HurtsRestedFrom(s, t) > 0;
    /// <summary>
    /// Nobody of these who ran can do anything to any of those who come after them, with the hunters' shields up again: neither with guns (bare engines alone never win a battle, m7-space-battle §15.3) nor with
    /// their squadrons, which take no shield down (§14.11): they count before a hunter whose shield is broken for good, bombers always and the others when it has no armour. rule: m7-pursuit §C7
    /// </summary>
    internal bool Harmless(IReadOnlyList<SpaceShip> ran, IReadOnlyList<SpaceShip> hunters, IReadOnlyList<SpaceClass> wings) =>
        !ran.Any(s => hunters.Any(t => HurtsFrom(s, t, false, ShieldsRested(t)) > 0)) && hunters.Where(t => !ShieldsRested(t)).All(t => t.Class.Armoured && !wings.Any(f => f.Fighter!.Bomber) || wings.Count == 0);
    /// <summary>This side has been hunted down here and can only run: nothing it has can hurt anybody. For what the screen says at the start of a chase, here or on the map. rule: m7-pursuit §C7</summary>
    public bool OnlyFlees(int side) => Scene.HotSide == side && Harmless(_ships.Where(s => !s.Gone && s.Side == side).ToList(), _ships.Where(s => !s.Gone && s.Side != side).ToList(), _fighters.Where(f => !f.Gone && f.Side == side).Select(f => f.Class).ToList());
    /// <summary>The longest reach of its guns that can do something to this ship then; 0 when none can.</summary>
    internal int HurtsRestedFrom(SpaceShip s, SpaceShip t) => HurtsFrom(s, t, true, ShieldsRested(t));
    /// <summary>Its shield comes up again when it has rested: there is one, and its generator works. rule: m7-pursuit §C1</summary>
    internal static bool ShieldsRested(SpaceShip t) => t.Hits(SpaceSystem.ShieldGen) < SpaceDamage.Broken && SpaceDamage.ShieldCap(t.Class, t.Hull) > 0;

    /// <summary>The longest reach of its guns that can do something to this ship now; 0 when none can.</summary>
    private int HurtsFrom(SpaceShip s, SpaceShip t, bool engines = true) => HurtsFrom(s, t, engines, t.Shield > 0);
    private int HurtsFrom(SpaceShip s, SpaceShip t, bool engines, bool shield)
    {
        int reach = 0;
        foreach (var b in s.Class.Batteries)
            if (b.ReachMm > reach && SpaceDamage.ShellsLeft(b.Shells, s.Hits(SpaceSystem.Weapons)) > 0 && SpaceDamage.Worth(Data.Weapon(b.Gun), Shot(s, b), t.Class, shield, engines && Bare(t)) > 0) reach = b.ReachMm;
        return reach;
    }

    /// <summary>It can still fly to this enemy, or has it in reach; or both drift, and it will have. One that flies comes to it only to hurt it, and then that one counts. rule: m7-space-battle §15.2</summary>
    private static bool Meets(SpaceShip s, SpaceShip t)
    {
        long x = t.M.Xmm - s.M.Xmm, y = t.M.Ymm - s.M.Ymm, reach = s.Class.LongReachMm;
        if (!s.EnginesOut || SpaceMath.Length(x, y) <= reach) return true;
        if (!t.EnginesOut) return false;
        long vx = t.M.VX - s.M.VX, vy = t.M.VY - s.M.VY, v = SpaceMath.Length(vx, vy);
        return v > 0 && x * vx + y * vy < 0 && Math.Abs(x * vy - y * vx) / v <= reach;
    }

    /// <summary>The side that has nothing left that could hurt an enemy, wherever they stand, while the other side has. Null = none. rule: m7-space-battle §15.3</summary>
    public int? Helpless { get; private set; }

    private void CheckEnd()
    {
        if (!Data.Params.Guns) return; // flights alone have no end
        bool hand = Fights(0), collective = Fights(1);
        if (_units.All(s => s.Side == 0) || _units.All(s => s.Side == 1)) return; // one side alone from the start: a scene for tests
        if (Scene.Task is { } task && task.Over(_ships))
        {
            // the last of them has jumped, is lost or cannot leave any more, or the raiders are home: that is what they came for, whoever is still here. rule: m7-space-battle §31.7, §31.8
            Finish(task.Stands(_ships), SpaceEndReason.Task);
            return;
        }
        if (!hand || !collective)
        {
            int winner = hand ? 0 : collective ? 1 : SankTheLast(0) ? 0 : SankTheLast(1) ? 1 : -1;
            // squadrons that can do nothing to a ship any more leave the field. rule: m7-space-battle §14.11
            foreach (var f in _fighters) if (!f.Gone && f.Side != winner) { f.GotAway = true; Tell(new ShipGotAway(Tick, f.Id), AllSides); }
            // the last one of the side that has lost has left: it has given up the field. rule: m7-space-battle §19.5
            bool left = _ships.Any(s => s.Left && s.Tally.GoneAt == Tick && !(s.Side == 0 ? hand : collective));
            Finish(winner, left ? SpaceEndReason.Left : SpaceEndReason.Destroyed);
            return;
        }
        if (LetsThemGo()) return; // rule: m7-space-battle §19.11
        // bare engines alone never win a battle. rule: m7-space-battle §15.2, §15.3
        foreach (var s in _ships)
            foreach (var t in _ships)
                if (!s.Gone && !t.Gone && s.Side != t.Side && (_couldHurt[s.Side] < Tick || _couldMeet < Tick) && Beats(s, t)) { _couldHurt[s.Side] = Tick; if (Meets(s, t)) _couldMeet = Tick; }
        for (int side = 0; side < 2; side++) if (!GaveUp(side) && Reserve(side).Any(s => _ships.Any(t => t.Side != side && (!t.Gone || t.InDeep) && Beats(s, t)))) { _couldHurt[side] = Tick; if (!Shut) _couldMeet = Tick; } // it comes, unless a field keeps it out for good. rule: m7-space-battle §21.6, §32.4
        for (int side = 0; side < 2; side++) if (Strikes(side)) _couldHurt[side] = _couldMeet = Tick; // squadrons get to anybody. rule: m7-space-battle §14.11
        if (!HasShip(0) || !HasShip(1)) _couldHurt[0] = _couldHurt[1] = Tick; // squadrons alone make no enemy helpless: they win only when his last ship is gone. rule: m7-space-battle §14.11
        int? helpless = Data.Params.HelplessTicks == 0 ? null : _couldHurt[0] < Tick && _couldHurt[1] == Tick ? 0 : _couldHurt[1] < Tick && _couldHurt[0] == Tick ? 1 : null;
        if (helpless != Helpless)
        {
            if (Helpless is int was) Tell(new SideHelpless(Tick, was, false), AllSides);
            if (helpless is int now) Tell(new SideHelpless(Tick, now, true), AllSides);
            Helpless = helpless;
        }
        for (int side = 0; side < 2 && Data.Params.HelplessTicks > 0; side++)
        {
            if (!HelplessCounts(side)) continue;
            // whoever is kept here has not got away. rule: m7-space-battle §21.5
            _helplessHeld[side] = _couldHurt[side] == Tick ? 0 : _helplessHeld[side] + (IsKept(side) ? 1 : 0);
            if (HelplessFor(side) < Data.Params.HelplessTicks || _couldHurt[1 - side] != Tick || IsKept(side) || ShotToTheEnd(side)) continue; // IsKept: it can also be caught in the added time (QA-238)
            foreach (var s in _units) if (!s.Gone && s.Side == side) { s.GotAway = true; Tell(new ShipGotAway(Tick, s.Id), AllSides); }
            Finish(Scene.Task?.Stands(_ships) ?? 1 - side, SpaceEndReason.Helpless);
            return;
        }
        if (Tick - _couldMeet >= Data.Params.NoFightTicks)
        {
            // who lost less has won. rule: m7-space-battle §15.2
            int Lost(int side) => _units.Where(s => s.Fate == ShipFate.Destroyed && s.Side == side).Sum(s => s.Class.Cost);
            Finish(Scene.Task?.Stands(_ships) ?? Math.Sign(Lost(0) - Lost(1)) switch { < 0 => 0, > 0 => 1, _ => -1 }, SpaceEndReason.Losses); // nobody can stop them any more. rule: m7-space-battle §31.7
        }
        else if (Tick >= Data.Params.TickCap) Finish(Scene.Task?.Stands(_ships) ?? -1, SpaceEndReason.Cap);
    }

    private readonly SortedDictionary<(int Ship, int Enemy, bool Behind), (int All, int Chosen)> _weak = new();

    /// <summary>Counts the big enemies that stand where a ship has few guns. Nothing in the battle asks for it. rule: m7-space-battle §15.6</summary>
    private void CountWeakSides()
    {
        foreach (var s in _ships)
        {
            if (s.Gone || s.Class.Small || s.Shield > 0) continue;
            int most = Enum.GetValues<GunArc>().Max(a => GunsOn(s.Class, a));
            foreach (var x in _ships)
            {
                if (x.Side == s.Side || x.Gone || x.Class.Small || Apart(s.M, x.M) > x.Class.LongReachMm) continue;
                var arc = ArcTo(s.Fighting, s.M, x.Fighting, x.M);
                if (GunsOn(s.Class, arc) >= most) continue;
                var n = _weak.GetValueOrDefault((s.Id, x.Id, arc == GunArc.Stern));
                _weak[(s.Id, x.Id, arc == GunArc.Stern)] = (n.All + 1, n.Chosen + (TurnsAsItMust(s, x.Id) ? 0 : 1));
            }
        }
    }

    private static int GunsOn(SpaceClass c, GunArc arc) => c.Batteries.Where(b => b.Arc == arc && b.Gun != GunKind.Ciws).Sum(b => b.Shells);

    /// <summary>All that went on against ships of this side, by id. For the card at the end. rule: m7-space-battle §15.6</summary>
    public IEnumerable<WeakSide> WeakSidesOf(int side)
    {
        foreach (var (at, ticks) in _weak.Where(w => _ships[w.Key.Ship].Side == side))
        {
            var c = _ships[at.Ship].Class;
            int most = Enum.GetValues<GunArc>().Max(a => GunsOn(c, a)), beside = Math.Max(GunsOn(c, GunArc.Port), GunsOn(c, GunArc.Starboard));
            bool ahead = !at.Behind && beside == most; // a ship that fights side on is weak at the bow
            yield return new WeakSide(at.Ship, at.Enemy, at.Behind, ticks.All, GunsOn(c, at.Behind ? GunArc.Stern : ahead ? GunArc.Bow : GunArc.Port), most) { Ahead = ahead, Chosen = ticks.Chosen };
        }
    }

    /// <summary>It has a ship, or a squadron that can still hurt one, and does: after its last ship its squadrons have <see cref="SpaceParams.NoFightTicks"/> from one torpedo to the next, and the last ones still strike. Whoever waits in the Deep
    /// behind an enemy field cannot save it. rule: m7-space-battle §14.11, §15.1, §21.6</summary>
    private bool Fights(int side) => HasShip(side) || Reserve(side).Any() && !GaveUp(side) && !Shut || Strikes(side) && Tick - LastBlow(side) < Data.Params.NoFightTicks || HasShip(1 - side) && _inAir.Any(v => _units[v.Shooter] is { Class.Fighter: not null } f && f.Side == side && v.Gun == GunKind.Torpedo);

    /// <summary>Its own ships were gone before the enemy's last one, or it never had any, and a squadron of it is still there: it was the squadrons that sank that one. rule: m7-space-battle §14.11</summary>
    private bool SankTheLast(int side) => _fighters.Any(f => !f.Gone && f.Side == side) && LastShip(side) < LastShip(1 - side);

    private int LastShip(int side) => _ships.Where(s => s.Side == side).Select(s => s.Tally.GoneAt).DefaultIfEmpty(-1).Max();

    /// <summary>It can hurt nobody any more, but one of its ships is being shot to pieces: that is seen to its end first, for a while. rule: m7-space-battle §15.3 (QA-238)</summary>
    private bool ShotToTheEnd(int side) => ShotFor(side) > 0;

    /// <summary>For so many ticks more it goes on because of the last hit on this side; 0 or less = no hit keeps it going. rule: m7-space-battle §15.3 (QA-238)</summary>
    private int ShotFor(int side) => Math.Min(Data.Params.HelplessMostTicks - HelplessFor(side), Data.Params.ShotToEndTicks - (Tick - _ships.Where(s => !s.Gone && s.Side == side).Select(s => s.LostHullAt).DefaultIfEmpty(int.MinValue / 2).Max()));

    /// <summary>So long it could hurt nobody, without the time in which it was kept. rule: m7-space-battle §15.3, §21.5</summary>
    private int HelplessFor(int side) => Tick - _couldHurt[side] - _helplessHeld[side];

    /// <summary>What both sides are told: the ticks until that side has lost, or that it is over when the hits stop. rule: m7-space-battle §15.3</summary>
    private (int In, bool WithTheHits) HelplessEnds()
    {
        if (Helpless is not int side || !HelplessCounts(side) || IsKept(side)) return (-1, false);
        int left = Data.Params.HelplessTicks - HelplessFor(side);
        return Result == null && ShotFor(side) > Math.Max(left, 0) ? (-1, true) : (Math.Max(-1, left), false);
    }

    private bool HasShip(int side) => _ships.Any(s => !s.Gone && s.Side == side);

    /// <summary>The tick in which it lost its last ship, or in which a squadron of it dropped torpedoes after that. Now, when it never had a ship.</summary>
    private int LastBlow(int side) => _ships.Any(s => s.Side == side)
        ? Math.Max(LastShip(side), _fighters.Where(f => f.Side == side).Max(f => f.Squadron!.DroppedAt)) : Tick;

    /// <summary>Whether a side has lost once it could hurt nobody for long enough. rule: m7-space-battle §15.3</summary>
    private bool HelplessCounts(int side)
    {
        if (side == Scene.HotSide) return false; // the hunted have not got away before they have jumped. rule: m7-pursuit §C4
        if (side == Scene.Runs && _ships.Any(s => !s.Gone && s.Side == side && s.Hits(SpaceSystem.Jump) < SpaceDamage.Broken)) return false; // nor has whoever had no weapon to begin with, as long as one of them can jump. rule: m7-campaign-battles §Alone among enemies
        return side != Scene.Task?.Side && Data.Params.HelplessTicks > 0; // nor have the ships that are guarded. rule: m7-space-battle §31.7
    }

    /// <summary>Nothing this side has can do anything to any enemy as they are now; bare engines alone never win a battle. rule: m7-space-battle §15.3, m7-campaign-battles §Alone among enemies</summary>
    public bool IsHelpless(int side) => !Strikes(side) && !_ships.Any(s => !s.Gone && s.Side == side && _ships.Any(t => !t.Gone && t.Side != side && Beats(s, t)));

    private bool Beats(SpaceShip s, SpaceShip t) => HurtsFrom(s, t, false, Shielded(t)) > 0;

    /// <summary>It has a shield, or will have one as soon as it fights: whoever could only hurt it because it is still cold has lost all the same, two Mules do not win against two Mandates. rule: m7-space-battle §12.12, §15.3</summary>
    private static bool Shielded(SpaceShip t) => t.Shield > 0 || t.WarmAt < 0 && t.Hits(SpaceSystem.ShieldGen) < SpaceDamage.Broken && SpaceDamage.ShieldCap(t.Class, t.Hull) > 0;

    /// <summary>
    /// It has a bomber with torpedoes, or one that can take on new ones, and there is a ship without a shield for them: no squadron ever takes a shield down. Or a squadron whose guns hurt a ship that nobody
    /// covers. rule: m7-space-battle §14.11, §14.16
    /// </summary>
    private bool Strikes(int side) => _fighters.Any(f => !f.Gone && f.Side == side && f.Class.Fighter!.Bomber && (f.Squadron!.Torpedoes > 0 || Data.Params.DockRearms && Haven(f) != null)) && _ships.Any(s => !s.Gone && s.Side != side && !Shielded(s))
        || _fighters.Length > 0 && _ships.Any(s => !s.Gone && s.Side != side && Uncovered(s, null) && _fighters.Any(f => !f.Gone && f.Side == side && HurtsFrom(f, s, false, false) > 0));

    private void Finish(int winner, SpaceEndReason reason, bool letGo = false)
    {
        Result = new SpaceResult(winner, reason, Tick) { LongestSilence = _longestSilence, LetGo = letGo };
        Tell(new BattleEnded(Tick, winner, reason), AllSides);
    }
}

/// <summary>How a battle ended. Winner 0 the Hand, 1 the Collective, -1 nobody. rule: m7-space-battle §15.3</summary>
public sealed record SpaceResult(int Winner, SpaceEndReason Reason, int Tick)
{
    /// <summary>The longest time without a shot while somebody had an enemy in reach.</summary>
    public int LongestSilence { get; init; }
    /// <summary>The winner let those who ran go before they had left. rule: m7-space-battle §19.11</summary>
    public bool LetGo { get; init; }
}

/// <summary>
/// A big enemy stood on a side of a ship on which that one has fewer guns than on its best side, in reach of its own guns and while the shield of the ship was down: beside it, behind
/// it, or in front of it when that one fights side on. For so many ticks in the whole battle; so many of its guns that hurt a shield bear there, and so many on its best side. rule: m7-space-battle §15.6
/// </summary>
public sealed record WeakSide(int Ship, int Enemy, bool Behind, int Ticks, int Guns, int Of)
{
    public bool Ahead { get; init; }
    /// <summary>Of these ticks those in which the ship was free to turn: not told to fly off, not without engines, not at that very enemy. rule: m7-space-battle §15.7 (Few guns)</summary>
    public int Chosen { get; init; }
}

/// <summary>What one ship did and took. Shells are counted, damage is in thousandths of a point. rule: m7-space-battle §15.3</summary>
public sealed class SpaceTally
{
    public int Fired { get; internal set; }
    public int Hit { get; internal set; }
    /// <summary>Of its hits, those that struck an enemy they were not meant for; and besides, those that struck its own side. rule: m7-space-battle §12.15</summary>
    public int Strays { get; internal set; }
    /// <summary>Shells of it that a ship of its own side stopped: they do nothing (order 169), they are only lost. rule: m7-space-battle §12.17</summary>
    public int OwnHits { get; internal set; }
    /// <summary>Ticks in which a turret of it was ready and a friend stood in its line. rule: m7-space-battle §11.9</summary>
    public int Held { get; internal set; }
    public int Bounced { get; internal set; }
    public int TakenByRock { get; internal set; }
    public int OnWreck { get; internal set; }
    public long ShieldDone { get; internal set; }
    public long HullDone { get; internal set; }
    public long ShieldTaken { get; internal set; }
    public long HullTaken { get; internal set; }
    public int Kills { get; internal set; }
    /// <summary>Shields of others that its shells brought down to nothing.</summary>
    public int ShieldsBroken { get; internal set; }
    /// <summary>Hits on the engines of others.</summary>
    public int EngineHits { get; internal set; }
    public int GoneAt { get; internal set; } = -1;
}
