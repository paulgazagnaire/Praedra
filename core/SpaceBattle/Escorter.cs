namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The place of an escort: the direction from its friend, clockwise from the friend's nearest seen enemy or, with none in sight, from where the friend is
/// going; and how far off. rule: m7-space-battle §8 (Escort)
/// </summary>
internal readonly record struct Post(int Bearing, long FarMm)
{
    private const long LeastWayMm = 300_000; // a friend that goes less far than this in the time it needs for the distance: its bow counts. rule: m7-space-battle §Numbers (in the code)

    /// <summary>The direction from the friend, k ticks from now.</summary>
    public int Side(Mover friend, Mover? threat, int k)
    {
        var f = friend.At(k);
        long ahead = f.H;
        if (threat != null) { var t = threat.At(k); ahead = SpaceMath.Direction(t.Xmm - f.Xmm, t.Ymm - f.Ymm); }
        else
        {
            // to the place where the friend will be once it has flown as far as the escort is ahead: round a rock the scout goes first
            var to = friend.At(k + (int)(FarMm * 1000 / friend.Class.TopSpeed));
            long dx = to.Xmm - f.Xmm, dy = to.Ymm - f.Ymm;
            if (SpaceMath.Length(dx, dy) >= LeastWayMm) ahead = SpaceMath.Direction(dx, dy);
        }
        return SpaceMath.Wrap(ahead + Bearing);
    }

    public (long X, long Y) At(Mover friend, Mover? threat, int k)
    {
        var f = friend.At(k);
        int side = Side(friend, threat, k);
        return (f.Xmm + SpaceMath.Scale(FarMm, SpaceMath.Sin(side)), f.Ymm + SpaceMath.Scale(FarMm, SpaceMath.Cos(side)));
    }
}

/// <summary>
/// The hand on the helm of an escort: it takes on the way and speed of its place and closes in on its place, going round the friend where the place is on the
/// other side. Beside a friend that hardly moves it circles round its place. rule: m7-space-battle §8 (Escort), §10.6
/// </summary>
internal struct Escorter
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int RoundStep = 50;           // degrees round the friend that it heads ahead of where it is
    private const int WidePercent = 115;        // of the escort's distance: the ring it goes round on
    private const int PaceTicks = 10;           // how fast its place moves is measured over a second
    private const int LeadTicks = 600;          // an escort that is slower than its friend looks this far ahead
    private const int SoonTicks = 100;          // a friend that is under way in ten seconds is not one that hardly moves
    private const int BrakePercent = 60;        // it closes in so that this share of its brakes would do
    private const int OnPercent = 12, OffPercent = 2; // of top speed: an error lights the engines, and they burn until it is this small
    private const int JetTime = 10;             // the jets take an error out in a second
    private const int RollBelowPercent = 60;    // of the way it keeps in a turn: slower than this the engines light for it
    private const long CircleMm = 400_000;      // beside a friend that hardly moves it circles round its place this far from it

    private readonly SpaceClass _c;
    private readonly SpaceParams _p;
    private readonly long _top, _push, _way;
    private readonly Post _post;
    public Burners B;

    public Escorter(SpaceClass c, SpaceParams p, int engineHits, Post post, Burners b)
    {
        _c = c; _p = p; B = b; _post = post;
        _top = Flight.TopSpeed(c, engineHits); _push = Flight.MainPush(c, engineHits); _way = _top * p.WayPercent / 100;
    }

    public void Steer(in Motion m, Mover escorted, Mover? threat, int k, out Thrust thrust, out int nose)
    {
        if (B.MainTicks < 10_000) B.MainTicks++;
        if (B.JetTicks < 10_000) B.JetTicks++;
        thrust = Thrust.None;
        var friend = escorted.At(k);
        int here = SpaceMath.Direction(m.Xmm - friend.Xmm, m.Ymm - friend.Ymm), side = _post.Side(escorted, threat, k), round = SpaceMath.Delta(here, side);
        long far = _post.FarMm;
        if (Math.Abs(round) > RoundStep * SpaceMath.Degree) { side = SpaceMath.Wrap((long)here + Math.Sign(round) * RoundStep * SpaceMath.Degree); far = far * WidePercent / 100; }
        long dx = friend.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(side)) - m.Xmm, dy = friend.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(side)) - m.Ymm, d = SpaceMath.Length(dx, dy);
        long wx, wy;
        if (friend.Speed * 2 < _way && far == _post.FarMm && d < 2 * CircleMm && escorted.At(k + SoonTicks).Speed * 2 < _way)
        {
            // clockwise round its place, and out or in to the circle
            long off0 = Math.Max(1, d), tight = Math.Clamp(CircleMm - d, -CircleMm, CircleMm) * _way / CircleMm;
            wx = friend.VX + (-dy * _way - dx * tight) / off0; wy = friend.VY + (dx * _way - dy * tight) / off0;
        }
        else
        {
            if (threat == null && _top < escorted.Class.TopSpeed)
            {
                // slower than its friend: to where its place will be in a minute, else the friend overtakes it
                var (lx, ly) = _post.At(escorted, null, k + LeadTicks);
                wx = (lx - m.Xmm) * 1000 / LeadTicks; wy = (ly - m.Ymm) * 1000 / LeadTicks;
            }
            else
            {
            // as fast as its place moves, and on top of that as much toward it as the brakes can take back in time
            long close = Math.Min(_top, SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * d * 1000));
            var (ax, ay) = _post.At(escorted, threat, k);
            var (bx, by) = _post.At(escorted, threat, k + PaceTicks);
            wx = (bx - ax) * 1000 / PaceTicks + (d == 0 ? 0 : dx * close / d); wy = (by - ay) * 1000 / PaceTicks + (d == 0 ? 0 : dy * close / d);
            }
        }
        long w = SpaceMath.Length(wx, wy);
        if (w > _top) { wx = wx * _top / w; wy = wy * _top / w; }
        long ex = wx - m.VX, ey = wy - m.VY, off = SpaceMath.Length(ex, ey), v = m.Speed;
        nose = off * 100 > _top * OnPercent || B.Main ? SpaceMath.Direction(ex, ey) : w * 100 > _top * OnPercent ? SpaceMath.Direction(wx, wy) : m.H;
        long backV = v == 0 ? 0 : -(ex * m.VX + ey * m.VY) / v, sideV = v == 0 ? 0 : (ex * m.VY - ey * m.VX) / v; // plus = too fast; plus = the way must go to the right

        bool brakes = B.Jets ? backV > 0 : backV * 100 > _top * OnPercent; // a little too much is no reason to leave the engines dark
        int wish = w * 100 > _top * OnPercent ? SpaceMath.Direction(wx, wy) : m.H;
        // slow and with the nose not there yet: some way along the nose while it turns. rule: m7-space-battle §10.6
        if (v < _way && w >= _way / 2 && Math.Abs(SpaceMath.Delta(m.H, brakes ? wish : nose)) > _p.LightUpDegrees * SpaceMath.Degree)
        {
            if (brakes) nose = wish;
            if (B.Jets && B.JetTicks >= _p.MinBurnTicks) Pilot.Dark(ref B.Jets, ref B.JetTicks);
            if (!B.Main && v * 100 < _way * RollBelowPercent && B.MainTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Main, ref B.MainTicks);
            if (B.Main) thrust = new Thrust(Math.Clamp((_way - v) / 5, _push / 10, _push), 0, 0);
            return;
        }

        // ---- jets: they take speed away, and bend the way as far as they brake
        if (brakes) nose = wish; // the nose need not turn round for what the jets do
        if (B.Jets) { if (B.JetTicks >= _p.MinBurnTicks && backV * 100 < _top * OffPercent) Pilot.Dark(ref B.Jets, ref B.JetTicks); }
        else if (backV * 100 > _top * OnPercent && B.JetTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Jets, ref B.JetTicks);
        if (B.Jets && v > 0) thrust = Pilot.Lean(_c, _p, m, v, Math.Max(0, backV) / JetTime, sideV / JetTime);

        // ---- main engines
        long lack = SpaceMath.Scale(ex, SpaceMath.Sin(m.H)) + SpaceMath.Scale(ey, SpaceMath.Cos(m.H));
        bool aimed = !brakes && Math.Abs(SpaceMath.Delta(m.H, nose)) <= _p.LightUpDegrees * SpaceMath.Degree;
        if (B.Main) { if (B.MainTicks >= _p.MinBurnTicks && (!aimed || lack * 100 < _top * OffPercent)) Pilot.Dark(ref B.Main, ref B.MainTicks); }
        else if (aimed && lack * 100 > _top * OnPercent && B.MainTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Main, ref B.MainTicks);
        if (B.Main) thrust = thrust with { Main = Math.Clamp(lack / 5, _push / 10, _push) };
    }
}
