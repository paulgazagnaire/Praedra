namespace Praedra.Core.SpaceBattle;

// a stand-in until the Space lead's own file is here
internal sealed class Boxes
{
    private readonly List<(SpaceShip S, long Sin, long Cos, long X, long Y, long WasX, long WasY, long Long, long Wide)> _all = new();
    public void Fill(IReadOnlyList<SpaceShip> units)
    {
        _all.Clear();
        foreach (var s in units) if (s.Out) _all.Add((s, SpaceMath.Sin(s.M.H), SpaceMath.Cos(s.M.H), s.M.Xmm, s.M.Ymm, (s.M.X - s.M.VX) / 1000, (s.M.Y - s.M.VY) / 1000, s.Class.LengthMm / 2, s.Class.WidthMm / 2));
    }
    public int[] Over(SpaceShip s) => _all.Where(o => o.S == s || o.S.Side == s.Side && new Hulls(s.Class, s.M.H, o.S.Class, o.S.M.H).Air(o.X - s.M.Xmm, o.Y - s.M.Ymm) < 0).Select(o => o.S.Id).ToArray();
    public (int Unit, long Millionths, int Along, int Across) First(long ax, long ay, long bx, long by, int[] passes, bool still)
    {
        var best = (Unit: -1, Far: long.MaxValue, 0, 0);
        foreach (var o in _all)
        {
            if (Array.IndexOf(passes, o.S.Id) >= 0) continue;
            if (Cut(o.Sin, o.Cos, ax - (still ? o.X : o.WasX), ay - (still ? o.Y : o.WasY), bx - o.X, by - o.Y, o.Long, o.Wide) is { } c && c.Far < best.Far) best = (o.S.Id, c.Far, (int)(c.L * 500 / o.Long), (int)(c.W * 500 / o.Wide));
        }
        return best;
    }
    public int FriendInTheWay(SpaceShip s, long x, long y, long toX, long toY, int ticks)
    {
        foreach (var o in _all)
            if (o.S != s && o.S.Side == s.Side && new Hulls(s.Class, s.M.H, o.S.Class, o.S.M.H).Air(o.X - s.M.Xmm, o.Y - s.M.Ymm) >= 0
                && Cut(o.Sin, o.Cos, x - o.X, y - o.Y, toX - o.X - o.S.M.VX * ticks / 1000, toY - o.Y - o.S.M.VY * ticks / 1000, o.Long + 40_000, o.Wide + 40_000) != null) return o.S.Id;
        return -1;
    }
    private static (long Far, long L, long W)? Cut(long sin, long cos, long ax, long ay, long bx, long by, long half, long wide)
    {
        long al = SpaceMath.Scale(ax, sin) + SpaceMath.Scale(ay, cos), aw = SpaceMath.Scale(ax, cos) - SpaceMath.Scale(ay, sin), bl = SpaceMath.Scale(bx, sin) + SpaceMath.Scale(by, cos), bw = SpaceMath.Scale(bx, cos) - SpaceMath.Scale(by, sin);
        long from = 0, to = 1_000_000;
        foreach (var (a, d, h) in new[] { (al, bl - al, half), (aw, bw - aw, wide) })
        {
            if (d == 0) { if (Math.Abs(a) > h) return null; continue; }
            long p = (long)((Int128)(-h - a) * 1_000_000 / d), q = (long)((Int128)(h - a) * 1_000_000 / d);
            from = Math.Max(from, Math.Min(p, q)); to = Math.Min(to, Math.Max(p, q));
            if (from > to) return null;
        }
        return (from, al + (bl - al) * from / 1_000_000, aw + (bw - aw) * from / 1_000_000);
    }
}
