using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Behaviour, escort, crippled ships and how a battle ends. rule: m7-space-battle §8, §9, §15, §18</summary>
public class SpaceEndTests
{
    private static readonly SpaceData Quiet = With(p => p with { DamagePercent = 0 });

    private static List<SpaceEvent> Run(SB b, int ticks, Action? each = null)
    {
        var all = new List<SpaceEvent>();
        for (int k = 0; k < ticks && b.Result == null; k++) { b.Step(); all.AddRange(b.DrainEvents()); each?.Invoke(); }
        return all;
    }

    // m7-space-battle T55
    [Theory]
    [InlineData(SpaceBehaviour.Defensive)] [InlineData(SpaceBehaviour.Aggressive)] [InlineData(SpaceBehaviour.Passive)]
    public void ThreeBehaviours(SpaceBehaviour how)
    {
        SB New() => Fight(With(p => p with { DamagePercent = 0, QuietPercent = 100 }), 1, Open, At("Mandate", 0, 0, 90), At("Rake", 0, 2900, 90));
        var b = New();
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive)); b.Submit(SpaceOrder.Behave(0, how));
        var all = Run(b, 1200);
        var m = b.Ships[0];
        Assert.Equal(how != SpaceBehaviour.Passive, all.OfType<TurnFired>().Any(f => f.Ship == 0));
        Assert.Equal(how == SpaceBehaviour.Aggressive, m.CurrentOrder is { Kind: SpaceOrderKind.Attack, Target: 1 });
        Assert.Equal(how == SpaceBehaviour.Aggressive, SpaceMath.Length(m.Motion.Xmm, m.Motion.Ymm) > 100 * M);
        if (how == SpaceBehaviour.Defensive) Assert.True(Off(m.Motion.H, 0) < 2 * Deg, "the bow is on the threat"); // it lay across at the start

        // told to stop, an aggressive ship waits for a new order; a passive one fires at the target it was given, and at no other
        if (how == SpaceBehaviour.Aggressive) { b.Submit(SpaceOrder.Stop(0)); Run(b, 100); Assert.Null(m.CurrentOrder); }
        if (how != SpaceBehaviour.Passive) return;
        b.Submit(SpaceOrder.Attack(0, 1));
        Assert.Contains(Run(b, 600).OfType<TurnFired>(), f => f.Ship == 0 && f.Target == 1);
    }

    // m7-space-battle T56: every way a battle ends
    [Fact]
    public void EveryEnd()
    {
        var b = Fight(Quiet, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 5000, 90));
        Run(b, 10); Assert.Null(b.Result);
        b.Ships[1].HullLost = b.Ships[1].Hull;
        var end = Assert.Single(Run(b, 10).OfType<BattleEnded>());
        Assert.Equal((11, 0, SpaceEndReason.Destroyed), (end.Tick, end.Winner, end.Reason));
        ulong last = b.StateHash(); b.Submit(SpaceOrder.Stop(0)); b.Step(); Assert.Equal(last, b.StateHash()); // it stands still

        b = Fight(Quiet, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 5000, 90));
        foreach (var s in b.Ships) s.HullLost = s.Hull;
        Run(b, 10); Assert.Equal((-1, SpaceEndReason.Destroyed, 1), (b.Result!.Winner, b.Result.Reason, b.Result.Tick));

        b = Fight(With(p => p with { TickCap = 50 }), 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 6000, 90));
        Run(b, 100); Assert.Equal((-1, SpaceEndReason.Cap, 50), (b.Result!.Winner, b.Result.Reason, b.Result.Tick));

        // CIWS against shields: neither can hurt the other. The side that has lost less wins; equal losses are a draw
        b = Fight(SpaceData.Default, 1, Open, At("Writ", 0, 0, 0), At("Wasp", 0, 1500, 180));
        Run(b, 1000); Assert.Equal((-1, SpaceEndReason.Losses, 300), (b.Result!.Winner, b.Result.Reason, b.Result.Tick));
        foreach (var (lost, winner) in new[] { ("Mandate", 1), ("Rake", 0) })
        {
            b = Fight(SpaceData.Default, 1, Open, At("Writ", 0, 0, 0), At("Wasp", 0, 1500, 180), At(lost, 6000, 0, 0));
            b.Ships[2].HullLost = b.Ships[2].Hull;
            Run(b, 1000); Assert.Equal((winner, SpaceEndReason.Losses), (b.Result!.Winner, b.Result.Reason));
        }

        foreach (var o in Whole)
        {
            // when everybody of a side is destroyed only the winner is left; when it ends by losses both sides still have ships
            var left = new[] { 0, 1 }.Where(side => o.B.Ships.Any(s => s.Side == side && !s.Gone));
            Assert.Equal(o.B.Result!.Reason != SpaceEndReason.Destroyed ? new[] { 0, 1 } : o.B.Result.Winner < 0 ? Array.Empty<int>() : new[] { o.B.Result.Winner }, left);
        }
    }

    // m7-space-battle T145: two ships without engines out of each other's reach end the battle after 30 s, the side that lost less wins. Not when one of them can still fly, when they
    // have each other in reach or drift to where they will. A Wasp that can hurt nobody does not hold it up either
    [Theory]
    [InlineData(9000, 0, false, false, true)]
    [InlineData(9000, 30, false, false, true)]    // apart
    [InlineData(9000, -30, false, false, false)]  // towards each other
    [InlineData(3000, 0, false, false, false)]
    [InlineData(9000, 0, true, false, false)]
    [InlineData(9000, 0, false, true, true)]
    public void NobodyCanGetToAnybody(int apart, int speed, bool flies, bool wasp, bool ends)
    {
        var ships = new List<SpaceStart> { At("Mandate", 0, -apart / 2, 0), At("Rake", 0, apart / 2, 0) };
        if (wasp) ships.Add(At("Wasp", 2000, apart / 2, 0));
        var b = Fight(Quiet, 1, Open, ships.ToArray());
        if (!flies) b.SetEngineHits(0, Flight.EnginesOut);
        b.SetEngineHits(1, Flight.EnginesOut);
        b.Ships[1].M = b.Ships[1].M with { VY = speed * 100_000L };
        Run(b, 320);
        Assert.Equal(ends ? (SpaceEndReason.Losses, 300) : null, b.Result is { } r ? (r.Reason, r.Tick) : ((SpaceEndReason, int)?)null);
    }

    // m7-space-battle T3: the same for a whole battle with sight, guns and the script on both sides
    [Fact]
    public void AWholeBattleComesOutTheSame()
    {
        var again = SpaceFights.Battle("three-rocks", 1, With(p => p with { VolleyFire = false })).B; // with the very numbers of the first of them
        Assert.Equal(Whole[0].B.StateHash(), again.StateHash());
        Assert.Equal(Whole[0].B.Result, again.Result);
        Assert.Equal(BattleHash, again.StateHash()); // Linux x64; other processors are compared against this number
    }
    private const ulong BattleHash = 14635010067841673404;

    // m7-space-battle T63: with an enemy in sight a Wasp keeps to its place beside a Rake that flies and turns, without falling below its least speed for it. Eight flights with other starts together:
    // in one of them the Rake may turn right across its escort's way
    [Fact]
    public void AnEscortStaysByItsPlace()
    {
        var off = new List<long>();
        for (int v = 0; v < 8; v++)
        {
            int dx = v % 4 * 300;
            var b = Fight(With(p => p with { Guns = false, Fog = false }), (ulong)v, Open, At("Rake", dx, -5000 + v / 4 * 400, 0), At("Wasp", dx - 1200, -5000, 0), At("Mandate", 0, 7000, 180));
            b.Submit(SpaceOrder.Move(0, (0, 0), (4000 * M, 2000 * M), (4000 * M, -3000 * M), (-3000 * M, -3000 * M)));
            b.Submit(SpaceOrder.Escort(1, 0, -100 * Deg));
            for (int k = 0; k < 2400; k++)
            {
                b.Step();
                Motion f = b.Ships[0].Motion, e = b.Ships[2].Motion;
                int side = SpaceMath.Wrap(SpaceMath.Direction(e.Xmm - f.Xmm, e.Ymm - f.Ymm) - 100L * Deg);
                long far = SpaceData.Default.Params.EscortM * M;
                off.Add(Away(b.Ships[1].Motion, f.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(side)), f.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(side))) / M);
            }
        }
        off.Sort();
        Assert.True(off[off.Count / 2] < 650 && off[off.Count * 9 / 10] < 1500, $"half the time within {off[off.Count / 2]} m of its place, nine tenths within {off[off.Count * 9 / 10]}, at most {off[^1]}");
    }

    // m7-space-battle T170: a Writ told to escort its Mandate stays with it, also through a field of rocks and past the enemy, though it is the slower ship by far (QA-193). Twelve battles in which the
    // Mandate goes to where the enemy began. Before: 31% of the time further than 2.5 km apart, up to four minutes in one go; since then 12%
    [Fact]
    public void AnEscortStaysWithItsShip()
    {
        int apart = 0, all = 0;
        Parallel.ForEach(from place in new[] { "shallows", "belt" } from seed in Enumerable.Range(1, 6) select (place, seed), run =>
        {
            var b = SB.Create(SpaceScene.Of(SpaceGround.Load(Path.Combine(TestData.RepoRoot, "data", "design"), run.place), SpaceFleet.Of("Mandate", "Writ"), SpaceFleet.Of("Rake", "Wasp"), 1, (ulong)run.seed, SpaceData.Default), SpaceData.Default, (ulong)run.seed);
            var foe = new SimpleEnemy(1);
            var to = b.Ships.First(s => s.Side == 1).Motion;
            b.Submit(SpaceOrder.Move(0, (to.Xmm, to.Ymm))); b.Submit(SpaceOrder.Escort(1, 0));
            int off = 0, n = 0;
            while (b.Result == null && b.Tick < 3000 && !b.Ships[0].Gone && !b.Ships[1].Gone)
            {
                b.Step();
                foreach (var o in foe.Think(b.View(1))) b.Submit(o);
                if (b.Tick < 300) continue;
                n++;
                if (Away(b.Ships[0].Motion, b.Ships[1].Motion) > 2500 * M) off++;
            }
            Interlocked.Add(ref apart, off); Interlocked.Add(ref all, n);
        });
        Assert.True(apart * 100 < 20 * all, $"{100 * apart / all}% of {all / 10} s further than 2.5 km from its ship");
    }

    // m7-space-battle T79: a ship with working engines and an order keeps moving; one that is boxed in turns on the spot for a while, but not for good
    [Fact]
    public void NobodyParks()
    {
        int longest = 0, slow = 0, all = 0;
        string who = "";
        foreach (var o in Whole)
            foreach (var s in o.B.Ships)
            {
                var gone = o.All.OfType<ShipDestroyed>().FirstOrDefault(e => e.Ship == s.Id)?.Tick ?? int.MaxValue;
                var hurt = o.All.OfType<SystemHit>().FirstOrDefault(e => e.Ship == s.Id && e.What == SpaceSystem.Engines)?.Tick ?? int.MaxValue;
                for (int t = 100, k = 0; t < o.Moments.Count && t < Math.Min(gone, hurt); t++)
                {
                    k = o.Moments[t].Ordered[s.Id] && o.Moments[t].Where[s.Id].Speed * 10 < s.Class.TopSpeed ? k + 1 : 0; // nobody has told it where to go: it lies still, as it should
                    if (k > longest) (longest, who) = (k, $"{s.Class.Name} {s.Id} of seed {o.B.Seed} at {t}");
                    all++; if (k > 0) slow++;
                }
            }
        Assert.True(longest < 250 && slow * 100 < 6 * all, $"longest {longest / 10} s ({who}), {slow} of {all} ticks");
    }

    // m7-space-battle T76: with no enemy in sight the small ships scout ahead of the friend, spread to both sides; one that is slower than its friend stays ahead as long as it can and then lets it pass
    [Fact]
    public void EscortsScoutAhead()
    {
        var b = Fight(With(p => p with { Guns = false }), 1, Open, At("Rake", 0, -7000, 0), At("Wasp", 0, -5000, 0), At("Wasp", -1300, -5500, 0), At("Wasp", 1300, -5500, 0));
        b.Submit(SpaceOrder.Move(0, (0, 7000 * M)));
        for (int k = 1; k < 4; k++) b.Submit(SpaceOrder.Escort(k, 0));
        Run(b, 700);
        var f = b.Ships[0].Motion;
        Assert.True(f.Speed > 0);
        foreach (var w in b.Ships.Skip(1))
        {
            Assert.InRange(Away(w.Motion, f), 1500 * M, 2500 * M);
            Assert.InRange(Off(SpaceMath.Direction(w.Motion.Xmm - f.Xmm, w.Motion.Ymm - f.Ymm), 0), 0, 60 * Deg);
        }

        // a Writ is slower than its Mandate: over five kilometres it stays ahead,
        b = Fight(With(p => p with { Guns = false }), 1, Open, At("Mandate", 0, -7000, 0), At("Writ", 0, -5000, 0));
        Assert.True(b.Ships[1].Class.TopSpeed < b.Ships[0].Class.TopSpeed);
        b.Submit(SpaceOrder.Escort(1, 0)); b.Submit(SpaceOrder.Move(0, (0, -2000 * M)));
        for (Run(b, 100); b.Ships[0].CurrentPlan != null; b.Step())
        {
            Assert.True(Away(b.Ships[1].Motion, b.Ships[0].Motion) >= Room(b.Ships[0], b.Ships[1]));
            Assert.InRange(b.Ships[1].Motion.Ymm - b.Ships[0].Motion.Ymm, 600 * M, 2500 * M);
        }
        Assert.InRange(b.Tick, 500, 800);
        // over fourteen it lets the Mandate pass at its side, clear of it, and the Mandate loses no time
        b = Fight(With(p => p with { Guns = false }), 1, Open, At("Mandate", 0, -7000, 0), At("Writ", 0, -5000, 0));
        var o = SpaceOrder.Move(0, (0, 7000 * M));
        var shown = b.Preview(o)!;
        b.Submit(SpaceOrder.Escort(1, 0)); b.Submit(o with { Shown = shown });
        for (Run(b, 100); b.Ships[0].CurrentPlan != null; b.Step()) Assert.True(Away(b.Ships[1].Motion, b.Ships[0].Motion) >= Room(b.Ships[0], b.Ships[1]));
        Assert.InRange(b.Tick, shown.Plan!.Arrive - 100, shown.Plan!.Arrive + 50);
        Assert.True(b.Ships[1].Motion.Ymm < b.Ships[0].Motion.Ymm);
    }

    // m7-space-battle T69 (the Admiral on Ponytail's point 1): without engines a ship keeps its target, and takes a new one; it cannot be sent anywhere
    [Fact]
    public void ACrippledShipStillBites()
    {
        var b = Fight(Harmless, 1, Open, At("Mandate", 0, -3500, 0), At("Rake", 0, 0, 90), At("Wasp", 2000, -500, 0));
        b.Submit(SpaceOrder.Attack(0, 1));
        Run(b, 100);
        Assert.True(b.Ships[0].Motion.Speed > 0);
        b.SetEngineHits(0, 4);
        var all = Run(b, 200);
        var way = b.Ships[0].Motion;
        Assert.Equal((SpaceOrderKind.Attack, 1), (b.Ships[0].CurrentOrder!.Kind, b.Ships[0].CurrentOrder!.Target));
        Assert.Null(b.Ships[0].CurrentPlan);
        Assert.True(way.Speed > 0, "it drifts on");
        Assert.True(Off(way.H, SpaceMath.Direction(b.Ships[1].Motion.Xmm - way.Xmm, b.Ships[1].Motion.Ymm - way.Ymm)) < 3 * Deg, "its bow stays on the target");
        Assert.All(all.OfType<TurnFired>().Where(f => f.Ship == 0 && f.Arc == GunArc.Bow), f => Assert.Equal(1, f.Target));
        Assert.Contains(all.OfType<TurnFired>(), f => f.Ship == 0 && f.Target == 1);

        b.Submit(SpaceOrder.Attack(0, 2)); b.Submit(SpaceOrder.Move(0, (0, 0))); b.Submit(SpaceOrder.Back(0, 0, -5000 * M)); b.Submit(SpaceOrder.Escort(0, 0));
        all = Run(b, 10);
        Assert.Equal(new[] { "engines", "engines", "engines" }, all.OfType<OrderRefused>().Select(r => r.Why));
        Assert.Equal(2, b.Ships[0].CurrentOrder!.Target);

        b.Ships[0].Systems[(int)SpaceSystem.Weapons] = 4;
        b.Submit(SpaceOrder.Attack(0, 1));
        Assert.Equal("guns", Assert.Single(Run(b, 1).OfType<OrderRefused>()).Why);
    }

    // m7-space-battle T70: the script's small ships wait out of the enemy's bow, join in when a shield is down, and stay on it until half of it is back
    [Fact]
    public void TheWaspsWaitForAShieldToBreak()
    {
        foreach (var o in Whole.Where(o => o.B.Scene.Name != "two-rakes"))
        {
            var orders = o.All.OfType<OrderTaken>().Where(t => o.B.Ships[t.Order.Ship].Class.Name == "Wasp").ToList();
            Assert.Equal(SpaceOrderKind.Escort, orders[0].Order.Kind);
            Assert.NotEqual(0, orders[0].Order.Bearing);
            foreach (var t in orders.Where(t => t.Order.Kind == SpaceOrderKind.Attack))
            {
                var before = o.Moments[t.Tick - 1];
                bool alone = !o.B.Ships.Any(s => s.Class.Name == "Rake" && !before.Gone[s.Id]);
                Assert.True(alone || before.Shield[t.Order.Target] == 0, $"tick {t.Tick}");
            }
        }
        Assert.Contains(Whole, o => o.All.OfType<OrderTaken>().Any(t => t.Order.Kind == SpaceOrderKind.Attack && o.B.Ships[t.Order.Ship].Class.Name == "Wasp"));
        // several of them take different places
        var five = Whole.Single(o => o.B.Scene.Name == "five-wasps");
        var first = five.All.OfType<OrderTaken>().Where(t => t.Order.Kind == SpaceOrderKind.Escort && five.B.Ships[t.Order.Ship].Class.Name == "Wasp").GroupBy(t => t.Order.Ship).Select(g => g.First().Order.Bearing).ToList();
        Assert.Equal(5, first.Distinct().Count());
    }
}
