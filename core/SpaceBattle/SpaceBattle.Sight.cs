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
    private readonly int[] _couldHurt = new int[2]; // by side: the last tick in which it could hurt an enemy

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
        bool fog = Data.Params.Fog;
        var eyes = new Eye[_units.Length];
        foreach (var s in _units)
        {
            if (!s.Out) { s.InGas = false; continue; }
            eyes[s.Id] = Sight.From(s.Class, s.M.Xmm, s.M.Ymm);
            bool gas = eyes[s.Id].OwnClouds != 0;
            if (gas != s.InGas && (Tick > 0 || gas)) Tell(new GasChanged(Tick, s.Id, gas), Seers(s));
            s.InGas = gas;
        }
        for (int side = 0; side < 2; side++)
        {
            // everybody has seen where the others came out of the Deep. rule: m7-space-battle §13.6
            if (_marks[side].Length == 0) _marks[side] = _units.Select(x => x.Side == side || x.Squadron != null ? default : new LastSeen { M = x.M, Tick = Tick, Shown = true }).ToArray();
            foreach (var x in _units)
            {
                if (x.Gone) continue;
                if (x.Side == side) { x.SeenBy |= Bit(side); continue; }
                bool plain = !fog && x.Out, fire = false;
                foreach (var s in _units)
                {
                    if (plain || !x.Out) break;
                    if (!s.Out || s.Side != side) continue;
                    plain = Sight.Sees(eyes[s.Id], x.Class, x.M);
                    fire |= !plain && Tick <= x.FiredUntil && Sight.SeesFire(eyes[s.Id], x.Class, x.M); // rule: m7-space-battle §13.5
                }
                bool stop = !plain && Tick <= x.ShownUntil, now = plain || fire || stop, before = (x.SeenBy & Bit(side)) != 0;
                x.ShownByFire = !plain && fire; x.ShownByStop = stop && !fire;
                x.SeenBy = now ? x.SeenBy | Bit(side) : x.SeenBy & ~Bit(side);
                if (now) { _marks[side][x.Id] = new LastSeen { M = x.M, Tick = Tick, Known = true }; if (FirstSight[side] < 0) FirstSight[side] = Tick; }
                else if (before) _marks[side][x.Id].Shown = x.Squadron == null; // a squadron is long somewhere else: it leaves no mark. rule: m7-space-battle §14.12
                if (now != before) Tell(new SightChanged(Tick, side, x.Id, now), Bit(side) | TruthOnly);
            }
            // a mark goes when its place is seen and nobody is there. rule: m7-space-battle §13.6
            for (int i = 0; i < _ships.Length; i++)
                if (_marks[side][i].Shown && _units.Any(s => s.Out && s.Side == side && Sight.Sees(eyes[s.Id], _marks[side][i].M.Xmm, _marks[side][i].M.Ymm))) _marks[side][i].Shown = false;
        }
    }

    // ---- the end. rule: m7-space-battle §15

    /// <summary>Its guns can do something to this ship now, wherever the two are.</summary>
    internal bool CanHurt(SpaceShip s, SpaceShip t, bool engines = true)
    {
        foreach (var b in s.Class.Batteries)
            if (SpaceDamage.ShellsLeft(b.Shells, s.Hits(SpaceSystem.Weapons)) > 0 && SpaceDamage.Worth(Data.Weapon(b.Gun), Shot(s, b), t.Class, t.Shield > 0, engines && Bare(t)) > 0) return true;
        return false;
    }

    private void CheckEnd()
    {
        if (!Data.Params.Guns) return; // flights alone have no end
        if (_units.All(s => s.Side == 0) || _units.All(s => s.Side == 1)) return; // one side alone from the start: a scene for tests
        bool hand = Fights(0), collective = Fights(1);
        if (!hand || !collective)
        {
            // squadrons that can do nothing to a ship any more leave the field. rule: m7-space-battle §14.11
            foreach (var f in _fighters) if (!f.Gone && !(f.Side == 0 ? hand : collective)) Tell(new ShipGotAway(Tick, f.Id), AllSides);
            Finish(hand ? 0 : collective ? 1 : -1, SpaceEndReason.Destroyed);
            return;
        }
        // bare engines alone never win a battle. rule: m7-space-battle §15.2, §15.3
        for (int side = 0; side < 2; side++) if (_ships.Any(s => !s.Gone && s.Side == side && _ships.Any(t => !t.Gone && t.Side != side && CanHurt(s, t, false))) || Strikes(side)) _couldHurt[side] = Tick;
        for (int side = 0; side < 2 && Data.Params.HelplessTicks > 0; side++)
        {
            if (Tick - _couldHurt[side] < Data.Params.HelplessTicks || _couldHurt[1 - side] != Tick) continue;
            foreach (var s in _units) if (!s.Gone && s.Side == side) Tell(new ShipGotAway(Tick, s.Id), AllSides);
            Finish(1 - side, SpaceEndReason.Helpless);
            return;
        }
        if (Tick - _couldHurt.Max() >= Data.Params.NoFightTicks)
        {
            // who lost less has won. rule: m7-space-battle §15.2
            int Lost(int side) => _units.Where(s => s.Gone && s.Side == side).Sum(s => s.Class.Cost);
            Finish(Math.Sign(Lost(0) - Lost(1)) switch { < 0 => 0, > 0 => 1, _ => -1 }, SpaceEndReason.Losses);
        }
        else if (Tick >= Data.Params.TickCap) Finish(-1, SpaceEndReason.Cap);
    }

    /// <summary>It has a ship, or a squadron that can still hurt one. rule: m7-space-battle §14.11, §15.1</summary>
    private bool Fights(int side) => _ships.Any(s => !s.Gone && s.Side == side) || Strikes(side);

    /// <summary>It has a bomber with torpedoes, or one that can take on new ones, and there is a ship for them. rule: m7-space-battle §14.11</summary>
    private bool Strikes(int side) => _fighters.Any(f => !f.Gone && f.Side == side && f.Class.Fighter!.Bomber && (f.Squadron!.Torpedoes > 0 || Data.Params.DockRearms && Haven(f) != null)) && _ships.Any(s => !s.Gone && s.Side != side);

    private void Finish(int winner, SpaceEndReason reason)
    {
        Result = new SpaceResult(winner, reason, Tick) { LongestSilence = _longestSilence };
        Tell(new BattleEnded(Tick, winner, reason), AllSides);
    }
}

/// <summary>How a battle ended. Winner 0 the Hand, 1 the Collective, -1 nobody. rule: m7-space-battle §15.3</summary>
public sealed record SpaceResult(int Winner, SpaceEndReason Reason, int Tick)
{
    /// <summary>The longest time without a shot while somebody had an enemy in reach.</summary>
    public int LongestSilence { get; init; }
}

/// <summary>What one ship did and took. Shells are counted, damage is in thousandths of a point. rule: m7-space-battle §15.3</summary>
public sealed class SpaceTally
{
    public int Fired { get; internal set; }
    public int Hit { get; internal set; }
    public int Bounced { get; internal set; }
    public int TakenByRock { get; internal set; }
    public int OnWreck { get; internal set; }
    public long ShieldDone { get; internal set; }
    public long HullDone { get; internal set; }
    public long ShieldTaken { get; internal set; }
    public long HullTaken { get; internal set; }
    public int Kills { get; internal set; }
    public int GoneAt { get; internal set; } = -1;
}
