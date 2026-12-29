namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The two attack flights: a bow-on ship slides in with its nose on the target and backs off when it comes too near; a side-on ship goes round
/// it with its flank out (<see cref="Planner.Round"/>). rule: m7-space-battle §10.3
/// </summary>
internal sealed class AttackFlights
{
    private const int RockSteps = 20;          // looked at so many ticks apart, whether the target would be inside a rock
    private const int PointsRound = 24, PointsFlown = 4; // of the points round the target, the nearest are flown ahead. rule: m7-space-battle §10.3
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const long NearMm = 300_000;                   // the flight round the target is laid out from this much further off than it needs

    private const int MostAhead = 100_000;                 // ticks; more than any flight takes
    private const int SternPercent = 75;                   // behind a target: at this share of its longest reach,
    private const int SternSpread = 33;                    // several of them so many degrees apart: their clear space, and a little more,
    private const long SternSpareMm = 300_000;             // and so much further off than the clear space at least
    private const int ChaseTicks = 400, ChaseStep = 10;   // a chase looks so far ahead for the spot where it meets its target. rule: m7-space-battle §10.7
    private const int EscortAhead = 1800, AheadStep = 30;  // an escort looks so far ahead for the time it can be at its place. rule: m7-space-battle §8 (Escort)

    private readonly Planner _planner;
    private readonly SpaceScene _scene;
    private readonly SpaceParams _p;

    public AttackFlights(Planner planner, SpaceScene scene, SpaceParams p) { _planner = planner; _scene = scene; _p = p; }

    /// <summary>Near enough to lay out the flight round the target: before that the target moves too much for it. rule: m7-space-battle §10.3</summary>
    public bool Near(SpaceClass c, long d) => d < c.LongReachMm + 2 * Flight.Slide(c, c.TopSpeed) + NearMm;

    public long HoldMm(SpaceClass c) => c.GoodRangeMm * _p.HoldPercent / 100;
    public long BackOffMm(SpaceClass c) => c.BackOff100(_p) / 100;
    public long PassMm(SpaceClass c) => c.GoodRangeMm * _p.PassPercent / 100;

    /// <summary>Where the target is likely to be once this ship has flown <paramref name="far"/> millimetres less than their distance: straight on, but not into a rock.</summary>
    private Motion Expected(in PlanRequest q, Mover target, long far)
    {
        var t = target.At(0);
        long d = Math.Max(0, SpaceMath.Length(t.Xmm - q.From.Xmm, t.Ymm - q.From.Ymm) - far);
        return UpToRock(target, (int)Math.Min(MostAhead, d * 1000 / q.Class.TopSpeed));
    }

    private Motion UpToRock(Mover target, int until)
    {
        for (int k = 0; k < until; k += RockSteps)
            if (target.At(k + RockSteps) is var m && _scene.InTheWay(target.Class).Any(r => SpaceMath.Length(m.Xmm - r.X, m.Ymm - r.Y) < r.R)) return target.At(k);
        return target.At(until);
    }

    /// <summary>When a ship that flies straight at full speed is first so near to the target, as that one flies now; null: not within forty seconds. rule: m7-space-battle §10.7</summary>
    public static int? Meets(in Motion m, long top, Mover target, long nearMm)
    {
        for (int k = 0; k <= ChaseTicks; k += ChaseStep)
            if (target.At(k) is var t && (SpaceMath.Length(t.Xmm - m.Xmm, t.Ymm - m.Ymm) - nearMm) * 1000 <= top * k) return k;
        return null;
    }

    /// <summary>The attack's next flight. rule: m7-space-battle §10.3</summary>
    public Search Begin(PlanRequest q, int target, int side, int flow, PlanReason why, bool onlyClear = false)
    {
        var t = q.To(target);
        var s = new Search { Q = q, Rooms = _planner.Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = why, Target = t, OnlyClear = onlyClear };
        s.Attack.PassSide = side; s.Attack.Flow = flow;
        s.Work = _planner.NotInside(s, () => GetsAway(s, _planner.RoundTheGas(s, () => Ways(s)))).GetEnumerator();
        return s;
    }

    /// <summary>An escort's next flight: beside the friend, and when that is blocked to its place, round whatever is in the way. rule: m7-space-battle §8 (Escort)</summary>
    public Search Escort(PlanRequest q, SpaceOrder order, Post post, PlanReason why)
    {
        var s = new Search { Q = q, Rooms = _planner.Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = why, Target = q.Movers.First(m => m.Id == order.Target) };
        s.Attack.Threat = q.Threat;
        s.Attack.Post = post;
        s.Work = _planner.NotInside(s, () => GetsAway(s, Beside(s))).GetEnumerator();
        return s;
    }

    /// <summary>
    /// A small ship that is being struck and finds nothing but to lie still flies a lively flight instead, whatever it was looking for: a place to fire from, a way to its target or the place beside its friend.
    /// Not a guard, which would lose its place at the stern. rule: m7-space-battle §10.7
    /// </summary>
    private IEnumerable<bool> GetsAway(Search s, IEnumerable<bool> ways)
    {
        foreach (var w in ways) yield return w;
        if (s.OnlyClear || !s.Q.UnderFire || !_planner.NeverStands(s.Q.Class) || s.Attack.Post.Kind is PostKind.Guard or PostKind.Astern or PostKind.Waiting) yield break;
        if (s.Best == null ? s.Kept && !s.Q.Stands : !_planner.StandsUnderFire(s.Q, s.Best.Plan.Frames)) yield break;
        foreach (var w in _planner.Nimble(s)) yield return w;
        s.TheyBrake = false;
    }

    private IEnumerable<bool> Beside(Search s)
    {
        if (s.Attack.Post.Kind == PostKind.Waiting && FarRound(s) is { } shun)
        {
            var (rooms, since) = (s.Rooms, s.Q.Tick);
            s.Rooms = new List<Circle>(rooms) { shun }; s.StaysOutMm = shun.R - ShunSpareMm;
            foreach (var w in _planner.To(s, new[] { new[] { WhenItGetsThere(s) } })) yield return w;
            if (s.Q.Tick == since) s.Rooms = rooms; // a later tick has laid out its own already
            s.StaysOutMm = 0;
            if (s.Best != null) yield break;
        }
        if (Escorter.Lies(s.Q.Class, _p, s.Attack.Threat, s.Target!) && s.Attack.Post.At(s.Target!, null, 0) is var rest && !Escorter.IsThere(s.Q.From, rest))
        {
            // its friend is at rest and nobody is in sight: it flies there as a move does, once, and lies there with its bow the way the friend looks. rule: m7-space-battle §8 (Escort), §10.6
            var asked = s.Q;
            s.Q = Planner.AsMove(asked) with { Facing = s.Target!.At(0).H };
            foreach (var w in _planner.To(s, new[] { new[] { rest } })) yield return w;
            if (s.Q.Tick == asked.Tick) s.Q = asked; // it may have looked for many ticks: the old request would lay out its next flight from where it was then. rule: m7-space-battle §17.2
            if (s.Best != null) yield break;
        }
        foreach (var w in _planner.Escort(s)) yield return w;
        if (s.Best == null && s.Kept && s.Q.Stands && s.Attack.Post.Kind is PostKind.Astern or PostKind.Waiting) s.Kept = false; // under fire a slow way is not kept for being nearly as good. rule: m7-space-battle §10.7
        if (s.Best == null && s.Kept) yield break; // there is one, but not worth a turn-about: no worse one instead. rule: m7-space-battle §10.12
        if (s.Attack.Post.Kind is PostKind.Astern or PostKind.Waiting && !s.OnlyClear && (s.Best == null ? s.Q.UnderFire && _planner.NeverStands(s.Q.Class) : _planner.StandsUnderFire(s.Q, s.Best.Plan.Frames)))
        {
            // nothing at its place but to lie still in the fire: a lively flight, until there is room again. rule: m7-space-battle §10.7 (order 174)
            foreach (var w in _planner.Nimble(s)) yield return w;
            s.TheyBrake = false;
        }
        if (s.Best is { } b && (s.Attack.Fights || b.Plan.Frames.Length >= Planner.EscortTicks(s.Attack))) yield break;
        // a rock or a ship cuts it short: it is flown until a whole way round turns up. In a fight it does not come to rest for that
        if (s.Best != null) s.Best = s.Best with { Cost = Planner.LongestFlight };
        foreach (var w in _planner.To(s, new[] { new[] { WhenItGetsThere(s) } })) yield return w;
    }

    /// <summary>
    /// One that waits for a shield is far from its place on the other side: it lays out its whole way there, round the reach of its target, and does not feel its way from rock to rock.
    /// The circle that it goes round; null when it is near enough. rule: m7-space-battle §10.12, §19.6
    /// </summary>
    private Circle? FarRound(Search s)
    {
        var (m, t, place) = (s.Q.From, s.Target!.At(0), s.Attack.Post.At(s.Target, s.Attack.Threat, 0));
        if (SpaceMath.Length(m.Xmm - place.X, m.Ymm - place.Y) <= FarOffMm || SpaceMath.Length(m.Xmm - t.Xmm, m.Ymm - t.Ymm) <= s.Target.Class.LongReachMm) return null; // inside that reach it gets out first
        var goal = WhenItGetsThere(s, out int k);
        t = s.Target.At(k / 2);
        long off = Math.Min(SpaceMath.Length(m.Xmm - t.Xmm, m.Ymm - t.Ymm), SpaceMath.Length(goal.X - t.Xmm, goal.Y - t.Ymm)) - ShunSpareMm;
        return new Circle(t.Xmm, t.Ymm, Math.Clamp(s.Target.Class.LongReachMm + _p.WaitSpareM * 1000L, 0, Math.Max(0, off)));
    }

    private const long FarOffMm = 2_000_000, ShunSpareMm = 100_000;

    /// <summary>Where its place will be when the escort gets there: the first time that it can be there and the friend does not run over that spot afterwards.</summary>
    private (long X, long Y) WhenItGetsThere(Search s) => WhenItGetsThere(s, out _);
    private (long X, long Y) WhenItGetsThere(Search s, out int k)
    {
        var (m, friend, top) = (s.Q.From, s.Target!, Flight.TopSpeed(s.Q.Class, s.Q.EngineHits));
        (long X, long Y) place;
        k = 0;
        do place = s.Attack.Post.At(friend, s.Attack.Threat, k += AheadStep);
        while (k < EscortAhead && (SpaceMath.Length(place.X - m.Xmm, place.Y - m.Ymm) * 1000 > top * k || RunsOver(s.Q.Class, friend, place, k)));
        return place;
    }

    private bool RunsOver(SpaceClass c, Mover friend, (long X, long Y) place, int from)
    {
        for (int k = from; k < from + EscortAhead; k += AheadStep)
            if (friend.At(k) is var f && SpaceMath.Length(f.Xmm - place.X, f.Ymm - place.Y) < _p.ClearMm(c, friend.Class)) return true;
        return false;
    }

    /// <summary>
    /// A ship that has only CIWS goes to the stern quarter of an armoured target, where the engines are bare, and stays there on the move. rule: m7-space-battle §10.10
    /// </summary>
    public static bool Hounds(SpaceClass c, SpaceClass target) => c.Small && target.Armoured;

    /// <summary>Straight astern, well within the reach of its guns and clear of the target. rule: m7-space-battle §10.10</summary>
    public Post Stern(SpaceClass c, SpaceClass target, int nth, int of) => new((nth % 2 == 1 ? 1 : -1) * ((nth + 1) / 2) * Math.Max(SternSpread, Hounder.Apart(c, _p)) * SpaceMath.Degree, Math.Max(_p.ClearMm(c, target) + SternSpareMm, c.LongReachMm * SternPercent / 100L), PostKind.Astern) { Alone = of == 1 };

    /// <summary>
    /// To the first spot where it meets the target. One that will not be met is followed to where it will be in forty seconds. With no way there, to a place beside it from which it fires,
    /// and with none of those either, to where it is now. rule: m7-space-battle §10.7
    /// </summary>
    private IEnumerable<bool> Chase(Search s)
    {
        var t = UpToRock(s.Target!, Meets(s.Q.From, Flight.TopSpeed(s.Q.Class, s.Q.EngineHits), s.Target!, _p.ClearMm(s.Q.Class, s.Target!.Class)) ?? ChaseTicks);
        s.NoStand = _planner.NeverStands(s.Q.Class);
        foreach (var w in _planner.To(s, new[] { new[] { (t.Xmm, t.Ymm) } })) yield return w;
        if (s.NoStand && s.Best == null && !s.OnlyClear)
        {
            // no way but to stop and turn: rather a lively one, whatever it leads to. rule: m7-space-battle §10.7 (order 174)
            foreach (var w in _planner.Nimble(s)) yield return w;
            s.NoStand = false;
            if (s.Best != null) yield break;
            foreach (var w in _planner.To(s, new[] { new[] { (t.Xmm, t.Ymm) } })) yield return w;
        }
        if (s.Best == null) foreach (var w in Hold(s, HoldMm(s.Q.Class))) yield return w;
        if (s.Best != null || s.Kept || s.OnlyClear) yield break;
        var others = Spots(s, HoldMm(s.Q.Class)).Skip(PointsFlown).Select(p => new[] { (p.X, p.Y) }).ToArray();
        if (others.Length > 0) foreach (var w in _planner.To(s, others)) yield return w;
        if (s.Best == null && s.Target!.At(0) is var now) foreach (var w in _planner.To(s, new[] { new[] { (now.Xmm, now.Ymm) } })) yield return w;
    }

    private IEnumerable<bool> Ways(Search s)
    {
        var c = s.Q.Class;
        var t = s.Target!.At(0);
        if (s.Q.Stern.Kind == PostKind.Closing)
        {
            s.Attack.Post = s.Q.Stern;
            return Chase(s);
        }
        if (s.Q.ToPost || Hounds(c, s.Target.Class))
        {
            s.Attack.Post = s.Q.Stern;
            return Beside(s);
        }
        return s.RoundGas && Clouded(s.Q.From, t) ? OutOfTheCloud(s) : InTheClear(s);
    }

    /// <summary>The ship is in a cloud that its target is not in: from there it goes on to a place outside before it fights. rule: m7-space-battle §10.9 (order 234)</summary>
    public bool Clouded(in Motion m, in Motion t)
    {
        if (!_p.Fog || _p.RoundGasPercent == 0) return false;
        foreach (var g in _scene.Gas) if (Holds(g, m.Xmm, m.Ymm) && !Holds(g, t.Xmm, t.Ymm)) return true;
        return false;
    }

    private static bool Holds(SpaceShape gas, long x, long y)
    {
        foreach (var c in gas.Circles) if (SpaceMath.Length(x - c.X, y - c.Y) < c.R) return true;
        return false;
    }

    /// <summary>
    /// It does not stop, creep or turn round its target in the cloud: it flies to the place outside that it reaches soonest of those from which it can fire. For that it may turn its bow away from the
    /// target, which it does not do else (§10.3). With no way to any of them it fights where it is. rule: m7-space-battle §10.9 (order 234)
    /// </summary>
    private IEnumerable<bool> OutOfTheCloud(Search s)
    {
        s.Attack.Approaching = s.Attack.Leaves = true; s.Attack.BackingOff = false;
        bool attacks = s.Q.Attacks; s.TurnsAway = true; s.Q = s.Q with { Attacks = false };
        var ways = new List<(long Ticks, int K, long X, long Y)>();
        foreach (var (_, k, x, y) in Spots(s, HoldMm(s.Q.Class), s.Q.Class.LongReachMm * ComesToPercent / 100L).Take(PlacesOutside))
        {
            if (_planner.FliesFor(s, (x, y), out _) is { } ticks) ways.Add((ticks, k, x, y));
            yield return false;
        }
        ways.Sort();
        if (ways.Count > 0) foreach (var w in _planner.To(s, ways.Take(PointsFlown).Select(p => new[] { (p.X, p.Y) }).ToArray())) yield return w;
        if (s.Best == null && !s.Kept && !s.OnlyClear && _planner.OutOfGas(s.Q.Class, s.Q.From.Xmm, s.Q.From.Ymm) is var edge) foreach (var w in _planner.To(s, new[] { new[] { edge } })) yield return w; // or by the nearest edge
        s.TurnsAway = false; s.Q = s.Q with { Attacks = attacks }; // only this: it may have looked for many ticks, and the request is another one by now
        if (s.Best != null || s.Kept || s.OnlyClear) yield break;
        s.Attack.Approaching = s.Attack.Leaves = false;
        foreach (var w in InTheClear(s)) yield return w;
    }

    private const int PlacesOutside = 16; // so many of the nearest places outside the cloud are asked how soon it is there; each takes a trial. rule: m7-space-battle §10.9

    private IEnumerable<bool> InTheClear(Search s)
    {
        var c = s.Q.Class;
        var t = s.Target!.At(0);
        long d = SpaceMath.Length(t.Xmm - s.Q.From.Xmm, t.Ymm - s.Q.From.Ymm);
        if (!c.SideOn)
        {
            s.Attack.BackingOff = d < BackOffMm(c);
            return _p.PressPercent > 0 && CanPress(c, s.Q.From, s.Target!.Class, t) ? PressOn(s) : HoldOrPress(s);
        }
        s.Attack.Approaching = !Near(c, d);
        return s.Attack.Approaching ? Approach(s) : RoundOrHold(s);
    }

    /// <summary>Near enough to press on, with a clear line to the target: from here it can still slow down before good range. A small ship does not slow down: it flies at its target from afar.</summary>
    public bool CanPress(SpaceClass c, in Motion m, SpaceClass tc, in Motion t) => (c.Small && _p.DartPercent > _p.WayPercent || SpaceMath.Length(t.Xmm - m.Xmm, t.Ymm - m.Ymm) < Math.Max(c.LongReachMm, c.GoodRangeMm + Flight.Slide(c, m.Speed)))
        && _scene.Open(m, c, t, tc);

    private IEnumerable<bool> HoldOrBackOff(Search s) => s.Attack.BackingOff ? BackOff(s) : Covered(s) ? Hold(s, HoldMm(s.Q.Class), FarSpotMm(s.Q.Class)) : Hold(s, HoldMm(s.Q.Class));

    /// <summary>The target is near enough for its guns, and a rock lies between. rule: m7-space-battle §10.11</summary>
    private bool Covered(Search s) => s.Target!.At(0) is var t && SpaceMath.Length(t.Xmm - s.Q.From.Xmm, t.Ymm - s.Q.From.Ymm) <= s.Q.Class.LongReachMm && RockBetween(s);

    private bool RockBetween(Search s) => s.Target!.At(0) is var t && !_scene.Open(s.Q.From, s.Q.Class, t, s.Target.Class);

    /// <summary>The target is near enough for its guns and flies out from behind the rock within ten seconds: no way round is laid out for that. rule: m7-space-battle §10.12</summary>
    private bool ComesOut(Search s)
    {
        if (!Covered(s)) return false;
        for (int k = RockSteps; k <= ComesOutTicks; k += RockSteps)
            if (s.Target!.At(k) is var t && _scene.Open(s.Q.From, s.Q.Class, t, s.Target.Class)) return true;
        return false;
    }

    private const int ComesOutTicks = 100;

    /// <summary>
    /// From afar a big side-on ship comes to a place well within its reach, and to the edge of it only when there is no way to any of those: whoever comes to rest at the edge is short of its
    /// reach when the target stops a little sooner than it was taken to. A small one stays at the edge, and with <see cref="SpaceParams.RealShells"/> off everybody. rule: m7-space-battle §10.3
    /// </summary>
    private IEnumerable<bool> Approach(Search s)
    {
        if (_p.RealShells && !s.Q.Class.Small) foreach (var w in Hold(s, s.Q.Class.LongReachMm * ComesToPercent / 100L)) yield return w;
        if (s.Best == null && !s.OnlyClear && !s.Kept) foreach (var w in Hold(s, s.Q.Class.LongReachMm)) yield return w;
    }

    private const int ComesToPercent = 85; // of its longest reach. Counted: at 90 it is short of it more often, at 80 it comes to a stop more often between the rocks

    private static long FarSpotMm(SpaceClass c) => c.LongReachMm * FarSpotPercent / 100L;

    /// <summary>With no way to a place at good range, close by a rock for example, it goes slowly along its nose or turns aside, as it does near its target: it does not lie there. rule: m7-space-battle §10.6</summary>
    private IEnumerable<bool> HoldOrPress(Search s)
    {
        foreach (var w in HoldOrBackOff(s)) yield return w;
        if (!s.OnlyClear && !s.Q.Fights && !s.Attack.BackingOff && RockBetween(s) && !ComesOut(s)) foreach (var w in AsMove(s)) yield return w; // a friend in front flies on, a rock does not; and in the thick of the fight it stays where it fires
        if (s.Best != null || s.OnlyClear || _p.PressPercent == 0) yield break;
        s.Attack.Pressing = true;
        foreach (var w in _planner.Press(s)) yield return w;
        if (s.Best == null) s.Attack.Pressing = false;
    }

    private IEnumerable<bool> PressOn(Search s)
    {
        s.Attack.Pressing = true;
        foreach (var w in _planner.Press(s)) yield return w;
        if (s.Best != null) yield break;
        s.Attack.Pressing = false;
        if (s.OnlyClear) yield break;
        foreach (var w in HoldOrBackOff(s)) yield return w;
    }

    private IEnumerable<bool> RoundOrHold(Search s)
    {
        // with the target in reach it turns, creeps on with its flank on it and fights. It leaves only by a way on which it fires as soon and nearly as much; from a crawl only by one that is free for a while
        bool stands = _planner.Reaches(s.Q.Class, s.Q.From, s.Target!.Class, s.Target.At(0));
        foreach (var w in _planner.Round(s, stands && Planner.Crawls(s.Q))) yield return w;
        if (s.Best != null) yield break;
        if (_planner.NeverStands(s.Q.Class) && !s.OnlyClear)
        {
            // an enemy that flies at it brakes as well: the safe stop sees to that. With that in mind there is mostly a way round, and else a lively flight. rule: m7-space-battle §10.7 (order 174)
            s.TheyBrake = true;
            foreach (var w in _planner.Round(s, false)) yield return w;
            if (s.Best != null) yield break;
            s.Attack.Holding = s.Attack.Pressing = true;
            foreach (var w in _planner.Nimble(s)) yield return w;
            if (s.Best != null) yield break;
            s.TheyBrake = s.Attack.Pressing = false;
        }
        s.Attack.Holding = true;
        if (stands)
        {
            s.Attack.Pressing = true;
            foreach (var w in _planner.Press(s)) yield return w;
            if (s.Best != null && !s.Hemmed) yield break;
            // between rocks: it goes slowly until a whole way out turns up
            if (s.Best != null) s.Best = s.Best with { Cost = Planner.LongestFlight };
            s.Attack.Pressing = false;
        }
        if (s.OnlyClear) yield break;
        foreach (var w in Hold(s, PassMm(s.Q.Class), s.Q.Class.GoodRangeMm, FarSpotMm(s.Q.Class))) yield return w;
    }

    /// <summary>
    /// No place in reach within half a minute: it looks for its way as a move there would, which may turn on the spot first and goes round the rocks by the way a player would have drawn.
    /// rule: m7-space-battle §10.12
    /// </summary>
    private IEnumerable<bool> AsMove(Search s)
    {
        if (s.Best is { } b && b.Plan.Frames.Length <= FarOffTicks) yield break;
        s.AsMove = true; s.Q = Planner.AsMove(s.Q);
        var ways = new List<(long Ticks, int K, long X, long Y)>();
        var with = new HashSet<int>();
        foreach (var (_, k, x, y) in Spots(s, FarSpotMm(s.Q.Class)))
        {
            if (_planner.FliesFor(s, (x, y), out bool along) is { } ticks) { ways.Add((ticks, k, x, y)); if (along) with.Add(k); }
            yield return false;
        }
        ways.Sort();
        // with the first of those that got this order together round the rocks, unless that takes much longer. rule: m7-space-battle §7.11
        if (s.Q.Side != null && ways.Where(w => with.Contains(w.K) && w.Ticks <= ways[0].Ticks * WithPercent / 100).ToList() is { Count: > 0 } along1) ways = along1;
        // the soonest, and the soonest on the other side of its target: what looks short may have bends in it that it cannot fly
        var t = s.Target!.At(0);
        bool Left((long Ticks, int K, long X, long Y) w) => SpaceMath.Delta(SpaceMath.Direction(t.Xmm - s.Q.From.Xmm, t.Ymm - s.Q.From.Ymm), SpaceMath.Direction(w.X - s.Q.From.Xmm, w.Y - s.Q.From.Ymm)) < 0;
        foreach (var way in ways.Take(1).Concat(ways.Where(w => Left(w) != Left(ways[0])).Take(1)).Concat(ways.Skip(1).Take(1)).ToList())
        {
            foreach (var w in _planner.To(s, new[] { new[] { (way.X, way.Y) } })) yield return w;
            if (s.Best is { Plan.Kind: not PlanKind.LastWay }) yield break;
        }
        if (s.Best != null) yield break;
        s.AsMove = false;
    }

    private const int WithPercent = 133; // a place behind the rock that is reached with the first of several ships counts, unless another is reached so much sooner. rule: m7-space-battle §7.11
    private const int FarOffTicks = 300; // a place in reach later than this is far. rule: m7-space-battle §10.12
    private const int FarSpotPercent = 90; // of its longest reach: so far off a place may lie from which a ship behind a rock means to fire. rule: m7-space-battle §10.11

    /// <summary>
    /// To a place at one of these ranges from the target with a clear line to it; the soonest of the nearest few. Nothing is found when there is none. A ship behind a rock looks at
    /// several ranges: the place from which it fires first counts, not the best one. rule: m7-space-battle §10.3, §10.11
    /// </summary>
    private IEnumerable<bool> Hold(Search s, params long[] ranges)
    {
        var spots = Spots(s, ranges);
        return spots.Count == 0 ? Array.Empty<bool>() : _planner.To(s, spots.Take(PointsFlown).Select(p => new[] { (p.X, p.Y) }).ToArray());
    }

    /// <summary>The places at these ranges with a clear line to the target, the nearest first.</summary>
    private List<(long D, int K, long X, long Y)> Spots(Search s, params long[] ranges)
    {
        var q = s.Q;
        var spots = new List<(long D, int K, long X, long Y)>();
        for (int n = 0; n < ranges.Length; n++)
        {
            long range = ranges[n];
            var t = Expected(q, s.Target!, range);
            long tx = t.Xmm, ty = t.Ymm;
            int toMe = SpaceMath.Direction(q.From.Xmm - tx, q.From.Ymm - ty);
            for (int k = 0; k < PointsRound; k++)
            {
                int a = SpaceMath.Wrap(toMe + (long)k * SpaceMath.Turn / PointsRound);
                long x = tx + SpaceMath.Scale(range, SpaceMath.Sin(a)), y = ty + SpaceMath.Scale(range, SpaceMath.Cos(a));
                if (SpaceMath.Length(x, y) >= _scene.RadiusMm - 2000 || !_scene.Open(x, y, q.Class.OverStoneMm, tx, ty, s.Target!.Class.OverStoneMm)) continue;
                if (_scene.RockCircles.Any(r => SpaceMath.Length(x - r.X, y - r.Y) < r.R + q.Class.RockRoomMm + 2 * Planner.RockSpareMm)) continue;
                if (s.RoundGas && (s.Rooms.Any(r => SpaceMath.Length(x - r.X, y - r.Y) < r.R) || s.Clouds is { } clouds && clouds.Exists(r => SpaceMath.Length(x - r.X, y - r.Y) < r.R))) continue;
                spots.Add((SpaceMath.Length(x - q.From.Xmm, y - q.From.Ymm), n * PointsRound + k, x, y));
            }
        }
        spots.Sort();
        return s.Friends.Count > 0 && spots.Where(p => !Taken(s, p.D, p.X, p.Y)).ToList() is { Count: > 0 } free ? free : spots;
    }

    /// <summary>A big friend that goes first will be there when this ship arrives, as it flies now: it takes another place, as long as there is one. rule: m7-space-battle §6.1, §10.3 (order 184)</summary>
    private static bool Taken(Search s, long d, long x, long y)
    {
        var c = s.Q.Class;
        int k = (int)Math.Min(MostAhead, d * 1000 / c.TopSpeed);
        var t = s.Target!.At(k);
        int nose = SpaceMath.Wrap((long)SpaceMath.Direction(t.Xmm - x, t.Ymm - y) + (c.SideOn ? SpaceMath.Turn / 4 : 0)); // its bow on the target, or its flank
        foreach (var f in s.Friends)
            if (f.First && f.At(k) is var m && new Hulls(c, nose, f.Class, m.H).Air(x - m.Xmm, y - m.Ymm) < 0) return true;
        return false;
    }

    /// <summary>Straight away from the target to the holding range, stern first; when there is no room behind, to any place at that range.</summary>
    private IEnumerable<bool> BackOff(Search s)
    {
        var q = s.Q;
        var t = s.Target!.At(0);
        long dx = q.From.Xmm - t.Xmm, dy = q.From.Ymm - t.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy)), r = HoldMm(q.Class);
        long x = t.Xmm + dx * r / d, y = t.Ymm + dy * r / d;
        if (Routes.Clear(q.From.Xmm, q.From.Ymm, x, y, _scene.RockCircles) && SpaceMath.Length(x, y) < _scene.RadiusMm - 2000)
        {
            s.Astern = true;
            foreach (var w in _planner.To(s, new[] { new[] { (x, y) } })) yield return w;
            s.Astern = false;
            if (s.Best != null) yield break;
        }
        foreach (var w in Hold(s, r)) yield return w;
    }
}
