namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The two attack flights: a bow-on ship slides in with its nose on the target and backs off when it comes too near; a side-on ship goes round
/// it with its flank out (<see cref="Planner.Round"/>). rule: m7-space-battle §10.3
/// </summary>
internal sealed class AttackFlights
{
    private const int PointsRound = 24, PointsFlown = 4; // of the points round the target, the nearest are flown ahead. rule: m7-space-battle §10.3
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const long NearMm = 300_000;                   // the flight round the target is laid out from this much further off than it needs

    private const int MostAhead = 100_000;                 // ticks; more than any flight takes

    private readonly Planner _planner;
    private readonly SpaceScene _scene;
    private readonly SpaceParams _p;

    public AttackFlights(Planner planner, SpaceScene scene, SpaceParams p) { _planner = planner; _scene = scene; _p = p; }

    /// <summary>Near enough to lay out the flight round the target: before that the target moves too much for it. rule: m7-space-battle §10.3</summary>
    public bool Near(SpaceClass c, long d) => d < c.LongReachMm + 2 * Flight.Slide(c, c.TopSpeed) + NearMm;

    public long HoldMm(SpaceClass c) => c.GoodRangeMm * _p.HoldPercent / 100;
    public long BackOffMm(SpaceClass c) => c.GoodRangeMm * _p.BackOffPercent / 100;
    public long PassMm(SpaceClass c) => c.GoodRangeMm * _p.PassPercent / 100;

    /// <summary>Where the target is likely to be once this ship has flown <paramref name="far"/> millimetres less than their distance.</summary>
    private static Motion Expected(in PlanRequest q, Mover target, long far)
    {
        var t = target.At(0);
        long d = Math.Max(0, SpaceMath.Length(t.Xmm - q.From.Xmm, t.Ymm - q.From.Ymm) - far);
        return target.At((int)Math.Min(MostAhead, d * 1000 / q.Class.TopSpeed));
    }

    /// <summary>The attack's next flight. rule: m7-space-battle §10.3</summary>
    public Search Begin(PlanRequest q, int target, int side, int flow, PlanReason why, bool onlyClear = false)
    {
        var t = q.Movers.First(m => m.Id == target);
        var s = new Search { Q = q, Rooms = _planner.Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = why, Target = t, OnlyClear = onlyClear };
        s.Attack.PassSide = side; s.Attack.Flow = flow;
        s.Work = Ways(s).GetEnumerator();
        return s;
    }

    /// <summary>An escort's next flight: beside the friend, and when that is blocked to its place, round whatever is in the way. rule: m7-space-battle §8 (Escort)</summary>
    public Search Escort(PlanRequest q, SpaceOrder order, Post post, PlanReason why)
    {
        var s = new Search { Q = q, Rooms = _planner.Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = why, Target = q.Movers.First(m => m.Id == order.Target) };
        s.Attack.Threat = q.Threat;
        s.Attack.Post = post;
        s.Work = Beside(s).GetEnumerator();
        return s;
    }

    private IEnumerable<bool> Beside(Search s)
    {
        foreach (var w in _planner.Escort(s)) yield return w;
        if (s.Best != null) yield break;
        // where its place will be when the escort gets there
        var q = s.Q;
        var t = s.Target!.At(0);
        int k = (int)Math.Min(MostAhead, SpaceMath.Length(t.Xmm - q.From.Xmm, t.Ymm - q.From.Ymm) * 1000 / q.Class.TopSpeed);
        foreach (var w in _planner.To(s, new[] { new[] { s.Attack.Post.At(s.Target, s.Attack.Threat, k) } })) yield return w;
    }

    private IEnumerable<bool> Ways(Search s)
    {
        var c = s.Q.Class;
        var t = s.Target!.At(0);
        long d = SpaceMath.Length(t.Xmm - s.Q.From.Xmm, t.Ymm - s.Q.From.Ymm);
        if (!c.SideOn)
        {
            s.Attack.BackingOff = d < BackOffMm(c);
            return _p.PressPercent > 0 && CanPress(c, s.Q.From, t) ? PressOn(s) : HoldOrBackOff(s);
        }
        s.Attack.Approaching = !Near(c, d);
        return s.Attack.Approaching ? Hold(s, c.LongReachMm) : RoundOrHold(s);
    }

    /// <summary>Near enough to press on, with a clear line to the target: from here it can still slow down before good range. A small ship does not slow down: it flies at its target from afar.</summary>
    public bool CanPress(SpaceClass c, in Motion m, in Motion t) => (c.Small && _p.DartPercent > _p.WayPercent || SpaceMath.Length(t.Xmm - m.Xmm, t.Ymm - m.Ymm) < Math.Max(c.LongReachMm, c.GoodRangeMm + Flight.Slide(c, m.Speed)))
        && Routes.Clear(m.Xmm, m.Ymm, t.Xmm, t.Ymm, _scene.RockCircles);

    private IEnumerable<bool> HoldOrBackOff(Search s) => s.Attack.BackingOff ? BackOff(s) : Hold(s, HoldMm(s.Q.Class));

    private IEnumerable<bool> PressOn(Search s)
    {
        s.Attack.Pressing = true;
        foreach (var w in _planner.Press(s)) yield return w;
        if (s.Best != null) yield break;
        s.Attack.Pressing = false;
        if (s.OnlyClear) yield break;
        foreach (var w in HoldOrBackOff(s)) yield return w;
    }

    private IEnumerable<bool> RoundOrHold(Search s)
    {
        // hemmed in and slow, with the target in reach: it creeps on with its flank on it and fights, and leaves only by a way that is free for a while
        var (m, t) = (s.Q.From, s.Target!.At(0));
        bool stands = Planner.Crawls(s.Q) && SpaceMath.Length(t.Xmm - m.Xmm, t.Ymm - m.Ymm) <= s.Q.Class.LongReachMm && Routes.Clear(m.Xmm, m.Ymm, t.Xmm, t.Ymm, _scene.RockCircles);
        foreach (var w in _planner.Round(s, stands)) yield return w;
        if (s.Best != null) yield break;
        s.Attack.Holding = true;
        if (stands)
        {
            s.Attack.Pressing = true;
            foreach (var w in _planner.Press(s)) yield return w;
            if (s.Best != null) yield break;
            s.Attack.Pressing = false;
        }
        foreach (var w in Hold(s, PassMm(s.Q.Class))) yield return w;
    }

    /// <summary>To a place at <paramref name="range"/> from the target with a clear line to it; the soonest of the nearest few. Nothing is found when there is none.</summary>
    private IEnumerable<bool> Hold(Search s, long range)
    {
        var q = s.Q;
        var t = Expected(q, s.Target!, range);
        long tx = t.Xmm, ty = t.Ymm;
        int toMe = SpaceMath.Direction(q.From.Xmm - tx, q.From.Ymm - ty);
        var spots = new List<(long D, int K, long X, long Y)>();
        for (int k = 0; k < PointsRound; k++)
        {
            int a = SpaceMath.Wrap(toMe + (long)k * SpaceMath.Turn / PointsRound);
            long x = tx + SpaceMath.Scale(range, SpaceMath.Sin(a)), y = ty + SpaceMath.Scale(range, SpaceMath.Cos(a));
            if (SpaceMath.Length(x, y) >= _scene.RadiusMm - 2000 || !Routes.Clear(x, y, tx, ty, _scene.RockCircles)) continue;
            if (_scene.RockCircles.Any(r => SpaceMath.Length(x - r.X, y - r.Y) < r.R + q.Class.RockRoomMm + 2 * Planner.RockSpareMm)) continue;
            spots.Add((SpaceMath.Length(x - q.From.Xmm, y - q.From.Ymm), k, x, y));
        }
        spots.Sort();
        return spots.Count == 0 ? Array.Empty<bool>() : _planner.To(s, spots.Take(PointsFlown).Select(p => new[] { (p.X, p.Y) }).ToArray());
    }

    /// <summary>Straight away from the target to the holding range, stern first; when there is no room behind, to any place at that range.</summary>
    private IEnumerable<bool> BackOff(Search s)
    {
        var q = s.Q;
        var t = s.Target!.At(0);
        long dx = q.From.Xmm - t.Xmm, dy = q.From.Ymm - t.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy)), r = HoldMm(q.Class);
        long x = t.Xmm + dx * r / d, y = t.Ymm + dy * r / d;
        if (Routes.Clear(q.From.Xmm, q.From.Ymm, x, y, _scene.RockCircles) && SpaceMath.Length(x, y) < _scene.RadiusMm - 2000)
        {
            s.Astern = true;
            foreach (var w in _planner.To(s, new[] { new[] { (x, y) } })) yield return w;
            s.Astern = false;
            if (s.Best != null) yield break;
        }
        foreach (var w in Hold(s, r)) yield return w;
    }
}
