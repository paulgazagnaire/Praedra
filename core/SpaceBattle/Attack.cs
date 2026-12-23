namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The two attack flights: a bow-on ship slides in with its nose on the target and backs off when it comes too near; a side-on ship glides past with its
/// flank out. rule: m7-space-battle §10.3
/// </summary>
internal sealed class AttackFlights
{
    private const int PointsRound = 24, PointsFlown = 4; // of the points round the target, the nearest are flown ahead. rule: m7-space-battle §10.3
    private const long PastMm = 300_000;                   // a pass goes on this far beyond good range before it would brake
    private const int OtherLines = 12, PassesFlown = 4, MostFlown = 10; // directions a pass may come from; how many good ones are flown ahead, and how many at most
    private const int PassNearPercent = 65, PassFarPercent = 95; // of good range, when a rock leaves no room at the usual distance
    private const int LongestPassTicks = 900;               // a pass that takes longer is not worth it: the ship goes to a place in range instead
    private const int KeepSidePercent = 130;               // the side chosen before counts this much more

    private readonly Planner _planner;
    private readonly SpaceScene _scene;
    private readonly SpaceParams _p;

    public AttackFlights(Planner planner, SpaceScene scene, SpaceParams p) { _planner = planner; _scene = scene; _p = p; }

    /// <summary>Near enough to lay out a pass: before that the target moves too much for it. rule: m7-space-battle §10.3</summary>
    public bool Near(SpaceClass c, long d) => d < c.LongReachMm + 2 * Flight.Slide(c, c.TopSpeed) + PastMm;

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

    /// <summary>
    /// A straight line past the target, left or right of it. The lines that need the least way and the least turning are flown ahead, and the one with the
    /// most flank fire for its time wins; a side once chosen is kept unless the other is clearly better. Null when no line is free of rocks and edge.
    /// <paramref name="side"/>: +1 passes right of the target, -1 left, 0 no side yet; it returns the side taken.
    /// </summary>
    public Plan? Pass(PlanRequest q, Mover target, ref int side)
    {
        var c = q.Class;
        var t = Expected(q, target, PassMm(c));
        long tx = t.Xmm, ty = t.Ymm, dx = tx - q.From.Xmm, dy = ty - q.From.Ymm, d = SpaceMath.Length(dx, dy), v = q.From.Speed;
        int bearing = SpaceMath.Direction(dx, dy);
        var lines = new List<(long Way, int K, int Side, (long X, long Y)[] Points)>();
        void Line(int k, int way, int s, long r, bool straight)
        {
            long half = SpaceMath.Root((long)c.GoodRangeMm * c.GoodRangeMm - r * r), after = half + Flight.Slide(c, c.TopSpeed) + PastMm;
            int off = SpaceMath.Wrap((long)way + s * (long)SpaceMath.QuarterTurn);
            long sx = SpaceMath.Sin(way), sy = SpaceMath.Cos(way), cx = tx + SpaceMath.Scale(r, SpaceMath.Sin(off)), cy = ty + SpaceMath.Scale(r, SpaceMath.Cos(off));
            (long X, long Y) On(long along) => (cx + SpaceMath.Scale(along, sx), cy + SpaceMath.Scale(along, sy));
            long end = after;
            while (end >= half && !Inside(On(end))) end -= 100_000;
            var from = straight ? (q.From.Xmm, q.From.Ymm) : On(-half);
            var goal = On(end);
            if (end < half || !Inside(from) || !Open(c, from, goal)) return;
            // rough order: the way to fly, and a turn counts as what the ship would fly in that time
            int first = SpaceMath.Direction(from.Item1 - q.From.Xmm, from.Item2 - q.From.Ymm);
            long turns = straight ? Turn(v == 0 ? q.From.H : SpaceMath.Direction(q.From.VX, q.From.VY), way)
                : Turn(v == 0 ? q.From.H : SpaceMath.Direction(q.From.VX, q.From.VY), first) + Turn(first, way);
            long far = SpaceMath.Length(from.Item1 - q.From.Xmm, from.Item2 - q.From.Ymm) + turns * c.QuarterTicks / SpaceMath.QuarterTurn * c.TopSpeed / 1000;
            lines.Add((far, k, s, straight ? new[] { goal } : new[] { from, goal }));
        }
        // passing right of the target keeps it on the port side; a rock near the target may leave room only nearer or further off
        int n = 0;
        foreach (int share in new[] { _p.PassPercent, PassNearPercent, PassFarPercent })
        {
            long r = (long)c.GoodRangeMm * share / 100;
            int lean = d <= r ? SpaceMath.QuarterTurn : SpaceMath.Direction(r, SpaceMath.Root(d * d - r * r));
            Line(n++, SpaceMath.Wrap((long)bearing + lean), 1, r, true);
            Line(n++, SpaceMath.Wrap((long)bearing - lean), -1, r, true);
            for (int k = 0; k < OtherLines; k++)
            {
                int way = SpaceMath.Wrap(bearing + (long)k * SpaceMath.Turn / OtherLines);
                Line(n++, way, 1, r, false); Line(n++, way, -1, r, false);
            }
        }
        lines.Sort((a, b) => a.Way != b.Way ? a.Way.CompareTo(b.Way) : a.K.CompareTo(b.K));
        Plan? best = null;
        long bestScore = 0;
        int taken = 0, good = 0;
        foreach (var l in lines.Take(MostFlown))
        {
            if (good == PassesFlown) break;
            var p = _planner.Make(q with { Points = l.Points, Astern = false });
            if (p == null) continue;
            int over = OverAt(c, p, target);
            if (over > LongestPassTicks) continue;
            long score = FlankTime(c, p, target) * 1_000_000 / over;
            if (l.Side == side) score = score * KeepSidePercent / 100;
            if (score > 0) good++;
            if (score > bestScore) { best = p; bestScore = score; taken = l.Side; }
        }
        side = taken;
        return best;
    }

    private static long Turn(int from, int to) => Math.Abs((long)SpaceMath.Delta(from, to));
    private bool Inside((long X, long Y) p) => SpaceMath.Length(p.X, p.Y) < _scene.RadiusMm - 2000;
    private bool Open(SpaceClass c, (long X, long Y) a, (long X, long Y) b)
    {
        foreach (var r in _scene.RockCircles) if (Routes.Near(a.X, a.Y, b.X, b.Y, r.X, r.Y) < r.R + c.RockRoomMm + 2000) return false;
        return true;
    }

    /// <summary>How near the two will come if both fly straight on (millimetres), or a very large number when they part. rule: m7-space-battle §10.3</summary>
    public static long Nearest(in Motion m, in Motion t)
    {
        long dx = t.Xmm - m.Xmm, dy = t.Ymm - m.Ymm, vx = (m.VX - t.VX) / 1000, vy = (m.VY - t.VY) / 1000, v = SpaceMath.Length(vx, vy);
        if (v == 0 || dx * vx + dy * vy <= 0) return long.MaxValue;
        return Math.Abs(dx * vy - dy * vx) / v;
    }

    /// <summary>Ticks of the glide in good range with a clear line to the target, at more than half of top speed: a pass is flown fast or not at all.</summary>
    private long FlankTime(SpaceClass c, Plan p, Mover target)
    {
        long n = 0;
        for (int k = p.LastBurn + 1; k < p.Frames.Length; k += 5)
        {
            var m = p.Frames[k].M; var t = target.At(k + 1);
            if (m.Speed > c.TopSpeed / 2 && SpaceMath.Length(m.Xmm - t.Xmm, m.Ymm - t.Ymm) <= c.GoodRangeMm && Routes.Clear(m.Xmm, m.Ymm, t.Xmm, t.Ymm, _scene.RockCircles)) n += 5;
        }
        return n;
    }

    private int OverAt(SpaceClass c, Plan p, Mover target)
    {
        bool near = false;
        for (int k = 0; k < p.Frames.Length; k += 5)
        {
            var m = p.Frames[k].M; var t = target.At(k + 1);
            if (!near) near = SpaceMath.Length(m.Xmm - t.Xmm, m.Ymm - t.Ymm) <= c.GoodRangeMm;
            else if (Over(c, m, t)) return k + 1;
        }
        return p.Frames.Length;
    }

    /// <summary>The target is behind and out of good range.</summary>
    public static bool Over(SpaceClass c, in Motion m, in Motion t)
    {
        long dx = t.Xmm - m.Xmm, dy = t.Ymm - m.Ymm;
        return (Int128)dx * m.VX + (Int128)dy * m.VY < 0 && SpaceMath.Length(dx, dy) > c.GoodRangeMm;
    }
}
