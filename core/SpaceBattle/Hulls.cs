namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The room that the hull of one ship shuts for the middle of another: both hulls as boxes, length by width, turned as they lie. Two such boxes lie clear of one another when a line along a
/// side of one of them lies between the two; so the shut room is what the four strips between these lines have in common, a figure with up to eight sides. rule: m7-space-battle §6.1
/// </summary>
internal readonly struct Hulls
{
    private readonly long _sinA, _cosA, _sinB, _cosB;           // the two noses
    private readonly long _alongA, _acrossA, _alongB, _acrossB; // half of the four strips

    public Hulls(SpaceClass a, int noseA, SpaceClass b, int noseB)
    {
        (_sinA, _cosA, _sinB, _cosB) = (SpaceMath.Sin(noseA), SpaceMath.Cos(noseA), SpaceMath.Sin(noseB), SpaceMath.Cos(noseB));
        int off = SpaceMath.Wrap((long)noseB - noseA);
        long sin = Math.Abs(SpaceMath.Sin(off)), cos = Math.Abs(SpaceMath.Cos(off));
        long la = a.LengthMm / 2, wa = a.WidthMm / 2, lb = b.LengthMm / 2, wb = b.WidthMm / 2;
        _alongA = la + SpaceMath.Scale(lb, cos) + SpaceMath.Scale(wb, sin); _acrossA = wa + SpaceMath.Scale(lb, sin) + SpaceMath.Scale(wb, cos);
        _alongB = lb + SpaceMath.Scale(la, cos) + SpaceMath.Scale(wa, sin); _acrossB = wb + SpaceMath.Scale(la, sin) + SpaceMath.Scale(wa, cos);
    }

    /// <summary>The air between the two hulls when their middles lie this far apart; less than 0 = the hulls lie over one another by so much.</summary>
    public long Air(long dx, long dy)
    {
        long a = Math.Max(Math.Abs(SpaceMath.Scale(dx, _sinA) + SpaceMath.Scale(dy, _cosA)) - _alongA, Math.Abs(SpaceMath.Scale(dx, _cosA) - SpaceMath.Scale(dy, _sinA)) - _acrossA);
        long b = Math.Max(Math.Abs(SpaceMath.Scale(dx, _sinB) + SpaceMath.Scale(dy, _cosB)) - _alongB, Math.Abs(SpaceMath.Scale(dx, _cosB) - SpaceMath.Scale(dy, _sinB)) - _acrossB);
        return Math.Max(a, b);
    }

    /// <summary>The eight lines along which the middle of the one can lie with this much air to the other: the direction across each line, and how far off it runs.</summary>
    public void Lines(List<(long X, long Y, long Off)> lines, long x, long y, long air)
    {
        void Add(long nx, long ny, long half)
        {
            long at = SpaceMath.Scale(x, nx) + SpaceMath.Scale(y, ny);
            lines.Add((nx, ny, at + half + air)); lines.Add((nx, ny, at - half - air));
        }
        Add(_sinA, _cosA, _alongA); Add(_cosA, -_sinA, _acrossA); Add(_sinB, _cosB, _alongB); Add(_cosB, -_sinB, _acrossB);
    }
}

/// <summary>
/// How near two ships may come to one another under way. Friends: to a circle, for they pass over and under one another. Two big enemies: nobody flies over the other one, so the hull of each is a
/// row of circles, turned as it lies, and they pass one another flank by flank. A small ship and any enemy: a circle, the clear space. rule: m7-space-battle §6.1
/// </summary>
internal readonly struct Berth
{
    private readonly SpaceClass _a, _b;
    private readonly long _far, _air, _least, _last, _here;
    private readonly bool _hulls;
    /// <summary>The last metres of air between two hulls: a way is laid out with the first, for it is looked at every third tick only; the safe stop holds a ship at the second. rule: m7-space-battle §Numbers (in the code)</summary>
    public const int LastMm = 5000, TouchMm = 2000;
    private const long No = long.MaxValue;

    /// <summary>
    /// More = air on top of what the rules ask for; less than 0 for two that have less already: they come no nearer still. Least = never nearer than this, whatever the hulls say: the one it attacks.
    /// Last = nearer than that is allowed too, as long as so much air is left between the two hulls themselves; not said = it is not.
    /// Here = and only while the two middles stay so far apart: it may turn there and fly off, but not go past through the last metres.
    /// </summary>
    public Berth(SpaceParams p, SpaceClass a, SpaceClass b, long more = 0, long least = 0, long last = No, long here = 0)
    {
        (_a, _b, _least, _hulls, _last, _here) = (a, b, least, p.ByHull(a, b), last, here);
        _far = p.PassMm(a, b) + more;
        _air = p.HullGapM * 1000L + more;
    }

    /// <summary>It is the hulls that count, so it matters how the two noses point.</summary>
    public bool ByHull => _hulls;

    /// <summary>The middles so far apart, and the noses of the two.</summary>
    public bool TooNear(long dx, long dy, int noseA, int noseB) => dx * dx + dy * dy is var d && (d < _least * _least || d < _far * _far && (!_hulls || Air(_a, noseA, _b, noseB, dx, dy) < _air && (_last == No || d < _here * _here || new Hulls(_a, noseA, _b, noseB).Air(dx, dy) < _last)));
    public bool TooNear(in Motion a, in Motion b) => TooNear(a.Xmm - b.Xmm, a.Ymm - b.Ymm, a.H, b.H);

    /// <summary>The air between two hulls in their circles when the middles lie this far apart; less than 0 = the circles lie over one another by so much.</summary>
    public static long Air(SpaceClass a, int noseA, SpaceClass b, int noseB, long dx, long dy)
    {
        long both = a.RoundMm + b.RoundMm;
        if (a.Pieces == 1 && b.Pieces == 1) return SpaceMath.Length(dx, dy) - both;
        long sa = a.Pieces == 1 ? 0 : SpaceMath.Scale(a.HalfPieceMm, SpaceMath.Sin(noseA)), ca = a.Pieces == 1 ? 0 : SpaceMath.Scale(a.HalfPieceMm, SpaceMath.Cos(noseA));
        long sb = b.Pieces == 1 ? 0 : SpaceMath.Scale(b.HalfPieceMm, SpaceMath.Sin(noseB)), cb = b.Pieces == 1 ? 0 : SpaceMath.Scale(b.HalfPieceMm, SpaceMath.Cos(noseB)), least = long.MaxValue;
        for (int i = 1 - a.Pieces; i < a.Pieces; i += 2)
            for (int j = 1 - b.Pieces; j < b.Pieces; j += 2)
            {
                long x = dx + i * sa - j * sb, y = dy + i * ca - j * cb;
                least = Math.Min(least, x * x + y * y);
            }
        return SpaceMath.Root(least) - both;
    }
}
