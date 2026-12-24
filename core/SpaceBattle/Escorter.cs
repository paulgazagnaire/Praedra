namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The hand on the helm of an escort beside a friend that flies: it takes on the friend's way and speed and closes in on its place, going round the friend
/// where the place is on the other side. rule: m7-space-battle §8 (Escort)
/// </summary>
internal struct Escorter
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int RoundStep = 50;           // degrees round the friend that it heads ahead of where it is
    private const int WidePercent = 115;        // of the escort's distance: the ring it goes round on
    private const int BrakePercent = 60;        // it closes in so that this share of its brakes would do
    private const int OnPercent = 12, OffPercent = 2; // of top speed: an error lights the engines, and they burn until it is this small
    private const int JetTime = 10;             // the jets take an error out in a second
    private const int ThereMm = 150_000;        // beside a friend that lies still: this near to its place it stops

    private readonly SpaceClass _c;
    private readonly SpaceParams _p;
    private readonly long _top, _push, _far;
    private readonly int _bearing;
    public Burners B;

    public Escorter(SpaceClass c, SpaceParams p, int engineHits, int bearing, Burners b)
    {
        _c = c; _p = p; B = b; _bearing = bearing;
        _top = Flight.TopSpeed(c, engineHits); _push = Flight.MainPush(c, engineHits); _far = p.EscortM * 1000L;
    }

    /// <summary>The direction from the friend to the escort's place: from its nearest seen enemy on, else from its bow on.</summary>
    private static int Side(in Motion friend, Motion? threat, int bearing) =>
        SpaceMath.Wrap((threat is { } t ? SpaceMath.Direction(t.Xmm - friend.Xmm, t.Ymm - friend.Ymm) : (long)friend.H) + bearing);

    public static (long X, long Y) Place(in Motion friend, Motion? threat, int bearing, long far)
    {
        int side = Side(friend, threat, bearing);
        return (friend.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(side)), friend.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(side)));
    }

    public void Steer(in Motion m, in Motion friend, Motion? threat, out Thrust thrust, out int nose)
    {
        if (B.MainTicks < 10_000) B.MainTicks++;
        if (B.JetTicks < 10_000) B.JetTicks++;
        thrust = Thrust.None;
        int here = SpaceMath.Direction(m.Xmm - friend.Xmm, m.Ymm - friend.Ymm), side = Side(friend, threat, _bearing), round = SpaceMath.Delta(here, side);
        long far = _far;
        if (Math.Abs(round) > RoundStep * SpaceMath.Degree) { side = SpaceMath.Wrap((long)here + Math.Sign(round) * RoundStep * SpaceMath.Degree); far = far * WidePercent / 100; }
        long dx = friend.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(side)) - m.Xmm, dy = friend.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(side)) - m.Ymm, d = SpaceMath.Length(dx, dy);
        bool still = friend.Speed == 0 && far == _far;
        if (still) d = Math.Max(0, d - ThereMm);
        // the friend's speed, and on top of it as much toward the place as the brakes can take back in time
        long close = Math.Min(_top, SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * d * 1000));
        long wx = friend.VX + (d == 0 ? 0 : dx * close / d), wy = friend.VY + (d == 0 ? 0 : dy * close / d), w = SpaceMath.Length(wx, wy);
        if (w > _top) { wx = wx * _top / w; wy = wy * _top / w; }
        long ex = wx - m.VX, ey = wy - m.VY, off = SpaceMath.Length(ex, ey), v = m.Speed;
        nose = off * 100 > _top * OnPercent || B.Main ? SpaceMath.Direction(ex, ey) : w * 100 > _top * OnPercent ? SpaceMath.Direction(wx, wy) : m.H;
        long backV = v == 0 ? 0 : -(ex * m.VX + ey * m.VY) / v, sideV = v == 0 ? 0 : (ex * m.VY - ey * m.VX) / v; // plus = too fast; plus = the way must go to the right

        // ---- jets: they take speed away, and bend the way as far as they brake
        bool brakes = backV > 0;
        if (brakes) nose = w * 100 > _top * OnPercent ? SpaceMath.Direction(wx, wy) : m.H; // the nose need not turn round for what the jets do
        if (B.Jets) { if (B.JetTicks >= _p.MinBurnTicks && backV * 100 < _top * OffPercent) Pilot.Dark(ref B.Jets, ref B.JetTicks); }
        else if (backV * 100 > _top * OnPercent && B.JetTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Jets, ref B.JetTicks);
        if (B.Jets && v > 0) thrust = Pilot.Lean(_c, _p, m, v, Math.Max(0, backV) / JetTime, sideV / JetTime);

        if (still && d == 0 && !B.Main)
        {
            nose = m.H;
            if (v > 0) { Pilot.Light(ref B.Jets, ref B.JetTicks); thrust = Flight.Brake(_c, m); } else Pilot.Dark(ref B.Jets, ref B.JetTicks);
            return;
        }

        // ---- main engines
        long lack = SpaceMath.Scale(ex, SpaceMath.Sin(m.H)) + SpaceMath.Scale(ey, SpaceMath.Cos(m.H));
        bool aimed = !brakes && Math.Abs(SpaceMath.Delta(m.H, nose)) <= _p.LightUpDegrees * SpaceMath.Degree;
        if (B.Main) { if (B.MainTicks >= _p.MinBurnTicks && (!aimed || lack * 100 < _top * OffPercent)) Pilot.Dark(ref B.Main, ref B.MainTicks); }
        else if (aimed && lack * 100 > _top * OnPercent && B.MainTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Main, ref B.MainTicks);
        if (B.Main) thrust = thrust with { Main = Math.Clamp(lack / 5, _push / 10, _push) };
    }
}
