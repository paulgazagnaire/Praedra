using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Scenes, small helpers, and the random runs that several tests read: four ships, for 3 minutes an order for somebody every 5 seconds.</summary>
internal static class SpaceRuns
{
    public const long M = 1000, Km = 1_000_000; // millimetres
    public const int Deg = SpaceMath.Degree;
    public static readonly string[] Four = { "Mandate", "Writ", "Rake", "Wasp" };

    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data");
    /// <summary>The sheet's numbers for tests of flight alone: nobody fires, everybody sees everybody.</summary>
    public static readonly SpaceData Sheet = SpaceData.Load(Data, SpaceParams.Load(Path.Combine(Data, "design")) with { Fog = false, Guns = false, GoInShieldPercent = 100 }); // no shield falls: no small ship waits for that
    /// <summary>The first scene; nobody has an order at the start.</summary>
    public static readonly SpaceScene First = Free(SpaceScene.Load(Path.Combine(Data, "design"), "three-rocks"));
    public static SpaceScene Free(SpaceScene s) => s with { Ships = s.Ships.Select(x => x with { Escorts = -1 }).ToImmutableArray() };
    public static readonly SpaceScene Open = new("open", First.RadiusMm, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceStart>.Empty);

    public static SB In(SpaceScene scene, params SpaceStart[] ships) => SB.Create(scene with { Ships = ships.ToImmutableArray() }, Sheet, 1, true);
    public static long Away(in Motion a, long x, long y) => SpaceMath.Length(a.Xmm - x, a.Ymm - y);
    public static long Away(in Motion a, in Motion b) => Away(a, b.Xmm, b.Ymm);
    public static int Off(int a, int b) => Math.Abs(SpaceMath.Delta(a, b));
    /// <summary>How far apart two ships stay at least: friends under way pass over and under one another. rule: m7-space-battle §6.1</summary>
    public static long Room(SpaceShip a, SpaceShip b) => Sheet.Params.PassMm(a.Class, b.Class);
    /// <summary>These two are nearer to one another than they may be: friends pass over and under one another, but never fly as one; two big enemies stay clear of each other's hull, a small one of everybody's clear space. rule: m7-space-battle §6.1</summary>
    public static bool TooNear(SpaceShip a, SpaceShip b) => Sheet.Params.ByHull(a.Class, b.Class) ? Air(a, b) < 0 : Away(a.Motion, b.Motion) < Sheet.Params.PassMm(a.Class, b.Class) - 2;
    /// <summary>The air between two hulls as they lie, length by width; less than 0 = they lie over one another by so much. Worked out here on its own, corner by corner.</summary>
    public static long Air(SpaceShip a, SpaceShip b)
    {
        (double X, double Y)[] Corners(SpaceShip s)
        {
            double h = s.Motion.H * Math.PI / SpaceMath.HalfTurn, l = s.Class.LengthMm / 2.0, w = s.Class.WidthMm / 2.0;
            return new[] { (l, w), (l, -w), (-l, w), (-l, -w) }.Select(c => (s.Motion.Xmm + c.Item1 * Math.Sin(h) + c.Item2 * Math.Cos(h), s.Motion.Ymm + c.Item1 * Math.Cos(h) - c.Item2 * Math.Sin(h))).ToArray();
        }
        var (p, q) = (Corners(a), Corners(b));
        return (long)new[] { a, a, b, b }.Select((s, i) => s.Motion.H * Math.PI / SpaceMath.HalfTurn + i % 2 * Math.PI / 2).Max(u =>
        {
            double Along((double X, double Y) c) => c.X * Math.Sin(u) + c.Y * Math.Cos(u);
            return Math.Max(q.Min(Along) - p.Max(Along), p.Min(Along) - q.Max(Along));
        });
    }
    /// <summary>It lies where it wanted to be.</summary>
    public static bool Lies(SpaceShip s) => s.CurrentPlan == null && s.Search == null && s.Motion.Speed == 0;
    /// <summary>The way a ship flies.</summary>
    public static int Way(in Motion m) => SpaceMath.Direction(m.VX, m.VY);
    public static bool AtRest(SB b) => b.Ships.All(s => s.CurrentPlan == null && s.Search == null && s.Motion.Speed == 0 && s.Motion.W == 0);

    public static void ToRest(SB b, int limit, Action? each = null)
    {
        for (int k = 0; k < limit; k++) { b.Step(); each?.Invoke(); if (AtRest(b)) return; }
        Assert.Fail($"not at rest after {limit} ticks");
    }

    public static (long X, long Y) RandomPlace(GameRng rng, long radiusM = 7000)
    {
        while (true)
        {
            long x = rng.NextInt(-(int)radiusM, (int)radiusM) * M, y = rng.NextInt(-(int)radiusM, (int)radiusM) * M;
            if (SpaceMath.Length(x, y) <= radiusM * M) return (x, y);
        }
    }

    public sealed class Seen
    {
        /// <summary>WrongPlace: a plan ended beside the ordered place though nobody lay there. LeftOff: when the run is over a ship lies neither on its place nor where its plan came to rest.</summary>
        public int Runs, Touches, OffField, InRock, Burns, ShortBurns, CutBySafeStop, ShortDark, NotAtRest, WrongPlace, LeftOff, Corners, NotAlongNose, RestLate, NearAtRest;
        public long Held, Plans;
        /// <summary>Two friends near each other that both want to go somewhere and both hardly move: the longest it lasted, in ticks, and how often longer than 15 seconds.</summary>
        public int Jammed, Jams, Stuck, Blocks; // two friends near each other that both hardly move: the longest, how often over 15 seconds; and with neither of them turning, the longest and how often over 3 seconds
        public int[] ByKind = new int[Enum.GetValues<PlanKind>().Length];
        public List<string> Notes = new();
    }

    private static readonly Lazy<Seen> _some = new(() => Random(0, 40));
    /// <summary>The runs of the ordinary test suite; the long job flies 500.</summary>
    public static Seen Some => _some.Value;

    public static Seen Random(int from, int runs, SpaceData? data = null, bool crowd = false, SpaceScene? on = null)
    {
        var all = new Seen { Runs = runs };
        Parallel.For(from, from + runs, r =>
        {
            var one = OneRandom(r, data ?? Sheet, crowd, on ?? First);
            lock (all)
            {
                all.Touches += one.Touches; all.OffField += one.OffField; all.InRock += one.InRock; all.Burns += one.Burns; all.ShortBurns += one.ShortBurns;
                all.CutBySafeStop += one.CutBySafeStop; all.ShortDark += one.ShortDark; all.NotAtRest += one.NotAtRest; all.WrongPlace += one.WrongPlace; all.LeftOff += one.LeftOff;
                all.Corners += one.Corners; all.NotAlongNose += one.NotAlongNose; all.RestLate += one.RestLate; all.Jams += one.Jams; all.Jammed = Math.Max(all.Jammed, one.Jammed); all.Stuck = Math.Max(all.Stuck, one.Stuck); all.Blocks += one.Blocks; all.Held += one.Held; all.Plans += one.Plans;
                for (int k = 0; k < all.ByKind.Length; k++) all.ByKind[k] += one.ByKind[k];
                all.Notes.AddRange(one.Notes);
            }
        });
        return all;
    }

    /// <summary>Rocks, or other ships there or on their way there: the place next to it will do. rule: m7-space-battle §7.5</summary>
    private static bool Taken(SB b, SpaceShip s, long x, long y) => b.Scene.RockCircles.Any(c => SpaceMath.Length(c.X - x, c.Y - y) < c.R + s.Class.RockRoomMm + 10 * M)
        || b.Ships.Any(p => p != s && (p.Side != s.Side && !Sheet.Params.ByHull(s.Class, p.Class) ? 1100 * M : (s.Class.LengthMm + p.Class.LengthMm) / 2 + 150 * M) is var near && (Away(p.Motion, x, y) < near || p.Side == s.Side && p.CurrentPlan != null && Away(p.CurrentPlan.Rest, x, y) < near));

    /// <summary>It is not where it was sent to, and hardly moves.</summary>
    private static bool Crawls(SpaceShip s) => (s.Plan != null || s.Search != null || s.RetryAt >= 0) && s.Motion.Speed * 20 < s.Class.TopSpeed;

    private const int OrdersUntil = 1800, FiveMinutes = 3000, GiveUp = 9000;

    private static Seen OneRandom(int seed, SpaceData data, bool crowd, SpaceScene scene)
    {
        var o = new Seen { Runs = 1 };
        var rng = new GameRng((ulong)seed + 1000);
        var b = SB.Create(scene, data, (ulong)seed);
        int n = b.Ships.Count;
        var lit = new int[n]; var dark = new int[n]; var held = new int[n]; var told = new int[n];
        var came = new Motion?[n]; // where its plan for this order came to rest
        var jam = new int[n * n]; var stuck = new int[n * n];
        Array.Fill(dark, 1000); Array.Fill(held, -100);
        for (int t = 1; ; t++)
        {
            if (t <= OrdersUntil && t % 50 == 1)
            {
                int s = rng.NextInt(0, n - 1);
                told[s] = t; came[s] = null;
                var to = RandomPlace(rng);
                if (crowd && rng.NextInt(0, 2) == 0) b.Submit(rng.NextInt(0, 2) == 0 ? SpaceOrder.Escort(s, s ^ 1, rng.NextInt(-180, 180) * Deg) : SpaceOrder.Attack(s, rng.NextInt(0, 1) + (s < 2 ? 2 : 0)));
                else b.Submit(rng.NextInt(0, 9) == 0 ? SpaceOrder.Back(s, to.X, to.Y) : SpaceOrder.Move(s, to) with { Facing = rng.NextInt(0, 2) == 0 ? rng.NextInt(0, 359) * Deg : null });
                if (crowd && rng.NextInt(0, 9) == 0) b.SetEngineHits(rng.NextInt(0, n - 1), rng.NextInt(1, 4));
            }
            var before = b.Ships.Select(s => s.Motion).ToArray();
            var plans = b.Ships.Select(s => s.CurrentPlan).ToArray();
            b.Step();
            for (int i = 0; i < n; i++)
            {
                var s = b.Ships[i]; var m = s.Motion;
                if (s.HeldBy >= 0) held[i] = t;
                // at its goal: on the ordered place, or the nearest that others and the rocks leave free. rule: m7-space-battle §7.5
                if (plans[i] is { OnlyStops: false } done && s.YieldsTo < 0 && s.CurrentPlan == null && t == done.Arrive && done.Start >= told[i] - 1 && s.CurrentOrder is { Points.IsEmpty: false } order)
                {
                    came[i] = m;
                    var (x, y) = order.Points[^1];
                    if (Away(m, done.GoalX, done.GoalY) > Sheet.Params.ArriveM * M || !Taken(b, s, x, y) && Away(m, x, y) > 130 * M) { o.WrongPlace++; o.Notes.Add($"run {seed} ship {i}: {Away(m, x, y) / M} m off at {t}"); }
                }
                foreach (var c in scene.RockCircles) if (Away(m, c.X, c.Y) < c.R + s.Class.RockRoomMm) o.InRock++;
                if (SpaceMath.Length(m.Xmm, m.Ymm) > scene.RadiusMm) o.OffField++;
                for (int j = 0; j < i; j++)
                {
                    long apart = Away(m, b.Ships[j].Motion);
                    if (apart > 3000 * M) continue;
                    if (TooNear(b.Ships[j], s)) { o.Touches++; o.Notes.Add($"run {seed}: {j} and {i} touch, {Air(s, b.Ships[j]) / M} m, at {t}"); }
                    if (Lies(s) && Lies(b.Ships[j]) && Air(s, b.Ships[j]) < 0) { o.NearAtRest++; o.Notes.Add($"run {seed}: {j} and {i} lie {Air(s, b.Ships[j]) / M} m over one another at {t}"); }
                }
                // rule: m7-space-battle §4.9
                if (s.Thrust.Main != 0)
                {
                    if (lit[i] == 0) { o.Burns++; if (dark[i] < Sheet.Params.MinDarkTicks) { o.ShortDark++; o.Notes.Add($"run {seed} ship {i}: dark {dark[i]} at {t}"); } }
                    lit[i]++; dark[i] = 0;
                }
                else
                {
                    if (lit[i] > 0 && lit[i] < Sheet.Params.MinBurnTicks)
                        if (t - held[i] <= 1) o.CutBySafeStop++; else { o.ShortBurns++; o.Notes.Add($"run {seed} ship {i}: burn {lit[i]} at {t}"); }
                    lit[i] = 0; dark[i]++;
                }
                // the main engines alone push along the nose, or straight astern; near the fastest speed only what is still missing. rule: m7-space-battle §4.1, §4.5
                long fastest = s.Thrust.Main > 0 ? s.Class.TopSpeed : s.Class.TopSpeed * data.Params.BackSpeedPercent / 100;
                if (s.Thrust.Main != 0 && s.Thrust.Jet == 0 && before[i].Speed < fastest * 9 / 10)
                {
                    int push = SpaceMath.Direction(m.VX - before[i].VX, m.VY - before[i].VY), nose = s.Thrust.Main > 0 ? before[i].H : SpaceMath.Wrap(before[i].H + (long)SpaceMath.HalfTurn);
                    if (Off(push, nose) > Deg / 10) { o.NotAlongNose++; o.Notes.Add($"run {seed} ship {i}: push {Off(push, nose) / 1000} thousandths of a degree off the keel at {t}"); }
                }
                // rule: m7-space-battle §7.3
                if (before[i].Speed > s.Class.TopSpeed / 5 && m.Speed > s.Class.TopSpeed / 5 && Off(Way(before[i]), Way(m)) > 10 * Deg) { o.Corners++; o.Notes.Add($"run {seed} ship {i}: corner at {t}"); }
            }
            // rule: m7-space-battle §10.8
            for (int i = 0; i < n; i++)
                for (int j = 0; j < i; j++)
                {
                    var (x, y) = (b.Ships[i], b.Ships[j]);
                    if (x.Side != y.Side || !Crawls(x) || !Crawls(y) || Away(x.Motion, y.Motion) > 1500 * M) { jam[i * n + j] = stuck[i * n + j] = 0; continue; }
                    o.Jammed = Math.Max(o.Jammed, ++jam[i * n + j]);
                    stuck[i * n + j] = x.Motion.W == 0 && y.Motion.W == 0 ? stuck[i * n + j] + 1 : 0;
                    o.Stuck = Math.Max(o.Stuck, stuck[i * n + j]);
                    if (stuck[i * n + j] == 31) { o.Blocks++; o.Notes.Insert(0, $"run {seed}: ships {j} and {i} hold each other up at {t}"); }
                    if (jam[i * n + j] == 151) { o.Jams++; o.Notes.Add($"run {seed}: ships {j} and {i} stand near each other for 15 s at {t}"); }
                }
            if (t < OrdersUntil) continue;
            if (crowd) break; // attacks and escorts have no end
            if (t == GiveUp) { o.NotAtRest++; o.Notes.Add($"run {seed}: not at rest"); break; }
            // a ship that was held or still looks for a way lies as still as one that has arrived: it is not over yet
            if (!b.Ships.All(s => s.CurrentPlan == null && s.Motion.Speed == 0 && s.Search == null && s.RetryAt < 0 && s.YieldsTo < 0)) continue;
            foreach (var s in b.Ships)
                if (s.CurrentOrder is { Points.IsEmpty: false } last && last.Points[^1] is var (x, y) && Away(s.Motion, x, y) > 130 * M && !Taken(b, s, x, y) && !(came[s.Id] is { } c && Away(s.Motion, c) < 130 * M))
                {
                    o.LeftOff++; o.Notes.Add($"run {seed} ship {s.Id}: lies {Away(s.Motion, x, y) / M} m off its place in the end");
                }
            if (t > OrdersUntil + FiveMinutes) { o.RestLate++; o.Notes.Add($"run {seed}: at rest at {t}, {string.Join(" ", b.Ships.Select(s => s.Class.Name + " " + s.CurrentOrder?.Kind))}"); }
            break;
        }
        o.Held = b.Ships.Sum(s => s.TimesHeld); o.Plans = b.PlansByKind.Sum(); o.ByKind = b.PlansByKind.ToArray();
        return o;
    }
}
