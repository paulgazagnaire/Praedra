using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Flies an order ahead in several ways with the battle's own step and keeps the one that arrives soonest. The search flies one trial at a time, so that
/// the work of a tick can be counted and the rest goes on in the next one. rule: m7-space-battle §7
/// </summary>
internal sealed class Planner
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int LongestFlight = 40_000; // a stop for safety only: across the field stern first with one engine hit left takes less. rule: m7-space-battle §Numbers (in the code)
    private static readonly int[] Full = { 100 }, Slow = { 75, 50 }, FullAndSlow = { 100, 75, 50 }, AllBends = { 30, 50, 70 }, OneBend = { 50 };
    private static readonly int[] Waits = { 0, 100, 200, 300 }; // ticks a ship waits for another to pass
    private static readonly int[] NoWait = { 0 };
    private static readonly bool[] BothEnds = { false, true }; // bow first, stern first
    private const int MostHoles = 8;        // so many places without a way to them are passed over,
    private const long HoleMm = 100_000;    // each with everything this near to it
    private const int NoStop = -1;          // a trial that does not stop first
    private const int AnyWayTurns = 4;      // a ship that has no way after so many ticks takes any,
    private const long UpToStepMm = 50_000; // how closely it goes up to a ship that shuts off its way
    private const int FirstRoutes = 2;      // on so many of the shortest routes
    private const int RingPercent = 3, WideRingPercent = 15;
    private const int PoorPercent = 130;    // a flight this much longer than the straight one is worth a second look
    private const int BoldPercent = 60;     // leaving the moving ships to the safe stop must be this much sooner
    public const int RockSpareMm = 1000;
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

    /// <summary>A search for the way on from a plan. rule: m7-space-battle §7.7</summary>
    public Search Onward(PlanRequest q, Plan on, bool rests)
    {
        var s = new Search { Q = q, Rooms = Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = PlanReason.Onward, On = on, To = q.PlansTo, Rests = rests };
        // past the waypoint in full flight only when that is no detour: else it stops there and flies on
        if (!rests && AllRoutes(s, new Motion { X = q.Points[0].X * 1000, Y = q.Points[0].Y * 1000 }, new List<(long X, long Y)> { q.Points[1] }, s.Rooms) is { Count: > 0 } leg)
            s.NotAfter = on.PassedAt(q.PlansTo - 1) + PoorTicks(q.Class, q.Points[0], leg[0]);
        s.Work = To(s, new[] { q.Points }).GetEnumerator();
        return s;
    }

    /// <summary>A flight that takes longer than this is a poor one: there may be a much shorter one.</summary>
    private static long PoorTicks(SpaceClass c, (long X, long Y) from, Route r) => Routes.Length(from.X, from.Y, r) * 1000 / c.TopSpeed * PoorPercent / 100 + 2 * (c.BurnTicks + c.QuarterTicks);

    /// <summary>A search for a way out of a friend's way: to the first of these places that has one, clear of everybody. rule: m7-space-battle §10.8</summary>
    public Search Yield(PlanRequest q, PlanReason why, params (long X, long Y)[] places)
    {
        var s = new Search { Q = q, Rooms = Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = why, Yields = true };
        s.Work = ToOneOf(s, places).GetEnumerator();
        return s;
    }

    private IEnumerable<bool> ToOneOf(Search s, (long X, long Y)[] places)
    {
        foreach (var p in places)
        {
            foreach (var w in To(s, new[] { new[] { p } })) yield return w;
            if (s.Best != null) yield break;
        }
    }

    /// <summary>The ship has flown on since the last trials: the next ones start where it is now.</summary>
    public void Renew(Search s, PlanRequest q)
    {
        s.Q = q; s.Fresh = false;
        s.Rooms = Rooms(q.Class, q.Movers, q.From);
        if (s.Target is { } t) s.Target = q.Movers.First(m => m.Id == t.Id);
        if (q.Threat != null || s.Attack.Threat != null) s.Attack.Threat = q.Threat;
    }

    /// <summary>Flies trials until this many ticks have been flown ahead, at least one trial. True when the search is over.</summary>
    public bool Run(Search s, long steps)
    {
        long until = Steps + steps;
        long trials = Trials;
        bool more;
        s.Turns++;
        do more = s.Work.MoveNext(); while (more && Steps < until);
        s.Trials += (int)(Trials - trials);
        return !more;
    }

    /// <summary>
    /// Flies one piece of a plan again, from a place close by: as it was, else with other bends or slower, else with its corners laid out anew from here. Null
    /// when that is not free either.
    /// rule: m7-space-battle §17.3
    /// </summary>
    public Found? Again(PlanRequest q, Piece p)
    {
        // it may use the room to spare that it was laid out with: a few metres further on it comes a little nearer to a rock
        var s = new Search { Q = q, Rooms = Rooms(q.Class, q.Movers, q.From, false), Bold = p.Bold, NoSpare = true };
        Trial(s, p.Route, p.Style, p.Wait, p.Kind, p.Round);
        if (s.Best == null) Bends(p.Route);
        // a flight that stops first has its route from where it has stopped
        var from = p.Wait >= 0 && (p.Style.CornerByCorner || p.Kind != PlanKind.Normal) && (q.From.Speed > 0 || q.From.W != 0) ? Halt(s, Math.Max(0, p.Wait)).F[^1].M : q.From;
        if (s.Best == null && AllRoutes(s, from, q.Points.ToList(), s.Rooms).Where(r => r.Last == p.Route.Last).OrderBy(r => Between(r, p.Route)).FirstOrDefault() is { } like) Bends(like);
        return s.Best;

        void Bends(Route r)
        {
            foreach (int speed in new[] { p.Style.SpeedPercent, Slow[0] })
                foreach (int bend in p.Style.CornerByCorner ? new[] { p.Style.BendPercent } : AllBends)
                    if (s.Best == null) Trial(s, r, p.Style with { BendPercent = bend, SpeedPercent = Math.Min(speed, p.Style.SpeedPercent) }, p.Wait, p.Kind, p.Round);
        }
    }

    /// <summary>How far the corners of two routes with equally many lie apart, all together.</summary>
    private static long Between(Route a, Route b)
    {
        long sum = 0;
        for (int i = 0; i <= a.Last; i++) sum += SpaceMath.Length(a.X[i] - b.X[i], a.Y[i] - b.Y[i]);
        return sum;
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
            for (int i = 0; i < points.Count; i++) points[i] = FreePlace(s.Q.Class, points[i], s.Q.Movers, s.Q.From);
            if (points.Count == 1 && goals.Count == 1 && !s.Yields && !s.OnlyClear && AllRoutes(s, s.Q.From, points, s.Rooms).Count == 0 && UpTo(s, points[0]) is { } place) points[0] = place;
            all.Add(points);
        }
        bool looked = false;
        // first under way all the time, then turning on the spot where the ship may; each time past the others, then boldly
        foreach (bool rolls in _p.WayPercent > 0 ? s.Q.MaySpin ? RollsThenSpins : RollsOnly : SpinsOnly)
        {
            if (!rolls && s.Best != null && (s.Q.KeepsWay || !s.Yields && !Poor(s))) yield break;
            s.Rolls = rolls;
            foreach (var w in Ways(s, all))
            {
                yield return w;
                if (looked || s.Best != null || s.Turns <= AnyWayTurns || !s.Q.MaySpin || s.OnlyClear || s.Yields) continue;
                looked = true;
                foreach (var x in AnyWay(s, all)) yield return x;
            }
            if (s.OnlyClear || s.Yields || !Poor(s) || s.Q.Movers.All(o => o.Standing)) continue;
            s.Bold = true;
            foreach (var w in Ways(s, all)) yield return w;
            s.Bold = false;
        }
    }

    private static readonly bool[] RollsThenSpins = { true, false }, RollsOnly = { true }, SpinsOnly = { false };

    private IEnumerable<bool> Ways(Search s, List<List<(long X, long Y)>> goals)
    {
        s.InTheWay = null; s.Poor = long.MaxValue;
        if (!s.Q.OnlyLastWay)
        {
            var routes = goals.Select(g => AllRoutes(s, s.Q.From, g, s.Rooms)).ToList();
            goals = goals.Where((_, i) => routes[i].Count > 0).ToList();
            routes.RemoveAll(r => r.Count == 0);
            if (goals.Count == 0) yield break;
            foreach (var r in routes)
                foreach (var w in Try(s, r, Full, AllBends, _p.LightUpDegrees, NoStop, PlanKind.Normal)) yield return w;
            // a bend between rocks that is too tight at full speed: slower, but not stern first all the way
            for (int g = 0; g < goals.Count && SternOnly(s); g++)
                foreach (var w in Try(s, routes[g].Where(r => r.Last > 0).ToList(), Slow, OneBend, _p.LightUpDegrees, NoStop, PlanKind.Slower, slowBends: true)) yield return w;
            var q = s.Q;
            // a goal inside the slide: stopping first may well be the soonest
            bool close = SpaceMath.Length(goals[0][0].X - q.From.Xmm, goals[0][0].Y - q.From.Ymm) < 2 * Flight.Slide(q.Class, q.From.Speed);
            // so does a way that takes much longer than the distance asks for
            s.Poor = PoorTicks(q.Class, (q.From.Xmm, q.From.Ymm), routes[0][0]);
            bool poor = Poor(s);
            for (int g = 0; g < goals.Count && (g == 0 || Nothing(s)); g++)
            {
                if (poor && s.InTheWay is { } met) foreach (var w in GiveWay(s, goals[g], routes[g], met)) yield return w;
                if (s.Q.From.Speed > 0 && (close || poor)) foreach (var w in StopFirst(s, goals[g], 0, PlanKind.StopFirst)) yield return w;
                if (Poor(s)) foreach (var w in Try(s, routes[g], Full, AllBends, _p.LightUpTightDegrees, NoStop, PlanKind.TightLightUp)) yield return w;
                if (SternOnly(s)) foreach (var w in Try(s, routes[g], Slow, AllBends, _p.LightUpTightDegrees, NoStop, PlanKind.Slower)) yield return w;
            }
        }
        if (s.Rolls && !s.Q.OnlyLastWay) yield break;
        for (int g = 0; g < goals.Count && (g == 0 ? Poor(s) || s.Yields : Nothing(s)); g++)
            foreach (var w in LastWay(s, goals[g])) yield return w;
    }

    /// <summary>
    /// Ships that lie still shut off the way to the place: up to the first of them, on the shortest way there is among the rocks. Null when it lies right ahead.
    /// rule: m7-space-battle §7.5
    /// </summary>
    private (long X, long Y)? UpTo(Search s, (long X, long Y) goal)
    {
        var (c, from) = (s.Q.Class, s.Q.From);
        var ways = AllRoutes(null, from, new List<(long X, long Y)> { goal }, Rooms(c, Array.Empty<Mover>(), from));
        if (ways.Count == 0) return null;
        long room = _p.ClearSpaceM * 1000L + 2 * KeepOffMm + _p.ArriveM * 1000L, x = from.Xmm, y = from.Ymm;
        (long X, long Y)? last = null;
        for (int i = 0; i <= ways[0].Last; i++)
        {
            long dx = ways[0].X[i] - x, dy = ways[0].Y[i] - y, d = SpaceMath.Length(dx, dy);
            for (long k = 0; k <= d; k += UpToStepMm)
            {
                var at = (X: x + dx * k / Math.Max(1, d), Y: y + dy * k / Math.Max(1, d));
                foreach (var o in s.Q.Movers)
                    if (o.Settled && SpaceMath.Length(at.X - o.Rest.Xmm, at.Y - o.Rest.Ymm) < room) { if (last != null) s.ShutBy = o.Id; return last; }
                last = at;
            }
            (x, y) = (ways[0].X[i], ways[0].Y[i]);
        }
        return null;
    }

    /// <summary>
    /// Nothing after half a second: the plain ways without the ships that move, then the last way, so that the ship has a way to fly while it looks for a better one.
    /// rule: m7-space-battle §7.4, §7.9
    /// </summary>
    private IEnumerable<bool> AnyWay(Search s, List<List<(long X, long Y)>> goals)
    {
        var (bold, met) = (s.Bold, s.InTheWay);
        bool alone = s.Q.Movers.All(o => o.Standing);
        for (int g = 0; g < goals.Count && s.Best == null; g++)
        {
            s.Bold = !alone;
            if (!alone) foreach (var w in Try(s, AllRoutes(s, s.Q.From, goals[g], s.Rooms).Take(FirstRoutes), Full, AllBends, _p.LightUpDegrees, NoStop, PlanKind.Normal)) yield return w;
            s.Bold = false;
            if (s.Best == null) foreach (var w in LastWay(s, goals[g], true)) yield return w;
            s.Bold = !alone;
            if (s.Best == null && !alone) foreach (var w in LastWay(s, goals[g], true)) yield return w;
        }
        (s.Bold, s.InTheWay) = (bold, met);
    }

    /// <summary>No way found yet, or only one that is flown stern first all the way.</summary>
    private static bool SternOnly(Search s) => Nothing(s) || s.Best!.Plan.Astern && s.SternFirst == null;

    private static bool Poor(Search s) => Nothing(s) || Cost(s) > s.Poor;

    /// <summary>No way yet, or one that leaves the ships that move to the safe stop while it still looks for one that keeps clear of them.</summary>
    private static bool Nothing(Search s) => s.Best == null || s.Best.Plan.Bold && !s.Bold;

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
            foreach (var w in Try(s, AllRoutes(s, from, points, new List<Circle>(s.Rooms) { round }), Full, OneBend, _p.LightUpDegrees, NoStop, PlanKind.GiveWay, round)) yield return w;
        }
        foreach (var w in Try(s, routes, Slow, OneBend, _p.LightUpDegrees, NoStop, PlanKind.GiveWay)) yield return w;
        if (d < wide * 3 / 2)
        {
            // close by: first some way off from it, for room to turn in
            var off = new List<(long X, long Y)>(points);
            off.Insert(0, (from.Xmm + (from.Xmm - met.X) * wide / 3 / d, from.Ymm + (from.Ymm - met.Y) * wide / 3 / d));
            foreach (var w in Try(s, AllRoutes(s, from, off, s.Rooms), Full, OneBend, _p.LightUpDegrees, NoStop, PlanKind.GiveWay)) yield return w;
        }
        foreach (int wait in s.Rolls ? NoWait : Waits)
            foreach (var w in StopFirst(s, points, wait, PlanKind.GiveWay)) yield return w;
    }

    // ---- places and ways

    /// <summary>The rooms the ship's middle must stay out of: rocks, and places where other ships lie or will come to lie. rule: m7-space-battle §6.1, §6.2</summary>
    public List<Circle> Rooms(SpaceClass c, IReadOnlyList<Mover> movers, in Motion from, bool spare = true)
    {
        var rooms = new List<Circle>();
        long v = from.Speed, slide = Flight.Slide(c, v), x = from.Xmm, y = from.Ymm;
        long ex = v == 0 ? x : x + from.VX * slide / v, ey = v == 0 ? y : y + from.VY * slide / v;
        // a little more room than the battle asks for, but never more than there is right now
        void Add(long cx, long cy, long r, long more) => rooms.Add(new Circle(cx, cy, Math.Min(r + more, Math.Max(r, Routes.Near(x, y, ex, ey, cx, cy)))));
        foreach (var r in _scene.RockCircles) Add(r.X, r.Y, r.R + c.RockRoomMm, spare ? RockSpareMm : 0);
        long least = _p.ClearSpaceM * 1000L;
        foreach (var o in movers)
        {
            if (!o.Settled) continue;
            var m = o.Rest;
            if (Routes.Near(x, y, ex, ey, m.Xmm, m.Ymm) >= least) Add(m.Xmm, m.Ymm, least, spare ? KeepOffMm : 0); // else that ship comes here once this one is gone
        }
        return rooms;
    }

    /// <summary>The point itself or, off the field, the nearest one on it; for any two whole numbers. rule: m7-space-battle §8 (Move)</summary>
    public (long X, long Y) OnField((long X, long Y) p)
    {
        const long huge = 2_000_000_000; // its square still fits
        var (x, y) = p;
        while (x > huge || x < -huge || y > huge || y < -huge) { x /= 2; y /= 2; } // the direction is all that counts so far out
        long d = SpaceMath.Length(x, y), most = _scene.RadiusMm - 2000;
        return d <= most ? (x, y) : (x * most / d, y * most / d);
    }

    /// <summary>Is there any way through these points among the rocks, and past the ships that lie still when they are given? Ships move, so for an order they do not count. rule: m7-space-battle §8 (Move)</summary>
    public bool HasWay(SpaceClass c, in Motion from, IReadOnlyList<(long X, long Y)> points, IReadOnlyList<Mover>? movers = null)
    {
        var rooms = Rooms(c, movers ?? Array.Empty<Mover>(), from);
        long lines = 0, x = from.Xmm, y = from.Ymm;
        bool way = true;
        for (int i = 0; i < points.Count && way; i++)
        {
            var (px, py) = points[i];
            way = Routes.Find(x, y, px, py, rooms, _scene.RadiusMm - 1000, RingPercent, true, ref lines).Count > 0
                || Routes.Find(x, y, px, py, rooms, _scene.RadiusMm - 1000, WideRingPercent, true, ref lines).Count > 0;
            (x, y) = (px, py);
        }
        Steps += lines / LinesPerStep;
        return way;
    }

    /// <summary>
    /// The place asked for, or the nearest one off the rocks and on the field that a way leads to: between a rock and the edge there may be a hole that is shut in
    /// all round. Ships move, so they do not count. rule: m7-space-battle §8 (Move)
    /// </summary>
    public (long X, long Y) Reachable(SpaceClass c, (long X, long Y) want, in Motion from)
    {
        var on = OnField(want);
        var shut = new List<Circle>();
        while (true)
        {
            var place = FreePlace(c, on, Array.Empty<Mover>(), from, shut);
            if (place == on || shut.Count == MostHoles || HasWay(c, from, new[] { place })) return place;
            shut.Add(new Circle(place.X, place.Y, HoleMm));
        }
    }

    /// <summary>The place asked for, or the nearest allowed one: off the rocks, on the field, clear of where other ships lie or come to lie. rule: m7-space-battle §7.5</summary>
    public (long X, long Y) FreePlace(SpaceClass c, (long X, long Y) want, IReadOnlyList<Mover> movers, in Motion from, IReadOnlyList<Circle>? shut = null)
    {
        long field = _scene.RadiusMm - 1000;
        var rooms = new List<Circle>(shut ?? Array.Empty<Circle>());
        foreach (var r in _scene.RockCircles) rooms.Add(r with { R = r.R + c.RockRoomMm + RockSpareMm });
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
    private List<Route> AllRoutes(Search? s, in Motion from, List<(long X, long Y)> points, List<Circle> rooms)
    {
        var result = new List<Route>();
        long lines = 0;
        var mark = new StateMark();
        foreach (var c in rooms) { mark.Add(c.X); mark.Add(c.Y); mark.Add(c.R); }
        ulong of = mark.Value;
        foreach (int ring in new[] { RingPercent, WideRingPercent })
        {
            var legs = new List<List<Route>>();
            long x = from.Xmm, y = from.Ymm;
            int choice = -1; // the first leg with a rock in its way is tried left and right; those after it go the shortest way
            foreach (var (px, py) in points)
            {
                var key = (x, y, px, py, choice < 0 ? ring : -ring, of);
                if (s == null || !s.Legs.TryGetValue(key, out var r))
                {
                    r = Routes.Find(x, y, px, py, rooms, _scene.RadiusMm - 1000, ring, choice >= 0, ref lines);
                    s?.Legs.Add(key, r);
                }
                if (r.Count == 0) { legs.Clear(); break; }
                if (choice < 0 && r.Count > 1) choice = legs.Count;
                legs.Add(r); x = px; y = py;
            }
            if (legs.Count == 0) continue;
            choice = Math.Max(0, choice);
            foreach (var first in legs[choice])
                result.Add(Join(legs.Select((l, i) => i == choice ? first : l[0])));
            if (legs.All(l => l.All(r => r.Last == 0))) break; // open water: the ring makes no difference
        }
        Steps += lines / LinesPerStep;
        return result;
    }

    private static Route Join(IEnumerable<Route> legs)
    {
        var l = legs.ToList();
        return l.Count == 1 ? l[0] : new Route(l.SelectMany(r => r.X).ToArray(), l.SelectMany(r => r.Y).ToArray(), l.SelectMany(r => r.Hard).ToArray());
    }

    // ---- trials

    private IEnumerable<bool> Try(Search s, IEnumerable<Route> routes, int[] speeds, int[] bends, int lightUp, int wait, PlanKind kind, Circle? round = null, bool slowBends = false)
    {
        foreach (bool astern in s.SternFirst is bool a ? new[] { a } : BothEnds)
            foreach (var r in routes)
                foreach (int speed in speeds)
                    foreach (int bend in bends)
                    {
                        if (astern && Flight.TopSpeed(s.Q.Class, s.Q.EngineHits) == 0) continue;
                        if (Trial(s, r, new Style(astern, bend, speed, lightUp) { Rolls = s.Rolls, SlowBends = slowBends }, wait, kind, round)) yield return true;
                    }
    }

    /// <summary>Brake to a stop first, wait if asked to, then the best way from there. rule: m7-space-battle §7.4</summary>
    private IEnumerable<bool> StopFirst(Search s, List<(long X, long Y)> points, int wait, PlanKind kind)
    {
        var before = Halt(s, wait);
        if (before.F.Length == 0) yield break;
        var look = new Lookout(s.Q.Class, s.Rooms, Movers(s), s.Q.From, _scene.RadiusMm, _p);
        for (int k = 0; k < before.F.Length; k++) if (!look.Safe(before.F[k].M, k + 1)) yield break; // somebody comes too close while it stops and waits
        var routes = AllRoutes(s, before.F[^1].M, points, s.Rooms);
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
            GoalX = f[^1].M.Xmm, GoalY = f[^1].M.Ymm, Bold = true, OnlyStops = true,
        };
    }

    /// <summary>Stop, then from corner to corner in straight lines. Exists wherever there is a gap. rule: m7-space-battle §7.4</summary>
    private IEnumerable<bool> LastWay(Search s, List<(long X, long Y)> points, bool any = false)
    {
        bool moves = s.Q.From.Speed > 0 || s.Q.From.W != 0;
        foreach (bool astern in s.Yields ? BothEnds : new[] { s.SternFirst == true })
            foreach (var r in AllRoutes(s, moves ? Halt(s, 0).F[^1].M : s.Q.From, points, s.Rooms))
                if (Trial(s, r, new Style(astern, 100, 100, _p.LightUpDegrees) { CornerByCorner = true }, 0, PlanKind.LastWay) && !(any && s.Best != null)) yield return true;
    }

    private static IReadOnlyList<Mover> Movers(Search s) => s.Bold ? s.Q.Movers.Where(o => o.Standing).ToList() : s.Q.Movers;

    /// <summary>The longest flight that could still beat the best one.</summary>
    private long Limit(Search s) => s.Best == null ? Math.Min(LongestFlight, s.NotAfter - s.Q.Tick)
        : s.Bold && !s.Best.Plan.Bold ? Cost(s) * BoldPercent / 100
        : !s.Bold && s.Best.Plan.Bold ? Cost(s) * 100 / BoldPercent
        : s.Fresh ? s.Best.Cost * 100L / (100 - _p.TieTicksPercent) + 1
        : Cost(s) * (100 - _p.TieTicksPercent) / 100;

    /// <summary>
    /// Of two that arrive at much the same time the calmer flight wins: fewer burns, then less slowing down, then the shorter way. A way that is flown
    /// already is only left for one that is clearly sooner. rule: m7-space-battle §7.4
    /// </summary>
    private bool Better(Search s, int cost, int burns, long slowest, long way)
    {
        if (s.Best is not { } b) return true;
        if (!s.Fresh || s.Bold != b.Plan.Bold) return cost < Limit(s);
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
        long far = Routes.Length(m.Xmm, m.Ymm, route) * 1000 / (c.TopSpeed * (style.SlowBends ? 100 : style.SpeedPercent) / 100 * (style.Astern ? _p.BackSpeedPercent : 100) / 100);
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
        var look = new Lookout(c, round is { } more ? new List<Circle>(s.Rooms) { more } : s.Rooms, Movers(s), q.From, _scene.RadiusMm, _p, s.NoSpare ? 0 : KeepOffMm);
        var holds = Holds(s);
        var passes = new List<int>();
        int away = 0, turns = lead > 0 ? AwayTicks : StartsAwayTicks + Brakes(q);
        for (int k = 0; ; k++)
        {
            if (lead + k > limit) return true;
            Steps++;
            if (!pilot.Steer(m, out var thrust, out int nose)) break;
            while (passes.Count < pilot.Passed) passes.Add(q.Tick + lead + k);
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
            away = holds != null && FliesAway(c, m, holds.At(lead + k + 1), top) ? away + 1 : 0;
            if (away > (k == away - 1 ? turns : AwayTicks)) return true;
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
        passes.Add(q.Tick + frames.Length);
        passes.RemoveRange(0, Math.Max(0, passes.Count - Math.Max(1, q.Points.Count))); // a place it flew to for room to turn in is no waypoint
        s.Best = new Found(new Plan
        {
            Frames = frames, Burners = lights, Start = q.Tick, LastBurn = lastBurn < 0 ? -1 : lead + lastBurn, Astern = style.Astern, Kind = kind,
            GoalX = goal.X, GoalY = goal.Y, Bold = s.Bold, FirstPoint = q.PlansTo - passes.Count + 1, Passes = passes.ToArray(),
            Pieces = ImmutableArray.Create(new Piece(route, style, wait, kind, round, s.Bold) { From = q.PlansTo - Math.Max(1, q.Points.Count) + 1, To = q.PlansTo }),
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
            foreach (int share in near) { free |= RoundTrial(s, new Rounder(s.Q.Class, _p, s.Q.EngineHits, WayOf(s.Q), to, share, back, s.Q.Burners), least); yield return true; }
        }
        // boxed in: any wide way round is better than a stop
        if (s.Best == null)
            foreach (int to in new[] { side, -side })
                foreach (int share in Wide) { RoundTrial(s, new Rounder(s.Q.Class, _p, s.Q.EngineHits, WayOf(s.Q), to, share, 0, s.Q.Burners), least); yield return true; }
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
    private const int PressLook = 600;         // and looked ahead this far: with a rock, the edge or a ship nearer than a minute the way turns aside
    private const int GoesOnLook = 300;        // a way it is on already is given up only when something is nearer than this
    private const int NoseLook = 400, NoseOnLook = 200; // the same for a bow-on ship while its nose is on the target: it can go astern as well as ahead
    private const int UnderWayPercent = 10;    // of top speed: slower than this it hardly moves
    private const int SpinLook = 150;          // a turn on the spot is worth it when it can go on for so long after it
    private const int GoesOnPercent = 5;       // of top speed along the keel: that way, ahead or astern, it is on
    private const int GoesOnWeight = 3, TurnsWeight = 2; // with no way free it goes on as it goes unless another is free for half as long again
    private const long FarAwayMm = 1_000_000_000; // a place so far off that the direction to it stays the same
    private const int AwayTicks = 20, AwayPercent = 2; // a bow-on ship too far from its target gets away from it for so long at most, and faster than this share of top speed counts
    private const int StartsAwayTicks = 5;     // the same for a ship that gets away when its flight begins, on top of the time it needs to brake
    private const int RunLook = 300;           // a small ship turns fast: half a minute is enough for its run
    private const int RunOffDegrees = 110;     // a small ship breaks off its run at the target this far to the side
    /// <summary>A small ship in a fight: it flies fast. rule: m7-space-battle §10.7</summary>
    private bool Darts(PlanRequest q) => WayOf(q) > _p.WayPercent;
    private int WayOf(PlanRequest q) => q.WayPercent ?? _p.WayPercent;
    private const int ShortestPress = 40;      // blocked sooner than this it is no flight
    private static readonly int[] Asides = { 15, -15, 30, -30, 45, -45, 60, -60, 90, -90, 120, -120, 180 }; // degrees the way turns aside, the least that is free wins

    /// <summary>
    /// The slow fight in range: bow on it presses on or backs away with the nose on the target, side on it keeps its nearer flank on it. Where that way is blocked
    /// within a minute it goes astern with the nose where it is, or the way turns aside as little as it must. rule: m7-space-battle §10.3, §10.6
    /// </summary>
    public IEnumerable<bool> Press(Search s)
    {
        int lead = 0;
        if (s.Q.Class.SideOn)
        {
            var t = s.Target!.At(0);
            lead = SpaceMath.Delta(SpaceMath.Direction(t.Xmm - s.Q.From.Xmm, t.Ymm - s.Q.From.Ymm), s.Q.From.H) > 0 ? SpaceMath.QuarterTurn : -SpaceMath.QuarterTurn;
        }
        return Slowly(s, s.Target, default, lead, s.Q.Class.SideOn ? SlowMode.Ahead : Darts(s.Q) ? SlowMode.Run : SlowMode.Press);
    }

    /// <summary>
    /// A slow flight along its own nose for a ship that has found no way yet: ahead or astern, turning aside as little as it must; it does not lie still. Null
    /// when there is no room for that either. rule: m7-space-battle §10.6
    /// </summary>
    public Plan? KeepWay(Search s)
    {
        if (_p.WayPercent == 0) return null;
        var from = s.Q.From;
        var far = new Motion { X = from.X + SpaceMath.Scale(FarAwayMm, SpaceMath.Sin(from.H)) * 1000, Y = from.Y + SpaceMath.Scale(FarAwayMm, SpaceMath.Cos(from.H)) * 1000 };
        var w = new Search { Q = s.Q, Rooms = s.Rooms, Target = s.Target };
        foreach (var _ in Slowly(w, null, far, 0, SlowMode.Ahead)) { }
        return w.Best?.Plan;
    }

    private IEnumerable<bool> Slowly(Search s, Mover? target, Motion place, int lead, SlowMode first)
    {
        var m = s.Q.From;
        long along = SpaceMath.Scale(m.VX, SpaceMath.Sin(m.H)) + SpaceMath.Scale(m.VY, SpaceMath.Cos(m.H)), on = s.Q.Class.TopSpeed * GoesOnPercent / 100;
        var ways = new List<(int Aside, SlowMode Mode)> { (0, first) };
        if (first == SlowMode.Run)
        {
            // to the side it is turning to already, else to the other
            var t = target!.At(0);
            int side = SpaceMath.Delta(SpaceMath.Direction(t.Xmm - m.Xmm, t.Ymm - m.Ymm), m.H) >= 0 ? RunOffDegrees : -RunOffDegrees;
            ways = new() { (side, first), (-side, first) };
        }
        if (_p.WayPercent > 0)
        {
            bool darts = Darts(s.Q); // a small ship goes astern only when nothing else is free
            if (!darts) ways.Add((0, SlowMode.Astern));
            foreach (int a in Asides) ways.Add((a, SlowMode.Ahead));
            if (darts) ways.Add((0, SlowMode.Astern));
            foreach (int a in Asides) ways.Add((a, SlowMode.TurnFirst));
        }
        long best = 0;
        bool atRock = false;
        foreach (var (aside, mode) in ways)
        {
            if (mode == SlowMode.TurnFirst && (s.Best != null && !atRock || s.OnlyClear)) yield break; // on the spot only when nothing else is free at all, or every other way soon ends at a rock
            var (free, under, rock) = FlySlow(s, new Presser(s.Q.Class, _p, s.Q.EngineHits, WayOf(s.Q), lead + aside * SpaceMath.Degree, mode, s.Q.Burners), target, place);
            bool goesOn = aside == 0 && (mode == SlowMode.Astern ? along < -on : along > on);
            long score = under * (goesOn && !rock ? GoesOnWeight : TurnsWeight);
            bool enough = mode == SlowMode.TurnFirst ? under >= SpinLook : free >= (mode == SlowMode.Run ? RunLook : first == SlowMode.Press && aside == 0 && !rock ? goesOn ? NoseOnLook : NoseLook : goesOn ? GoesOnLook : PressLook);
            if (free >= ShortestPress && score > best && (enough || !s.OnlyClear))
            {
                best = score; atRock = rock && free < NoseOnLook;
                int n = Math.Min(free, PressTicks);
                s.Best = new Found(Flown(s, n, n - 1), n, 0, 0, 0) { Side = s.Attack.PassSide, Score = free };
                s.Fresh = true;
            }
            yield return true;
            if (enough) yield break;
        }
    }

    /// <summary>Flies one slow way ahead, by a target or by a place far away. How many ticks it is free, and how many of them it is under way.</summary>
    private (int Free, int UnderWay, bool Rock) FlySlow(Search s, Presser helm, Mover? target, Motion place)
    {
        Trials++;
        var q = s.Q;
        long top = Flight.TopSpeed(q.Class, q.EngineHits), topAstern = top * _p.BackSpeedPercent / 100;
        var m = q.From;
        var look = new Lookout(q.Class, s.Rooms, q.Movers, q.From, _scene.RadiusMm, _p);
        _frames.Clear(); _burners.Clear();
        int k = 0, under = 0, away = 0;
        long least = top * UnderWayPercent / 100;
        var holds = Holds(s);
        int turns = StartsAwayTicks + Brakes(q);
        bool rock = false;
        for (; k < PressLook; k++)
        {
            Steps++;
            helm.Steer(m, target?.At(k) ?? place, out var thrust, out int nose);
            Flight.Move(ref m, thrust, thrust.Main < 0 ? topAstern : top);
            Flight.Swing(q.Class, ref m, nose);
            if (!look.Safe(m, k + 1)) { rock = look.Met == null; break; }
            away = holds != null && FliesAway(q.Class, m, holds.At(k + 1), top) ? away + 1 : 0;
            if (away > (k == away - 1 ? turns : AwayTicks)) return (Math.Max(0, k - AwayTicks), Math.Max(0, under - AwayTicks), rock);
            if (m.Speed >= least) under++;
            _frames.Add(new Frame(m, thrust)); _burners.Add(helm.B);
        }
        return (k, under, rock);
    }

    /// <summary>The target that a bow-on ship does not get away from. rule: m7-space-battle §10.3</summary>
    private static Mover? Holds(Search s) => s.Q.Attacks && !s.Q.Class.SideOn && !s.Q.Class.Small ? s.Target : null;
    /// <summary>So long it takes to brake: a ship that gets away when the flight begins has that time on top.</summary>
    private static int Brakes(in PlanRequest q) => (int)(q.From.Speed / q.Class.Push);

    /// <summary>The same for a big bow-on ship as it flies now.</summary>
    public bool GoesAway(SpaceClass c, in Motion m, in Motion t) => !c.SideOn && !c.Small && FliesAway(c, m, t, c.TopSpeed);

    /// <summary>A bow-on ship that is further from its target than it wants to be, and gets away from it. rule: m7-space-battle §10.3</summary>
    private bool FliesAway(SpaceClass c, in Motion m, in Motion t, long top)
    {
        long dx = m.Xmm - t.Xmm, dy = m.Ymm - t.Ymm, d = SpaceMath.Length(dx, dy);
        return d * 100 > (long)c.GoodRangeMm * _p.PressToPercent && (dx * m.VX + dy * m.VY) / d * 100 > top * AwayPercent;
    }

    /// <summary>The first <paramref name="fly"/> ticks of what was just flown ahead become the plan, when it is free for longer than the best so far, or as long and better placed. True when it is free all the way.</summary>
    private bool Keep(Search s, int free, int fly, int all, int lastBurn, int nearness = 0)
    {
        int score = free * (MostOffM + 1) + nearness;
        if (free < ShortestPress || s.Best != null && s.Best.Score >= score) return free == all;
        int n = Math.Min(free, fly);
        s.Best = new Found(Flown(s, n, lastBurn), n, 0, 0, 0) { Side = s.Attack.PassSide, Score = score };
        s.Fresh = true;
        return free == all;
    }

    /// <summary>The first ticks of what was just flown ahead as a plan.</summary>
    private Plan Flown(Search s, int ticks, int lastBurn)
    {
        var frames = _frames.GetRange(0, ticks).ToArray();
        return new Plan
        {
            Frames = frames, Burners = _burners.GetRange(0, ticks).ToArray(), Start = s.Q.Tick, LastBurn = lastBurn, Astern = false, Kind = PlanKind.Normal,
            GoalX = frames[^1].M.Xmm, GoalY = frames[^1].M.Ymm,
        };
    }

    // ---- an escort

    private const int EscortTicks = 300;       // laid out this far ahead: half a minute
    private const int MostOffM = 9_999;        // metres off its place count up to here
    private static readonly int[][] Places = { new[] { 0 }, new[] { 30, -30 }, new[] { 60, -60 }, new[] { 90, -90 }, new[] { 135, -135 }, new[] { 180 } }; // degrees round the friend from its place

    /// <summary>Flies beside the friend, and where the way to its place is blocked, to the nearest free place on the same ring. rule: m7-space-battle §8 (Escort), §10.6</summary>
    public IEnumerable<bool> Escort(Search s)
    {
        foreach (var pair in Places)
        {
            // of the two sides the one that ends nearer to its place
            bool free = false;
            foreach (int off in pair)
            {
                free |= Along(s, s.Attack.Post with { Bearing = s.Attack.Post.Bearing + off * SpaceMath.Degree });
                yield return true;
            }
            if (free) yield break;
        }
    }

    private bool Along(Search s, Post post)
    {
        Trials++;
        var q = s.Q;
        Mover friend = s.Target!;
        Mover? threat = s.Attack.Threat;
        var helm = new Escorter(q.Class, _p, q.EngineHits, WayOf(q), post, q.Burners);
        long top = Flight.TopSpeed(q.Class, q.EngineHits);
        var m = q.From;
        var look = new Lookout(q.Class, s.Rooms, q.Movers, q.From, _scene.RadiusMm, _p);
        _frames.Clear(); _burners.Clear();
        int k = 0;
        for (; k < EscortTicks; k++)
        {
            Steps++;
            helm.Steer(m, friend, threat, k, out var thrust, out int nose);
            Flight.Move(ref m, thrust, top);
            Flight.Swing(q.Class, ref m, nose);
            if (!look.Safe(m, k + 1)) break;
            _frames.Add(new Frame(m, thrust)); _burners.Add(helm.B);
        }
        var place = s.Attack.Post.At(friend, threat, k);
        long off = Math.Min(MostOffM, SpaceMath.Length(m.Xmm - place.X, m.Ymm - place.Y) / 1000);
        return Keep(s, k, EscortTicks, EscortTicks, _frames.FindLastIndex(f => f.T.Main != 0), MostOffM - (int)off);
    }

    private static int SwingTicks(SpaceClass c, Motion m, int to)
    {
        int n = 0;
        while ((m.H != to || m.W != 0) && n < 5000) { Flight.Swing(c, ref m, to); n++; }
        return n;
    }
}
