namespace Praedra.Core.SpaceBattle;

/// <summary>Which engines burn, and since when. rule: m7-space-battle §4.9</summary>
public struct Burners
{
    public bool Main, Jets;
    /// <summary>The main burn pushes stern first.</summary>
    public bool Back;
    /// <summary>Ticks since each was lit or went dark.</summary>
    public int MainTicks, JetTicks;

    public static Burners Dark => new() { MainTicks = 10_000, JetTicks = 10_000 };
}

/// <summary>A way through the field: corner points in millimetres. The last is the goal; <see cref="Hard"/> marks a player's waypoint, which must be passed closely.</summary>
internal sealed record Route(long[] X, long[] Y, bool[] Hard)
{
    public int Last => X.Length - 1;

    /// <summary>The same corners on the way to other points.</summary>
    public Route To(IReadOnlyList<(long X, long Y)> points)
    {
        var (x, y) = ((long[])X.Clone(), (long[])Y.Clone());
        for (int i = 0, k = 0; i < x.Length; i++) if (Hard[i]) { (x[i], y[i]) = points[k]; k++; }
        return new Route(x, y, Hard);
    }
}

/// <summary>How a trial flight is flown. rule: m7-space-battle §7.4</summary>
internal readonly record struct Style(bool Astern, int BendPercent, int SpeedPercent, int LightUpDegrees)
{
    /// <summary>Stop at every corner, turn on the spot, fly straight along the nose: the last way. rule: m7-space-battle §7.4</summary>
    public bool CornerByCorner { get; init; }
    /// <summary>The share of top speed holds only for the bends: full speed up to where it must brake for the corner, and again behind it. rule: m7-space-battle §7.3</summary>
    public bool SlowBends { get; init; }
    /// <summary>How slowly it takes each corner, three bits a corner: a step of <see cref="Pilot.BendSteps"/>. Only with <see cref="SlowBends"/>. rule: m7-space-battle §7.10</summary>
    public ulong Corners { get; init; }
    public Style With(int corner, int step) => this with { Corners = Corners & ~(7UL << 3 * corner) | (ulong)step << 3 * corner };
    public const int MostCorners = 21;
    public int Step(int corner) => corner is < 0 or >= MostCorners ? 0 : (int)(Corners >> 3 * corner & 7);
    /// <summary>It keeps some way along its nose while it turns, and never turns on the spot. rule: m7-space-battle §10.6</summary>
    public bool Rolls { get; init; }
    /// <summary>It keeps so much way that its turn is a curve. rule: m7-space-battle §10.6 (order 183)</summary>
    public bool Curves { get; init; }
    /// <summary>It turns to this direction first, on the way it is on, and its route begins where that turn ends. rule: m7-space-battle §7.10</summary>
    public int? TurnsTo { get; init; }
    /// <summary>The bend speed of that first turn, percent of top speed: a ship that flies the wrong way slows down to it and glides on while its nose comes round. rule: m7-space-battle §7.10</summary>
    public int TurnPercent { get; init; }
    /// <summary>It lets a friend pass before it, but goes on slowly that way meanwhile, at the pace of the first turn: so many ticks from the start. rule: m7-space-battle §7.5</summary>
    public int CreepTicks { get; init; }
    /// <summary>So many ticks from the start it flies at its share of top speed and lets a bigger friend draw ahead, then at full speed. 0: all the way. rule: m7-space-battle §6.1 (order 184)</summary>
    public int BehindTicks { get; init; }
    /// <summary>A big ship turned well away from its way brakes on while its nose comes round, and does not glide on at its bend speed; a small one under way never stops to turn (§10.7). rule: m7-space-battle §7.3</summary>
    public bool BrakesOn { get; init; }
}

/// <summary>
/// The hand on the helm of a trial flight: looks at the next piece of the route each tick and says what pushes and where the nose goes. It only steers;
/// <see cref="Flight"/> moves the ship. rule: m7-space-battle §7.2, §7.3
/// </summary>
internal struct Pilot
{
    // The feel of the helm, in ticks and percent. DEFAULT, tuned in step 2. rule: m7-space-battle §7.2
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int JetTime = 10, MainTime = 5;                       // an error is taken out over this many ticks
    private const int MainOnPercent = 10, JetsOnPercent10 = 25;         // lit above this share of top speed (jets in tenths of a percent)
    private const int MainOffPercent10 = 5, JetsOffPercent10 = 3;       // dark below this, tenths of a percent
    private const int LowPushPercent = 10;                              // the least push of a lit engine
    private const int BrakePercent = 93;                                // brakes are laid out for this share of their strength
    private const int FreeLeanCos1000 = 990;                            // within 8 degrees of the way to go the jets correct freely
    private const int WellAwayCos1000 = -500;                           // more than 120 degrees off the way to go it flies well away from it. rule: m7-space-battle §7.3
    private const long BendRoomMm = 150_000;                            // it has its bend speed this far before the corner
    private const int HopTicks = 22;                                    // a short hop burns this long at least
    private const int RollToPercent = 125;                              // of the way it keeps in a turn: a faster ship needs no engines for it,
    private const int RollBelowPercent = 60;                            // and one slower than this lights them
    private const int StopAtPercent = 3, StopTurnDegrees = 3;           // it creeps up to a corner at which it stops, and goes on when the nose is on the way
    private const long StopRoomMm = 10_000;
    private const int CreepPart = 4;                                    // it creeps when less than this part of its brakes would do: at full strength it would be there in half the time
    public static readonly int[] BendSteps = { 100, 75, 50, 35, 20, 0 }; // percent of top speed: how fast it takes a corner. The last: it stops there and turns

    private readonly SpaceClass _c;
    private readonly SpaceParams _p;
    private readonly Route _r;
    private readonly Style _s;
    private readonly int _hits;
    private readonly long _top, _push, _cruise, _rolls;
    private long _hopPush;
    private int _next;      // the corner the ship is on its way to
    private bool _braking;  // the last brake to rest
    private bool _straight; // corner by corner: the nose is on the line
    private int _ticks;     // since the start, while it falls behind a friend
    public Burners B;
    /// <summary>The last brake to rest has begun.</summary>
    public readonly bool Braking => _braking;
    /// <summary>The corner it is on its way to.</summary>
    public readonly int Next => _next;
    /// <summary>The player's waypoints it has passed.</summary>
    public int Passed { get; private set; }

    public Pilot(SpaceClass c, SpaceParams p, int engineHits, Route r, Style s, in Motion m, Burners b)
    {
        _c = c; _p = p; _r = r; _s = s; _hits = engineHits; B = b;
        _top = Flight.TopSpeed(c, engineHits);
        _push = Flight.MainPush(c, engineHits);
        if (s.Astern) { _top = _top * p.BackSpeedPercent / 100; _push = c.Push; }
        _cruise = _top * s.SpeedPercent / 100;
        _rolls = s.Rolls ? _top * p.WayPercent / 100 : 0;
        _next = 0; _braking = false; _straight = false;
        _hopPush = long.MaxValue;
        if (m.Speed == 0) SetHop(m);
    }

    /// <summary>A short hop uses less push, so that its burn still lasts its two seconds. rule: m7-space-battle §4.9</summary>
    private void SetHop(in Motion m)
    {
        long d = _s.CornerByCorner ? SpaceMath.Length(_r.X[_next] - m.Xmm, _r.Y[_next] - m.Ymm) : Left(m, out _, out _, out _);
        _hopPush = Math.Max(1, d * 1000 / (HopTicks * HopTicks));
    }

    /// <summary>
    /// How far it still is along the route (mm); and the point to steer at, a little ahead on the route. The further ahead, the faster the ship is:
    /// two seconds of flight. A hard waypoint is never cut. rule: m7-space-battle §7.2
    /// </summary>
    private long Left(in Motion m, out long aimX, out long aimY, out long toCorner)
    {
        long px = m.Xmm, py = m.Ymm, look = m.Speed * 2 * JetTime / 1000 + (Stops(_next) ? 3_000 : 50_000);
        while (_next < _r.Last)
        {
            long dx = _r.X[_next] - px, dy = _r.Y[_next] - py, d = SpaceMath.Length(dx, dy);
            if (_r.Hard[_next]) { if (d > _p.WaypointM * 1000L * 9 / 10) break; }
            else if (d > look)
            {
                // passed the corner on the outside: the next leg already leads on
                long ex = _r.X[_next + 1] - _r.X[_next], ey = _r.Y[_next + 1] - _r.Y[_next];
                if (_next == 0 || (px - _r.X[_next]) / 1000 * (ex / 1000) + (py - _r.Y[_next]) / 1000 * (ey / 1000) <= 0) break;
            }
            Pass();
        }
        aimX = _r.X[_next]; aimY = _r.Y[_next];
        toCorner = SpaceMath.Length(aimX - px, aimY - py);
        long left = toCorner, ahead = look - toCorner;
        for (int k = _next; k < _r.Last; k++)
        {
            long ex = _r.X[k + 1] - _r.X[k], ey = _r.Y[k + 1] - _r.Y[k], e = SpaceMath.Length(ex, ey);
            left += e;
            if (ahead > 0 && !_r.Hard[k])
            {
                long step = Math.Min(ahead, e);
                if (e > 0) { aimX = _r.X[k] + ex * step / e; aimY = _r.Y[k] + ey * step / e; }
                ahead -= e;
            }
            else ahead = 0;
        }
        return left;
    }

    /// <summary>What a lit main engine still gives when it is no longer wanted but its two seconds are not over. rule: m7-space-battle §4.9</summary>
    public static long LowPush(SpaceClass c, int engineHits, bool back) => (back ? -c.Push : Flight.MainPush(c, engineHits)) * LowPushPercent / 100;

    /// <summary>One tick at the helm. <paramref name="nose"/> is where the nose should go, or -1 when nothing needs it. Returns false once the ship lies at its goal.</summary>
    public bool Steer(in Motion m, out Thrust thrust, out int nose)
    {
        if (!(B.Main && B.Back != _s.Astern))
        {
            bool more = Helm(m, out thrust, out nose);
            if (B.Main) B.Back = _s.Astern;
            return more;
        }
        // a burn of the flight before, the other way along the keel: it runs out first. rule: m7-space-battle §4.9
        var old = B;
        B.Main = false; B.MainTicks = -1;
        Helm(m, out thrust, out nose);
        if (++old.MainTicks >= _p.MinBurnTicks) return true;
        B.Main = true; B.MainTicks = old.MainTicks; B.Back = old.Back;
        thrust = thrust with { Main = LowPush(_c, _hits, old.Back) };
        return true;
    }

    private bool Helm(in Motion m, out Thrust thrust, out int nose)
    {
        if (B.MainTicks < 10_000) B.MainTicks++;
        if (B.JetTicks < 10_000) B.JetTicks++;
        if (_s.CornerByCorner) return SteerCorners(m, out thrust, out nose);
        long left = Left(m, out long ax, out long ay, out long toCorner), v = m.Speed;
        nose = -1; thrust = Thrust.None;
        if (v == 0)
        {
            if (_next == _r.Last && left <= _p.ArriveM * 1000L) { Dark(ref B.Main, ref B.MainTicks); Dark(ref B.Jets, ref B.JetTicks); return false; }
            if (_braking) { _braking = false; SetHop(m); }
        }
        long dx = ax - m.Xmm, dy = ay - m.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
        // speeds along the aim and across it (plus = to the right of it)
        long along = (m.VX * dx + m.VY * dy) / d, across = (m.VX * dy - m.VY * dx) / d;
        long brakeFrom = left * 1000 - v; // where the ship will be after this tick
        // the last brake: just the strength that ends on the point. rule: m7-space-battle §7.2
        long need = brakeFrom <= 0 ? _c.Push : v * v / (2 * brakeFrom);
        if (!_braking && v > 0 && need >= _c.Push * BrakePercent / 100) _braking = true;
        if (_braking)
        {
            // near enough to have arrived, and so slow that it would creep the last of it: it stops there. rule: m7-space-battle §7.7
            bool creeps = _next == _r.Last && left <= _p.ArriveM * 1000L && need * CreepPart < _c.Push;
            long lateral = across / JetTime, back = along < 0 || creeps ? _c.Push : Math.Min(need, _c.Push);
            Light(ref B.Jets, ref B.JetTicks);
            thrust = v <= Math.Max(back, _c.Push / 20) || v <= _c.Push && left < 2000 ? new Thrust(0, -m.VX, -m.VY) : Jets(m, v, back, dx, dy, d, lateral);
            if (B.Main && B.MainTicks < _p.MinBurnTicks) thrust = thrust with { Main = Signed(_push * LowPushPercent / 100) };
            else if (B.Main) Dark(ref B.Main, ref B.MainTicks);
            return true;
        }

        int way = SpaceMath.Direction(dx, dy);
        nose = _s.Astern ? SpaceMath.Wrap((long)way + SpaceMath.HalfTurn) : way;
        // damaged engines: a ship that is faster than they could make it keeps its speed. rule: m7-space-battle §4.7, §4.8
        long wish = v > _top && !_s.Astern && _s.SpeedPercent == 100 ? Math.Min(v, _c.TopSpeed) : _s.SlowBends || _s.BehindTicks > 0 && _ticks++ >= _s.BehindTicks ? _top : _cruise;
        // a tight bend: ask for less speed while the way is far off. rule: m7-space-battle §7.3
        bool bend = v > _top / 50 && along * 1000 < v * 866;
        // with the nose less than a quarter turn off its way a curve brings it nearer: before that it would only carry it away. rule: m7-space-battle §10.6 (order 183)
        bool curve = _s.Curves && Math.Abs(SpaceMath.Delta(m.H, nose)) <= SpaceMath.QuarterTurn;
        long keeps = curve ? _top * _p.CurvePercent / 100 : _rolls;
        if (bend) wish = Math.Min(wish, Math.Max(curve ? keeps : 0, _top * _s.BendPercent / 100));
        long fast = SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * left * 1000);
        wish = Math.Min(wish, fast);
        if (_s.SlowBends && _s.Corners != 0)
        {
            long to = toCorner;
            for (int k = _next; k < _r.Last; k++)
            {
                if (_s.Step(k) > 0) wish = Math.Min(wish, Stops(k) ? SlowedFor(_top * StopAtPercent / 100, to, StopRoomMm) : SlowedFor(_top * BendSteps[_s.Step(k)] / 100, to));
                to += SpaceMath.Length(_r.X[k + 1] - _r.X[k], _r.Y[k + 1] - _r.Y[k]);
            }
            if (_next > 0 && (Stops(_next - 1) ? Math.Abs(SpaceMath.Delta(m.H, nose)) > StopTurnDegrees * SpaceMath.Degree : along * 1000 < v * FreeLeanCos1000)) wish = Math.Min(wish, _top * BendSteps[_s.Step(_next - 1)] / 100);
        }
        else if (_s.SlowBends && _next < _r.Last) wish = Math.Min(wish, SlowedFor(_cruise, toCorner));
        else if (_s.SlowBends && along * 1000 < v * FreeLeanCos1000) wish = Math.Min(wish, _cruise);
        // what is missing, in the frame of the ship's own way: back (plus = too fast) and to the side
        long backV, sideV, wx = wish * dx / d, wy = wish * dy / d;
        if (v > 0)
        {
            // the jets cannot add speed: they turn the speed there is toward the aim
            long keep = Math.Min(wish, v), gx = keep * dx / d - m.VX, gy = keep * dy / d - m.VY;
            backV = -(gx * m.VX + gy * m.VY) / v;
            sideV = (gx * m.VY - gy * m.VX) / v; // plus = to the right of the way it flies
        }
        else { backV = 0; sideV = 0; }

        int off = Math.Abs(SpaceMath.Delta(m.H, nose));
        bool near = off <= _s.LightUpDegrees * SpaceMath.Degree;

        // ---- jets
        // the nose leads: the jets lean only as far as the nose is ahead of the way. In a bend the ship brakes to the bend speed and slides on; leaning
        // takes more speed away, but never the last of it, until the engines light. rule: m7-space-battle §4.2, §7.3
        if (v > 0 && along * 1000 < v * FreeLeanCos1000)
        {
            int lead = SpaceMath.Delta(SpaceMath.Direction(m.VX, m.VY), _s.Astern ? SpaceMath.Wrap((long)m.H + SpaceMath.HalfTurn) : m.H);
            if (across > 0) lead = -lead; // plus = the nose is on the side the way must go
            long most = lead <= 0 ? 0 : SpaceMath.Scale(v, SpaceMath.Sin(Math.Min(lead, SpaceMath.QuarterTurn)));
            sideV = Math.Clamp(sideV, -most, most);
            // in a curve it keeps the speed of the curve: jets that brake below it burn against the engines. rule: m7-space-battle §10.6 (order 183)
            if (bend && v <= Math.Max(curve ? keeps : 0, _top * Math.Min(_s.BendPercent, _next > 0 ? BendSteps[_s.Step(_next - 1)] : 100) / 100))
            {
                // the jets lean only while the nose is ahead on the side to which the way must turn. A new order in the middle of a turn often needs the other side, and for a way right astern
                // there is no side: nothing would slow it down any more, it would glide the wrong way until its nose is round. rule: m7-space-battle §7.3
                bool floor = v <= _top * _p.SlideFloorPercent / 100;
                if (floor || !_s.BrakesOn || along * 1000 >= v * WellAwayCos1000) backV = 0;
                if (!near && floor) sideV = 0;
            }
        }
        long jetNeed = Math.Max(backV, Math.Abs(sideV));
        if (B.Jets) { if (B.JetTicks >= _p.MinBurnTicks && jetNeed * 1000 < _top * JetsOffPercent10) Dark(ref B.Jets, ref B.JetTicks); }
        else if (jetNeed * 1000 > _top * JetsOnPercent10 && B.JetTicks >= _p.MinDarkTicks)
        {
            // small drifts wait for the last brake when it is near
            bool soon = left < Flight.Slide(_c, v) + v * 40 / 1000;
            if (!soon || jetNeed * 100 > _top * MainOnPercent) Light(ref B.Jets, ref B.JetTicks);
        }
        if (B.Jets && v > 0) thrust = Lean(_c, _p, m, v, Math.Max(0, backV) / JetTime, sideV / JetTime);

        // ---- main engines (astern: the bow jets that push the ship back)
        long nx = SpaceMath.Sin(m.H), ny = SpaceMath.Cos(m.H);
        if (_s.Astern) { nx = -nx; ny = -ny; }
        long lack = SpaceMath.Scale(wx - m.VX, nx) + SpaceMath.Scale(wy - m.VY, ny);
        // in a bend the engines stay lit: they give back what the leaning jets take
        // slow and with the nose not there yet: it keeps some way along its nose while it turns. rule: m7-space-battle §10.6
        bool rolls = !near && wish >= keeps && v < keeps * RollToPercent / 100;
        long roll = rolls ? keeps - SpaceMath.Scale(m.VX, nx) - SpaceMath.Scale(m.VY, ny) : 0;
        if (rolls)
        {
            if (B.Main) { if (B.MainTicks >= _p.MinBurnTicks && roll * 1000 < _top * MainOffPercent10) Dark(ref B.Main, ref B.MainTicks); }
            else if (roll * 100 > keeps * (100 - RollBelowPercent) && v < keeps && B.MainTicks >= _p.MinDarkTicks) Light(ref B.Main, ref B.MainTicks);
            lack = roll;
        }
        else if (B.Main) { if (B.MainTicks >= _p.MinBurnTicks && (!near || lack * 1000 < _top * MainOffPercent10 && (bend || !B.Jets))) Dark(ref B.Main, ref B.MainTicks); }
        else if (lack * 100 > _top * MainOnPercent && near && B.MainTicks >= _p.MinDarkTicks) Light(ref B.Main, ref B.MainTicks);
        if (B.Main)
        {
            long full = Math.Min(_push, _hopPush);
            thrust = thrust with { Main = Signed(Math.Clamp(lack / MainTime, full * LowPushPercent / 100, full)) };
        }
        return true;
    }

    /// <summary>It has passed a corner and flies far off the way.</summary>
    public readonly bool IsWide(in Motion m)
    {
        if (_next == 0) return false;
        long dx = _r.X[_next] - m.Xmm, dy = _r.Y[_next] - m.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
        return (m.VX * dx + m.VY * dy) / d * 1000 < m.Speed * 600;
    }

    /// <summary>The most speed from which it is down to its bend speed at a corner so far away.</summary>
    private readonly long SlowedFor(long bend, long toCorner, long room = BendRoomMm) => SpaceMath.Root(bend * bend + 2 * _c.Push * BrakePercent / 100 * Math.Max(0, toCorner - room) * 1000);
    /// <summary>The step that makes it slower at a corner than it was there.</summary>
    public static int Slower(SpaceClass c, Style s, int corner, long speed)
    {
        int step = Math.Min(s.Step(corner) + 2, BendSteps.Length - 1);
        while (step < BendSteps.Length - 1 && c.TopSpeed * BendSteps[step] / 100 > speed * 9 / 10) step++;
        return step;
    }
    private readonly bool Stops(int corner) => corner >= 0 && _s.Step(corner) == BendSteps.Length - 1;

    /// <summary>The corner that a ship at this place has trouble with: the one behind it while it still turns, else the one ahead. -1 for none.</summary>
    public readonly int Trouble(in Motion m)
    {
        long dx = _r.X[_next] - m.Xmm, dy = _r.Y[_next] - m.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
        return _next == _r.Last || _next > 0 && (m.VX * dx + m.VY * dy) / d * 1000 < m.Speed * FreeLeanCos1000 ? _next - 1 : _next;
    }

    private readonly long Signed(long push) => _s.Astern ? -push : push;

    /// <summary>Jets along and across the line to the goal.</summary>
    private readonly Thrust Jets(in Motion m, long v, long back, long dx, long dy, long d, long across)
    {
        // desired push: against the way to the goal, and against the drift across it
        long px = -(back * dx / d) - across * dy / d, py = -(back * dy / d) + across * dx / d;
        long b = -(px * m.VX + py * m.VY) / v, s = (px * m.VY - py * m.VX) / v;
        return Lean(_c, _p, m, v, Math.Max(0, b), s);
    }

    /// <summary>
    /// The jets' push from its share straight back and its share to the side of the ship's own way: never stronger than the class's push, never leaning
    /// further than allowed, never making the ship faster. rule: m7-space-battle §4.2
    /// </summary>
    public static Thrust Lean(SpaceClass c, SpaceParams p, in Motion m, long v, long back, long side)
    {
        long sin = SpaceMath.Sin(p.JetLeanDegrees * SpaceMath.Degree), cos = SpaceMath.Cos(p.JetLeanDegrees * SpaceMath.Degree);
        if (sin == 0) side = 0;
        if (side != 0) back = Math.Max(back, Math.Abs(side) * cos / sin + 1);
        long size = SpaceMath.Length(back, side);
        if (size > c.Push) { back = back * c.Push / size; side = side * c.Push / size; size = c.Push; }
        // not faster than before: size <= 2 v cos(lean)
        if (size > 0 && size * size > 2 * v * back) { long f = 2 * v * back / size; back = back * f / size; side = side * f / size; }
        return new Thrust(0, (-back * m.VX + side * m.VY) / v, (-back * m.VY - side * m.VX) / v);
    }

    /// <summary>Stop, turn on the spot, fly straight along the nose, stop. rule: m7-space-battle §7.4</summary>
    private bool SteerCorners(in Motion m, out Thrust thrust, out int nose)
    {
        nose = -1; thrust = Thrust.None;
        long v = m.Speed, dx = _r.X[_next] - m.Xmm, dy = _r.Y[_next] - m.Ymm, d = SpaceMath.Length(dx, dy);
        if (!_straight)
        {
            if (B.Main && B.MainTicks < _p.MinBurnTicks) thrust = new Thrust(Signed(_push * LowPushPercent / 100), 0, 0);
            else if (B.Main) Dark(ref B.Main, ref B.MainTicks);
            if (v > 0) { Light(ref B.Jets, ref B.JetTicks); thrust = Flight.Brake(_c, m) with { Main = thrust.Main }; return true; }
            if (B.Jets) Dark(ref B.Jets, ref B.JetTicks);
            if (d <= _p.ArriveM * 1000L / 2)
            {
                if (_next == _r.Last) return thrust.Main != 0;
                Pass();
                return true;
            }
            nose = SpaceMath.Direction(dx, dy);
            if (_s.Astern) nose = SpaceMath.Wrap((long)nose + SpaceMath.HalfTurn);
            if (m.H == nose && m.W == 0 && B.MainTicks >= _p.MinDarkTicks) { _straight = true; _braking = false; SetHop(m); }
            else return true;
        }
        nose = m.H;
        long along = d == 0 ? -1 : (m.VX * (dx / 100) + m.VY * (dy / 100)) / Math.Max(1, d / 100), rest = d * 1000 - v;
        long need = along < 0 || rest <= 0 ? _c.Push : v * v / (2 * rest);
        if (v > 0 && need >= _c.Push * BrakePercent / 100) _braking = true;
        if (_braking)
        {
            if (B.Main) Dark(ref B.Main, ref B.MainTicks);
            Light(ref B.Jets, ref B.JetTicks);
            long b = Math.Min(need, _c.Push);
            thrust = v <= Math.Max(b, _c.Push / 20) ? new Thrust(0, -m.VX, -m.VY) : new Thrust(0, -(m.VX * b / v), -(m.VY * b / v));
            if (v <= Math.Max(b, _c.Push / 20)) _straight = false;
            return true;
        }
        long lack = Math.Min(_cruise, SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * d * 1000)) - v;
        if (!B.Main && v == 0) Light(ref B.Main, ref B.MainTicks);
        if (B.Main && B.MainTicks >= _p.MinBurnTicks && lack * 1000 < _top * MainOffPercent10) Dark(ref B.Main, ref B.MainTicks);
        if (B.Main)
        {
            long full = Math.Min(_push, _hopPush);
            thrust = new Thrust(Signed(Math.Clamp(lack / MainTime, full * LowPushPercent / 100, full)), 0, 0);
        }
        return true;
    }

    private void Pass() { if (_r.Hard[_next]) Passed++; _next++; }

    public static void Light(ref bool on, ref int ticks) { if (!on) { on = true; ticks = 0; } }
    public static void Dark(ref bool on, ref int ticks) { if (on) { on = false; ticks = 0; } }
}
