namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Ways round the rocks: the shortest line from corner to corner, with every rock in the straight way passed on a chosen side. The corners lie on a ring of
/// 16 points round each circle, a little outside the ship's room. rule: m7-space-battle §7.4
/// </summary>
internal static class Routes
{
    private const int RingPoints = 16;
    private const long CosRing = 1053110176; // cos(11.25 degrees) x 2^30: the sides of the ring stay outside the circle
    private const int MostChoices = 3;       // up to three rocks in the way, left or right each: 8 routes

    /// <summary>True when the straight line stays out of every circle.</summary>
    public static bool Clear(long ax, long ay, long bx, long by, IReadOnlyList<Circle> circles)
    {
        for (int i = 0; i < circles.Count; i++)
            if (Near(ax, ay, bx, by, circles[i].X, circles[i].Y) < circles[i].R) return false;
        return true;
    }

    /// <summary>Shortest distance from a point to a line piece, millimetres.</summary>
    public static long Near(long ax, long ay, long bx, long by, long px, long py)
    {
        long dx = bx - ax, dy = by - ay, ex = px - ax, ey = py - ay;
        long len = SpaceMath.Length(dx, dy), dot = dx * ex + dy * ey;
        if (len == 0 || dot <= 0) return SpaceMath.Length(ex, ey);
        if (dot >= len * len) return SpaceMath.Length(px - bx, py - by);
        return Math.Abs(dx * ey - dy * ex) / len;
    }

    /// <summary>
    /// Up to eight different routes from a place to a goal, the shortest first. <paramref name="circles"/> are the rooms (rock or ship plus its room);
    /// <paramref name="ringPercent"/> is how far outside a room its ring lies. Empty when there is no gap to the goal.
    /// </summary>
    public static List<Route> Find(long sx, long sy, long gx, long gy, IReadOnlyList<Circle> circles, long fieldMm, int ringPercent)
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
        int n = xs.Count;
        var edge = new long[n * n]; // 0 = no line, else its length
        for (int a = 0; a < n; a++)
            for (int b = a + 1; b < n; b++)
                if (Clear(xs[a], ys[a], xs[b], ys[b], circles)) edge[a * n + b] = edge[b * n + a] = Math.Max(1, SpaceMath.Length(xs[a] - xs[b], ys[a] - ys[b]));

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
            var r = Shortest(xs, ys, edge, wall);
            if (r != null && !found.Exists(o => Same(o, r))) found.Add(r);
        }
        if (found.Count == 0) { var any = Shortest(xs, ys, edge, Array.Empty<(long, long, long, long)>()); if (any != null) found.Add(any); }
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

    /// <summary>Shortest way from corner 0 to corner 1 that crosses no wall; ties go to the lower corner.</summary>
    private static Route? Shortest(List<long> xs, List<long> ys, long[] edge, (long X1, long Y1, long X2, long Y2)[] walls)
    {
        int n = xs.Count;
        var dist = new long[n];
        var from = new int[n];
        var done = new bool[n];
        Array.Fill(dist, long.MaxValue);
        dist[0] = 0; from[0] = -1;
        while (true)
        {
            int u = -1;
            for (int i = 0; i < n; i++) if (!done[i] && dist[i] != long.MaxValue && (u < 0 || dist[i] < dist[u])) u = i;
            if (u < 0) return null;
            if (u == 1) break;
            done[u] = true;
            for (int v = 0; v < n; v++)
            {
                long e = edge[u * n + v];
                if (e == 0 || done[v] || dist[u] + e >= dist[v]) continue;
                bool crossed = false;
                for (int w = 0; w < walls.Length && !crossed; w++) crossed = Cross(xs[u], ys[u], xs[v], ys[v], walls[w]);
                if (!crossed) { dist[v] = dist[u] + e; from[v] = u; }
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
        static int Side(long ax, long ay, long bx, long by, long px, long py) => Int128.Sign((Int128)(bx - ax) * (py - ay) - (Int128)(by - ay) * (px - ax));
        return Side(ax, ay, bx, by, w.X1, w.Y1) != Side(ax, ay, bx, by, w.X2, w.Y2) && Side(w.X1, w.Y1, w.X2, w.Y2, ax, ay) != Side(w.X1, w.Y1, w.X2, w.Y2, bx, by);
    }
}
