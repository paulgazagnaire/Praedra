namespace Praedra.Core.SpaceBattle;

/// <summary>From where somebody looks: a place in millimetres, how far, and which clouds the place itself lies in.</summary>
public readonly record struct Eye(long X, long Y, int RangeMm, ulong OwnClouds)
{
    /// <summary>It passes over stones up to this length, and looks over the one it is above. rule: m7-space-battle §6.2</summary>
    public int OverMm { get; init; }
}

/// <summary>
/// What a ship sees. The outline is the rule: rays from the ship's middle, each to the sight range, the first rock, or the near edge of the first cloud
/// the ship is not in itself; the ends joined up are the outline, and a ship is seen when one of the five points of its hull line lies inside. The battle
/// asks this class, and the screen draws the same points. rule: m7-space-battle §13
/// </summary>
public sealed class Sight
{
    private const int RayStep = 2 * SpaceMath.Degree;      // a ray every 2 degrees
    private const int EdgeSide = SpaceMath.Degree / 100;   // and at each edge of a rock or a cloud, with one a hundredth of a degree to either side
    private const int RaysPerCircle = 6;

    /// <summary>The five points of a hull line that are looked at and shot at, thousandths of the length ahead of the middle. rule: m7-space-battle §12.1</summary>
    public static readonly int[] HullPoints = { -400, -200, 0, 200, 400 };

    private readonly SpaceScene _scene;
    private readonly SpaceParams _p;
    private readonly (Circle C, int Cloud, long Length)[] _circles; // rocks have cloud -1

    public Sight(SpaceScene scene, SpaceParams p)
    {
        if (scene.Gas.Length > 64) throw new ArgumentException("At most 64 clouds.");
        _scene = scene; _p = p;
        _circles = scene.RockCircles.Select((c, i) => (c, -1, scene.RockLengths[i])).Concat(scene.Gas.SelectMany((g, i) => g.Circles.Select(c => (c, i, 0L)))).ToArray();
    }

    /// <summary>The clouds a place lies in, one bit each.</summary>
    public ulong CloudsAt(long x, long y)
    {
        ulong clouds = 0;
        foreach (var (c, cloud, _) in _circles) if (cloud >= 0 && SpaceMath.Length(x - c.X, y - c.Y) < c.R) clouds |= 1UL << cloud;
        return clouds;
    }

    /// <summary>A ship of this class at this place; in gas it sees a quarter. rule: m7-space-battle §13.1</summary>
    public Eye From(SpaceClass c, long x, long y)
    {
        ulong own = CloudsAt(x, y);
        return new Eye(x, y, own != 0 ? (int)((long)c.SightMm * _p.GasSightPercent / 100) : c.SightMm, own) { OverMm = c.OverStoneMm };
    }

    /// <summary>The outline, clockwise from north, millimetres. rule: m7-space-battle §13.2</summary>
    public IReadOnlyList<(long X, long Y)> Outline(in Eye eye)
    {
        var rays = new List<int>();
        for (int a = 0; a < SpaceMath.Turn; a += RayStep) rays.Add(a);
        Span<int> edges = stackalloc int[_circles.Length * RaysPerCircle];
        int n = Edges(eye, edges);
        for (int i = 0; i < n; i++) rays.Add(edges[i]);
        rays.Sort();
        var line = new List<(long X, long Y)>(rays.Count);
        for (int i = 0; i < rays.Count; i++) if (i == 0 || rays[i] != rays[i - 1]) line.Add(End(eye, rays[i]));
        return line;
    }

    /// <summary>Is one of the five points of this hull line inside the outline?</summary>
    public bool Sees(in Eye eye, SpaceClass c, in Motion m)
    {
        if (SpaceMath.Length(m.Xmm - eye.X, m.Ymm - eye.Y) > eye.RangeMm + c.LengthMm / 2) return false;
        Span<int> edges = stackalloc int[_circles.Length * RaysPerCircle];
        int n = Edges(eye, edges);
        foreach (int along in HullPoints)
        {
            var (x, y) = OnHull(c, m, along);
            if (Inside(eye, edges[..n], x, y)) return true;
        }
        return false;
    }

    /// <summary>Is this place inside the outline?</summary>
    public bool Sees(in Eye eye, long x, long y)
    {
        Span<int> edges = stackalloc int[_circles.Length * RaysPerCircle];
        return Inside(eye, edges[..Edges(eye, edges)], x, y);
    }

    /// <summary>A point of the hull line, so many thousandths of the length ahead of the middle.</summary>
    public static (long X, long Y) OnHull(SpaceClass c, in Motion m, int along)
    {
        long d = (long)c.LengthMm * along / 1000;
        return (m.Xmm + SpaceMath.Scale(d, SpaceMath.Sin(m.H)), m.Ymm + SpaceMath.Scale(d, SpaceMath.Cos(m.H)));
    }

    /// <summary>The same on the hull as it is drawn: what is aimed at and struck. rule: m7-space-battle §6.1 (order 217)</summary>
    public static (long X, long Y) OnTarget(SpaceClass c, in Motion m, int along)
    {
        long d = (long)c.BoxLengthMm * along / 1000;
        return (m.Xmm + SpaceMath.Scale(d, SpaceMath.Sin(m.H)), m.Ymm + SpaceMath.Scale(d, SpaceMath.Cos(m.H)));
    }

    /// <summary>Only the two rays on either side of a point decide whether it lies inside: it does when it is on the near side of the line between their ends.</summary>
    private bool Inside(in Eye eye, ReadOnlySpan<int> edges, long x, long y)
    {
        long dx = x - eye.X, dy = y - eye.Y, d = SpaceMath.Length(dx, dy);
        if (d == 0) return true;
        if (d > eye.RangeMm) return false;
        int at = SpaceMath.Direction(dx, dy), below = at / RayStep * RayStep, above = below + RayStep; // above may be a full turn: north again
        foreach (int e in edges)
        {
            if (e <= at) below = Math.Max(below, e); else above = Math.Min(above, e);
        }
        var a = End(eye, below);
        var b = End(eye, SpaceMath.Wrap(above));
        // clockwise from a to b: the eye is to the right of that line
        return (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X) <= 0;
    }

    /// <summary>The rays at the edges of every rock and cloud in range, not sorted.</summary>
    private int Edges(in Eye eye, Span<int> to)
    {
        int n = 0;
        foreach (var (c, cloud, _) in _circles)
        {
            if (cloud >= 0 && (eye.OwnClouds >> cloud & 1) != 0) continue;
            long dx = c.X - eye.X, dy = c.Y - eye.Y, d = SpaceMath.Length(dx, dy);
            if (d <= c.R || d - c.R >= eye.RangeMm) continue;
            int middle = SpaceMath.Direction(dx, dy), half = SpaceMath.Direction(c.R, SpaceMath.Root(d * d - c.R * c.R));
            for (int side = -1; side <= 1; side += 2)
                for (int k = -1; k <= 1; k++) to[n++] = SpaceMath.Wrap((long)middle + side * (long)half + k * EdgeSide);
        }
        return n;
    }

    /// <summary>Where a ray ends.</summary>
    private (long X, long Y) End(in Eye eye, int ray)
    {
        long ux = SpaceMath.Sin(ray), uy = SpaceMath.Cos(ray), far = eye.RangeMm;
        foreach (var (c, cloud, length) in _circles)
        {
            if (cloud >= 0 && (eye.OwnClouds >> cloud & 1) != 0) continue;
            long dx = c.X - eye.X, dy = c.Y - eye.Y, ahead = (dx * ux + dy * uy) >> SpaceMath.UnitShift;
            if (ahead <= 0 || ahead - c.R >= far || cloud < 0 && SpaceScene.Above(eye.X, eye.Y, eye.OverMm, c, length)) continue; // who is above a stone looks over it. rule: m7-space-battle §6.2
            long beside = Math.Abs(dx * uy - dy * ux) >> SpaceMath.UnitShift;
            if (beside >= c.R) continue;
            far = Math.Min(far, Math.Max(0, ahead - SpaceMath.Root(c.R * c.R - beside * beside)));
        }
        return (eye.X + SpaceMath.Scale(far, ux), eye.Y + SpaceMath.Scale(far, uy));
    }

    /// <summary>No rock between, whatever the gas and however far: how a ship is seen that has just fired. rule: m7-space-battle §13.5</summary>
    public bool SeesFire(in Eye eye, SpaceClass c, in Motion m)
    {
        foreach (int along in HullPoints)
        {
            var (x, y) = OnHull(c, m, along);
            if (_scene.Open(eye.X, eye.Y, eye.OverMm, x, y, c.OverStoneMm)) return true;
        }
        return false;
    }
}
