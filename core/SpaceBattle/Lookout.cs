namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Watches a trial: it may never come where the ship could no longer stop clear of a rock, a standing ship or the edge, nor cut the space of a moving
/// ship, now or if both braked. rule: m7-space-battle §6.3, §7.5
/// </summary>
internal struct Lookout
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int JointEvery = 3;       // ticks between two looks at "what if both brake now", and between two places in such a look
    private const int ComesTicks = 100;     // so far ahead it sees a friend come that it keeps the clear space to of its own choice
    private const int LookSpareMm = 2000;   // two ships that pass come at most this much nearer between two such places

    private readonly SpaceClass _c;
    private readonly List<Circle> _rooms;
    private readonly List<Mover> _movers = new();
    private readonly int[] _next; // the tick of the next look at each room, each ship and the edge
    private int _due;             // and at the first of the rooms
    private readonly long _field;
    private readonly long[] _apart; // from the middle of each ship, at least
    private readonly long[] _keep; // the spare room there is now, ship by ship
    private readonly (int Tick, Motion M)[]? _brakes; // an enemy that would come into its space brakes instead, as the safe stop has it: where it is by which tick; -1 = it flies on. rule: m7-space-battle §7.5 (order 174)
    private readonly int[]? _fine; // the last tick at which there was room without that

    // rule: m7-space-battle §6.1 (order 184): two big friends may pass over one another; they do not fly inside one another
    private const int OutTicks = 150;                   // so soon two get out of one another that lie so already
    /// <summary>One that steps aside has so long for it: from deep inside a long friend it takes that. rule: m7-space-battle §6.1 (order 184)</summary>
    public const int StepAsideTicks = 300;
    private readonly bool _stepsAside, _once;           // this flight steps aside; the time to come apart runs from when they began to lie over one another, not from every new flight
    private int _liesAt, _outAt;                        // the last tick at which it lay over a friend, and at which it came out
    /// <summary>So soon it is out from over its friends on this flight; <see cref="int.MaxValue"/> = it lies over one of them to the end.</summary>
    public int Apart => _liesAt > _outAt ? int.MaxValue : _outAt;
    private readonly int _insideTicks;                  // for so long their hulls may lie over one another in one go
    private const int InsideEvery = 3;                  // ticks between two looks
    private readonly List<(Mover M, long Far)>? _friends;
    private readonly int[]? _over, _nextFriend, _most;     // the tick since which the hulls lie over one another, 0 = they do not; the tick of the next look; for how long they may
    /// <summary>The big friend it lay over for too long, and where that one was then.</summary>
    public (Mover Friend, Motion At)? Inside { get; private set; }

    /// <summary>The place of the ship it met.</summary>
    public (long X, long Y)? Met { get; private set; }

    public Lookout(SpaceClass c, List<Circle> rooms, IReadOnlyList<Mover> movers, in Motion from, long field, SpaceParams p, long spare = Planner.KeepOffMm, bool theyBrake = false, IReadOnlyList<Mover>? friends = null, bool stepsAside = false)
    {
        _c = c; _rooms = rooms; _field = field;
        foreach (var o in movers) if (!(o.Standing && o.Settled)) _movers.Add(o);
        if (friends is { Count: > 0 })
        {
            _friends = friends.Select(o => (o, (SpaceMath.Length(c.LengthMm, c.WidthMm) + SpaceMath.Length(o.Class.LengthMm, o.Class.WidthMm)) / 2)).ToList();
            _over = new int[_friends.Count]; _nextFriend = new int[_friends.Count]; _most = new int[_friends.Count]; _insideTicks = p.InsideTicks; _stepsAside = stepsAside; _once = p.StepAsidePercent > 0;
        }
        _next = new int[rooms.Count + _movers.Count + 1];
        var end = from;
        while (end.VX != 0 || end.VY != 0) Flight.Move(ref end, Flight.Brake(c, end), c.TopSpeed);
        _keep = new long[_movers.Count]; _apart = new long[_movers.Count];
        if (theyBrake) { _brakes = new (int, Motion)[_movers.Count]; _fine = new int[_movers.Count]; Array.Fill(_brakes, (-1, default)); }
        for (int j = 0; j < _keep.Length; j++)
        {
            var now = _movers[j].At(0); var rest = _movers[j].Rest;
            long d = Math.Min(SpaceMath.Length(now.Xmm - from.Xmm, now.Ymm - from.Ymm), SpaceMath.Length(rest.Xmm - end.Xmm, rest.Ymm - end.Ymm));
            if (_movers[j].Hunts > 0) d = Math.Min(d, Comes(c, from, _movers[j]));
            _apart[j] = p.PassMm(c, _movers[j].Class);
            _keep[j] = Math.Clamp(d - _apart[j], 0, _movers[j].Hunts > 0 ? Math.Max(spare, p.ClearMm(c, _movers[j].Class) * _movers[j].Hunts / 100 - _apart[j]) : spare);
        }
    }

    /// <summary>
    /// So near a friend after the same enemy comes by itself while this ship only brakes. The room between two such friends is a choice and no wall: what the other one takes of it anyway
    /// shuts no way. Else a ship that lies still would find none at all, not even straight away from him, until he is past. rule: m7-space-battle §6.1, §10.7
    /// </summary>
    private static long Comes(SpaceClass c, in Motion from, Mover friend)
    {
        long near = long.MaxValue;
        var m = from;
        for (int k = 0; k <= ComesTicks; k++)
        {
            if (k % JointEvery == 0 && friend.At(k) is var f) near = Math.Min(near, SpaceMath.Length(f.Xmm - m.Xmm, f.Ymm - m.Ymm));
            if (m.Speed > 0) Flight.Move(ref m, Flight.Brake(c, m), c.TopSpeed);
        }
        return near;
    }

    public bool Safe(in Motion m, int tick)
    {
        long v = m.Speed, slide = Flight.Slide(_c, v), x = m.Xmm, y = m.Ymm;
        long ex = v == 0 ? x : x + m.VX * slide / v, ey = v == 0 ? y : y + m.VY * slide / v;
        // the place where it would stop moves at most four times as fast as the ship flies: a wide berth is looked at less often
        long rate = 4 * Math.Max(v, _c.TopSpeed / 4) / 1000 + 1;
        int e = _next.Length - 1;
        if (tick >= _next[e])
        {
            long room = _field - SpaceMath.Length(ex, ey);
            if (room < 0 || SpaceMath.Length(x, y) > _field) return false;
            _next[e] = tick + (int)(room / rate);
        }
        if (tick >= _due)
        {
            _due = int.MaxValue;
            var rooms = Routes.Span(_rooms);
            long len = SpaceMath.Length(ex - x, ey - y);
            for (int i = 0; i < rooms.Length; i++)
            {
                if (tick >= _next[i])
                {
                    long room = Routes.Near(x, y, ex - x, ey - y, len, rooms[i].X, rooms[i].Y) - rooms[i].R;
                    if (room < 0) return false;
                    _next[i] = tick + 1 + (int)(room / rate);
                }
                _due = Math.Min(_due, _next[i]);
            }
        }
        for (int j = 0; j < _movers.Count; j++)
        {
            int n = _rooms.Count + j;
            if (tick < _next[n]) continue;
            var o = _brakes?[j].Tick >= 0 ? Braking(j, tick) : _movers[j].At(tick);
            long d = SpaceMath.Length(x - o.Xmm, y - o.Ymm);
            if (_brakes != null && _brakes[j].Tick < 0 && _movers[j].Class.Side != _c.Side && _movers[j] is { Drifts: false, Class.Small: true })
            {
                if (d < _apart[j] + _keep[j] || !StayApart(m, _c.Push, o, _movers[j].Class.Push, _apart[j] + Math.Min(_keep[j], LookSpareMm)))
                {
                    // no room any more: from the last tick on at which there was, the safe stop makes the other one brake
                    int from = Math.Max(_fine![j], tick - JointEvery);
                    _brakes[j] = (from, _movers[j].At(from)); _keep[j] = 0;
                    o = Braking(j, tick); d = SpaceMath.Length(x - o.Xmm, y - o.Ymm);
                }
                else _fine![j] = tick;
            }
            if (d < _apart[j] + _keep[j]) { Met = (o.Xmm, o.Ymm); return false; }
            long clear = d - _apart[j] - slide - Flight.Slide(_movers[j].Class, o.Speed);
            if (clear > Planner.KeepOffMm) { _next[n] = tick + (int)(clear / (4 * (_c.TopSpeed + _movers[j].Class.TopSpeed) / 1000 + 1)); continue; } // both at their top speed
            if (!StayApart(m, _c.Push, o, _movers[j].Class.Push, _apart[j] + Math.Min(_keep[j], LookSpareMm))) { Met = (o.Xmm, o.Ymm); return false; }
            _next[n] = tick + (_brakes != null ? 1 : JointEvery);
        }
        return _friends == null || !TooLongInside(m, tick);
    }

    /// <summary>Its hull lies over that of a big friend for too long in one go.</summary>
    private bool TooLongInside(in Motion m, int tick)
    {
        for (int j = 0; j < _friends!.Count; j++)
        {
            if (tick < _nextFriend![j]) continue;
            var (o, far) = _friends[j];
            var at = o.At(tick);
            long dx = m.Xmm - at.Xmm, dy = m.Ymm - at.Ymm, d = SpaceMath.Length(dx, dy);
            _nextFriend[j] = tick + Math.Max(InsideEvery, (int)((d - far) * 1000 / (_c.TopSpeed + o.Class.TopSpeed)));
            if (d >= far || new Hulls(_c, m.H, o.Class, at.H).Air(dx, dy) >= 0) { if (_over![j] > 0) _outAt = tick; _over[j] = 0; continue; }
            _liesAt = tick;
            if (_over![j] == 0) { _over[j] = tick; _most![j] = Math.Max(MostInside(_c, m, o.Class, at, _insideTicks), o.Over > 0 && tick <= InsideEvery ? ComesApartIn(o) : 0); }
            if (tick - _over[j] <= _most![j]) continue;
            Met = (at.Xmm, at.Ymm); Inside = (o, at);
            return true;
        }
        return false;
    }

    /// <summary>
    /// So long it may still lie over a friend over which it lies already. Whoever goes first has the whole time in every flight: the other one makes way. rule: m7-space-battle §6.1 (order 184)
    /// </summary>
    private int ComesApartIn(Mover o) => !_once || !o.First ? OutTicks : _stepsAside ? StepAsideTicks : Math.Max(_insideTicks, OutTicks - o.Over);

    /// <summary>
    /// For so many ticks the hulls of two big friends may lie over one another in one go: whoever crosses over the other one, more across it than along it and fast, as long as that takes, for passing over
    /// is allowed; whoever flies along it the least, for that is travelling inside it. rule: m7-space-battle §6.1 (order 184)
    /// </summary>
    public static int MostInside(SpaceClass c, in Motion m, SpaceClass o, in Motion at, int least)
    {
        long vx = m.VX - at.VX, vy = m.VY - at.VY, v = SpaceMath.Length(vx, vy);
        if (v * 100 < c.TopSpeed * (long)CrossSpeedPercent) return least;
        int way = SpaceMath.Direction(vx, vy), off = SpaceMath.Wrap((long)way - at.H);
        if (Math.Abs(SpaceMath.Cos(off)) > Math.Abs(SpaceMath.Sin(off))) return least;
        return Math.Max(least, (int)((Extent(c, SpaceMath.Wrap((long)way - m.H)) + Extent(o, off)) * 1000 * CrossPercent / 100 / v));
    }

    private const int CrossSpeedPercent = 75; // of its top speed, against the friend: slower than that is no crossing
    private const int CrossPercent = 110;     // a little more than straight across
    private static long Extent(SpaceClass c, int off) => SpaceMath.Scale(c.LengthMm, Math.Abs(SpaceMath.Cos(off))) + SpaceMath.Scale(c.WidthMm, Math.Abs(SpaceMath.Sin(off)));

    /// <summary>Where an enemy is that brakes, looked at tick by tick.</summary>
    private readonly Motion Braking(int j, int tick)
    {
        var (from, m) = _brakes![j];
        for (; from < tick && (m.VX != 0 || m.VY != 0); from++) Flight.Move(ref m, Flight.Brake(_movers[j].Class, m), _movers[j].Class.TopSpeed);
        _brakes[j] = (tick, m);
        return m;
    }

    /// <summary>The same question as <see cref="Together"/> for a trial flight: places worked out in one go, every third tick.</summary>
    private static bool StayApart(in Motion a, long pushA, in Motion b, long pushB, long apart)
    {
        long va = a.Speed, vb = b.Speed, stopA = va / pushA, stopB = vb / pushB, last = Math.Max(stopA, stopB);
        long ax = va == 0 ? 0 : a.VX * pushA / va, ay = va == 0 ? 0 : a.VY * pushA / va, bx = vb == 0 ? 0 : b.VX * pushB / vb, by = vb == 0 ? 0 : b.VY * pushB / vb;
        long x = a.X - b.X, y = a.Y - b.Y, least = apart * apart;
        for (long k = 0; ; k = Math.Min(k + JointEvery, last))
        {
            long ka = Math.Min(k, stopA), kb = Math.Min(k, stopB), sa = ka * (ka + 1) / 2, sb = kb * (kb + 1) / 2;
            long dx = (x + ka * a.VX - sa * ax - kb * b.VX + sb * bx) / 1000, dy = (y + ka * a.VY - sa * ay - kb * b.VY + sb * by) / 1000;
            if (dx * dx + dy * dy < least) return false;
            if (k == last) return true;
        }
    }

    /// <summary>If both brake straight back from now on, do they stay apart? rule: m7-space-battle §6.3</summary>
    public static bool Together(SpaceClass ca, Motion a, SpaceClass cb, Motion b, long apart)
    {
        while (true)
        {
            if (SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm) < apart) return false;
            bool ma = a.VX != 0 || a.VY != 0, mb = b.VX != 0 || b.VY != 0;
            if (!ma && !mb) return true;
            if (ma) Flight.Move(ref a, Flight.Brake(ca, a), ca.TopSpeed);
            if (mb) Flight.Move(ref b, Flight.Brake(cb, b), cb.TopSpeed);
        }
    }
}
