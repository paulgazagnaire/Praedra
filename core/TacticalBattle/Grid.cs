using System.Collections.Concurrent;
using Praedra.Core.Battle;
using Praedra.Core.Clock;

namespace Praedra.Core.TacticalBattle;

/// <summary>
/// A hex of the six-sided grid, in axial coordinates: X = q (the column, growing east), Y = r (growing south along the column). Hexes have flat
/// sides toward 12 and 6 o'clock. The centre of (q, r) lies at (1.5 q, √3 (r + q / 2)) hex radii: east 1.5 q, south √3 / 2 × (2r + q).
/// rule: m7-battle-tactical §2.1 (Paul 2026-12-12: six-sided grid)
/// </summary>
public readonly record struct Tile(int X, int Y)
{
    public Tile Step(int dir) => new(X + Dirs.Dq[dir], Y + Dirs.Dr[dir]);
    /// <summary>How far south the centre lies, in half rows: 2r + q (a step N or S changes it by 2, the other four by 1). rule: m7-battle-tactical §2.1</summary>
    public int South => 2 * Y + X;
    public static Tile operator +(Tile a, Tile b) => new(a.X + b.X, a.Y + b.Y);
    public static Tile operator -(Tile a, Tile b) => new(a.X - b.X, a.Y - b.Y);
    public static Tile operator -(Tile a) => new(-a.X, -a.Y);
    public override string ToString() => $"({X},{Y})";
}

/// <summary>The 6 directions, clockwise from north: 0 N, 1 NE, 2 SE, 3 S, 4 SW, 5 NW. rule: m7-battle-tactical §2.2</summary>
public static class Dirs
{
    public const int Count = 6;
    public static readonly int[] Dq = { 0, 1, 1, 0, -1, -1 };
    public static readonly int[] Dr = { -1, -1, 0, 1, 1, 0 };
    public static readonly Compass[] AsCompass = { Compass.N, Compass.NE, Compass.SE, Compass.S, Compass.SW, Compass.NW };

    /// <summary>The direction of a one-hex step from a to b, or -1.</summary>
    public static int Of(Tile a, Tile b)
    {
        int dq = b.X - a.X, dr = b.Y - a.Y;
        for (int d = 0; d < Count; d++) if (Dq[d] == dq && Dr[d] == dr) return d;
        return -1;
    }

    public static int Opposite(int d) => (d + 3) % Count;

    /// <summary>The offset of one step in direction d.</summary>
    public static Tile Vec(int d) => new(Dq[d], Dr[d]);

    /// <summary>The offset at 90 degrees clockwise of direction d: the sum of the next two directions, √3 hex steps long (2 hex steps apart:
    /// ships placed along it keep a free hex between them). rule: m7-battle-tactical §16.2, §16.4 (lines across the way)</summary>
    public static Tile Perp(int d) => Vec((d + 1) % Count) + Vec((d + 2) % Count);

    /// <summary>The hex in column q whose centre's southing 2r + q is nearest <paramref name="south"/> (rounded down). For placing points by
    /// east and south.</summary>
    public static Tile At(int q, int south) { int v = south - q; return new(q, v >= 0 ? v / 2 : -((-v + 1) / 2)); }

    /// <summary>Twice the true dot product of two offsets, in hex steps (an integer): 2 q1 q2 + 2 r1 r2 + q1 r2 + r1 q2. rule: m7-battle-tactical §2.4</summary>
    public static long Dot2(Tile u, Tile v) => 2L * u.X * v.X + 2L * u.Y * v.Y + (long)u.X * v.Y + (long)u.Y * v.X;

    /// <summary>The sign-carrying cross term q1 r2 - r1 q2: the true cross product is √3 / 2 times it; positive = v lies clockwise of u (y grows south). rule: m7-battle-tactical §8.1</summary>
    public static long Cross(Tile u, Tile v) => (long)u.X * v.Y - (long)u.Y * v.X;

    /// <summary>
    /// The firing side a target at offset <paramref name="off"/> lies in for a ship facing <paramref name="facing"/>: 90-degree cones on the true
    /// bearing, in integers (dot = Dot2 / 2, cross = sqrt(3) / 2 x Cross, so the 45-degree boundary is Dot2² = 3 Cross², never met off the
    /// ship's own tile). Null on the same tile. rule: m7-battle-tactical §8.1
    /// </summary>
    public static Arc? SideOf(int facing, Tile off)
    {
        long a = Dot2(Vec(facing), off), b = Cross(Vec(facing), off);
        long a2 = a * a, b2 = 3 * b * b;
        if (a > 0 && a2 > b2) return Arc.Fore;
        if (a < 0 && a2 > b2) return Arc.Aft;
        if (b > 0 && b2 > a2) return Arc.Starboard;
        if (b < 0 && b2 > a2) return Arc.Port;
        return null;
    }

    /// <summary>The nearest of the 6 directions to the true bearing from a to b (largest dot product; all directions have the same length; exact ties to the lower index). rule: m7-battle-tactical §2.2, §11</summary>
    public static int Toward(Tile a, Tile b)
    {
        var v = b - a;
        if (v.X == 0 && v.Y == 0) return 0;
        int best = 0; long bd = long.MinValue;
        for (int d = 0; d < Count; d++)
        {
            long dot = Dot2(new Tile(Dq[d], Dr[d]), v);
            if (dot > bd) { best = d; bd = dot; }
        }
        return best;
    }

    /// <summary>Turning one 60 degree step from <paramref name="from"/> toward <paramref name="to"/> by the shorter way; 180 degrees goes clockwise. rule: m7-battle-tactical §7.3</summary>
    public static int TurnStep(int from, int to)
    {
        int cw = ((to - from) % Count + Count) % Count;
        if (cw == 0) return from;
        return cw <= 3 ? (from + 1) % Count : (from + Count - 1) % Count;
    }

    public static int TurnsBetween(int from, int to)
    {
        int cw = ((to - from) % Count + Count) % Count;
        return cw <= 3 ? cw : Count - cw;
    }
}

/// <summary>
/// The round field and its debris for one battle: hexes of a disc of radius D/2 hex steps (D even), debris cropped from the system's master layout,
/// lines between hex centres. rule: m7-battle-tactical §2, §5, §6.2.
/// </summary>
public sealed class Field
{
    public int D { get; }
    public int Radius => D / 2;
    /// <summary>Half-width of the storage square in axial q and r (a disc of radius R reaches |q| up to 2R/√3).</summary>
    public int Bound { get; }
    private readonly int _w;
    private readonly bool[] _debris;
    private readonly Dictionary<long, bool> _lineCache = new(); // lookup only, never iterated
    /// <summary>Field tiles in tile order (see <see cref="Order"/>).</summary>
    public IReadOnlyList<Tile> Tiles { get; }
    public IReadOnlyList<Tile> DebrisTiles { get; }
    /// <summary>Piece number of each debris tile (creation order in the master layout), -1 for none.</summary>
    private readonly int[] _piece;

    public Field(int d, IReadOnlyCollection<(Tile T, int Piece)> debris)
    {
        if (d < 2 || d % 2 != 0) throw new ArgumentException("field diameter must be even");
        D = d; Bound = BoundFor(Radius); _w = 2 * Bound + 1;
        _debris = new bool[_w * _w];
        _piece = Enumerable.Repeat(-1, _w * _w).ToArray();
        Tiles = DiscTiles(Radius);
        foreach (var (t, p) in debris)
            if (In(t)) { _debris[Idx(t)] = true; _piece[Idx(t)] = p; }
        DebrisTiles = Tiles.Where(IsDebris).ToList();
    }

    public static int BoundFor(int radius) => radius + radius / 6 + 2;

    /// <summary>The disc's hexes in tile order. rule: m7-battle-tactical §2.5</summary>
    public static List<Tile> DiscTiles(int radius)
    {
        int b = BoundFor(radius);
        var l = new List<Tile>();
        for (int r = -b; r <= b; r++) for (int q = -b; q <= b; q++) { var t = new Tile(q, r); if (InDisc(t, radius)) l.Add(t); }
        l.Sort((x, y) => Order(x).CompareTo(Order(y)));
        return l;
    }

    /// <summary>Tile order: north to south by the centre (2r + q), then west to east (q). rule: m7-battle-tactical §2.1</summary>
    public static long Order(Tile t) => (long)t.South * 100_000 + t.X;

    /// <summary>On a disc of radius R hex steps: the true distance of the centre, q² + qr + r², is at most R². rule: m7-battle-tactical §2.5</summary>
    public static bool InDisc(Tile t, int radius) => (long)t.X * t.X + (long)t.X * t.Y + (long)t.Y * t.Y <= (long)radius * radius;

    public bool In(Tile t) => InDisc(t, Radius);
    public int Idx(Tile t) => (t.Y + Bound) * _w + (t.X + Bound);
    public Tile At(int idx) => new(idx % _w - Bound, idx / _w - Bound);
    public int Size => _w * _w;
    public bool IsDebris(Tile t) => In(t) && _debris[Idx(t)];
    public int PieceOf(Tile t) => In(t) ? _piece[Idx(t)] : -1;
    /// <summary>Free of debris and on the field.</summary>
    public bool Open(Tile t) => In(t) && !_debris[Idx(t)];

    /// <summary>A field hex with at least one of its 6 neighbours off the field. rule: m7-battle-tactical §2.5</summary>
    public bool IsEdge(Tile t)
    {
        if (!In(t)) return false;
        for (int d = 0; d < Dirs.Count; d++) if (!In(t.Step(d))) return true;
        return false;
    }

    /// <summary>Hex steps between a and b. rule: m7-battle-tactical §2.4</summary>
    public static int Steps(Tile a, Tile b)
    {
        int dq = b.X - a.X, dr = b.Y - a.Y;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    /// <summary>Tile b is within r hex steps of a. rule: m7-battle-tactical §2.4</summary>
    public static bool Within(Tile a, Tile b, int r) => Steps(a, b) <= r;

    /// <summary>The squared true distance between centres, in hex steps: dq² + dq dr + dr² (an integer; for nearest-tile choices and ties). rule: m7-battle-tactical §2.4</summary>
    public static long Dist2(Tile a, Tile b)
    {
        long dq = b.X - a.X, dr = b.Y - a.Y;
        return dq * dq + dq * dr + dr * dr;
    }

    /// <summary>
    /// The line from the centre of a to the centre of b is clear of debris (a and b themselves never block): it passes through the inside of no
    /// other debris hex, and where it runs exactly along an edge it is blocked only when both hexes of that edge are debris. Cached per pair.
    /// rule: m7-battle-tactical §6.2
    /// </summary>
    public bool Clear(Tile a, Tile b) => Clear(a, b, null);

    /// <summary>As <see cref="Clear(Tile, Tile)"/> with extra blocking tiles (ships, when ShipsBlockFire is on); not cached.</summary>
    public bool Clear(Tile a, Tile b, Func<Tile, bool>? extraBlock)
    {
        if (extraBlock == null)
        {
            if (!In(a) || !In(b)) return Walk(a, b, null);
            long key = ((long)Idx(a) << 32) | (uint)Idx(b);
            if (_lineCache.TryGetValue(key, out var v)) return v;
            v = Walk(a, b, null);
            _lineCache[key] = v;
            return v;
        }
        return Walk(a, b, extraBlock);
    }

    /// <summary>The same line test with only the given tiles blocking (true debris ignored): lines as a side knows them (its known debris). Not cached.</summary>
    public bool ClearBy(Tile a, Tile b, Func<Tile, bool> blocks) => Walk(a, b, blocks, false);

    private bool Walk(Tile a, Tile b, Func<Tile, bool>? extra, bool debris = true)
    {
        if (a == b) return true;
        bool Blocks(Tile t) => !(t == a || t == b) && ((debris && IsDebris(t)) || (extra != null && extra(t)));
        var g = HexLine.Of(b - a);
        foreach (var o in g.Inside) if (Blocks(a + o)) return false;
        foreach (var (o1, o2) in g.Edges) if (Blocks(a + o1) && Blocks(a + o2)) return false;
        return true;
    }

    /// <summary>Field diameter from the total capital footprint F: clamp(FieldBase + FieldPerRoot x isqrt(F), FieldMin, FieldMax), rounded up to even. rule: m7-battle-tactical §2.6</summary>
    public static int DiameterFor(int footprintTotal, TacticalParams p, bool owned = false)
    {
        // a battle in an owned system may use its own base (FieldBaseOwned, -1 = FieldBase; report 22). rule: m7-battle-tactical §2.6
        int d = (owned && p.FieldBaseOwned >= 0 ? p.FieldBaseOwned : p.FieldBase) + p.FieldPerRoot * ISqrt(footprintTotal);
        d = Math.Clamp(d, p.FieldMin, p.FieldMax);
        return d % 2 == 0 ? d : d + 1;
    }

    public static int ISqrt(int n)
    {
        if (n <= 0) return 0;
        int r = 0;
        while ((r + 1) * (r + 1) <= n) r++;
        return r;
    }
}

/// <summary>
/// The hexes a straight line between two hex centres passes through, by offset (pure geometry, the same for every field; cached). Exact rational
/// arithmetic in cube coordinates: a hex h is the set |dq − dr|, |dr − ds|, |ds − dq| ≤ 1 with d = point − h. rule: m7-battle-tactical §6.2
/// </summary>
public static class HexLine
{
    public sealed record Geometry(IReadOnlyList<Tile> Inside, IReadOnlyList<(Tile, Tile)> Edges);

    private static readonly ConcurrentDictionary<Tile, Geometry> Cache = new();

    public static Geometry Of(Tile offset) => Cache.GetOrAdd(offset, Build);

    // a rational t = N / D with D > 0
    private readonly record struct Q(long N, long D)
    {
        public static bool Less(Q a, Q b) => a.N * b.D < b.N * a.D;
    }

    private static Geometry Build(Tile off)
    {
        long bq = off.X, br = off.Y, bs = -bq - br;
        int n = Field.Steps(new Tile(0, 0), off);
        var cand = new HashSet<Tile>();
        for (int i = 0; i <= n; i++)
        {
            // the point i/n of the way, rounded every way, and its neighbours
            long[] fq = Around(i * bq, n), fr = Around(i * br, n);
            foreach (var q in fq) foreach (var r in fr)
                {
                    var t = new Tile((int)q, (int)r);
                    cand.Add(t);
                    for (int d = 0; d < Dirs.Count; d++) cand.Add(t.Step(d));
                }
        }
        var inside = new List<Tile>();
        var edges = new List<(Tile, Tile)>();
        var b = new Tile((int)bq, (int)br);
        foreach (var h in cand.OrderBy(Field.Order))
        {
            if (h == new Tile(0, 0) || h == b) continue;
            long hq = h.X, hr = h.Y, hs = -hq - hr;
            // the three constraints: -1 <= t c - e <= 1, for the pairs (q, r), (r, s), (s, q)
            (long c, long e, int i, int j)[] k = { (bq - br, hq - hr, 0, 1), (br - bs, hr - hs, 1, 2), (bs - bq, hs - hq, 2, 0) };
            Q lo = new(0, 1), hi = new(1, 1);
            bool strictZero = true, closedOk = true;
            int onEdge = -1; long onSign = 0;
            foreach (var (c, e, i, j) in k)
            {
                if (c == 0)
                {
                    if (Math.Abs(e) > 1) { closedOk = false; break; }
                    if (e != 0) { strictZero = false; onEdge = i * 3 + j; onSign = -e; } // the line lies on this boundary of h
                    continue;
                }
                // t in [(e - 1)/c, (e + 1)/c] (order by sign of c)
                Q a1 = c > 0 ? new(e - 1, c) : new(-(e + 1), -c), a2 = c > 0 ? new(e + 1, c) : new(-(e - 1), -c);
                if (Q.Less(lo, a1)) lo = a1;
                if (Q.Less(a2, hi)) hi = a2;
            }
            if (!closedOk || !Q.Less(lo, hi)) continue; // no piece of positive length
            if (strictZero) { inside.Add(h); continue; }
            // runs along an edge of h: the hex across that edge shares it. d = p - h has (d_i - d_j) = onSign (±1): the neighbour h + onSign (u_i - u_j)
            int ii = onEdge / 3, jj = onEdge % 3;
            long[] u = new long[3]; u[ii] += onSign; u[jj] -= onSign;
            var partner = new Tile((int)(hq + u[0]), (int)(hr + u[1]));
            if (partner == new Tile(0, 0) || partner == b) continue; // an end hex never blocks, so this edge cannot be blocked
            var pair = Field.Order(h) < Field.Order(partner) ? (h, partner) : (partner, h);
            if (!edges.Contains(pair)) edges.Add(pair);
        }
        return new Geometry(inside, edges);
    }

    /// <summary>floor and ceil of x / n (n > 0), or x / n alone when exact.</summary>
    private static long[] Around(long x, int n)
    {
        if (n == 0) return new[] { 0L };
        long f = x >= 0 ? x / n : -((-x + n - 1) / n);
        return f * n == x ? new[] { f } : new[] { f, f + 1 };
    }
}

/// <summary>
/// The system's master debris layout on a field of diameter FieldMax, built by its own generator seeded with the field seed (never the battle's).
/// rule: m7-battle-tactical §5.1, §5.2.
/// </summary>
public static class DebrisMaster
{
    public static List<(Tile T, int Piece)> Build(ulong fieldSeed, int debrisPercent, TacticalParams p)
    {
        var result = new List<(Tile, int)>();
        if (debrisPercent <= 0) return result;
        var rng = new GameRng(fieldSeed);
        int R = p.FieldMax / 2, b = Field.BoundFor(R), w = 2 * b + 1;
        var tiles = Field.DiscTiles(R);
        int Idx(Tile t) => (t.Y + b) * w + (t.X + b);
        bool In(Tile t) => Field.InDisc(t, R);
        var piece = Enumerable.Repeat(-1, w * w).ToArray();
        int target = tiles.Count * debrisPercent / 100, total = 0, pieces = 0;
        // next to a debris tile of another piece (or any piece when own = -1); on hexes every neighbour shares an edge
        bool TouchesOther(Tile t, int own)
        {
            for (int d = 0; d < Dirs.Count; d++)
            {
                var n = t.Step(d);
                if (In(n) && piece[Idx(n)] >= 0 && piece[Idx(n)] != own) return true;
            }
            return false;
        }
        for (int attempt = 0; attempt < p.DebrisAttempts && total < target; attempt++)
        {
            var seed = tiles[rng.NextInt(0, tiles.Count - 1)];
            if (piece[Idx(seed)] >= 0 || TouchesOther(seed, -1)) continue; // the attempt is spent
            int k = rng.NextInt(p.PieceMin, p.PieceMax);
            int id = pieces++;
            var mine = new List<Tile> { seed };
            piece[Idx(seed)] = id;
            while (mine.Count < k)
            {
                var cand = new SortedDictionary<long, Tile>(); // tile order
                foreach (var t in mine)
                    for (int d = 0; d < Dirs.Count; d++)
                    {
                        var n = t.Step(d);
                        if (In(n) && piece[Idx(n)] < 0 && !TouchesOther(n, id)) cand[Field.Order(n)] = n;
                    }
                if (cand.Count == 0) break;
                var nt = cand.Values.ElementAt(rng.NextInt(0, cand.Count - 1));
                piece[Idx(nt)] = id; mine.Add(nt);
            }
            total += mine.Count;
            foreach (var t in mine) result.Add((t, id));
        }
        result.Sort((x, y) => Field.Order(x.Item1).CompareTo(Field.Order(y.Item1)));
        return result;
    }
}
