namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Big friends pass over and under one another; they do not fly inside one another. The one that makes way lays out its flight so, and when somebody lays out another one meanwhile it slides aside
/// on its jets, its nose and its speed as they were: nobody waits for it. rule: m7-space-battle §6.1 (order 184)
/// </summary>
public sealed partial class SpaceBattle
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const int InsideAheadTicks = 200;    // so far ahead a big ship looks whether its flight will lie inside that of a friend: then it lays out another one;
    private const int SlideAheadTicks = 300;     // and so far when it slides aside
    private const int InsideStep = 5;            // in such steps
    private const int SlidePercent = 25;         // of top speed: so fast it slides,
    private const int SlideJetPercent = 50;      // and with so much of its jets it gets there
    private const int SlideWorthPercent = 70;    // when no slide gets it out in time it takes one only when that leaves no more than this share of the time inside
    private const int SlidesAgainTicks = 30;     // until it looks again when it has found nothing
    private const int GaveUpTicks = 60;          // so long after the one that makes way has found nothing the other one looks as well
    private static readonly int[] SlidesM = { 150, 250, 350, 450, 600, 750, 900 }; // so far aside: the nearest that is enough

    private readonly bool _abreast;    // one side at least has two big ships, and the rule is on
    private readonly int[] _overSince; // two ships by number, the smaller one first: the tick since which their hulls lie over one another; 0 = they do not
    private readonly int[] _insideAt;  // the next tick each ship looks whether it will fly inside a friend,
    private readonly int[] _slideAt;   // and for a slide;
    private readonly int[] _slideTill; // the tick in which it is where it slides to,
    private readonly int[] _gaveUpAt;  // and when it last found none

    private ref int OverSince(SpaceShip a, SpaceShip b) => ref _overSince[Math.Min(a.Id, b.Id) * _ships.Length + Math.Max(a.Id, b.Id)];
    /// <summary>For so many ticks two hulls lie over one another by now.</summary>
    private int OverFor(SpaceShip a, SpaceShip b) => OverSince(a, b) is > 0 and var since ? Math.Max(1, _done - since) : 0;

    private static bool BigFriends(SpaceShip a, SpaceShip b) => a.Id != b.Id && a.Side == b.Side && !a.Class.Small && !b.Class.Small && !a.Gone && !b.Gone;

    /// <summary>Of two big friends the shorter makes way, and of two of a length the later one in the list.</summary>
    private static bool GoesFirst(SpaceShip x, SpaceShip s) => (x.Class.LengthMm, -x.Id).CompareTo((s.Class.LengthMm, -s.Id)) > 0;

    private static bool LieOver(SpaceClass a, in Motion m, SpaceClass b, in Motion n)
    {
        long dx = m.Xmm - n.Xmm, dy = m.Ymm - n.Ymm, far = (a.LengthMm + a.WidthMm + b.LengthMm + b.WidthMm) / 2;
        return Math.Abs(dx) < far && Math.Abs(dy) < far && new Hulls(a, m.H, b, n.H).Air(dx, dy) < 0;
    }

    private void NoteHulls()
    {
        if (!_abreast) return;
        foreach (var a in _ships)
            foreach (var b in _ships)
                if (a.Id < b.Id && a.Side == b.Side && !a.Class.Small && !b.Class.Small)
                {
                    ref int since = ref OverSince(a, b);
                    since = !BigFriends(a, b) || !LieOver(a.Class, a.M, b.Class, b.M) ? 0 : since == 0 ? Tick : since;
                }
    }

    /// <summary>All its big friends as the planner of a big ship sees them, those that make way for it too: whoever lays out a flight now does it so that nobody has to.</summary>
    private List<Mover> FriendsOf(SpaceShip s, SpaceOrder o)
    {
        var friends = new List<Mover>();
        if (!_abreast || s.Class.Small) return friends;
        foreach (var x in _ships)
            if (BigFriends(s, x) && !x.Adrift)
                friends.Add(AsSeenBy(s, x).Beside(OverFor(s, x), GoesFirst(x, s), o.Kind == SpaceOrderKind.Attack && x.Order is { Kind: SpaceOrderKind.Attack } a && a.Target == o.Target));
        return friends;
    }

    /// <summary>With the flights as they are now this ship would fly inside a friend that goes first: it looks for another flight.</summary>
    private bool WillLieInside(SpaceShip s)
    {
        if (!_abreast || s.Class.Small) return false;
        _insideAt[s.Id] = Tick + LookTicks;
        if (s.Plan is not { } p || s.Order == null || s.YieldsTo >= 0 || Slides(s)) return false;
        foreach (var x in _ships)
        {
            if (!BigFriends(s, x) || x.Adrift || !GoesFirst(x, s)) continue;
            var flies = AsSeenBy(s, x);
            int over = OverFor(s, x);
            for (int n = 0, k = _done - p.Start; n < InsideAheadTicks && k + n < p.Frames.Length; n += InsideStep)
            {
                over = LieOver(s.Class, n == 0 ? s.M : p.Frames[k + n - 1].M, x.Class, flies.At(n)) ? over + InsideStep : 0;
                if (over <= Data.Params.InsideTicks) continue;
                s.MeetsAt = _done + n; _insideAt[s.Id] = Tick + DodgeTicks;
                return true;
            }
        }
        return false;
    }

    private void AddFriends(ref StateMark h)
    {
        if (_abreast) foreach (var ticks in new[] { _overSince, _insideAt, _slideAt, _slideTill, _gaveUpAt }) foreach (int at in ticks) h.Add(at);
    }

    // ---- sliding aside

    /// <summary>It slides out of a friend's way just now: no other flight is laid out for that.</summary>
    private bool Slides(SpaceShip s) => Tick < _slideTill[s.Id] && HasWay(s) && s.PlanFor == s.Order;

    /// <summary>A big ship whose flight lies inside a friend slides aside: the one that makes way, and when that one finds no room the other one.</summary>
    private void SlideAside(SpaceShip s)
    {
        if (!_abreast || s.Class.Small || s.Gone || s.Adrift || Tick < _slideAt[s.Id] || Tick < _slideTill[s.Id] || s.Plan is not { } p || s.Order is not { } o || s.PlanFor != o || s.Search is { Why: PlanReason.Order }) return;
        _slideAt[s.Id] = Tick + LookTicks;
        var friends = new List<(SpaceShip Ship, Mover Flies)>();
        foreach (var x in _ships)
            if (BigFriends(s, x) && !x.Adrift && (GoesFirst(x, s) || _gaveUpAt[x.Id] > 0 && Tick - _gaveUpAt[x.Id] < GaveUpTicks)
                && Apart(s.M, x.M) < (s.Class.LengthMm + s.Class.WidthMm + x.Class.LengthMm + x.Class.WidthMm) / 2 + (s.Class.TopSpeed + x.Class.TopSpeed) / 1000 * SlideAheadTicks) friends.Add((x, AsSeenBy(s, x)));
        if (friends.Count == 0) return;
        int from = _done - p.Start, now = TooLong(s, n => from + n <= 0 ? s.M : p.Frames[Math.Min(p.Frames.Length, from + n) - 1].M, friends);
        if (now == 0) return;
        _slideAt[s.Id] = Tick + SlidesAgainTicks;
        var movers = Request(s, o).Movers.ToList();
        foreach (var (x, flies) in friends) if (movers.TrueForAll(m => m.Id != x.Id)) movers.Add(flies);
        var rooms = _planner.Rooms(s.Class, movers, s.M);
        Plan? best = null;
        int least = now * SlideWorthPercent / 100 + 1, till = 0;
        foreach (int m in SlidesM)
        {
            foreach (int way in SlideWays(s, friends))
            {
                if (Slid(s, p, from, way, m * 1000_000L) is not { } plan) continue;
                int much = TooLong(s, n => plan.Frames[Math.Min(plan.Frames.Length, n) - 1].M, friends);
                if (much >= least || !Clear(plan)) continue;
                (best, least, till) = (plan, much, OnceTicks(s, m * 1000_000L));
                if (much == 0) break;
            }
            if (least == 0) break;
        }
        _gaveUpAt[s.Id] = best == null ? Tick : 0;
        if (best == null) return;
        s.Plan = best; _slideTill[s.Id] = Tick + till;
        Tell(new PlanMade(Tick, s.Id, PlanReason.Blocked, best), Own(s));

        bool Clear(Plan plan)
        {
            var look = new Lookout(s.Class, rooms, movers, s.M, Scene.RadiusMm, Data.Params, 0);
            for (int k = 0; k < plan.Frames.Length; k++) if (!look.Safe(plan.Frames[k].M, k + 1)) return false;
            return true;
        }
    }

    /// <summary>For so many ticks a big ship will lie inside friends for longer than it may, by its flight and theirs, all of them together.</summary>
    private int TooLong(SpaceShip s, Func<int, Motion> flight, List<(SpaceShip Ship, Mover Flies)> friends)
    {
        int much = 0;
        foreach (var (x, flies) in friends)
        {
            int over = Math.Min(Data.Params.InsideTicks, OverFor(s, x));
            for (int n = InsideStep; n <= SlideAheadTicks; n += InsideStep)
            {
                over = LieOver(s.Class, flight(n), x.Class, flies.At(n)) ? over + InsideStep : 0;
                if (over > Data.Params.InsideTicks) much += InsideStep;
            }
        }
        return much;
    }

    /// <summary>To the two sides of the friend that is nearest, and to its own; the side on which it is already comes first.</summary>
    private static IEnumerable<int> SlideWays(SpaceShip s, List<(SpaceShip Ship, Mover Flies)> friends)
    {
        var x = friends.MinBy(f => Apart(s.M, f.Ship.M)).Ship;
        foreach (int nose in new[] { x.M.H, s.M.H })
        {
            int starboard = SpaceMath.Wrap((long)nose + SpaceMath.QuarterTurn), port = SpaceMath.Wrap((long)nose - SpaceMath.QuarterTurn);
            bool there = SpaceMath.Scale(s.M.Xmm - x.M.Xmm, SpaceMath.Sin(starboard)) + SpaceMath.Scale(s.M.Ymm - x.M.Ymm, SpaceMath.Cos(starboard)) >= 0;
            yield return there ? starboard : port;
            yield return there ? port : starboard;
        }
    }

    /// <summary>
    /// The rest of a plan, flown so far to one side of its way (micrometres): the jets push the ship across, let it slide and stop that again; its nose and its main engines do what they did. At full
    /// speed it falls a little behind, because no ship flies faster than its top speed. To an ordered place it comes back in the same manner. Null: it has not enough push for that, or too little way left.
    /// </summary>
    internal Plan? Slid(SpaceShip s, Plan p, int from, int way, long aside)
    {
        long top = Flight.TopSpeed(s.Class, s.EngineHits), sin = SpaceMath.Sin(way), cos = SpaceMath.Cos(way);
        int once = OnceTicks(s, aside), ramp = RampTicks(s), glide = once - 2 * ramp, left = p.Frames.Length - from;
        long v = aside / (ramp + glide); // so fast across, at most
        bool back = s.Order!.Goes, rests = p.Rest.Speed == 0;
        if (back && !rests && left < 2 * once) return null;
        int returns = back ? Math.Max(once, left - once) : int.MaxValue; // the tick in which it begins to come back
        int slidTill = back ? returns + once : once;
        var frames = new List<Frame>(Math.Max(left, slidTill) + 8);
        var burners = new List<Burners>(frames.Capacity);
        var passes = (int[])p.Passes.Clone();
        var was = s.M;
        var b = s.B;
        long at = from * 1000L, end = p.Frames.Length * 1000L; // how much of the plan is flown, in thousandths of a tick
        int turnBack = -1;
        long Aside(int k) => Across(k, ramp, glide, v) - (back ? Across(k - returns, ramp, glide, v) : 0);
        for (int k = 1; ; k++)
        {
            long across = Aside(k), speed = across - Aside(k - 1);
            if (at >= end && (!rests || k > slidTill && was.Speed == 0)) break;
            // no faster than its top speed: the plan runs so much slower meanwhile
            long step = 1000;
            if (speed != 0) for (long n = at / 1000; n <= at / 1000 + 1 && n < p.Frames.Length; n++) step = Math.Min(step, StepAside(p.Frames[(int)n].M, SpaceMath.Scale(speed, sin), SpaceMath.Scale(speed, cos), top));
            if (!rests && at + step > end) break;
            long before = at;
            at = Math.Min(end, at + step);
            var m = PlaceAt(p, s.M, from, at);
            m.X += SpaceMath.Scale(across, sin); m.Y += SpaceMath.Scale(across, cos);
            m.VX = m.X - was.X; m.VY = m.Y - was.Y; m.W = SpaceMath.Delta(was.H, m.H);
            int flown = Math.Min(p.Frames.Length - 1, (int)(Math.Max(0, at - 1) / 1000));
            long main = at == before ? 0 : p.Frames[flown].T.Main;
            var t = new Thrust(main, m.VX - was.VX - SpaceMath.Scale(main, SpaceMath.Sin(was.H)), m.VY - was.VY - SpaceMath.Scale(main, SpaceMath.Cos(was.H)));
            if (t.Jet * 100 > s.Class.Push * (100 + SlideJetPercent)) return null;
            var lit = p.Burners.Length > 0 ? p.Burners[Math.Min(p.Burners.Length - 1, flown)] : b;
            if (Aside(k + 1) - 2 * across + Aside(k - 1) != 0 && !lit.Jets) { lit.JetTicks = b.Jets ? b.JetTicks + 1 : 0; lit.Jets = true; }
            frames.Add(new Frame(m, t)); burners.Add(lit);
            if (p.TurnBack >= 0 && before <= p.TurnBack * 1000L && at > p.TurnBack * 1000L) turnBack = frames.Count - 1;
            for (int i = 0; i < passes.Length; i++) if ((p.Passes[i] - p.Start) * 1000L is var there && before < there && at >= there) passes[i] = _done + frames.Count;
            was = m; b = lit;
        }
        if (frames.Count == 0) return null;
        return new Plan
        {
            Frames = frames.ToArray(), Burners = burners.ToArray(), Start = _done, LastBurn = frames.FindLastIndex(f => f.T.Main != 0), Astern = p.Astern, Kind = p.Kind,
            GoalX = back ? p.GoalX : p.GoalX + SpaceMath.Scale(aside / 1000, sin), GoalY = back ? p.GoalY : p.GoalY + SpaceMath.Scale(aside / 1000, cos),
            Bold = p.Bold, Anew = p.Anew, OnlyStops = p.OnlyStops, TurnBack = turnBack, FirstPoint = p.FirstPoint, Passes = passes, Pieces = p.Pieces,
        };
    }

    /// <summary>So much of a tick of its plan a ship flies in one that also slides so fast (micrometres), in thousandths: no more than its top speed leaves.</summary>
    private static long StepAside(in Motion m, long slideX, long slideY, long top)
    {
        // in millimetres, so that the squares of squares have room; and two less, for what the rounding takes
        long vx = m.VX / 1000, vy = m.VY / 1000, ux = slideX / 1000, uy = slideY / 1000, t = top / 1000 - 2, vv = vx * vx + vy * vy, dot = vx * ux + vy * uy, room = t * t - ux * ux - uy * uy;
        return vv == 0 || vv + 2 * dot <= room ? 1000 : Math.Clamp(1000 * (SpaceMath.Root(dot * dot + vv * room) - dot) / vv - 1, 0, 1000);
    }

    /// <summary>So long the jets push it across, and as long they stop that again; and the whole slide.</summary>
    private static int RampTicks(SpaceShip s) => s.Class.BurnTicks * SlidePercent / SlideJetPercent + 1;
    private static int OnceTicks(SpaceShip s, long aside) => 2 * RampTicks(s) + (int)Math.Max(0, aside * 100 / (s.Class.TopSpeed * SlidePercent) - RampTicks(s));

    /// <summary>How far across it is after so many ticks: faster and faster, evenly, slower and slower.</summary>
    private static long Across(int k, int ramp, int glide, long v)
    {
        if (k <= 0) return 0;
        long up = Math.Min(k, ramp), even = Math.Clamp(k - ramp, 0, glide), down = Math.Clamp(k - ramp - glide, 0, ramp);
        return v * up * up / (2 * ramp) + v * even + v * down - v * down * down / (2 * ramp);
    }

    /// <summary>Where a plan is after so many thousandths of a tick.</summary>
    private static Motion PlaceAt(Plan p, in Motion now, int from, long at)
    {
        int k = (int)(at / 1000), part = (int)(at % 1000);
        var a = k <= from ? now : p.Frames[k - 1].M;
        if (part == 0 || k >= p.Frames.Length) return a;
        var b = p.Frames[k].M;
        a.X += (b.X - a.X) * part / 1000; a.Y += (b.Y - a.Y) * part / 1000;
        a.H = SpaceMath.Wrap(a.H + (long)SpaceMath.Delta(a.H, b.H) * part / 1000);
        return a;
    }
}
