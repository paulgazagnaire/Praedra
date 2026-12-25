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
    private const int PastSteps = 5;         // a helm looks past so many rooms, one after the other,
    private const long PastSpareMm = 60_000; // and keeps so far off each
    private const int PairsPerLine = 4;      // the work: so many pairs of corners count as one look at a line and a circle

    /// <summary>True when the straight line stays out of every circle.</summary>
    public static bool Clear(long ax, long ay, long bx, long by, IReadOnlyList<Circle> circles)
    {
        long dx = bx - ax, dy = by - ay, len = SpaceMath.Length(dx, dy);
        for (int i = 0; i < circles.Count; i++)
            if (Near(ax, ay, dx, dy, len, circles[i].X, circles[i].Y) < circles[i].R) return false;
        return true;
    }

    /// <summary>
    /// A helm that wants to fly this way: when a room lies in it, nearer than <paramref name="ahead"/>, the wish is turned to pass the room on the side that needs the smaller
    /// turn, and every other one that then lies in the way on the same side; the last of the rooms on the given one (1 = to its right). rule: m7-space-battle §8 (Escort), §10.10
    /// </summary>
    public static void Past(long x, long y, long ahead, IReadOnlyList<Circle> rooms, ref long wx, ref long wy, int last = 0)
    {
        // where the smaller turn leads to and fro between the last room and another one, all of them are passed on the side of the last
        long gx = wx, gy = wy;
        if (Past(x, y, ahead, rooms, ref wx, ref wy, last, 0) || last == 0) return;
        (wx, wy) = (gx, gy);
        Past(x, y, ahead, rooms, ref wx, ref wy, last, last);
    }

    private static bool Past(long x, long y, long ahead, IReadOnlyList<Circle> rooms, ref long wx, ref long wy, int last, int side) // 1 = past on the right
    {
        long w = SpaceMath.Length(wx, wy);
        if (w == 0) return true;
        for (int n = 0; n < PastSteps; n++)
        {
            long ux = wx * 1000 / w, uy = wy * 1000 / w, first = long.MaxValue, cx = 0, cy = 0, cr = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                long ox = r.X - x, oy = r.Y - y, along = (ox * ux + oy * uy) / 1000, off = (ox * uy - oy * ux) / 1000, wide = r.R + PastSpareMm;
                if (along <= 0 || Math.Abs(off) >= wide || along - wide > ahead || along >= first) continue;
                (first, cx, cy, cr) = (along, ox, oy, wide);
            }
            if (first == long.MaxValue) return true;
            if (side == 0) side = cx * uy - cy * ux > 0 ? -1 : 1;
            int to = last != 0 && cx + x == rooms[^1].X && cy + y == rooms[^1].Y ? last : side; // a ship at rest is among the rooms twice
            long d = Math.Max(1, SpaceMath.Length(cx, cy)), sin = Math.Min(1000, cr * 1000 / d), cos = SpaceMath.Root(1_000_000 - sin * sin);
            wx = (cx * cos + to * cy * sin) / d * w / 1000; wy = (cy * cos - to * cx * sin) / d * w / 1000;
        }
        return false;
    }

    /// <summary>Where a line from a to b first meets one of the circles; null when it passes them all. rule: m7-space-battle §17.5</summary>
    public static (long X, long Y)? Ends(long ax, long ay, long bx, long by, IReadOnlyList<Circle> circles)
    {
        long dx = bx - ax, dy = by - ay, len = Math.Max(1, SpaceMath.Length(dx, dy)), first = long.MaxValue;
        foreach (var c in circles)
        {
            long off = Near(ax, ay, dx, dy, len, c.X, c.Y);
            if (off >= c.R) continue;
            long along = (long)(((Int128)(c.X - ax) * dx + (Int128)(c.Y - ay) * dy) / len), aside = (long)(((Int128)(c.X - ax) * dy - (Int128)(c.Y - ay) * dx) / len);
            first = Math.Min(first, Math.Clamp(along - SpaceMath.Root(Math.Max(0, c.R * c.R - aside * aside)), 0, len));
        }
        return first == long.MaxValue ? null : (ax + (long)((Int128)dx * first / len), ay + (long)((Int128)dy * first / len));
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
    /// <paramref name="ringPercent"/> is how far outside a room its ring lies. Empty when there is no gap to the goal; with <paramref name="onlyShortest"/> just the one. <paramref name="lines"/> counts the
    /// work: lines that were held against a circle, and pairs of corners.
    /// </summary>
    public static List<Route> Find(long sx, long sy, long gx, long gy, IReadOnlyList<Circle> circles, long fieldMm, int ringPercent, bool onlyShortest, ref long lines)
    {
        var found = new List<Route>();
        lines += circles.Count;
        for (int i = 0; i < circles.Count; i++) if (SpaceMath.Length(gx - circles[i].X, gy - circles[i].Y) < circles[i].R) return found; // the goal itself is taken
        // the circles in the straight way, nearest first; each of the first few is passed left or right by a wall on its other side
        var inWay = new List<int>();
        for (int i = 0; i < circles.Count; i++) if (Near(sx, sy, gx, gy, circles[i].X, circles[i].Y) < circles[i].R) inWay.Add(i);
        if (inWay.Count == 0) { found.Add(new Route(new[] { gx }, new[] { gy }, new[] { true })); return found; }
        inWay.Sort((a, b) =>
        {
            int c = SpaceMath.Length(circles[a].X - sx, circles[a].Y - sy).CompareTo(SpaceMath.Length(circles[b].X - sx, circles[b].Y - sy));
            return c != 0 ? c : a.CompareTo(b);
        });
        int walls = Math.Min(inWay.Count, MostChoices);
        long dx = gx - sx, dy = gy - sy, len = Math.Max(1, SpaceMath.Length(dx, dy));
        // of a field full of rocks only those count that turn out to be in the way: a route that meets another one is looked for again with that one, too
        var map = new Corners(sx, sy, gx, gy, circles, fieldMm, ringPercent, inWay);
        for (int choice = 0; choice < 1 << walls && !onlyShortest; choice++)
        {
            var wall = new (long X1, long Y1, long X2, long Y2)[walls];
            for (int w = 0; w < walls; w++)
            {
                var c = circles[inWay[w]];
                long s = (choice >> w & 1) == 0 ? 1 : -1; // wall to the right: pass on the left
                wall[w] = (c.X, c.Y, c.X + s * dy * 4 * fieldMm / len, c.Y - s * dx * 4 * fieldMm / len);
            }
            var r = map.Shortest(wall, ref lines);
            if (r != null && !found.Exists(o => Same(o, r))) found.Add(r);
        }
        if (found.Count == 0 && (map.Shortest(Array.Empty<(long, long, long, long)>(), ref lines) ?? map.AmongAll(ref lines)) is { } any) found.Add(any);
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

    private const long StretchMm = 1_000_000; // the last stretch of a route: its last kilometre

    /// <summary>The direction in which a route comes to its goal: from the place a kilometre before it, or from the start.</summary>
    public static int LastStretch(long sx, long sy, Route r)
    {
        long gx = r.X[^1], gy = r.Y[^1], left = StretchMm, x = gx, y = gy;
        for (int i = r.Last - 1; i >= -1 && left > 0; i--)
        {
            long nx = i < 0 ? sx : r.X[i], ny = i < 0 ? sy : r.Y[i], d = SpaceMath.Length(nx - x, ny - y), step = Math.Min(d, left);
            if (d > 0) { x += (nx - x) * step / d; y += (ny - y) * step / d; }
            left -= d;
        }
        return SpaceMath.Direction(gx - x, gy - y);
    }

    /// <summary>The corners on the rings of the circles that count so far, corner 0 the start and corner 1 the goal, and the lines between them.</summary>
    private sealed class Corners
    {
        private readonly IReadOnlyList<Circle> _circles;
        private readonly long _field;
        private readonly int _ring;
        private readonly List<int> _count;
        private readonly bool[] _counts;
        private List<long> _xs = new(), _ys = new();
        private long[] _long = Array.Empty<long>();   // how long the line between two corners is, 0 = not worked out yet
        private sbyte[] _open = Array.Empty<sbyte>(); // and whether it is free: 0 not looked at yet, 1 free, -1 blocked

        public Corners(long sx, long sy, long gx, long gy, IReadOnlyList<Circle> circles, long field, int ring, List<int> inWay)
        {
            _circles = circles; _field = field; _ring = ring; _count = new List<int>(inWay); _counts = new bool[circles.Count];
            foreach (int i in inWay) _counts[i] = true;
            _xs.Add(sx); _xs.Add(gx); _ys.Add(sy); _ys.Add(gy);
            foreach (int i in inWay) AddRing(i);
            Clean();
        }

        private void AddRing(int i)
        {
            long ring = _circles[i].R * (100 + _ring) / 100 * SpaceMath.Unit / CosRing + 1;
            for (int k = 0; k < RingPoints; k++)
            {
                int a = SpaceMath.Turn / RingPoints * k;
                long x = _circles[i].X + SpaceMath.Scale(ring, SpaceMath.Sin(a)), y = _circles[i].Y + SpaceMath.Scale(ring, SpaceMath.Cos(a));
                if (SpaceMath.Length(x, y) > _field) continue;
                bool free = true;
                for (int j = 0; j < _circles.Count && free; j++) free = j == i || SpaceMath.Length(x - _circles[j].X, y - _circles[j].Y) >= _circles[j].R;
                if (free) { _xs.Add(x); _ys.Add(y); }
            }
        }

        private void Clean() { _long = new long[_xs.Count * _xs.Count]; _open = new sbyte[_xs.Count * _xs.Count]; }

        /// <summary>The shortest way that crosses no wall and stays out of every circle.</summary>
        public Route? Shortest((long X1, long Y1, long X2, long Y2)[] walls, ref long lines)
        {
            while (true)
            {
                var r = Among(walls, ref lines);
                if (r == null || !AddMet(r, ref lines)) return r;
            }
        }

        /// <summary>The last try before there is no way: every circle counts. Rooms that run into each other leave no corner of those in the way free, but some further round.</summary>
        public Route? AmongAll(ref long lines)
        {
            if (_count.Count == _circles.Count) return null;
            for (int i = 0; i < _circles.Count; i++) if (!_counts[i]) { _counts[i] = true; _count.Add(i); AddRing(i); }
            Clean();
            return Among(Array.Empty<(long, long, long, long)>(), ref lines);
        }

        /// <summary>Circles that the route meets and that did not count until now: they do from now on.</summary>
        private bool AddMet(Route r, ref long lines)
        {
            bool more = false;
            for (int k = 0; k < r.X.Length; k++)
            {
                long ax = k == 0 ? _xs[0] : r.X[k - 1], ay = k == 0 ? _ys[0] : r.Y[k - 1];
                for (int i = 0; i < _circles.Count; i++)
                    if (!_counts[i] && Near(ax, ay, r.X[k], r.Y[k], _circles[i].X, _circles[i].Y) < _circles[i].R) { _counts[i] = more = true; _count.Add(i); AddRing(i); }
                lines += _circles.Count;
            }
            if (more) Clean();
            return more;
        }

        /// <summary>The same among the circles that count; ties go to the lower corner. A line is only held against the circles when it would be a gain.</summary>
        private Route? Among((long X1, long Y1, long X2, long Y2)[] walls, ref long lines)
        {
            int n = _xs.Count;
            var dist = new long[n]; // from the start,
            var rest = new long[n]; // and straight on to the goal
            var from = new int[n];
            var done = new bool[n];
            Array.Fill(dist, long.MaxValue);
            for (int i = 0; i < n; i++) rest[i] = SpaceMath.Length(_xs[i] - _xs[1], _ys[i] - _ys[1]);
            dist[0] = 0; from[0] = -1;
            while (true)
            {
                int u = -1;
                for (int i = 0; i < n; i++) if (!done[i] && dist[i] != long.MaxValue && (u < 0 || dist[i] + rest[i] < dist[u] + rest[u])) u = i;
                if (u < 0) return null;
                if (u == 1) break;
                done[u] = true;
                lines += n / PairsPerLine;
                for (int v = 0; v < n; v++)
                {
                    int at = Math.Min(u, v) * n + Math.Max(u, v);
                    ref sbyte line = ref _open[at];
                    if (done[v] || line < 0) continue;
                    if (_long[at] == 0) _long[at] = Math.Max(1, SpaceMath.Length(_xs[u] - _xs[v], _ys[u] - _ys[v]));
                    long d = dist[u] + _long[at];
                    if (d >= dist[v]) continue;
                    bool crossed = false;
                    for (int w = 0; w < walls.Length && !crossed; w++) crossed = Cross(_xs[u], _ys[u], _xs[v], _ys[v], walls[w]);
                    if (crossed) continue;
                    if (line == 0) { lines += _count.Count; line = Free(u, v) ? (sbyte)1 : (sbyte)-1; }
                    if (line > 0) { dist[v] = d; from[v] = u; }
                }
            }
            var order = new List<int>();
            for (int i = 1; i != 0; i = from[i]) order.Add(i);
            order.Reverse();
            var hard = new bool[order.Count];
            hard[^1] = true;
            return new Route(order.Select(i => _xs[i]).ToArray(), order.Select(i => _ys[i]).ToArray(), hard);
        }

        private bool Free(int u, int v)
        {
            long dx = _xs[v] - _xs[u], dy = _ys[v] - _ys[u], len = SpaceMath.Length(dx, dy);
            foreach (int i in _count) if (Near(_xs[u], _ys[u], dx, dy, len, _circles[i].X, _circles[i].Y) < _circles[i].R) return false;
            return true;
        }
    }

    private static bool Cross(long ax, long ay, long bx, long by, (long X1, long Y1, long X2, long Y2) w)
    {
        static int Side(long ax, long ay, long bx, long by, long px, long py) => Math.Sign((bx - ax) * (py - ay) - (by - ay) * (px - ax));
        return Side(ax, ay, bx, by, w.X1, w.Y1) != Side(ax, ay, bx, by, w.X2, w.Y2) && Side(w.X1, w.Y1, w.X2, w.Y2, ax, ay) != Side(w.X1, w.Y1, w.X2, w.Y2, bx, by);
    }
}
