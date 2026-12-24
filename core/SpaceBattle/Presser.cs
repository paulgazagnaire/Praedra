namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The hand on the helm of a bow-on attack in range: the nose stays on the target, and the ship presses on slowly while the target is far and backs away
/// when it comes too near. It does not park. rule: m7-space-battle §10.3
/// </summary>
internal struct Presser
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int JetTime = 10;             // the jets take a wrong speed out in a second
    private const int BrakePercent = 90;        // it slows down in time for the near end of the press, with this share of its brakes
    private const int LitBelowPercent = 60;     // of the speed wanted: below it the engines light, and burn until it is reached
    private const int LeastPercent = 10;        // of top speed: for less than this the engines stay dark
    private const int JetsOnPercent = 8, JetsOffPercent = 1; // of top speed

    private readonly SpaceClass _c;
    private readonly SpaceParams _p;
    private readonly long _top, _push, _press;
    private bool _back;
    public Burners B;

    public Presser(SpaceClass c, SpaceParams p, int engineHits, Burners b)
    {
        _c = c; _p = p; B = b; _back = false;
        _top = Flight.TopSpeed(c, engineHits); _push = Flight.MainPush(c, engineHits);
        _press = _top * p.PressPercent / 100;
    }

    public void Steer(in Motion m, in Motion t, out Thrust thrust, out int nose)
    {
        if (B.MainTicks < 10_000) B.MainTicks++;
        if (B.JetTicks < 10_000) B.JetTicks++;
        thrust = Thrust.None;
        long dx = t.Xmm - m.Xmm, dy = t.Ymm - m.Ymm, d = SpaceMath.Length(dx, dy), v = m.Speed, good = _c.GoodRangeMm, near = good * _p.PressToPercent / 100;
        nose = SpaceMath.Direction(dx, dy);
        if (d * 100 < good * _p.BackOffPercent) _back = true; else if (d > near) _back = false;
        long wish = _back ? -_top * _p.BackSpeedPercent / 100 : Math.Min(_press, SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * Math.Max(0, d - near) * 1000));
        long nx = SpaceMath.Sin(m.H), ny = SpaceMath.Cos(m.H), along = SpaceMath.Scale(m.VX, nx) + SpaceMath.Scale(m.VY, ny);

        // ---- jets: everything goes that does not lead along the nose as fast as wanted. The way follows the nose. rule: m7-space-battle §4.2
        long keep = along > 0 == wish > 0 ? Math.Sign(wish) * Math.Min(Math.Abs(along), Math.Abs(wish)) : 0, backV = 0, sideV = 0;
        if (v > 0)
        {
            long gx = SpaceMath.Scale(keep, nx) - m.VX, gy = SpaceMath.Scale(keep, ny) - m.VY;
            backV = Math.Max(0, -(gx * m.VX + gy * m.VY) / v);
            sideV = (gx * m.VY - gy * m.VX) / v;
        }
        long need = Math.Max(backV, Math.Abs(sideV));
        if (B.Jets) { if (v == 0 || B.JetTicks >= _p.MinBurnTicks && need * 100 < _top * JetsOffPercent) Pilot.Dark(ref B.Jets, ref B.JetTicks); }
        else if (need * 100 > _top * JetsOnPercent && B.JetTicks >= _p.MinDarkTicks || wish == 0 && v > 0) Pilot.Light(ref B.Jets, ref B.JetTicks);
        if (B.Jets && v > 0) thrust = need <= _c.Push && keep == 0 ? new Thrust(0, -m.VX, -m.VY) : Pilot.Lean(_c, _p, m, v, backV / JetTime + (keep == 0 ? _c.Push / 10 : 0), sideV / JetTime);

        // ---- main engines ahead, bow jets astern
        long lack = _back ? along - wish : wish - along;
        bool aimed = Math.Abs(SpaceMath.Delta(m.H, nose)) <= _p.LightUpDegrees * SpaceMath.Degree, wrong = B.Main && B.Back != _back;
        if (B.Main) { if (B.MainTicks >= _p.MinBurnTicks && (wrong || !aimed || lack * 100 < _top)) Pilot.Dark(ref B.Main, ref B.MainTicks); }
        else if (aimed && Math.Abs(wish) * 100 > _top * LeastPercent && lack * 100 > Math.Abs(wish) * (100 - LitBelowPercent) && B.MainTicks >= _p.MinDarkTicks)
        {
            Pilot.Light(ref B.Main, ref B.MainTicks);
            B.Back = _back; wrong = false;
        }
        if (!B.Main) return;
        long full = B.Back ? _c.Push : _push, push = wrong ? full / 10 : Math.Clamp(lack / 5, full / 10, full);
        thrust = thrust with { Main = B.Back ? -push : push };
    }
}
