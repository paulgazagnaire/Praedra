using Praedra.Core.Clock;

namespace Praedra.Core.TacticalBattle;

/// <summary>A tile of the lattice: x grows east, y grows south (12 o'clock = smallest y). rule: m7-battle-tactical §2.1</summary>
public readonly record struct Tile(int X, int Y)
{
    public Tile Step(int dir) => new(X + Dirs.Dx[dir], Y + Dirs.Dy[dir]);
    public override string ToString() => $"({X},{Y})";
}

/// <summary>The 8 directions, clockwise from north: 0 N, 1 NE, 2 E, 3 SE, 4 S, 5 SW, 6 W, 7 NW. rule: m7-battle-tactical §2.2</summary>
public static class Dirs
{
    public static readonly int[] Dx = { 0, 1, 1, 1, 0, -1, -1, -1 };
    public static readonly int[] Dy = { -1, -1, 0, 1, 1, 1, 0, -1 };
    public static bool Diagonal(int d) => (d & 1) == 1;

    /// <summary>The direction of a one-tile step from a to b, or -1.</summary>
    public static int Of(Tile a, Tile b)
    {
        int dx = b.X - a.X, dy = b.Y - a.Y;
        for (int d = 0; d < 8; d++) if (Dx[d] == dx && Dy[d] == dy) return d;
        return -1;
    }

    /// <summary>
    /// The nearest of the 8 directions to the bearing from a to b (by angle; exact ties to the lower index). Compares cos via integer dot products:
    /// for a diagonal the dot is divided by sqrt 2, so dot² x 2 is compared against dot² x ... (squares keep signs). rule: m7-battle-tactical §11 (Attack: turn the side to the target).
    /// </summary>
    public static int Toward(Tile a, Tile b)
    {
        long dx = b.X - a.X, dy = b.Y - a.Y;
        if (dx == 0 && dy == 0) return 0;
        int best = 0; long bn = 0, bd = 1; bool first = true;
        for (int d = 0; d < 8; d++)
        {
            long dot = Dx[d] * dx + Dy[d] * dy;
            if (dot <= 0) continue;
            // cos = dot / (|v| x len_d); compare dot² / len_d² (len² 1 or 2): the |v| factor is common
            long num = dot * dot, den = Diagonal(d) ? 2 : 1;
            if (first || num * bd > bn * den) { best = d; bn = num; bd = den; first = false; }
        }
        return best;
    }

    /// <summary>Turning one 45 degree step from <paramref name="from"/> toward <paramref name="to"/> by the shorter way; 180 degrees goes clockwise. rule: m7-battle-tactical §7.3</summary>
    public static int TurnStep(int from, int to)
    {
        int cw = ((to - from) % 8 + 8) % 8;
        if (cw == 0) return from;
        return cw <= 4 ? (from + 1) % 8 : (from + 7) % 8;
    }

    public static int TurnsBetween(int from, int to)
    {
        int cw = ((to - from) % 8 + 8) % 8;
        return cw <= 4 ? cw : 8 - cw;
    }
}

/// <summary>
/// The round field and its debris for one battle: tiles of a disc of diameter D (even), debris cropped from the system's master layout, lines between tiles.
/// rule: m7-battle-tactical §2, §5, §6.2.
/// </summary>
public sealed class Field
{
    public int D { get; }
    public int Radius => D / 2;
    private readonly int _r2;
    private readonly int _w; // array width = D + 1, offset Radius
    private readonly bool[] _debris;
    private readonly Dictionary<long, bool> _lineCache = new(); // lookup only, never iterated
    /// <summary>Field tiles in tile order (y, then x).</summary>
    public IReadOnlyList<Tile> Tiles { get; }
    public IReadOnlyList<Tile> DebrisTiles { get; }
    /// <summary>Piece number of each debris tile (creation order in the master layout), -1 for none.</summary>
    private readonly int[] _piece;

    public Field(int d, IReadOnlyCollection<(Tile T, int Piece)> debris)
    {
        if (d < 2 || d % 2 != 0) throw new ArgumentException("field diameter must be even");
        D = d; _r2 = Radius * Radius; _w = d + 1;
        _debris = new bool[_w * _w];
        _piece = Enumerable.Repeat(-1, _w * _w).ToArray();
        var tiles = new List<Tile>();
        for (int y = -Radius; y <= Radius; y++)
            for (int x = -Radius; x <= Radius; x++)
                if (x * x + y * y <= _r2) tiles.Add(new Tile(x, y));
        Tiles = tiles;
        foreach (var (t, p) in debris)
            if (In(t)) { _debris[Idx(t)] = true; _piece[Idx(t)] = p; }
        DebrisTiles = tiles.Where(IsDebris).ToList();
    }

    /// <summary>On the field: x² + y² &lt;= (D/2)². rule: m7-battle-tactical §2.5</summary>
    public bool In(Tile t) => t.X * t.X + t.Y * t.Y <= _r2;
    public int Idx(Tile t) => (t.Y + Radius) * _w + (t.X + Radius);
    public bool IsDebris(Tile t) => In(t) && _debris[Idx(t)];
    public int PieceOf(Tile t) => In(t) ? _piece[Idx(t)] : -1;
    /// <summary>Free of debris and on the field.</summary>
    public bool Open(Tile t) => In(t) && !_debris[Idx(t)];

    /// <summary>A field tile with at least one of its 8 neighbours off the field. rule: m7-battle-tactical §2.5</summary>
    public bool IsEdge(Tile t)
    {
        if (!In(t)) return false;
        for (int d = 0; d < 8; d++) if (!In(t.Step(d))) return true;
        return false;
    }

    /// <summary>Tile b is within r tiles of a: dx² + dy² &lt;= r² + r. rule: m7-battle-tactical §2.4</summary>
    public static bool Within(Tile a, Tile b, int r)
    {
        long dx = b.X - a.X, dy = b.Y - a.Y;
        return dx * dx + dy * dy <= (long)r * r + r;
    }

    public static long Dist2(Tile a, Tile b)
    {
        long dx = b.X - a.X, dy = b.Y - a.Y;
        return dx * dx + dy * dy;
    }

    /// <summary>
    /// The line from the centre of a to the centre of b is clear of debris (a and b themselves never block). Through a lattice corner the line is
    /// blocked only when both tiles it squeezes between are debris. Cached per pair (debris never changes in a battle). rule: m7-battle-tactical §6.2
    /// </summary>
    public bool Clear(Tile a, Tile b) => Clear(a, b, null);

    /// <summary>As <see cref="Clear(Tile, Tile)"/> with extra blocking tiles (ships, when ShipsBlockFire is on); not cached.</summary>
    public bool Clear(Tile a, Tile b, Func<Tile, bool>? extraBlock)
    {
        if (extraBlock == null)
        {
            long key = ((long)Idx(a) << 32) | (uint)Idx(b);
            if (!In(a) || !In(b)) return Walk(a, b, null);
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
        int nx = Math.Abs(b.X - a.X), ny = Math.Abs(b.Y - a.Y);
        int sx = Math.Sign(b.X - a.X), sy = Math.Sign(b.Y - a.Y);
        int x = a.X, y = a.Y, ix = 0, iy = 0;
        bool Blocks(Tile t) => !(t == a || t == b) && ((debris && IsDebris(t)) || (extra != null && extra(t)));
        while (ix < nx || iy < ny)
        {
            // compare where the line crosses the next vertical edge (ix + 0.5) / nx and the next horizontal edge (iy + 0.5) / ny
            long l = (1L + 2 * ix) * ny, r = (1L + 2 * iy) * nx;
            if (l == r)
            {
                // exactly through a corner: blocked only if both side tiles block
                var s1 = new Tile(x + sx, y); var s2 = new Tile(x, y + sy);
                if (Blocks(s1) && Blocks(s2)) return false;
                x += sx; y += sy; ix++; iy++;
            }
            else if (l < r) { x += sx; ix++; }
            else { y += sy; iy++; }
            if (Blocks(new Tile(x, y))) return false;
        }
        return true;
    }

    /// <summary>Field diameter from the total capital footprint F: clamp(FieldBase + FieldPerRoot x isqrt(F), FieldMin, FieldMax), rounded up to even. rule: m7-battle-tactical §2.6</summary>
    public static int DiameterFor(int footprintTotal, TacticalParams p)
    {
        int d = p.FieldBase + p.FieldPerRoot * ISqrt(footprintTotal);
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
        int R = p.FieldMax / 2, r2 = R * R;
        var tiles = new List<Tile>();
        for (int y = -R; y <= R; y++) for (int x = -R; x <= R; x++) if (x * x + y * y <= r2) tiles.Add(new Tile(x, y));
        int w = p.FieldMax + 1;
        int Idx(Tile t) => (t.Y + R) * w + (t.X + R);
        bool In(Tile t) => t.X * t.X + t.Y * t.Y <= r2;
        var piece = Enumerable.Repeat(-1, w * w).ToArray();
        int target = tiles.Count * debrisPercent / 100, total = 0, pieces = 0;
        int[] edge = { 0, 2, 4, 6 };
        // edge-adjacent to a debris tile of another piece (or any piece when own = -1)
        bool TouchesOther(Tile t, int own)
        {
            foreach (int d in edge)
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
                var cand = new SortedSet<(int, int)>(); // (y, x): tile order
                foreach (var t in mine)
                    foreach (int d in edge)
                    {
                        var n = t.Step(d);
                        if (In(n) && piece[Idx(n)] < 0 && !TouchesOther(n, id)) cand.Add((n.Y, n.X));
                    }
                if (cand.Count == 0) break;
                var pick = cand.ElementAt(rng.NextInt(0, cand.Count - 1));
                var nt = new Tile(pick.Item2, pick.Item1);
                piece[Idx(nt)] = id; mine.Add(nt);
            }
            total += mine.Count;
            foreach (var t in mine) result.Add((t, id));
        }
        result.Sort((a, b) => a.Item1.Y != b.Item1.Y ? a.Item1.Y.CompareTo(b.Item1.Y) : a.Item1.X.CompareTo(b.Item1.X));
        return result;
    }
}
