namespace Praedra.Core.SpaceBattle;

/// <summary>
/// From where a place beside a ship is counted. Beside: from the nearest seen enemy or, with none in sight, from where the ship is going. Astern: from its
/// stern. Guard: at its stern, on the side of the small enemy that wants to go there. Closing: no place, a small ship flies at its target itself.
/// rule: m7-space-battle §8 (Escort), §10.7, §10.10
/// </summary>
internal enum PostKind { Beside, Astern, Guard, Closing, Waiting }

/// <summary>
/// The place of an escort beside its friend, or of a small ship behind its target: the direction from that ship, clockwise, and how far off.
/// rule: m7-space-battle §8 (Escort), §10.10
/// </summary>
internal readonly record struct Post(int Bearing, long FarMm, PostKind Kind = PostKind.Beside)
{
    /// <summary>It has the stern for itself and flies to and fro there. rule: m7-space-battle §10.10</summary>
    public bool Alone { get; init; }
    /// <summary>Round and round behind the stern, where there is room for it. rule: m7-space-battle §10.10</summary>
    public bool Loops { get; init; }
    /// <summary>Round the target the other way than it would by itself.</summary>
    public bool Other { get; init; }
    private const int GuardSide = 23 * SpaceMath.Degree; // the middle of a guard's beat is at most so far off straight astern: then the beat ends where the stern quarter ends. rule: m7-space-battle §8 (Escort)
    private const int TurnsOnTicks = 300; // an enemy that turns is taken to turn on for so long at most. rule: m7-space-battle §Numbers (in the code)
    private const long LeastWayMm = 300_000; // a friend that goes less far than this in the time it needs for the distance: its bow counts. rule: m7-space-battle §Numbers (in the code)

    /// <summary>The direction from the friend, k ticks from now.</summary>
    public int Side(Mover friend, Mover? threat, int k)
    {
        var f = friend.At(k);
        long ahead = f.H;
        if (Kind == PostKind.Waiting) ahead = 0; // the bearing is a direction on the field
        else if (Kind != PostKind.Beside)
        {
            ahead += SpaceMath.HalfTurn;
            if (Kind == PostKind.Astern) ahead += (long)friend.At(0).W * Math.Min(k, TurnsOnTicks); // an enemy that turns goes on turning: it wants its nose on somebody
            if (Kind == PostKind.Guard && threat != null)
            {
                // between the two while the enemy is behind; the nearer that one comes to the bow, the nearer to straight astern: then it is in time on both sides
                var t = threat.At(k);
                int off = SpaceMath.Delta(SpaceMath.Wrap(ahead), SpaceMath.Direction(t.Xmm - f.Xmm, t.Ymm - f.Ymm));
                ahead += Math.Abs(off) <= GuardSide ? off : Math.Sign(off) * (long)GuardSide * (SpaceMath.HalfTurn - Math.Abs(off)) / (SpaceMath.HalfTurn - GuardSide);
            }
        }
        else if (threat != null) { var t = threat.At(k); ahead = SpaceMath.Direction(t.Xmm - f.Xmm, t.Ymm - f.Ymm); }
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
        if (Kind == PostKind.Closing) return (f.Xmm, f.Ymm);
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
    private const int BesidePercent = 120;      // of the clear space: so far beside the way of a friend that overtakes it,
    private const int AsidePercent = 85;        // and it goes there with at most this share of its speed: the rest takes it along with the friend
    private const int SoonTicks = 100;          // a friend that is under way in ten seconds is not one that hardly moves
    private const int BrakePercent = 60;        // it closes in so that this share of its brakes would do
    private const int OnPercent = 12, OffPercent = 2; // of top speed: an error lights the engines, and they burn until it is this small
    private const int PastSlides = 2;           // it looks for rocks as far ahead as it needs to stop twice,
    private const int PastTicks = 50;           // and flies in five seconds
    private const int JetTime = 10;             // the jets take an error out in a second
    private const int RollBelowPercent = 60;    // of the way it keeps in a turn: slower than this the engines light for it
    private const long CircleMm = 400_000;      // beside a friend that hardly moves it circles round its place this far from it
    private const int BendBelowPercent = 150;   // of its least speed: faster than this a small ship brakes in a turn,
    private const int BendAbovePercent = 70;    // slower than this it has no way to bend: it gets under way first
    private const int BendPercent = 100;        // slower it pushes across its way, with this share of its speed as the error to take out
    private const int DartOverPercent = 105;    // of its least speed: so fast a small ship circles round its place
    private const int WeavePercent = 5;         // of that speed: when its place moves faster than this it does not circle, it flies with it and weaves,
    private const int WithPercent = 45;         // and with a place faster than this part of its top speed it flies straight
    private const int TurnBackPercent = 200;    // of a quarter turn of its nose: so long before it is abeam of its place it turns back
    private const int WellAwayCos1000 = -500;   // more than 120 degrees off the way it wants it flies well away from it, as in Pilot: it brakes, and brakes on until it is less than 90 off
    private const int DartTurnPercent = 80;     // of the room that its nose needs for a turn at that speed: the circle

    private readonly SpaceClass _c;
    private readonly SpaceParams _p;
    private readonly long _top, _push, _way, _circle;
    private readonly bool _darts;
    private readonly Post _post;
    private readonly int _aside;
    public Burners B;

    /// <param name="aside">1 or -1: the friend overtakes it, and it lets it pass on its left or on its right. rule: m7-space-battle §8 (Escort)</param>
    public Escorter(SpaceClass c, SpaceParams p, int engineHits, int wayPercent, Post post, Burners b, int aside = 0)
    {
        _c = c; _p = p; B = b; _post = post; _aside = aside;
        _top = Flight.TopSpeed(c, engineHits); _push = Flight.MainPush(c, engineHits); _way = _top * wayPercent / 100;
        _darts = wayPercent > p.WayPercent;
        // a quarter turn of the nose on a quarter of the circle: two thirds of the speed times the time
        _circle = _darts ? Math.Max(CircleMm, _way * DartOverPercent / 100 * c.QuarterTicks * 2 / 3 / 1000 * DartTurnPercent / 100) : CircleMm;
    }

    private static bool Rests(long way, Mover friend, int k) => friend.At(k).Speed * 2 < way && friend.At(k + SoonTicks).Speed * 2 < way;

    /// <summary>A big escort whose friend hardly moves, with no enemy in sight: it does not fly circles, it lies at its place. rule: m7-space-battle §10.6</summary>
    public static bool Lies(SpaceClass c, SpaceParams p, Mover? threat, Mover friend) => !c.Small && threat == null && Rests(c.TopSpeed * p.WayPercent / 100, friend, 0);
    public static bool IsThere(in Motion m, (long X, long Y) place) => SpaceMath.Length(place.X - m.Xmm, place.Y - m.Ymm) < CircleMm;

    /// <summary>Near enough to its place: it comes to rest where it is and turns its bow the way the friend looks. rule: m7-space-battle §10.6</summary>
    private void Lie(in Motion m, in Motion friend, out Thrust thrust, out int nose)
    {
        nose = friend.H; thrust = Thrust.None;
        long v = m.Speed;
        if (B.Main && B.MainTicks >= _p.MinBurnTicks) Pilot.Dark(ref B.Main, ref B.MainTicks);
        if (B.Main) { thrust = new Thrust(_push / 10, 0, 0); return; }
        if (B.Jets) { if (v == 0 && B.JetTicks >= _p.MinBurnTicks) Pilot.Dark(ref B.Jets, ref B.JetTicks); }
        else if (v > 0 && B.JetTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Jets, ref B.JetTicks);
        if (B.Jets && v > 0) thrust = v <= _c.Push ? new Thrust(0, -m.VX, -m.VY) : Pilot.Lean(_c, _p, m, v, _c.Push, 0);
    }

    public void Steer(in Motion m, Mover escorted, Mover? threat, IReadOnlyList<Circle> near, int k, out Thrust thrust, out int nose)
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
        // a big escort lies beside a friend at rest as long as nobody is in sight, its bow the way the friend looks. rule: m7-space-battle §8 (Escort), §10.6
        bool rests = Rests(_way, escorted, k), lies = rests && !_c.Small && threat == null;
        if (lies && far == _post.FarMm && d < CircleMm) { Lie(m, friend, out thrust, out nose); return; }
        if (_aside != 0 && LetsPass(m, escorted, k, out wx, out wy)) { }
        else if (_darts && threat != null) Dart(m, _post.At(escorted, threat, k), _post.At(escorted, threat, k + PaceTicks), friend, far == _post.FarMm, dx, dy, d, out wx, out wy);
        else if (rests && !lies && far == _post.FarMm && d < 2 * CircleMm)
        {
            // clockwise round its place, and out or in to the circle
            long off0 = Math.Max(1, d), tight = Math.Clamp(CircleMm - d, -CircleMm, CircleMm) * _way / CircleMm;
            wx = friend.VX + (-dy * _way - dx * tight) / off0; wy = friend.VY + (dx * _way - dy * tight) / off0;
        }
        else if (threat == null && !lies && _top < escorted.Class.TopSpeed)
        {
            // slower than its friend: to where its place will be in a minute, else the friend overtakes it
            var (lx, ly) = _post.At(escorted, null, k + LeadTicks);
            long tx = lx - m.Xmm, ty = ly - m.Ymm, t = Math.Max(1, SpaceMath.Length(tx, ty)), pace = t * 1000 / LeadTicks;
            // near the end of its friend's way that minute is no reason to dawdle: it would be caught up with. As fast as it can still stop there
            if (friend.Speed > _top) pace = Math.Max(pace, Math.Min(_top, SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * t * 1000)));
            wx = tx * pace / t; wy = ty * pace / t;
        }
        else
        {
            // as fast as its place moves, and on top of that as much toward it as the brakes can take back in time
            long close = Math.Min(_top, SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * d * 1000));
            var (ax, ay) = _post.At(escorted, threat, k);
            var (bx, by) = _post.At(escorted, threat, k + PaceTicks);
            wx = (bx - ax) * 1000 / PaceTicks + (d == 0 ? 0 : dx * close / d); wy = (by - ay) * 1000 / PaceTicks + (d == 0 ? 0 : dy * close / d);
        }
        Past(_c, m, near, ref wx, ref wy);
        long w = SpaceMath.Length(wx, wy);
        // called back from afar, more than twice the distance that it keeps from its friend: it brakes with its jets while its nose comes round, and does not swing out in a wide bend at full speed.
        // Nearer than that it goes round its friend as before: who brakes there falls back behind it. rule: m7-space-battle §8 (Escort), order 175
        long apart = SpaceMath.Length(m.Xmm - friend.Xmm, m.Ymm - friend.Ymm);
        bool back = _p.RealShells && apart > 2 * _post.FarMm && m.Speed * 100 > _top * _p.SlideFloorPercent && (wx * m.VX + wy * m.VY) / Math.Max(1, w) * 1000 < m.Speed * (B.Jets ? 0 : WellAwayCos1000);
        if (_darts && threat != null && !back) Bend(m, _way, _top, ref wx, ref wy);
        w = SpaceMath.Length(wx, wy);
        if (w > _top) { wx = wx * _top / w; wy = wy * _top / w; }
        long ex = wx - m.VX, ey = wy - m.VY, off = SpaceMath.Length(ex, ey), v = m.Speed;
        nose = off * 100 > _top * OnPercent || B.Main ? SpaceMath.Direction(ex, ey) : w * 100 > _top * OnPercent ? SpaceMath.Direction(wx, wy) : m.H;
        long backV = v == 0 ? 0 : -(ex * m.VX + ey * m.VY) / v, sideV = v == 0 ? 0 : (ex * m.VY - ey * m.VX) / v; // plus = too fast; plus = the way must go to the right

        bool brakes = B.Jets ? backV > 0 : backV * 100 > _top * OnPercent; // a little too much is no reason to leave the engines dark
        int wish = w * 100 > _top * OnPercent ? SpaceMath.Direction(wx, wy) : m.H;
        // slow and with the nose not there yet: some way along the nose while it turns. rule: m7-space-battle §10.6
        if (!back && v < _way && w >= _way / 2 && Math.Abs(SpaceMath.Delta(m.H, brakes ? wish : nose)) > _p.LightUpDegrees * SpaceMath.Degree)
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

    /// <summary>
    /// Out to the side of the friend's way, and along with it: so the friend overtakes it without a stop. False once it has passed.
    /// rule: m7-space-battle §8 (Escort)
    /// </summary>
    private readonly bool LetsPass(in Motion m, Mover escorted, int k, out long wx, out long wy)
    {
        var (f, to) = (escorted.At(k), escorted.At(k + LeadTicks));
        long ux = to.Xmm - f.Xmm, uy = to.Ymm - f.Ymm, u = SpaceMath.Length(ux, uy), beside = _p.ClearMm(_c, escorted.Class) / 100 * BesidePercent;
        wx = wy = 0;
        if (u < beside) return false;
        ux = ux * 1000 / u; uy = uy * 1000 / u;
        long dx = m.Xmm - f.Xmm, dy = m.Ymm - f.Ymm;
        if ((dx * ux + dy * uy) / 1000 < -beside / 2) return false;
        long off = beside - _aside * (dx * uy - dy * ux) / 1000; // plus = still too near to the way of the friend
        long side = off <= 0 ? 0 : Math.Min(_top * AsidePercent / 100, SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * off * 1000)), along = SpaceMath.Root(_top * _top - side * side);
        wx = (ux * along + _aside * uy * side) / 1000; wy = (uy * along - _aside * ux * side) / 1000;
        return true;
    }

    /// <summary>
    /// The speed a small ship wants in a fight: toward its place as fast as it can, and once there round it in a circle that moves with the place. It never asks
    /// for less than its least speed: what the place itself does not need goes into the circle. rule: m7-space-battle §8 (Escort), §10.7
    /// </summary>
    private readonly void Dart(in Motion m, (long X, long Y) a, (long X, long Y) b, in Motion friend, bool there, long dx, long dy, long d, out long wx, out long wy)
    {
        long px = (b.X - a.X) * 1000 / PaceTicks, py = (b.Y - a.Y) * 1000 / PaceTicks, v = _way * DartOverPercent / 100;
        // far off, its place counts as if it flew along with the friend, and it goes there at full speed. Where friend and enemy pass one another the place swings round the friend faster than any ship can
        // fly: whoever copies that from kilometres away flies off to somewhere else. rule: m7-space-battle §8 (Escort), order 175
        bool afar = _p.RealShells && d >= 2 * _circle;
        if (afar) (px, py) = (friend.VX, friend.VY);
        long p = SpaceMath.Length(px, py);
        d = Math.Max(1, d);
        // p, the speed of the place, is above 0 in here: the weaving divides by it
        if (there && d < 2 * _circle && p * 100 > v * WeavePercent)
        {
            // its place moves on: with it, and what that leaves of its least speed goes to and fro across the way
            long ux = px * 1000 / p, uy = py * 1000 / p, ahead = (dx * ux + dy * uy) / 1000, right = (dx * uy - dy * ux) / 1000, over = (m.VX * uy - m.VY * ux) / 1000;
            long along = Math.Clamp(p + Close(ahead), v / 2, _top), across = along >= v ? 0 : SpaceMath.Root(v * v - along * along);
            // it turns back in time: its nose needs that long to come round
            if (p * 100 >= _top * WithPercent) across = Close(right);
            else across = right - over * (_c.QuarterTicks * TurnBackPercent / 100) / 1000 >= 0 ? across : -across;
            wx = (ux * along + uy * across) / 1000; wy = (uy * along - ux * across) / 1000;
            return;
        }
        long gx = dx * 1000 / d, gy = dy * 1000 / d;
        if (there && d < 2 * _circle)
        {
            // the way round that it is on already
            int turn = dx * (m.VY - py) - dy * (m.VX - px) > 0 ? 1 : -1;
            long tight = Math.Clamp(_circle - d, -_circle, _circle) * 1000 / _circle;
            gx = (turn * -dy - dx * tight / 1000) * 1000 / d; gy = (turn * dx - dy * tight / 1000) * 1000 / d;
            long g = Math.Max(1, SpaceMath.Length(gx, gy));
            gx = gx * 1000 / g; gy = gy * 1000 / g;
        }
        else v = afar ? _top : Math.Max(v, Math.Min(_top, SpaceMath.Length(px + gx * _top / 1000, py + gy * _top / 1000)));
        // so much along the way round that the whole is as fast as wanted
        long with = (px * gx + py * gy) / 1000, meets = with * with + v * v - p * p;
        if (afar && p >= v)
        {
            // its friend is the faster one: where it comes toward the escort they meet, else straight after it
            if (with >= 0 || meets < 0) (px, py, with, meets) = (0, 0, 0, v * v);
            p = 0;
        }
        long more = p >= v ? 0 : SpaceMath.Root(meets) - with;
        wx = px + gx * more / 1000; wy = py + gy * more / 1000;
    }

    /// <summary>So fast toward a place that the brakes can take it back in time.</summary>
    private readonly long Close(long mm) => Math.Sign(mm) * Math.Min(_top / 2, SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * Math.Abs(mm) * 1000));

    /// <summary>Round whatever lies in the way that it wants to fly, as far ahead as it needs to turn off. rule: m7-space-battle §8 (Escort), §10.10</summary>
    public static void Past(SpaceClass c, in Motion m, IReadOnlyList<Circle> near, ref long wx, ref long wy, int last = 0) =>
        Routes.Past(m.Xmm, m.Ymm, PastSlides * Flight.Slide(c, m.Speed) + m.Speed * PastTicks / 1000, near, ref wx, ref wy, last);

    /// <summary>A small ship turns round without slowing down to a stop: it asks for a push across its way until that leads where it wants to go;
    /// with <paramref name="to"/> to the right (1) or to the left (-1), else the shorter way. rule: m7-space-battle §10.7</summary>
    public static void Bend(in Motion m, long way, long top, ref long wx, ref long wy, int to = 0)
    {
        long v = m.Speed, w = SpaceMath.Length(wx, wy);
        if (w == 0 || v * 100 > way * BendBelowPercent || v * 100 < way * BendAbovePercent) return;
        long along = (wx * m.VX + wy * m.VY) / v, across = (wx * m.VY - wy * m.VX) / v; // plus = to the right
        if (along * 2 > w) return; // within 60 degrees
        long side = (to != 0 ? to : across >= 0 ? 1 : -1) * Math.Min(v * BendPercent / 100, top);
        wx = m.VX + m.VY * side / v; wy = m.VY - m.VX * side / v;
    }
}
