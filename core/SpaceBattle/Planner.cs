namespace Praedra.Core.SpaceBattle;

/// <summary>One tick of a plan: where the ship is after it, and what pushed in it.</summary>
public readonly record struct Frame(Motion M, Thrust T);

/// <summary>How far down the list of ways the planner had to go. rule: m7-space-battle §7.4</summary>
public enum PlanKind { Normal = 0, TightLightUp = 1, Slower = 2, StopFirst = 3, LastWay = 4 }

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
    public int Arrive => Start + Frames.Length;
    public Motion Rest => Frames[^1].M;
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
    private const int RingPercent = 3, WideRingPercent = 15;
    private const int KeepOffMm = 10_000;   // a plan stays this much further from other ships than it must
    private const int JointEvery = 3;       // ticks between two looks at "what if both brake now"

    private readonly SpaceScene _scene;
    private readonly SpaceParams _p;
    private readonly List<Frame> _frames = new();
    private readonly List<Burners> _burners = new();
    private (long X, long Y)? _inTheWay; // where a trial met another ship

    public Planner(SpaceScene scene, SpaceParams p) { _scene = scene; _p = p; }

    /// <summary>Trial flights so far (for the report).</summary>
    public long Trials { get; private set; }

    private sealed record Best(Frame[] Frames, Burners[] Burners, int LastBurn, Style Style, int Cost, int Burns, long Slowest, long Way, PlanKind Kind);

    /// <summary>
    /// The best plan, or null when there is no way now. Other ships are flown round when that works; when it does not, the plan leaves the moving ones out
    /// and the safe stop holds the ship back when it comes to it. rule: m7-space-battle §6.3, §7.4, §7.5
    /// </summary>
    public Plan? Make(PlanRequest q)
    {
        var points = new List<(long X, long Y)>(q.Points);
        points[^1] = FreePlace(q.Class, points[^1], q.Movers, q.From);
        var rooms = Rooms(q.Class, q.Movers, q.From);
        _inTheWay = null;
        var best = Search(q, points, rooms);
        if (best == null && _inTheWay is { } w)
        {
            // round the place where it would have met the other ship
            long d = SpaceMath.Length(w.X - q.From.Xmm, w.Y - q.From.Ymm);
            var wider = new List<Circle>(rooms) { new(w.X, w.Y, Math.Min(d, _p.ClearSpaceM * 1000L + 2 * KeepOffMm)) };
            if (d > _p.ClearSpaceM * 500L) best = Search(q, points, wider);
            best ??= Search(q with { Movers = q.Movers.Where(o => o.Standing).ToList() }, points, rooms);
        }
        if (best == null) return null;
        return new Plan
        {
            Frames = best.Frames, Burners = best.Burners, Start = q.Tick, LastBurn = best.LastBurn, Astern = best.Style.Astern, Kind = best.Kind,
            GoalX = points[^1].X, GoalY = points[^1].Y,
        };
    }

    private Best? Search(PlanRequest q, List<(long X, long Y)> points, List<Circle> rooms)
    {
        Best? best = null;
        if (!q.OnlyLastWay)
        {
            var routes = AllRoutes(q, points, rooms);
            if (routes.Count == 0) return null;
            Try(q, rooms, routes, new[] { 100 }, _p.LightUpDegrees, q.From, null, PlanKind.Normal, ref best);
            if (best == null) Try(q, rooms, routes, new[] { 100 }, _p.LightUpTightDegrees, q.From, null, PlanKind.TightLightUp, ref best);
            if (best == null) Try(q, rooms, routes, new[] { 75, 50 }, _p.LightUpTightDegrees, q.From, null, PlanKind.Slower, ref best);
            // a goal inside the slide: stopping first may well be the soonest
            bool close = SpaceMath.Length(points[0].X - q.From.Xmm, points[0].Y - q.From.Ymm) < 2 * Flight.Slide(q.Class, q.From.Speed);
            if (q.From.Speed > 0 && (best == null || close)) StopFirst(q, points, rooms, ref best);
        }
        if (best == null) LastWay(q, points, rooms, ref best);
        return best;
    }

    // ---- places and ways

    /// <summary>The rooms the ship's middle must stay out of: rocks, and places where other ships lie or will come to lie. rule: m7-space-battle §6.1, §6.2</summary>
    private List<Circle> Rooms(SpaceClass c, IReadOnlyList<Mover> movers, in Motion from)
    {
        var rooms = new List<Circle>();
        foreach (var r in _scene.RockCircles) rooms.Add(r with { R = r.R + c.RockRoomMm });
        foreach (var o in movers)
        {
            if (!o.Settled) continue;
            var m = o.Rest;
            long d = SpaceMath.Length(m.Xmm - from.Xmm, m.Ymm - from.Ymm), least = _p.ClearSpaceM * 1000L;
            if (d >= least) rooms.Add(new Circle(m.Xmm, m.Ymm, Math.Min(least + KeepOffMm, d))); // else that ship comes here once this one is gone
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

    private void Try(PlanRequest q, List<Circle> rooms, List<Route> routes, int[] speeds, int lightUp, in Motion from, (Frame[] F, Burners[] B)? before, PlanKind kind, ref Best? best)
    {
        foreach (bool astern in q.Astern is bool a ? new[] { a } : new[] { false, true })
            foreach (var r in routes)
                foreach (int speed in speeds)
                    foreach (int bend in new[] { 25, 50, 100 })
                    {
                        if (astern && Flight.TopSpeed(q.Class, q.EngineHits) == 0) continue;
                        Trial(q, rooms, r, new Style(astern, bend, speed, lightUp), from, before, kind, ref best);
                    }
    }

    /// <summary>Brake to a stop first, then the best way from there. rule: m7-space-battle §7.4</summary>
    private void StopFirst(PlanRequest q, List<(long X, long Y)> points, List<Circle> rooms, ref Best? best)
    {
        var before = Halt(q);
        if (before.F.Length == 0) return;
        var from = before.F[^1].M;
        var routes = AllRoutes(q with { From = from }, points, rooms);
        Try(q, rooms, routes, new[] { 100, 75, 50 }, _p.LightUpTightDegrees, from, before, PlanKind.StopFirst, ref best);
    }

    private (Frame[] F, Burners[] B) Halt(PlanRequest q)
    {
        var f = new List<Frame>();
        var b = new List<Burners>();
        var m = q.From;
        var burn = q.Burners;
        burn.Main = false; burn.MainTicks = q.Burners.Main ? 0 : q.Burners.MainTicks;
        burn.Jets = true; burn.JetTicks = 0;
        while (m.Speed > 0 || m.W != 0)
        {
            var t = Flight.Brake(q.Class, m);
            Flight.Move(ref m, t, q.Class.TopSpeed);
            Flight.StopSwing(q.Class, ref m);
            burn.MainTicks++; burn.JetTicks++;
            f.Add(new Frame(m, t)); b.Add(burn);
        }
        return (f.ToArray(), b.ToArray());
    }

    /// <summary>Stop, then from corner to corner in straight lines. Exists wherever there is a gap. rule: m7-space-battle §7.4</summary>
    private void LastWay(PlanRequest q, List<(long X, long Y)> points, List<Circle> rooms, ref Best? best)
    {
        var before = q.From.Speed > 0 || q.From.W != 0 ? Halt(q) : (Array.Empty<Frame>(), Array.Empty<Burners>());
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
        long top = Flight.TopSpeed(c, q.EngineHits);
        if (style.Astern) top = top * _p.BackSpeedPercent / 100;
        _frames.Clear(); _burners.Clear();
        int lastBurn = -1, noseWish = m.H;
        long way = 0, slowest = long.MaxValue;
        int burns = 0;
        bool lit = burners.Main;
        var look = new Lookout(c, rooms, q.Movers, _scene.RadiusMm, _p);
        for (int k = 0; ; k++)
        {
            if (lead + k > limit) return;
            if (!pilot.Steer(m, out var thrust, out int nose)) break;
            Flight.Move(ref m, thrust, top);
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

        /// <summary>The place of the ship it met.</summary>
        public (long X, long Y)? Met { get; private set; }

        public Lookout(SpaceClass c, List<Circle> rooms, IReadOnlyList<Mover> movers, long field, SpaceParams p)
        {
            _c = c; _rooms = rooms; _field = field; _apart = p.ClearSpaceM * 1000L;
            foreach (var o in movers) if (!(o.Standing && o.Settled)) _movers.Add(o);
            _next = new int[rooms.Count + _movers.Count + 1];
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
                if (d < _apart + Math.Min(KeepOffMm, tick * 100)) { Met = (o.Xmm, o.Ymm); return false; }
                long clear = d - _apart - slide - Flight.Slide(_movers[j].Class, o.Speed);
                if (clear > KeepOffMm) { _next[n] = tick + (int)(clear / (2 * 4 * 16_800 + 1)); continue; } // both at the fastest speed there is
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
