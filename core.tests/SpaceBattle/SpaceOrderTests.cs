using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>No order is lost: each gets a real way within a second, or an answer why not. rule: m7-space-battle §7.7, §7.9, §8 (Move)</summary>
public class SpaceOrderTests
{
    // m7-space-battle T71: random orders for four ships among the 21 rocks, zigzags of up to 16 points and places far off the field among them
    [Fact] public void EveryOrderHasAWayWithinASecond() => EveryOrderHasAWay(4, 95);

    [Fact]
    [Trait("Category", "Play")]
    public void TwelveHundredOrdersHaveAWayWithinASecond() => EveryOrderHasAWay(24, 95);

    /// <summary>A real way: not the slow flight of a ship that looks for one, nor its braking. Of three kinds of orders alike, with 1, 2 to 3 and 4 to 16 points.</summary>
    private static void EveryOrderHasAWay(int runs, int percent)
    {
        var late = new System.Collections.Concurrent.ConcurrentBag<string>();
        var orders = new int[3]; var soon = new int[3];
        Parallel.For(0, runs, run =>
        {
            var rng = new GameRng((ulong)run + 7100);
            var b = SB.Create(SpaceRuns.Free(Scene("first")), Sheet, (ulong)run, false, true);
            var open = new int[4]; Array.Fill(open, -1);
            var drifts = new int[4]; var kind = new int[4];
            for (int t = 1; t <= 1500; t++)
            {
                if (t % 30 == 1)
                {
                    int s = rng.NextInt(0, 3), k = rng.NextInt(0, 2);
                    var points = Enumerable.Range(0, k == 0 ? 1 : k == 1 ? rng.NextInt(2, 3) : rng.NextInt(4, 16)).Select(_ => rng.NextInt(0, 9) == 0 ? (rng.NextInt(-9, 9) * 400_000_000_000L, rng.NextInt(-9, 9) * 1_000_000_000L) : RandomPlace(rng)).ToArray();
                    b.Submit((rng.NextInt(0, 7) == 0 ? SpaceOrder.Back(s, 0, 0) with { Points = points.ToImmutableArray() } : SpaceOrder.Move(s, points)) with { Facing = rng.NextInt(0, 1) == 0 ? rng.NextInt(0, 359) * Deg : null });
                    open[s] = t; drifts[s] = 0; kind[s] = k; Interlocked.Increment(ref orders[k]);
                }
                b.Step();
                Assert.Empty(b.DrainEvents().OfType<OrderRefused>());
                foreach (var s in b.Ships)
                {
                    if (s.CurrentOrder == null) continue;
                    bool way = s.CurrentPlan is { OnlyStops: false } p && p != s.Waits && (s.PlannedTo >= 0 || s.YieldsTo >= 0) || s.CurrentPlan == null && s.Motion.Speed == 0 && s.Leg == s.CurrentOrder.Points.Length - 1 && s.Search == null && s.RetryAt < 0;
                    if (way && open[s.Id] >= 0) { if (t - open[s.Id] <= 10) Interlocked.Increment(ref soon[kind[s.Id]]); open[s.Id] = -1; }
                    drifts[s.Id] = way || s.WaitsFor >= 0 ? 0 : drifts[s.Id] + 1; // it has a way, or it says which ship holds it up
                    if (drifts[s.Id] == 31) late.Add($"run {run} ship {s.Id} tick {t}: no way for 3 s");
                }
            }
        });
        Assert.True(late.IsEmpty, string.Join("; ", late.Take(8)));
        for (int k = 0; k < 3; k++) Assert.True(soon[k] * 100 >= percent * orders[k], $"{string.Join(", ", soon)} of {string.Join(", ", orders)}");
    }

    // m7-space-battle T71: the order that drifted for a minute and a half
    [Fact]
    public void TheWayToTheFirstPointComesFirst()
    {
        for (int heading = 0; heading < 360; heading += 90)
        {
            var b = Fight(Sheet, 1, SpaceRuns.Free(Scene("first")), new SpaceStart("Mandate", 300 * M, -6300 * M, heading * Deg));
            b.Submit(SpaceOrder.Move(0, (-1930 * M, 5906 * M), (3759 * M, -1295 * M)));
            for (int t = 0; t < 10; t++) b.Step();
            var s = b.Ships[0];
            Assert.True(s.CurrentPlan != null && s.CurrentPlan != s.Waits);
            Assert.Equal((0, 0L), (s.PlannedTo, s.CurrentPlan!.Rest.Speed)); // it ends at rest on the first point
            Assert.InRange(Away(s.CurrentPlan.Rest, -1930 * M, 5906 * M), 0, 25 * M);
            for (int t = 0; t < 600; t++) b.Step();
            Assert.Equal((1, 0L), (s.PlannedTo, s.CurrentPlan!.Rest.Speed)); // the way on took over
            Assert.InRange(Away(s.CurrentPlan.Rest, 3759 * M, -1295 * M), 0, 25 * M);
            Assert.Contains(s.CurrentPlan.Frames, f => Away(f.M, -1930 * M, 5906 * M) < 150 * M);
        }
    }

    // m7-space-battle T72: the nearest place on the field may be a hole between a rock and the edge that no way leads into: then the nearest one with a way
    [Fact]
    public void APlaceThatIsShutInIsPassedOver()
    {
        var b = Fight(Sheet, 1, SpaceRuns.Free(Scene("first")), new SpaceStart("Wasp", -183 * M, -600 * M, 0));
        b.Submit(SpaceOrder.Move(0, (3056 * M, -6075 * M)));
        b.Step(); b.Step();
        Assert.Empty(b.DrainEvents().OfType<OrderRefused>());
        Assert.InRange(SpaceMath.Length(b.Ships[0].CurrentPlan!.GoalX - 3056 * M, b.Ships[0].CurrentPlan!.GoalY + 6075 * M), 0, 900 * M);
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
        Assert.Null(b.WhyNot(SpaceOrder.Move(0, (x, y))));
        Assert.NotNull(b.Preview(SpaceOrder.Move(0, (x, y)))!.Plan); // the pointer may be anywhere
        b.Submit(SpaceOrder.Move(0, (x, y)));
        ToRest(b, 1500);
        var m = b.Ships[0].Motion;
        Assert.InRange(SpaceMath.Length(m.Xmm, m.Ymm), Open.RadiusMm - 60 * M, Open.RadiusMm);
        Assert.InRange(Off(SpaceMath.Direction(m.Xmm, m.Ymm), toward * Deg), 0, Deg);
        Assert.InRange(Away(m, b.Ships[0].CurrentOrder!.Points[0].X, b.Ships[0].CurrentOrder!.Points[0].Y), 0, 25 * M);
    }

    // m7-space-battle T73: a zigzag of 16 points, and 16 points twice round a ring, are planned stretch by stretch, every point is passed, and no speed is lost where one plan takes over from
    // the other. In the zigzag nearly every seam lies in a hairpin, where a ship has no speed anyway: there the ring does the asking
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALongListIsFlownInStretchesWithoutAStop(bool ring)
    {
        foreach (string name in Four)
        {
            var via = Enumerable.Range(0, 16).Select(k => (X: (k % 2 == 0 ? -4 : 4) * Km, Y: (-6 + k * 4 / 5) * Km / 1)).Select((p, k) => (p.X, -6 * Km + k * 800 * M)).ToArray();
            if (ring) via = Enumerable.Range(1, 16).Select(k => (SpaceMath.Scale(6 * Km, SpaceMath.Sin(k * 45 * Deg)), SpaceMath.Scale(-6 * Km, SpaceMath.Cos(k * 45 * Deg)))).ToArray();
            var b = In(Open, new SpaceStart(name, -6 * Km, -4 * Km, 90 * Deg));
            b.Submit(SpaceOrder.Move(0, via));
            var s = b.Ships[0];
            var near = new long[16]; Array.Fill(near, long.MaxValue);
            int stretches = 0, planned = -1; // one more of the list planned; a better way for the same points is the same stretch
            Plan? plan = null;
            long longest = 0;
            int looked = 0; // so often a plan took over away from a hairpin
            for (int k = 0; k < 30_000; k++)
            {
                b.Step();
                for (int i = 0; i < 16; i++) near[i] = Math.Min(near[i], Away(s.Motion, via[i].Item1, via[i].Item2));
                if (s.CurrentPlan == null) break;
                if (s.CurrentPlan == plan) continue;
                plan = s.CurrentPlan;
                if (s.PlannedTo != planned) { planned = s.PlannedTo; stretches++; }
                longest = Math.Max(longest, plan.Frames.Length);
                var own = b.View(0).Ship(0)!;
                // what the screen draws: the plan, then the points it does not reach yet; the last of the plan's points and the rest are the end of the list
                if (own.WayAhead.Length > 0) Assert.Equal(via[^own.WayAhead.Length..], own.WayAhead.ToArray());
                // a hairpin is turned in at the point itself, seam or no seam: there it has no speed
                if (b.Tick <= 300 || plan.Arrive - b.Tick < 300 || !ring && via.Any(p => Away(s.Motion, p.Item1, p.Item2) < 600 * M)) continue;
                looked++;
                Assert.True(s.Motion.Speed * 100 >= s.Class.TopSpeed * 10, $"{name}: {s.Motion.Speed * 100 / s.Class.TopSpeed}% of top speed at the seam, tick {b.Tick}");
            }
            Assert.All(near, n => Assert.InRange(n, 0, 150 * M));
            Assert.True(stretches is >= 2 and <= 20 && (!ring || looked > 0), $"{name}: {stretches} stretches, {looked} seams looked at");
            Assert.InRange(longest, 1, Sheet.Params.StretchTicks + 3500); // three minutes and one leg
            Assert.Equal(0, s.Motion.Speed);
        }
    }

    // m7-space-battle T74: a ring of rocks has no way in. Who is outside flies to the nearest place outside it, on its own side; who is inside flies up to the rocks. No order is refused for that
    [Fact]
    public void WhereNoWayLeadsItGoesAsNearAsItCan()
    {
        var ring = Enumerable.Range(0, 12).Select(k => new Circle(SpaceMath.Scale(2 * Km, SpaceMath.Sin(k * 30 * Deg)), SpaceMath.Scale(2 * Km, SpaceMath.Cos(k * 30 * Deg)), 500 * M)).ToImmutableArray();
        var closed = Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "large", ring)) };
        var b = Fight(Sheet, 1, closed, new SpaceStart("Wasp", 0, -5 * Km, 0));
        var before = Fight(Sheet, 1, closed, new SpaceStart("Wasp", 0, -5 * Km, 0));
        var shown = before.Preview(SpaceOrder.Move(0, (0, 0)))!; // the ghost shows that place before the click
        b.Submit(SpaceOrder.Move(0, (0, 0)));
        b.Step();
        Assert.Empty(b.DrainEvents().OfType<OrderRefused>());
        var to = b.Ships[0].CurrentOrder!.Points[^1];
        Assert.InRange(SpaceMath.Length(to.X, to.Y), 2200 * M, 2900 * M); // the rocks end 2.3 to 2.5 km out, then half a Wasp and its room
        Assert.True(to.Y < 0 && Math.Abs(to.X) < 1000 * M, $"{to}");
        for (int k = 0; k < 50 && shown.Searching; k++) shown = before.Preview(SpaceOrder.Move(0, (0, 0)), shown)!;
        Assert.InRange(SpaceMath.Length(shown.Plan!.GoalX - to.X, shown.Plan.GoalY - to.Y), 0, 1000);
        ToRest(b, 1500);
        Assert.InRange(Away(b.Ships[0].Motion, to.X, to.Y), 0, 25 * M);
        b.Submit(SpaceOrder.Move(0, (0, 5 * Km)));
        ToRest(b, 1500);
        Assert.InRange(Away(b.Ships[0].Motion, 0, 5 * Km), 0, 25 * M);

        b = Fight(Sheet, 1, closed, new SpaceStart("Wasp", 0, 0, 0));
        b.Submit(SpaceOrder.Move(0, (0, 5 * Km)));
        b.Step();
        Assert.Empty(b.DrainEvents().OfType<OrderRefused>());
        to = b.Ships[0].CurrentOrder!.Points[^1];
        Assert.InRange(SpaceMath.Length(to.X, to.Y), 1000 * M, 1700 * M);
        Assert.True(to.Y > 0, $"{to}");
    }

    // m7-space-battle T168 (QA-196): a ship that let another one pass says so on its way, and no longer when it has come to its place
    [Fact]
    public void WhoHasArrivedIsHeldUpByNobody()
    {
        int gaveWay = 0; var stays = SpaceSpecials.With(p => p with { PassM = -1 }); // friends pass over one another now, so nobody would have to wait here
        for (int k = 0; k < 12; k++)
        {
            // two that cross: the small one makes way for the big one
            var b = Fight(stays, 1, Open, new SpaceStart("Mandate", -3 * Km, 0, 90 * Deg), new SpaceStart("Writ", 0, (-2000 - 150 * k) * M, 0));
            b.Submit(SpaceOrder.Move(0, (3 * Km, 0))); b.Submit(SpaceOrder.Move(1, (0, 2500 * M)));
            bool waited = false;
            for (int t = 0; t < 1500; t++) { b.Step(); waited |= b.View(0).Ship(1)!.WaitsFor == 0; }
            if (waited) gaveWay++;
            Assert.Equal(0, b.Ships[1].Motion.Speed);
            Assert.Null(b.View(0).Ship(1)!.WaitsFor);
        }
        Assert.True(gaveWay > 0, "nobody let the other one pass");
    }

    // m7-space-battle T274: the words are true. One click sends a fleet to the side, and every bow has to come round first: a ship says whom it waits for only while that one is near, and never
    // while it turns itself. Before, a Mandate was "held up by the Edict" for 20 s, all of which it turned
    [Fact]
    public void WhoTurnsWaitsForNobody()
    {
        int turned = 0; var stays = SpaceSpecials.With(p => p with { PassM = -1 }); // as in T168
        for (int k = 0; k < 6; k++)
        {
            long apart = (2000 + 100 * k) * M;
            var b = Fight(stays, 1, Open, new SpaceStart("Edict", 0, 0, 0), new SpaceStart("Mandate", -apart, 0, 0), new SpaceStart("Decree", apart, 0, 0), new SpaceStart("Decree", 2 * apart, 0, 0), new SpaceStart("Warrant", -2 * apart, 0, 0), new SpaceStart("Writ", -3 * apart, 0, 0));
            foreach (var o in Formation.InTurn(b.View(0), b.Ships.Select(s => SpaceOrder.Move(s.Id, (s.Motion.Xmm + (k % 2 == 0 ? 3 : -3) * Km, s.Motion.Ymm - Km))).ToArray())) b.Submit(o);
            for (int t = 0; t < 600; t++)
            {
                b.Step();
                foreach (var v in b.View(0).Ships)
                {
                    var s = b.Ships[v.Id];
                    if (v.Turning && s.WaitsFor >= 0) turned++; // it lets a friend go first, and turns meanwhile
                    Assert.False(v.Turning && v.WaitsFor != null, $"{v.Class.Name} {v.Id} turns and says that it waits, tick {t}");
                    if (v.WaitsFor is int who and >= 0 && s.ShutBy != who) Assert.True(Away(v.Motion, b.Ships[who].Motion) < Sheet.Params.ClearMm(v.Class, b.Ships[who].Class) + Km, $"{v.Class.Name} {v.Id} waits for one far away, tick {t}");
                }
            }
        }
        Assert.True(turned > 0, "nobody turned while it let another one go first");
    }

    // m7-space-battle T169: one click for three ships: the preview says when each has the target in range, to a few seconds, so the first and the last are known; one that will wait out of reach
    // for the shield says no time, and one that has it in range already says now
    [Fact]
    public void ThePreviewSaysWhenATargetIsInRange()
    {
        var b = Fight(Sheet, 1, Open, new SpaceStart("Mandate", -2 * Km, -5 * Km, 0), new SpaceStart("Decree", 0, -6 * Km, 0), new SpaceStart("Edict", 4000 * M, -4 * Km, 0), new SpaceStart("Barricade", 0, 3 * Km, 180 * Deg)); // its bow points at them already: one that turns it to them is in range 9 s sooner, and nobody can know that before
        var orders = Enumerable.Range(0, 3).Select(i => SpaceOrder.Attack(i, 3)).ToArray();
        var shown = b.Preview(orders);
        for (int k = 0; k < 200 && shown.Any(p => p!.Searching); k++) shown = b.Preview(orders, shown);
        for (int i = 0; i < 3; i++) b.Submit(orders[i] with { Shown = shown[i] });
        long Reach(int i) => b.Ships[i].Class.Batteries.Where(g => g.Gun != GunKind.Ciws).Max(g => g.ReachMm);
        var there = new int[3];
        for (int t = 0; t < 1500; t++)
        {
            b.Step();
            for (int i = 0; i < 3; i++) if (there[i] == 0 && SB.Gap(b.Ships[i].Class, b.Ships[i].Motion, b.Ships[3].Class, b.Ships[3].Motion) <= Reach(i)) there[i] = b.Tick;
        }
        string told = string.Join(", ", there.Select((at, i) => $"{b.Ships[i].Class.Name}: told {shown[i]!.InRangeAt}, came at {at}"));
        Assert.True(there.Select((at, i) => at > 0 && Math.Abs(shown[i]!.InRangeAt - at) * 20 <= at).All(x => x), told); // to a twentieth of the time
        Assert.True(there.Max() - there.Min() > 100, string.Join(" ", there));
        Assert.Equal(b.Tick, b.Preview(orders[0])!.InRangeAt);

        var small = Fight(Clear, 1, Open, new SpaceStart("Writ", 0, -3 * Km, 0), new SpaceStart("Rake", 0, 6 * Km, 180 * Deg));
        small.Step();
        var writ = small.Preview(SpaceOrder.Attack(0, 1))!;
        Assert.Equal((true, -1), (writ.Waits, writ.InRangeAt));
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

    // m7-space-battle T156 (68 B1): the way shown is the way flown. From the start of the first fight the Mandate is sent to 180 random places, each time as a player does it: the order is
    // looked at until the search is over, then given. Nobody is in the way; at most one in sixty is flown more than 300 m beside the way that was shown: there it found one on its way that is seconds sooner
    [Fact]
    public void TheWayShownIsTheWayFlown()
    {
        var off = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(1, 181, n =>
        {
            var rng = new GameRng((ulong)n);
            var b = SB.Create(Scene("five-wasps") with { Ships = Scene("five-wasps").About }, SpaceData.Default, 1, false, true);
            var order = SpaceOrder.Move(0, RandomPlace(rng, 5500));
            var p = b.Preview(order);
            for (int k = 0; k < 600 && p is { Searching: true }; k++) p = b.Preview(order, p);
            if (p?.Plan is not { } plan) return;
            var shown = plan.Frames.Where((_, k) => k % 5 == 0).Select(x => x.M).ToArray();
            b.Submit(order with { Shown = p });
            b.Step();
            long most = 0;
            for (int t = 0; t < 3000 && b.Ships[0].CurrentPlan != null; t++) { b.Step(); if (t % 5 == 0) most = Math.Max(most, shown.Min(m => Away(m, b.Ships[0].Motion))); }
            if (most > 300 * M) off.Add($"{n}: {most / M} m, {plan.Kind}");
        });
        Assert.True(off.Count <= 3, string.Join("; ", off));
    }

    // m7-space-battle T156: with a second point the way on is not kept waiting by that: all of it is there after 40 looks, but for one list in ten whose way on is hard to find
    [Fact]
    public void AListIsShownToItsEndSoon()
    {
        var late = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(1, 41, n =>
        {
            var rng = new GameRng((ulong)n);
            var b = SB.Create(Scene("five-wasps") with { Ships = Scene("five-wasps").About }, SpaceData.Default, 1, false, true);
            var order = SpaceOrder.Move(0, RandomPlace(rng, 5500), RandomPlace(rng, 5500));
            var p = b.Preview(order);
            int looks = 1;
            for (; looks < 40 && (p?.Plan == null || p.WayAhead.Length > 0); looks++) p = b.Preview(order, p);
            if (p?.Plan is not { } plan || p.WayAhead.Length > 0 && plan.Arrive - b.Tick < b.Data.Params.StretchTicks) late.Add($"{n}: {p?.Plan?.Kind}, {p?.WayAhead.Length} to go");
        });
        Assert.True(late.Count <= 4, string.Join("; ", late));
    }

    // m7-space-battle T506 (68 B3): the way shown is the way flown for two points in a row too. The same start and the same way to give the order, 90 lists of two random places: at most two of them are flown
    // more than 300 m beside the way that was shown. Before, one in five was: past the first point the Mandate looked for a sooner way than a makeshift one, and the preview had not
    [Fact]
    public void TheSecondStretchShownIsFlown() => Assert.True(FlownOtherwise(1, 91) is var off && off.Count <= 2, $"{off.Count}: {string.Join("; ", off)}");

    // m7-space-battle T736: the same for the 360 lists after those, and none of them: with nobody else on the move the ship does not look for some seconds less on another way than the one shown (5 of them before)
    [Fact]
    public void WithNobodyAboutItIsFlownAsShown() => Assert.Empty(FlownOtherwise(91, 451));

    /// <summary>The lists of two random places, by number, of which the ship flies one more than 300 m beside what was shown.</summary>
    private static List<string> FlownOtherwise(int first, int end)
    {
        var off = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(first, end, n =>
        {
            var rng = new GameRng((ulong)n);
            var b = SB.Create(Scene("five-wasps") with { Ships = Scene("five-wasps").About }, SpaceData.Default, 1, false, true);
            var order = SpaceOrder.Move(0, RandomPlace(rng, 5500), RandomPlace(rng, 5500));
            var p = b.Preview(order);
            for (int k = 0; k < 600 && p is { Searching: true }; k++) p = b.Preview(order, p);
            if (p?.Plan is not { } plan || p.WayAhead.Length > 0) return;
            var shown = plan.Frames.Where((_, k) => k % 5 == 0).Select(x => x.M).ToArray();
            b.Submit(order with { Shown = p });
            b.Step();
            long most = 0;
            for (int t = 0; t < 6000 && b.Ships[0].CurrentPlan != null; t++) { b.Step(); if (t % 5 == 0) most = Math.Max(most, shown.Min(m => Away(m, b.Ships[0].Motion))); }
            if (most > 300 * M) off.Add($"{n}: {most / M} m, {plan.Kind}");
        });
        return off.ToList();
    }
}
