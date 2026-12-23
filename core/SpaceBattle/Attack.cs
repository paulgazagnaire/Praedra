namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The two attack flights: a bow-on ship slides in with its nose on the target and backs off when it comes too near; a side-on ship goes round
/// it with its flank out (<see cref="Planner.Round"/>). rule: m7-space-battle §10.3
/// </summary>
internal sealed class AttackFlights
{
    private const int PointsRound = 24, PointsFlown = 4; // of the points round the target, the nearest are flown ahead. rule: m7-space-battle §10.3
    private const long NearMm = 300_000;                   // the flight round the target is laid out from this much further off than it needs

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
        return target.At((int)Math.Min(100_000, d * 1000 / q.Class.TopSpeed));
    }

    /// <summary>To a place at <paramref name="range"/> from the target with a clear line to it; the soonest of the nearest few. Null when there is none.</summary>
    public Plan? Hold(PlanRequest q, Mover target, long range)
    {
        var t = Expected(q, target, range);
        long tx = t.Xmm, ty = t.Ymm;
        int toMe = SpaceMath.Direction(q.From.Xmm - tx, q.From.Ymm - ty);
        var spots = new List<(long D, int K, long X, long Y)>();
        for (int k = 0; k < PointsRound; k++)
        {
            int a = SpaceMath.Wrap(toMe + (long)k * SpaceMath.Turn / PointsRound);
            long x = tx + SpaceMath.Scale(range, SpaceMath.Sin(a)), y = ty + SpaceMath.Scale(range, SpaceMath.Cos(a));
            if (SpaceMath.Length(x, y) >= _scene.RadiusMm - 2000 || !Routes.Clear(x, y, tx, ty, _scene.RockCircles)) continue;
            if (_scene.RockCircles.Any(r => SpaceMath.Length(x - r.X, y - r.Y) < r.R + q.Class.RockRoomMm + 2000)) continue;
            spots.Add((SpaceMath.Length(x - q.From.Xmm, y - q.From.Ymm), k, x, y));
        }
        spots.Sort();
        Plan? best = null;
        foreach (var s in spots.Take(PointsFlown))
        {
            var p = _planner.Make(q with { Points = new[] { (s.X, s.Y) } });
            if (p != null && (best == null || p.Frames.Length < best.Frames.Length)) best = p;
        }
        return best;
    }

    /// <summary>Straight away from the target to the holding range, stern first; when there is no room behind, to any place at that range.</summary>
    public Plan? BackOff(PlanRequest q, Mover target)
    {
        var t = target.At(0);
        long dx = q.From.Xmm - t.Xmm, dy = q.From.Ymm - t.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy)), r = HoldMm(q.Class);
        long x = t.Xmm + dx * r / d, y = t.Ymm + dy * r / d;
        var p = Routes.Clear(q.From.Xmm, q.From.Ymm, x, y, _scene.RockCircles) && SpaceMath.Length(x, y) < _scene.RadiusMm - 2000
            ? _planner.Make(q with { Points = new[] { (x, y) }, Astern = true }) : null;
        return p ?? Hold(q, target, r);
    }
}
