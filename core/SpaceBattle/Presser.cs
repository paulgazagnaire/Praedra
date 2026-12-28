namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The slow flights: a bow-on ship with room closes in and backs away; all others keep some way ahead or astern, slip aside, or turn on the spot and go then.
/// rule: m7-space-battle §10.3, §10.6
/// </summary>
internal enum SlowMode { Press, Run, Ahead, Astern, Slip, BackFirst, TurnFirst }

/// <summary>
/// The hand on the helm of a slow fight in range. Bow on: the nose stays on the target, the ship presses on slowly while the target is far and backs away when
/// it comes too near. In between, while the nose is not on the target yet, and when it must turn its way aside, it keeps some way along its nose. A side-on ship
/// that finds no way round does the same with its flank on the target. It never lies still. rule: m7-space-battle §10.3, §10.6
/// </summary>
internal struct Presser
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int JetTime = 10;             // the jets take a wrong speed out in a second
    private const int BrakePercent = 90;        // it slows down in time for the near end of the press, with this share of its brakes
    private const int LitBelowPercent = 60;     // of the speed wanted: below it the engines light, and burn until it is reached
    private const int DartLitBelowPercent = 95; // the same for a small ship, which must not fall below its least speed
    private const int RunNearPercent = 50, RunFarPercent = 90; // of good range: a small ship breaks off its run at the target here, and turns in again there
    public const int CreepPercent = 12;         // of top speed: before a rock it goes no slower than this while its nose comes round
    private const int SlipDegrees = 70;         // a small ship that slips aside lights its engines so many degrees before its nose is where it goes. rule: m7-space-battle §10.7 (order 174)
    private const int LeastPercent = 10;        // of top speed: for less than this the engines stay dark
    private const int RunsPercent = 60, StraightPercent = 85; // of the hunter's top speed, and of the target's own speed: so much of it leads away from the hunter when the target runs
    private const int JetsOnPercent = 8, JetsOffPercent = 1; // of top speed

    private readonly SpaceClass _c;
    private readonly SpaceParams _p;
    private readonly long _top, _push, _press, _way;
    private readonly int _off;
    private readonly SlowMode _mode;
    private readonly int _lit;
    private readonly bool _follows;
    private bool _back, _begun;
    public Burners B;
    /// <summary>So fast it slides to starboard, less than 0 to port, while its nose stays where it is: away from a friend that flies beside it. rule: m7-space-battle §6.1 (order 184)</summary>
    public long Drift;

    /// <summary>Off: how far the nose is held from the direction of the target. Follows: it may go after a target that runs away.</summary>
    public Presser(SpaceClass c, SpaceParams p, int engineHits, int wayPercent, int off, SlowMode mode, Burners b, bool follows = false)
    {
        _c = c; _p = p; B = b; _off = off; _mode = mode; _follows = follows; _back = _begun = false;
        _lit = wayPercent > p.WayPercent ? DartLitBelowPercent : LitBelowPercent;
        _top = Flight.TopSpeed(c, engineHits); _push = Flight.MainPush(c, engineHits);
        _press = _top * p.PressPercent / 100; _way = _top * wayPercent / 100;
    }

    /// <summary>
    /// How fast a target runs away from here: it flies nearly straight away, too fast for a ship that only presses on. 0 for one that circles or passes by: whoever
    /// rushes after that one loses it from its bow. rule: m7-space-battle §10.3
    /// </summary>
    public static long Runs(SpaceClass c, in Motion m, in Motion t)
    {
        long dx = t.Xmm - m.Xmm, dy = t.Ymm - m.Ymm, d = SpaceMath.Length(dx, dy), away = d == 0 ? 0 : (dx * t.VX + dy * t.VY) / d;
        return away * 100 >= c.TopSpeed * RunsPercent && away * 100 >= t.Speed * StraightPercent ? away : 0;
    }

    /// <summary>The safe stop brakes it in this tick.</summary>
    public void Brakes() { if (B.Main) Pilot.Dark(ref B.Main, ref B.MainTicks); if (!B.Jets) Pilot.Light(ref B.Jets, ref B.JetTicks); }

    public void Steer(in Motion m, in Motion t, out Thrust thrust, out int nose)
    {
        if (B.MainTicks < 10_000) B.MainTicks++;
        if (B.JetTicks < 10_000) B.JetTicks++;
        thrust = Thrust.None;
        long dx = t.Xmm - m.Xmm, dy = t.Ymm - m.Ymm, d = SpaceMath.Length(dx, dy), v = m.Speed, good = _c.GoodRangeMm, near = _c.PressTo100(_p) / 100;
        if (_mode == SlowMode.Run)
        {
            // it flies at the target, breaks off to the side and comes in again. rule: m7-space-battle §10.7
            if (!_begun) _back = d * 100 < good * RunFarPercent && dx / 1000 * m.VX + dy / 1000 * m.VY < 0;
            if (d * 100 < good * RunNearPercent) _back = true; else if (d * 100 > good * RunFarPercent) _back = false;
            _begun = true;
        }
        nose = SpaceMath.Wrap((long)SpaceMath.Direction(dx, dy) + (_mode == SlowMode.Run && !_back ? 0 : _off));
        bool aimed = Math.Abs(SpaceMath.Delta(m.H, nose)) <= _p.LightUpDegrees * SpaceMath.Degree;
        long wish = _mode == SlowMode.Astern ? -_way : _way;
        if (_mode == SlowMode.Press)
        {
            // it stops backing away in time to come to rest at the near end of the press
            if (d * 100 < _c.BackOff100(_p)) _back = true; else if (d + (_back && !_c.Small ? Flight.Slide(_c, v) : 0) > near) _back = false;
            // one that runs away is followed: the speed of the press comes on top of its own
            if (aimed || _way == 0) wish = _back ? -_top * _p.BackSpeedPercent / 100 : Math.Max(_way, Math.Min(_top, (_follows ? Runs(_c, m, t) : 0) + Math.Min(_press, SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * Math.Max(0, d - near) * 1000))));
        }
        if (_mode == SlowMode.Run && aimed) wish = _top;
        if (_mode == SlowMode.Slip) aimed = Math.Abs(SpaceMath.Delta(m.H, nose)) <= SlipDegrees * SpaceMath.Degree;
        if (_mode is SlowMode.TurnFirst or SlowMode.Slip && !aimed) wish = 0;
        if (_mode == SlowMode.BackFirst && !aimed) wish = -Math.Min(_way, _top * CreepPercent / 100);
        bool back = wish < 0;
        long nx = SpaceMath.Sin(m.H), ny = SpaceMath.Cos(m.H), along = SpaceMath.Scale(m.VX, nx) + SpaceMath.Scale(m.VY, ny);

        // ---- jets: everything goes that does not lead along the nose as fast as wanted. The way follows the nose. rule: m7-space-battle §4.2
        long keep = along > 0 == wish > 0 ? Math.Sign(wish) * Math.Min(Math.Abs(along), Math.Abs(wish)) : 0, backV = 0, sideV = 0;
        if (v > 0)
        {
            long gx = SpaceMath.Scale(keep, nx) + SpaceMath.Scale(Drift, ny) - m.VX, gy = SpaceMath.Scale(keep, ny) - SpaceMath.Scale(Drift, nx) - m.VY;
            backV = Math.Max(0, -(gx * m.VX + gy * m.VY) / v);
            sideV = (gx * m.VY - gy * m.VX) / v;
        }
        long need = Math.Max(backV, Math.Abs(sideV));
        if (B.Jets) { if (v == 0 || B.JetTicks >= _p.MinBurnTicks && need * 100 < _top * JetsOffPercent) Pilot.Dark(ref B.Jets, ref B.JetTicks); }
        else if (need * 100 > _top * JetsOnPercent && B.JetTicks >= _p.MinDarkTicks || wish == 0 && v > 0) Pilot.Light(ref B.Jets, ref B.JetTicks);
        if (B.Jets && v > 0) thrust = need <= _c.Push && keep == 0 ? new Thrust(0, -m.VX, -m.VY) : Pilot.Lean(_c, _p, m, v, backV / JetTime + (keep == 0 ? _c.Push / 10 : 0), sideV / JetTime);

        // ---- main engines ahead, bow jets astern
        long lack = back ? along - wish : wish - along;
        bool wrong = B.Main && B.Back != back;
        aimed = _mode is SlowMode.TurnFirst or SlowMode.Slip ? aimed : aimed || _way > 0 && Math.Abs(wish) == _way || _mode == SlowMode.BackFirst; // the way along its own nose does not wait for the turn
        if (B.Main) { if (B.MainTicks >= _p.MinBurnTicks && (wrong || !aimed || lack * 100 < _top)) Pilot.Dark(ref B.Main, ref B.MainTicks); }
        else if (aimed && Math.Abs(wish) * 100 > _top * LeastPercent && lack * 100 > Math.Abs(wish) * (100 - (Math.Abs(wish) == _way ? _lit : LitBelowPercent)) && B.MainTicks >= _p.MinDarkTicks)
        {
            Pilot.Light(ref B.Main, ref B.MainTicks);
            B.Back = back; wrong = false;
        }
        if (!B.Main) return;
        long full = B.Back ? _c.Push : _push, push = wrong ? full / 10 : Math.Clamp(lack / 5, full / 10, full);
        thrust = thrust with { Main = B.Back ? -push : push };
    }
}
