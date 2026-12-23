namespace Praedra.Core.SpaceBattle;

/// <summary>One tick of a plan: where the ship is after it, and what pushed in it.</summary>
public readonly record struct Frame(Motion M, Thrust T);

/// <summary>How far down the list of ways the planner had to go. rule: m7-space-battle §7.4</summary>
public enum PlanKind { Normal = 0, GiveWay = 1, TightLightUp = 2, Slower = 3, StopFirst = 4, LastWay = 5 }

/// <summary>A flight worked out ahead and stored tick by tick; the battle plays it. rule: m7-space-battle §7.1</summary>
public sealed class Plan
{
    /// <summary>Frame k is the ship after tick <see cref="Start"/> + k + 1.</summary>
    public required Frame[] Frames { get; init; }
    public required int Start { get; init; }
    /// <summary>The last frame in which the main engines burn, -1 for none: after it the nose is free. rule: m7-space-battle §5.3</summary>
    public required int LastBurn { get; init; }
    /// <summary>Which engines are lit after each frame, for a new plan that starts there.</summary>
    internal Burners[] Burners { get; init; } = Array.Empty<Burners>();
    public required bool Astern { get; init; }
    public required PlanKind Kind { get; init; }
    /// <summary>The place asked for, or the nearest free one. Millimetres.</summary>
    public required long GoalX { get; init; }
    public required long GoalY { get; init; }
    /// <summary>It leaves moving ships to the safe stop. rule: m7-space-battle §7.5</summary>
    public bool Bold { get; init; }
    /// <summary>The frame in which a flight round a target turns back to the other side, -1 for never. rule: m7-space-battle §10.3</summary>
    internal int TurnBack { get; init; } = -1;
    public int Arrive => Start + Frames.Length;
    public Motion Rest => Frames[^1].M;

    /// <summary>The whole plan as one number, worked out once: a plan never changes. rule: m7-space-battle §17.1</summary>
    internal long Mark => _mark ??= WorkOutMark();
    private long? _mark;

    private long WorkOutMark()
    {
        var h = new StateMark();
        h.Add(Start); h.Add(LastBurn); h.Add(TurnBack); h.Add(GoalX); h.Add(GoalY); h.Add((int)Kind); h.Add((Astern ? 1 : 0) + (Bold ? 2 : 0));
        foreach (var f in Frames) { h.Add(f.M); h.Add(f.T.Main); h.Add(f.T.JetX); h.Add(f.T.JetY); }
        foreach (var b in Burners) h.Add(b);
        return (long)h.Value;
    }
}

/// <summary>Another ship as the planner sees it: its stored plan when it is known, else a guess. rule: m7-space-battle §7.5</summary>
internal sealed class Mover
{
    private readonly Motion _now;
    private readonly Plan? _plan;
    private readonly int _tick;
    private readonly Motion[] _guess = Array.Empty<Motion>();

    public int Id { get; }
    public SpaceClass Class { get; }
    /// <summary>It lies still, or its resting place is known.</summary>
    public bool Settled { get; }
    /// <summary>It lies still and will not move by itself.</summary>
    public bool Standing { get; }

    private Mover(int id, SpaceClass c, in Motion now, Plan? plan, int tick, bool settled, Motion[]? guess)
    {
        Id = id; Class = c; _now = now; _plan = plan; _tick = tick; Settled = settled; Standing = now.Speed == 0 && plan == null;
        if (guess != null) _guess = guess;
    }

    /// <summary>A friend: its plan is known, and without one it lies still or brakes.</summary>
    public static Mover Known(int id, SpaceClass c, in Motion now, Plan? plan, int tick) => new(id, c, now, plan, tick, true, plan == null ? Braking(c, now) : null);

    /// <summary>A seen enemy: it flies straight on for a while, then stands; one that brakes will stop.</summary>
    public static Mover Seen(int id, SpaceClass c, in Motion now, bool brakes, int straightTicks)
    {
        if (now.Speed == 0) return new Mover(id, c, now, null, 0, true, null);
        if (brakes) return new Mover(id, c, now, null, 0, false, Braking(c, now));
        var g = new Motion[straightTicks];
        var m = now;
        for (int k = 0; k < g.Length; k++) { m.X += m.VX; m.Y += m.VY; g[k] = m; }
        if (g.Length > 0) { g[^1].VX = 0; g[^1].VY = 0; }
        return new Mover(id, c, now, null, 0, false, g);
    }

    private static Motion[]? Braking(SpaceClass c, Motion m)
    {
        if (m.Speed == 0) return null;
        var g = new List<Motion>();
        while (m.VX != 0 || m.VY != 0) { Flight.Move(ref m, Flight.Brake(c, m), c.TopSpeed); g.Add(m); }
        return g.ToArray();
    }

    /// <summary>Everything <see cref="At"/> depends on. rule: m7-space-battle §17.1</summary>
    public void AddTo(ref StateMark h)
    {
        h.Add(Id); h.Add(_now); h.Add(_tick); h.Add(_plan?.Mark ?? 0); h.Add(_guess.Length);
        if (_guess.Length > 0) { h.Add(_guess[0]); h.Add(_guess[^1]); }
    }

    /// <summary>The ship k ticks from now.</summary>
    public Motion At(int k)
    {
        if (k <= 0) return _now;
        if (_plan != null)
        {
            int i = Math.Min(_tick + k - _plan.Start - 1, _plan.Frames.Length - 1);
            return i < 0 ? _now : _plan.Frames[i].M;
        }
        return _guess.Length == 0 ? _now : _guess[Math.Min(k, _guess.Length) - 1];
    }

    public Motion Rest => At(int.MaxValue / 2);
}

/// <summary>What the planner is asked for. Places in millimetres.</summary>
internal sealed record PlanRequest(SpaceClass Class, int EngineHits, Motion From, Burners Burners, int Tick, IReadOnlyList<(long X, long Y)> Points)
{
    public int? Facing { get; init; }
    /// <summary>Null: whichever arrives sooner. rule: m7-space-battle §7.4, §8 (Back)</summary>
    public bool? Astern { get; init; }
    public IReadOnlyList<Mover> Movers { get; init; } = Array.Empty<Mover>();
    /// <summary>Only the last way, for the test of its own (T60).</summary>
    public bool OnlyLastWay { get; init; }
}

/// <summary>
/// Flies an order ahead in several ways with the battle's own step and keeps the one that arrives soonest. rule: m7-space-battle §7
/// </summary>
internal sealed class Planner
{
    private const int LongestFlight = 9000; // 15 minutes
    private static readonly int[] Full = { 100 }, Slow = { 75, 50 }, FullAndSlow = { 100, 75, 50 }, AllBends = { 30, 50, 70 }, OneBend = { 50 };
    private static readonly int[] Waits = { 0, 100, 200, 300 }; // ticks a ship waits for another to pass
    private const int RingPercent = 3, WideRingPercent = 15;
    private const int PoorPercent = 130;    // a flight this much longer than the straight one is worth a second look
    private const int BoldPercent = 60;     // leaving the moving ships to the safe stop must be this much sooner
    private const int RockSpareMm = 1000;
    private const int KeepOffMm = 10_000;   // a plan stays this much further from other ships than it must
    private const int JointEvery = 3;       // ticks between two looks at "what if both brake now"

    private readonly SpaceScene _scene;
    private readonly SpaceParams _p;
    private readonly List<Frame> _frames = new();
    private readonly List<Burners> _burners = new();
    private (long X, long Y)? _inTheWay; // where a trial met another ship
    private long _poor;                  // a flight that takes longer than this is a poor one

    public Planner(SpaceScene scene, SpaceParams p) { _scene = scene; _p = p; }

    /// <summary>Trial flights so far (for the report).</summary>
    public long Trials { get; private set; }

    private sealed record Best(Frame[] Frames, Burners[] Burners, int LastBurn, Style Style, int Cost, int Burns, long Slowest, long Way, PlanKind Kind);

    /// <summary>
    /// The best plan, or null when there is no way now. Other ships are flown round when that works; when it does not, or only by a very long way, the plan leaves the moving ones out
    /// and the safe stop holds the ship back when it comes to it. rule: m7-space-battle §6.3, §7.4, §7.5
    /// </summary>
    public Plan? Make(PlanRequest q)
    {
        var points = new List<(long X, long Y)>(q.Points);
        points[^1] = FreePlace(q.Class, points[^1], q.Movers, q.From);
        var rooms = Rooms(q.Class, q.Movers, q.From);
        var best = Search(q, points, rooms);
        bool isBold = false;
        if ((best == null || best.Cost > _poor) && q.Movers.Any(o => !o.Standing))
        {
            var bold = Search(q with { Movers = q.Movers.Where(o => o.Standing).ToList() }, points, rooms);
            if (bold != null && (best == null || bold.Cost < best.Cost * BoldPercent / 100)) { best = bold; isBold = true; }
        }
        if (best == null) return null;
        return new Plan
        {
            Frames = best.Frames, Burners = best.Burners, Start = q.Tick, LastBurn = best.LastBurn, Astern = best.Style.Astern, Kind = best.Kind,
            GoalX = points[^1].X, GoalY = points[^1].Y, Bold = isBold,
        };
    }

    private Best? Search(PlanRequest q, List<(long X, long Y)> points, List<Circle> rooms)
    {
        Best? best = null;
        _inTheWay = null; _poor = long.MaxValue;
        if (!q.OnlyLastWay)
        {
            var routes = AllRoutes(q, points, rooms);
            if (routes.Count == 0) return null;
            Try(q, rooms, routes, Full, AllBends, _p.LightUpDegrees, q.From, null, PlanKind.Normal, ref best);
            // a goal inside the slide: stopping first may well be the soonest
            bool close = SpaceMath.Length(points[0].X - q.From.Xmm, points[0].Y - q.From.Ymm) < 2 * Flight.Slide(q.Class, q.From.Speed);
            // so does a way that takes much longer than the distance asks for
            _poor = Routes.Length(q.From.Xmm, q.From.Ymm, routes[0]) * 1000 / q.Class.TopSpeed * PoorPercent / 100 + 2 * (q.Class.BurnTicks + q.Class.QuarterTicks);
            bool poor = best == null || best.Cost > _poor;
            if (poor && _inTheWay is { } met) GiveWay(q, points, rooms, routes, met, ref best);
            if (q.From.Speed > 0 && (close || poor)) StopFirst(q, points, rooms, 0, PlanKind.StopFirst, ref best);
            if (best == null || best.Cost > _poor) Try(q, rooms, routes, Full, AllBends, _p.LightUpTightDegrees, q.From, null, PlanKind.TightLightUp, ref best);
            if (best == null) Try(q, rooms, routes, Slow, AllBends, _p.LightUpTightDegrees, q.From, null, PlanKind.Slower, ref best);
        }
        // the last way flies bow first: a ship that was told to back keeps its poor way, it does not turn round. rule: m7-space-battle §8 (Back)
        if (best == null || best.Cost > _poor && q.Astern != true) LastWay(q, points, rooms, ref best);
        return best;
    }

    /// <summary>
    /// Another ship is in the way: fly round the place where they would meet, fly slower, move off from it first, or stop and let it pass; the soonest wins. rule: m7-space-battle §7.5
    /// </summary>
    private void GiveWay(PlanRequest q, List<(long X, long Y)> points, List<Circle> rooms, List<Route> routes, (long X, long Y) met, ref Best? best)
    {
        long d = SpaceMath.Length(met.X - q.From.Xmm, met.Y - q.From.Ymm), wide = _p.ClearSpaceM * 1000L + 2 * KeepOffMm;
        if (d > wide / 2)
        {
            var wider = new List<Circle>(rooms) { new(met.X, met.Y, Math.Min(d, wide)) };
            Try(q, wider, AllRoutes(q, points, wider), Full, OneBend, _p.LightUpDegrees, q.From, null, PlanKind.GiveWay, ref best);
        }
        Try(q, rooms, routes, Slow, OneBend, _p.LightUpDegrees, q.From, null, PlanKind.GiveWay, ref best);
        if (d < wide * 3 / 2)
        {
            // close by: first some way off from it, for room to turn in
            var off = new List<(long X, long Y)>(points);
            off.Insert(0, (q.From.Xmm + (q.From.Xmm - met.X) * wide / 3 / d, q.From.Ymm + (q.From.Ymm - met.Y) * wide / 3 / d));
            Try(q, rooms, AllRoutes(q, off, rooms), Full, OneBend, _p.LightUpDegrees, q.From, null, PlanKind.GiveWay, ref best);
        }
        foreach (int wait in Waits) StopFirst(q, points, rooms, wait, PlanKind.GiveWay, ref best);
    }

    // ---- places and ways

    /// <summary>The rooms the ship's middle must stay out of: rocks, and places where other ships lie or will come to lie. rule: m7-space-battle §6.1, §6.2</summary>
    private List<Circle> Rooms(SpaceClass c, IReadOnlyList<Mover> movers, in Motion from)
    {
        var rooms = new List<Circle>();
        long v = from.Speed, slide = Flight.Slide(c, v), x = from.Xmm, y = from.Ymm;
        long ex = v == 0 ? x : x + from.VX * slide / v, ey = v == 0 ? y : y + from.VY * slide / v;
        // a little more room than the battle asks for, but never more than there is right now
        void Add(long cx, long cy, long r, long more) => rooms.Add(new Circle(cx, cy, Math.Min(r + more, Math.Max(r, Routes.Near(x, y, ex, ey, cx, cy)))));
        foreach (var r in _scene.RockCircles) Add(r.X, r.Y, r.R + c.RockRoomMm, RockSpareMm);
        long least = _p.ClearSpaceM * 1000L;
        foreach (var o in movers)
        {
            if (!o.Settled) continue;
            var m = o.Rest;
            if (Routes.Near(x, y, ex, ey, m.Xmm, m.Ymm) >= least) Add(m.Xmm, m.Ymm, least, KeepOffMm); // else that ship comes here once this one is gone
        }
        return rooms;
    }

    /// <summary>The place asked for, or the nearest allowed one: off the rocks, on the field, clear of where other ships lie or come to lie. rule: m7-space-battle §7.5</summary>
    public (long X, long Y) FreePlace(SpaceClass c, (long X, long Y) want, IReadOnlyList<Mover> movers, in Motion from)
    {
        long field = _scene.RadiusMm - 1000;
        var rooms = new List<Circle>();
        foreach (var r in _scene.RockCircles) rooms.Add(r with { R = r.R + c.RockRoomMm + 1000 });
        foreach (var o in movers) if (o.Settled) { var m = o.Rest; rooms.Add(new Circle(m.Xmm, m.Ymm, _p.ClearSpaceM * 1000L + 2 * KeepOffMm + _p.ArriveM * 1000L)); }
        if (Free(want.X, want.Y, rooms, field)) return want;
        (long X, long Y) best = (from.Xmm, from.Ymm);
        long bestD = long.MaxValue;
        void Look(long x, long y)
        {
            long d = SpaceMath.Length(x - want.X, y - want.Y);
            if (d < bestD && Free(x, y, rooms, field)) { bestD = d; best = (x, y); }
        }
        void Ring(long cx, long cy, long r)
        {
            int toward = SpaceMath.Direction(want.X - cx, want.Y - cy);
            for (int k = 0; k < 360; k++)
            {
                int a = SpaceMath.Wrap((long)toward + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * (long)SpaceMath.Degree);
                Look(cx + SpaceMath.Scale(r, SpaceMath.Sin(a)), cy + SpaceMath.Scale(r, SpaceMath.Cos(a)));
            }
        }
        foreach (var r in rooms) Ring(r.X, r.Y, r.R + 100);
        Ring(0, 0, field - 100);
        return best;
    }

    private static bool Free(long x, long y, List<Circle> rooms, long field)
    {
        if (SpaceMath.Length(x, y) > field) return false;
        foreach (var r in rooms) if (SpaceMath.Length(x - r.X, y - r.Y) < r.R) return false;
        return true;
    }

    /// <summary>Whole ways through all points: every choice at the first blocked leg, the shortest way for the others.</summary>
    private List<Route> AllRoutes(PlanRequest q, List<(long X, long Y)> points, List<Circle> rooms)
    {
        var result = new List<Route>();
        foreach (int ring in new[] { RingPercent, WideRingPercent })
        {
            var legs = new List<List<Route>>();
            long x = q.From.Xmm, y = q.From.Ymm;
            foreach (var (px, py) in points)
            {
                var r = Routes.Find(x, y, px, py, rooms, _scene.RadiusMm - 1000, ring);
                if (r.Count == 0) { legs.Clear(); break; }
                legs.Add(r); x = px; y = py;
            }
            if (legs.Count == 0) continue;
            int choice = Math.Max(0, legs.FindIndex(l => l.Count > 1));
            foreach (var first in legs[choice])
                result.Add(Join(legs.Select((l, i) => i == choice ? first : l[0])));
            if (legs.All(l => l.All(r => r.Last == 0))) break; // open water: the ring makes no difference
        }
        return result;
    }

    private static Route Join(IEnumerable<Route> legs)
    {
        var l = legs.ToList();
        return l.Count == 1 ? l[0] : new Route(l.SelectMany(r => r.X).ToArray(), l.SelectMany(r => r.Y).ToArray(), l.SelectMany(r => r.Hard).ToArray());
    }

    // ---- trials

    private void Try(PlanRequest q, List<Circle> rooms, List<Route> routes, int[] speeds, int[] bends, int lightUp, in Motion from, (Frame[] F, Burners[] B)? before, PlanKind kind, ref Best? best)
    {
        foreach (bool astern in q.Astern is bool a ? new[] { a } : new[] { false, true })
            foreach (var r in routes)
                foreach (int speed in speeds)
                    foreach (int bend in bends)
                    {
                        if (astern && Flight.TopSpeed(q.Class, q.EngineHits) == 0) continue;
                        Trial(q, rooms, r, new Style(astern, bend, speed, lightUp), from, before, kind, ref best);
                    }
    }

    /// <summary>Brake to a stop first, wait if asked to, then the best way from there. rule: m7-space-battle §7.4</summary>
    private void StopFirst(PlanRequest q, List<(long X, long Y)> points, List<Circle> rooms, int wait, PlanKind kind, ref Best? best)
    {
        var before = Halt(q, wait);
        if (before.F.Length == 0) return;
        var look = new Lookout(q.Class, rooms, q.Movers, q.From, _scene.RadiusMm, _p);
        for (int k = 0; k < before.F.Length; k++) if (!look.Safe(before.F[k].M, k + 1)) return; // somebody comes too close while it stops and waits
        var from = before.F[^1].M;
        var routes = AllRoutes(q with { From = from }, points, rooms);
        if (kind == PlanKind.GiveWay) Try(q, rooms, routes, Full, OneBend, _p.LightUpDegrees, from, before, kind, ref best);
        else Try(q, rooms, routes, best == null ? FullAndSlow : Full, best == null ? AllBends : OneBend, _p.LightUpTightDegrees, from, before, kind, ref best);
    }

    private (Frame[] F, Burners[] B) Halt(PlanRequest q, int wait)
    {
        var f = new List<Frame>();
        var b = new List<Burners>();
        var m = q.From;
        var burn = q.Burners;
        burn.Jets = true; burn.JetTicks = -1;
        while (m.Speed > 0 || m.W != 0 || burn.Main)
        {
            var t = Flight.Brake(q.Class, m);
            burn.MainTicks++; burn.JetTicks++;
            // a burn that has just begun runs out its two seconds on low push. rule: m7-space-battle §4.9
            if (burn.Main && burn.MainTicks >= _p.MinBurnTicks) { burn.Main = false; burn.MainTicks = 0; }
            if (burn.Main) t = t with { Main = Pilot.LowPush(q.Class, q.EngineHits, burn.Back) };
            Flight.Move(ref m, t, q.Class.TopSpeed);
            Flight.StopSwing(q.Class, ref m);
            f.Add(new Frame(m, t)); b.Add(burn);
        }
        burn.Jets = false; burn.JetTicks = 0;
        for (int k = 0; k < wait; k++) { burn.MainTicks++; burn.JetTicks++; f.Add(new Frame(m, Thrust.None)); b.Add(burn); }
        return (f.ToArray(), b.ToArray());
    }

    /// <summary>Stop, then from corner to corner in straight lines. Exists wherever there is a gap. rule: m7-space-battle §7.4</summary>
    private void LastWay(PlanRequest q, List<(long X, long Y)> points, List<Circle> rooms, ref Best? best)
    {
        var before = q.From.Speed > 0 || q.From.W != 0 ? Halt(q, 0) : (Array.Empty<Frame>(), Array.Empty<Burners>());
        var from = before.Item1.Length > 0 ? before.Item1[^1].M : q.From;
        foreach (var r in AllRoutes(q with { From = from }, points, rooms))
            Trial(q, rooms, r, new Style(false, 100, 100, _p.LightUpDegrees) { CornerByCorner = true }, from, before.Item1.Length > 0 ? before : null, PlanKind.LastWay, ref best);
    }

    private void Trial(PlanRequest q, List<Circle> rooms, Route route, Style style, in Motion from, (Frame[] F, Burners[] B)? before, PlanKind kind, ref Best? best)
    {
        Trials++;
        var c = q.Class;
        int lead = before?.F.Length ?? 0;
        // no use flying on once the best is beaten in time by more than the margins
        long far = Routes.Length(from.Xmm, from.Ymm, route) * 1000 / (c.TopSpeed * style.SpeedPercent / 100 * (style.Astern ? _p.BackSpeedPercent : 100) / 100);
        long limit = style.CornerByCorner ? LongestFlight : Math.Min(LongestFlight, lead + far * 3 / 2 + 4 * c.BurnTicks + 3 * c.QuarterTicks);
        if (best != null) limit = Math.Min(limit, best.Cost * 100L / (100 - _p.TieTicksPercent) + 1);
        var m = from;
        var burners = before is { } h && lead > 0 ? h.B[^1] : q.Burners;
        var pilot = new Pilot(c, _p, q.EngineHits, route, style, m, burners);
        long top = Flight.TopSpeed(c, q.EngineHits), topAstern = top * _p.BackSpeedPercent / 100; // rule: m7-space-battle §4.5
        _frames.Clear(); _burners.Clear();
        int lastBurn = -1, noseWish = m.H;
        long way = 0, slowest = long.MaxValue;
        int burns = 0;
        bool lit = burners.Main;
        var look = new Lookout(c, rooms, q.Movers, q.From, _scene.RadiusMm, _p);
        for (int k = 0; ; k++)
        {
            if (lead + k > limit) { return; }
            if (!pilot.Steer(m, out var thrust, out int nose)) break;
            Flight.Move(ref m, thrust, thrust.Main < 0 ? topAstern : top);
            if (thrust.Main != 0) lastBurn = _frames.Count;
            if (nose >= 0) noseWish = nose;
            Flight.Swing(c, ref m, noseWish);
            long v = SpaceMath.Length(m.VX, m.VY);
            way += v;
            if (!pilot.Braking) slowest = Math.Min(slowest, v);
            if (pilot.B.Main && !lit) burns++;
            lit = pilot.B.Main;
            if (!look.Safe(m, lead + k + 1)) { _inTheWay ??= look.Met; return; }
            _frames.Add(new Frame(m, thrust)); _burners.Add(pilot.B);
        }
        if (_frames.Count == 0 && lead == 0) { _frames.Add(new Frame(m, Thrust.None)); _burners.Add(pilot.B); }
        int arrive = lead + _frames.Count;
        if (q.Facing is int facing) arrive = Math.Max(arrive, lead + lastBurn + 1 + SwingTicks(c, lastBurn >= 0 ? _frames[lastBurn].M : m, facing));
        // stern first pays a margin; of two that arrive at much the same time the calmer flight wins: fewer burns, then less slowing down, then the
        // shorter way. rule: m7-space-battle §7.4
        int cost = style.Astern && q.Astern == null ? arrive * (100 + _p.BackwardMarginPercent) / 100 : arrive;
        if (best != null)
        {
            bool tie = Math.Abs((long)cost - best.Cost) * 100 <= (long)Math.Min(cost, best.Cost) * _p.TieTicksPercent;
            bool calmer = burns != best.Burns ? burns < best.Burns : slowest / 100_000 != best.Slowest / 100_000 ? slowest > best.Slowest : way < best.Way;
            if (tie ? !calmer : cost > best.Cost) return;
        }
        var frames = new Frame[lead + _frames.Count];
        var lights = new Burners[frames.Length];
        if (before is { } bf) { bf.F.CopyTo(frames, 0); bf.B.CopyTo(lights, 0); }
        _frames.CopyTo(frames, lead); _burners.CopyTo(lights, lead);
        // after the last burn the nose is free: it turns to the arrival facing while the ship slides. rule: m7-space-battle §5.3, §8 (Move)
        if (q.Facing is int face)
        {
            int k = lastBurn < 0 ? 0 : lead + lastBurn + 1;
            var n = k == 0 ? q.From : frames[k - 1].M;
            for (; k < frames.Length; k++)
            {
                Flight.Swing(c, ref n, face);
                var f = frames[k].M;
                f.H = n.H; f.W = n.W;
                frames[k] = new Frame(f, frames[k].T);
            }
        }
        best = new Best(frames, lights, lastBurn < 0 ? -1 : lead + lastBurn, style, cost, burns, slowest, way, kind);
    }

    // ---- the attack of a side-on ship

    private const int RoundTicks = 1200;       // the flight round a target is laid out this far ahead: two minutes
    private static readonly int[] Wide = { 130, 170 }; // percent of good range: ways round that are tried when none in range is free
    private const int ShortestRound = 60;      // a flight that is blocked sooner is no flight; any other may be laid out on before its end
    private const int FlankScore = 5, DarkScore = 10; // for each half second with the flank on the target, under burn and in the dark: it glides where it can

    /// <summary>
    /// Round the target: glide past with the flank on it, burn round, glide again, without a stop. Flown ahead on either side, at three distances, and with
    /// a turn back to the other side when rocks, the edge or another ship are in the way; the flight with the most time on the target wins. Null when all
    /// are blocked soon. <paramref name="side"/>: +1 has the target to starboard, -1 to port, 0 no side yet. rule: m7-space-battle §10.3
    /// </summary>
    public Plan? Round(PlanRequest q, Mover target, ref int side)
    {
        var rooms = Rooms(q.Class, q.Movers, q.From);
        Plan? best = null;
        long bestScore = 0;
        int taken = side;
        bool free = false; // a way that nothing blocks for the whole time

        int[] near = { _p.PassPercent, _p.PassNearPercent, _p.PassFarPercent };

        void Look(int s, int back, int[] shares)
        {
            foreach (int share in shares)
            {
                long score = RoundTrial(q, rooms, target, new Rounder(q.Class, _p, q.EngineHits, s, share, back, q.Burners), out int blocked, out int turnBack);
                if (blocked < ShortestRound) continue;
                free |= blocked == RoundTicks && score > 0;
                score += blocked;
                if (score <= bestScore) continue;
                bestScore = score; taken = s;
                best = new Plan
                {
                    Frames = _frames.ToArray(), Burners = _burners.ToArray(), Start = q.Tick, LastBurn = _frames.FindLastIndex(f => f.T.Main != 0), Astern = false,
                    Kind = PlanKind.Normal, GoalX = _frames[^1].M.Xmm, GoalY = _frames[^1].M.Ymm, TurnBack = turnBack,
                };
            }
        }

        // the first time the better side; after that it stays on its side as long as that way is free, and turns back only when it is not
        if (side == 0) { Look(1, 0, near); Look(-1, 0, near); }
        else
        {
            Look(side, 0, near);
            if (!free) { Look(side, 1, near); Look(side, 2, near); Look(-side, 0, near); }
        }
        // boxed in: any wide way round is better than a stop
        if (best == null) { Look(side == 0 ? 1 : side, 0, Wide); Look(side == 0 ? -1 : -side, 0, Wide); }
        side = taken;
        return best;
    }

    /// <summary>Flies one way round; the ticks with the flank on the target, in good range, in clear sight and at more than half of top speed.</summary>
    private long RoundTrial(PlanRequest q, List<Circle> rooms, Mover target, Rounder helm, out int blocked, out int turnBack)
    {
        Trials++;
        var c = q.Class;
        var m = q.From;
        long top = Flight.TopSpeed(c, q.EngineHits), score = 0;
        var look = new Lookout(c, rooms, q.Movers, q.From, _scene.RadiusMm, _p);
        _frames.Clear(); _burners.Clear();
        int side = helm.Side;
        turnBack = -1;
        for (int k = 0; k < RoundTicks; k++)
        {
            helm.Steer(m, target.At(k), out var thrust, out int nose);
            Flight.Move(ref m, thrust, top);
            Flight.Swing(c, ref m, nose);
            if (!look.Safe(m, k + 1)) { blocked = k; return score; }
            _frames.Add(new Frame(m, thrust)); _burners.Add(helm.B);
            if (helm.Side != side && turnBack < 0) turnBack = k;
            if (k % 5 != 0 || m.Speed < c.TopSpeed / 2) continue;
            var t = target.At(k + 1);
            long dx = t.Xmm - m.Xmm, dy = t.Ymm - m.Ymm;
            if (SpaceMath.Length(dx, dy) > c.GoodRangeMm) continue;
            int off = Math.Abs(SpaceMath.Delta(m.H, SpaceMath.Direction(dx, dy)));
            if (off >= SpaceMath.QuarterTurn / 2 && off <= SpaceMath.QuarterTurn * 3 / 2 && Routes.Clear(m.Xmm, m.Ymm, t.Xmm, t.Ymm, _scene.RockCircles)) score += thrust.Main == 0 && thrust.Jet == 0 ? DarkScore : FlankScore;
        }
        blocked = RoundTicks;
        return score;
    }

    private static int SwingTicks(SpaceClass c, Motion m, int to)
    {
        int n = 0;
        while ((m.H != to || m.W != 0) && n < 5000) { Flight.Swing(c, ref m, to); n++; }
        return n;
    }

    /// <summary>
    /// Watches a trial: it may never come where the ship could no longer stop clear of a rock, a standing ship or the edge, nor cut the space of a moving
    /// ship, now or if both braked. rule: m7-space-battle §6.3, §7.5
    /// </summary>
    private struct Lookout
    {
        private readonly SpaceClass _c;
        private readonly List<Circle> _rooms;
        private readonly List<Mover> _movers = new();
        private readonly int[] _next;
        private readonly long _field, _apart;
        private readonly long[] _keep; // the spare room there is now, ship by ship

        /// <summary>The place of the ship it met.</summary>
        public (long X, long Y)? Met { get; private set; }

        public Lookout(SpaceClass c, List<Circle> rooms, IReadOnlyList<Mover> movers, in Motion from, long field, SpaceParams p)
        {
            _c = c; _rooms = rooms; _field = field; _apart = p.ClearSpaceM * 1000L;
            foreach (var o in movers) if (!(o.Standing && o.Settled)) _movers.Add(o);
            _next = new int[rooms.Count + _movers.Count + 1];
            var end = from;
            while (end.VX != 0 || end.VY != 0) Flight.Move(ref end, Flight.Brake(c, end), c.TopSpeed);
            _keep = new long[_movers.Count];
            for (int j = 0; j < _keep.Length; j++)
            {
                var now = _movers[j].At(0); var rest = _movers[j].Rest;
                long d = Math.Min(SpaceMath.Length(now.Xmm - from.Xmm, now.Ymm - from.Ymm), SpaceMath.Length(rest.Xmm - end.Xmm, rest.Ymm - end.Ymm));
                _keep[j] = Math.Clamp(d - _apart, 0, KeepOffMm);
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
            for (int i = 0; i < _rooms.Count; i++)
            {
                if (tick < _next[i]) continue;
                long room = Routes.Near(x, y, ex, ey, _rooms[i].X, _rooms[i].Y) - _rooms[i].R;
                if (room < 0) return false;
                _next[i] = tick + (int)(room / rate);
            }
            for (int j = 0; j < _movers.Count; j++)
            {
                int n = _rooms.Count + j;
                if (tick < _next[n]) continue;
                var o = _movers[j].At(tick);
                long d = SpaceMath.Length(x - o.Xmm, y - o.Ymm);
                if (d < _apart + _keep[j]) { Met = (o.Xmm, o.Ymm); return false; }
                long clear = d - _apart - slide - Flight.Slide(_movers[j].Class, o.Speed);
                if (clear > KeepOffMm) { _next[n] = tick + (int)(clear / (4 * (_c.TopSpeed + _movers[j].Class.TopSpeed) / 1000 + 1)); continue; } // both at their top speed
                if (!Together(_c, m, _movers[j].Class, o, _apart)) { Met = (o.Xmm, o.Ymm); return false; }
                _next[n] = tick + JointEvery;
            }
            return true;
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
