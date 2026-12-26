namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The hand on the helm of a side-on attack: glide past the target with dark engines and the flank on it, burn round it when it falls behind, glide again.
/// It never brakes to a stop. rule: m7-space-battle §10.3
/// </summary>
internal struct Rounder
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int SlackPercent = 10;       // of good range: the burn ends when the way ahead passes this near to the wanted distance
    private const int FastPercent = 85;        // of top speed: below it the burn goes on,
    private const int FastEnoughPercent = 60;  // unless the ship is near and its way ahead passes nearer than wanted
    private const int SlowPercent = 50;        // slower than this it does not glide, however well the way ahead fits: it would hang there
    private const int FlankPercent = 135;      // of good range: inside it the flank is on the target, outside the nose leads the way
    private const int LightDegrees = 60;       // the main engines light when the nose is within this angle of the wanted way
    private const int TurnBackDegrees = 100;   // a wanted way further round than this is a turn back
    private const int MostLead = 90;           // degrees the nose runs ahead of the way in that bend: further on the main engines would brake,
    private const int LightLead = 50;          // and from here on they are lit
    private const int OutDegrees = 35, OutSlope = 115; // nearer than the wanted distance the way leads out again: by at most this angle, so many degrees for the whole distance
    private const int JetTime = 10;            // the jets aim to reach the wanted speed in a second
    private const int RollBelowPercent = 60;   // of the way it keeps in a turn: slower than this the engines light for it. rule: m7-space-battle §10.6

    private readonly SpaceClass _c;
    private readonly SpaceParams _p;
    private readonly long _top, _push, _pass, _way;
    private readonly int _changeAt;
    private int _burns;
    public int Side;
    public bool Gliding;
    public Burners B;

    /// <param name="side">+1 keeps the target on the starboard side, -1 on the port side</param>
    /// <param name="passPercent">the distance it passes at, of good range</param>
    /// <param name="changeAt">the burn round at which it turns back to the other side; 0 = never</param>
    public Rounder(SpaceClass c, SpaceParams p, int engineHits, int wayPercent, int side, int passPercent, int changeAt, Burners b)
    {
        _c = c; _p = p; Side = side; B = b; _changeAt = changeAt; _burns = 0;
        _top = Flight.TopSpeed(c, engineHits); _push = Flight.MainPush(c, engineHits);
        _pass = (long)c.GoodRangeMm * passPercent / 100; _way = _top * wayPercent / 100;
        Gliding = !b.Main && !b.Jets;
    }

    public void Steer(in Motion m, in Motion t, out Thrust thrust, out int nose)
    {
        if (B.MainTicks < 10_000) B.MainTicks++;
        if (B.JetTicks < 10_000) B.JetTicks++;
        thrust = Thrust.None;
        long dx = t.Xmm - m.Xmm, dy = t.Ymm - m.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy)), v = m.Speed;
        long rx = m.VX - t.VX, ry = m.VY - t.VY, r = SpaceMath.Length(rx, ry), good = _c.GoodRangeMm;
        int bearing = SpaceMath.Direction(dx, dy);
        // how far it would pass the target on the wanted side if both flew straight on
        long miss = r == 0 ? 0 : (dx * ry - dy * rx) / r * Side;
        bool ahead = dx * rx + dy * ry > 0;
        bool fits = ahead && miss * 100 >= good * _p.PassNearPercent && miss * 100 <= good * _p.PassFarPercent;
        bool done = (!B.Main || B.MainTicks >= _p.MinBurnTicks) && (!B.Jets || B.JetTicks >= _p.MinBurnTicks);
        bool rested = (B.Main || B.MainTicks >= _p.MinDarkTicks) && (B.Jets || B.JetTicks >= _p.MinDarkTicks);
        if (Gliding && rested && (v * 100 < _top * SlowPercent || !fits && (ahead || d * 100 > good * _p.PassFarPercent)))
        {
            Gliding = false;
            if (!ahead && ++_burns == _changeAt) Side = -Side;
        }
        else if (!Gliding && fits && done && Math.Abs(miss - _pass) * 100 <= good * SlackPercent
            && (v * 100 >= _top * FastPercent || miss <= _pass && d * 100 <= good * FlankPercent && v * 100 >= _top * FastEnoughPercent)) Gliding = true;

        // the way that passes the target at the wanted distance; nearer than that, a way that leads out again
        int off = d > _pass ? SpaceMath.Direction(_pass, SpaceMath.Root(d * d - _pass * _pass))
            : SpaceMath.QuarterTurn + (int)Math.Min((long)OutDegrees * SpaceMath.Degree, (_pass - d) * OutSlope * SpaceMath.Degree / _pass);
        int want = SpaceMath.Wrap((long)bearing - Side * (long)off), flank = SpaceMath.Wrap((long)bearing - Side * (long)SpaceMath.QuarterTurn);
        int way = v == 0 ? m.H : SpaceMath.Direction(m.VX, m.VY), turn = SpaceMath.Delta(way, want);
        bool back = Math.Abs(turn) > TurnBackDegrees * SpaceMath.Degree;
        // out of reach of its longest gun it does not fly further off while it comes about: it creeps until its nose is round. rule: m7-space-battle §10.12
        bool far = d > _c.LongReachMm;
        long keep = far && Math.Abs(SpaceMath.Delta(m.H, bearing)) > SpaceMath.QuarterTurn ? Math.Min(_way, _top * Presser.CreepPercent / 100) : _way;
        int lead = turn < 0 ? -SpaceMath.Delta(way, m.H) : SpaceMath.Delta(way, m.H); // plus = the nose is on the side the way must go
        nose = back ? SpaceMath.Wrap((long)way + Math.Clamp(turn, -MostLead * SpaceMath.Degree, MostLead * SpaceMath.Degree))
            : d * 100 > good * FlankPercent ? want
            : Gliding ? flank
            : SpaceMath.Wrap((long)flank + Math.Clamp(SpaceMath.Delta(flank, want), -_p.RoundLeanDegrees * SpaceMath.Degree, _p.RoundLeanDegrees * SpaceMath.Degree));
        if (Gliding)
        {
            Pilot.Dark(ref B.Main, ref B.MainTicks); Pilot.Dark(ref B.Jets, ref B.JetTicks);
            return;
        }

        // ---- jets: they lean as far as the nose leads the way; in the bend back they only brake to its speed, for leaning they brake as well
        long sideV = 0, backV = 0;
        if (back) backV = Math.Max(0, v - (far && dx * m.VX + dy * m.VY < 0 ? Math.Min(keep, _top * _p.RoundBendPercent / 100) : _top * _p.RoundBendPercent / 100));
        else if (lead > 0) sideV = SpaceMath.Scale(v, SpaceMath.Sin(Math.Min(Math.Min(Math.Abs(turn), lead), SpaceMath.QuarterTurn)));
        long need = Math.Max(backV, sideV);
        if (B.Jets) { if (B.JetTicks >= _p.MinBurnTicks && need * 1000 < _top * 3) Pilot.Dark(ref B.Jets, ref B.JetTicks); }
        else if (need * 100 > _top * 3 && B.JetTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Jets, ref B.JetTicks);
        if (B.Jets && v > 0) thrust = Pilot.Lean(_c, _p, m, v, backV / JetTime, (turn > 0 ? sideV : -sideV) / JetTime);

        // ---- main engines
        bool near = back ? lead >= (B.Main ? 0 : LightLead * SpaceMath.Degree)
            : Math.Abs(SpaceMath.Delta(m.H, want)) <= LightDegrees * SpaceMath.Degree;
        // slow and with the nose not there yet: some way along the nose while it turns. rule: m7-space-battle §10.6
        if (!near && v < keep)
        {
            if (!B.Main && v * 100 < keep * RollBelowPercent && B.MainTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Main, ref B.MainTicks);
            if (B.Main) thrust = thrust with { Main = Math.Clamp((keep - v) / 5, _push / 10, _push) };
            return;
        }
        if (B.Main) { if (!near && B.MainTicks >= _p.MinBurnTicks) Pilot.Dark(ref B.Main, ref B.MainTicks); }
        else if (near && B.MainTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Main, ref B.MainTicks);
        if (B.Main) thrust = thrust with { Main = near ? _push : _push / 10 };
    }
}
