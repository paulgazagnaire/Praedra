using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Everybody gets about: one ordinary click for a whole fleet, and every kind of ship on every map. rule: m7-space-battle §25.7, §7.5 (the Admiral, 2026-12-25: "The Edict can get about")</summary>
public class SpaceClickTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Quiet = SpaceFights.With(p => p with { Guns = false, Fog = false });
    private static readonly SpaceData FromTheFile = SpaceFights.With(p => p with { Guns = false, Fog = false, StartLeastM = 100_000 }); // both sides start where the file of the place has them
    private const int LateTicks = 200, HeldTicks = 150;         // under way after 20 s; nobody stands for longer than 15 s
    private const int LateMost = 5, StoodMost = 15;             // T270, of 1,269 ships; before 35 and 87 of 1,143. The goal is none
    private const int OwnStoodMost = 45, OwnLateMost = 36;      // T272, of 1,016 ships and of 192 draws; measured 39 and 33, before 80 and 61. The goal is none
    private const long UnderWayMm = 100_000, NearMm = 500_000;  // it has flown 100 m, or its nose has come round by 10 degrees; within 500 m of its place it may stand
    private const long HardlyMm = 1_500;                        // less than that in a tick, 15 m/s, and turning by less than a degree a second: it stands

    /// <summary>Where a click so far to the right and ahead of the middle of the fleet sends each ship: they keep their places to one another, as the battle screen does it.</summary>
    private static ImmutableArray<SpaceOrder> Click(SB b, int side, long right, long ahead)
    {
        var mine = b.Ships.Where(s => s.Side == side).ToList();
        long x = mine.Sum(s => s.Motion.Xmm) / mine.Count, y = mine.Sum(s => s.Motion.Ymm) / mine.Count;
        int to = SpaceMath.Direction(-x, -y);
        long dx = SpaceMath.Scale(ahead * M, SpaceMath.Sin(to)) + SpaceMath.Scale(right * M, SpaceMath.Cos(to)), dy = SpaceMath.Scale(ahead * M, SpaceMath.Cos(to)) - SpaceMath.Scale(right * M, SpaceMath.Sin(to));
        return Formation.InTurn(b.View(side), mine.Select(s => SpaceOrder.Move(s.Id, (s.Motion.Xmm + dx, s.Motion.Ymm + dy))).ToList());
    }

    /// <summary>Two minutes after one click: how many ships were not under way after 20 s, how many stood somewhere for longer than 15 s, and the longest time one stood, ticks.</summary>
    private static (int Ships, int Late, int Stood, int Longest) Clicked(string fight, int side, long right, long ahead)
    {
        var b = SB.Create(SpaceFight.Load(Design, fight).Scene(Design, Quiet) with { Squadrons = ImmutableArray<SquadronStart>.Empty, Task = null }, Quiet, 1, false, true);
        var orders = Click(b, side, right, ahead);
        foreach (var o in orders) b.Submit(o);
        Motion[] from = b.Ships.Select(s => s.Motion).ToArray(), last = from.ToArray();
        int[] still = new int[b.Ships.Count], longest = new int[b.Ships.Count], way = new int[b.Ships.Count];
        for (int k = 1; k <= 1200; k++)
        {
            b.Step();
            foreach (var o in orders)
            {
                var s = b.Ships[o.Ship]; var m = s.Motion;
                if (way[s.Id] == 0 && (Away(m, from[s.Id].Xmm, from[s.Id].Ymm) > UnderWayMm || Off(m.H, from[s.Id].H) > 10 * Deg)) way[s.Id] = k;
                bool goes = s.Order != null && (s.CurrentPlan != null || s.Search != null || s.WaitsFor != null || s.RetryAt >= 0) && Away(m, o.Points[^1].X, o.Points[^1].Y) > NearMm;
                still[s.Id] = goes && Away(m, last[s.Id]) < HardlyMm && Off(m.H, last[s.Id].H) * 10 < Deg ? still[s.Id] + 1 : 0;
                longest[s.Id] = Math.Max(longest[s.Id], still[s.Id]);
                last[s.Id] = m;
            }
        }
        var far = orders.Where(o => Away(from[o.Ship], o.Points[^1].X, o.Points[^1].Y) > 1000 * M).Select(o => o.Ship).ToList();
        return (far.Count, far.Count(i => way[i] == 0 || way[i] > LateTicks), far.Count(i => longest[i] > HeldTicks), far.Count == 0 ? 0 : far.Max(i => longest[i]));
    }

    // m7-space-battle T269: the eight of "What the Hand Left" and the eight of "Night Shift", one ordinary click for all: 20 s later all are under way, and nobody stands for longer than 15 s to let
    // another one pass. Before, the Edict and the Mandate stood for up to 108 s
    [Theory]
    [InlineData("what-the-hand-left", 0, 0, 4000)]
    [InlineData("what-the-hand-left", 0, 3000, 3500)]
    [InlineData("what-the-hand-left", 0, -3500, 2000)]
    [InlineData("what-the-hand-left", 0, 0, 9000)]
    [InlineData("night-shift", 1, 0, 4000)]
    [InlineData("night-shift", 1, 3000, 3500)]
    public void EightShipsOneClick(string fight, int side, long right, long ahead)
    {
        var (ships, late, stood, longest) = Clicked(fight, side, right, ahead);
        Assert.Equal(8, ships);
        Assert.True(late == 0 && stood == 0, $"{late} not under way after 20 s, {stood} stood for longer than 15 s, the longest {longest / 10} s");
    }

    // m7-space-battle T270: the same for both sides of all named fights, nine places each, some of them behind the enemy: 252 clicks, 1,269 ships
    [Fact, Trait("Category", "Play")]
    public void EveryFleetNinePlaces()
    {
        (long Right, long Ahead)[] places = { (0, 4000), (3000, 3500), (-3500, 2000), (0, 9000), (4000, 8000), (-4000, 8000), (6000, 0), (-6000, 0), (0, 14000) };
        var clicks = (from f in SpaceFight.All(Design) from side in new[] { 0, 1 } from p in places select (f.Id, Side: side, p.Right, p.Ahead)).ToArray();
        var got = new (int Ships, int Late, int Stood, int Longest)[clicks.Length];
        Parallel.For(0, clicks.Length, i => got[i] = Clicked(clicks[i].Id, clicks[i].Side, clicks[i].Right, clicks[i].Ahead));
        string bad = string.Join("\n", clicks.Select((c, i) => (c, g: got[i])).Where(x => x.g.Late + x.g.Stood > 0).Select(x => $"{x.c}: late {x.g.Late}, stood {x.g.Stood}, longest {x.g.Longest / 10} s"));
        Assert.True(got.Sum(g => g.Late) <= LateMost && got.Sum(g => g.Stood) <= StoodMost, $"of {got.Sum(g => g.Ships)} ships late {got.Sum(g => g.Late)}, stood {got.Sum(g => g.Stood)}\n{bad}");
    }

    private const int LeavesTicks = 450, OfAlonePercent = 40, WaitsMost = 200; // the Admiral's marks for the biggest ship of a fleet, 2026-12-25
    private const int WaitsLongest = 300;                                          // one single start is an alarm bell only: how often somebody waits longer than the mark is counted in T277

    /// <summary>One click for the whole fleet to the far side: how far the biggest ship has flown after 45 s, how far it flies when it is alone, and the longest time in two minutes that a ship waited for a friend, ticks.</summary>
    private static (long Flown, long Alone, int Waited, string Who) Leaves(string fight, int side, ulong start)
    {
        var scene = SpaceFight.Load(Design, fight).Scene(Design, Quiet, start) with { Squadrons = ImmutableArray<SquadronStart>.Empty, Task = null };
        var b = SB.Create(scene, Quiet, start);
        var mine = b.Ships.Where(s => s.Side == side).ToList();
        var big = mine.OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).First();
        var orders = Click(b, side, 0, 15000);
        // the same ship with none of its friends on the field
        var lone = SB.Create(scene with { Ships = scene.Ships.Where((_, i) => b.Ships[i].Side != side || i == big.Id).ToImmutableArray() }, Quiet, start);
        var it = lone.Ships.First(s => s.Side == side);
        lone.Submit(orders.First(o => o.Ship == big.Id) with { Ship = it.Id, Turn = 0 });
        foreach (var o in orders) b.Submit(o);
        long flown = 0, alone = 0; int most = 0; string who = "";
        var waited = new int[b.Ships.Count];
        for (int k = 1; k <= 1200; k++)
        {
            var (was, then) = (big.Motion, it.Motion);
            b.Step();
            if (k <= LeavesTicks) { lone.Step(); flown += Away(big.Motion, was); alone += Away(it.Motion, then); }
            var v = b.View(side);
            foreach (var s in mine)
            {
                waited[s.Id] = v.Ship(s.Id)?.WaitsFor is >= 0 and var f && b.Ships[f].Side == side ? waited[s.Id] + 1 : 0;
                if (waited[s.Id] > most) (most, who) = (waited[s.Id], $"{s.Class.Name} for {b.Ships[v.Ship(s.Id)!.WaitsFor!.Value].Class.Name}");
            }
        }
        return (flown, alone, most, who);
    }

    // m7-space-battle T276: one click for the whole fleet, and the biggest ship leaves its start at once: after 45 s it has flown at least 40 of 100 of what it flies alone, and nobody waits longer than
    // 30 s for a friend (the mark is 20, and T277 counts how often that is missed). Before, the Edict had flown 33 and 24 of 100
    [Theory]
    [InlineData("what-the-hand-left", 0, 1)]
    [InlineData("what-the-hand-left", 0, 2)]
    [InlineData("the-canyon", 0, 1)]
    [InlineData("thunderheads", 0, 2)]
    [InlineData("night-shift", 0, 2)]
    public void TheBiggestLeavesAtOnce(string fight, int side, int start)
    {
        var g = Leaves(fight, side, (ulong)start);
        Assert.True(g.Flown * 100 >= g.Alone * OfAlonePercent && g.Waited <= WaitsLongest, $"{g.Flown / M} m of {g.Alone / M}, waited {g.Waited / 10} s: {g.Who}");
    }

    // m7-space-battle T277: the same for both sides of all named fights, starts 1 to 6 (long run)
    [Fact, Trait("Category", "Play")]
    public void EveryBiggestLeavesAtOnce()
    {
        var all = (from f in SpaceFight.All(Design) from side in new[] { 0, 1 } from start in Enumerable.Range(1, 6) select (f.Id, Side: side, Start: start)).ToArray();
        var got = new (long Flown, long Alone, int Waited, string Who)[all.Length];
        Parallel.For(0, all.Length, i => got[i] = Leaves(all[i].Id, all[i].Side, (ulong)all[i].Start));
        var slow = all.Where((_, i) => got[i].Flown * 100 < got[i].Alone * OfAlonePercent).ToList(); var long_ = all.Where((_, i) => got[i].Waited > WaitsMost).ToList();
        Assert.True(slow.Count <= SlowMost && long_.Count <= LongMost, $"of {all.Length} slow {slow.Count}: {string.Join(", ", slow)}\nwaited {long_.Count}: {string.Join(", ", long_)}");
    }
    private const int SlowMost = 6, LongMost = 14; // of 168; measured 3 and 10. The goal is none

    // the middle two thirds of the field: five columns and three rows, in hundredths of its radius
    private static readonly int[] Columns = { -50, -25, 0, 25, 50 }, Rows = { -40, 0, 40 };
    private const long NearerM = 3000;

    /// <summary>One ship alone on this map, from the start of its fleet, sent to 15 places: those it was refused, and those it had not come 3 km nearer to after two minutes (half the way, if that is less).</summary>
    private static List<string> Lost(string name, SpaceGround ground, string foe)
    {
        var bad = new List<string>();
        var scene = SpaceScene.Of(ground, new SpaceFleet(ImmutableArray.Create(new FleetShip(name))), new SpaceFleet(ImmutableArray.Create(new FleetShip(foe))), -1, 0, FromTheFile);
        scene = scene with { Ships = scene.Ships[..1], Squadrons = ImmutableArray<SquadronStart>.Empty };
        foreach (int c in Columns) foreach (int r in Rows)
        {
            var b = SB.Create(scene, Quiet, 1, false, true);
            var s = b.Ships[0];
            var to = (X: scene.RadiusMm * c / 100, Y: scene.RadiusMm * r / 100);
            b.Submit(SpaceOrder.Move(0, to));
            var from = s.Motion;
            b.Step();
            bool refused = b.DrainEvents().Any(e => e is OrderRefused);
            if (s.CurrentOrder is { } o) to = o.Points[^1]; // a hole among the rocks that it is too long for: the nearest place outside
            long far = Away(from, to.X, to.Y);
            for (int k = 0; k < 1200 && !refused && (k < 5 || s.Order != null); k++) { b.Step(); refused = b.DrainEvents().Any(e => e is OrderRefused); }
            long nearer = far - Away(s.Motion, to.X, to.Y);
            if (refused) bad.Add($"{name} {ground.Id} ({c}, {r}) refused");
            else if (nearer < Math.Min(NearerM * M, far / 2)) bad.Add($"{name} {ground.Id} ({c}, {r}) {nearer / M} m nearer");
        }
        return bad;
    }
    // still open: the way round is long there, for the longest ship alone. A place leaves this list when its map is wider; none may join it
    private static readonly string[] LongWayRound = { "Edict drain (-50, -40)", "Edict drain (-50, 0)", "Edict harvested (-50, 0)", "Edict harvested (50, 40)" };

    // m7-space-battle T271: every class gets to 15 places in the middle two thirds of each of the twelve maps: no order is refused, and after two minutes it is 3 km nearer.
    // From the start in the file of the place: this is about the ways among its stones, how near two fleets start is T208.
    // Before, the Ice Field refused 13 of 15 to the Edict, and the Yard refused the open place behind its dock to every ship
    [Fact, Trait("Category", "Play")]
    public void EveryClassGetsAbout()
    {
        var jobs = (from n in Quiet.Names where Quiet[n].Fighter == null from g in SpaceGround.All(Design) select (Name: n, Ground: g)).ToArray();
        var bad = new List<string>[jobs.Length];
        Parallel.For(0, jobs.Length, i => bad[i] = Lost(jobs[i].Name, jobs[i].Ground, Quiet[jobs[i].Name].Side == 0 ? "Wasp" : "Writ"));
        var lost = bad.SelectMany(x => x).Where(x => x.EndsWith("refused", StringComparison.Ordinal) || !LongWayRound.Any(w => x.StartsWith(w, StringComparison.Ordinal))).ToList();
        Assert.True(lost.Count == 0, string.Join("\n", lost));
    }

    /// <summary>
    /// Every ship of one side gets a place of its own, half of them forward and half back, two seconds after one another, in every second draw after one click for all of them. In the first minute
    /// after its order: how many stood for longer than 10 s. And how much later the biggest is there than it would be without its friends, ticks.
    /// </summary>
    private static (int Ships, int Stood, int Longest, int Lost) OwnPlaces(string fight, int side, int draw)
    {
        const int Lasts = 1500;
        var scene = SpaceFight.Load(Design, fight).Scene(Design, Quiet) with { Squadrons = ImmutableArray<SquadronStart>.Empty, Task = null };
        var rng = new GameRng((ulong)(draw * 2 + side + 1));
        var b = SB.Create(scene, Quiet, 1, false, true);
        var mine = b.Ships.Where(s => s.Side == side).ToList();
        long x = mine.Sum(s => s.Motion.Xmm) / mine.Count, y = mine.Sum(s => s.Motion.Ymm) / mine.Count;
        int to = SpaceMath.Direction(-x, -y);
        (long X, long Y) At(long right, long ahead) => (x + SpaceMath.Scale(ahead * M, SpaceMath.Sin(to)) + SpaceMath.Scale(right * M, SpaceMath.Cos(to)), y + SpaceMath.Scale(ahead * M, SpaceMath.Cos(to)) - SpaceMath.Scale(right * M, SpaceMath.Sin(to)));
        var goal = new (long X, long Y)[b.Ships.Count];
        var when = new int[b.Ships.Count];
        var given = new List<SpaceShip>();
        while (given.Count < mine.Count)
        {
            var left = mine.Except(given).ToList();
            var s = left[rng.NextInt(0, left.Count - 1)];
            for (int t = 0; t < 50; t++)
            {
                goal[s.Id] = At(rng.NextInt(-4000, 4000), given.Count % 2 == 1 ? -rng.NextInt(500, 2500) : rng.NextInt(2000, 7000));
                if (given.All(g => SpaceMath.Length(goal[g.Id].X - goal[s.Id].X, goal[g.Id].Y - goal[s.Id].Y) > 1500 * M)) break;
            }
            when[s.Id] = 30 + 20 * given.Count;
            given.Add(s);
        }
        var big = mine.OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).First();
        int[] still = new int[b.Ships.Count], longest = new int[b.Ships.Count];
        var last = b.Ships.Select(s => s.Motion).ToArray();
        (long X, long Y) Ahead(SpaceShip s) => (s.Motion.Xmm + SpaceMath.Scale(4000 * M, SpaceMath.Sin(to)), s.Motion.Ymm + SpaceMath.Scale(4000 * M, SpaceMath.Cos(to)));
        int Fly(SB on, IReadOnlyList<SpaceShip> ships, SpaceShip mind, Action<int> each)
        {
            int there = 0;
            for (int k = 1; k <= Lasts; k++)
            {
                if (k == 5 && draw % 2 == 1) foreach (var o in Formation.InTurn(on.View(side), ships.Select(s => SpaceOrder.Move(s.Id, Ahead(s))).ToList())) on.Submit(o);
                foreach (var s in ships) if (k == when[ships.Count == 1 ? big.Id : s.Id]) on.Submit(SpaceOrder.Move(s.Id, goal[ships.Count == 1 ? big.Id : s.Id]));
                on.Step();
                if (k > when[big.Id] && mind.CurrentOrder is { Goes: true } o1 && Away(mind.Motion, o1.Points[^1].X, o1.Points[^1].Y) > 300 * M) there = k;
                each(k);
            }
            return there;
        }
        int there = Fly(b, mine, big, k =>
        {
            foreach (var s in mine)
            {
                var m = s.Motion;
                bool goes = k > when[s.Id] && k <= when[s.Id] + 600 && s.CurrentOrder is { Goes: true } o && Away(m, o.Points[^1].X, o.Points[^1].Y) > NearMm;
                still[s.Id] = goes && Away(m, last[s.Id]) < HardlyMm && Off(m.H, last[s.Id].H) * 10 < Deg ? still[s.Id] + 1 : 0;
                longest[s.Id] = Math.Max(longest[s.Id], still[s.Id]);
                last[s.Id] = m;
                // T274, the words are true: it says whom it waits for only while that one is near, and not while it turns. rule: m7-space-battle §17.1
                var v = b.View(side).Ship(s.Id)!;
                Assert.False(v.Turning && v.WaitsFor != null, $"{fight} {side} {draw}: {s.Class.Name} {s.Id} turns and says it waits, tick {k}");
                if (v.WaitsFor is int who and >= 0 && s.ShutBy != who) Assert.True(Away(m, b.Ships[who].Motion) < Quiet.Params.ClearMm(s.Class, b.Ships[who].Class) + 1000 * M, $"{fight} {side} {draw}: {s.Class.Name} {s.Id} waits for one far away, tick {k}");
            }
        });
        var alone = SB.Create(scene with { Ships = scene.Ships.Where((_, i) => i == big.Id || b.Ships[i].Side != side).ToImmutableArray() }, Quiet, 1, false, true);
        var self = alone.Ships.First(s => s.Side == side);
        return (mine.Count, mine.Count(s => longest[s.Id] > 100), mine.Max(s => longest[s.Id]), there - Fly(alone, new[] { self }, self, _ => { }));
    }

    // m7-space-battle T272: five orders for five ships, that is how everybody plays: every ship of a side gets a place of its own, in all named fights, both sides, eight draws each.
    // The biggest has the right of way: on average it is at most 6 s later than alone; hardly anybody stands for longer than 10 s in the first minute. Before: 13 s, 80 of 1,016 ships
    [Fact, Trait("Category", "Play")]
    public void EveryShipItsOwnPlace()
    {
        var sides = (from f in SpaceFight.All(Design) let b = SB.Create(f.Scene(Design, Quiet), Quiet, 1, false, true) from side in new[] { 0, 1 } where b.Ships.Count(s => s.Side == side) >= 3 select (f.Id, Side: side)).ToList();
        var draws = (from s in sides from d in Enumerable.Range(0, 8) select (s.Id, s.Side, Draw: d)).ToArray();
        var got = new (int Ships, int Stood, int Longest, int Lost)[draws.Length];
        Parallel.For(0, draws.Length, i => got[i] = OwnPlaces(draws[i].Id, draws[i].Side, draws[i].Draw));
        int stood = got.Sum(g => g.Stood), late = got.Count(g => g.Lost >= 100), lost = got.Sum(g => g.Lost) / got.Length;
        string bad = string.Join("\n", draws.Select((d, i) => (d, g: got[i])).Where(x => x.g.Stood > 0 || x.g.Lost >= 100).Select(x => $"{x.d}: stood {x.g.Stood}, longest {x.g.Longest / 10} s, the biggest loses {x.g.Lost / 10} s"));
        Assert.True(stood <= OwnStoodMost && late <= OwnLateMost && lost <= 60, $"of {got.Sum(g => g.Ships)} ships in {got.Length} draws stood {stood}; the biggest 10 s late in {late}, on average {lost / 10.0} s\n{bad}");
    }

    // m7-space-battle T273: a Bond II lies right in the way of a Mandate, across it, and gets its own order before or after it: the Mandate never goes aside for it and is at most 10 s later than alone
    [Theory]
    [InlineData(1200, true)]
    [InlineData(1200, false)]
    [InlineData(1600, true)]
    [InlineData(1600, false)]
    public void TheBiggerOneHasTheRightOfWay(int aheadM, bool bigFirst)
    {
        int There(params SpaceStart[] ships)
        {
            var b = Fight(Quiet, 1, Open, ships);
            var orders = ships.Select((s, i) => i == 0 ? SpaceOrder.Move(0, (0, 5000 * M)) : SpaceOrder.Move(1, (0, -4500 * M))).ToList();
            if (!bigFirst) orders.Reverse();
            foreach (var o in orders) { b.Submit(o); for (int k = 0; k < 20; k++) b.Step(); }
            for (int k = 0; k < 2500; k++)
            {
                if (Away(b.Ships[0].Motion, 0, 5000 * M) < 300 * M) return b.Tick;
                b.Step();
                Assert.True(b.Ships[0].YieldsTo < 0, $"the Mandate goes aside at {b.Tick}");
            }
            return 9999;
        }
        var big = new SpaceStart("Mandate", 0, -3000 * M, 0);
        int alone = There(big), both = There(big, new SpaceStart("Bond II", 0, (-3000 + aheadM) * M, 90 * Deg));
        Assert.True(both <= alone + 100 + (bigFirst ? 0 : 20), $"alone {alone / 10} s, with the Bond in its way {both / 10} s");
    }

    // m7-space-battle T275: an Edict crosses the Drain with one or two Writs on their standing escort order: they scout far enough ahead of it, and it never stands. Before, a Writ slid across the street
    // in front of it, and it went back and round the whole field (QA-200)
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(1, 3)]
    [InlineData(2, 3)]
    public void TheEscortOfAnEdictIsNotInItsWay(int writs, int seed)
    {
        var scene = SpaceScene.Of(SpaceGround.Load(Design, "drain"), SpaceFleet.Of(Enumerable.Repeat("Writ", writs).Prepend("Edict").ToArray()), SpaceFleet.Of("Barricade", "Rake"), 0, (ulong)seed, SpaceData.Default);
        var b = SB.Create(scene, SpaceData.Default, (ulong)seed);
        b.Step();
        var e = b.Ships.Single(s => s.Class.Name == "Edict");
        b.Submit(SpaceOrder.Move(e.Id, (478_333, 4_468_726)));
        bool goes = false;
        for (int k = 0; k < 2500 && Away(e.Motion, 478_333, 4_468_726) > 800 * M; k++)
        {
            b.Step();
            goes |= e.Motion.Speed > 3000; // 30 m/s in millimetres a tick
            Assert.False(goes && e.Motion.Speed < HardlyMm, $"it stands at {b.Tick}");
        }
        Assert.InRange(Away(e.Motion, 478_333, 4_468_726), 0, 800 * M);
    }
}
