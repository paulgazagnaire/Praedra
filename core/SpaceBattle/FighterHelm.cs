namespace Praedra.Core.SpaceBattle;

/// <summary>What only a squadron has: torpedoes for ships whose shield is down, and the tubes they leave from in pairs. rule: m7-space-battle §14.1, §14.7</summary>
public sealed record FighterKind(int Torpedoes, SpaceBattery? Tube)
{
    public bool Bomber => Torpedoes > 0;
}

/// <summary>A ship as the helm of a squadron looks at it: the two ends of its hull line now, and how far each moves in a tick while it flies and turns on as it does. Millimetres.
/// Its speed goes on changing as in this tick (GX, GY), when it brakes until it stands (Until). A ship that turns where it lies swings round its middle: Half long to its bow, at the heading H, by Turn each tick.</summary>
internal readonly record struct HullLine(int Id, long AX, long AY, long BX, long BY, long AVX, long AVY, long BVX, long BVY, long GX, long GY, int Until, long Half = 0, int H = 0, int Turn = 0)
{
    /// <summary>The two ends so many ticks ahead.</summary>
    public (long AX, long AY, long BX, long BY) After(int ticks)
    {
        if (Turn != 0) // rule: m7-space-battle §14.2: the straight line on which its bow leaves this moment lies up to a hull's width beside where it is two seconds later
        {
            int h = SpaceMath.Wrap(H + (long)Turn * ticks); long x0 = (AX + BX) / 2, y0 = (AY + BY) / 2, ex = SpaceMath.Scale(Half, SpaceMath.Sin(h)), ey = SpaceMath.Scale(Half, SpaceMath.Cos(h));
            return (x0 + ex, y0 + ey, x0 - ex, y0 - ey);
        }
        long k = Math.Min(ticks, Until), sum = k * (k + 1) / 2, x = GX * sum, y = GY * sum;
        return (AX + AVX * k + x, AY + AVY * k + y, BX + BVX * k + x, BY + BVY * k + y);
    }

    public static HullLine Of(int id, SpaceClass c, in Motion m, long wasVX, long wasVY)
    {
        var (ax, ay) = Sight.OnHull(c, m, 500); var (bx, by) = Sight.OnHull(c, m, -500);
        long vx = m.VX / 1000, vy = m.VY / 1000, tx = (ay - m.Ymm) * m.W / 57_295_780, ty = (m.Xmm - ax) * m.W / 57_295_780; // the bow end swings by its turn in radians
        long gx = (m.VX - wasVX) / 1000, gy = (m.VY - wasVY) / 1000, slows = SpaceMath.Length(gx, gy);
        bool brakes = slows > 0 && gx * vx + gy * vy < 0;
        if (m.W != 0 && m.Speed == 0) return new HullLine(id, ax, ay, bx, by, tx, ty, -tx, -ty, 0, 0, int.MaxValue, SpaceMath.Length(ax - bx, ay - by) / 2, m.H, m.W);
        return new HullLine(id, ax, ay, bx, by, vx + tx, vy + ty, vx - tx, vy - ty, brakes ? gx : 0, brakes ? gy : 0, brakes ? (int)(SpaceMath.Length(vx, vy) / slows) : int.MaxValue);
    }
}

/// <summary>
/// Flies a squadron: its way follows its nose, it is never slower than a share of its top speed, and after every step one full circle to port or to starboard is free,
/// so there is always a way out. It looks each tick where to go. rule: m7-space-battle §14.2
/// </summary>
internal sealed class FighterHelm
{
    private const int RayStep = 10 * SpaceMath.Degree, Loyal = 40 * SpaceMath.Degree; // it looks for a free way so many degrees apart, and stays on the side it has chosen until the other one is so much nearer
    private const int LookTicks = 25;               // it looks so far ahead, at full speed
    private const long BesideMm = 60_000;           // a way is laid this much wider than the room it must keep

    private const long DriftMm = 1000;              // a ship may be this much farther from where it seems to go, for every tick ahead: it steers and brakes too

    private readonly SpaceScene _scene;
    private readonly long _room;
    private readonly int _least;
    private readonly List<Circle> _rocks = new();   // of the squadron that is flown now: what it can come near
    private readonly List<HullLine> _hulls = new();
    private readonly List<Circle> _danger = new();
    private bool _edge;

    public FighterHelm(SpaceScene scene, SpaceParams p) { _scene = scene; _room = p.FighterRoomM * 1000L; _least = p.FighterLeastPercent; }

    public long Least(SpaceClass c) => c.TopSpeed * _least / 100;
    /// <summary>How tightly it turns at this speed, millimetres: speed / turn rate in radians.</summary>
    public static long Radius(SpaceClass c, long speed) => speed / 1000 * 57_295_780 / c.SwingRate;

    /// <summary>One tick: the nose turns, the speed changes by the push at most, and it moves along its nose.</summary>
    private static void Step(SpaceClass c, ref Motion m, int turn, long speed)
    {
        m.W = turn;
        m.H = SpaceMath.Wrap((long)m.H + turn);
        m.VX = SpaceMath.Scale(speed, SpaceMath.Sin(m.H)); m.VY = SpaceMath.Scale(speed, SpaceMath.Cos(m.H));
        m.X += m.VX; m.Y += m.VY;
    }

    private long Toward(SpaceClass c, long now, long want) => Math.Clamp(Math.Clamp(want, Least(c), c.TopSpeed), now - c.Push, now + c.Push);

    /// <summary>What it can come near while it brakes and flies a circle.</summary>
    private void LookRound(SpaceClass c, in Motion m, IReadOnlyList<HullLine> hulls, int notId)
    {
        long far = c.TopSpeed / 1000 * (LookTicks + 1) + 2 * Radius(c, Least(c)) + _room;
        _rocks.Clear(); _hulls.Clear();
        foreach (var r in _scene.RockCircles) if (SpaceMath.Length(r.X - m.Xmm, r.Y - m.Ymm) < far + r.R) _rocks.Add(r);
        foreach (var h in hulls) if (h.Id != notId && Routes.Near(h.AX, h.AY, h.BX, h.BY, m.Xmm, m.Ymm) < 2 * far) _hulls.Add(h);
        _edge = SpaceMath.Length(m.Xmm, m.Ymm) > _scene.RadiusMm - far;
    }

    private bool Free(in Motion m, int ticks, bool ships = true)
    {
        long x = m.Xmm, y = m.Ymm;
        if (_edge && SpaceMath.Length(x, y) > _scene.RadiusMm - _room) return false;
        foreach (var r in _rocks) if (SpaceMath.Length(r.X - x, r.Y - y) < r.R + _room) return false;
        if (!ships) return true;
        foreach (var h in _hulls)
        {
            var (ax, ay, bx, by) = h.After(ticks);
            if (Routes.Near(ax, ay, bx, by, x, y) < _room + ticks * DriftMm) return false;
        }
        return true;
    }

    /// <summary>From here it can brake to its least speed in a turn to this side and fly one full circle. The ships fly and turn on in the meantime as they do now.</summary>
    private bool Circles(SpaceClass c, Motion m, int side, bool ships = true)
    {
        long v = m.Speed, least = Least(c);
        for (int k = 1, round = 0; round <= 4 * c.QuarterTicks; k++)
        {
            v = Math.Max(least, v - c.Push);
            if (v == least) round++;
            Step(c, ref m, side * c.SwingRate, v);
            if (!Free(m, k, ships)) return false;
        }
        return true;
    }

    private bool Safe(SpaceClass c, in Motion m, ref int side)
    {
        if (_rocks.Count == 0 && _hulls.Count == 0 && !_edge) return true;
        if (!Free(m, 0)) return false;
        if (Circles(c, m, side)) return true;
        if (!Circles(c, m, -side)) return false;
        side = -side;
        return true;
    }

    /// <summary>It could fly on from here without a ship or a rock in its way.</summary>
    public bool Safe(SpaceClass c, in Motion m, IReadOnlyList<HullLine> hulls, int notId, ref int side) { LookRound(c, m, hulls, notId); return Safe(c, m, ref side); }

    /// <summary>
    /// One tick towards this place at this speed, round what stands in the way. <paramref name="hulls"/> are the ships where they are after this tick;
    /// <paramref name="danger"/>: circles it goes round when there is a way: the places in which its long friends turn, <paramref name="friends"/> of them, then the reach of enemy CIWS; it may be in one. <paramref name="notId"/> is the ship it comes out of or flies into, <paramref name="atId"/> the one it flies at: that one it does not go round, but it still turns off in time. <paramref name="side"/>: to which side it can turn away. rule: m7-space-battle §14.2
    /// </summary>
    public Motion Fly(SpaceClass c, Motion m, long toX, long toY, long speed, IReadOnlyList<HullLine> hulls, int notId, int atId, IReadOnlyList<Circle> danger, int friends, ref int side, ref int round)
    {
        LookRound(c, m, hulls, notId);
        int want = Heading(c, m, toX, toY, atId, danger, friends, ref round), turn = Math.Clamp(SpaceMath.Delta(m.H, want), -c.SwingRate, c.SwingRate);
        long v = Toward(c, m.Speed, speed), slow = Toward(c, m.Speed, 0);
        var next = m;
        Step(c, ref next, turn, v);
        if (Safe(c, next, ref side)) return next;
        // another turn, the nearest to the one it wants first, and slower
        Span<int> turns = stackalloc int[] { turn, 0, c.SwingRate / 2, -c.SwingRate / 2, c.SwingRate, -c.SwingRate };
        turns.Sort((a, b) => Math.Abs((long)a - turn).CompareTo(Math.Abs((long)b - turn)));
        foreach (int other in turns)
        {
            next = m;
            Step(c, ref next, other, slow);
            if (Safe(c, next, ref side)) return next;
        }
        // a ship has turned into the circle that was free: the way that stays farthest from the ships for the next while, and does not end before a rock; when there is none, one that leaves a circle
        // between the rocks now
        var best = m; long most = long.MinValue;
        for (int ahead = LookTicks; ahead >= 0 && most == long.MinValue; ahead -= LookTicks)
            foreach (int other in turns)
                for (int fast = 0; fast < 2; fast++)
                {
                    long pace = fast * c.TopSpeed;
                    next = m;
                    Step(c, ref next, other, Toward(c, m.Speed, pace));
                    if (!Leaves(c, next, other, pace, ahead)) continue;
                    long far = Clear(c, next, other, pace);
                    if (far > most) { most = far; best = next; }
                }
        if (most > long.MinValue) return best;
        next = m;
        Step(c, ref next, side * c.SwingRate, slow);
        return next;
    }

    /// <summary>It can turn on like this for so long and has a circle between the rocks then. rule: m7-space-battle §14.2</summary>
    private bool Leaves(SpaceClass c, Motion m, int turn, long speed, int ticks)
    {
        for (int k = 1; k <= ticks; k++) { Step(c, ref m, turn, Toward(c, m.Speed, speed)); if (!Free(m, k, ships: false)) return false; }
        return Circles(c, m, 1, ships: false) || Circles(c, m, -1, ships: false);
    }

    /// <summary>How near it comes to a ship when it turns on like this, up to the time it would look ahead.</summary>
    private long Clear(SpaceClass c, Motion m, int turn, long speed)
    {
        long near = long.MaxValue;
        for (int k = 1; ; k++)
        {
            foreach (var h in _hulls) { var (ax, ay, bx, by) = h.After(k); near = Math.Min(near, Routes.Near(ax, ay, bx, by, m.Xmm, m.Ymm)); }
            if (k > LookTicks) return near;
            Step(c, ref m, turn, Toward(c, m.Speed, speed));
        }
    }

    /// <summary>The heading nearest to the straight way on which nothing stands in its way for a while; one outside of the danger, when there is one.</summary>
    private int Heading(SpaceClass c, in Motion m, long toX, long toY, int atId, IReadOnlyList<Circle> danger, int friends, ref int round)
    {
        long x = m.Xmm, y = m.Ymm, far = SpaceMath.Length(toX - x, toY - y);
        int straight = far == 0 ? m.H : SpaceMath.Direction(toX - x, toY - y);
        long look = Math.Min(far, c.TopSpeed / 1000 * LookTicks);
        // who has its goal in the reach of CIWS has to go in
        _danger.Clear();
        for (int i = 0; i < danger.Count; i++)
            if (danger[i] is var d && (i < friends || SpaceMath.Length(d.X - toX, d.Y - toY) >= d.R) && SpaceMath.Length(d.X - x, d.Y - y) < d.R + look) _danger.Add(d);
        if (_danger.Count > 0 && Nearest(m, straight, look, atId, ref round) is int quiet) return quiet;
        _danger.Clear();
        return Nearest(m, straight, look, atId, ref round) ?? straight;
    }

    private int? Nearest(in Motion m, int straight, long look, int atId, ref int round)
    {
        long x = m.Xmm, y = m.Ymm;
        if (_rocks.Count == 0 && _hulls.Count == 0 && _danger.Count == 0 && !_edge || Open(x, y, straight, look, atId)) { round = 0; return straight; }
        int best = straight, least = int.MaxValue;
        for (int off = RayStep; off <= SpaceMath.HalfTurn; off += RayStep)
        {
            if (off - Loyal >= least) break;
            for (int s = -1; s <= 1; s += 2)
            {
                int cost = off - (round == s ? Loyal : 0), h = SpaceMath.Wrap((long)straight + s * (long)off);
                // with no side chosen yet the one it is already turned to
                if (round == 0) cost += Math.Abs(SpaceMath.Delta(m.H, h)) / 16;
                if (cost < least && Open(x, y, h, look, atId)) { least = cost; best = h; }
            }
        }
        if (least == int.MaxValue) return null;
        round = Math.Sign(SpaceMath.Delta(straight, best));
        return best;
    }

    /// <summary>Nothing stands on this line. What is already nearer than it should be counts only when the line leads still nearer to it.</summary>
    private bool Open(long x, long y, int heading, long look, int atId)
    {
        long ex = x + SpaceMath.Scale(look, SpaceMath.Sin(heading)), ey = y + SpaceMath.Scale(look, SpaceMath.Cos(heading));
        long keep = _room + BesideMm, out2 = SpaceMath.Length(ex, ey);
        if (_edge && out2 > _scene.RadiusMm - keep && out2 > SpaceMath.Length(x, y) - 1000) return false;
        foreach (var r in _rocks) if (Routes.Near(x, y, ex, ey, r.X, r.Y) < Math.Min(r.R + keep, SpaceMath.Length(r.X - x, r.Y - y) - 1000)) return false;
        foreach (var d in _danger) if (Routes.Near(x, y, ex, ey, d.X, d.Y) < Math.Min(d.R, SpaceMath.Length(d.X - x, d.Y - y) - 1000)) return false;
        foreach (var h in _hulls) if (h.Id != atId && Between(x, y, ex, ey, h) < Math.Min(keep, Routes.Near(h.AX, h.AY, h.BX, h.BY, x, y) - 1000)) return false;
        return true;
    }

    private static long Between(long ax, long ay, long bx, long by, in HullLine h)
    {
        int Side(long px, long py, long qx, long qy, long rx, long ry) => Math.Sign((qx - px) * (ry - py) - (qy - py) * (rx - px));
        if (Side(ax, ay, bx, by, h.AX, h.AY) * Side(ax, ay, bx, by, h.BX, h.BY) < 0 && Side(h.AX, h.AY, h.BX, h.BY, ax, ay) * Side(h.AX, h.AY, h.BX, h.BY, bx, by) < 0) return 0;
        return Math.Min(Math.Min(Routes.Near(ax, ay, bx, by, h.AX, h.AY), Routes.Near(ax, ay, bx, by, h.BX, h.BY)), Math.Min(Routes.Near(h.AX, h.AY, h.BX, h.BY, ax, ay), Routes.Near(h.AX, h.AY, h.BX, h.BY, bx, by)));
    }
}
