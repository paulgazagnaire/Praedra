using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Leaving the field: by order, from the edge, 15 s after the ship has come there. rule: m7-space-battle §19.1 to §19.5</summary>
public class SpaceLeaveTests(ITestOutputHelper output)
{
    private static readonly SpaceData Peace = With(p => p with { Guns = false, Fog = false });
    private static bool AtEdge(SB b, int i) => SpaceMath.Length(b.Ships[i].M.Xmm, b.Ships[i].M.Ymm) >= b.Scene.RadiusMm - 300 * M;

    // m7-space-battle §30.6: whoever weighs a ship that has no engines left is told that its way out takes as long as he ever looks ahead, from every place: its thousands of millions of seconds ran over and came back below nothing
    [Fact]
    public void AShipWithoutEnginesTakesTheLongestWayOut()
    {
        foreach (int x in new[] { -6000, -3000, 0, 2000, 5000 })
        {
            var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", x, 0, 0), At("Rake", 0, -6000, 0)) }, Peace, 1, false, true); b.SetEngineHits(0, Flight.EnginesOut); b.Step();
            var v = b.View(0);
            Assert.Equal("engines", v.Ship(0)!.CannotLeave); Assert.Equal(WayOut.LongestS, WayOut.Of(v, v.Ship(0)!).Seconds); Assert.Equal(-1, WayOut.Takes(v, 0));
        }
    }

    // m7-space-battle T146: from 60 places among the rocks each of the four ships leaves: the way ends at the edge, the count begins in the tick in which it is within 300 m of it,
    // 15 s later it is gone, and that is the tick that the preview showed: never later, and sooner only when it found a sooner way in flight. With a waypoint it passes that one first
    [Fact]
    public void AShipLeavesWhenThePreviewSaysSo()
    {
        var off = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, 60, k =>
        {
            var rng = new GameRng((ulong)k + 1450);
            string name = new[] { "Mandate", "Writ", "Rake", "Wasp" }[k % 4];
            SB b;
            while (true) try { b = Fight(Peace, 1, Scene("first"), At(name, rng.NextInt(-6000, 6000), rng.NextInt(-6000, 6000), rng.NextInt(0, 359))); break; } catch (ArgumentException) { }
            var by = k % 3 == 0 ? new[] { RandomPlace(rng, 5000) } : Array.Empty<(long, long)>();
            var order = SpaceOrder.Retreat(0, by);
            SpacePreview? shown = null;
            for (int n = 0; n < 60 && (shown == null || shown.Searching || shown.LeavesAt < 0); n++) shown = b.Preview(order, shown);
            int says = shown!.LeavesAt;
            b.Submit(order with { Shown = shown });
            int began = -1, came = -1; bool passed = by.Length == 0;
            var all = new List<SpaceEvent>();
            while (!b.Ships[0].Gone && b.Tick < 6000)
            {
                b.Step(); all.AddRange(b.DrainEvents());
                if (b.Ships[0].Gone) break;
                passed |= by.Length > 0 && Away(b.Ships[0].M, new Motion { X = b.Ships[0].CurrentOrder!.Points[0].X * 1000, Y = b.Ships[0].CurrentOrder!.Points[0].Y * 1000 }) < 300 * M;
                if (came < 0 && passed && AtEdge(b, 0) && all.OfType<ShipJumps>().Any()) came = b.Tick;
            }
            began = all.OfType<ShipJumps>().Select(e => e.Tick).DefaultIfEmpty(-1).First();
            int gone = all.OfType<ShipLeft>().Select(e => e.Tick).DefaultIfEmpty(-1).First();
            bool sooner = all.OfType<PlanMade>().Any(e => e.Why == PlanReason.Blocked);
            if (says != gone && !(sooner && gone < says) || gone != began + 150 || came != began || !passed || !all.OfType<ShipLeaving>().Single().On || b.Ships[0].Fate != ShipFate.Left)
                off.Add($"{k} {name}: shown {says}, at the edge {came}, counts from {began}, gone {gone}, passed {passed}, {b.Ships[0].Fate}");
        });
        Assert.True(off.IsEmpty, string.Join("\n", off));
    }

    // m7-space-battle T147: hits do not stop the count, a change of behaviour does not either; Stop and a new order do, and it begins anew. The fourth hit on the engines or on the
    // jump drive ends it with that word
    [Fact]
    public void WhatStopsTheCount()
    {
        (SB B, List<SpaceEvent> All) Counting()
        {
            var b = Fight(With(p => p with { Fog = false }), 1, Open, At("Writ", 0, 7000, 0), At("Rake", 0, 4600, 0), At("Mandate", 0, -5000, 0));
            b.Submit(SpaceOrder.Attack(1, 0)); b.Submit(SpaceOrder.Retreat(0));
            var all = new List<SpaceEvent>();
            for (int t = 0; t < 600 && !all.OfType<ShipJumps>().Any(); t++) { b.Step(); all.AddRange(b.DrainEvents()); b.Ships[0].Hull = b.Ships[0].Class.HullMilli; }
            Assert.NotEmpty(all.OfType<ShipJumps>());
            all.Clear();
            return (b, all);
        }
        void Go(SB b, List<SpaceEvent> all, int ticks) { for (int t = 0; t < ticks; t++) { b.Step(); all.AddRange(b.DrainEvents()); if (!b.Ships[0].Gone) b.Ships[0].Hull = b.Ships[0].Class.HullMilli; } }

        var (hit, seen) = Counting();
        hit.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
        Go(hit, seen, 150);
        Assert.True(seen.OfType<TurnLanded>().Any(e => e.Target == 0 && e.Hits > 0) && hit.Ships[0].Left);

        foreach (var other in new[] { SpaceOrder.Stop(0), SpaceOrder.Move(0, (0, 6000 * M)) })
        {
            var (b, all) = Counting();
            Go(b, all, 100);
            b.Submit(other);
            Go(b, all, 200);
            Assert.False(b.Ships[0].Gone);
            Assert.False(Assert.Single(all.OfType<ShipLeaving>()).On);
            Assert.Equal(-1, b.View(0).Ship(0)!.LeavesAt);
            b.Submit(SpaceOrder.Retreat(0));
            Go(b, all, 140); // from full again
            Assert.False(b.Ships[0].Gone);
        }
        foreach (string what in new[] { "engines", "jump" })
        {
            var (b, all) = Counting();
            Go(b, all, 50);
            if (what == "jump") b.Ships[0].Systems[(int)SpaceSystem.Jump] = 4; else b.SetEngineHits(0, Flight.EnginesOut);
            Go(b, all, 200);
            Assert.Equal((SpaceOrderKind.Retreat, what), all.OfType<OrderEnded>().Where(e => e.Order.Ship == 0).Select(e => (e.Order.Kind, e.Why)).Single());
            Assert.False(b.Ships[0].Gone);
        }
    }

    // m7-space-battle T148: who cannot leave says why before the order does, and the order is refused with the same word. Without the order nobody leaves, however long it lies there
    [Theory]
    [InlineData("engines")]
    [InlineData("jump")]
    [InlineData(null)]
    public void WhoCannotLeaveSaysSo(string? why)
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Writ", 0, 7400, 0), At("Mandate", 0, 0, 0), At("Rake", 0, -5000, 0)) }, Peace, 1, false, true);
        if (why == "engines") b.SetEngineHits(0, Flight.EnginesOut);
        if (why == "jump") b.Ships[0].Systems[(int)SpaceSystem.Jump] = 4;
        for (int t = 0; t < 400; t++) b.Step();
        Assert.False(b.Ships[0].Gone);
        Assert.Equal(why, b.View(0).Ship(0)!.CannotLeave);
        Assert.Equal(why, b.WhyNot(SpaceOrder.Retreat(0)));
        Assert.Equal(why == null, b.Preview(SpaceOrder.Retreat(0)) != null);
        b.DrainEvents();
        b.Submit(SpaceOrder.Retreat(0));
        for (int t = 0; t < 400; t++) b.Step();
        Assert.Equal(why == null, b.Ships[0].Left);
        Assert.Equal(why, b.DrainEvents().OfType<OrderRefused>().SingleOrDefault()?.Why);
    }

    // m7-space-battle T149: an enemy that sees the ship is told that it leaves, when its count begins and that it is gone, and its attack ends with `left`. One that does not see it
    // hears nothing and keeps its mark
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoSeesItLeaveKnows(bool sees)
    {
        // the Rake looks on from 3 km, or lies on the far side of the field behind a rock, which hides even a jump
        var field = sees ? Open : Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "large", ImmutableArray.Create(new Circle(-3500 * M, 3300 * M, 1000 * M)))) };
        var b = Fight(With(p => p with { Guns = false, Fog = true }), 1, field, At("Writ", 0, 6500, 0), At("Mandate", 0, -6500, 0), At("Rake", 0, 3500, 0));
        b.Step(); b.DrainEvents(1);
        if (sees) b.Submit(SpaceOrder.Attack(2, 0));
        else { b.Ships[2].M = b.Ships[2].M with { X = -7_000_000_000, Y = 0 }; b.Step(); Assert.Null(b.View(1).Ship(0)); Assert.Single(b.View(1).Marks.Where(m => m.Id == 0)); }
        b.Submit(SpaceOrder.Retreat(0));
        var all = new List<SpaceEvent>();
        while (!b.Ships[0].Gone && b.Tick < 2000)
        {
            b.Step(); all.AddRange(b.DrainEvents(1));
            if (sees && b.Tick > 5 && !b.Ships[0].Gone)
            {
                var it = b.View(1).Ship(0)!;
                Assert.True(it.Leaving && it.Order == null && it.LeavesAt == b.Ships[0].JumpAt);
            }
        }
        Assert.True(b.Ships[0].Left);
        Assert.Equal(sees ? (1, 1, 1) : (0, 0, 0), (all.OfType<ShipLeaving>().Count(), all.OfType<ShipJumps>().Count(), all.OfType<ShipLeft>().Count()));
        Assert.Equal(sees ? 0 : 1, b.View(1).Marks.Count(m => m.Id == 0));
        if (sees) Assert.Equal("left", all.OfType<OrderEnded>().Single().Why);
    }

    // m7-space-battle T150: the side whose last ship leaves has given up the field; both last ships in one tick: nobody wins; a friend left behind fights on. Who left is not lost
    [Theory]
    [InlineData("last", 1, SpaceEndReason.Left)]
    [InlineData("both", -1, SpaceEndReason.Left)]
    [InlineData("friend", null, null)]
    [InlineData("killed", 1, SpaceEndReason.Destroyed)]
    public void TheLastOneThatLeaves(string how, int? winner, SpaceEndReason? reason)
    {
        var b = Fight(With(p => p with { Fog = false }), 1, Open, At("Mandate", -7300, 0, 270), At("Writ", 0, -7300, 180), At("Rake", 7300, 0, 90));
        foreach (int i in how == "friend" ? new[] { 1 } : how == "killed" ? new[] { 0 } : how == "both" ? new[] { 0, 1, 2 } : new[] { 0, 1 }) b.Submit(SpaceOrder.Retreat(i));
        for (int t = 0; t < 400 && b.Result == null; t++) { b.Step(); if (how == "killed" && b.Ships[0].Left) b.Ships[1].HullLost = b.Ships[1].Hull; }
        Assert.Equal((winner, reason), (b.Result?.Winner, b.Result?.Reason));
        Assert.Equal(how == "killed" ? ShipFate.Destroyed : ShipFate.Left, b.Ships[1].Fate);
        Assert.Equal(how == "both" ? ShipFate.Left : ShipFate.OnField, b.Ships[2].Fate);
    }

    // m7-space-battle T151: five ships of one side that leave together from one corner of the field all get off it, and none waits for another one to be gone
    [Fact]
    public void AWholeSideLeaves()
    {
        int longest = 0;
        for (ulong n = 1; n <= 10; n++)
        {
            var b = SB.Create(Scene("five-wasps").Start(n, Peace), Peace, n, false, true);
            for (int i = 2; i < 8; i++) b.Submit(SpaceOrder.Retreat(i));
            var all = new List<SpaceEvent>();
            for (int t = 0; t < 2500 && b.Result == null; t++) { b.Step(); all.AddRange(b.DrainEvents()); }
            Assert.True(Enumerable.Range(2, 6).All(i => b.Ships[i].Left), $"start {n}: {string.Join(" ", b.Ships.Select(s => s.Fate))}");
            longest = Math.Max(longest, all.OfType<ShipLeft>().Max(e => e.Tick));
        }
        output.WriteLine($"the last one is gone after {longest / 10} s");
        Assert.True(longest <= 1200, $"the last one is gone after {longest / 10} s");
    }

    // m7-space-battle T152: the place at the edge is the one reached soonest: from 32 places among the rocks, against all 24 directions flown ahead, it takes at most 15% longer than
    // the best of them, but in 4. An estimate picks it, and the rocks on a way cost time that no estimate sees
    [Fact]
    public void TheSoonestEdge()
    {
        long edge = Scene("first").RadiusMm;
        var slow = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, 32, k =>
        {
            var rng = new GameRng((ulong)k + 77);
            string name = new[] { "Mandate", "Writ", "Rake", "Wasp" }[k % 4];
            SB b;
            while (true) try { b = Fight(Peace, 1, Scene("first"), At(name, rng.NextInt(-6000, 6000), rng.NextInt(-6000, 6000), rng.NextInt(0, 359))); break; } catch (ArgumentException) { }
            SpacePreview Look(SpaceOrder o) { SpacePreview? p = null; for (int n = 0; n < 60 && (p == null || p.Searching); n++) p = b.Preview(o, p)!; return p!; }
            int took = Look(SpaceOrder.Retreat(0)).LeavesAt - 150, best = int.MaxValue;
            for (int i = 0; i < 24; i++)
            {
                int way = i * 15 * Deg;
                long x = b.Ships[0].M.Xmm, y = b.Ships[0].M.Ymm, along = SpaceMath.Scale(x, SpaceMath.Sin(way)) + SpaceMath.Scale(y, SpaceMath.Cos(way));
                long far = SpaceMath.Root(along * along + edge * edge - x * x - y * y) - along - 60 * M;
                var plan = Look(SpaceOrder.Move(0, (x + SpaceMath.Scale(far, SpaceMath.Sin(way)), y + SpaceMath.Scale(far, SpaceMath.Cos(way))))).Ship.Plan;
                int at = plan == null ? -1 : plan.Frames.ToList().FindIndex(f => SpaceMath.Length(f.M.Xmm, f.M.Ymm) >= edge - 300 * M);
                if (at >= 0) best = Math.Min(best, plan!.Start + at + 1);
            }
            if (took * 100 > best * 115) slow.Add($"{k} {name}: {took / 10} s, the best {best / 10} s");
        });
        output.WriteLine(string.Join("\n", slow));
        Assert.True(slow.Count <= 4, string.Join("\n", slow));
    }

    // m7-space-battle T154: the way out leads away from the guns. In the first fight, as soon as the Rake is in sight, a plain Retreat of the Mandate from 20 starts comes into the reach
    // of the Rake's guns, from where that one is, on at most 1 of 20; with a Rake that has no shells left it flies to the soonest edge, and that way does in many. Waypoints overrule it
    [Fact]
    public void TheWayOutLeadsAwayFromTheGuns()
    {
        System.Collections.Concurrent.ConcurrentBag<string> off = new(), into = new(), before = new();
        Parallel.For(1, 21, n =>
        {
            var b = SB.Create(Scene("five-wasps").Start((ulong)n, Peace), Peace, (ulong)n, false, true);
            b.Step();
            (long X, long Y) Out(SpaceOrder o) => b.Preview(o)!.Ship.Order!.Points[^1];
            var (m, rake) = (b.Ships[0].M, b.Ships[2].M);
            bool InReach((long X, long Y) to) => Enumerable.Range(0, 101).Any(k => Away(new Motion { X = (m.Xmm + (to.X - m.Xmm) * k / 100) * 1000, Y = (m.Ymm + (to.Y - m.Ymm) * k / 100) * 1000 }, rake) <= b.Ships[2].Class.LongReachMm);
            if (InReach(Out(SpaceOrder.Retreat(0)))) into.Add($"start {n}");
            var past = Out(SpaceOrder.Retreat(0, new[] { (rake.Xmm, rake.Ymm + 2000 * M) }));
            b.Ships[2].Systems[(int)SpaceSystem.Weapons] = 4;
            if (InReach(Out(SpaceOrder.Retreat(0)))) before.Add($"start {n}");
            if (SpaceMath.Length(past.X - rake.Xmm, past.Y - rake.Ymm) > SpaceMath.Length(past.X - m.Xmm, past.Y - m.Ymm)) off.Add($"start {n}: the waypoint behind the Rake does not count");
        });
        Assert.True(off.IsEmpty, string.Join("\n", off));
        output.WriteLine($"the soonest way in reach of the Rake {before.Count} of 20, the way that is taken {into.Count}");
        Assert.True(into.Count <= 1 && before.Count >= 5, $"the soonest way in reach of the Rake {before.Count} of 20, the way that is taken {into.Count}: {string.Join(", ", into)}");
    }

    // m7-space-battle T155: from the tick in which its drive counts down a ship is seen at any distance, and the other side is told when it will be gone; a rock in between hides it
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AJumpIsSeen(bool rock)
    {
        var data = With(p => p with { Guns = false, Fog = true });
        var field = rock ? Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "large", ImmutableArray.Create(new Circle(0, 0, 1500 * M)))) } : Open;
        var b = Fight(data, 1, field, At("Mandate", 0, -6500, 0), At("Rake", 0, 6500, 0));
        b.Step(); b.DrainEvents(0);
        Assert.Null(b.View(0).Ship(1));
        b.Submit(SpaceOrder.Retreat(1));
        var all = new List<SpaceEvent>();
        int seen = 0;
        while (!b.Ships[1].Gone && b.Tick < 2000)
        {
            b.Step(); all.AddRange(b.DrainEvents(0));
            bool counts = b.Ships[1].JumpAt >= 0 && b.Tick > b.Ships[1].JumpAt - data.Params.JumpTicks;
            if (b.Ships[1].Gone) break;
            Assert.Equal(counts && !rock, b.View(0).Ship(1) != null);
            if (b.View(0).Ship(1) is { } it) { seen++; Assert.Equal(b.Ships[1].JumpAt, it.LeavesAt); }
        }
        Assert.True(b.Ships[1].Left);
        Assert.Equal(rock ? 0 : data.Params.JumpTicks - 1, seen);
        Assert.Equal(rock ? (0, 0) : (1, 1), (all.OfType<ShipJumps>().Count(), all.OfType<ShipLeft>().Count()));
    }
}
