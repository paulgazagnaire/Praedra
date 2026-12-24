using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Friends that meet: somebody always moves. And orders for several ships at once. rule: m7-space-battle §7.5, §10.8, §17.3</summary>
public class SpaceFriendTests
{
    /// <summary>A wall of rocks right across the field with one gap in the middle, this wide between the rocks.</summary>
    private static SpaceScene Wall(int gapM)
    {
        const int r = 700;
        var rocks = new List<Circle>();
        for (long x = gapM / 2 + r; x < 8500; x += 2 * r - 200) { rocks.Add(new Circle(x * M, 0, r * M)); rocks.Add(new Circle(-x * M, 0, r * M)); }
        return Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "large", rocks.ToImmutableArray())) };
    }

    private static (int[] Arrived, int Longest, string Log) Fly(SB b, int most)
    {
        var at = new int[b.Ships.Count];
        int longest = 0, now = 0;
        var log = new List<string>();
        for (int t = 1; t <= most && at.Contains(0); t++)
        {
            b.Step();
            foreach (var e in b.DrainEvents()) if (e is PlanMade p) log.Add($"{t} ship {p.Ship} {p.Why} {p.Plan.Kind} {(p.Plan.Astern ? "astern " : "")}to {p.Plan.GoalX / M},{p.Plan.GoalY / M} at {p.Plan.Arrive}; yields {b.Ships[p.Ship].YieldsTo}");
            foreach (var s in b.Ships)
                if (at[s.Id] == 0 && s.CurrentPlan == null && s.Motion.Speed == 0 && Away(s.Motion, s.CurrentOrder!.Points[^1].X, s.CurrentOrder.Points[^1].Y) < 130 * M) at[s.Id] = t;
            now = b.Ships.All(s => at[s.Id] == 0 && s.Motion.Speed * 20 < s.Class.TopSpeed) ? now + 1 : 0;
            longest = Math.Max(longest, now);
        }
        return (at, longest, string.Join("\n", log));
    }

    // m7-space-battle T84: two friends through the same gap in opposite directions: both arrive, and never do both of them stand
    [Theory]
    [InlineData("Mandate", "Writ")]
    [InlineData("Writ", "Mandate")]
    [InlineData("Mandate", "Mandate")]
    [InlineData("Writ", "Writ")]
    public void TwoFriendsThroughOneGap(string north, string south)
    {
        var scene = Wall(1600);
        var alone = new int[2];
        for (int k = 0; k < 2; k++)
        {
            var a = Fight(With(p => p), 1, scene, k == 0 ? At(north, 0, -3000, 0) : At(south, 0, 3000, 180));
            a.Submit(SpaceOrder.Move(0, (0, k == 0 ? 3000 * M : -3000 * M)));
            alone[k] = Fly(a, 6000).Arrived[0];
        }
        var b = Fight(With(p => p), 1, scene, At(north, 0, -3000, 0), At(south, 0, 3000, 180));
        b.Submit(SpaceOrder.Move(0, (0, 3000 * M))); b.Submit(SpaceOrder.Move(1, (0, -3000 * M)));
        var (at, longest, log) = Fly(b, 6000);
        // the longer one goes first, the other one clears the way for it; two of the same length lose as much each
        int first = b.Ships[1].Class.LengthMm > b.Ships[0].Class.LengthMm ? 1 : 0;
        var (soon, late) = north == south ? (20, 20) : (15, 25);
        Assert.True(!at.Contains(0) && at[first] * 10 <= alone[first] * soon && at[1 - first] * 10 <= alone[1 - first] * late && longest <= 150, $"alone {alone[0]} {alone[1]}, together {at[0]} {at[1]}, both still {longest}\n{log}");
    }

    // m7-space-battle T85: an enemy lies in the only gap: the ship goes up to it, says whom it waits for, and goes on when that one is gone
    [Fact]
    public void AnEnemyInTheGapIsWaitedFor()
    {
        var b = Fight(With(p => p with { Guns = false, Fog = false }), 1, Wall(1600), At("Mandate", 0, -4000, 0), At("Rake", 0, 0, 90));
        b.Submit(SpaceOrder.Move(0, (0, 4 * Km)));
        for (int t = 0; t < 1500; t++) b.Step();
        Assert.Equal((0L, 1), (b.Ships[0].Motion.Speed, b.View(0).Ship(0)!.WaitsFor));
        Assert.InRange(b.Ships[0].Motion.Ymm, -1400 * M, -1000 * M); // it has come as near as it may
        b.Submit(SpaceOrder.Move(1, (0, 6 * Km)));
        var (at, _, log) = Fly(b, 3000);
        Assert.True(at[0] > 0 && b.View(0).Ship(0)!.WaitsFor == null, log);
    }

    // m7-space-battle T85: a friend that has nothing to do lies in the only gap: it clears the way, whatever its size, and goes back to its place
    [Theory]
    [InlineData("Mandate", "Writ")]
    [InlineData("Writ", "Mandate")]
    public void AnIdleFriendInTheGapClearsTheWay(string comes, string lies)
    {
        var b = Fight(With(p => p), 1, Wall(1600), At(comes, 0, -4000, 0), At(lies, 0, 0, 0));
        b.Submit(SpaceOrder.Move(1, (0, 100 * M)));
        ToRest(b, 300);
        b.Submit(SpaceOrder.Move(0, (0, 4 * Km)));
        var (at, _, log) = Fly(b, 4000);
        Assert.True(at[0] > 0 && at[1] > 0, log);
    }

    // m7-space-battle T86: orders for two ships at once: each knows the new way of the one before it, and what is shown is what is flown
    [Fact]
    public void OrdersForSeveralShipsAreFlownAsShown()
    {
        var rng = new GameRng(86);
        for (int n = 0; n < 24; n++)
        {
            var b = SB.Create(Free(Scene("first")), Sheet, (ulong)n, false, true);
            var orders = new[] { 1, 0 }.Select(s => SpaceOrder.Move(s, RandomPlace(rng))).ToArray(); // the Writ first, the Mandate round its new way
            var shown = b.Preview(orders);
            for (int k = 0; k < 400 && shown.Any(p => p!.Searching); k++) shown = b.Preview(orders, shown);
            for (int k = 0; k < 2; k++) b.Submit(orders[k] with { Shown = shown[k] });
            b.Step();
            var made = b.DrainEvents().OfType<PlanMade>().ToList();
            Assert.True(orders.Select((o, k) => (o.Ship, shown[k]!.Plan!.Mark)).SequenceEqual(made.Select(e => (e.Ship, e.Plan.Mark))), $"{n}: shown {string.Join(", ", orders.Select((o, k) => $"{o.Ship} {shown[k]!.Plan!.Kind} bold {shown[k]!.Plan!.Bold} {shown[k]!.Plan!.Arrive}"))}; flown {string.Join(", ", made.Select(e => $"{e.Ship} {e.Why} {e.Plan.Kind} bold {e.Plan.Bold} {e.Plan.Arrive}"))}");
        }
    }

    // m7-space-battle T86: why an order would be refused is what the refusal says; asking changes nothing
    [Fact]
    public void WhyNotIsTheRefusal()
    {
        var b = Fight(With(p => p), 1, Free(Scene("first")), At("Mandate", 300, -6300, 0), At("Writ", 300, -4300, 0), At("Rake", 200, 6300, 180), At("Wasp", 200, 4300, 180));
        b.SetEngineHits(1, 4);
        b.Step();
        var answers = new List<string>();
        foreach (var o in new[] { SpaceOrder.Move(0, (0, 0)), SpaceOrder.Move(1, (0, 0)), SpaceOrder.Back(1, 0, 0), SpaceOrder.Attack(0, 2), SpaceOrder.Attack(0, 1), SpaceOrder.Escort(0, 0), SpaceOrder.Escort(0, 2), SpaceOrder.Move(0), SpaceOrder.Stop(0) })
        {
            ulong before = b.StateHash();
            string? why = b.WhyNot(o);
            Assert.Equal(before, b.StateHash());
            b.DrainEvents(); b.Submit(o); b.Step();
            Assert.Equal(why, b.DrainEvents().OfType<OrderRefused>().SingleOrDefault()?.Why);
            answers.Add(why ?? "-");
        }
        Assert.Equal("- engines engines unseen friend self enemy nowhere -", string.Join(" ", answers));
    }

    // m7-space-battle T86: the view tells to which waypoint the ship is on its way
    [Fact]
    public void TheViewKnowsTheNextWaypoint()
    {
        var b = Fight(With(p => p), 1, Open, At("Writ", 0, -5000, 0));
        var points = new[] { (0L, -2 * Km), (2 * Km, 0L), (0L, 3 * Km) };
        b.Submit(SpaceOrder.Move(0, points));
        b.Step();
        int leg = 0;
        for (int t = 0; t < 4000 && b.Ships[0].CurrentPlan != null; t++)
        {
            int now = b.View(0).Ship(0)!.Leg;
            if (now != leg) { Assert.Equal(leg + 1, now); Assert.InRange(Away(b.Ships[0].Motion, points[leg].Item1, points[leg].Item2), 0, 500 * M); leg = now; }
            b.Step();
        }
        Assert.Equal(2, leg);
        Assert.InRange(Away(b.Ships[0].Motion, 0, 3 * Km), 0, 25 * M);
    }

    /// <summary>The first fight, the Mandate told after 15 s to fly to a place this far from it: when it is there, in ticks, how long it lay on one spot for more than 10 s, and how much of that the player can see why: it turns, or it says who holds it up.</summary>
    private static (int Ticks, int Still, int Told) GetsAway(SpaceScene start, ulong seed, long east, long north, bool enemies)
    {
        var b = SB.Create(start, SpaceData.Default, seed, false, true);
        var foe = new SimpleEnemy(1);
        var m = b.Ships[0];
        (long X, long Y) to = default, spot = default;
        int since = 0, still = 0, told = 0;
        while (b.Result == null && b.Tick < 2000 && !m.EnginesOut && !m.Gone)
        {
            if (enemies) foreach (var o in foe.Think(b.View(1))) b.Submit(o);
            if (b.Tick == 150) b.Submit(SpaceOrder.Move(0, to = (m.Motion.Xmm + east * M, m.Motion.Ymm + north * M)));
            b.Step(); b.DrainEvents();
            if (b.Tick <= 151) continue;
            if (SpaceMath.Length(m.Motion.Xmm - to.X, m.Motion.Ymm - to.Y) < 350 * M) return (b.Tick - 150, still, told);
            if (SpaceMath.Length(m.Motion.Xmm - spot.X, m.Motion.Ymm - spot.Y) > 150 * M) { spot = (m.Motion.Xmm, m.Motion.Ymm); since = b.Tick; }
            else if (b.Tick - since > 100) { still++; if (m.WaitsFor != null || m.Motion.W != 0) told++; }
        }
        return (int.MaxValue, still, told);
    }

    /// <summary>The same from eight starts of the first fight: how many need more than twice as long as alone or never get there, the ticks on one spot, and those of them with a reason.</summary>
    private static (int Late, int Still, int Told) GetsAway(long east, long north)
    {
        var all = Enumerable.Range(1, 8).AsParallel().Select(k =>
        {
            var start = Scene("five-wasps").Start((ulong)k, SpaceData.Default);
            return (Alone: GetsAway(start, (ulong)k, east, north, false).Ticks, Real: GetsAway(start, (ulong)k, east, north, true));
        }).ToList();
        return (all.Count(a => a.Real.Ticks > 2L * a.Alone), all.Sum(a => a.Real.Still), all.Sum(a => a.Real.Told));
    }

    // m7-space-battle T153 (QA-183): Wasps that turn about a Mandate do not hold it up. Told to get away to the south-west in the first fight, it is there in less than twice the time it takes alone
    [Fact]
    public void SmallEnemiesDoNotHoldABigShipUp() => Assert.Equal(0, GetsAway(-3031, -1750).Late);

    // m7-space-battle T153: the same in the five directions in which the enemy is. The Rake comes through some of these ways: then the ship lets it pass, and says so. A ship at rest turns before it leaves: that is seen
    [Fact, Trait("Category", "Play")]
    public void ABigShipGetsAway()
    {
        var all = new[] { (-1750L, -3031L), (-3031, -1750), (-3500, 0), (-3031, 1750), (-1750, 3031) }.Select(d => GetsAway(d.Item1, d.Item2)).ToList();
        string found = string.Join("; ", all.Select(a => $"late {a.Late} of 8, {a.Still / 10} s on one spot, {a.Told / 10} s of that with a reason"));
        Assert.True(all.Sum(a => a.Late) <= 7 && all.Sum(a => a.Still) <= 7000, found);
        Assert.True(all.Sum(a => a.Told) * 10 >= all.Sum(a => a.Still) * 9, found);
    }

    // m7-space-battle T153: one that lies still is gone round, as anything else that does
    [Fact]
    public void ASmallEnemyAtRestIsGoneRound()
    {
        var b = Fight(With(p => p with { Guns = false }), 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 0, 3000, 90));
        b.Submit(SpaceOrder.Move(0, (0, 7000 * M)));
        for (int k = 0; k < 2000 && b.Ships[0].Motion.Ymm < 6900 * M; k++) { b.Step(); Assert.True(b.Tick < 20 || b.Ships[0].WaitsFor == null, $"held up at {b.Tick}"); }
        Assert.True(b.Ships[0].Motion.Ymm >= 6900 * M);
        Assert.Equal((0, 3000 * M), (b.Ships[1].Motion.Xmm, b.Ships[1].Motion.Ymm));
    }
}
