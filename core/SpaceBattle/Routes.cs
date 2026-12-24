namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Ways round the rocks: the shortest line from corner to corner, with every rock in the straight way passed on a chosen side. The corners lie on a ring of
/// 16 points round each circle, a little outside the ship's room. rule: m7-space-battle §7.4
/// </summary>
internal static class Routes
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int RingPoints = 16;
    private const long CosRing = 1053110176; // cos(11.25 degrees) x 2^30: the sides of the ring stay outside the circle
    private const int MostChoices = 3;       // up to three rocks in the way, left or right each: 8 routes

    /// <summary>True when the straight line stays out of every circle.</summary>
    public static bool Clear(long ax, long ay, long bx, long by, IReadOnlyList<Circle> circles)
    {
        long dx = bx - ax, dy = by - ay, len = SpaceMath.Length(dx, dy);
        for (int i = 0; i < circles.Count; i++)
            if (Near(ax, ay, dx, dy, len, circles[i].X, circles[i].Y) < circles[i].R) return false;
        return true;
    }

    /// <summary>Shortest distance from a point to a line piece, millimetres.</summary>
    public static long Near(long ax, long ay, long bx, long by, long px, long py)
    {
        long dx = bx - ax, dy = by - ay;
        return Near(ax, ay, dx, dy, SpaceMath.Length(dx, dy), px, py);
    }

    private static long Near(long ax, long ay, long dx, long dy, long len, long px, long py)
    {
        long ex = px - ax, ey = py - ay, dot = dx * ex + dy * ey;
        if (len == 0 || dot <= 0) return SpaceMath.Length(ex, ey);
        if (dot >= len * len) return SpaceMath.Length(ex - dx, ey - dy);
        return Math.Abs(dx * ey - dy * ex) / len;
    }

    /// <summary>
    /// Up to eight different routes from a place to a goal, the shortest first. <paramref name="circles"/> are the rooms (rock or ship plus its room);
    /// <paramref name="ringPercent"/> is how far outside a room its ring lies. Empty when there is no gap to the goal. <paramref name="lines"/> counts the
    /// lines that were held against all circles.
    /// </summary>
    public static List<Route> Find(long sx, long sy, long gx, long gy, IReadOnlyList<Circle> circles, long fieldMm, int ringPercent, ref long lines)
    {
        var found = new List<Route>();
        if (Clear(sx, sy, gx, gy, circles)) { found.Add(new Route(new[] { gx }, new[] { gy }, new[] { true })); return found; }
        // corners outside every room and on the field
        var xs = new List<long> { sx, gx };
        var ys = new List<long> { sy, gy };
        for (int i = 0; i < circles.Count; i++)
        {
            long ring = circles[i].R * (100 + ringPercent) / 100 * SpaceMath.Unit / CosRing + 1;
            for (int k = 0; k < RingPoints; k++)
            {
                int a = SpaceMath.Turn / RingPoints * k;
                long x = circles[i].X + SpaceMath.Scale(ring, SpaceMath.Sin(a)), y = circles[i].Y + SpaceMath.Scale(ring, SpaceMath.Cos(a));
                if (SpaceMath.Length(x, y) > fieldMm) continue;
                bool free = true;
                for (int j = 0; j < circles.Count && free; j++) free = j == i || SpaceMath.Length(x - circles[j].X, y - circles[j].Y) >= circles[j].R;
                if (free) { xs.Add(x); ys.Add(y); }
            }
        }
        var open = new sbyte[xs.Count * xs.Count]; // the line between two corners: 0 not looked at yet, 1 free, -1 blocked

        // the circles in the straight way, nearest first; each is passed left or right by a wall on its other side
        var inWay = new List<int>();
        for (int i = 0; i < circles.Count; i++) if (Near(sx, sy, gx, gy, circles[i].X, circles[i].Y) < circles[i].R) inWay.Add(i);
        inWay.Sort((a, b) =>
        {
            int c = SpaceMath.Length(circles[a].X - sx, circles[a].Y - sy).CompareTo(SpaceMath.Length(circles[b].X - sx, circles[b].Y - sy));
            return c != 0 ? c : a.CompareTo(b);
        });
        int walls = Math.Min(inWay.Count, MostChoices);
        long dx = gx - sx, dy = gy - sy, len = Math.Max(1, SpaceMath.Length(dx, dy));
        for (int choice = 0; choice < 1 << walls; choice++)
        {
            var wall = new (long X1, long Y1, long X2, long Y2)[walls];
            for (int w = 0; w < walls; w++)
            {
                var c = circles[inWay[w]];
                long s = (choice >> w & 1) == 0 ? 1 : -1; // wall to the right: pass on the left
                wall[w] = (c.X, c.Y, c.X + s * dy * 4 * fieldMm / len, c.Y - s * dx * 4 * fieldMm / len);
            }
            var r = Shortest(xs, ys, circles, open, wall, ref lines);
            if (r != null && !found.Exists(o => Same(o, r))) found.Add(r);
        }
        if (found.Count == 0) { var any = Shortest(xs, ys, circles, open, Array.Empty<(long, long, long, long)>(), ref lines); if (any != null) found.Add(any); }
        found.Sort((a, b) => Length(sx, sy, a).CompareTo(Length(sx, sy, b)));
        return found;
    }

    private static bool Same(Route a, Route b) => a.X.AsSpan().SequenceEqual(b.X) && a.Y.AsSpan().SequenceEqual(b.Y);

    public static long Length(long sx, long sy, Route r)
    {
        long sum = 0;
        for (int i = 0; i < r.X.Length; i++) { sum += SpaceMath.Length(r.X[i] - sx, r.Y[i] - sy); sx = r.X[i]; sy = r.Y[i]; }
        return sum;
    }

    /// <summary>Shortest way from corner 0 to corner 1 that crosses no wall; ties go to the lower corner. A line is only held against the circles when it would be a gain.</summary>
    private static Route? Shortest(List<long> xs, List<long> ys, IReadOnlyList<Circle> circles, sbyte[] open, (long X1, long Y1, long X2, long Y2)[] walls, ref long lines)
    {
        int n = xs.Count;
        var dist = new long[n]; // from the start,
        var rest = new long[n]; // and straight on to the goal
        var from = new int[n];
        var done = new bool[n];
        Array.Fill(dist, long.MaxValue);
        for (int i = 0; i < n; i++) rest[i] = SpaceMath.Length(xs[i] - xs[1], ys[i] - ys[1]);
        dist[0] = 0; from[0] = -1;
        while (true)
        {
            int u = -1;
            for (int i = 0; i < n; i++) if (!done[i] && dist[i] != long.MaxValue && (u < 0 || dist[i] + rest[i] < dist[u] + rest[u])) u = i;
            if (u < 0) return null;
            if (u == 1) break;
            done[u] = true;
            for (int v = 0; v < n; v++)
            {
                ref sbyte line = ref open[Math.Min(u, v) * n + Math.Max(u, v)];
                if (done[v] || line < 0) continue;
                long d = dist[u] + Math.Max(1, SpaceMath.Length(xs[u] - xs[v], ys[u] - ys[v]));
                if (d >= dist[v]) continue;
                bool crossed = false;
                for (int w = 0; w < walls.Length && !crossed; w++) crossed = Cross(xs[u], ys[u], xs[v], ys[v], walls[w]);
                if (crossed) continue;
                if (line == 0) { lines++; line = Clear(xs[u], ys[u], xs[v], ys[v], circles) ? (sbyte)1 : (sbyte)-1; }
                if (line > 0) { dist[v] = d; from[v] = u; }
            }
        }
        var order = new List<int>();
        for (int i = 1; i != 0; i = from[i]) order.Add(i);
        order.Reverse();
        var hard = new bool[order.Count];
        hard[^1] = true;
        return new Route(order.Select(i => xs[i]).ToArray(), order.Select(i => ys[i]).ToArray(), hard);
    }

    private static bool Cross(long ax, long ay, long bx, long by, (long X1, long Y1, long X2, long Y2) w)
    {
        static int Side(long ax, long ay, long bx, long by, long px, long py) => Math.Sign((bx - ax) * (py - ay) - (by - ay) * (px - ax));
        return Side(ax, ay, bx, by, w.X1, w.Y1) != Side(ax, ay, bx, by, w.X2, w.Y2) && Side(w.X1, w.Y1, w.X2, w.Y2, ax, ay) != Side(w.X1, w.Y1, w.X2, w.Y2, bx, by);
    }
}
