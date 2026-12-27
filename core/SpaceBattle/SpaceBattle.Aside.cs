namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Big friends pass over and under one another; they do not fly inside one another. The one that makes way slides aside on its jets, its nose and its speed as they were: nobody waits for it.
/// rule: m7-space-battle §6.1 (order 184)
/// </summary>
public sealed partial class SpaceBattle
{
    private const int AheadTicks = 300;          // so far ahead a big ship looks for that,
    private const int AheadStep = 5;             // in such steps
    private const int AsidePercent = 25;         // of top speed: so fast it slides aside
    private const int AsideJetPercent = 50;      // of its jets: with so much of them it does
    private const int WorthPercent = 70;         // with no way to get clear of the friend in time it slides only when that leaves no more than this share of the time inside
    private const int LooksAgainAfter = 30;      // ticks until it looks again when it has found nothing, or has just slid
    private const int BehindMost = 400;          // thousandths of its speed: so much slower it flies, at most, while it lets the friend get ahead
    private const int GaveUpTicks = 60;          // so long ago the one that makes way found nothing: then the other one looks as well
    // so far aside, in metres, and so many ticks later on its way: the first that is enough
    private static readonly (int M, int Later)[] Asides = { (150, 0), (250, 0), (350, 0), (450, 0), (600, 0), (0, 20), (750, 0), (0, 40), (900, 0), (250, 20), (0, 60), (450, 40), (0, 90) };

    private static readonly int[] OnItsWay = { 0 };

    private readonly int[] _asideAt;   // the next tick each ship looks
    private readonly int[] _gaveUpAt;  // when each last looked for that and found nothing
    private readonly int[] _asideTill; // the tick in which it is where it slides to

    /// <summary>For how long a big ship will lie over friends that go first, by its flight and theirs: the longest time in one go, and how much of that is too much, all friends together.</summary>
    private int TooLong(SpaceShip s, Func<int, Motion> flight, List<(SpaceShip Ship, Mover Flies)> friends)
    {
        int much = 0;
        foreach (var (x, flies) in friends)
        {
            int over = OverSince(s, x) is > 0 and var since ? Math.Min(Lookout.InsideTicks, _done - since) : 0;
            for (int n = AheadStep; n <= AheadTicks; n += AheadStep)
            {
                over = LieOver(s.Class, flight(n), x.Class, flies.At(n)) ? over + AheadStep : 0;
                if (over > Lookout.InsideTicks) much += AheadStep;
            }
        }
        return much;
    }

    /// <summary>A big ship whose flight lies inside a friend slides aside.</summary>
    private void SlideAside(SpaceShip s)
    {
        if (Try184.Dbg && !s.Class.Small && !s.Gone && !s.Adrift && Tick % 10 == 0)
            foreach (var x in _ships)
                if (BigFriends(s, x) && GoesFirst(x, s) && OverSince(s, x) > 0 && _done - OverSince(s, x) > 20)
                    Console.WriteLine($"WHY {Try184.Tag} {Tick / 10} {s.Id} {x.Id} {(s.Order == null ? "noorder" : s.Plan == null ? "noplan-" + s.Search?.Why : s.PlanFor != s.Order ? "otherorder" : s.Search is { Why: PlanReason.Order } ? "searching" : Tick < _asideTill[s.Id] ? "sliding" : s.YieldsTo >= 0 ? "yields" : "looks")} {(x.Adrift ? "adrift" : "")}");
        if (s.Class.Small || s.Gone || s.Adrift || Tick < _asideAt[s.Id] || s.Plan is not { } p || s.Order is not { } o || s.PlanFor != o || s.Search is { Why: PlanReason.Order } || Tick < _asideTill[s.Id]) return;
        _asideAt[s.Id] = Tick + LookTicks;
        var friends = new List<(SpaceShip, Mover)>();
        long top = Flight.TopSpeed(s.Class, s.EngineHits), slow = top * AsidePercent / 100;
        foreach (var x in _ships)
            if (BigFriends(s, x) && !x.Adrift && (GoesFirst(x, s) || !Try184.NoSecond && _gaveUpAt[x.Id] > 0 && Tick - _gaveUpAt[x.Id] < GaveUpTicks) && Apart(s.M, x.M) < (s.Class.LengthMm + s.Class.WidthMm + x.Class.LengthMm + x.Class.WidthMm) / 2 + (s.Class.TopSpeed + x.Class.TopSpeed) / 1000 * AheadTicks) friends.Add((x, AsSeenBy(s, x)));
        if (friends.Count == 0) return;
        int from = _done - p.Start;
        Motion Planned(int n) => from + n <= 0 ? s.M : p.Frames[Math.Min(p.Frames.Length, from + n) - 1].M;
        int now = TooLong(s, Planned, friends);
        if (now == 0) return;
        _asideAt[s.Id] = Tick + LooksAgainAfter;
        var movers = Request(s, o).Movers.ToList();
        foreach (var (x, flies) in friends) if (movers.TrueForAll(m => m.Id != x.Id)) movers.Add(flies);
        var rooms = _planner.Rooms(s.Class, movers, s.M);
        Plan? best = null;
        int least = now * WorthPercent / 100 + 1, till = 0, tried = 0; var why = new List<string>();
        foreach (var (m, later) in Asides)
        {
            if (Try184.NoLater && later > 0) continue;
            foreach (int way in m == 0 ? OnItsWay : Ways(s, friends))
            {
                if (Slid(s, p, from, way, m * 1000_000L, slow, top, later) is not { } plan) { if (Try184.Dbg) why.Add("no-" + Try184.Why); continue; }
                tried++;
                int much = TooLong(s, n => plan.Frames[Math.Min(plan.Frames.Length, n) - 1].M, friends);
                if (Try184.Dbg) why.Add(Clear(plan) ? "open" : "shut-" + Try184.Why);
                if (much >= least || !Clear(plan)) continue;
                (best, least, till) = (plan, much, Math.Max(OnceTicks(s, m * 1000_000L, slow), BehindTicks(s, later).All));
                if (much == 0) break;
            }
            if (least == 0) break;
        }
        if (Try184.Dbg) Console.WriteLine($"SLIDE {Try184.Tag} {Tick / 10} {s.Id} slide of {s.Id} inside {now} left {(best == null ? -1 : least)} tries {tried}: {string.Join(", ", why)}");
        if (best == null) { _gaveUpAt[s.Id] = Tick; return; }
        _gaveUpAt[s.Id] = 0;
        s.Plan = best; _asideTill[s.Id] = Tick + till;
        Tell(new PlanMade(Tick, s.Id, PlanReason.Blocked, best), Own(s));

        bool Clear(Plan plan)
        {
            var look = new Lookout(s.Class, rooms, movers, s.M, Scene.RadiusMm, Data.Params, 0);
            for (int k = 0; k < plan.Frames.Length; k++) if (!look.Safe(plan.Frames[k].M, k + 1)) { Try184.Why = look.Met is { } q ? (friends.Any(f => Math.Abs(f.Item2.At(k + 1).Xmm - q.X) < 2000 && Math.Abs(f.Item2.At(k + 1).Ymm - q.Y) < 2000) ? "first" : _ships.Any(e => e.Side != s.Side && Math.Abs(AsSeenBy(s, e).At(k + 1).Xmm - q.X) < 2000 && Math.Abs(AsSeenBy(s, e).At(k + 1).Ymm - q.Y) < 2000) ? "foe" : "friend") : "rock"; return false; }
            return true;
        }
    }

    /// <summary>To its own two sides, and to those of the friend it lies over first; the side on which it is already comes first.</summary>
    private IEnumerable<int> Ways(SpaceShip s, List<(SpaceShip Ship, Mover Flies)> friends)
    {
        var x = friends.MinBy(f => Apart(s.M, f.Ship.M)).Ship;
        foreach (int nose in new[] { x.M.H, s.M.H })
        {
            int starboard = SpaceMath.Wrap((long)nose + SpaceMath.QuarterTurn);
            bool there = SpaceMath.Scale(s.M.Xmm - x.M.Xmm, SpaceMath.Sin(starboard)) + SpaceMath.Scale(s.M.Ymm - x.M.Ymm, SpaceMath.Cos(starboard)) >= 0;
            yield return there ? starboard : SpaceMath.Wrap((long)starboard + SpaceMath.HalfTurn);
            yield return there ? SpaceMath.Wrap((long)starboard + SpaceMath.HalfTurn) : starboard;
        }
    }

    /// <summary>
    /// The rest of a plan, flown so far to one side of its way (micrometres): the jets push the ship across, let it slide and stop that again; its nose and its main engines do what they did. At full speed
    /// it falls a little behind, because no ship flies faster than its top speed. To an ordered place it comes back in the same manner. Null when there is no time for that, or not enough push.
    /// </summary>
    private Plan? Slid(SpaceShip s, Plan p, int from, int way, long aside, long most, long top, int later)
    {
        long sin = SpaceMath.Sin(way), cos = SpaceMath.Cos(way);
        int once = OnceTicks(s, aside, most), ramp = RampTicks(s, most), glide = once - 2 * ramp;
        long v = aside / (ramp + glide); // so fast across, at most
        var (behind, slower, slows) = BehindTicks(s, later);
        bool back = s.Order!.Goes, rests = p.Rest.Speed == 0;
        int left = p.Frames.Length - from, hold = back ? rests ? Math.Max(0, left - 2 * once) : left - 2 * once : 0;
        if (back && hold < 0) { Try184.Why = "short"; return null; }
        int all = rests ? Math.Max(left, back ? 2 * once + hold : once) : left;
        var frames = new List<Frame>(all + 8);
        var burners = new List<Burners>(all + 8);
        var was = s.M;
        var b = s.B;
        long at = from * 1000L; // how much of the plan is flown, in thousandths of a tick
        long end = p.Frames.Length * 1000L;
        int turnBack = -1;
        var passes = (int[])p.Passes.Clone();
        for (int k = 1; frames.Count < all + later + 60; k++)
        {
            long across = Across(k, ramp, glide, v) - (back ? Across(k - once - hold, ramp, glide, v) : 0), speed = across - Across(k - 1, ramp, glide, v) + (back ? Across(k - 1 - once - hold, ramp, glide, v) : 0);
            if (at >= end && (!rests || speed == 0 && was.Speed == 0 && k > (back ? 2 * once + hold : once))) break;
            // no faster than its top speed: the plan runs so much slower meanwhile
            long along = at >= end ? 0 : p.Frames[(int)(at / 1000)].M.Speed;
            long step = speed == 0 || along * along + speed * speed <= top * top ? 1000 : 1000 * SpaceMath.Root(Math.Max(0, top * top - speed * speed)) / along;
            if (step < 1000) step--;
            if (later > 0 && k <= behind) step = step * (1000 - slower * Math.Min(Math.Min(k, behind - k), slows) / slows) / 1000;
            long before = at;
            if (!rests && at + step > end) break;
            at = Math.Min(end, at + step);
            var m = On(p, s.M, from, at);
            m.X += SpaceMath.Scale(across, sin); m.Y += SpaceMath.Scale(across, cos);
            m.VX = m.X - was.X; m.VY = m.Y - was.Y; m.W = SpaceMath.Delta(was.H, m.H);
            var plan = p.Frames[Math.Min(p.Frames.Length - 1, (int)(Math.Max(0, at - 1) / 1000))].T;
            long main = at == before ? 0 : plan.Main;
            var t = new Thrust(main, m.VX - was.VX - SpaceMath.Scale(main, SpaceMath.Sin(was.H)), m.VY - was.VY - SpaceMath.Scale(main, SpaceMath.Cos(was.H)));
            if (t.Jet > s.Class.Push * 3 / 2) { Try184.Why = "jets"; if (Try184.Dbg) Console.WriteLine($"JET {Try184.Tag} {Tick/10} {s.Id} m{aside/1000000} l{later} k{k} step{step} jet{t.Jet * 100 / s.Class.Push}% plan jet{p.Frames[Math.Min(p.Frames.Length - 1, (int)(Math.Max(0, at - 1) / 1000))].T.Jet * 100 / s.Class.Push}% main{main * 100 / s.Class.Push}% v{was.Speed * 100 / top}% at{before % 1000}"); return null; }
            int kth = Math.Min(p.Burners.Length - 1, (int)(Math.Max(0, at - 1) / 1000));
            var lit = p.Burners.Length > 0 ? p.Burners[kth] : b;
            bool jets = Math.Abs(Across(k + 1, ramp, glide, v) - 2 * Across(k, ramp, glide, v) + Across(k - 1, ramp, glide, v)) > 0;
            if (jets && !lit.Jets) { lit.JetTicks = b.Jets ? b.JetTicks + 1 : 0; lit.Jets = true; }
            frames.Add(new Frame(m, t)); burners.Add(lit);
            if (p.TurnBack >= 0 && before <= p.TurnBack * 1000L && at > p.TurnBack * 1000L) turnBack = frames.Count - 1;
            for (int i = 0; i < passes.Length; i++) if (p.Passes[i] > _done && (p.Passes[i] - p.Start) * 1000L is var there && before < there && at >= there) passes[i] = _done + frames.Count;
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

    /// <summary>So long the jets push it across, and as long they stop that again; and the whole slide.</summary>
    private int RampTicks(SpaceShip s, long most) => (int)Math.Max(Data.Params.MinBurnTicks, most * 100 / (s.Class.Push * AsideJetPercent) + 1);
    private int OnceTicks(SpaceShip s, long aside, long most) => 2 * RampTicks(s, most) + (int)Math.Max(0, aside / most - RampTicks(s, most));

    /// <summary>To be so many ticks later on its way it flies slower for a while: for so long, by so many thousandths at most, and so long it takes to get there with its jets.</summary>
    private static (int All, int Slower, int Slows) BehindTicks(SpaceShip s, int later)
    {
        if (later == 0) return (0, 0, 1);
        int burn = s.Class.BurnTicks, slower = (int)Math.Min(BehindMost, SpaceMath.Root(later * 10_000L * AsideJetPercent / burn)), slows = slower * burn / (10 * AsideJetPercent) + 1;
        return (2 * slows + Math.Max(0, later * 1000 / slower - slows), slower, slows);
    }

    /// <summary>It slides out of a friend's way just now: no other flight is laid out for that.</summary>
    private bool Slides(SpaceShip s) => Tick < _asideTill[s.Id] && HasWay(s) && s.PlanFor == s.Order;

    /// <summary>How far across it is after so many ticks: faster and faster, evenly, slower and slower.</summary>
    private static long Across(int k, int ramp, int glide, long v)
    {
        if (k <= 0) return 0;
        long up = Math.Min(k, ramp), even = Math.Clamp(k - ramp, 0, glide), down = Math.Clamp(k - ramp - glide, 0, ramp);
        return v * up * up / (2 * ramp) + v * even + v * down - v * down * down / (2 * ramp);
    }

    /// <summary>Where a plan is after so many thousandths of a tick.</summary>
    private static Motion On(Plan p, in Motion now, int from, long at)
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
