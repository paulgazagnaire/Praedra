using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Flies an order ahead in several ways with the battle's own step and keeps the one that arrives soonest. The search flies one trial at a time, so that
/// the work of a tick can be counted and the rest goes on in the next one. rule: m7-space-battle §7
/// </summary>
internal sealed partial class Planner
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    public const int LongestFlight = 40_000; // a stop for safety only: across the field stern first with one engine hit left takes less. rule: m7-space-battle §Numbers (in the code)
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

    public Planner(SpaceScene scene, SpaceParams p) { _scene = scene; _p = p; }

    /// <summary>Many ships among many rocks: it looks at fewer ways, so that all of them get theirs in time. rule: m7-space-battle §7.4 (The work is shared out)</summary>
    public bool Haste { get; set; }

    /// <summary>Trial flights so far (for the report).</summary>
    public long Trials { get; private set; }
    /// <summary>Ticks flown ahead so far: the measure of the work. rule: m7-space-battle §7.4 (The work is shared out)</summary>
    public long Steps { get; private set; }

    /// <summary>A search for the way to the first of these goals that can be reached soonest.</summary>
    public Search Begin(PlanRequest q, PlanReason why = PlanReason.Order, bool onlyClear = false, bool forFriend = false)
    {
        var s = new Search { Q = q, Rooms = Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = why, OnlyClear = onlyClear, ForFriend = forFriend };
        s.Work = To(s, new[] { q.Points }).GetEnumerator();
        return s;
    }

    /// <summary>The same for an attack whose target is out of sight: to the place where it looks for it. rule: m7-space-battle §10.5, §10.9</summary>
    public Search Look(PlanRequest q, PlanReason why, bool forFriend = false, bool onlyClear = false)
    {
        var s = new Search { Q = q, Rooms = Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = why, ForFriend = forFriend, OnlyClear = onlyClear };
        s.Work = NotInside(s, () => RoundTheGas(s, () => ToTheMark(s))).GetEnumerator();
        return s;
    }

    /// <summary>To where an enemy was seen last. When everything there is shut, by a friend in front for example, it looks for its way as a move does. rule: m7-space-battle §10.12, §35</summary>
    private IEnumerable<bool> ToTheMark(Search s)
    {
        foreach (var w in To(s, new[] { s.Q.Points })) yield return w;
        if (s.Best == null && MindsFriend(s)) foreach (var w in FallsBehind(s)) yield return w;
        if (s.Best != null || s.OnlyClear || s.AsMove || s.Q.Fights || s.ForFriend || MindsFriend(s)) yield break; // in the thick of the fight it does not turn its back for that
        s.AsMove = true; s.Q = AsMove(s.Q);
        foreach (var w in To(s, new[] { s.Q.Points })) yield return w;
        if (s.Best == null) s.AsMove = false;
    }

    private static readonly (int Percent, int Ticks)[] Behinds = { (60, 150), (50, 200), (50, 300), (35, 300) }; // DEFAULT

    /// <summary>It lets the bigger friend draw ahead: slower for a while on the same way, then behind that one's stern. The first that is free is the soonest. rule: m7-space-battle §6.1 (order 184)</summary>
    private IEnumerable<bool> FallsBehind(Search s)
    {
        foreach (var r in AllRoutes(s, s.Q.From, s.Q.Points.ToList(), s.Rooms).Take(1))
            foreach (var (percent, ticks) in Behinds)
                foreach (bool bold in ClearThenBold)
                {
                    if (s.Best != null) yield break;
                    s.Bold = bold;
                    bool flown = Trial(s, r, new Style(false, OneBend[0], percent, _p.LightUpDegrees) { Rolls = _p.WayPercent > 0, BehindTicks = ticks }, NoStop, PlanKind.Normal);
                    s.Bold = false;
                    if (flown) yield return true;
                }
    }

    /// <summary>
    /// Big friends pass over one another, but do not fly inside one another. No wall: with no other flight it takes one that does, and nobody stands for it. rule: m7-space-battle §6.1 (order 184)
    /// </summary>
    public IEnumerable<bool> NotInside(Search s, Func<IEnumerable<bool>> ways)
    {
        foreach (var w in ways()) yield return w;
        if (s.Best != null || s.Inside == null || s.OnlyClear || s.ForFriend) yield break;
        s.Through = true;
        foreach (var w in ways()) yield return w;
        s.Through = false;
    }

    private const int LoopDegrees = 90;

    /// <summary>So far it looks for a flight that does not lie inside the big friend it has met: then nothing counts but a plain flight on, no loop, no wait, no stop. rule: m7-space-battle §6.1 (order 184)</summary>
    private static bool MindsFriend(Search s) => s.Inside != null && !s.Through;

    /// <summary>Somewhere on this flight its nose points further away from where it is going than it does now, and more than <see cref="LoopDegrees"/>. rule: m7-space-battle §6.1 (order 184)</summary>
    private static bool Loops(Search s, Route route, Frame[]? before, List<Frame> frames)
    {
        var from = s.Q.From; int way = SpaceMath.Direction(route.X[^1] - from.Xmm, route.Y[^1] - from.Ymm), now = Math.Max(LoopDegrees * SpaceMath.Degree, Math.Abs(SpaceMath.Delta(from.H, way)));
        return (before ?? Enumerable.Empty<Frame>()).Concat(frames).Any(f => Math.Abs(SpaceMath.Delta(f.M.H, way)) > now);
    }

    /// <summary>The rocks, and the hull of a big friend as three circles along it, so wide that two hulls pass side by side. rule: m7-space-battle §6.1 (order 184)</summary>
    private static List<Circle> RoundHull(Search s, SpaceClass c, in Motion at)
    {
        var rooms = new List<Circle>(s.Rooms);
        long wide = (c.BoxWidthMm + s.Q.Class.BoxWidthMm) / 2 + BesideMm / 2;
        for (int part = -1; part <= 1; part++)
        {
            var round = new Circle(at.Xmm + SpaceMath.Scale(part * c.BoxLengthMm / 3, SpaceMath.Sin(at.H)), at.Ymm + SpaceMath.Scale(part * c.BoxLengthMm / 3, SpaceMath.Cos(at.H)), wide);
            if (SpaceMath.Length(round.X - s.Q.From.Xmm, round.Y - s.Q.From.Ymm) > wide) rooms.Add(round);
        }
        return rooms;
    }

    /// <summary>An attack goes through the gas only when there is no way round it. rule: m7-space-battle §10.9</summary>
    public IEnumerable<bool> RoundTheGas(Search s, Func<IEnumerable<bool>> ways)
    {
        s.RoundGas = _p.Fog && _scene.Gas.Length > 0;
        LayRooms(s);
        foreach (var w in ways()) yield return w;
        if (s.OnlyClear || !s.RoundGas || s.Best != null && !StandsBeforeACloud(s)) yield break;
        s.RoundGas = false;
        LayRooms(s);
        s.Attack = new AttackState { PassSide = s.Attack.PassSide, Flow = s.Attack.Flow };
        foreach (var w in ways()) yield return w;
    }

    /// <summary>
    /// A small ship on its way behind the stern of its target steers by the nearest wall and knows no way round a wide one: with a cloud in front it would lie still there. That is no way round, so it goes through.
    /// rule: m7-space-battle §10.9 (order 234)
    /// </summary>
    private bool StandsBeforeACloud(Search s) => _p.RoundGasPercent > 0 && s.Attack.Post.Kind == PostKind.Astern && NeverStands(s.Q.Class) && Rests(s.Q.Class, s.Best!.Plan.Frames) > RestTicks;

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

    /// <summary>A search for a sooner way on the last stretch of a list, before the ship is there: clear of everybody and so much sooner, as the ship itself will look for it. rule: m7-space-battle §17.3</summary>
    public Search Sooner(PlanRequest q, Plan on, long notAfter)
    {
        var s = new Search { Q = q, Rooms = Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = PlanReason.Blocked, On = on, To = q.PlansTo, OnlyClear = true, Later = true };
        s.NotAfter = notAfter;
        s.Work = To(s, new[] { q.Points }).GetEnumerator();
        return s;
    }

    /// <summary>A flight that takes longer than this is a poor one: there may be a much shorter one.</summary>
    private static long PoorTicks(SpaceClass c, (long X, long Y) from, Route r) => Routes.Length(from.X, from.Y, r) * 1000 / c.TopSpeed * PoorPercent / 100 + 2 * (c.BurnTicks + c.QuarterTicks);

    /// <summary>A search for a way out of a friend's way: to the first of these places that has one, clear of everybody. rule: m7-space-battle §10.8</summary>
    public Search Yield(PlanRequest q, PlanReason why, bool onlyClear, params (long X, long Y)[] places)
    {
        var s = new Search { Q = q, Rooms = Rooms(q.Class, q.Movers, q.From), Since = q.Tick, Why = why, Yields = true, OnlyClear = onlyClear };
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
        s.Q = s.AsMove ? AsMove(q) : s.TurnsAway ? q with { Attacks = false } : q; s.Fresh = false;
        if (s.Target is { } t) s.Target = q.To(t.Id);
        LayRooms(s);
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
        var s = new Search { Q = q, Rooms = Rooms(q.Class, q.Movers, q.From, false), Bold = p.Bold, NoSpare = true, Later = p.Later };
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
        foreach (var w in ToThem(s, goals)) yield return w;
        if (s.Q.Side == null || s.OwnSide || s.Yields || Good(s)) yield break;
        // not one way with the first of those that got this order together: its place was shut meanwhile, by one of them who comes to rest there. It looks once more
        if (!s.SideFound) foreach (var w in ToThem(s, goals)) yield return w;
        if (!s.SideFound || Good(s)) yield break;
        // there are ways with them, but no good flight along one: then its own. A ship that is on its way already does not leave the others for little: its own way has to be sooner by a third than the
        // best with them, one that counts on a friend to brake too; and when a friend shuts them all, it waits a while for that to end. rule: m7-space-battle §7.11
        if (s.Why != PlanReason.Order)
        {
            if (s.Best == null && s.Q.NoWayFor < WaitsWithThemTicks) yield break;
            if (s.Best != null) s.CostsAtMost = Cost(s) * 100 / LeavesThemPercent;
        }
        s.OwnSide = true;
        foreach (var w in ToThem(s, goals)) yield return w;
        s.OwnSide = false; s.CostsAtMost = long.MaxValue;

        static bool Good(Search s) => s.Best is { Plan.Kind: not PlanKind.LastWay } && !Poor(s);
    }

    private IEnumerable<bool> ToThem(Search s, IReadOnlyList<IReadOnlyList<(long X, long Y)>> goals)
    {
        var all = new List<List<(long X, long Y)>>();
        foreach (var g in goals)
        {
            var points = new List<(long X, long Y)>(g);
            for (int i = 0; i < points.Count; i++) points[i] = FreePlace(s.Q.Class, points[i], s.Q.Movers, s.Q.From, null, s.Q.Plain,
                (i == points.Count - 1 ? s.Q.Facing : null) ?? (i > 0 ? SpaceMath.Direction(points[i].X - points[i - 1].X, points[i].Y - points[i - 1].Y) : null));
            if (points.Count == 1 && goals.Count == 1 && !s.Yields && !s.OnlyClear && AllRoutes(s, s.Q.From, points, s.Rooms).Count == 0 && UpTo(s, points[0]) is { } place) points[0] = place;
            all.Add(points);
        }
        if (s.Q.Plain && !s.Yields && !s.Q.OnlyLastWay && all.Count == 1)
        {
            foreach (var w in Plain(s, all[0])) yield return w;
            if (s.Best == null && s.Inside is { } inside)
            {
                // round the friend that it would lie inside, when that is hardly longer; and with no such way it flies as it always did: nobody waits for that. rule: m7-space-battle §6.1 (order 184)
                s.Rolls = true; s.End = false; s.MostWay = PlainRoutes(s, s.Q.From, all[0]) is { Count: > 0 } plain ? 1000 * (Routes.Length(s.Q.From.Xmm, s.Q.From.Ymm, plain[0]) * RoundPercent / 100 + LittleMm) : long.MaxValue;
                foreach (var w in Try(s, AllRoutes(s, s.Q.From, all[0], RoundHull(s, inside.Friend.Class, inside.At)), Full, OneBend, _p.LightUpDegrees, NoStop, PlanKind.Normal)) yield return w;
                s.Rolls = false; s.End = null; s.MostWay = long.MaxValue;
                if (s.Best == null && !s.ForFriend) { s.Through = true; foreach (var w in Plain(s, all[0])) yield return w; }
            }
            if (s.ForFriend) yield break; // it has a flight already: only for a friend it does not turn round, stop on its way or fly stern first. rule: m7-space-battle §6.1 (order 184)
            if (s.Best != null || s.NoLonger || s.On != null && !s.Rests && !s.Later) yield break; // past a waypoint only on a plain way: else it stops there and flies on
        }
        bool looked = false;
        // a big ship that attacks or escorts comes about in a curve where there is room for one. rule: m7-space-battle §10.6 (order 183)
        bool curves = Curves(s.Q) && !s.Yields && !s.OnlyClear;
        var turns = (_p.WayPercent > 0 ? s.Q.MaySpin ? RollsThenSpins : RollsOnly : SpinsOnly).Select(r => (Rolls: r, Curves: false));
        // then under way all the time, then turning on the spot where the ship may; each time past the others, then boldly
        foreach (var (rolls, curve) in curves ? turns.Prepend((true, true)) : turns)
        {
            s.Curves = curve;
            if (curves && rolls && !curve && s.Best != null && !Poor(s)) continue;
            if (!rolls && s.Best != null && (s.Q.KeepsWay || !s.Yields && !Poor(s))) yield break;
            s.Rolls = rolls;
            foreach (var w in Ways(s, all))
            {
                yield return w;
                if (looked || s.Best != null || s.Turns <= (s.FliesOn ? FliesOnTurns : AnyWayTurns) || !s.Q.MaySpin || s.OnlyClear || s.Yields) continue;
                looked = true;
                foreach (var x in AnyWay(s, all)) yield return x;
            }
            if (s.OnlyClear || s.Yields || !Poor(s) || s.Q.Movers.All(o => o.Standing)) continue;
            s.Bold = true;
            foreach (var w in Ways(s, all)) yield return w;
            s.Bold = false;
        }
    }

    // ---- plain ways. rule: m7-space-battle §7.10

    private const int PlainWaysMost = 4;        // so many ways round are flown ahead at most
    private const int EasyPercent = 103;        // the ways round a rock, and the places at it, keep a little further off than they must:
    private const long EasyMm = 50_000;         // then a ship that is not quite on the line still gets past
    private const int StraightPercent = 108, RoundPercent = 120, AtMostPercent = 150; // a plain way is at most so long: against the straight line, against the shortest way round, and when nothing else is free
    private const long LittleMm = 30_000;       // and so much on top, for a short hop
    private const int MuchSoonerPercent = 110;  // of ways round whose length differs by less than this the soonest wins
    private const int OtherSidePercent = 115;   // the side of the last preview is left only when the other one is this much shorter
    private const int OtherSidesMost = 2, OtherSideSavesPercent = 20, SlowRoundPercent = 130; // a ship under way that is so slow on the shortest way tries the other side of a rock too, and takes it when it is there so much sooner
    private const long StepBackMm = 3_000_000;  // stern first only to a place nearer than this
    private const int StepBackDegrees = 45, NoseDegrees = 42; // and so close to the stern; the nose comes to rest so close to the last stretch
    private static readonly (int Bend, bool Rolls)[] MostLikelyFirst = { (50, true), (50, false), (30, true), (70, true) }, OneOfEach = { (50, true), (50, false) }, OnlySpin = { (50, false) };

    /// <summary>
    /// The way a player would have drawn: straight to the point with the bow first, else the shortest way round the rocks. Several flights along it are tried and
    /// the soonest wins. Stern first only for a short step back. When no such flight is free, somewhat longer ones, then with the moving ships left to the safe stop.
    /// </summary>
    private IEnumerable<bool> Plain(Search s, List<(long X, long Y)> goal)
    {
        bool alone = s.OnlyClear || s.Q.Movers.All(o => o.Standing);
        bool looked = false;
        foreach (var (kind, bold, strict) in Phases)
        {
            if (bold && alone || !strict && (s.Best != null || s.NoLonger)) continue;
            if (s.Best == null && (s.ForFriend || s.Inside != null && !s.Through) && (kind, bold) != (Phase.Main, false)) break; // only a big friend is in the way: for that it does not creep, stop or fly stern first. rule: m7-space-battle §6.1 (order 184)
            if (kind == Phase.OtherSide) { if (!SlowToRound(s)) continue; }
            else if (!Halting(s) && !Poor(s)) break;
            s.Bold = bold;
            foreach (var w in PlainWays(s, goal, kind, strict))
            {
                yield return w;
                if (looked || s.Best != null || s.Turns <= (s.FliesOn ? FliesOnTurns : PlainTurns) || s.OnlyClear || s.Inside != null && !s.Through) continue;
                // nothing after two ticks: from corner to corner first, and on with the search while that is flown
                looked = true;
                var was = (s.Bold, s.InTheWay, s.Poor, s.MostWay, s.NoseAlong, s.End);
                foreach (bool b in alone ? JustClear : ClearThenBold)
                {
                    s.Bold = b;
                    if (s.Best == null) foreach (var x in PlainWays(s, goal, Phase.Stops, true)) yield return x;
                }
                (s.Bold, s.InTheWay, s.Poor, s.MostWay, s.NoseAlong, s.End) = was;
            }
        }
        s.Bold = false; s.MostWay = long.MaxValue; s.NoseAlong = false; s.End = null;
    }

    private const int PlainTurns = 1;           // after so many ticks without a way it looks for one from corner to corner first
    private const int FliesOnTurns = 10;        // and one that has a good flight while it looks, after so many. DEFAULT, counted (order 216)
    private static readonly (bool Rolls, int Percent)[] TurnsAtRest = { (true, 50) }, TurnsUnderWay = { (true, 50), (true, 20), (true, 10) }; // how fast it glides, percent of top speed, while it turns first
    private const int CreepPercent = 25;        // of top speed: so slowly it goes on while it lets a friend pass,
    private static readonly int[] CreepTurns = { 0, 30, -30, 60, -60, 90, -90 }, Creeps = { 100, 200, 300, 450, 600 }; // straight at its place, along its nose, or so many degrees to the side, and for so many ticks
    private const int StandPart = 2;            // half the time that a big ship stands on its way counts on top
    private static readonly int[] EasyShares = { 50, 25 }; // in a narrow gap it keeps off by as much of that little more room, in percent
    private const int SlotPercent = 125;        // a gap that it only just fits through is taken when the way round it is so much longer
    private const long LastLegMm = 1_000_000;   // a corner nearer than this to the goal is left out when it can be
    private const long SamePlaceMm = 50_000;    // two trial flights that go wrong so close together went wrong at the same corner
    private const int MostSlowings = 24;        // so often it slows down at one more corner before it gives a way up
    private int _trouble = -1; // the corner at which the last trial flight went wrong
    private readonly long[] _passedAt = new long[Style.MostCorners]; // and how fast it passed each
    private static readonly bool[] JustClear = { false }, ClearThenBold = { false, true };

    /// <summary>No way yet, or one that stops at every corner.</summary>
    private static bool Halting(Search s) => Nothing(s) || s.Best!.Plan.Kind == PlanKind.LastWay;

    private enum Phase { Main, OtherSide, GiveWay, Stops, Tight }
    private static readonly (Phase Kind, bool Bold, bool Strict)[] Phases =
    {
        (Phase.Main, false, true), (Phase.OtherSide, false, true), (Phase.GiveWay, false, true), (Phase.Main, true, true), (Phase.Stops, false, true), (Phase.Stops, true, true), (Phase.Tight, false, true), (Phase.Tight, true, true),
        (Phase.Main, false, false), (Phase.Main, true, false), (Phase.Tight, false, false), (Phase.Tight, true, false),
    };

    private IEnumerable<bool> PlainWays(Search s, List<(long X, long Y)> goal, Phase phase, bool strict)
    {
        var (c, from) = (s.Q.Class, s.Q.From);
        var routes = PlainRoutes(s, from, goal);
        var stop = from.Speed > 0 || from.W != 0 ? Halt(s, 0).F[^1].M : from;
        var after = from.Speed > 0 ? PlainRoutes(s, stop, goal) : routes;
        if (routes.Count == 0) yield break;
        if (phase == Phase.Main) s.InTheWay = null;
        else if (phase == Phase.GiveWay && s.InTheWay == null) yield break;
        s.Poor = PoorTicks(c, (from.Xmm, from.Ymm), routes[0]);
        // a ship under way has to bend first: no further than if it stopped and flew from there
        long line = Routes.Length(from.Xmm, from.Ymm, routes[0]), least = from.Speed == 0 || after.Count == 0 ? line : Math.Max(line, Flight.Slide(c, from.Speed) + Routes.Length(stop.Xmm, stop.Ymm, after[0]));
        s.MostWay = 1000 * (least * (!strict ? AtMostPercent : routes[0].Last < goal.Count ? StraightPercent : RoundPercent) / 100 + LittleMm);
        s.NoseAlong = strict && s.Q.Facing == null;
        foreach (bool astern in s.Told is bool a ? new[] { a } : BothEnds)
        {
            bool here = !astern || s.Q.Astern == true || goal.Count == 1 && IsStepBack(from, goal[0]), there = here || goal.Count == 1 && IsStepBack(stop, goal[0]);
            s.End = astern;
            if (phase == Phase.Main)
            {
                if (here) foreach (var w in Fly(routes, Full, AllBends, PlanKind.Normal)) yield return w;
                if (here && (from.Speed > 0 || routes[0].Last >= goal.Count)) foreach (var w in Turned()) yield return w;
                if (there && from.Speed > 0) foreach (var w in Halted(0, PlanKind.StopFirst)) yield return w;
                // a bend that is too tight at full speed
                if (here && Halting(s) && routes[0].Last >= goal.Count) foreach (var w in Slowing()) yield return w;
            }
            else if (phase == Phase.OtherSide)
            {
                // rounder ways that a ship under way flies sooner, because it need not stop for them
                if (!here) continue;
                s.MostWay = 1000 * (least * AtMostPercent / 100 + LittleMm); s.MustSave = Nothing(s) ? 0 : OtherSideSavesPercent;
                var others = OtherSides(s, from, goal, routes);
                foreach (var w in Fly(others, Full, AllBends, PlanKind.Normal)) yield return w;
                foreach (var w in Fly(others, Slow, OneBend, PlanKind.Slower)) yield return w;
                s.MustSave = 0;
            }
            else if (phase == Phase.Stops)
            {
                // from corner to corner in straight lines, with a stop at each
                if (there) foreach (var way in after)
                    if (Trial(s, FewCorners(way, stop, s.Rooms), new Style(astern, 100, 100, _p.LightUpDegrees) { CornerByCorner = true }, 0, PlanKind.LastWay)) yield return true;
            }
            else if (phase == Phase.Tight)
            {
                if (!here) continue;
                foreach (var w in Fly(routes, Full, AllBends, PlanKind.TightLightUp, _p.LightUpTightDegrees)) yield return w;
                if (Halting(s)) foreach (var w in Fly(routes, Slow, AllBends, PlanKind.Slower)) yield return w;
            }
            else
            {
                // somebody comes across the way: slower, round the place where they would meet, or behind it
                var met = s.InTheWay!.Value;
                long d = SpaceMath.Length(met.X - from.Xmm, met.Y - from.Ymm), wide = Widest(s.Q) + 2 * KeepOffMm;
                var round = new Circle(met.X, met.Y, Math.Min(d, wide));
                if (here) foreach (var w in Fly(routes, Slow, OneBend, PlanKind.GiveWay)) yield return w;
                if (here && d > wide / 2) foreach (var w in Try(s, AllRoutes(s, from, goal, new List<Circle>(s.Rooms) { round }), Full, OneBend, _p.LightUpDegrees, NoStop, PlanKind.GiveWay, round)) yield return w;
                if (here) foreach (var w in Creeping()) yield return w;
                if (there) foreach (int wait in Waits) foreach (var w in Halted(wait, PlanKind.GiveWay)) yield return w;
            }
        }

        // under way all the time, then turning on the spot
        IEnumerable<bool> Fly(List<Route> on, int[] speeds, int[] bends, PlanKind kind, int light = 0)
        {
            foreach (var (bend, rolls) in _p.WayPercent == 0 ? OnlySpin : bends.Length > 1 ? MostLikelyFirst : OneOfEach)
            {
                s.Rolls = rolls;
                foreach (var w in Try(s, on, speeds, new[] { bend }, light == 0 ? _p.LightUpDegrees : light, NoStop, kind)) yield return w;
            }
        }

        // first the turn, with some way on; then the way round the rocks from where it has ended
        IEnumerable<bool> Turned()
        {
            int to = SpaceMath.Direction(routes[0].X[0] - from.Xmm, routes[0].Y[0] - from.Ymm);
            foreach (var (rolls, percent) in from.Speed > 0 ? TurnsUnderWay : TurnsAtRest)
            {
                var style = new Style(s.End == true, percent, 100, _p.LightUpDegrees) { Rolls = rolls, TurnsTo = to, TurnPercent = percent };
                var turn = Turn(s, style);
                yield return true;
                if (turn.F.Length == 0 || !IsSafe(s, turn.F)) continue;
                foreach (var r in PlainRoutes(s, turn.F[^1].M, goal))
                    foreach (int bend in AllBends)
                        if (Trial(s, r, style with { BendPercent = bend }, NoStop, PlanKind.Normal)) yield return true;
            }
        }

        // it lets the other one pass, but it does not stand: slowly on meanwhile, straight or to one side, then the way from there
        IEnumerable<bool> Creeping()
        {
            int to = SpaceMath.Direction(routes[0].X[0] - from.Xmm, routes[0].Y[0] - from.Ymm);
            foreach (int way in CreepTurns.Select(turn => SpaceMath.Wrap((long)to + turn * SpaceMath.Degree)).Prepend(s.End == true ? SpaceMath.Wrap((long)from.H + SpaceMath.HalfTurn) : from.H))
                foreach (int ticks in Creeps)
                {
                    var style = new Style(s.End == true, OneBend[0], 100, _p.LightUpDegrees) { Rolls = true, TurnsTo = way, TurnPercent = CreepPercent, CreepTicks = ticks };
                    var slow = Turn(s, style);
                    yield return true;
                    if (slow.F.Length == 0 || !IsSafe(s, slow.F)) break;
                    foreach (var r in PlainRoutes(s, slow.F[^1].M, goal))
                        if (Trial(s, r, style, NoStop, PlanKind.GiveWay)) yield return true;
                }
        }

        // at full speed, but slower at each corner where that went wrong
        IEnumerable<bool> Slowing()
        {
            foreach (var r in routes.Take(FirstRoutes))
                foreach (bool rolls in RollsThenSpins)
                {
                    var style = new Style(s.End == true, OneBend[0], 100, _p.LightUpDegrees) { Rolls = rolls, SlowBends = true };
                    // as slowly as the last preview took them
                    if (rolls && s.Q.Hint is { Corners: not 0 } h && h.Route.Last == r.Last)
                    {
                        if (Trial(s, r, style with { Corners = h.Corners }, NoStop, PlanKind.Slower)) yield return true;
                        if (!Halting(s)) yield break;
                    }
                    int at = -1;
                    var was = style;
                    (long X, long Y) ended = (0, 0);
                    var passed = new long[Style.MostCorners];
                    for (int k = 0; k < MostSlowings; k++)
                    {
                        _trouble = -1;
                        bool flown = Trial(s, r, style, NoStop, PlanKind.Slower);
                        // while this search waits for its next turn the planner flies for others: what went wrong here is read before that
                        int trouble = _trouble;
                        Motion? last = _frames.Count == 0 ? null : _frames[^1].M;
                        _passedAt.CopyTo(passed, 0);
                        if (flown) yield return true;
                        if (Took(style))
                        {
                            // it gets through: and a little faster at each of them?
                            for (int c2 = Math.Min(r.Last, Style.MostCorners) - 1; c2 >= 0; c2--)
                                if (style.Step(c2) > 0)
                                {
                                    var faster = style.With(c2, style.Step(c2) - 1);
                                    if (Trial(s, r, faster, NoStop, PlanKind.Slower)) yield return true;
                                    if (Took(faster)) style = faster;
                                }
                            break;
                        }
                        if (trouble is < 0 or >= Style.MostCorners || last is not { } end) break;
                        // it ended in the same place again: the corner before it was the one
                        if (k > 0 && at > 0 && SpaceMath.Length(end.Xmm - ended.X, end.Ymm - ended.Y) < SamePlaceMm) { style = was; at--; }
                        else at = trouble;
                        ended = (end.Xmm, end.Ymm);
                        while (at >= 0 && style.Step(at) == Pilot.BendSteps.Length - 1) at--;
                        if (at < 0) break;
                        was = style;
                        style = style.With(at, Pilot.Slower(c, style, at, passed[at]));
                    }
                    if (!Halting(s)) yield break;
                }
        }

        bool Took(Style style) => s.Best?.Plan.Pieces is { IsEmpty: false } p && p[0].Style == style;

        IEnumerable<bool> Halted(int wait, PlanKind kind)
        {
            var before = Halt(s, wait);
            if (before.F.Length == 0) yield break;
            if (!IsSafe(s, before.F)) yield break;
            s.Rolls = false;
            foreach (var w in Try(s, PlainRoutes(s, before.F[^1].M, goal), Full, OneBend, _p.LightUpDegrees, wait, kind)) yield return w;
        }
    }

    private bool IsSafe(Search s, Frame[] flight)
    {
        var look = new Lookout(s.Q.Class, s.Rooms, Movers(s), s.Q.From, _scene.RadiusMm, _p, friends: s.Friends);
        for (int k = 0; k < flight.Length; k++) if (!look.Safe(flight[k].M, k + 1)) return false;
        return true;
    }

    /// <summary>The turn at the start of a flight, until the nose is near the direction and the ship flies that way, and on at that slow pace when it lets somebody pass. Empty when it does already.</summary>
    private (Frame[] F, Burners[] B) Turn(Search s, Style style)
    {
        var q = s.Q;
        int to = style.TurnsTo!.Value;
        style = style with { BendPercent = style.TurnPercent, SpeedPercent = style.CreepTicks > 0 ? style.TurnPercent : style.SpeedPercent };
        if (s.TurnOf == (q.Tick, style)) return s.Turn;
        var m = q.From;
        var far = new Route(new[] { m.Xmm + SpaceMath.Scale(4 * _scene.RadiusMm, SpaceMath.Sin(to)) }, new[] { m.Ymm + SpaceMath.Scale(4 * _scene.RadiusMm, SpaceMath.Cos(to)) }, new[] { true });
        long top = Flight.TopSpeed(q.Class, q.EngineHits);
        var pilot = new Pilot(q.Class, _p, q.EngineHits, far, style, m, q.Burners);
        var f = new List<Frame>();
        var b = new List<Burners>();
        int noseWish = m.H, longest = 4 * q.Class.QuarterTicks;
        while (f.Count < style.CreepTicks || f.Count < longest && Math.Abs(SpaceMath.Delta(style.Astern ? SpaceMath.Wrap((long)m.H + SpaceMath.HalfTurn) : m.H, to)) > style.LightUpDegrees * SpaceMath.Degree)
        {
            pilot.Steer(m, out var thrust, out int nose);
            Flight.Move(ref m, thrust, thrust.Main < 0 ? top * _p.BackSpeedPercent / 100 : top);
            if (nose >= 0) noseWish = nose;
            Flight.Swing(q.Class, ref m, noseWish);
            f.Add(new Frame(m, thrust)); b.Add(pilot.B);
        }
        Steps += f.Count;
        s.TurnOf = (q.Tick, style);
        return s.Turn = (f.ToArray(), b.ToArray());
    }

    /// <summary>The nose, or the stern of a ship that comes stern first, points along the last stretch of its way: its last leg, or its last kilometre when that is a bend.</summary>
    private static bool NoseIsAlong(int h, bool astern, Route r, in Motion start)
    {
        if (astern) h = SpaceMath.Wrap((long)h + SpaceMath.HalfTurn);
        int leg = r.Last > 0 ? SpaceMath.Direction(r.X[^1] - r.X[^2], r.Y[^1] - r.Y[^2]) : Routes.LastStretch(start.Xmm, start.Ymm, r);
        return Math.Min(Math.Abs(SpaceMath.Delta(h, leg)), Math.Abs(SpaceMath.Delta(h, Routes.LastStretch(start.Xmm, start.Ymm, r)))) <= NoseDegrees * SpaceMath.Degree;
    }

    /// <summary>The same way without the corners that can be left out: a ship that stops at each has as few as may be.</summary>
    private static Route FewCorners(Route r, in Motion from, List<Circle> rooms)
    {
        var keep = new List<int>();
        long x = from.Xmm, y = from.Ymm;
        for (int i = 0; i <= r.Last; i++)
        {
            int to = i;
            for (int k = i; k <= r.Last && (k == i || !r.Hard[k - 1]); k++) if (Routes.Clear(x, y, r.X[k], r.Y[k], rooms)) to = k;
            keep.Add(to);
            (x, y) = (r.X[to], r.Y[to]); i = to;
        }
        return new Route(keep.Select(i => r.X[i]).ToArray(), keep.Select(i => r.Y[i]).ToArray(), keep.Select(i => r.Hard[i]).ToArray());
    }

    internal static long Easy(long r) => r * EasyPercent / 100 + EasyMm;

    /// <summary>The rooms with some more room, but never more than there is at the start and at the goal.</summary>
    private static List<Circle> Easy(List<Circle> rooms, long x, long y, List<(long X, long Y)> goal, int share = 100) =>
        rooms.Select(c => c with { R = Math.Clamp(Math.Min(SpaceMath.Length(c.X - x, c.Y - y), goal.Min(g => SpaceMath.Length(c.X - g.X, c.Y - g.Y))), c.R, c.R + (Easy(c.R) - c.R) * share / 100) }).ToList();

    /// <summary>A place close behind the stern.</summary>
    internal static bool IsStepBack(in Motion m, (long X, long Y) p)
    {
        long dx = p.X - m.Xmm, dy = p.Y - m.Ymm;
        return SpaceMath.Length(dx, dy) < StepBackMm && Math.Abs(SpaceMath.Delta(SpaceMath.Wrap((long)m.H + SpaceMath.HalfTurn), SpaceMath.Direction(dx, dy))) <= StepBackDegrees * SpaceMath.Degree;
    }

    /// <summary>
    /// The straight line when it is free. Else the shortest way round, with those that are hardly longer; and as long as no other is much shorter, only those that
    /// pass every rock on the side on which the last preview passed it.
    /// </summary>
    private List<Route> PlainRoutes(Search s, in Motion from, List<(long X, long Y)> goal)
    {
        long x = from.Xmm, y = from.Ymm;
        var start = from;
        List<(Route R, long D)> Ways(List<Circle> rooms, int kind = 0) => AllRoutes(s, start, goal, rooms, kind).Select(r => (R: r, D: Routes.Length(x, y, r))).OrderBy(r => r.D).ToList();
        var all = Ways(Easy(s.Rooms, x, y, goal), 100);
        if (all.Count > 0 && all[0].R.Last < goal.Count) return new List<Route> { all[0].R };
        // the straight line, or a shorter way, may lead through a gap that is not wide enough for the little more room
        var close = Ways(s.Rooms);
        if (close.Count > 0 && close[0].R.Last < goal.Count) return close.Concat(all).Select(r => r.R).Take(2).ToList();
        if (close.Count > 0 && (all.Count == 0 || close[0].D * MuchSoonerPercent < all[0].D * 100))
        {
            // with as much more room as that gap allows. One that the ship only just fits through, creeping, is taken when the way round it is much longer
            var more = EasyShares.Select(share => Ways(Easy(s.Rooms, x, y, goal, share), share)).FirstOrDefault(w => w.Count > 0 && w[0].D * 100 <= close[0].D * EasyPercent);
            if (more != null || all.Count == 0 || close[0].D * SlotPercent < all[0].D * 100) all = (more ?? close).Concat(all).OrderBy(r => r.D).ToList();
        }
        if (all.Count == 0) return new List<Route>();
        if (goal.Count == 1) all = all.Select(r => (R: Straighter(r.R, start, s.Rooms), r.D)).ToList();
        long least = all[0].D;
        if (s.Q.Hint is { } h && all.Where(r => r.D * 100 <= least * OtherSidePercent && SameSides(r.R, x, y, h, s.Rooms)).ToList() is { Count: > 0 } same) all = same;
        least = all[0].D;
        return all.Where(r => r.D * 100 < least * MuchSoonerPercent).Select(r => r.R).Take(PlainWaysMost).ToList();
    }

    /// <summary>The ways round the rocks that pass one of them on another side than these do, none more than half as long again as the shortest. rule: m7-space-battle §7.10</summary>
    private List<Route> OtherSides(Search s, in Motion from, List<(long X, long Y)> goal, List<Route> than)
    {
        long x = from.Xmm, y = from.Ymm, least = Routes.Length(x, y, than[0]);
        var start = from;
        return AllRoutes(s, from, goal, Easy(s.Rooms, x, y, goal), 100).Select(r => goal.Count == 1 ? Straighter(r, start, s.Rooms) : r).Where(r => Routes.Length(x, y, r) * 100 <= least * AtMostPercent && !than.Any(o => SameSides(r, x, y, new Hint(o, x, y), s.Rooms)))
            .OrderBy(r => Routes.Length(x, y, r)).Take(OtherSidesMost).ToList();
    }

    /// <summary>A ship under way whose way round the rocks takes much longer than one that would come to its corners in time. rule: m7-space-battle §7.10</summary>
    private bool SlowToRound(Search s) => !Haste && s.Q.From.Speed > 0 && (Halting(s) || s.Best!.Plan.Pieces is { IsEmpty: false } p && p[0].Route is { Last: > 0 } r
        && Cost(s) * 100 > (Routes.Length(s.Q.From.Xmm, s.Q.From.Ymm, r) * 1000 / s.Q.Class.TopSpeed + s.Q.Class.BurnTicks + s.Q.Class.QuarterTicks) * SlowRoundPercent);

    /// <summary>A corner close before the goal is left out when the ship can fly straight to the goal from the one before it: the last stretch is long and straight.</summary>
    private static Route Straighter(Route r, in Motion from, List<Circle> rooms)
    {
        while (r.Last > 0 && SpaceMath.Length(r.X[^1] - r.X[^2], r.Y[^1] - r.Y[^2]) < LastLegMm
            && Routes.Clear(r.Last > 1 ? r.X[^3] : from.Xmm, r.Last > 1 ? r.Y[^3] : from.Ymm, r.X[^1], r.Y[^1], rooms))
            r = new Route(r.X[..^2].Append(r.X[^1]).ToArray(), r.Y[..^2].Append(r.Y[^1]).ToArray(), r.Hard[..^2].Append(r.Hard[^1]).ToArray());
        return r;
    }

    /// <summary>No rock lies between the two ways: they pass every one on the same side.</summary>
    private static bool SameSides(Route r, long x, long y, Hint h, List<Circle> rooms)
    {
        var ring = new List<(long X, long Y)> { (x, y) };
        for (int i = 0; i <= r.Last; i++) ring.Add((r.X[i], r.Y[i]));
        for (int i = h.Route.Last; i >= 0; i--) ring.Add((h.Route.X[i], h.Route.Y[i]));
        ring.Add((h.X, h.Y));
        foreach (var c in rooms)
        {
            int winds = 0;
            for (int i = 0; i < ring.Count; i++)
            {
                var (ax, ay) = ring[i]; var (bx, by) = ring[(i + 1) % ring.Count];
                if (ay <= c.Y == by <= c.Y) continue;
                long side = (bx - ax) * (c.Y - ay) - (by - ay) * (c.X - ax);
                if (by > ay ? side > 0 : side < 0) winds += by > ay ? 1 : -1;
            }
            if (winds != 0) return false;
        }
        return true;
    }

    private static readonly bool[] RollsThenSpins = { true, false }, RollsOnly = { true }, SpinsOnly = { false };

    private static readonly int[] AirShares = { 100, 50, 25 }; // of the little more room at the rocks, in percent, the widest first
    private const int WithAirWays = 2000;                      // such ways are kept apart from the others

    /// <summary>
    /// The ways to a place. A ship that looks for a target it does not see keeps off the rocks on its way by the same little more room as one with a Move, where the gaps allow it and it is hardly longer:
    /// a way that only just clears them is one that no curve can be flown on, only straight lines with a stop at every corner. rule: m7-space-battle §7.10, §10.5 (T749)
    /// </summary>
    private List<Route> WithAir(Search s, List<(long X, long Y)> goal)
    {
        var close = AllRoutes(s, s.Q.From, goal, s.Rooms);
        if (!s.Q.Attacks || s.Target != null || close.Count == 0 || close[0].Last < goal.Count) return close;
        long x = s.Q.From.Xmm, y = s.Q.From.Ymm, least = Routes.Length(x, y, close[0]);
        foreach (int share in AirShares)
            if (AllRoutes(s, s.Q.From, goal, Easy(s.Rooms, x, y, goal, share), WithAirWays + share) is { Count: > 0 } ways && Routes.Length(x, y, ways[0]) * 100 <= least * MuchSoonerPercent) return ways;
        return close;
    }

    private IEnumerable<bool> Ways(Search s, List<List<(long X, long Y)>> goals)
    {
        s.InTheWay = null; s.Poor = long.MaxValue;
        if (!s.Q.OnlyLastWay)
        {
            var routes = goals.Select(g => WithAir(s, g)).ToList();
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
        long spare = 2 * KeepOffMm + _p.ArriveM * 1000L, x = from.Xmm, y = from.Ymm;
        (long X, long Y)? last = null;
        for (int i = 0; i <= ways[0].Last; i++)
        {
            long dx = ways[0].X[i] - x, dy = ways[0].Y[i] - y, d = SpaceMath.Length(dx, dy);
            for (long k = 0; k <= d; k += UpToStepMm)
            {
                var at = (X: x + dx * k / Math.Max(1, d), Y: y + dy * k / Math.Max(1, d));
                foreach (var o in s.Q.Movers)
                    if (o.Settled && SpaceMath.Length(at.X - o.Rest.Xmm, at.Y - o.Rest.Ymm) < _p.PassMm(c, o.Class) + spare) { if (last != null) s.ShutBy = o.Id; return last; }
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
        long d = SpaceMath.Length(met.X - from.Xmm, met.Y - from.Ymm), wide = Widest(s.Q) + 2 * KeepOffMm;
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

    private const long GasSpareMm = 50_000, GasStepMm = 100_000; // a ship that looks for its target stops so far outside a cloud; it looks for that place in rings so far apart
    private const int GasTurn = 10 * SpaceMath.Degree;           // and in so many directions

    /// <summary>The rooms the ship's middle must stay out of: rocks, and places where other ships lie or will come to lie. rule: m7-space-battle §6.1, §6.2</summary>
    public List<Circle> Rooms(SpaceClass c, IReadOnlyList<Mover> movers, in Motion from, bool spare = true)
    {
        var rooms = new List<Circle>();
        long v = from.Speed, slide = Flight.Slide(c, v), x = from.Xmm, y = from.Ymm;
        long ex = v == 0 ? x : x + from.VX * slide / v, ey = v == 0 ? y : y + from.VY * slide / v;
        // a little more room than the battle asks for, but never more than there is right now
        void Add(long cx, long cy, long r, long more) => rooms.Add(new Circle(cx, cy, Math.Min(r + more, Math.Max(r, Routes.Near(x, y, ex, ey, cx, cy)))));
        foreach (var r in _scene.InTheWay(c)) Add(r.X, r.Y, r.R + c.RockRoomMm, spare ? RockSpareMm : 0);
        foreach (var o in movers)
        {
            if (!o.Settled) continue;
            var m = o.Rest;
            long least = _p.PassMm(c, o.Class);
            if (Routes.Near(x, y, ex, ey, m.Xmm, m.Ymm) >= least) Add(m.Xmm, m.Ymm, least, spare ? KeepOffMm : 0); // else that ship comes here once this one is gone
        }
        return rooms;
    }

    /// <summary>The clear space to the longest ship around: nobody knows here which one it met.</summary>
    private long Widest(in PlanRequest q)
    {
        long wide = _p.ClearSpaceM * 1000L;
        foreach (var o in q.Movers) wide = Math.Max(wide, _p.ClearMm(q.Class, o.Class));
        return wide;
    }

    /// <summary>The rooms of this search from where the ship is now. drifts: it has no way and only keeps some along its nose: that never leads into a cloud, however far it is round it. rule: m7-space-battle §10.9</summary>
    public void LayRooms(Search s, bool drifts = false)
    {
        s.Rooms = Rooms(s.Q.Class, s.Q.Movers, s.Q.From); s.Clouds = null;
        if (!s.RoundGas) return;
        (long X, long Y)? to = s.Target is { } t ? (t.At(0).Xmm, t.At(0).Ymm) : s.Q.Points.Count > 0 ? s.Q.Points[^1] : null;
        var round = new List<Circle>(); s.Clouds = _p.RoundGasPercent > 0 ? new List<Circle>() : null; // 0: as before order 234
        foreach (var g in _scene.Gas)
        {
            if (FliesRound(g, s.Q, to)) round.AddRange(g.Circles);
            if (s.Clouds != null && (to is not { } p || !g.Circles.Any(c => SpaceMath.Length(p.X - c.X, p.Y - c.Y) < c.R))) s.Clouds.AddRange(g.Circles);
        }
        // from afar it goes through where the way round is much longer; from where its guns reach the target already it goes into none, and shoots from here
        if (!drifts && to is { } there && !(s.Target != null && InReach(s.Q, there)) && TooFarRound(s.Q, there, round)) return;
        s.Rooms.AddRange(round);
    }

    private static bool InReach(in PlanRequest q, (long X, long Y) to) => SpaceMath.Length(to.X - q.From.Xmm, to.Y - q.From.Ymm) < q.Class.LongReachMm;

    /// <summary>
    /// The way round these clouds is so much longer than the one through them that nobody would fly it: three banks of dust across the whole field made every hunt in the Dust Ring
    /// twice as long as a Move to the same place. Asked of the rocks and the clouds alone, from where the ship is now. rule: m7-space-battle §10.9 (RoundGasPercent)
    /// </summary>
    private bool TooFarRound(in PlanRequest q, (long X, long Y) to, List<Circle> clouds)
    {
        long x = q.From.Xmm, y = q.From.Ymm;
        if (_p.RoundGasPercent == 0 || !clouds.Exists(c => Routes.Near(x, y, to.X, to.Y, c.X, c.Y) < c.R)) return false;
        var goal = new List<(long X, long Y)> { to }; var rocks = Rooms(q.Class, Array.Empty<Mover>(), q.From);
        long Shortest(in Motion from, List<Circle> clouded) { long least = long.MaxValue; foreach (var r in LookForRoutes(null, from, goal, [.. rocks, .. clouded])) least = Math.Min(least, Routes.Length(x, y, r)); return least; }
        long through = Shortest(q.From, []); if (through == long.MaxValue) return false;
        long round = Shortest(q.From, clouds); return round == long.MaxValue || round * 100 > through * _p.RoundGasPercent;
    }

    /// <summary>
    /// In the gas a ship sees next to nothing. An attack flies round a cloud, but not when its target is in there out of reach, nor when the ship is in it itself or cannot stop
    /// before it any more. rule: m7-space-battle §10.9
    /// </summary>
    private bool FliesRound(SpaceShape gas, in PlanRequest q, (long X, long Y)? target)
    {
        long v = q.From.Speed, slide = Flight.Slide(q.Class, v), x = q.From.Xmm, y = q.From.Ymm;
        long ex = v == 0 ? x : x + q.From.VX * slide / v, ey = v == 0 ? y : y + q.From.VY * slide / v;
        foreach (var c in gas.Circles) if (Routes.Near(x, y, ex, ey, c.X, c.Y) <= c.R || target is { } t && SpaceMath.Length(t.X - c.X, t.Y - c.Y) < c.R && (_p.RoundGasPercent == 0 || !InReach(q, t))) return false;
        return true;
    }

    /// <summary>The nearest place to this one that is out of the gas, off the rocks and on the field. rule: m7-space-battle §10.9</summary>
    public (long X, long Y) OutOfGas(SpaceClass c, long x, long y)
    {
        bool Out(long px, long py) => !_scene.Gas.Any(g => g.Circles.Any(o => SpaceMath.Length(px - o.X, py - o.Y) < o.R + GasSpareMm));
        if (Out(x, y)) return (x, y);
        for (long r = GasStepMm; r < _scene.RadiusMm; r += GasStepMm)
            for (int a = 0; a < SpaceMath.Turn; a += GasTurn)
            {
                long px = x + SpaceMath.Scale(r, SpaceMath.Sin(a)), py = y + SpaceMath.Scale(r, SpaceMath.Cos(a));
                if (Out(px, py) && SpaceMath.Length(px, py) < _scene.RadiusMm - 2000 && _scene.RockCircles.All(o => SpaceMath.Length(px - o.X, py - o.Y) >= o.R + c.RockRoomMm + RockSpareMm)) return (px, py);
            }
        return (x, y);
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

    /// <summary>The corners of the shortest way round the rocks to a place, with that place; null when none leads there. rule: m7-space-battle §19.1</summary>
    public Route? ShortestWay(SpaceClass c, in Motion from, (long X, long Y) to)
    {
        long lines = 0, x = from.Xmm, y = from.Ymm;
        var found = Routes.Find(x, y, to.X, to.Y, Rooms(c, Array.Empty<Mover>(), from), _scene.RadiusMm - 1000, RingPercent, true, ref lines);
        Steps += lines / LinesPerStep;
        return found.Count == 0 ? null : found[0];
    }

    /// <summary>
    /// The place asked for, or the nearest one off the rocks and on the field that a way leads to: among the rocks there may be a hole that is shut in all round, or whose gaps are too narrow for this
    /// ship. Ships move, so they do not count. rule: m7-space-battle §8 (Move)
    /// </summary>
    public (long X, long Y) Reachable(SpaceClass c, (long X, long Y) want, in Motion from)
    {
        var on = OnField(want);
        var shut = new List<Circle>();
        while (true)
        {
            var place = FreePlace(c, on, Array.Empty<Mover>(), from, shut, true);
            if (place == on ? !InHole(c, place, from) : HasWay(c, from, new[] { place })) return place;
            if (place == on || shut.Count == MostHoles) return OutOfHole(c, on, from) ?? place;
            shut.Add(new Circle(place.X, place.Y, HoleMm));
        }
    }

    private bool InHole(SpaceClass c, (long X, long Y) p, in Motion from) => Routes.ShutOff(from.Xmm, from.Ymm, p.X, p.Y, Rooms(c, Array.Empty<Mover>(), from), _scene.RadiusMm - 1000) && !HasWay(c, from, new[] { p });

    private const long HoleStepMm = 250_000;    // it looks for a place outside the hole in rings so far apart,
    private const int HoleRings = 24, HoleTurn = 15 * SpaceMath.Degree; // so many of them, and in so many directions;
    private const long HoleEdgeMm = 50_000;     // then so exactly on the way back to where it was sent

    /// <summary>The nearest place to this one, which lies in a hole, that a way leads to. Null when there is none: the ship itself is shut in so closely that it has no room at all. rule: m7-space-battle §8 (Move)</summary>
    private (long X, long Y)? OutOfHole(SpaceClass c, (long X, long Y) want, in Motion from)
    {
        long field = _scene.RadiusMm - 1000, fx = from.Xmm, fy = from.Ymm;
        var rooms = Rooms(c, Array.Empty<Mover>(), from);
        var free = _scene.RockCircles.Select(r => r with { R = Easy(r.R + c.RockRoomMm + RockSpareMm) }).ToList();
        bool Open(long x, long y) => Free(x, y, free, field) && !Routes.ShutOff(fx, fy, x, y, rooms, field);
        int back = SpaceMath.Direction(fx - want.X, fy - want.Y); // of places as near the one on the ship's side
        for (int ring = 1; ring <= HoleRings; ring++)
            for (int k = 0; k < SpaceMath.Turn / HoleTurn; k++)
            {
                int a = SpaceMath.Wrap(back + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * (long)HoleTurn);
                long d = ring * HoleStepMm, sin = SpaceMath.Sin(a), cos = SpaceMath.Cos(a);
                if (!Open(want.X + SpaceMath.Scale(d, sin), want.Y + SpaceMath.Scale(d, cos))) continue;
                while (d > HoleEdgeMm && Open(want.X + SpaceMath.Scale(d - HoleEdgeMm, sin), want.Y + SpaceMath.Scale(d - HoleEdgeMm, cos))) d -= HoleEdgeMm;
                var place = (want.X + SpaceMath.Scale(d, sin), want.Y + SpaceMath.Scale(d, cos));
                if (HasWay(c, from, new[] { place })) return place;
            }
        return null;
    }

    /// <summary>
    /// The place asked for, or the nearest allowed one: off the rocks, on the field, clear of where other ships lie or come to lie. A friend shuts the room of its hull only, for the nose that
    /// this one will have there: the ordered one, else the way it comes. rule: m7-space-battle §6.1, §7.5
    /// </summary>
    public (long X, long Y) FreePlace(SpaceClass c, (long X, long Y) want, IReadOnlyList<Mover> movers, in Motion from, IReadOnlyList<Circle>? shut = null, bool easy = false, int? facing = null)
    {
        long field = _scene.RadiusMm - 1000, spare = 2 * KeepOffMm + _p.ArriveM * 1000L, air = (_p.HullGapM + _p.ArriveM) * 1000L;
        var rooms = new List<Circle>(shut ?? Array.Empty<Circle>());
        foreach (var r in _scene.RockCircles) rooms.Add(r with { R = easy ? Easy(r.R + c.RockRoomMm + RockSpareMm) : r.R + c.RockRoomMm + RockSpareMm });
        int nose = facing ?? (SpaceMath.Length(want.X - from.Xmm, want.Y - from.Ymm) > ComesFromMm ? SpaceMath.Direction(want.X - from.Xmm, want.Y - from.Ymm) : from.H);
        var hulls = new List<(long X, long Y, Hulls Room, long Far)>();
        foreach (var o in movers)
        {
            if (!o.Settled || o.Leaves) continue;
            var m = o.Rest;
            if (_p.HullGapM < 0 || o.Class.Side != c.Side) rooms.Add(new Circle(m.Xmm, m.Ymm, _p.ClearMm(c, o.Class) + spare));
            else hulls.Add((m.Xmm, m.Ymm, new Hulls(o.Class, m.H, c, nose), (o.Class.LengthMm + o.Class.WidthMm + c.LengthMm + c.WidthMm) / 2 + 2 * air));
        }
        bool Allowed(long x, long y)
        {
            foreach (var h in hulls) if (Math.Abs(x - h.X) < h.Far && Math.Abs(y - h.Y) < h.Far && h.Room.Air(x - h.X, y - h.Y) < air) return false;
            return Free(x, y, rooms, field);
        }
        if (Allowed(want.X, want.Y)) return want;
        (long X, long Y) best = (from.Xmm, from.Ymm);
        long bestD = long.MaxValue;
        void Look(long x, long y)
        {
            long d = SpaceMath.Length(x - want.X, y - want.Y);
            if (d < bestD && Allowed(x, y)) { bestD = d; best = (x, y); }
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
        // beside a hull the nearest place lies on one of the lines along it: straight across from the place asked for, or where two lines cross, or a line and a circle
        var lines = new List<(long X, long Y, long Off)>();
        foreach (var h in hulls.OrderBy(h => SpaceMath.Length(h.X - want.X, h.Y - want.Y) - h.Far))
        {
            if (SpaceMath.Length(h.X - want.X, h.Y - want.Y) - h.Far > bestD) break;
            int first = lines.Count;
            h.Room.Lines(lines, h.X - want.X, h.Y - want.Y, air + LineSpareMm);
            for (int i = first; i < lines.Count; i++)
            {
                var (nx, ny, off) = lines[i];
                if (Math.Abs(off) < bestD) Look(want.X + SpaceMath.Scale(off, nx), want.Y + SpaceMath.Scale(off, ny));
            }
            for (int i = first; i < lines.Count; i++)
            {
                var (nx, ny, off) = lines[i];
                if (Math.Abs(off) >= bestD) continue;
                for (int j = 0; j < i; j++)
                {
                    long cross = SpaceMath.Scale(nx, lines[j].Y) - SpaceMath.Scale(ny, lines[j].X);
                    if (Math.Abs(cross) < SpaceMath.Unit / 100 || Math.Abs(lines[j].Off) >= bestD) continue;
                    Look(want.X + (off * lines[j].Y - lines[j].Off * ny) / cross, want.Y + (lines[j].Off * nx - off * lines[j].X) / cross);
                }
                foreach (var r in rooms.Append(new Circle(0, 0, field - 200)))
                {
                    long cx = r.X - want.X, cy = r.Y - want.Y, rim = r.R + LineSpareMm, to = off - SpaceMath.Scale(cx, nx) - SpaceMath.Scale(cy, ny);
                    if (Math.Abs(to) >= rim || SpaceMath.Length(cx, cy) - rim > bestD) continue;
                    long along = SpaceMath.Root(rim * rim - to * to), fx = r.X + SpaceMath.Scale(to, nx), fy = r.Y + SpaceMath.Scale(to, ny), sx = SpaceMath.Scale(along, ny), sy = SpaceMath.Scale(along, nx);
                    Look(fx + sx, fy - sy); Look(fx - sx, fy + sy);
                }
            }
        }
        // a ring that is nowhere nearer than the best place is not walked round; the nearest ones first
        foreach (var (r, _) in rooms.Append(new Circle(0, 0, field - 200)).Select(r => (r, D: Math.Abs(SpaceMath.Length(r.X - want.X, r.Y - want.Y) - r.R - 100) - 10)).OrderBy(r => r.D).TakeWhile(r => r.D < bestD)) Ring(r.X, r.Y, r.R + 100);
        return best;
    }

    internal const long ComesFromMm = 200_000; // over so short a way a ship does not turn its nose: it slides there
    private const long LineSpareMm = 100;     // so far outside the shut room a place is looked for, for the rounding

    private static bool Free(long x, long y, List<Circle> rooms, long field)
    {
        if (SpaceMath.Length(x, y) > field) return false;
        foreach (var r in rooms) if (SpaceMath.Length(x - r.X, y - r.Y) < r.R) return false;
        return true;
    }

    /// <summary>Whole ways through all points: every choice at the first blocked leg, the shortest way for the others.</summary>
    private List<Route> AllRoutes(Search? s, in Motion from, List<(long X, long Y)> points, List<Circle> rooms, int kind = 0) => OnOneSide(s, from, points, rooms, EveryRoute(s, from, points, rooms, kind));

    private List<Route> EveryRoute(Search? s, in Motion from, List<(long X, long Y)> points, List<Circle> rooms, int kind)
    {
        if (s?.Q.Lately is not { } lately || rooms.Count <= Routes.Crowd) return LookForRoutes(s, from, points, rooms);
        if (lately.Again(kind, s.Q.Tick, from.Xmm, from.Ymm, points, rooms) is { } same) { Steps += (same.Count + 1) * rooms.Count / LinesPerStep; return same; }
        var found = LookForRoutes(s, from, points, rooms);
        lately.Keep(kind, s.Q.Tick, from.Xmm, from.Ymm, points, found);
        return found;
    }

    private const int SamePercent = 110; // ships of one order pass the rocks on the same side as the first of them, unless that is so much longer for them. rule: m7-space-battle §7.11
    private const int LeavesThemPercent = 150, WaitsWithThemTicks = 100; // on its way one leaves them only when the way with them takes so much longer, or has been shut for so long

    /// <summary>
    /// Only the ways that pass the rocks with the first of the ships that got this order together, when one of them is not much longer than the shortest; when there is none among them, it is looked for.
    /// A ship whose straight way is free flies straight, unless a great rock lies between them then. rule: m7-space-battle §7.11
    /// </summary>
    private List<Route> OnOneSide(Search? s, in Motion from, List<(long X, long Y)> points, List<Circle> rooms, List<Route> routes)
    {
        if (s?.Q.Side is not { } side || s.OwnSide || s.Yields || points.Count != 1 || routes.Count == 0) return routes;
        long x = from.Xmm, y = from.Ymm;
        if (routes.Find(r => r.Last == 0) is { } straight && side.Together(x, y, straight, _scene)) return routes;
        var shortest = routes.MinBy(r => Routes.Length(x, y, r))!;
        long most = Routes.Length(x, y, shortest) * SamePercent / 100;
        if (routes.Where(r => Routes.Length(x, y, r) <= most && side.Along(x, y, r, _scene)).ToList() is { Count: > 0 } with) { s.SideFound = true; return with; }
        var key = (x, y, points[0].X, points[0].Y, rooms.Sum(c => c.R));
        if (!s.WithFirst.TryGetValue(key, out var found))
        {
            long lines = 0;
            found = new List<Route>();
            foreach (int ring in new[] { RingPercent, WideRingPercent })
                if ((ring == RingPercent || !Haste) && side.With(x, y, points[0].X, points[0].Y, shortest, most, rooms, _scene, ring, Haste, ref lines) is { } r) found.Add(r);
            Steps += lines / LinesPerStep;
            s.WithFirst.Add(key, found);
        }
        if (found.Count == 0) return s.SideFound ? found : routes; // with a friend to be flown round there is no room on that side: another flight then, not the other side
        s.SideFound = true;
        return found;
    }

    private List<Route> LookForRoutes(Search? s, in Motion from, List<(long X, long Y)> points, List<Circle> rooms)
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
                    r = Routes.Find(x, y, px, py, rooms, _scene.RadiusMm - 1000, ring, choice >= 0, ref lines, Haste);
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
            if (legs.All(l => l.All(r => r.Last == 0)) || Haste) break; // open water: the ring makes no difference; and in haste one ring has to do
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
                        if (Trial(s, r, new Style(astern, bend, speed, lightUp) { Rolls = s.Rolls, Curves = s.Curves && s.Rolls && !astern, SlowBends = slowBends }, wait, kind, round)) yield return true;
                    }
    }

    /// <summary>Brake to a stop first, wait if asked to, then the best way from there. rule: m7-space-battle §7.4</summary>
    private IEnumerable<bool> StopFirst(Search s, List<(long X, long Y)> points, int wait, PlanKind kind)
    {
        var before = Halt(s, wait);
        if (before.F.Length == 0) yield break;
        var look = new Lookout(s.Q.Class, s.Rooms, Movers(s), s.Q.From, _scene.RadiusMm, _p, friends: s.Friends);
        for (int k = 0; k < before.F.Length; k++) if (!look.Safe(before.F[k].M, k + 1)) yield break; // somebody comes too close while it stops and waits
        var routes = AllRoutes(s, before.F[^1].M, points, s.Rooms);
        bool give = kind == PlanKind.GiveWay;
        foreach (var w in Try(s, routes, give || s.Best != null ? Full : FullAndSlow, give || s.Best != null ? OneBend : AllBends, give ? _p.LightUpDegrees : _p.LightUpTightDegrees, wait, kind)) yield return w;
    }

    /// <summary>Where the ship would lie if it braked now. Asked for each time: a search goes on over several ticks, and the ship may have come to rest since.</summary>
    private Motion Rest(Search s) => Halt(s, 0).F is { Length: > 0 } f ? f[^1].M : s.Q.From;

    /// <summary>It brakes and turns no more; then it waits so long, and may turn its nose there meanwhile.</summary>
    private (Frame[] F, Burners[] B) Halt(Search s, int wait, int? nose = null)
    {
        if (s.HaltOf == (s.Q.Tick, wait, nose)) return s.Halt;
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
        for (int k = 0; k < wait; k++) { burn.MainTicks++; burn.JetTicks++; if (nose is int to) Flight.Swing(q.Class, ref m, to); f.Add(new Frame(m, Thrust.None)); b.Add(burn); }
        Steps += f.Count;
        s.HaltOf = (s.Q.Tick, wait, nose);
        return s.Halt = (f.ToArray(), b.ToArray());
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
        foreach (bool astern in s.Yields ? BothEnds : new[] { s.SternFirst == true })
            foreach (var r in AllRoutes(s, Rest(s), points, s.Rooms))
                if (Trial(s, r, new Style(astern, 100, 100, _p.LightUpDegrees) { CornerByCorner = true }, 0, PlanKind.LastWay) && !(any && s.Best != null)) yield return true;
    }

    /// <summary>
    /// The ships a flight keeps clear of. A bold one leaves the moving ones to the safe stop, but a bigger friend is there even when it has to brake for it, for a
    /// small ship a bigger enemy too that is not its target, and one without engines cannot brake. A small ship that hunts leaves the hunted one to the safe stop too: no way at it would be clear of it for long.
    /// The bigger enemy is taken to fly straight on: a way that counts on its brakes ends before its bow, and the small ship stands there (T472). rule: m7-space-battle §7.5, §7.10, §10.7
    /// </summary>
    private IReadOnlyList<Mover> Movers(Search s)
    {
        IEnumerable<Mover> all = s.Q.Movers;
        if (s.Q.Stern.Kind == PostKind.Closing && s.Target is { } hunted) all = all.Where(o => o.Id != hunted.Id);
        else if (!s.Bold) return s.Q.Movers;
        // a small one flies past its big friend as that one flies: taken for a wall that stops where it is, the friend ahead sent it off on a loop. rule: m7-space-battle §7.5 (order 183)
        bool past = _p.RealShells && s.Q.Class.Small;
        return (s.Bold ? all.Where(o => o.Standing || o.Drifts || Bigger(o, s)).Select(o => o.Standing || !o.Friend || past ? o : o.Braked()) : all).ToList();
    }
    private static bool Bigger(Mover o, Search s) => s.Q.KeepsWay && (o.Friend || s.Q.Class.Small && o.Id != s.Target?.Id) && o.Class.LengthMm > s.Q.Class.LengthMm;

    /// <summary>The longest flight that could still beat the best one.</summary>
    private long Limit(Search s) => s.Best == null ? Math.Min(LongestFlight, s.NotAfter - s.Q.Tick)
        : s.MustSave > 0 ? Cost(s) * (100 - s.MustSave) / 100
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
        if (!s.Fresh || s.Bold != b.Plan.Bold || s.MustSave > 0) return cost < Limit(s);
        bool tie = Math.Abs((long)cost - b.Cost) * 100 <= (long)Math.Min(cost, b.Cost) * _p.TieTicksPercent;
        bool calmer = burns != b.Burns ? burns < b.Burns : slowest / 100_000 != b.Slowest / 100_000 ? slowest > b.Slowest : way < b.Way;
        return tie ? calmer : cost < b.Cost;
    }

    /// <summary>How long the ship of the last trial flight hardly moves on its way, in ticks, and while it waits before it sets out. rule: m7-space-battle §7.10, §10.12</summary>
    private int Stands(SpaceClass c, Frame[]? waits = null)
    {
        int n = 0;
        foreach (var f in waits ?? Array.Empty<Frame>()) if (f.M.Speed * 20 < c.TopSpeed) n++;
        for (int k = 0; k < _frames.Count; k++) if (_frames[k].M.Speed * 20 < c.TopSpeed) n++;
        return n;
    }

    private static long Flown(Motion from, Frame[] flight)
    {
        long way = 0;
        foreach (var f in flight) { way += SpaceMath.Length(f.M.X - from.X, f.M.Y - from.Y); from = f.M; }
        return way;
    }

    /// <summary>Where the nose points when it sets out on this way.</summary>
    private static int Along(Route route, Style style, in Motion from) => SpaceMath.Wrap((long)SpaceMath.Direction(route.X[0] - from.Xmm, route.Y[0] - from.Ymm) + (style.Astern ? SpaceMath.HalfTurn : 0));

    private const int LongStandTicks = 200; // nor one on which it hardly moves for longer. rule: m7-space-battle §10.12

    /// <summary>How long a ship of this class turns on this flight, in ticks: a quarter turn is <see cref="SpaceClass.QuarterTicks"/>.</summary>
    internal static long TurnTicks(SpaceClass c, in Motion from, IEnumerable<Frame> flight)
    {
        long turned = 0;
        int h = from.H;
        foreach (var f in flight) { turned += Math.Abs(SpaceMath.Delta(h, f.M.H)); h = f.M.H; }
        return turned * c.QuarterTicks / (90L * SpaceMath.Degree);
    }

    /// <summary>Flies one way ahead and keeps it when it is the best so far. False when it was not worth flying at all.</summary>
    private bool Trial(Search s, Route route, Style style, int wait, PlanKind kind, Circle? round = null)
    {
        var q = s.Q;
        var c = q.Class;
        // a big ship on every way that is tried, whatever it was ordered to do. rule: m7-space-battle §7.3 (order 175)
        if (_p.RealShells && !c.Small && (q.KeepsWay || route.Last == 0)) style = style with { BrakesOn = true };
        (Frame[] F, Burners[] B)? before = style.TurnsTo != null ? Turn(s, style) : wait == NoStop || style.CornerByCorner && q.From.Speed == 0 && q.From.W == 0 ? null : Halt(s, wait, wait > 0 && q.TurnsMeanwhile ? Along(route, style, Rest(s)) : null);
        int lead = before?.F.Length ?? 0;
        var m = lead > 0 ? before!.Value.F[^1].M : q.From;
        long top = Flight.TopSpeed(c, q.EngineHits), topAstern = top * _p.BackSpeedPercent / 100; // rule: m7-space-battle §4.5
        // no use flying on once the best is beaten in time by more than the margins
        long far = Routes.Length(m.Xmm, m.Ymm, route) * 1000 / (c.TopSpeed * (style.SlowBends ? 100 : style.SpeedPercent) / 100 * (style.Astern ? _p.BackSpeedPercent : 100) / 100);
        long most = Limit(s), limit = Math.Min(most, style.CornerByCorner ? LongestFlight : Math.Min(LongestFlight, lead + far * 3 / 2 + 4 * c.BurnTicks + 3 * c.QuarterTicks));
        int margin = style.Astern && s.SternFirst == null ? 100 + _p.BackwardMarginPercent : 100;
        if (s.Best != null && (lead + far * ShortestPercent / 100) * margin / 100 > most) return false;
        if (kind != PlanKind.Normal && (s.ForFriend || MindsFriend(s))) return false; // nobody waits, stops or creeps for that. rule: m7-space-battle §6.1 (order 184)
        Trials++;
        var burners = lead > 0 ? before!.Value.B[^1] : q.Burners;
        var pilot = new Pilot(c, _p, q.EngineHits, route, style, m, burners);
        _frames.Clear(); _burners.Clear();
        int lastBurn = -1, noseWish = m.H;
        long way = style.TurnsTo != null ? Flown(q.From, before!.Value.F) : lead > 0 ? 1000 * Flight.Slide(c, q.From.Speed) : 0, slowest = long.MaxValue;
        int burns = 0;
        bool lit = burners.Main;
        var look = new Lookout(c, round is { } more ? new List<Circle>(s.Rooms) { more } : s.Rooms, Movers(s), q.From, _scene.RadiusMm, _p, s.NoSpare ? 0 : KeepOffMm, friends: s.Friends);
        var holds = Holds(s);
        var passes = new List<int>();
        int wide = -1, at = 0;
        Array.Fill(_passedAt, long.MaxValue);
        int away = 0, turns = lead > 0 ? AwayTicks : StartsAwayTicks + Brakes(q);
        for (int k = 0; ; k++)
        {
            if (lead + k > limit) { _trouble = wide < 0 ? route.Last - 1 : wide; return true; }
            Steps++;
            if (!pilot.Steer(m, out var thrust, out int nose)) break;
            while (passes.Count < pilot.Passed) passes.Add(q.Tick + lead + k);
            for (; at < pilot.Next; at++) if (at < _passedAt.Length) _passedAt[at] = m.Speed;
            Flight.Move(ref m, thrust, thrust.Main < 0 ? topAstern : top);
            if (thrust.Main != 0) lastBurn = _frames.Count;
            if (nose >= 0) noseWish = nose;
            Flight.Swing(c, ref m, noseWish);
            long v = SpaceMath.Length(m.VX, m.VY);
            way += v;
            if (way > s.MostWay) { _trouble = wide < 0 ? route.Last - 1 : wide; return true; }
            if (wide < 0 && pilot.IsWide(m)) wide = pilot.Trouble(m);
            if (!pilot.Braking) slowest = Math.Min(slowest, v);
            if (pilot.B.Main && !lit) burns++;
            lit = pilot.B.Main;
            if (!look.Safe(m, lead + k + 1)) { s.Inside ??= look.Inside; s.InTheWay ??= look.Met; _trouble = look.Met == null ? pilot.Trouble(m) : -1; return true; }
            away = holds != null && FliesAway(c, m, holds.At(lead + k + 1), top) ? away + 1 : 0;
            if (away > (k == away - 1 ? turns : AwayTicks)) return true;
            _frames.Add(new Frame(m, thrust)); _burners.Add(pilot.B);
        }
        if (_frames.Count == 0 && lead == 0) { Flight.StopSwing(c, ref m); _frames.Add(new Frame(m, Thrust.None)); _burners.Add(pilot.B); } // it is there already, and its nose swings out as ever: it does not stand still for a tick. rule: m7-space-battle §5.2
        int arrive = lead + _frames.Count, last = lastBurn >= 0 ? lead + lastBurn : style.TurnsTo != null ? lead - 1 : -1; // the first turn may have been the last burn
        if (q.Facing is int facing) arrive = Math.Max(arrive, lead + lastBurn + 1 + SwingTicks(c, lastBurn >= 0 ? _frames[lastBurn].M : m, facing));
        if (s.NoseAlong)
        {
            var start = lead > 0 ? before!.Value.F[^1].M : q.From;
            if (!NoseIsAlong(m.H, style.Astern, route, start)) { _trouble = route.Last - 1; return true; }
        }
        int cost = arrive * margin / 100 + (c.Small || !q.Plain ? 0 : Stands(c, before?.F) / StandPart); // also what it waits for a friend before it sets off (T269)
        if (cost > s.CostsAtMost || !Better(s, cost, burns, slowest, way) || GoesInside(s, before?.F) || ForLittle(s, before?.F, style.Astern, true)) return true;
        if ((s.ForFriend || MindsFriend(s)) && Loops(s, route, before?.F, _frames)) return true;
        if (q.TurnsAtMost > 0 && (s.Target != null || s.Yields) && TurnTicks(c, q.From, (before?.F ?? Enumerable.Empty<Frame>()).Concat(_frames)) > q.TurnsAtMost) return true;
        if (q.TurnsAtMost > 0 && s.Target != null && Stands(c, style.TurnsTo == null ? before?.F : null) > LongStandTicks) return true;
        var frames = new Frame[lead + _frames.Count];
        var lights = new Burners[frames.Length];
        if (before is { } bf) { bf.F.CopyTo(frames, 0); bf.B.CopyTo(lights, 0); }
        _frames.CopyTo(frames, lead); _burners.CopyTo(lights, lead);
        if (s.NoStand && (StandsStill(c, frames) || OutAndAway(c, s.Target!, frames) > HunterAwayTicks)) return true; // rule: m7-space-battle §10.7 (order 174)
        // after the last burn the nose is free: it turns to the arrival facing while the ship slides. rule: m7-space-battle §5.3, §8 (Move)
        if (q.Facing is int face)
        {
            int k = last + 1;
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
            Frames = frames, Burners = lights, Start = q.Tick, LastBurn = last, Astern = style.Astern, Kind = kind,
            GoalX = goal.X, GoalY = goal.Y, Bold = s.Bold, Anew = s.Why == PlanReason.Blocked, FirstPoint = q.PlansTo - passes.Count + 1, Passes = passes.ToArray(),
            Pieces = ImmutableArray.Create(new Piece(route, style, wait, kind, round, s.Bold) { From = q.PlansTo - Math.Max(1, q.Points.Count) + 1, To = q.PlansTo, Later = s.Later }),
        }, cost, burns, slowest, way) { Side = s.Attack.PassSide };
        s.Fresh = true;
        return true;
    }

    // ---- the attack of a side-on ship

    private const int RoundTicks = 1200;       // the flight round a target is laid out this far ahead: two minutes
    private static readonly int[] Wide = { 130, 170 }; // percent of good range: ways round that are tried when none in range is free
    private const int CrawlPercent = 25;       // of top speed: slower than this a ship may change sides as it likes
    private const int WorthLeaving = 300;      // a ship that stands and fights leaves by a way that is free for half a minute at least
    private const int ShortestRound = 100;     // a flight that is blocked sooner is no flight; any other may be laid out on before its end

    /// <summary>
    /// Round the target: glide past with the flank on it, burn round, glide again, without a stop. Flown ahead on either side, at three distances, and with
    /// a turn back to the other side when rocks, the edge or another ship are in the way; the flight with the most time on the target wins. Nothing is found when
    /// all are blocked soon. The side it was on before is the attack's PassSide: +1 has the target to starboard, -1 to port, 0 no side yet. rule: m7-space-battle §10.3
    /// </summary>
    public IEnumerable<bool> Round(Search s, bool stands)
    {
        s.Stays = Stays(s);
        int side = s.Attack.PassSide;
        int[] near = { _p.PassPercent, _p.PassNearPercent, _p.PassFarPercent };
        bool free = false; // a way that nothing blocks for the whole time

        // the first time the better side; after that it stays on its side as long as that way is free, and turns back only when it is not. From a crawl both
        // sides cost the same: then the way counts to which its nose already points
        // pressing on it has come to fire with its other flank: what it had to starboard before does not bind it, it would have to turn right round on the spot. rule: m7-space-battle §10.11
        bool other = Crawls(s.Q) && side * (long)SpaceMath.Delta(s.Q.From.H, SpaceMath.Direction(s.Target!.At(0).Xmm - s.Q.From.Xmm, s.Target.At(0).Ymm - s.Q.From.Ymm)) < 0;
        bool keeps = side != 0 && s.Q.KeepsSide && !other, crawls = side == 0 || !keeps && Crawls(s.Q);
        int least = stands ? WorthLeaving : ShortestRound;
        if (s.Attack.Flow != 0 && !keeps) { side = s.Attack.Flow; crawls = false; } else if (side == 0) side = 1;
        foreach (var (to, back, only) in crawls ? new[] { (side, 0, false), (-side, 0, false), (side, 1, true), (side, 2, true) } : new[] { (side, 0, false), (side, 1, true), (side, 2, true), (-side, 0, true) })
        {
            if (only && free || keeps && to != side && s.Best != null) break;
            foreach (int share in near) { free |= RoundTrial(s, new Rounder(s.Q.Class, _p, s.Q.EngineHits, WayOf(s.Q), to, share, back, s.Q.Burners), least); yield return true; }
        }
        // boxed in: any wide way round is better than a stop
        if (s.Best == null)
            foreach (int to in new[] { side, -side })
                foreach (int share in Wide) { RoundTrial(s, new Rounder(s.Q.Class, _p, s.Q.EngineHits, WayOf(s.Q), to, share, 0, s.Q.Burners), least); yield return true; }
    }

    public static bool Crawls(in PlanRequest q) => Crawls(q.Class, q.EngineHits, q.From);
    public static bool Crawls(SpaceClass c, int engineHits, in Motion m) => m.Speed * 100 < Flight.TopSpeed(c, engineHits) * CrawlPercent;

    /// <summary>
    /// Flies one way round and keeps it when it is the best so far. What counts: its fire, the sooner the more, and more in good range, at speed and with dark engines. True when nothing blocks it
    /// for the whole time. rule: m7-space-battle §10.3, §10.11
    /// </summary>
    private bool RoundTrial(Search s, Rounder helm, int least)
    {
        Trials++;
        var q = s.Q;
        var c = q.Class;
        var m = q.From;
        var target = s.Target!;
        long top = Flight.TopSpeed(c, q.EngineHits), score = 0, soon = 0;
        var look = new Lookout(c, s.Rooms, q.Movers, q.From, _scene.RadiusMm, _p, theyBrake: s.TheyBrake, friends: s.Friends);
        _frames.Clear(); _burners.Clear();
        int to = helm.Side, turnBack = -1, k = 0, shot = 0;
        bool fires = false;
        for (; k < RoundTicks && (s.Stays == 0 || k - shot <= SilentTicks); k++)
        {
            Steps++;
            helm.Steer(m, target.At(k), out var thrust, out int nose);
            Flight.Move(ref m, thrust, top);
            Flight.Swing(c, ref m, nose);
            if (!look.Safe(m, k + 1)) { s.Inside ??= look.Inside; break; }
            _frames.Add(new Frame(m, thrust)); _burners.Add(helm.B);
            if (helm.Side != to && turnBack < 0) turnBack = k;
            if (k % 5 != 0) continue;
            int fire = Fire(c, m, target.Class, target.At(k + 1));
            if (fire == 0) continue;
            shot = k; fires = true;
            if (k < SoonTicks) soon += SoonTicks - k;
            if (m.Speed >= c.TopSpeed / 2) fire += thrust.Main == 0 && thrust.Jet == 0 ? DarkWorth : FastWorth;
            score += fire * (RoundTicks - k);
        }
        if (s.Stays > 0 && k - shot > SilentTicks) { k = shot; _frames.RemoveRange(k, _frames.Count - k); _burners.RemoveRange(k, _burners.Count - k); } // no further than to where its guns fall silent for long
        if (NeverStands(c) && StandsStill(c, _frames)) return false; // rule: m7-space-battle §10.7 (order 174)
        if (!fires || k < least || soon * 100 < s.Stays * LeavesPercent) return false; // no shell on the whole way, or where it is it fires sooner and more
        bool free = k == RoundTicks;
        score /= 100;
        if (s.Best != null && score <= (s.Fresh ? s.Best.Score : s.Best.Score * (100 + _p.TieTicksPercent) / 100)) return free;
        if (ForLittle(s, null, false, false)) return free;
        s.Best = new Found(new Plan
        {
            Frames = _frames.ToArray(), Burners = _burners.ToArray(), Start = q.Tick, LastBurn = _frames.FindLastIndex(f => f.T.Main != 0), Astern = false,
            Kind = PlanKind.Normal, GoalX = _frames[^1].M.Xmm, GoalY = _frames[^1].M.Ymm, TurnBack = turnBack,
        }, k, 0, 0, 0) { Side = to, Score = score };
        s.Fresh = true;
        return free;
    }

    // ---- a ship that can fire stays and turns. rule: m7-space-battle §10.11

    private const int SoonTicks = 600;         // what counts is the fire of the next minute, the sooner the more
    private const int LeavesPercent = 85;      // of the fire it would give from where it is: a way round that gives less in that minute is not flown
    private const int SilentTicks = 400;       // nor one on which its guns are silent for longer than this in one go

    private const int FarWorth = 3, GoodWorth = 4, FastWorth = 1, DarkWorth = 2; // what half a second counts with the flank on the target: from afar and in good range; more at speed, most with dark engines

    /// <summary>The flank on the target, the target within reach, and no rock between them: a side-on ship fires. 0 = it does not.</summary>
    private int Fire(SpaceClass c, in Motion m, SpaceClass tc, in Motion t)
    {
        long dx = t.Xmm - m.Xmm, dy = t.Ymm - m.Ymm;
        int off = Math.Abs(SpaceMath.Delta(m.H, SpaceMath.Direction(dx, dy)));
        return off < SpaceMath.QuarterTurn / 2 || off > SpaceMath.QuarterTurn * 3 / 2 || !Reaches(c, m, tc, t) ? 0 : SpaceMath.Length(dx, dy) <= c.GoodRangeMm ? GoodWorth : FarWorth;
    }

    /// <summary>Within the longest reach, hull to hull, and with a clear line: only the nose may still have to come round.</summary>
    public bool Reaches(SpaceClass c, in Motion m, SpaceClass tc, in Motion t) =>
        SpaceBattle.Gap(c, m, tc, t) <= c.LongReachMm && _scene.Open(m, c, t, tc);

    /// <summary>How much a side-on ship fires in the next minute when it stays, goes slowly along its nose and turns its nearer flank to the target. 0 = it cannot fire from here.</summary>
    private long Stays(Search s)
    {
        var (q, target) = (s.Q, s.Target!);
        var m = q.From;
        if (!q.Class.SideOn || !Reaches(q.Class, m, target.Class, target.At(0))) return 0;
        Trials++;
        var helm = new Presser(q.Class, _p, q.EngineHits, WayOf(q), Lead(s), SlowMode.Ahead, q.Burners);
        var look = new Lookout(q.Class, s.Rooms, q.Movers, q.From, _scene.RadiusMm, _p, friends: s.Friends);
        long top = Flight.TopSpeed(q.Class, q.EngineHits), soon = 0;
        for (int k = 0; k < SoonTicks; k++)
        {
            Steps++;
            var t = target.At(k);
            helm.Steer(m, t, out var thrust, out int nose);
            Flight.Move(ref m, thrust, top);
            Flight.Swing(q.Class, ref m, nose);
            if (!look.Safe(m, k + 1)) break;
            if (k % 5 == 0 && Fire(q.Class, m, target.Class, target.At(k + 1)) > 0) soon += SoonTicks - k;
        }
        return soon;
    }

    /// <summary>What a side-on ship fires in the next two minutes on this plan from its frame <paramref name="from"/> on, the sooner the more; when the plan is over it lies there and turns.</summary>
    public long Shells(SpaceClass c, Plan plan, int from, Mover target)
    {
        long sum = 0;
        for (int k = 0; k < RoundTicks; k += 5)
        {
            int at = from + k;
            var m = plan.Frames[Math.Clamp(at, 0, plan.Frames.Length - 1)].M;
            var t = target.At(k);
            if (at >= plan.Frames.Length + c.QuarterTicks) m.H = SpaceMath.Wrap((long)SpaceMath.Direction(t.Xmm - m.Xmm, t.Ymm - m.Ymm) + SpaceMath.QuarterTurn);
            sum += Fire(c, m, target.Class, t) * (RoundTicks - k);
        }
        return sum;
    }

    /// <summary>The nearer flank: how far its nose is held off the target.</summary>
    private static int Lead(Search s)
    {
        var t = s.Target!.At(0);
        return SpaceMath.Delta(SpaceMath.Direction(t.Xmm - s.Q.From.Xmm, t.Ymm - s.Q.From.Ymm), s.Q.From.H) > 0 ? SpaceMath.QuarterTurn : -SpaceMath.QuarterTurn;
    }

    // ---- the attack of a bow-on ship

    private const int PressTicks = 300;        // laid out this far ahead: half a minute
    private const int PressLook = 600;         // and looked ahead this far: with a rock, the edge or a ship nearer than a minute the way turns aside
    private const int GoesOnLook = 200;        // a way it is on already is given up only when something is nearer than this: what is further off has often gone when it gets there
    private const int NoseLook = 400, NoseOnLook = 200; // the same for a bow-on ship while its nose is on the target: it can go astern as well as ahead
    private const int RockLook = 100;          // a rock nearer than this: better turn on the spot now than there
    private const int UnderWayPercent = 10;    // of top speed: slower than this it hardly moves
    private const int SpinLook = 150;          // a turn on the spot is worth it when it can go on for so long after it
    private const int GoesOnPercent = 5;       // of top speed along the keel: that way, ahead or astern, it is on
    private const int GoesOnWeight = 3, TurnsWeight = 2; // with no way free it goes on as it goes unless another is free for half as long again
    private const long FarAwayMm = 1_000_000_000; // a place so far off that the direction to it stays the same
    private const int AwayTicks = 20, AwayPercent = 2; // a bow-on ship too far from its target gets away from it for so long at most, and faster than this share of top speed counts
    private const int StartsAwayTicks = 5;     // the same for a ship that gets away when its flight begins, on top of the time it needs to brake
    private const int ComesDegrees = 30;       // a nose further off its target than this comes about
    private const int RunLook = 300;           // a small ship turns fast: half a minute is enough for its run
    private const int RunOffDegrees = 110;     // a small ship breaks off its run at the target this far to the side
    /// <summary>A small ship in a fight: it flies fast. rule: m7-space-battle §10.7</summary>
    private bool Darts(PlanRequest q) => WayOf(q) > _p.WayPercent;
    private int WayOf(PlanRequest q) => q.WayPercent ?? _p.WayPercent;
    /// <summary>A big ship that attacks or escorts comes about in a curve. rule: m7-space-battle §10.6 (order 183)</summary>
    private bool Curves(PlanRequest q) => _p.RealShells && _p.CurvePercent > _p.WayPercent && _p.WayPercent > 0 && q.KeepsWay && !q.Class.Small;
    private const int AfterDegrees = 45;       // so far it turns aside at speed after a target that runs away
    private const int ShortestPress = 40;      // blocked sooner than this it is no flight
    private static readonly int[] Asides = { 15, -15, 30, -30, 45, -45, 60, -60, 90, -90, 120, -120, 180 }; // degrees the way turns aside, the least that is free wins

    /// <summary>
    /// The slow fight in range: bow on it presses on or backs away with the nose on the target, side on it keeps its nearer flank on it. Where that way is blocked
    /// within a minute it goes astern with the nose where it is, or the way turns aside as little as it must. rule: m7-space-battle §10.3, §10.6
    /// </summary>
    public IEnumerable<bool> Press(Search s)
    {
        return Slowly(s, s.Target, default, s.Q.Class.SideOn ? Lead(s) : 0, s.Q.Class.SideOn ? SlowMode.Ahead : Darts(s.Q) ? SlowMode.Run : SlowMode.Press);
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
        var w = new Search { Q = s.Q, Rooms = s.Rooms, Target = s.Target, RoundGas = _p.Fog && _scene.Gas.Length > 0 }; // nor does it drift into the gas. rule: m7-space-battle §10.9
        LayRooms(w, true);
        // one that attacks and has its enemy near shows it its strong side meanwhile. rule: m7-space-battle §10.12
        if (s.Q.Attacks && s.Target is { } foe && foe.At(0) is var f && SpaceMath.Length(f.Xmm - from.Xmm, f.Ymm - from.Ymm) * 100 <= s.Q.Class.LongReachMm * (long)_p.ThreatPercent) { w.Q = s.Q with { Begun = null }; foreach (var _ in Press(w)) { } }
        // a big one whose enemy is far off turns to it meanwhile, in the curve of its ways: it needs that turn in any case. rule: m7-space-battle §10.6 (order 183)
        else if (Curves(s.Q) && s.Q.Attacks && s.Target is { } seen)
        {
            w.Q = s.Q with { Begun = null, WayPercent = _p.CurvePercent };
            foreach (var _ in Slowly(w, null, seen.At(0), 0, SlowMode.Ahead)) { }
        }
        else foreach (var _ in Slowly(w, null, far, 0, SlowMode.Ahead)) { }
        return w.Best?.Plan;
    }

    // ---- a small ship that finds no way. rule: m7-space-battle §10.7 (order 174)

    private static readonly int[] Slips = { 90, 110, 130 }; // degrees off its target, to the side that is nearer to its nose and to the other one: it turns there on its jets and flies off
    private static readonly int[] Backs = { 60, -60, 90, -90, 135, -135, 180 }; // so far from its nose it flies off after that
    private const int LivelyTicks = 150;      // one that has a place flies lively for so long at most, then it lays out its way there again
    private const int DeepCosts = 4;          // so much each tick nearer to the guns of an enemy whose shield is up
    private const int LateCosts = 4;          // under fire a tick sooner under way is worth four ticks more on the way
    private const int GetsAwayTicks = 100, HunterGetsAwayTicks = 30; // one that lies still already may take so long to get under way: a turn on the spot. A hunter flies at its target instead
    private const int WorthFlyingTicks = 100; // a flight that leads to a stand is worth so much of it at least
    private const int HunterAwayTicks = 30;   // nor does a hunter take a way on which it gets away for so long from a target out of its reach, as long as there is another one
    private int _late, _still; // of the last slow flight: so long until it is under way, and the longest stretch after that on which it hardly moves

    /// <summary>A small ship that fights takes no flight on which it hardly moves for longer than <see cref="SpaceParams.SmallStandTicks"/>.</summary>
    public bool NeverStands(SpaceClass c) => c.Small && _p.SmallStandTicks > 0;

    /// <summary>
    /// The lively flight of a small ship in a fight that finds no way: with its strong side on the target, else on as it flies, else aside, else it turns to the side and
    /// flies off. The first one that is free for half a minute, else the one on which it is under way for longest: so one that lies still already takes the one that gets it away soonest.
    /// None that leads away from a target out of its reach, or nearer to the guns that it waits for, while there is a better one.
    /// Enemies that fly at it brake (<see cref="Search.TheyBrake"/>).
    /// </summary>
    public IEnumerable<bool> Nimble(Search s)
    {
        s.TheyBrake = true;
        var (c, from, target) = (s.Q.Class, s.Q.From, s.Target!);
        var t = target.At(0);
        int on = from.Speed * UnderWayPercent > c.TopSpeed ? SpaceMath.Direction(from.VX, from.VY) : from.H;
        int side = SpaceMath.Delta(SpaceMath.Direction(t.Xmm - from.Xmm, t.Ymm - from.Ymm), from.H) >= 0 ? 1 : -1;
        var far = new Motion { X = from.X + SpaceMath.Scale(FarAwayMm, SpaceMath.Sin(on)) * 1000, Y = from.Y + SpaceMath.Scale(FarAwayMm, SpaceMath.Cos(on)) * 1000 };
        var ways = new List<(SlowMode Mode, int Off, bool AtIt)>();
        if (c.SideOn) ways.Add((SlowMode.Ahead, side * 90, true));
        else foreach (int a in new[] { side, -side }) ways.Add((SlowMode.Run, a * RunOffDegrees, true));
        ways.Add((SlowMode.Ahead, 0, false));
        foreach (int a in Asides) ways.Add((SlowMode.Ahead, a, false));
        foreach (int a in Slips) { ways.Add((SlowMode.Slip, side * a, true)); ways.Add((SlowMode.Slip, -side * a, true)); }
        foreach (int a in Backs) ways.Add((SlowMode.BackFirst, a, false)); // its bow is before a rock: backwards while the nose comes round
        int best = int.MinValue;
        foreach (var (mode, off, atIt) in ways)
        {
            var helm = new Presser(c, _p, s.Q.EngineHits, WayOf(s.Q), off * SpaceMath.Degree, mode, s.Q.Burners);
            var (free, under, _) = FlySlow(s, helm, atIt ? target : null, far, false);
            bool lively = _still <= _p.SmallStandTicks, soon = _late <= _p.SmallStandTicks; // read now: while this search waits for its next turn, one for a preview flies its own (T140)
            int gone = Gone(s), score = under - (s.Q.UnderFire ? LateCosts * _late : 0) - gone;
            if (lively && under > 0 && free >= ShortestPress && score > best)
            {
                best = score;
                int n = Math.Min(free, s.Attack.Post.Kind is PostKind.Astern or PostKind.Waiting ? LivelyTicks : PressTicks);
                s.Best = new Found(Flown(s, n, n - 1), n, 0, 0, 0) { Side = s.Attack.PassSide, Score = free };
                s.Fresh = true; s.Hemmed = false;
            }
            yield return true;
            if (lively && soon && free >= RunLook && gone <= AwayTicks) yield break;
        }
        s.TheyBrake = false;
    }

    private static bool Hunts(Search s) => s.Attack.Post.Kind == PostKind.Closing;

    /// <summary>So many ticks of the first half minute of a flight a hunter gets away from its target although its guns do not reach it. rule: m7-space-battle §10.7</summary>
    private static int OutAndAway(SpaceClass c, Mover target, IReadOnlyList<Frame> frames)
    {
        int n = 0;
        for (int k = 0; k < Math.Min(PressTicks, frames.Count); k++)
        {
            var (m, t) = (frames[k].M, target.At(k + 1));
            long dx = m.Xmm - t.Xmm, dy = m.Ymm - t.Ymm, d = SpaceMath.Length(dx, dy);
            if (d > c.LongReachMm && (dx * m.VX + dy * m.VY) / d * UnderWayPercent > c.TopSpeed) n++;
        }
        return n;
    }

    /// <summary>
    /// What counts against a lively flight, in ticks: so long it gets away from its target out of its reach; for one that waits for a shield, so long it comes nearer to guns that reach it.
    /// rule: m7-space-battle §10.7, §10.10, §19.6
    /// </summary>
    private int Gone(Search s) => s.Attack.Post.Kind switch
    {
        PostKind.Closing => OutAndAway(s.Q.Class, s.Target!, _frames),
        PostKind.Astern => OutAndAway(s.Q.Class, s.Target!, _frames),
        PostKind.Waiting => DeepCosts * InAndNearer(s.Target!, _frames),
        _ => 0,
    };

    /// <summary>So many ticks of the first half minute of a flight it comes nearer to an enemy whose guns reach it.</summary>
    private static int InAndNearer(Mover target, IReadOnlyList<Frame> frames)
    {
        int n = 0;
        for (int k = 0; k < Math.Min(PressTicks, frames.Count); k++)
        {
            var (m, t) = (frames[k].M, target.At(k + 1));
            long dx = m.Xmm - t.Xmm, dy = m.Ymm - t.Ymm;
            if (SpaceMath.Length(dx, dy) < target.Class.LongReachMm && dx * (m.VX - t.VX) + dy * (m.VY - t.VY) < 0) n++;
        }
        return n;
    }

    /// <summary>Whether it hardly moves on this flight for longer than a small ship may. How it comes to rest at its end does not count.</summary>
    private bool StandsStill(SpaceClass c, IReadOnlyList<Frame> frames)
    {
        int still = 0, last = frames.Count - 1;
        while (last > 0 && frames[last].M.Speed * UnderWayPercent < c.TopSpeed) last--;
        for (int k = 0; k < last; k++)
            if (frames[k].M.Speed * UnderWayPercent >= c.TopSpeed) still = 0;
            else if (++still > _p.SmallStandTicks) return true;
        return false;
    }

    /// <summary>For so many ticks in a row, at most, it hardly moves on this flight, its beginning and its end as well. rule: m7-space-battle §10.7</summary>
    private int Rests(SpaceClass c, IReadOnlyList<Frame> frames)
    {
        int longest = 0;
        for (int k = 0, still = 0; k < frames.Count; k++) longest = Math.Max(longest, still = frames[k].M.Speed * UnderWayPercent < c.TopSpeed ? still + 1 : 0);
        return longest;
    }

    /// <summary>Whether a small ship under fire would lie still on this flight. rule: m7-space-battle §10.7</summary>
    public bool StandsUnderFire(PlanRequest q, IReadOnlyList<Frame> frames) => q.UnderFire && NeverStands(q.Class) && Rests(q.Class, frames) > _p.SmallStandTicks;

    private static long AlongKeel(in Motion m) => SpaceMath.Scale(m.VX, SpaceMath.Sin(m.H)) + SpaceMath.Scale(m.VY, SpaceMath.Cos(m.H));

    private IEnumerable<bool> Slowly(Search s, Mover? target, Motion place, int lead, SlowMode first)
    {
        var m = s.Q.From;
        long along = AlongKeel(m), on = s.Q.Class.TopSpeed * GoesOnPercent / 100;
        // it has hardly begun to move: the slow flight it is on says whether that is ahead or astern, or it would go a few metres to and fro. rule: m7-space-battle §10.12
        if (Math.Abs(along) <= on && s.Q.Begun is { } begun) along = AlongKeel(begun.Plan.Frames[Math.Min(begun.From + MindTicks, begun.Plan.Frames.Length - 1)].M);
        int way = WayOf(s.Q), creep = Math.Min(way, Presser.CreepPercent);
        var ways = new List<(int Aside, SlowMode Mode, int Way)> { (0, first, way) };
        if (first == SlowMode.Run)
        {
            // to the side it is turning to already, else to the other
            var t = target!.At(0);
            int side = SpaceMath.Delta(SpaceMath.Direction(t.Xmm - m.Xmm, t.Ymm - m.Ymm), m.H) >= 0 ? RunOffDegrees : -RunOffDegrees;
            ways = new() { (side, first, way), (-side, first, way) };
        }
        if (_p.WayPercent > 0)
        {
            bool darts = Darts(s.Q); // a small ship goes astern only when nothing else is free
            if (first == SlowMode.Press && s.Q.Follows && Presser.Runs(s.Q.Class, m, target!.At(0)) > 0) foreach (int a in Asides) if (Math.Abs(a) <= AfterDegrees) ways.Add((a, SlowMode.Press, way)); // after one that runs away it turns aside at speed
            if (!darts) ways.Add((0, SlowMode.Astern, way));
            foreach (int a in Asides) ways.Add((a, SlowMode.Ahead, way));
            if (darts) ways.Add((0, SlowMode.Astern, way));
            else if (creep < way && first == SlowMode.Press) { ways.Add((0, SlowMode.Ahead, creep)); foreach (int a in Asides) ways.Add((a, SlowMode.Ahead, creep)); } // more slowly it comes to the rock later: by then its nose may have come round
            foreach (int a in Asides) { if (first == SlowMode.Press) ways.Add((a, SlowMode.BackFirst, way)); ways.Add((a, SlowMode.TurnFirst, way)); }
        }
        long best = 0;
        bool atRock = false;
        foreach (var (aside, mode, share) in ways)
        {
            if (mode >= SlowMode.BackFirst && (s.Best != null && !atRock || s.OnlyClear)) yield break; // on the spot only when nothing else is free at all, or every other way soon ends at a rock
            var (free, under, rock) = FlySlow(s, new Presser(s.Q.Class, _p, s.Q.EngineHits, share, lead + aside * SpaceMath.Degree, mode, s.Q.Burners, s.Q.Follows), target, place, mode == SlowMode.BackFirst);
            bool goesOn = aside == 0 && (mode == SlowMode.Astern ? along < -on : along > on);
            long score = under * (goesOn && !rock ? GoesOnWeight : TurnsWeight);
            bool enough = mode == SlowMode.BackFirst ? under >= SpinLook && free >= NoseOnLook : mode == SlowMode.TurnFirst ? under >= SpinLook : free >= (mode == SlowMode.Run ? RunLook : first == SlowMode.Press && aside == 0 && !rock ? goesOn ? NoseOnLook : NoseLook : goesOn || mode == SlowMode.Press && aside != 0 ? GoesOnLook : PressLook);
            if (free >= ShortestPress && score > best && (enough || !s.OnlyClear) && !(target != null && ForLittle(s, null, false, false)))
            {
                best = score; atRock = rock && free < RockLook; s.Hemmed = rock && under < RockLook;
                int n = Math.Min(free, PressTicks);
                s.Best = new Found(Flown(s, n, n - 1), n, 0, 0, 0) { Side = s.Attack.PassSide, Score = free };
                s.Fresh = true;
            }
            yield return true;
            if (enough) yield break;
        }
    }

    /// <summary>Flies one slow way ahead, by a target or by a place far away. How many ticks it is free, and how many of them it is under way.</summary>
    private (int Free, int UnderWay, bool Rock) FlySlow(Search s, Presser helm, Mover? target, Motion place, bool mayLeave)
    {
        Trials++;
        var q = s.Q;
        long top = Flight.TopSpeed(q.Class, q.EngineHits), topAstern = top * _p.BackSpeedPercent / 100;
        var m = q.From;
        // A big ship does not turn back for a small enemy either: that one gives way to it. (The Rake of T64 went astern for a Writ that was just letting it pass. Rare: 800 duels show no difference.)
        var look = new Lookout(q.Class, s.Rooms, q.Movers, q.From, _scene.RadiusMm, _p, theyBrake: s.TheyBrake || !q.Class.Small && _p.SmallStandTicks > 0, friends: s.Friends);
        _frames.Clear(); _burners.Clear();
        int k = 0, under = 0, away = 0;
        long least = top * UnderWayPercent / 100;
        int before = 0, still = 0, looks = s.TheyBrake ? RunLook : PressLook; // a small ship turns fast: half a minute is enough
        (_late, _still) = (0, 0);
        var holds = mayLeave ? null : Holds(s);
        int turns = StartsAwayTicks + Brakes(q);
        bool rock = false;
        for (; k < looks; k++)
        {
            Steps++;
            var was = m;
            if (k % DriftEvery == 0 && q.Friends.Count > 0) helm.Drift = Drift(q.Class, m, q.Friends, k) * top * DriftPercent / 100;
            helm.Steer(m, target?.At(k) ?? place, out var thrust, out int nose);
            Flight.Move(ref m, thrust, thrust.Main < 0 ? topAstern : top);
            Flight.Swing(q.Class, ref m, nose);
            if (!look.Safe(m, k + 1))
            {
                rock = look.Met == null; s.Inside ??= look.Inside;
                if (!s.TheyBrake || rock) break;
                // what the safe stop does in the battle: it brakes for this tick, and its nose goes on turning
                m = was; thrust = Flight.Brake(q.Class, m); helm.Brakes();
                Flight.Move(ref m, thrust, top);
                Flight.Swing(q.Class, ref m, nose);
                if (!look.Safe(m, k + 1)) { rock = look.Met == null; break; }
            }
            away = holds != null && FliesAway(q.Class, m, holds.At(k + 1), top) ? away + 1 : 0;
            if (away > (k == away - 1 ? turns : AwayTicks)) return (Math.Max(0, k - AwayTicks), Math.Max(0, under - AwayTicks), rock);
            if (m.Speed >= least) { under++; still = 0; }
            else if (under == 0) _late++;
            else { if (++still == 1) before = _still; _still = Math.Max(_still, still); }
            // it would come to rest later on: up to there it is a good flight, and long before that it lays out the next one. rule: m7-space-battle §10.7
            if (s.TheyBrake && _still > _p.SmallStandTicks && k + 1 - still >= WorthFlyingTicks) { k -= still - 1; _still = before; break; }
            if (s.TheyBrake && (_still > _p.SmallStandTicks || _late > (Hunts(s) ? HunterGetsAwayTicks : GetsAwayTicks))) break;
            _frames.Add(new Frame(m, thrust)); _burners.Add(helm.B);
        }
        return (k, under, rock);
    }

    // rule: m7-space-battle §6.1 (order 184): of two big friends side by side the one that makes way slides aside, with its nose where it is
    private const int DriftEvery = 5;           // ticks between two looks
    private const int DriftPercent = 15;        // of top speed: so fast it slides
    private const long BesideMm = 200_000;     // with less air than this between the two hulls

    /// <summary>To which side a big ship slides, away from the friends beside it: 1 = to starboard, -1 = to port, 0 = nobody is that near, or there is one on either side.</summary>
    private static int Drift(SpaceClass c, in Motion m, IReadOnlyList<Mover> friends, int k)
    {
        int to = 0;
        foreach (var o in friends)
        {
            if (!o.First) continue;
            var at = o.At(k);
            long dx = m.Xmm - at.Xmm, dy = m.Ymm - at.Ymm;
            if (Math.Abs(SpaceMath.Scale(dx, SpaceMath.Sin(m.H)) + SpaceMath.Scale(dy, SpaceMath.Cos(m.H))) * 2 > c.LengthMm + o.Class.LengthMm) continue; // ahead of it or astern: sliding aside is no help
            if (SpaceMath.Length(dx, dy) > (c.LengthMm + c.WidthMm + o.Class.LengthMm + o.Class.WidthMm) / 2 + BesideMm || new Hulls(c, m.H, o.Class, at.H).Air(dx, dy) > BesideMm) continue;
            to += SpaceMath.Scale(dx, SpaceMath.Cos(m.H)) - SpaceMath.Scale(dy, SpaceMath.Sin(m.H)) >= 0 ? 1 : -1;
        }
        return Math.Sign(to);
    }

    /// <summary>The target that a bow-on ship does not get away from. rule: m7-space-battle §10.3</summary>
    private static Mover? Holds(Search s) => s.Q.Attacks && !s.AsMove && !s.Q.Class.SideOn && !s.Q.Class.Small ? s.Target : null;
    /// <summary>So long it takes to brake: a ship that gets away when the flight begins has that time on top.</summary>
    private static int Brakes(in PlanRequest q) => (int)(q.From.Speed / q.Class.Push);

    /// <summary>The same for a big bow-on ship as it flies now.</summary>
    public bool GoesAway(SpaceClass c, in Motion m, in Motion t) => !c.SideOn && !c.Small && FliesAway(c, m, t, c.TopSpeed);

    /// <summary>A bow-on ship that is further from its target than it wants to be, and gets away from it. rule: m7-space-battle §10.3</summary>
    private bool FliesAway(SpaceClass c, in Motion m, in Motion t, long top)
    {
        long dx = m.Xmm - t.Xmm, dy = m.Ymm - t.Ymm, d = SpaceMath.Length(dx, dy);
        return d * 100 > c.PressTo100(_p) && (dx * m.VX + dy * m.VY) / d * 100 > top * AwayPercent && !ComesAbout(m, t);
    }

    /// <summary>Its nose is far off the target and swings to it: meanwhile it may glide on, wherever that leads. rule: m7-space-battle §10.6</summary>
    public static bool ComesAbout(in Motion m, in Motion t)
    {
        int off = SpaceMath.Delta(m.H, SpaceMath.Direction(t.Xmm - m.Xmm, t.Ymm - m.Ymm));
        return Math.Abs(off) > ComesDegrees * SpaceMath.Degree && Math.Sign(off) == Math.Sign(m.W);
    }

    /// <summary>The first <paramref name="fly"/> ticks of what was just flown ahead become the plan, when it is free for longer than the best so far, or as long and better placed. True when it is free all the way.</summary>
    private bool Keep(Search s, int free, int fly, int all, int lastBurn, int nearness = 0, int rests = 0)
    {
        int score = free * (MostOffM + 1) + nearness;
        if (free + rests < ShortestPress || s.Best != null && s.Best.Score >= score || ForLittle(s, null, false, true)) return free == all;
        int n = Math.Min(free + rests, fly);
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

    /// <summary>An escort's flight is laid out this far ahead: half a minute in a fight, a minute while no enemy is in sight.</summary>
    public static int EscortTicks(in AttackState a) => a.Fights ? 300 : 600;

    private const int OvertakeTicks = 900, OvertakeStep = 10; // so far ahead an escort looks whether its friend overtakes it
    private const int LoopTicks = 180;         // a flight behind a stern that is free for so long is flown: it is laid out on in good time
    private const int AsideTicks = 150;        // a helm flies round the place where another ship is so much later at most
    private const int OvertakePercent = 115;   // of the clear space: that near is too near
    private const int RestPercent = 5, SternRestPercent = 25, RestTicks = 50; // of top speed: slower than this a ship lies still, and behind an armoured enemy it is easy prey (order 165); five seconds of that are too long
    private const int GuardedPercent = 170; // of the distance of its place: a small enemy so near to its target guards it
    private const int MostOffM = 9_999;        // metres off its place count up to here
    private static readonly int[][] Places = { new[] { 0 }, new[] { 30, -30 }, new[] { 60, -60 }, new[] { 90, -90 }, new[] { 135, -135 }, new[] { 180 } }; // degrees round the friend from its place

    /// <summary>Flies beside the friend, and where the way to its place is blocked, to the nearest free place on the same ring. rule: m7-space-battle §8 (Escort), §10.6</summary>
    public IEnumerable<bool> Escort(Search s)
    {
        if (!s.Attack.Fights && Overtaken(s) is int side and not 0)
            foreach (int aside in new[] { side, -side })
            {
                bool passes = Along(s, s.Attack.Post, aside);
                yield return true;
                if (passes) yield break;
            }
        if (s.Attack.Post is { Kind: PostKind.Astern } stern)
        {
            // round one way or the other; and where there is no room for a circle behind the stern, to and fro, or beside others a smaller one
            bool loops = _p.SternLoopPercent > 0;
            foreach (var post in new[] { stern with { Loops = loops }, stern with { Loops = loops, Other = true }, stern, stern with { Other = true } }.Skip(loops ? 0 : 2))
            {
                bool passes = Along(s, post) || _frames.Count >= LoopTicks && SpaceBattle.Behind(s.Target!.At(0), s.Q.From);
                yield return true;
                if (passes) yield break;
            }
        }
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

    /// <summary>
    /// The friend is faster and would come too near from behind if the escort flew straight for its place: on which side the escort lets it pass, 1 = to the right
    /// of the friend's way, the side it is on already. 0: nothing like that is going to happen. rule: m7-space-battle §8 (Escort)
    /// </summary>
    private int Overtaken(Search s)
    {
        var (m, friend, top) = (s.Q.From, s.Target!, Flight.TopSpeed(s.Q.Class, s.Q.EngineHits));
        if (top >= friend.Class.TopSpeed) return 0;
        var (x, y) = s.Attack.Post.At(friend, s.Attack.Threat, OvertakeTicks);
        long gx = x - m.Xmm, gy = y - m.Ymm, g = Math.Max(1, SpaceMath.Length(gx, gy)), near = _p.ClearMm(s.Q.Class, friend.Class) / 100 * OvertakePercent;
        for (int k = 0; k <= OvertakeTicks; k += OvertakeStep)
        {
            var f = friend.At(k);
            long far = Math.Min(g, top * k / 1000), dx = m.Xmm + gx * far / g - f.Xmm, dy = m.Ymm + gy * far / g - f.Ymm;
            if (f.Speed > top && SpaceMath.Length(dx, dy) < near && dx * f.VX + dy * f.VY > 0) return dx * f.VY - dy * f.VX >= 0 ? 1 : -1;
        }
        return 0;
    }

    private bool Along(Search s, Post post, int aside = 0)
    {
        Trials++;
        var q = s.Q;
        Mover friend = s.Target!;
        Mover? threat = s.Attack.Threat;
        var helm = new Escorter(q.Class, _p, q.EngineHits, WayOf(q), post, q.Burners, aside);
        var hound = new Hounder(q.Class, _p, q.EngineHits, post, q.Burners, q.Tick, friend.Class);
        bool hounds = post.Kind != PostKind.Beside;
        long top = Math.Max(1, Flight.TopSpeed(q.Class, q.EngineHits));
        var m = q.From;
        var look = new Lookout(q.Class, s.Rooms, q.Movers, q.From, _scene.RadiusMm, _p, friends: s.Friends);
        var moving = q.Movers.Where(o => o != friend && !o.Settled).ToList();
        var near = new List<Circle>(s.Rooms);
        foreach (var o in moving) near.Add(default);
        if (hounds) { moving.Add(friend); near.Add(default); } // round this one too, and not so near
        _frames.Clear(); _burners.Clear();
        int k = 0;
        int all = EscortTicks(s.Attack);
        for (; k < all; k++)
        {
            Steps++;
            Thrust thrust; int nose;
            for (int j = 0; j < moving.Count; j++)
            {
                // where that ship will be when this one gets there
                var o = moving[j].At(k);
                o = moving[j].At(k + (int)Math.Min(AsideTicks, SpaceMath.Length(o.Xmm - m.Xmm, o.Ymm - m.Ymm) * 1000 / top));
                near[s.Rooms.Count + j] = new Circle(o.Xmm, o.Ymm, moving[j] == friend && post.Kind == PostKind.Guard ? _p.ClearMm(q.Class, friend.Class) + Hounder.GuardSpareMm
                    : (moving[j].Hunts > 0 ? _p.ClearMm(q.Class, moving[j].Class) * moving[j].Hunts / 100 : _p.PassMm(q.Class, moving[j].Class)) + (moving[j] == friend ? Hounder.GuardSpareMm : 0));
            }
            if (hounds) hound.Steer(m, friend, threat, near, k, out thrust, out nose); else helm.Steer(m, friend, threat, near, k, out thrust, out nose);
            Flight.Move(ref m, thrust, top);
            Flight.Swing(q.Class, ref m, nose);
            if (!look.Safe(m, k + 1)) { s.Inside ??= look.Inside; break; }
            _frames.Add(new Frame(m, thrust)); _burners.Add(hounds ? hound.B : helm.B);
        }
        var place = s.Attack.Post.At(friend, threat, k);
        long off = Math.Min(MostOffM, SpaceMath.Length(m.Xmm - place.X, m.Ymm - place.Y) / 1000);
        // a small ship behind an armoured one never lies still, and is not slow either unless somebody guards that stern, where it waits for its chance: the time that it rests is no flight
        long slow = top * (_p.RealShells && post.Kind == PostKind.Astern && !Guarded(q, friend, post) ? SternRestPercent : RestPercent) / 100;
        int rests = hounds ? _frames.Count(f => f.M.Speed < slow) : 0;
        // a small ship in a fight that would come to a stand on this flight looks on, and flies it only when there is nothing else: a guard as well as a hunter, and before the first shell strikes it,
        // for then the stand is laid out already. rule: m7-space-battle §10.7
        // That it sets off from rest is no fault of the flight as long as nobody strikes it. rule: m7-space-battle §10.7
        int gone = q.UnderFire ? 0 : _frames.FindIndex(f => f.M.Speed * UnderWayPercent >= q.Class.TopSpeed);
        bool stands = (s.Attack.Fights || q.UnderFire) && NeverStands(q.Class) && Rests(q.Class, gone <= 0 ? _frames : _frames.GetRange(gone, _frames.Count - gone)) > _p.SmallStandTicks;
        if (stands) rests = Math.Min(k, rests + 2 * Rests(q.Class, _frames));
        return (Keep(s, k - rests, all, all, _frames.FindLastIndex(f => f.T.Main != 0), MostOffM - (int)off, rests) || k == all && rests <= RestTicks) && !stands;
    }

    /// <summary>A small enemy flies near this ship, nearly as close as the place behind its stern. rule: m7-space-battle §10.10</summary>
    private static bool Guarded(PlanRequest q, Mover target, in Post post)
    {
        var t = target.At(0); long near = post.FarMm * GuardedPercent / 100;
        return q.Movers.Any(o => o is { Friend: false, Drifts: false, Class.Small: true } && o != target && o.At(0) is var g && SpaceMath.Length(g.Xmm - t.Xmm, g.Ymm - t.Ymm) < near);
    }

    public static int SwingTicks(SpaceClass c, Motion m, int to)
    {
        int n = 0;
        while ((m.H != to || m.W != 0) && n < 5000) { Flight.Swing(c, ref m, to); n++; }
        return n;
    }
}
