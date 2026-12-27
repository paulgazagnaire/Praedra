namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The hand on the helm of a small ship behind an armoured target: from wherever it is round the target to its stern, and there to and fro across the stern,
/// ahead and astern along its keel, with its flank on the engines. When the target turns, it goes round with the stern. It never lies still.
/// The same hand keeps a guard at the stern of its friend, on the side of the enemy. rule: m7-space-battle §8 (Escort), §10.10
/// </summary>
internal struct Hounder
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int RoundFrom = 60;           // degrees off the middle of its beat: further off it flies round the target at full speed,
    private const int OnItsWayPercent = 25;     // of top speed: so fast it goes round one way already, and goes on that way,
    private const int MeetTicks = 600, MeetStep = 20; // it looks a minute ahead for the spot where it meets its place
    private const int FarPercent = 170;         // of its distance: further off than this it flies there first
    private const int Swing = 22;               // degrees to each side of straight astern: its beat. The quarter ends at 45
    private const int Trail = 20;               // behind a target that turns it goes round with this place: on the side from which the stern runs away. Across it, the target would turn back
    private const int RunsPercent = 25;          // of top speed: a stern that goes round so fast is one that runs away
    private const int PacePercent = 50;         // of top speed: so fast to and fro, on top of what the stern itself moves
    private const int LeastPercent = 60;        // of that pace: what is left of it when the ship goes astern as fast as it can
    private const int BrakePercent = 60;        // it closes in so that this share of its brakes would do
    private const int OnPercent = 10, OffPercent = 2; // of top speed: an error lights the engines, and they burn until it is this small
    private const int JetTime = 10;             // the jets take an error out in a second
    public const long GuardSpareMm = 200_000;  // a guard flies at least so far outside the clear space of its friend,
    private const int KeepUpPercent = 80;       // and no further out than this share of its top speed goes round as fast as the friend can turn
    private const int LoopPercent = 75;         // of top speed: so fast it goes round and round behind the stern,
    private const int LoopTurnPercent = 70;     // on so much of the circle that its nose could follow at that speed,
    private const long LoopSpareMm = 250_000;   // so far outside the clear space at the near end,
    private const int LoopLead = 15, LoopIn = 45; // with its nose so many degrees inside the circle, and so many more when it is outside
    private const int LoopReachPercent = 110;   // of its longest reach: a circle whose far end is further off is no use
    public const int ApartPercent = 106;        // of the clear space: so far apart are the circles of several of them, and they themselves on their way in,
    public const int WaitApartPercent = 60;     // and those that still wait for the shield: with more they push one another into the reach of the target
    private const long KeepOffMm = 150_000;     // it flies toward the target only so fast that it could stop so far outside the clear space
    private const long RimSpareMm = 100_000;    // so far outside the reach of the guns it flies round to where it waits
    private const long SlantFromMm = 500_000;   // so far outside the reach of the target's guns it begins to come in at a slant,
    private const int SlantSide = 20;           // changes the side when it is so many degrees beside the middle of its place,
    private const int SlantOnPercent = 10;      // of top speed: and begins on the side to which it flies already
    private const int SlantRunsPercent = 25;    // of top speed: a target that flies away from it so fast has to be caught first, straight on
    private const int EaseTicks = 90;           // the last of an error is taken out over nine seconds
    private const long RadianInverse = 57_296;  // thousandths of a degree: turn rate and distance to speed

    private readonly SpaceClass _c;
    private readonly SpaceParams _p;
    private readonly long _top, _push, _back, _clear;
    private readonly Post _post;
    private readonly int _tick; // of the battle, in which this flight begins
    private readonly bool _armed; // the target has guns whose shells fly to where a small ship would be
    private int _way; // round the target: 1 = clockwise, -1 = the other way, 0 = not decided
    private int _slant; // on its way in: 1 = to the right of the straight way, -1 = to the left, 0 = not decided
    private int _spin; // the same for the circle behind its stern
    private readonly long _loop; // half of that circle
    public Burners B;

    public Hounder(SpaceClass c, SpaceParams p, int engineHits, Post post, Burners b, int tick, SpaceClass around)
    {
        _tick = tick; _c = c; _p = p; B = b; _post = post; _clear = p.ClearMm(c, around);
        _top = Flight.TopSpeed(c, engineHits); _push = Flight.MainPush(c, engineHits); _back = _top * p.BackSpeedPercent / 100;
        _loop = HalfLoop(c, _top);
        _armed = p.RealShells && post.Kind == PostKind.Astern && around.Batteries.Any(b => b.Gun is GunKind.Heavy or GunKind.Pulse);
    }

    public void Steer(in Motion m, Mover target, Mover? threat, IReadOnlyList<Circle> near, int k, out Thrust thrust, out int nose)
    {
        if (B.MainTicks < 10_000) B.MainTicks++;
        if (B.JetTicks < 10_000) B.JetTicks++;
        thrust = Thrust.None;
        var t = target.At(k);
        long px = m.Xmm - t.Xmm, py = m.Ymm - t.Ymm, r = Math.Max(1, SpaceMath.Length(px, py)), ux = px * 1000 / r, uy = py * 1000 / r; // away from the target
        int here = SpaceMath.Direction(px, py), middle = _post.Side(target, threat, k), off = SpaceMath.Delta(middle, here); // plus = clockwise of its place
        long wx, wy;
        if (_post.Kind == PostKind.Waiting) WaitOut(m, t, px, py, r, off, k, near, out wx, out wy);
        else if (Math.Abs(off) > RoundFrom * SpaceMath.Degree || r * 100 > _post.FarMm * FarPercent)
        {
            // round the target, or to it from afar: at full speed to where its place will be when it gets there
            if (_way == 0) _way = (_post.Other ? -1 : 1) * WayRound(m, t, ux, uy, off);
            var (x, y) = Meets(m, target, threat, k);
            wx = x - m.Xmm; wy = y - m.Ymm;
            long far = Math.Max(1, SpaceMath.Length(wx, wy));
            wx = wx * _top / far; wy = wy * _top / far;
            if (_armed && r > _post.FarMm && r <= target.Class.LongReachMm + SlantFromMm) Slants(m, t, ux, uy, here, off, ref wx, ref wy);
            Escorter.Past(_c, m, near, ref wx, ref wy, _post.Kind == PostKind.Guard ? 0 : -_way);
            Escorter.Bend(m, _top * _p.DartPercent / 100, _top, ref wx, ref wy, r * 100 > _post.FarMm * FarPercent ? 0 : ux * m.VY - uy * m.VX >= 0 ? 1 : -1); // away from the target: toward it there is no room
        }
        else
        {
            _way = 0;
            // its own way across the stern: on in the direction it goes already, until it has come to the end of its beat
            bool guards = _post.Kind == PostKind.Guard;
            int turn = guards ? t.W : target.At(0).W; // what a friend is going to do is known
            long with = r * turn / RadianInverse, over = ((m.VX - t.VX) * uy - (m.VY - t.VY) * ux) / 1000 - with; // plus = clockwise
            long pace = _top * PacePercent / 100, across;
            bool runs = Math.Abs(with) * 100 > _top * RunsPercent;
            if (runs) across = with - Math.Clamp(Close(r * (off + (guards ? 0 : Math.Sign(turn) * Trail * SpaceMath.Degree)) / (RadianInverse * 1000)), -pace, pace);
            else if (!_post.Alone) across = with - Close(r * off / (RadianInverse * 1000)); // beside others it keeps its place
            else across = with + (off > Swing * SpaceMath.Degree || off >= -Swing * SpaceMath.Degree && over < 0 ? -pace : pace);
            if (Loops) { Loop(m, t, middle, out wx, out wy); Escorter.Past(_c, m, near, ref wx, ref wy); }
            else
            {
                long close = -Close(r - _post.FarMm);
                wx = t.VX + (uy * across + ux * close) / 1000; wy = t.VY + (-ux * across + uy * close) / 1000;
            }
        }
        // never so fast toward the target that it could not stop outside its clear space
        long inward = -((wx - t.VX) * ux + (wy - t.VY) * uy) / 1000, most = Stops(Math.Max(0, r - _clear - KeepOffMm));
        if (inward > most) { wx += ux * (inward - most) / 1000; wy += uy * (inward - most) / 1000; }
        long w = SpaceMath.Length(wx, wy);
        if (w > _top) { wx = wx * _top / w; wy = wy * _top / w; w = _top; }
        nose = m.H;
        if (w * 100 > _top * OnPercent)
        {
            // ahead or astern, whichever its nose is nearer to; astern only as fast as it can go that way
            int way = SpaceMath.Direction(wx, wy), stern = SpaceMath.Wrap((long)way + SpaceMath.HalfTurn);
            bool astern = !Loops && w * LeastPercent <= _back * 100 && Math.Abs(SpaceMath.Delta(m.H, stern)) < Math.Abs(SpaceMath.Delta(m.H, way));
            nose = astern ? stern : way;
            if (astern && w > _back) { wx = wx * _back / w; wy = wy * _back / w; }
        }
        long ex = wx - m.VX, ey = wy - m.VY, sin = SpaceMath.Sin(m.H), cos = SpaceMath.Cos(m.H), lack = SpaceMath.Scale(ex, sin) + SpaceMath.Scale(ey, cos);

        // ---- jets: what does not lie along the keel, as far as they can brake it away
        long v0 = m.Speed, qx = ex - SpaceMath.Scale(lack, sin), qy = ey - SpaceMath.Scale(lack, cos);
        // for a way behind it, a small ship brakes with all it has, the bow jets as well: each time that it turns back it is through the stand so much sooner. rule: m7-space-battle §10.7
        if (_c.Small && wx * m.VX + wy * m.VY < 0) { qx = ex; qy = ey; }
        long backV = v0 == 0 ? 0 : -(qx * m.VX + qy * m.VY) / v0, sideV = v0 == 0 ? 0 : (qx * m.VY - qy * m.VX) / v0;
        if (B.Jets) { if (B.JetTicks >= _p.MinBurnTicks && backV * 100 < _top * OffPercent) Pilot.Dark(ref B.Jets, ref B.JetTicks); }
        else if (backV * 100 > _top * OnPercent && B.JetTicks >= _p.MinDarkTicks) Pilot.Light(ref B.Jets, ref B.JetTicks);
        if (B.Jets && v0 > 0) thrust = Pilot.Lean(_c, _p, m, v0, Math.Max(0, backV) / JetTime, sideV / JetTime);

        // ---- main engines ahead, bow jets astern
        bool back = lack < 0, wrong = B.Main && B.Back != back;
        if (B.Main) { if (B.MainTicks >= _p.MinBurnTicks && (wrong || Math.Abs(lack) * 100 < _top * OffPercent)) Pilot.Dark(ref B.Main, ref B.MainTicks); }
        else if (Math.Abs(lack) * 100 > _top * OnPercent && B.MainTicks >= _p.MinDarkTicks) { Pilot.Light(ref B.Main, ref B.MainTicks); B.Back = back; wrong = false; }
        if (!B.Main) return;
        long full = B.Back ? _c.Push : _push, push = wrong ? full / 10 : Math.Clamp(Math.Abs(lack) / 5, full / 10, full);
        thrust = thrust with { Main = B.Back ? -push : push };
    }

    /// <summary>
    /// In reach of guns whose shells fly to where it would be, it does not fly straight at them: so many degrees beside the line, first to the side to which it flies already, and to the other
    /// side whenever it comes too far beside its place. rule: m7-space-battle §10.10 (order 165)
    /// </summary>
    private void Slants(in Motion m, in Motion t, long ux, long uy, int here, int off, ref long wx, ref long wy)
    {
        if (-(t.VX * ux + t.VY * uy) / 1000 * 100 >= _top * SlantRunsPercent) return;
        long inward = (long)here + SpaceMath.HalfTurn; int slant = _p.SlantDegrees * SpaceMath.Degree;
        if (Math.Abs(SpaceMath.Delta(SpaceMath.Wrap(inward), SpaceMath.Direction(wx, wy))) >= slant) return; // it does already
        long over = ((m.VX - t.VX) * uy - (m.VY - t.VY) * ux) / 1000; // plus = clockwise
        if (_slant == 0) _slant = Math.Abs(over) * 100 > _top * SlantOnPercent ? -Math.Sign(over) : off >= 0 ? 1 : -1;
        if (Math.Abs(off) > SlantSide * SpaceMath.Degree) _slant = Math.Sign(off);
        int way = SpaceMath.Wrap(inward + _slant * slant);
        wx = SpaceMath.Scale(_top, SpaceMath.Sin(way)); wy = SpaceMath.Scale(_top, SpaceMath.Cos(way));
    }

    /// <summary>
    /// Out of reach of the target's guns: straight to its place, or round along the rim of that reach when the straight way cuts through it; and there round and round, in step with the
    /// others that wait. rule: m7-space-battle §19.6
    /// </summary>
    private void WaitOut(in Motion m, in Motion t, long px, long py, long r, int off, int k, IReadOnlyList<Circle> near, out long wx, out long wy)
    {
        long loop = HalfLoop(_c, _c.TopSpeed), rim = _post.FarMm - loop;
        InStep(k, out long cx, out long cy, out long cvx, out long cvy);
        long gx = SpaceMath.Scale(_post.FarMm, SpaceMath.Sin(_post.Bearing)) + cx - px, gy = SpaceMath.Scale(_post.FarMm, SpaceMath.Cos(_post.Bearing)) + cy - py, g = Math.Max(1, SpaceMath.Length(gx, gy));
        // the nearest that the straight way comes to the target
        long along = -(px * (gx * 1000 / g) + py * (gy * 1000 / g)) / 1000, pass = along <= 0 ? r : along >= g ? _post.FarMm : Math.Abs(px * (gy * 1000 / g) - py * (gx * 1000 / g)) / 1000;
        if (pass >= rim || g < 2 * loop)
        {
            long v = g < 2 * loop ? Close(g) : _top;
            wx = t.VX + gx * v / g; wy = t.VY + gy * v / g;
            if (g < 2 * loop) { wx += cvx; wy += cvy; }
        }
        else
        {
            // round it, clockwise or the other way, a little outward while it is inside the rim
            if (_way == 0) _way = off > 0 ? -1 : 1;
            long ux = px * 1000 / r, uy = py * 1000 / r, across = _way * _top, close = -Close(r - rim - RimSpareMm);
            wx = t.VX + (uy * across + ux * close) / 1000; wy = t.VY + (-ux * across + uy * close) / 1000;
        }
        Escorter.Past(_c, m, near, ref wx, ref wy);
    }

    /// <summary>
    /// Round and round behind the stern without a stop: a circle that its nose can follow at that speed, from just outside the clear space of the target outward. With more
    /// than 100% it is stretched across the stern: a swing from one side to the other with a wide turn at each end. rule: m7-space-battle §10.10
    /// </summary>
    private void Loop(in Motion m, in Motion t, int middle, out long wx, out long wy)
    {
        int wide = _p.SternLoopPercent;
        long sin = SpaceMath.Sin(middle), cos = SpaceMath.Cos(middle), c = _clear + LoopSpareMm + _loop;
        long dx = m.Xmm - t.Xmm - SpaceMath.Scale(c, sin), dy = m.Ymm - t.Ymm - SpaceMath.Scale(c, cos);
        // it flies along with the target, but not with every turn of its nose: a ship that aims turns to and fro all the time
        long vx = m.VX - t.VX, vy = m.VY - t.VY;
        // across the stern, and out from the target
        long a = (SpaceMath.Scale(dx, cos) - SpaceMath.Scale(dy, sin)) * 100 / wide, b = SpaceMath.Scale(dx, sin) + SpaceMath.Scale(dy, cos), d = Math.Max(1, SpaceMath.Length(a, b));
        if (_spin == 0) _spin = (SpaceMath.Scale(vx, cos) - SpaceMath.Scale(vy, sin)) * 100 / wide * b - (SpaceMath.Scale(vx, sin) + SpaceMath.Scale(vy, cos)) * a >= 0 ? 1 : -1; // on in the way that it goes already
        long off = Math.Clamp((d - _loop) * 1000 / _loop, -1000, 1000); // plus = outside the circle: more inward
        int way = SpaceMath.Wrap(SpaceMath.Direction(a, b) + _spin * (SpaceMath.QuarterTurn + LoopLead * SpaceMath.Degree * (1000 + off) / 1000 + LoopIn * SpaceMath.Degree * off / 1000));
        long ga = SpaceMath.Sin(way) * wide / 100, gb = SpaceMath.Cos(way), g = SpaceMath.Length(ga, gb) / 1000;
        long gx = (SpaceMath.Scale(ga, cos) + SpaceMath.Scale(gb, sin)) / g, gy = (SpaceMath.Scale(gb, cos) - SpaceMath.Scale(ga, sin)) / g;
        long v = _top * LoopPercent / 100, own = t.Speed, top = Math.Max(v, Math.Min(_top, own + v / 2)); // on top of what the target itself moves
        long with = (t.VX * gx + t.VY * gy) / 1000, more = own >= top ? top / 4 : SpaceMath.Root(with * with + top * top - own * own) - with;
        wx = t.VX + gx * more / 1000; wy = t.VY + gy * more / 1000;
    }

    /// <summary>A quarter turn of the nose on a quarter of the circle: two thirds of the speed times the time.</summary>
    private static long HalfLoop(SpaceClass c, long top) => top * LoopPercent / 100 * c.QuarterTicks / 1000 * 2 / 3 * LoopTurnPercent / 100;

    /// <summary>
    /// Several of them that wait circle in step: at the same moment every one of them is at the same point of its circle, by the clock of the battle, so they never come nearer to
    /// each other than the middles of their circles are. Where on its circle it is, and how fast it flies on there. rule: m7-space-battle §19.6
    /// </summary>
    private readonly void InStep(int k, out long cx, out long cy, out long vx, out long vy)
    {
        long loop = HalfLoop(_c, _c.TopSpeed), v = _c.TopSpeed * LoopPercent / 100, round = loop * 2 * 3142 / v; // ticks: micrometres a tick, and thousandths of pi
        int at = (int)((_tick + k) % round * SpaceMath.Turn / round), along = SpaceMath.Wrap((long)at + SpaceMath.QuarterTurn);
        long mine = Math.Min(_top, v);
        loop = loop * mine / v;
        cx = SpaceMath.Scale(loop, SpaceMath.Sin(at)); cy = SpaceMath.Scale(loop, SpaceMath.Cos(at));
        vx = SpaceMath.Scale(mine, SpaceMath.Sin(along)); vy = SpaceMath.Scale(mine, SpaceMath.Cos(along));
    }

    /// <summary>So many degrees apart several of them have the middles of their circles: their clear space, and a little more; 0 = their circles do not fit there. rule: m7-space-battle §10.10</summary>
    public static int Apart(SpaceClass c, SpaceParams p)
    {
        long loop = HalfLoop(c, c.TopSpeed), far = p.ClearSpaceM * 1000L + LoopSpareMm + loop, clear = p.ClearSpaceM * 10L * ApartPercent;
        if (!Fits(c, p, loop)) return 0;
        for (int d = 1; ; d++) if (2 * SpaceMath.Scale(far, SpaceMath.Sin(d * SpaceMath.Degree / 2)) >= clear) return d;
    }

    /// <summary>
    /// Where the nth of several waits for the shield, on this side of the target: its whole circle outside the longest reach of the target's guns, and clear of the others' circles.
    /// rule: m7-space-battle §19.6
    /// </summary>
    public static Post Wait(SpaceClass c, SpaceParams p, SpaceClass target, int side, int nth)
    {
        long far = target.LongReachMm + p.WaitSpareM * 1000L + HalfLoop(c, c.TopSpeed), clear = p.ClearSpaceM * 10L * ApartPercent;
        int apart = 1;
        while (2 * SpaceMath.Scale(far, SpaceMath.Sin(apart * SpaceMath.Degree / 2)) < clear) apart++;
        return new(SpaceMath.Wrap(side + (nth % 2 == 1 ? 1L : -1L) * ((nth + 1) / 2) * apart * SpaceMath.Degree), far, PostKind.Waiting) { Loops = true };
    }

    /// <summary>The same place for a ship that goes round to the stern of its target and does not wait there: with less room round the target on a small field. rule: m7-space-battle §23.3</summary>
    public static Post Round(SpaceClass c, SpaceParams p, SpaceClass target, int stern, int nth, long most) => Wait(c, p, target, stern, nth) is var post && post.FarMm > most ? post with { FarMm = most } : post;

    /// <summary>A circle behind a stern is not too wide for the reach of its guns. rule: m7-space-battle §10.10</summary>
    private static bool Fits(SpaceClass c, SpaceParams p, long loop) => p.SternLoopPercent > 0 && p.ClearSpaceM * 1000L + LoopSpareMm + 2 * loop <= c.LongReachMm * LoopReachPercent / 100;
    private readonly bool Loops => _post.Loops && Fits(_c, _p, _loop);

    /// <summary>The place of a guard: near its friend, so that it keeps up with the stern when that one turns. rule: m7-space-battle §8 (Escort)</summary>
    public static Post Guard(SpaceClass c, int engineHits, SpaceClass friend, SpaceParams p) => new(0,
        Math.Clamp(Flight.TopSpeed(c, engineHits) * KeepUpPercent / 100 * RadianInverse / friend.SwingRate, p.ClearMm(c, friend) + GuardSpareMm, Math.Max(p.ClearMm(c, friend) + GuardSpareMm, p.EscortM * 1000L)), PostKind.Guard) { Alone = true };

    /// <summary>
    /// Clockwise or the other way round an enemy to its stern, for the whole flight: on in the way that it goes already, else the shorter one. The enemy keeps its bow on it
    /// either way, so what it turns now says nothing about where its stern will be.
    /// </summary>
    private readonly int WayRound(in Motion m, in Motion t, long ux, long uy, int off)
    {
        long over = ((m.VX - t.VX) * uy - (m.VY - t.VY) * ux) / 1000; // plus = clockwise
        return Math.Abs(over) * 100 > _top * OnItsWayPercent ? Math.Sign(over) : off > 0 ? -1 : 1;
    }

    /// <summary>The first spot at which it can be as soon as its place is there; when its place is faster, where that will be after a while.</summary>
    private readonly (long X, long Y) Meets(in Motion m, Mover target, Mover? threat, int k)
    {
        (long X, long Y) place;
        int n = 0;
        do place = _post.At(target, threat, k + (n += MeetStep));
        while (n < MeetTicks && SpaceMath.Length(place.X - m.Xmm, place.Y - m.Ymm) * 1000 > _top * n);
        return place;
    }

    /// <summary>So fast toward a place that the brakes can take it back in time.</summary>
    private readonly long Stops(long mm) => SpaceMath.Root(2 * _c.Push * BrakePercent / 100 * mm * 1000);
    /// <summary>The same, and gently for the last of it: a harder hand would be too far over each time, and the ship would stop and go.</summary>
    private readonly long Close(long mm) => Math.Sign(mm) * Math.Min(Math.Min(_top / 2, Math.Abs(mm) * 1000 / EaseTicks), Stops(Math.Abs(mm)));
}
