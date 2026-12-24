using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>No order is lost: each gets a plan, or an answer why not, within a second. rule: m7-space-battle §7.7, §7.9, §8 (Move)</summary>
public class SpaceOrderTests
{
    // m7-space-battle T71: random orders for four ships among the 21 rocks, zigzags of up to 16 points and places far off the field among them
    [Fact] public void EveryOrderIsAnsweredWithinASecond() => EveryOrderIsAnswered(4);

    [Fact]
    [Trait("Category", "Play")]
    public void TwelveHundredOrdersAreAnsweredWithinASecond() => EveryOrderIsAnswered(24);

    private static void EveryOrderIsAnswered(int runs)
    {
        var late = new System.Collections.Concurrent.ConcurrentBag<string>();
        int orders = 0;
        Parallel.For(0, runs, run =>
        {
            var rng = new GameRng((ulong)run + 7100);
            var b = SB.Create(Scene("first"), Sheet, (ulong)run, false, true);
            var open = new int[4]; Array.Fill(open, -1);
            for (int t = 1; t <= 1500; t++)
            {
                if (t % 30 == 1)
                {
                    int s = rng.NextInt(0, 3);
                    var points = Enumerable.Range(0, rng.NextInt(0, 2) == 0 ? rng.NextInt(2, 16) : 1).Select(_ => rng.NextInt(0, 9) == 0 ? (rng.NextInt(-9, 9) * 400_000_000_000L, rng.NextInt(-9, 9) * 1_000_000_000L) : RandomPlace(rng)).ToArray();
                    b.Submit(rng.NextInt(0, 7) == 0 ? SpaceOrder.Back(s, points[0].Item1, points[0].Item2) : SpaceOrder.Move(s, points) with { Facing = rng.NextInt(0, 1) == 0 ? rng.NextInt(0, 359) * Deg : null });
                    open[s] = t; Interlocked.Increment(ref orders);
                }
                b.Step();
                foreach (var e in b.DrainEvents())
                    if ((e switch { PlanMade p => p.Ship, ShipWaits w => w.Ship, OrderRefused r => r.Order.Ship, _ => -1 }) is var who and >= 0) open[who] = -1;
                for (int s = 0; s < 4; s++) if (open[s] >= 0 && t - open[s] >= 10) { late.Add($"run {run} ship {s}: the order of tick {open[s]}"); open[s] = -1; }
            }
        });
        Assert.True(late.IsEmpty, $"{late.Count} of {orders}: {string.Join("; ", late.Take(8))}");
    }

    // m7-space-battle T72: any place is taken; off the field it is the nearest one on it, in a rock the nearest one beside it
    [Theory]
    [InlineData(3_100_000_000, 0, 90)]
    [InlineData(0, long.MinValue, 180)]
    [InlineData(long.MaxValue, long.MaxValue, 45)]
    [InlineData(-9_000_000, 0, 270)]
    public void APlaceOffTheFieldIsItsEdge(long x, long y, int toward)
    {
        var b = In(Open, new SpaceStart("Wasp", 0, 0, 0));
        b.Submit(SpaceOrder.Move(0, (x, y)));
        ToRest(b, 1500);
        var m = b.Ships[0].Motion;
        Assert.InRange(SpaceMath.Length(m.Xmm, m.Ymm), Open.RadiusMm - 60 * M, Open.RadiusMm);
        Assert.InRange(Off(SpaceMath.Direction(m.Xmm, m.Ymm), toward * Deg), 0, Deg);
        Assert.InRange(Away(m, b.Ships[0].CurrentOrder!.Points[0].X, b.Ships[0].CurrentOrder!.Points[0].Y), 0, 25 * M);
    }

    // m7-space-battle T73: a zigzag of 16 points is planned stretch by stretch, every point is passed, and no speed is lost where one plan takes over from the other
    [Fact]
    public void ALongListIsFlownInStretchesWithoutAStop()
    {
        foreach (string name in Four)
        {
            var via = Enumerable.Range(0, 16).Select(k => (X: (k % 2 == 0 ? -4 : 4) * Km, Y: (-6 + k * 4 / 5) * Km / 1)).Select((p, k) => (p.X, -6 * Km + k * 800 * M)).ToArray();
            var b = In(Open, new SpaceStart(name, -6 * Km, -4 * Km, 90 * Deg));
            b.Submit(SpaceOrder.Move(0, via));
            var s = b.Ships[0];
            var near = new long[16]; Array.Fill(near, long.MaxValue);
            int stretches = 0;
            Plan? plan = null;
            long longest = 0;
            for (int k = 0; k < 30_000; k++)
            {
                b.Step();
                for (int i = 0; i < 16; i++) near[i] = Math.Min(near[i], Away(s.Motion, via[i].Item1, via[i].Item2));
                if (s.CurrentPlan == null) break;
                if (s.CurrentPlan == plan) continue;
                plan = s.CurrentPlan; stretches++;
                longest = Math.Max(longest, plan.Frames.Length);
                var own = b.View(0).Ship(0)!;
                // what the screen draws: the plan, then the points it does not reach yet; the last of the plan's points and the rest are the end of the list
                if (own.WayAhead.Length > 0) Assert.Equal(via[^own.WayAhead.Length..], own.WayAhead.ToArray());
                if (stretches > 1 && near[14] > 150 * M) Assert.True(s.Motion.Speed * 100 >= s.Class.TopSpeed * 10, $"{name}: {s.Motion.Speed * 100 / s.Class.TopSpeed}% of top speed at the seam, tick {b.Tick}");
            }
            Assert.All(near, n => Assert.InRange(n, 0, 150 * M));
            Assert.InRange(stretches, 2, 16);
            Assert.InRange(longest, 1, Sheet.Params.StretchTicks + 3500); // three minutes and one leg
            Assert.Equal(0, s.Motion.Speed);
        }
    }

    // m7-space-battle T74: a ring of rocks has no way in
    [Fact]
    public void WhereNoWayLeadsTheOrderIsRefused()
    {
        var ring = Enumerable.Range(0, 12).Select(k => new Circle(SpaceMath.Scale(2 * Km, SpaceMath.Sin(k * 30 * Deg)), SpaceMath.Scale(2 * Km, SpaceMath.Cos(k * 30 * Deg)), 500 * M)).ToImmutableArray();
        var b = Fight(Sheet, 1, Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "large", ring)) }, new SpaceStart("Wasp", 0, -5 * Km, 0));
        b.Submit(SpaceOrder.Move(0, (0, 0)));
        b.Step();
        Assert.Equal("noway", Assert.Single(b.DrainEvents().OfType<OrderRefused>()).Why);
        Assert.Null(b.Ships[0].CurrentOrder);
        b.Submit(SpaceOrder.Move(0, (0, 5 * Km)));
        ToRest(b, 1500);
        Assert.InRange(Away(b.Ships[0].Motion, 0, 5 * Km), 0, 25 * M);
    }

    // m7-space-battle T75: hemmed in all round a ship says which ship it waits for, and goes when that one is gone
    [Fact]
    public void AShipThatCannotMoveSaysWhatItWaitsFor()
    {
        var around = Enumerable.Range(0, 6).Select(k => new SpaceStart("Wasp", SpaceMath.Scale(1005 * M, SpaceMath.Sin(k * 60 * Deg)), SpaceMath.Scale(1005 * M, SpaceMath.Cos(k * 60 * Deg)), 0)).ToList();
        var b = Fight(Sheet, 1, Open, around.Prepend(new SpaceStart("Mandate", 0, 0, 0)).ToArray());
        b.Submit(SpaceOrder.Move(0, (0, 5 * Km)));
        b.Step(); b.Step(); b.Step();
        var wait = Assert.Single(b.DrainEvents().OfType<ShipWaits>());
        Assert.InRange(wait.For, 1, 6);
        Assert.Equal(wait.For, b.View(0).Ship(0)!.WaitsFor);
        for (int k = 1; k <= 6; k++) b.Submit(SpaceOrder.Move(k, (SpaceMath.Scale(4 * Km, SpaceMath.Sin((k - 1) * 60 * Deg + 30 * Deg)), SpaceMath.Scale(4 * Km, SpaceMath.Cos((k - 1) * 60 * Deg + 30 * Deg)))));
        ToRest(b, 4000);
        Assert.InRange(Away(b.Ships[0].Motion, 0, 5 * Km), 0, 25 * M);
        Assert.Null(b.View(0).Ship(0)!.WaitsFor);
    }
}
