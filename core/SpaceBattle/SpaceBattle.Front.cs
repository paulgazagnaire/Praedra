namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The attackers' edge of the field on its way in: a straight front through (X, Y) in millimetres, across Heading, the direction in which it moves. It begins outside the field. What lies behind it is closed to ships of Side,
/// the attackers. StartsAt: the tick in which it began to move. Stopped: it has come to the middle of the field, stays there, and everybody is seen. rule: m7-space-battle §27.2
/// </summary>
public sealed record Front(int Side, long X, long Y, int Heading, int StartsAt, bool Stopped)
{
    /// <summary>A field of the defender keeps the attackers here: the front waits. rule: m7-space-battle §27.1</summary>
    public bool Held { get; init; }
    /// <summary>How far a place lies in front of it, millimetres; 0 and below is closed ground.</summary>
    public long Ahead(long x, long y) => SpaceMath.Scale(x - X, SpaceMath.Sin(Heading)) + SpaceMath.Scale(y - Y, SpaceMath.Cos(Heading));
}

// Nobody hides for ever: with no shot and nobody seen or heard for 90 s the attackers' edge moves in. rule: m7-space-battle §27
public sealed partial class SpaceBattle
{
    private const int FrontToldMm = 500_000; // it is told anew each time it has come so far. rule: m7-space-battle §27.5
    private const int GoesForwardMm = 500_000; // an attacker that has come so much further than ever before is looking for the enemy, not hiding. rule: m7-space-battle §27.1

    private int _knownAt;         // the last tick in which a side saw or heard an enemy
    private int _frontFrom = -1;  // the tick in which the edge began to move; -1 = it has not
    private long _frontIn;        // how far it has come from where it began, outside the field, millimetres
    private int _worksAt;         // the last tick in which attackers and enemies fought or an attacker came forward
    private bool _shot;           // the first shot has been fired
    private bool _allSeen;        // rule: m7-space-battle §27.4
    private long[]? _forward;     // by ship: how far the attackers have come towards the defender's side, millimetres

    private bool HasFront => Data.Params.HidingTicks > 0 && Data.Params.Fog && Scene.Third != null;
    private long FrontMmPerTick => Data.Params.FrontMps * 100L;
    private long FrontWay => Scene.RadiusMm + Data.Params.FrontOutsideM * 1000L; // to the middle of the field. rule: m7-space-battle §27.2
    private bool FrontHeld => _trapped[Scene.Attacker].By >= 0;

    /// <summary>The attackers' edge while it is not where it was; null before that, and from the first shot on. Both sides see it. rule: m7-space-battle §27.2, §27.5</summary>
    public Front? Front => _frontFrom < 0 ? null : FrontAfter(0);

    /// <summary>Where it stands so many ticks from now, when nothing stops it.</summary>
    private Front FrontAfter(int ticks)
    {
        int way = SpaceMath.Wrap((long)Scene.Third!.Value.Heading + SpaceMath.Turn / 2); // from the attackers' side to the defender's
        long left = Math.Max(0, FrontWay - _frontIn - (FrontHeld ? 0 : ticks * FrontMmPerTick));
        return new Front(Scene.Attacker, -SpaceMath.Scale(left, SpaceMath.Sin(way)), -SpaceMath.Scale(left, SpaceMath.Cos(way)), way, _frontFrom, left == 0) { Held = FrontHeld };
    }

    /// <summary>rule: m7-space-battle §27.1 to §27.5, §Tick order 8</summary>
    private void CloseIn()
    {
        if (!HasFront) return;
        bool first = !_shot && (FirstShot[0] >= 0 || FirstShot[1] >= 0), hits = Blows();
        _shot |= first;
        if (first || hits)
        {
            _worksAt = Tick;
            if (_frontFrom < 0) return;
            _frontFrom = -1; _frontIn = 0;
            Tell(new FrontGone(Tick) { First = first }, AllSides);
            return;
        }
        if (_frontFrom < 0)
        {
            if (FrontHeld || GoForward()) _knownAt = _worksAt = Tick;
            else if (KnowsOne(0) || KnowsOne(1)) _knownAt = Tick;
            bool idle = Data.Params.IdleTicks > 0 && Tick - _worksAt >= Data.Params.IdleTicks && Scene.Task is not { Kind: SpaceTaskKind.Hold }; // who stands on what he came for is not idle
            if (!idle && (_shot || Tick - _knownAt < Data.Params.HidingTicks)) return;
            _frontFrom = Tick;
            Tell(new FrontMoves(Tick, Scene.Attacker, 0) { Idle = idle }, AllSides);
        }
        else if (FrontHeld) return; // nobody can leave now, and the front waits. rule: m7-space-battle §27.1
        else
        {
            long before = _frontIn;
            _frontIn = Math.Min(before + FrontMmPerTick, FrontWay);
            if (_frontIn / FrontToldMm != before / FrontToldMm) Tell(new FrontMoves(Tick, Scene.Attacker, (int)(_frontIn / 1000)), AllSides);
        }
        var front = FrontAfter(0);
        foreach (var s in _ships) if (!s.Gone && s.Side == front.Side && front.Ahead(s.M.Xmm, s.M.Ymm) <= 0) { _swept.Add((Tick, s.Id, s.Hull)); Leave(s); }
        if (front.Stopped && !_allSeen) { _allSeen = true; Tell(new HidingEnded(Tick), AllSides); }
    }

    /// <summary>
    /// A blow has landed between an attacker and an enemy that counts: a bigger ship, or whatever they have when no bigger one is left. A scout that looks in, shoots and is chased away is no fight, and neither are squadrons that come over
    /// from a carrier which stays at home. rule: m7-space-battle §27.1
    /// </summary>
    private bool Blows()
    {
        bool bigger = _ships.Any(s => s.Side != Scene.Attacker && !s.Gone && !s.Class.Small);
        foreach (var s in _ships)
        {
            if (s.LastHit != Tick) continue;
            var enemy = s.Side != Scene.Attacker ? s : s.HurtBy < 0 ? null : _units[s.HurtBy];
            if (enemy != null && (!bigger && enemy.Side != Scene.Attacker || enemy.Squadron == null && !enemy.Class.Small)) return true;
        }
        return false;
    }

    /// <summary>One of the attackers has come further towards the defender's side than it was when this last said so. A slow fleet in a wide field needs minutes to meet anybody. rule: m7-space-battle §27.1</summary>
    private bool GoForward()
    {
        int back = Scene.Third!.Value.Heading; // from the defender's side to the attackers'
        bool any = false, first = _forward == null;
        if (first) { _forward = new long[_ships.Length]; Array.Fill(_forward, long.MinValue / 2); } // one that waits in the Deep has come nowhere yet: its arrival counts, and from there it is measured like the others. rule: m7-space-battle §27.1, §32.1
        foreach (var s in _ships)
        {
            if (s.Gone || s.Side != Scene.Attacker) continue;
            long at = -SpaceMath.Scale(s.M.Xmm, SpaceMath.Sin(back)) - SpaceMath.Scale(s.M.Ymm, SpaceMath.Cos(back));
            if (!first && at < _forward![s.Id] + GoesForwardMm) continue;
            _forward![s.Id] = at;
            any = true;
        }
        return any && !first;
    }

    /// <summary>
    /// This side sees an enemy now, a ship or a squadron, or hears one that it had never heard before. One that is lost and heard again finds nobody: an escort that circles its own big ship is heard for ever,
    /// and both sides could lie still behind it. rule: m7-space-battle §27.1
    /// </summary>
    private bool KnowsOne(int side) => _units.Any(x => x.Out && x.Side != side && Seen(side, x)) || _traces[side].Any(t => t.On && t.First);

    /// <summary>The tick in which the front takes this ship when it flies as it does now; -1 = never, as things stand. rule: m7-space-battle §27.3</summary>
    private int FrontAt(SpaceShip s)
    {
        if (_frontFrom < 0 || s.Gone || s.Side != Scene.Attacker || FrontHeld) return -1;
        var (at, from) = (s.M, Tick);
        if (s.Plan is { } p)
            for (int k = Math.Max(0, _done - p.Start); k < p.Frames.Length; k++)
            {
                (at, from) = (p.Frames[k].M, p.Start + k + 1);
                if (FrontAfter(from - Tick).Ahead(at.Xmm, at.Ymm) <= 0) return from;
            }
        var front = FrontAfter(from - Tick);
        long rest = front.Ahead(at.Xmm, at.Ymm), way = front.Ahead(0, 0); // from there on it lies still, and the front goes on to the middle
        return rest > way ? -1 : from + (int)((rest + FrontMmPerTick - 1) / FrontMmPerTick);
    }
}
