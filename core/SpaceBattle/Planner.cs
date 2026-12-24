namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Flies an order ahead in several ways with the battle's own step and keeps the one that arrives soonest. The search flies one trial at a time, so that
/// the work of a tick can be counted and the rest goes on in the next one. rule: m7-space-battle §7
/// </summary>
internal sealed class Planner
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int LongestFlight = 9000; // 15 minutes
    private static readonly int[] Full = { 100 }, Slow = { 75, 50 }, FullAndSlow = { 100, 75, 50 }, AllBends = { 30, 50, 70 }, OneBend = { 50 };
    private static readonly int[] Waits = { 0, 100, 200, 300 }; // ticks a ship waits for another to pass
    private const int NoStop = -1;          // a trial that does not stop first
    private const int RingPercent = 3, WideRingPercent = 15;
    private const int PoorPercent = 130;    // a flight this much longer than the straight one is worth a second look
    private const int BoldPercent = 60;     // leaving the moving ships to the safe stop must be this much sooner
    private const int RockSpareMm = 1000;
    private const int LinesPerStep = 8;     // the work of a route: so many looks at a line and a circle count as one tick flown ahead
    public const int KeepOffMm = 10_000;    // a plan stays this much further from other ships than it must
    private const int ShortestPercent = 95; // no flight is shorter than this share of its route: corners are cut a little

    private readonly SpaceScene _scene;
    private readonly SpaceParams _p;
    private readonly List<Frame> _frames = new();
    private readonly List<Burners> _burners = new();
    private (Frame[] F, Burners[] B) _halt; // the way to a stop from where the ship is now, for the trials that stop first
    private (Search? S, int Tick, int Wait) _haltOf;

    public Planner(SpaceScene scene, SpaceParams p) { _scene = scene; _p = p; }

    /// <summary>Trial flights so far (for the report).</summary>
    public long Trials { get; private set; }
    /// <summary>Ticks flown ahead so far: the measure of the work. rule: m7-space-battle §7.4 (The work is shared out)</summary>
    public long Steps { get; private set; }

    /// <summary>A search for the way to the first of these goals that can be reached soonest.</summary>
    public Search Begin(PlanRequest q, PlanReason why = PlanReason.Order, bool onlyClear = false)
    {
        var s = new Search { Q = q, Rooms = Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = why, OnlyClear = onlyClear };
        s.Work = To(s, new[] { q.Points }).GetEnumerator();
        return s;
    }

    /// <summary>The ship has flown on since the last trials: the next ones start where it is now.</summary>
    public void Renew(Search s, PlanRequest q)
    {
        s.Q = q; s.Fresh = false;
        s.Rooms = Rooms(q.Class, q.Movers, q.From);
        if (s.Target is { } t) s.Target = q.Movers.First(m => m.Id == t.Id);
        if (s.Attack.Threat is { } e) s.Attack.Threat = q.Movers.FirstOrDefault(m => m.Id == e.Id);
    }

    /// <summary>Flies trials until this many ticks have been flown ahead, at least one trial. True when the search is over.</summary>
    public bool Run(Search s, long steps)
    {
        long until = Steps + steps;
        long trials = Trials;
        bool more;
        do more = s.Work.MoveNext(); while (more && Steps < until);
        s.Trials += (int)(Trials - trials);
        return !more;
    }

    /// <summary>The best plan, or null when there is no way now: the whole search at once.</summary>
    public Plan? Make(PlanRequest q)
    {
        var s = Begin(q);
        Run(s, long.MaxValue / 2);
        return s.Best?.Plan;
    }

    /// <summary>
    /// To the goal that is reached soonest. Other ships are flown round when that works; when it does not, or only by a very long way, the plan leaves the
    /// moving ones out and the safe stop holds the ship back when it comes to it. rule: m7-space-battle §6.3, §7.4, §7.5
    /// </summary>
    public IEnumerable<bool> To(Search s, IReadOnlyList<IReadOnlyList<(long X, long Y)>> goals)
    {
        var all = new List<List<(long X, long Y)>>();
        foreach (var g in goals)
        {
            var points = new List<(long X, long Y)>(g);
            points[^1] = FreePlace(s.Q.Class, points[^1], s.Q.Movers, s.Q.From);
            all.Add(points);
        }
        foreach (var w in Ways(s, all)) yield return w;
        if (!s.OnlyClear && (s.Best == null || Cost(s) > s.Poor) && s.Q.Movers.Any(o => !o.Standing))
        {
            s.Bold = true;
            foreach (var w in Ways(s, all)) yield return w;
            s.Bold = false;
        }
    }

    private IEnumerable<bool> Ways(Search s, List<List<(long X, long Y)>> goals)
    {
        s.InTheWay = null; s.Poor = long.MaxValue;
        if (!s.Q.OnlyLastWay)
        {
            var routes = goals.Select(g => AllRoutes(s.Q.From, g, s.Rooms)).ToList();
            goals = goals.Where((_, i) => routes[i].Count > 0).ToList();
            routes.RemoveAll(r => r.Count == 0);
            if (goals.Count == 0) yield break;
            foreach (var r in routes)
                foreach (var w in Try(s, r, Full, AllBends, _p.LightUpDegrees, NoStop, PlanKind.Normal)) yield return w;
            var q = s.Q;
            // a goal inside the slide: stopping first may well be the soonest
            bool close = SpaceMath.Length(goals[0][0].X - q.From.Xmm, goals[0][0].Y - q.From.Ymm) < 2 * Flight.Slide(q.Class, q.From.Speed);
            // so does a way that takes much longer than the distance asks for
            s.Poor = Routes.Length(q.From.Xmm, q.From.Ymm, routes[0][0]) * 1000 / q.Class.TopSpeed * PoorPercent / 100 + 2 * (q.Class.BurnTicks + q.Class.QuarterTicks);
            bool poor = Poor(s);
            for (int g = 0; g < goals.Count && (g == 0 || s.Best == null); g++)
            {
                if (poor && s.InTheWay is { } met) foreach (var w in GiveWay(s, goals[g], routes[g], met)) yield return w;
                if (s.Q.From.Speed > 0 && (close || poor)) foreach (var w in StopFirst(s, goals[g], 0, PlanKind.StopFirst)) yield return w;
                if (Poor(s)) foreach (var w in Try(s, routes[g], Full, AllBends, _p.LightUpTightDegrees, NoStop, PlanKind.TightLightUp)) yield return w;
                if (s.Best == null) foreach (var w in Try(s, routes[g], Slow, AllBends, _p.LightUpTightDegrees, NoStop, PlanKind.Slower)) yield return w;
            }
        }
        // the last way flies bow first: a ship that was told to back keeps its poor way, it does not turn round. rule: m7-space-battle §8 (Back)
        for (int g = 0; g < goals.Count && (g == 0 ? s.Best == null || Poor(s) && s.SternFirst != true : s.Best == null); g++)
            foreach (var w in LastWay(s, goals[g])) yield return w;
    }

    private static bool Poor(Search s) => s.Best == null || Cost(s) > s.Poor;

    /// <summary>What is still to fly of the best flight found.</summary>
    private static long Cost(Search s) => s.Best!.Cost - (s.Q.Tick - s.Best.Plan.Start);

    /// <summary>
    /// Another ship is in the way: fly round the place where they would meet, fly slower, move off from it first, or stop and let it pass; the soonest wins. rule: m7-space-battle §7.5
    /// </summary>
    private IEnumerable<bool> GiveWay(Search s, List<(long X, long Y)> points, List<Route> routes, (long X, long Y) met)
    {
        var from = s.Q.From;
        long d = SpaceMath.Length(met.X - from.Xmm, met.Y - from.Ymm), wide = _p.ClearSpaceM * 1000L + 2 * KeepOffMm;
        if (d > wide / 2)
        {
            var round = new Circle(met.X, met.Y, Math.Min(d, wide));
            foreach (var w in Try(s, AllRoutes(from, points, new List<Circle>(s.Rooms) { round }), Full, OneBend, _p.LightUpDegrees, NoStop, PlanKind.GiveWay, round)) yield return w;
        }
        foreach (var w in Try(s, routes, Slow, OneBend, _p.LightUpDegrees, NoStop, PlanKind.GiveWay)) yield return w;
        if (d < wide * 3 / 2)
        {
            // close by: first some way off from it, for room to turn in
            var off = new List<(long X, long Y)>(points);
            off.Insert(0, (from.Xmm + (from.Xmm - met.X) * wide / 3 / d, from.Ymm + (from.Ymm - met.Y) * wide / 3 / d));
            foreach (var w in Try(s, AllRoutes(from, off, s.Rooms), Full, OneBend, _p.LightUpDegrees, NoStop, PlanKind.GiveWay)) yield return w;
        }
        foreach (int wait in Waits)
            foreach (var w in StopFirst(s, points, wait, PlanKind.GiveWay)) yield return w;
    }

    // ---- places and ways

    /// <summary>The rooms the ship's middle must stay out of: rocks, and places where other ships lie or will come to lie. rule: m7-space-battle §6.1, §6.2</summary>
    public List<Circle> Rooms(SpaceClass c, IReadOnlyList<Mover> movers, in Motion from)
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
    private List<Route> AllRoutes(in Motion from, List<(long X, long Y)> points, List<Circle> rooms)
    {
        var result = new List<Route>();
        long lines = 0;
        foreach (int ring in new[] { RingPercent, WideRingPercent })
        {
            var legs = new List<List<Route>>();
            long x = from.Xmm, y = from.Ymm;
            foreach (var (px, py) in points)
            {
                var r = Routes.Find(x, y, px, py, rooms, _scene.RadiusMm - 1000, ring, ref lines);
                if (r.Count == 0) { legs.Clear(); break; }
                legs.Add(r); x = px; y = py;
            }
            if (legs.Count == 0) continue;
            int choice = Math.Max(0, legs.FindIndex(l => l.Count > 1));
            foreach (var first in legs[choice])
                result.Add(Join(legs.Select((l, i) => i == choice ? first : l[0])));
            if (legs.All(l => l.All(r => r.Last == 0))) break; // open water: the ring makes no difference
        }
        Steps += lines * rooms.Count / LinesPerStep;
        return result;
    }

    private static Route Join(IEnumerable<Route> legs)
    {
        var l = legs.ToList();
        return l.Count == 1 ? l[0] : new Route(l.SelectMany(r => r.X).ToArray(), l.SelectMany(r => r.Y).ToArray(), l.SelectMany(r => r.Hard).ToArray());
    }

    // ---- trials

    private IEnumerable<bool> Try(Search s, List<Route> routes, int[] speeds, int[] bends, int lightUp, int wait, PlanKind kind, Circle? round = null)
    {
        foreach (bool astern in s.SternFirst is bool a ? new[] { a } : new[] { false, true })
            foreach (var r in routes)
                foreach (int speed in speeds)
                    foreach (int bend in bends)
                    {
                        if (astern && Flight.TopSpeed(s.Q.Class, s.Q.EngineHits) == 0) continue;
                        if (Trial(s, r, new Style(astern, bend, speed, lightUp), wait, kind, round)) yield return true;
                    }
    }

    /// <summary>Brake to a stop first, wait if asked to, then the best way from there. rule: m7-space-battle §7.4</summary>
    private IEnumerable<bool> StopFirst(Search s, List<(long X, long Y)> points, int wait, PlanKind kind)
    {
        var before = Halt(s, wait);
        if (before.F.Length == 0) yield break;
        var look = new Lookout(s.Q.Class, s.Rooms, Movers(s), s.Q.From, _scene.RadiusMm, _p);
        for (int k = 0; k < before.F.Length; k++) if (!look.Safe(before.F[k].M, k + 1)) yield break; // somebody comes too close while it stops and waits
        var routes = AllRoutes(before.F[^1].M, points, s.Rooms);
        bool give = kind == PlanKind.GiveWay;
        foreach (var w in Try(s, routes, give || s.Best != null ? Full : FullAndSlow, give || s.Best != null ? OneBend : AllBends, give ? _p.LightUpDegrees : _p.LightUpTightDegrees, wait, kind)) yield return w;
    }

    private (Frame[] F, Burners[] B) Halt(Search s, int wait)
    {
        if (_haltOf == (s, s.Q.Tick, wait)) return _halt;
        var q = s.Q;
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
        Steps += f.Count;
        _haltOf = (s, s.Q.Tick, wait);
        return _halt = (f.ToArray(), b.ToArray());
    }

    /// <summary>Only the braking to a stop, for a ship that has no way yet.</summary>
    public Plan Stop(Search s)
    {
        var (f, b) = Halt(s, 0);
        return new Plan
        {
            Frames = f, Burners = b, Start = s.Q.Tick, LastBurn = Array.FindLastIndex(f, x => x.T.Main != 0), Astern = false, Kind = PlanKind.StopFirst,
            GoalX = f[^1].M.Xmm, GoalY = f[^1].M.Ymm, Bold = true,
        };
    }

    /// <summary>Stop, then from corner to corner in straight lines. Exists wherever there is a gap. rule: m7-space-battle §7.4</summary>
    private IEnumerable<bool> LastWay(Search s, List<(long X, long Y)> points)
    {
        bool moves = s.Q.From.Speed > 0 || s.Q.From.W != 0;
        foreach (var r in AllRoutes(moves ? Halt(s, 0).F[^1].M : s.Q.From, points, s.Rooms))
            if (Trial(s, r, new Style(false, 100, 100, _p.LightUpDegrees) { CornerByCorner = true }, 0, PlanKind.LastWay)) yield return true;
    }

    private static IReadOnlyList<Mover> Movers(Search s) => s.Bold ? s.Q.Movers.Where(o => o.Standing).ToList() : s.Q.Movers;

    /// <summary>The longest flight that could still beat the best one.</summary>
    private long Limit(Search s) => s.Best == null ? LongestFlight
        : s.Bold && !s.Best.Plan.Bold ? Cost(s) * BoldPercent / 100
        : s.Fresh ? s.Best.Cost * 100L / (100 - _p.TieTicksPercent) + 1
        : Cost(s) * (100 - _p.TieTicksPercent) / 100;

    /// <summary>
    /// Of two that arrive at much the same time the calmer flight wins: fewer burns, then less slowing down, then the shorter way. A way that is flown
    /// already is only left for one that is clearly sooner. rule: m7-space-battle §7.4
    /// </summary>
    private bool Better(Search s, int cost, int burns, long slowest, long way)
    {
        if (s.Best is not { } b) return true;
        if (!s.Fresh || s.Bold && !b.Plan.Bold) return cost < Limit(s);
        bool tie = Math.Abs((long)cost - b.Cost) * 100 <= (long)Math.Min(cost, b.Cost) * _p.TieTicksPercent;
        bool calmer = burns != b.Burns ? burns < b.Burns : slowest / 100_000 != b.Slowest / 100_000 ? slowest > b.Slowest : way < b.Way;
        return tie ? calmer : cost < b.Cost;
    }

    /// <summary>Flies one way ahead and keeps it when it is the best so far. False when it was not worth flying at all.</summary>
    private bool Trial(Search s, Route route, Style style, int wait, PlanKind kind, Circle? round = null)
    {
        var q = s.Q;
        var c = q.Class;
        (Frame[] F, Burners[] B)? before = wait == NoStop || style.CornerByCorner && q.From.Speed == 0 && q.From.W == 0 ? null : Halt(s, wait);
        int lead = before?.F.Length ?? 0;
        var m = lead > 0 ? before!.Value.F[^1].M : q.From;
        long top = Flight.TopSpeed(c, q.EngineHits), topAstern = top * _p.BackSpeedPercent / 100; // rule: m7-space-battle §4.5
        // no use flying on once the best is beaten in time by more than the margins
        long far = Routes.Length(m.Xmm, m.Ymm, route) * 1000 / (c.TopSpeed * style.SpeedPercent / 100 * (style.Astern ? _p.BackSpeedPercent : 100) / 100);
        long most = Limit(s), limit = Math.Min(most, style.CornerByCorner ? LongestFlight : Math.Min(LongestFlight, lead + far * 3 / 2 + 4 * c.BurnTicks + 3 * c.QuarterTicks));
        int margin = style.Astern && s.SternFirst == null ? 100 + _p.BackwardMarginPercent : 100;
        if (s.Best != null && (lead + far * ShortestPercent / 100) * margin / 100 > most) return false;
        Trials++;
        var burners = lead > 0 ? before!.Value.B[^1] : q.Burners;
        var pilot = new Pilot(c, _p, q.EngineHits, route, style, m, burners);
        _frames.Clear(); _burners.Clear();
        int lastBurn = -1, noseWish = m.H;
        long way = 0, slowest = long.MaxValue;
        int burns = 0;
        bool lit = burners.Main;
        var look = new Lookout(c, round is { } more ? new List<Circle>(s.Rooms) { more } : s.Rooms, Movers(s), q.From, _scene.RadiusMm, _p);
        for (int k = 0; ; k++)
        {
            if (lead + k > limit) return true;
            Steps++;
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
            if (!look.Safe(m, lead + k + 1)) { s.InTheWay ??= look.Met; return true; }
            _frames.Add(new Frame(m, thrust)); _burners.Add(pilot.B);
        }
        if (_frames.Count == 0 && lead == 0) { _frames.Add(new Frame(m, Thrust.None)); _burners.Add(pilot.B); }
        int arrive = lead + _frames.Count;
        if (q.Facing is int facing) arrive = Math.Max(arrive, lead + lastBurn + 1 + SwingTicks(c, lastBurn >= 0 ? _frames[lastBurn].M : m, facing));
        int cost = arrive * margin / 100; // stern first pays a margin. rule: m7-space-battle §7.4
        if (!Better(s, cost, burns, slowest, way)) return true;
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
        var goal = (X: route.X[^1], Y: route.Y[^1]);
        s.Best = new Found(new Plan
        {
            Frames = frames, Burners = lights, Start = q.Tick, LastBurn = lastBurn < 0 ? -1 : lead + lastBurn, Astern = style.Astern, Kind = kind,
            GoalX = goal.X, GoalY = goal.Y, Bold = s.Bold,
        }, cost, burns, slowest, way) { Side = s.Attack.PassSide };
        s.Fresh = true;
        return true;
    }

    // ---- the attack of a side-on ship

    private const int RoundTicks = 1200;       // the flight round a target is laid out this far ahead: two minutes
    private static readonly int[] Wide = { 130, 170 }; // percent of good range: ways round that are tried when none in range is free
    private const int CrawlPercent = 25;       // of top speed: slower than this a ship may change sides as it likes
    private const int WorthLeaving = 300;      // a ship that stands and fights leaves by a way that is free for half a minute at least
    private const int ShortestRound = 60;      // a flight that is blocked sooner is no flight; any other may be laid out on before its end
    private const int FlankScore = 5, DarkScore = 10; // for each half second with the flank on the target, under burn and in the dark: it glides where it can

    /// <summary>
    /// Round the target: glide past with the flank on it, burn round, glide again, without a stop. Flown ahead on either side, at three distances, and with
    /// a turn back to the other side when rocks, the edge or another ship are in the way; the flight with the most time on the target wins. Nothing is found when
    /// all are blocked soon. The side it was on before is the attack's PassSide: +1 has the target to starboard, -1 to port, 0 no side yet. rule: m7-space-battle §10.3
    /// </summary>
    public IEnumerable<bool> Round(Search s, bool stands)
    {
        int side = s.Attack.PassSide;
        int[] near = { _p.PassPercent, _p.PassNearPercent, _p.PassFarPercent };
        bool free = false; // a way that nothing blocks for the whole time

        // the first time the better side; after that it stays on its side as long as that way is free, and turns back only when it is not. From a crawl both
        // sides cost the same: then the way counts to which its nose already points
        bool crawls = side == 0 || Crawls(s.Q);
        int least = stands ? WorthLeaving : ShortestRound;
        if (s.Attack.Flow != 0) side = s.Attack.Flow; else if (side == 0) side = 1;
        if (s.Attack.Flow != 0) crawls = false;
        foreach (var (to, back, only) in crawls ? new[] { (side, 0, false), (-side, 0, false), (side, 1, true), (side, 2, true) } : new[] { (side, 0, false), (side, 1, true), (side, 2, true), (-side, 0, true) })
        {
            if (only && free) break;
            foreach (int share in near) { free |= RoundTrial(s, new Rounder(s.Q.Class, _p, s.Q.EngineHits, to, share, back, s.Q.Burners), least); yield return true; }
        }
        // boxed in: any wide way round is better than a stop
        if (s.Best == null)
            foreach (int to in new[] { side, -side })
                foreach (int share in Wide) { RoundTrial(s, new Rounder(s.Q.Class, _p, s.Q.EngineHits, to, share, 0, s.Q.Burners), least); yield return true; }
    }

    public static bool Crawls(in PlanRequest q) => q.From.Speed * 100 < Flight.TopSpeed(q.Class, q.EngineHits) * CrawlPercent;

    /// <summary>
    /// Flies one way round and keeps it when it is the best so far. What counts: the ticks with the flank on the target, in good range, in clear sight and
    /// at more than half of top speed. True when nothing blocks it for the whole time.
    /// </summary>
    private bool RoundTrial(Search s, Rounder helm, int least)
    {
        Trials++;
        var q = s.Q;
        var c = q.Class;
        var m = q.From;
        var target = s.Target!;
        long top = Flight.TopSpeed(c, q.EngineHits), score = 0;
        var look = new Lookout(c, s.Rooms, q.Movers, q.From, _scene.RadiusMm, _p);
        _frames.Clear(); _burners.Clear();
        int to = helm.Side, turnBack = -1, k = 0;
        for (; k < RoundTicks; k++)
        {
            Steps++;
            helm.Steer(m, target.At(k), out var thrust, out int nose);
            Flight.Move(ref m, thrust, top);
            Flight.Swing(c, ref m, nose);
            if (!look.Safe(m, k + 1)) break;
            _frames.Add(new Frame(m, thrust)); _burners.Add(helm.B);
            if (helm.Side != to && turnBack < 0) turnBack = k;
            if (k % 5 != 0 || m.Speed < c.TopSpeed / 2) continue;
            var t = target.At(k + 1);
            long dx = t.Xmm - m.Xmm, dy = t.Ymm - m.Ymm;
            if (SpaceMath.Length(dx, dy) > c.GoodRangeMm) continue;
            int off = Math.Abs(SpaceMath.Delta(m.H, SpaceMath.Direction(dx, dy)));
            if (off >= SpaceMath.QuarterTurn / 2 && off <= SpaceMath.QuarterTurn * 3 / 2 && Routes.Clear(m.Xmm, m.Ymm, t.Xmm, t.Ymm, _scene.RockCircles)) score += thrust.Main == 0 && thrust.Jet == 0 ? DarkScore : FlankScore;
        }
        if (k < least || least > ShortestRound && score == 0) return false; // it leaves only for a way with the flank on the target and at more than half of top speed
        bool free = k == RoundTicks && score > 0;
        score += k;
        if (s.Best != null && score <= (s.Fresh ? s.Best.Score : s.Best.Score * (100 + _p.TieTicksPercent) / 100)) return free;
        s.Best = new Found(new Plan
        {
            Frames = _frames.ToArray(), Burners = _burners.ToArray(), Start = q.Tick, LastBurn = _frames.FindLastIndex(f => f.T.Main != 0), Astern = false,
            Kind = PlanKind.Normal, GoalX = _frames[^1].M.Xmm, GoalY = _frames[^1].M.Ymm, TurnBack = turnBack,
        }, k, 0, 0, 0) { Side = to, Score = score };
        s.Fresh = true;
        return free;
    }

    // ---- the attack of a bow-on ship

    private const int PressTicks = 300;        // laid out this far ahead: half a minute
    private const int ShortestPress = 40;      // blocked sooner than this it is no flight

    /// <summary>Presses on or backs away with the nose on the target. 1 = laid out, 0 = it is well where it lies, -1 = blocked. rule: m7-space-battle §10.3</summary>
    public int Press(Search s)
    {
        Trials++;
        var q = s.Q;
        var c = q.Class;
        var m = q.From;
        var target = s.Target!;
        var helm = new Presser(c, _p, q.EngineHits, q.Burners);
        long top = Flight.TopSpeed(c, q.EngineHits), topAstern = top * _p.BackSpeedPercent / 100;
        var look = new Lookout(c, s.Rooms, q.Movers, q.From, _scene.RadiusMm, _p);
        _frames.Clear(); _burners.Clear();
        int k = 0, moved = -1;
        for (; k < PressTicks; k++)
        {
            Steps++;
            helm.Steer(m, target.At(k), out var thrust, out int nose);
            Flight.Move(ref m, thrust, thrust.Main < 0 ? topAstern : top);
            Flight.Swing(c, ref m, nose);
            if (!look.Safe(m, k + 1)) break;
            _frames.Add(new Frame(m, thrust)); _burners.Add(helm.B);
            if (m.Speed > 0 || helm.B.Main) moved = k;
        }
        if (moved < 0) return k < PressTicks ? -1 : 0;
        if (k < ShortestPress) return -1;
        // nothing left to fly at the end: it rests there
        int n = k == PressTicks ? moved + 1 : k;
        var frames = _frames.GetRange(0, n).ToArray();
        s.Best = new Found(new Plan
        {
            Frames = frames, Burners = _burners.GetRange(0, n).ToArray(), Start = q.Tick, LastBurn = -1, Astern = false, Kind = PlanKind.Normal,
            GoalX = frames[^1].M.Xmm, GoalY = frames[^1].M.Ymm,
        }, n, 0, 0, 0);
        s.Fresh = true;
        return 1;
    }

    // ---- an escort

    private const int EscortTicks = 300;       // laid out this far ahead: half a minute

    /// <summary>Flies beside the friend. 1 = laid out, 0 = it is well where it lies, -1 = blocked. rule: m7-space-battle §8 (Escort)</summary>
    public int Escort(Search s, int bearing)
    {
        Trials++;
        var q = s.Q;
        var c = q.Class;
        var m = q.From;
        Mover friend = s.Target!;
        Mover? threat = s.Attack.Threat;
        var helm = new Escorter(c, _p, q.EngineHits, bearing, q.Burners);
        long top = Flight.TopSpeed(c, q.EngineHits);
        var look = new Lookout(c, s.Rooms, q.Movers, q.From, _scene.RadiusMm, _p);
        _frames.Clear(); _burners.Clear();
        int k = 0, moved = -1;
        for (; k < EscortTicks; k++)
        {
            Steps++;
            helm.Steer(m, friend.At(k), threat?.At(k), out var thrust, out int nose);
            Flight.Move(ref m, thrust, top);
            Flight.Swing(c, ref m, nose);
            if (!look.Safe(m, k + 1)) break;
            _frames.Add(new Frame(m, thrust)); _burners.Add(helm.B);
            if (m.Speed > 0 || helm.B.Main) moved = k;
        }
        if (moved < 0 && k == EscortTicks) return 0;
        if (k < ShortestPress) return -1;
        int n = k == EscortTicks ? moved + 1 : k;
        var frames = _frames.GetRange(0, n).ToArray();
        s.Best = new Found(new Plan
        {
            Frames = frames, Burners = _burners.GetRange(0, n).ToArray(), Start = q.Tick, LastBurn = Array.FindLastIndex(frames, f => f.T.Main != 0), Astern = false, Kind = PlanKind.Normal,
            GoalX = frames[^1].M.Xmm, GoalY = frames[^1].M.Ymm,
        }, n, 0, 0, 0);
        s.Fresh = true;
        return 1;
    }

    private static int SwingTicks(SpaceClass c, Motion m, int to)
    {
        int n = 0;
        while ((m.H != to || m.W != 0) && n < 5000) { Flight.Swing(c, ref m, to); n++; }
        return n;
    }
}
