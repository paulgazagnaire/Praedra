namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Watches a trial: it may never come where the ship could no longer stop clear of a rock, a standing ship or the edge, nor cut the space of a moving
/// ship, now or if both braked. rule: m7-space-battle §6.3, §7.5
/// </summary>
internal struct Lookout
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int JointEvery = 3;       // ticks between two looks at "what if both brake now", and between two places in such a look
    private const int LookSpareMm = 2000;   // two ships that pass come at most this much nearer between two such places
    private const int BesideMm = 20_000;    // with less room to spare than this it lies right beside a big enemy and could hardly turn

    private readonly SpaceClass _c;
    private readonly List<Circle> _rooms;
    private readonly List<Mover> _movers = new();
    private readonly int[] _next; // the tick of the next look at each room, each ship and the edge
    private int _due;             // and at the first of the rooms
    private readonly long _field;
    private readonly SpaceParams _p;
    private readonly long[] _apart; // from the middle of each ship: nearer than this it looks closely
    private readonly long[] _keep; // the spare room there is now, ship by ship; less than 0: so much less than the rules ask for, because one of the two turned
    private readonly long[] _least, _off; // the one it attacks: never nearer than this, and the spare room there is now
    private readonly long[] _last; // a big enemy right beside it: so much air between the hulls is enough to get away from it,
    private readonly long[] _here; // while the middles stay so far apart

    /// <summary>The place of the ship it met.</summary>
    public (long X, long Y)? Met { get; private set; }

    public Lookout(SpaceClass c, List<Circle> rooms, IReadOnlyList<Mover> movers, in Motion from, long field, SpaceParams p, long spare = Planner.KeepOffMm)
    {
        _c = c; _rooms = rooms; _field = field; _p = p;
        foreach (var o in movers) if (!(o.Standing && o.Settled) || p.ByHull(c, o.Class)) _movers.Add(o);
        _next = new int[rooms.Count + _movers.Count + 1];
        var end = from;
        while (end.VX != 0 || end.VY != 0 || end.W != 0) { Flight.Move(ref end, Flight.Brake(c, end), c.TopSpeed); Flight.StopSwing(c, ref end); }
        _keep = new long[_movers.Count]; _apart = new long[_movers.Count]; _least = new long[_movers.Count]; _off = new long[_movers.Count]; _last = new long[_movers.Count]; _here = new long[_movers.Count]; Array.Fill(_last, long.MaxValue);
        for (int j = 0; j < _keep.Length; j++)
        {
            var now = _movers[j].At(0); var rest = _movers[j].Rest;
            long d = Math.Min(SpaceMath.Length(now.Xmm - from.Xmm, now.Ymm - from.Ymm), SpaceMath.Length(rest.Xmm - end.Xmm, rest.Ymm - end.Ymm));
            _apart[j] = p.PassMm(c, _movers[j].Class);
            if (!p.ByHull(c, _movers[j].Class))
            {
                _keep[j] = Math.Clamp(d - _apart[j], 0, _movers[j].Hunts > 0 ? Math.Max(spare, p.ClearMm(c, _movers[j].Class) * _movers[j].Hunts / 100 - _apart[j]) : spare);
                continue;
            }
            long air = Math.Min(LeastAir(c, from, _movers[j].Class, now, _apart[j] + p.HullGapM * 1000L + spare, out long box), Berth.Air(c, end.H, _movers[j].Class, rest.H, end.Xmm - rest.Xmm, end.Ymm - rest.Ymm));
            _keep[j] = Math.Min(spare, air - p.HullGapM * 1000L);
            if (_keep[j] < BesideMm) (_keep[j], _last[j], _here[j]) = (0, Math.Min(Berth.LastMm, box), d - LookSpareMm);
            if (!_movers[j].Target) continue;
            _least[j] = Math.Min(p.ClearMm(c, _movers[j].Class), d);
            _off[j] = Math.Min(d - _least[j], spare);
            _apart[j] = Math.Max(_apart[j], _least[j]);
        }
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
            var o = _movers[j].At(tick);
            long d = SpaceMath.Length(x - o.Xmm, y - o.Ymm);
            if (d < _apart[j] + 2 * Math.Abs(_keep[j]) + _off[j] && new Berth(_p, _c, _movers[j].Class, _keep[j], _least[j] + _off[j], _last[j], _here[j]).TooNear(m, o)) { Met = (o.Xmm, o.Ymm); return false; }
            long clear = d - _apart[j] - slide - Flight.Slide(_movers[j].Class, o.Speed);
            if (clear > Planner.KeepOffMm) { _next[n] = tick + (int)(clear / (4 * (_c.TopSpeed + _movers[j].Class.TopSpeed) / 1000 + 1)); continue; } // both at their top speed
            if (!StayApart(_c, m, _movers[j].Class, o, new Berth(_p, _c, _movers[j].Class, Math.Min(_keep[j], LookSpareMm), _least[j] + Math.Min(_off[j], LookSpareMm), _last[j], _here[j]))) { Met = (o.Xmm, o.Ymm); return false; }
            _next[n] = tick + JointEvery;
        }
        return true;
    }

    /// <summary>The same question as <see cref="Together"/> for a trial flight: places worked out in one go, every third tick.</summary>
    private static bool StayApart(SpaceClass ca, in Motion a, SpaceClass cb, in Motion b, in Berth berth)
    {
        long pushA = ca.Push, pushB = cb.Push, va = a.Speed, vb = b.Speed, stopA = va / pushA, stopB = vb / pushB, last = Math.Max(stopA, stopB);
        long ax = va == 0 ? 0 : a.VX * pushA / va, ay = va == 0 ? 0 : a.VY * pushA / va, bx = vb == 0 ? 0 : b.VX * pushB / vb, by = vb == 0 ? 0 : b.VY * pushB / vb;
        long x = a.X - b.X, y = a.Y - b.Y;
        if (berth.ByHull) last = Math.Max(last, Math.Max(Math.Abs(a.W) / ca.SwingGain, Math.Abs(b.W) / cb.SwingGain));
        for (long k = 0; ; k = Math.Min(k + JointEvery, last))
        {
            long ka = Math.Min(k, stopA), kb = Math.Min(k, stopB), sa = ka * (ka + 1) / 2, sb = kb * (kb + 1) / 2;
            long dx = (x + ka * a.VX - sa * ax - kb * b.VX + sb * bx) / 1000, dy = (y + ka * a.VY - sa * ay - kb * b.VY + sb * by) / 1000;
            if (berth.TooNear(dx, dy, berth.ByHull ? Swung(ca, a, k) : a.H, berth.ByHull ? Swung(cb, b, k) : b.H)) return false;
            if (k == last) return true;
        }
    }

    /// <summary>Where the nose points k ticks from now when the swing ends as fast as it can: what <see cref="Flight.StopSwing"/> does, in one go.</summary>
    private static int Swung(SpaceClass c, in Motion m, long k)
    {
        long w = Math.Abs(m.W), n = Math.Min(k, w / c.SwingGain), by = n * w - c.SwingGain * n * (n + 1) / 2;
        return SpaceMath.Wrap(m.H + (m.W < 0 ? -by : by));
    }

    /// <summary>The least air there will be between these two hulls when both brake and end their swing from now on, in their circles and as boxes; far apart: more than enough.</summary>
    private static long LeastAir(SpaceClass ca, Motion a, SpaceClass cb, Motion b, long far, out long box)
    {
        box = far;
        for (long least = far; ;)
        {
            if (SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm) < far)
            {
                least = Math.Min(least, Berth.Air(ca, a.H, cb, b.H, a.Xmm - b.Xmm, a.Ymm - b.Ymm));
                box = Math.Min(box, new Hulls(ca, a.H, cb, b.H).Air(a.Xmm - b.Xmm, a.Ymm - b.Ymm));
            }
            if (Still(a) && Still(b)) return least;
            Flight.Move(ref a, Flight.Brake(ca, a), ca.TopSpeed); Flight.StopSwing(ca, ref a);
            Flight.Move(ref b, Flight.Brake(cb, b), cb.TopSpeed); Flight.StopSwing(cb, ref b);
        }
    }

    private static bool Still(in Motion m) => m.VX == 0 && m.VY == 0 && m.W == 0;

    /// <summary>If both brake straight back from now on, do they stay apart? Two big enemies also end their swing: a hull has length, and a nose does not stop at once. rule: m7-space-battle §6.1, §6.3</summary>
    public static bool Together(SpaceClass ca, Motion a, SpaceClass cb, Motion b, in Berth berth)
    {
        while (true)
        {
            if (berth.TooNear(a, b)) return false;
            bool ma = a.VX != 0 || a.VY != 0, mb = b.VX != 0 || b.VY != 0;
            if (!ma && !mb && (!berth.ByHull || a.W == 0 && b.W == 0)) return true;
            if (ma) Flight.Move(ref a, Flight.Brake(ca, a), ca.TopSpeed);
            if (mb) Flight.Move(ref b, Flight.Brake(cb, b), cb.TopSpeed);
            if (!berth.ByHull) continue;
            Flight.StopSwing(ca, ref a); Flight.StopSwing(cb, ref b);
        }
    }
}
