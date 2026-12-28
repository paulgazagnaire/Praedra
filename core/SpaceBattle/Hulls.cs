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
        long la = a.BoxLengthMm / 2, wa = a.BoxWidthMm / 2, lb = b.BoxLengthMm / 2, wb = b.BoxWidthMm / 2;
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
