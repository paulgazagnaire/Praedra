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
    private const int HasteChoices = 1;      // in haste only the first one in the way is passed left and right
    public const int Crowd = 50;             // a field with more rooms than this is crowded: there
    private const long MostLines = 400_000;  // the last try begins no new round after so much work
    private const int FarRoundPercent = 140; // no way counts that is so much longer than the shortest
    private const int PairsPerLine = 4;      // the work: so many pairs of corners count as one look at a line and a circle

    /// <summary>True when the straight line stays out of every circle.</summary>
    public static bool Clear(long ax, long ay, long bx, long by, IReadOnlyList<Circle> circles)
    {
        long dx = bx - ax, dy = by - ay, len = SpaceMath.Length(dx, dy);
        for (int i = 0; i < circles.Count; i++)
            if (Near(ax, ay, dx, dy, len, circles[i].X, circles[i].Y) < circles[i].R) return false;
        return true;
    }

    /// <summary>The same for the rocks of a scene, of which most lie nowhere near the line: asked thousands of times a second.</summary>
    public static bool Clear(long ax, long ay, long bx, long by, System.Collections.Immutable.ImmutableArray<Circle> circles)
    {
        long dx = bx - ax, dy = by - ay, len = -1, left = Math.Min(ax, bx), right = Math.Max(ax, bx), low = Math.Min(ay, by), high = Math.Max(ay, by);
        foreach (ref readonly var c in circles.AsSpan())
        {
            if (c.X + c.R <= left || c.X - c.R >= right || c.Y + c.R <= low || c.Y - c.R >= high) continue;
            if (len < 0) len = SpaceMath.Length(dx, dy);
            if (Near(ax, ay, dx, dy, len, c.X, c.Y) < c.R) return false;
        }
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
        var all = Span(rooms);
        for (int n = 0; n < PastSteps; n++)
        {
            long ux = wx * 1000 / w, uy = wy * 1000 / w, first = long.MaxValue, cx = 0, cy = 0, cr = 0;
            foreach (ref readonly var r in all)
            {
                long ox = r.X - x, oy = r.Y - y, along = ox * ux + oy * uy;
                if (along <= 0) continue;
                along /= 1000;
                long wide = r.R + PastSpareMm;
                if (along <= 0 || along >= first || along - wide > ahead || Math.Abs((ox * uy - oy * ux) / 1000) >= wide) continue;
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

    /// <summary>The same circles without a call for each of them: some of them are looked at a million times in a second of a big battle.</summary>
    public static ReadOnlySpan<Circle> Span(IReadOnlyList<Circle> circles) => circles is List<Circle> l ? System.Runtime.InteropServices.CollectionsMarshal.AsSpan(l) : circles is Circle[] a ? a : circles.ToArray();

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

    /// <summary>The same with the line from a given by its two parts and its length.</summary>
    public static long Near(long ax, long ay, long dx, long dy, long len, long px, long py)
    {
        long ex = px - ax, ey = py - ay, dot = dx * ex + dy * ey;
        if (len == 0 || dot <= 0) return SpaceMath.Length(ex, ey);
        if (dot >= len * len) return SpaceMath.Length(ex - dx, ey - dy);
        return Math.Abs(dx * ey - dy * ex) / len;
    }

    /// <summary>
    /// Up to eight different routes from a place to a goal, the shortest first. <paramref name="circles"/> are the rooms (rock or ship plus its room);
    /// <paramref name="ringPercent"/> is how far outside a room its ring lies. Empty when there is no gap to the goal; with <paramref name="onlyShortest"/> just the one. <paramref name="lines"/> counts the
    /// work: lines that were held against a circle, and pairs of corners. In <paramref name="haste"/> it looks at fewer ways.
    /// </summary>
    public static List<Route> Find(long sx, long sy, long gx, long gy, IReadOnlyList<Circle> circles, long fieldMm, int ringPercent, bool onlyShortest, ref long lines, bool haste = false)
    {
        var found = new List<Route>();
        lines += circles.Count;
        for (int i = 0; i < circles.Count; i++) if (SpaceMath.Length(gx - circles[i].X, gy - circles[i].Y) < circles[i].R) return found; // the goal itself is taken
        // the circles in the straight way, nearest first; each of the first few is passed left or right by a wall on its other side
        var inWay = new List<int>();
        for (int i = 0; i < circles.Count; i++) if (Near(sx, sy, gx, gy, circles[i].X, circles[i].Y) < circles[i].R) inWay.Add(i);
        if (inWay.Count == 0) { found.Add(new Route(new[] { gx }, new[] { gy }, new[] { true })); return found; }
        bool big = haste || circles.Count > Crowd;
        if (big)
        {
            lines += circles.Count * (long)circles.Count / PairsPerLine;
            if (ShutOff(sx, sy, gx, gy, circles, fieldMm)) return found;
        }
        inWay.Sort((a, b) =>
        {
            int c = SpaceMath.Length(circles[a].X - sx, circles[a].Y - sy).CompareTo(SpaceMath.Length(circles[b].X - sx, circles[b].Y - sy));
            return c != 0 ? c : a.CompareTo(b);
        });
        int walls = Math.Min(inWay.Count, haste ? HasteChoices : MostChoices);
        long dx = gx - sx, dy = gy - sy, len = Math.Max(1, SpaceMath.Length(dx, dy));
        var few = big ? null : new FewCorners(sx, sy, gx, gy, circles, fieldMm, ringPercent, inWay);
        var map = big ? new Corners(sx, sy, gx, gy, circles, fieldMm, ringPercent, inWay, haste) : null;
        long shortest = long.MaxValue / FarRoundPercent;
        for (int choice = 0; choice < 1 << walls && !onlyShortest; choice++)
        {
            var wall = new (long X1, long Y1, long X2, long Y2)[walls];
            for (int w = 0; w < walls; w++)
            {
                var c = circles[inWay[w]];
                long s = (choice >> w & 1) == 0 ? 1 : -1; // wall to the right: pass on the left
                wall[w] = (c.X, c.Y, c.X + s * dy * 4 * fieldMm / len, c.Y - s * dx * 4 * fieldMm / len);
            }
            var r = few != null ? few.Shortest(wall, ref lines) : map!.Shortest(wall, ref lines, shortest * FarRoundPercent / 100);
            if (r == null || found.Exists(o => Same(o, r))) continue;
            found.Add(r); shortest = Math.Min(shortest, Length(sx, sy, r));
        }
        if (found.Count == 0)
        {
            var none = Array.Empty<(long, long, long, long)>();
            if ((few != null ? few.Shortest(none, ref lines) ?? few.AmongAll(ref lines) : map!.Shortest(none, ref lines) ?? map.FurtherRound(ref lines)) is { } any) found.Add(any);
        }
        found.Sort((a, b) => Length(sx, sy, a).CompareTo(Length(sx, sy, b)));
        return found;
    }

    /// <summary>The shortest route that crosses none of these walls, or null. <paramref name="at"/> are the middles of the circles at which the walls stand: the way may go round them. rule: m7-space-battle §7.11</summary>
    public static Route? Beside(long sx, long sy, long gx, long gy, IReadOnlyList<Circle> circles, long fieldMm, int ringPercent, (long X1, long Y1, long X2, long Y2)[] walls, HashSet<(long X, long Y)> at, ref long lines, bool haste)
    {
        var inWay = new List<int>();
        lines += circles.Count;
        for (int i = 0; i < circles.Count; i++)
        {
            if (SpaceMath.Length(gx - circles[i].X, gy - circles[i].Y) < circles[i].R) return null;
            if (at.Contains((circles[i].X, circles[i].Y)) || Near(sx, sy, gx, gy, circles[i].X, circles[i].Y) < circles[i].R) inWay.Add(i);
        }
        return new Corners(sx, sy, gx, gy, circles, fieldMm, ringPercent, inWay, haste).Shortest(walls, ref lines);
    }

    /// <summary>
    /// The circles shut one place off from the other, or a gap is so narrow that they nearly do: some of them that run into each other, with the edge of the field or without, make a ring round one of the
    /// two. Such a ring goes from middle to middle and crosses the line between the two places an odd number of times, so the middles are sorted into groups, each with the
    /// number of crossings on the way to its first one. Much sooner known than by looking at every corner there is. rule: m7-space-battle §7.4 (The work is shared out)
    /// </summary>
    public static bool ShutOff(long sx, long sy, long gx, long gy, IReadOnlyList<Circle> circles, long fieldMm)
    {
        var all = Span(circles);
        int n = all.Length;
        int[] first = new int[n + 1]; // the last one is the edge of the field
        bool[] odd = new bool[n + 1];
        for (int i = 0; i <= n; i++) first[i] = i;
        (int I, bool Odd) First(int i) { bool o = false; while (first[i] != i) { o ^= odd[i]; i = first[i]; } return (i, o); }
        bool Tie(int i, int j, bool crosses)
        {
            var (a, oa) = First(i); var (b, ob) = First(j);
            if (a == b) return oa ^ ob ^ crosses;
            first[a] = b; odd[a] = oa ^ ob ^ crosses;
            return false;
        }
        for (int i = 0; i < n; i++)
        {
            var c = all[i];
            long far = SpaceMath.Length(c.X, c.Y);
            if (far + c.R >= fieldMm && far > 0 && Tie(i, n, Parts(sx, sy, gx, gy, (c.X, c.Y, c.X * 2 * fieldMm / far, c.Y * 2 * fieldMm / far)))) return true;
            for (int j = 0; j < i; j++)
            {
                long dx = c.X - all[j].X, dy = c.Y - all[j].Y, r = c.R + all[j].R;
                if (Math.Abs(dx) < r && Math.Abs(dy) < r && dx * dx + dy * dy < r * r && Tie(i, j, Parts(sx, sy, gx, gy, (c.X, c.Y, all[j].X, all[j].Y)))) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// A route found a moment ago from a place close by, as it is from here: without the corners at its beginning that are not needed any more. Null when something
    /// stands in it now. rule: m7-space-battle §7.4 (The work is shared out)
    /// </summary>
    public static Route? FromHere(long x, long y, Route r, IReadOnlyList<Circle> circles)
    {
        int first = 0;
        while (first < r.Last && !r.Hard[first] && Clear(x, y, r.X[first + 1], r.Y[first + 1], circles)) first++;
        if (first > 0) r = new Route(r.X[first..], r.Y[first..], r.Hard[first..]);
        else if (!Clear(x, y, r.X[0], r.Y[0], circles)) return null;
        for (int i = 1; i <= r.Last; i++) if (!Clear(r.X[i - 1], r.Y[i - 1], r.X[i], r.Y[i], circles)) return null;
        return r;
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

    /// <summary>The corners on the rings of the circles that count so far, corner 0 the start and corner 1 the goal, and the lines between them. For a field with few circles:
    /// each line between two corners counts, and each is looked at.</summary>
    private sealed class FewCorners
    {
        private readonly IReadOnlyList<Circle> _circles;
        private readonly long _field;
        private readonly int _ring;
        private readonly List<int> _count;
        private readonly bool[] _counts;
        private List<long> _xs = new(), _ys = new();
        private long[] _long = Array.Empty<long>();   // how long the line between two corners is, 0 = not worked out yet
        private sbyte[] _open = Array.Empty<sbyte>(); // and whether it is free: 0 not looked at yet, 1 free, -1 blocked

        public FewCorners(long sx, long sy, long gx, long gy, IReadOnlyList<Circle> circles, long field, int ring, List<int> inWay)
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

    /// <summary>
    /// The corners on the rings of the circles that count so far, corner 0 the start and corner 1 the goal, and the shortest way from line to line between them. Of a
    /// field full of rocks only those count that turn out to be in the way: a way that meets another one is looked for again with that one, too. For a field with many circles: only lines count
    /// that go past a circle where they touch its ring, never at it: no shortest way has others. A corner beside one that another circle covers may be the only one left in a narrow gap: there all lines count.
    /// And a line is held against the circles only when its turn has come.
    /// </summary>
    private sealed class Corners
    {
        /// <summary>The lines that leave one corner: where to, how long, and how many of the circles that count they are free of; -1 for a blocked one.</summary>
        private sealed class Fan { public readonly List<(int To, long Long, int Free)> Lines = new(); public int Circles; }

        private readonly IReadOnlyList<Circle> _all;
        private readonly bool[] _counts;
        private readonly bool _haste;
        private readonly long _field, _gx, _gy;
        private readonly int _ringPercent;
        private readonly List<Circle> _circles = new(); // those that count, in the order in which they were met
        private readonly List<long> _x = new(), _y = new(), _rest = new(), _dist = new();
        private readonly List<bool> _there = new(), _done = new(); // is this corner on the field and outside of all circles
        private readonly List<bool> _last = new();                 // and is one beside it on the ring not
        private readonly List<int> _from = new();
        private readonly List<Fan?> _fans = new();
        private readonly List<(long F, long D, int U, int I, int V)> _heap = new();

        public Corners(long sx, long sy, long gx, long gy, IReadOnlyList<Circle> circles, long field, int ringPercent, List<int> inWay, bool haste)
        {
            _haste = haste; _all = circles; _counts = new bool[circles.Count]; _field = field; _ringPercent = ringPercent; (_gx, _gy) = (gx, gy);
            Add(sx, sy, true); Add(gx, gy, true);
            foreach (int i in inWay) Count(i);
        }

        private void Add(long x, long y, bool there)
        {
            _x.Add(x); _y.Add(y); _rest.Add(SpaceMath.Length(x - _gx, y - _gy)); _there.Add(there); _last.Add(false); _done.Add(false); _dist.Add(0); _from.Add(-1); _fans.Add(null);
        }

        private long Ring(in Circle c) => c.R * (100 + _ringPercent) / 100 * SpaceMath.Unit / CosRing + 1;

        private void Count(int i)
        {
            if (_counts[i]) return;
            _counts[i] = true;
            var c = _all[i];
            _circles.Add(c);
            long ring = Ring(c);
            for (int k = 0; k < RingPoints; k++)
            {
                int a = SpaceMath.Turn / RingPoints * k;
                long x = c.X + SpaceMath.Scale(ring, SpaceMath.Sin(a)), y = c.Y + SpaceMath.Scale(ring, SpaceMath.Cos(a));
                bool free = SpaceMath.Length(x, y) <= _field;
                for (int j = 0; j < _all.Count && free; j++) free = j == i || SpaceMath.Length(x - _all[j].X, y - _all[j].Y) >= _all[j].R;
                Add(x, y, free);
            }
            for (int k = 0, at = _x.Count - RingPoints; k < RingPoints && !_haste; k++) _last[at + k] = !_there[at + (k + 1) % RingPoints] || !_there[at + (k + RingPoints - 1) % RingPoints];
        }

        /// <summary>The shortest way that crosses no wall and stays out of every circle; ties go to the lower corner.</summary>
        public Route? Shortest((long X1, long Y1, long X2, long Y2)[] walls, ref long lines, long most = long.MaxValue)
        {
            while (true)
            {
                var r = Among(walls, ref lines, most);
                if (r == null || !AddMet(r, ref lines) && (_haste || !AddBeside(r, ref lines))) return r;
            }
        }

        /// <summary>The last try before there is no way. Rooms that run into each other leave no corner of those in the way free, but some further round: one row of neighbours after the other counts.</summary>
        public Route? FurtherRound(ref long lines)
        {
            long most = lines + MostLines;
            for (int done = 0; done < _circles.Count && lines < most;)
            {
                int upTo = _circles.Count;
                for (; done < upTo; done++)
                    for (int i = 0; i < _all.Count; i++)
                        if (!_counts[i] && SpaceMath.Length(_all[i].X - _circles[done].X, _all[i].Y - _circles[done].Y) < Ring(_all[i]) + Ring(_circles[done])) Count(i);
                lines += _all.Count;
                if (_circles.Count > upTo && Shortest(Array.Empty<(long, long, long, long)>(), ref lines) is { } way) return way;
            }
            return null;
        }

        /// <summary>Circles that the route meets and that did not count until now: they do from now on.</summary>
        private bool AddMet(Route r, ref long lines)
        {
            bool more = false;
            for (int k = 0; k < r.X.Length; k++)
            {
                long ax = k == 0 ? _x[0] : r.X[k - 1], ay = k == 0 ? _y[0] : r.Y[k - 1];
                for (int i = 0; i < _all.Count; i++)
                    if (!_counts[i] && Near(ax, ay, r.X[k], r.Y[k], _all[i].X, _all[i].Y) < _all[i].R) { more = true; Count(i); }
                lines += _all.Count;
            }
            return more;
        }

        /// <summary>
        /// Circles that run into one which the route turns round: in the gap beside them they may have a corner that is a shorter way. They count from now on.
        /// </summary>
        private bool AddBeside(Route r, ref long lines)
        {
            int before = _circles.Count;
            for (int k = 0; k < r.Last; k++)
                for (int j = 0; j < before; j++)
                {
                    if (SpaceMath.Length(r.X[k] - _circles[j].X, r.Y[k] - _circles[j].Y) > Ring(_circles[j]) + 1000) continue;
                    lines += _all.Count;
                    for (int i = 0; i < _all.Count; i++)
                        if (!_counts[i] && SpaceMath.Length(_all[i].X - _circles[j].X, _all[i].Y - _circles[j].Y) < Ring(_all[i]) + Ring(_circles[j])) Count(i);
                }
            return _circles.Count > before;
        }

        /// <summary>The same among the circles that count.</summary>
        private Route? Among((long X1, long Y1, long X2, long Y2)[] walls, ref long lines, long most)
        {
            for (int i = 0; i < _done.Count; i++) { _done[i] = false; _dist[i] = long.MaxValue; }
            _heap.Clear();
            _done[0] = true; _dist[0] = 0;
            AddLines(0, ref lines);
            while (_heap.Count > 0)
            {
                var (f, d, u, i, v) = Pop();
                if (f > most) return null;
                if (_done[v]) continue;
                var fan = _fans[u]!.Lines;
                var line = fan[i];
                bool crossed = false;
                for (int w = 0; w < walls.Length && !crossed; w++) crossed = Cross(_x[u], _y[u], _x[v], _y[v], walls[w]);
                if (crossed) continue;
                if (line.Free < _circles.Count)
                {
                    lines += _circles.Count - line.Free;
                    fan[i] = line = line with { Free = Free(u, v, line.Free) ? _circles.Count : -1 };
                    if (line.Free < 0) continue;
                }
                _done[v] = true; _from[v] = u; _dist[v] = d;
                if (v == 1) return Way();
                AddLines(v, ref lines);
            }
            return null;
        }

        private Route Way()
        {
            var order = new List<int>();
            for (int i = 1; i != 0; i = _from[i]) order.Add(i);
            order.Reverse();
            var hard = new bool[order.Count];
            hard[^1] = true;
            return new Route(order.Select(i => _x[i]).ToArray(), order.Select(i => _y[i]).ToArray(), hard);
        }

        private void AddLines(int u, ref long lines)
        {
            var fan = _fans[u] ??= new Fan();
            if (fan.Circles < _circles.Count || fan.Lines.Count == 0) { lines += (_circles.Count - fan.Circles) * RingPoints / PairsPerLine; Spread(u, fan); }
            long at = _dist[u];
            for (int i = 0; i < fan.Lines.Count; i++)
            {
                var (v, far, free) = fan.Lines[i];
                if (free >= 0 && !_done[v]) Push((at + far + _rest[v], at + far, u, i, v));
            }
        }

        /// <summary>All lines from this corner that pass its own circle and the circle of the other corner, both drawn on beyond their ends. In whole metres: it is only a first choice.</summary>
        private void Spread(int u, Fan fan)
        {
            int own = u < 2 ? -1 : (u - 2) / RingPoints;
            long ux = _x[u], uy = _y[u], ox = 0, oy = 0, or = 0;
            if (own >= 0 && !_last[u]) (ox, oy, or) = ((_circles[own].X - ux) / 1000, (_circles[own].Y - uy) / 1000, _circles[own].R / 1000 - 1);
            bool Passes(long dx, long dy, long cx, long cy, long r) { long cross = dx * cy - dy * cx; return cross * cross >= r * r * (dx * dx + dy * dy); }
            void Line(int v) => fan.Lines.Add((v, Math.Max(1, SpaceMath.Length(_x[v] - ux, _y[v] - uy)), 0));
            if (fan.Circles == 0 && fan.Lines.Count == 0) Line(1);
            for (int j = fan.Circles; j < _circles.Count; j++)
            {
                long cx = (_circles[j].X - ux) / 1000, cy = (_circles[j].Y - uy) / 1000, r = _circles[j].R / 1000 - 1;
                for (int k = 0, v = 2 + j * RingPoints; k < RingPoints; k++, v++)
                {
                    if (v == u || !_there[v]) continue;
                    long dx = (_x[v] - ux) / 1000, dy = (_y[v] - uy) / 1000;
                    if ((_last[v] || Passes(dx, dy, cx, cy, r)) && (or == 0 || Passes(dx, dy, ox, oy, or))) Line(v);
                }
            }
            fan.Circles = _circles.Count;
        }

        private bool Free(int u, int v, int from)
        {
            long dx = _x[v] - _x[u], dy = _y[v] - _y[u], len = SpaceMath.Length(dx, dy);
            for (int i = from; i < _circles.Count; i++) if (Near(_x[u], _y[u], dx, dy, len, _circles[i].X, _circles[i].Y) < _circles[i].R) return false;
            return true;
        }

        private static bool Before(in (long F, long D, int U, int I, int V) a, in (long F, long D, int U, int I, int V) b) => a.F != b.F ? a.F < b.F : a.V != b.V ? a.V < b.V : a.U < b.U;

        private void Push((long F, long D, int U, int I, int V) e)
        {
            int at = _heap.Count;
            _heap.Add(e);
            while (at > 0 && Before(e, _heap[(at - 1) / 2])) { _heap[at] = _heap[(at - 1) / 2]; at = (at - 1) / 2; }
            _heap[at] = e;
        }

        private (long F, long D, int U, int I, int V) Pop()
        {
            var top = _heap[0];
            var e = _heap[^1];
            _heap.RemoveAt(_heap.Count - 1);
            int n = _heap.Count, at = 0;
            while (at * 2 + 1 < n)
            {
                int next = at * 2 + 1;
                if (next + 1 < n && Before(_heap[next + 1], _heap[next])) next++;
                if (!Before(_heap[next], e)) break;
                _heap[at] = _heap[next]; at = next;
            }
            if (n > 0) _heap[at] = e;
            return top;
        }
    }

    /// <summary>
    /// The same for counting how often a ring crosses the line: a middle that lies exactly on the line belongs to one side of it. With <see cref="Cross"/> the way over such a middle counted as two
    /// crossings and the one beside it as one, and an open place straight ahead behind a dock was taken for shut off (the Yard, 2026-12-25). rule: m7-space-battle §7.4
    /// </summary>
    private static bool Parts(long ax, long ay, long bx, long by, (long X1, long Y1, long X2, long Y2) w)
    {
        static bool Right(long ax, long ay, long bx, long by, long px, long py) => (bx - ax) * (py - ay) - (by - ay) * (px - ax) >= 0;
        return Right(ax, ay, bx, by, w.X1, w.Y1) != Right(ax, ay, bx, by, w.X2, w.Y2) && Right(w.X1, w.Y1, w.X2, w.Y2, ax, ay) != Right(w.X1, w.Y1, w.X2, w.Y2, bx, by);
    }

    private static bool Cross(long ax, long ay, long bx, long by, (long X1, long Y1, long X2, long Y2) w)
    {
        static int Side(long ax, long ay, long bx, long by, long px, long py) => Math.Sign((bx - ax) * (py - ay) - (by - ay) * (px - ax));
        return Side(ax, ay, bx, by, w.X1, w.Y1) != Side(ax, ay, bx, by, w.X2, w.Y2) && Side(w.X1, w.Y1, w.X2, w.Y2, ax, ay) != Side(w.X1, w.Y1, w.X2, w.Y2, bx, by);
    }
}
