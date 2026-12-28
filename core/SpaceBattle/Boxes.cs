namespace Praedra.Core.SpaceBattle;

/// <summary>Whom a line meets first: which unit, how far along the line (millionths), and where on its hull, in thousandths of its length from the middle to the bow and of its width to the right.</summary>
internal readonly record struct Met(int Unit, int Part, int Along, int Across)
{
    public static readonly Met Nobody = new(-1, 0, 0, 0);
}

/// <summary>
/// Every hull that is out as a box, length by width as it is drawn, as it lies in this tick, with the way it came in the tick: what the straight line of a shell strikes, and which own ship stands before a gun.
/// Filled once a tick, asked for every shell. No draw in it. rule: m7-space-battle §12 (order 162), §6.1 (order 217)
/// </summary>
internal sealed class Boxes(int most)
{
    public const int Whole = 1_000_000;
    /// <summary>So much air a gun wants between its line and an own hull. rule: m7-space-battle §12 (order 162)</summary>
    public const long FriendAirMm = 40_000;

    private struct Box
    {
        public int Unit, Side;
        public bool Craft; // a squadron
        public long X, Y, MoveX, MoveY, Sin, Cos, HalfLong, HalfWide, Round; // the middle, how far it came in this tick, the nose, and a circle that the hull lies in
    }
    private readonly Box[] _all = new Box[most];
    private int _count;

    private const int Hulk = -1, Nobodys = -2; // a hulk is nobody's friend: no gun waits for it, and no shell flies through it

    /// <summary>All that is out, and the hulks that burn in one piece. rule: m7-space-battle §12.15</summary>
    public void Fill(IReadOnlyList<SpaceShip> units, int tick = int.MaxValue)
    {
        _count = 0;
        foreach (var u in units)
        {
            bool burns = u.Burns(tick);
            if (!u.Out && !burns) continue;
            var m = burns ? u.Hulk : u.M;
            long l = u.Class.BoxLengthMm / 2, w = u.Class.BoxWidthMm / 2;
            _all[_count++] = new Box
            {
                Unit = u.Id, Side = burns ? Hulk : u.Side, Craft = u.Squadron != null, X = m.Xmm, Y = m.Ymm, MoveX = m.VX / 1000, MoveY = m.VY / 1000, Sin = SpaceMath.Sin(m.H), Cos = SpaceMath.Cos(m.H), HalfLong = l, HalfWide = w, Round = l + w,
            };
        }
    }

    /// <summary>The first hull on the way that a shell flies in this tick, while the hulls came the way they came. Whoever is in <paramref name="passes"/> is not struck; of two at the same place the lower number.</summary>
    /// <param name="still">The hulls lie where they are now for the whole line: for a gun whose shot is there at once.</param>
    /// <param name="side">Who fires: its own squadrons fly over and under its shells.</param>
    /// <param name="through">Its shells fly through its own ships too. rule: m7-space-battle §12.17</param>
    public Met First(long ax, long ay, long bx, long by, ReadOnlySpan<int> passes, bool still = false, int side = Nobodys, bool through = false)
    {
        var first = Met.Nobody; int near = Whole + 1;
        for (int i = 0; i < _count; i++)
        {
            ref readonly var b = ref _all[i];
            long fromX = ax - b.X + (still ? 0 : b.MoveX), fromY = ay - b.Y + (still ? 0 : b.MoveY), toX = bx - b.X, toY = by - b.Y;
            if (Beside(fromX, toX, b.Round) || Beside(fromY, toY, b.Round)) continue;
            int part = Enters(b, fromX, fromY, toX, toY, 0);
            if (part < 0 || part >= near || b.Side == side && (b.Craft || through) || passes.Contains(b.Unit)) continue;
            near = part;
            long x = fromX + (toX - fromX) * part / Whole, y = fromY + (toY - fromY) * part / Whole;
            long along = SpaceMath.Scale(x, b.Sin) + SpaceMath.Scale(y, b.Cos), across = SpaceMath.Scale(x, b.Cos) - SpaceMath.Scale(y, b.Sin);
            first = new Met(b.Unit, part, Share(along, b.HalfLong), Share(across, b.HalfWide));
        }
        return first;
    }

    /// <summary>The first own hull that lies between a gun and its aim, or will when the shell gets there after so many ticks: the ship flies on as it does. Whoever lies over or under the shooter is in nobody's way, and neither is a squadron. -1 = free.</summary>
    /// <param name="passes">What <see cref="Over"/> gives for the shooter.</param>
    public int FriendInTheWay(int side, long x, long y, long aimX, long aimY, int ticks, ReadOnlySpan<int> passes, long airMm = FriendAirMm)
    {
        int friend = -1, near = Whole + 1;
        for (int i = 0; i < _count; i++)
        {
            ref readonly var b = ref _all[i];
            if (b.Side != side || b.Craft) continue;
            long fromX = x - b.X, fromY = y - b.Y, toX = aimX - b.X - b.MoveX * ticks, toY = aimY - b.Y - b.MoveY * ticks, round = b.Round + 2 * airMm;
            if (Beside(fromX, toX, round) || Beside(fromY, toY, round) || passes.Contains(b.Unit)) continue;
            int part = Enters(b, fromX, fromY, toX, toY, airMm);
            if (part >= 0 && part < near) (friend, near) = (b.Unit, part);
        }
        return friend;
    }

    /// <summary>The shooter, and whoever lies over or under it: a shell that it fires now strikes none of them.</summary>
    public static int[] Over(SpaceShip shooter, IReadOnlyList<SpaceShip> units, int but = -1, int tick = int.MaxValue)
    {
        var over = new List<int> { shooter.Id };
        foreach (var u in units)
        {
            bool burns = u.Burns(tick);
            if (!u.Out && !burns || u.Id == shooter.Id || u.Id == but) continue;
            var m = burns ? u.Hulk : u.M;
            long dx = m.Xmm - shooter.M.Xmm, dy = m.Ymm - shooter.M.Ymm, reach = (shooter.Class.LengthMm + shooter.Class.WidthMm + u.Class.LengthMm + u.Class.WidthMm) / 2;
            if (Math.Abs(dx) < reach && Math.Abs(dy) < reach && new Hulls(shooter.Class, shooter.M.H, u.Class, m.H).Air(dx, dy) < 0) over.Add(u.Id);
        }
        return over.ToArray();
    }

    /// <summary>Both ends lie on the same side, beyond the hull.</summary>
    private static bool Beside(long from, long to, long round) => from > round && to > round || from < -round && to < -round;

    private static int Share(long at, long half) => (int)Math.Clamp(at * 500 / Math.Max(1, half), -500, 500);

    /// <summary>Where a line comes into the hull, millionths of the line; 0 = it begins in it, -1 = it passes. The ends as seen from the middle of the hull, which stands still for this.</summary>
    private static int Enters(in Box b, long fromX, long fromY, long toX, long toY, long air)
    {
        long along = SpaceMath.Scale(fromX, b.Sin) + SpaceMath.Scale(fromY, b.Cos), across = SpaceMath.Scale(fromX, b.Cos) - SpaceMath.Scale(fromY, b.Sin);
        long alongTo = SpaceMath.Scale(toX, b.Sin) + SpaceMath.Scale(toY, b.Cos), acrossTo = SpaceMath.Scale(toX, b.Cos) - SpaceMath.Scale(toY, b.Sin);
        long into = 0, outOf = Whole;
        return Cut(along, alongTo - along, b.HalfLong + air, ref into, ref outOf) && Cut(across, acrossTo - across, b.HalfWide + air, ref into, ref outOf) ? (int)into : -1;
    }

    /// <summary>The part of the line that lies between two sides of the box; false when nothing is left of it.</summary>
    private static bool Cut(long from, long way, long half, ref long into, ref long outOf)
    {
        if (way == 0) return Math.Abs(from) <= half;
        long a = (-half - from) * Whole / way, b = (half - from) * Whole / way;
        if (a > b) (a, b) = (b, a);
        into = Math.Max(into, a); outOf = Math.Min(outOf, b);
        return into <= outOf;
    }
}
