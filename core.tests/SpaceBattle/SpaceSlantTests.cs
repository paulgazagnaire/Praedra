using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Shells that fly straight miss whoever flies across their line: no small ship flies straight into the guns, or slowly in front of them. rule: m7-space-battle §10.10, §19.6, §35 (order 165)</summary>
public class SpaceSlantTests(ITestOutputHelper output)
{
    private static SpaceData Slanting(int degrees) => With(p => p with { Fog = false, DamagePercent = 0, SlantDegrees = degrees });

    /// <summary>So many degrees lie between where this ship flies and the straight line to that one; plus = to the right.</summary>
    private static int Beside(SpaceShip s, SpaceShip to) => SpaceMath.Delta(SpaceMath.Direction(to.M.Xmm - s.M.Xmm, to.M.Ymm - s.M.Ymm), SpaceMath.Direction(s.M.VX, s.M.VY)) / (int)Deg;

    // m7-space-battle T610: a Wasp sent to the stern of a Mandate comes in beside the line of fire, half of the way by 15 degrees or more, and changes the side when it comes from straight astern; with 0 it flies straight in. It is there at most a sixth later
    [Theory]
    [InlineData(0, 2)] [InlineData(300, 1)]
    public void ItComesInAtASlant(long xM, int sides)
    {
        (int Beside, int Sides, int There) Flies(int degrees)
        {
            var b = Fight(Slanting(degrees), 1, Open, At("Mandate", 0, 0, 0), At("Wasp", xM, -6500, 0));
            b.Submit(SpaceOrder.Attack(1, 0));
            var (w, m) = (b.Ships[1], b.Ships[0]);
            var beside = new List<int>();
            while (Away(w.M, m.M) > 2500 * M)
            {
                b.Step();
                Assert.True(b.Tick < 900, "it does not get there");
                if (Away(w.M, m.M) < m.Class.LongReachMm && w.M.Speed * 2 > w.Class.TopSpeed) beside.Add(Beside(w, m));
            }
            beside.Sort((x, y) => Math.Abs(x).CompareTo(Math.Abs(y)));
            return (Math.Abs(beside[beside.Count / 2]), beside.Where(d => Math.Abs(d) > 15).Select(Math.Sign).Distinct().Count(), b.Tick);
        }
        var (slant, straight) = (Flies(30), Flies(0));
        output.WriteLine($"slant {slant}, straight {straight}");
        Assert.InRange(slant.Beside, 15, 40);
        Assert.InRange(straight.Beside, 0, 5);
        Assert.Equal(sides, slant.Sides);
        Assert.True(slant.There * 6 <= straight.There * 7);
    }

    // m7-space-battle T611: five Wasps behind a Mandate that turns after one of them: in reach of its guns they are slower than a quarter of their top speed for less than a seventh of the time (a fifth when they circled in step)
    [Fact]
    public void NobodyIsSlowInFrontOfTheGuns()
    {
        int all = 0, slow = 0;
        for (int i = 0; i < 6; i++)
        {
            var b = Fight(Slanting(30), 1, Open, new[] { At("Mandate", 0, 0, 60 * i) }.Concat(Enumerable.Range(0, 5).Select(k => At("Wasp", -2400 + 1200 * k, -5500, 0))).ToArray());
            for (int k = 1; k <= 5; k++) b.Submit(SpaceOrder.Attack(k, 0));
            b.Submit(SpaceOrder.Attack(0, 1 + i % 5));
            while (b.Tick < 2400)
            {
                b.Step();
                if (b.Tick < 400) continue; // on their way there
                foreach (var w in b.Ships.Skip(1).Where(w => Away(w.M, b.Ships[0].M) < b.Ships[0].Class.LongReachMm)) { all++; if (w.M.Speed * 4 < w.Class.TopSpeed) slow++; }
            }
        }
        output.WriteLine($"slow for {slow * 1000L / all / 10.0} of 100 of the time in reach");
        Assert.True(slow * 7 < all, $"slow for {slow * 100 / all} of 100 of the time in reach");
    }

    // m7-space-battle T612: one click on the mark of a big enemy for a Mandate and two Writs: the Mandate hunts it at the pace of the slowest, the Writs cover the Mandate, each at a place of its own, and go in when the shield is down
    [Fact]
    public void OnAHuntTheSmallOnesCoverTheBiggest()
    {
        var calm = With(p => p with { DamagePercent = 1, RevealTicks = 0 }); // hardly anybody is hurt, and a shot shows nobody
        var b = Fight(calm, 1, Open, At("Mandate", 0, -6500, 0), At("Writ", 1200, -6500, 0), At("Writ", -1200, -6500, 0), At("Rake", 0, 5500, 90));
        b.Step();
        Assert.Equal(0, b.Ships[3].SeenBy & 1);
        var orders = SB.HuntTogether(b.View(0), new[] { 0, 1, 2 }, 3, _ => AttackManner.Close);
        Assert.All(orders, o => Assert.Null(b.WhyNot(o)));
        Assert.Equal((SpaceOrderKind.Attack, 3, true, (int)(b.Ships[1].Class.TopSpeed / 1000)), (orders[0].Kind, orders[0].Target, orders[0].Hunts, orders[0].Pace));
        Assert.All(orders.Skip(1), o => Assert.Equal((SpaceOrderKind.Escort, 0, 3), (o.Kind, o.Target, o.Until)));
        Assert.NotEqual(orders[1].Bearing, orders[2].Bearing);
        Assert.Equal(SpaceOrderKind.Attack, Assert.Single(SB.HuntTogether(b.View(0), new[] { 1 }, 3, _ => AttackManner.Close)).Kind); // without a big one it hunts by itself
        foreach (var o in orders) b.Submit(o);
        while ((b.Ships[3].SeenBy & 1) == 0) { b.Step(); Assert.True(b.Tick < 3000, "never found"); }
        for (int k = 0; k < 50; k++) b.Step();
        Assert.All(b.Ships.Skip(1).Take(2), s => Assert.Equal((SpaceOrderKind.Escort, 0), (s.CurrentOrder!.Kind, s.CurrentOrder.Target)));
        b.Ships[3].Shield = 0; b.Ships[3].LastHit = b.Tick;
        b.Step();
        Assert.All(b.Ships.Skip(1).Take(2), s => Assert.Equal((SpaceOrderKind.Attack, 3), (s.CurrentOrder!.Kind, s.CurrentOrder.Target)));
    }

    // m7-space-battle T613: nobody is at the mark: the hunt is over for the big one, and the small one stays with it, waiting for nobody any more. Another enemy that comes later is none of its business
    [Fact]
    public void WhereNobodyIsTheyStayWithTheBigOne()
    {
        var calm = With(p => p with { DamagePercent = 1, RevealTicks = 0 });
        var b = Fight(calm, 1, Open, At("Mandate", 0, -6500, 0), At("Writ", 1200, -6500, 0), At("Rake", 0, 1000, 90));
        b.Step();
        Put(b.Ships[2], 6500, 6500); // far off, out of everybody's sight
        for (int k = 0; k < 3; k++) b.Step();
        foreach (var o in SB.HuntTogether(b.View(0), new[] { 0, 1 }, 2, _ => AttackManner.Close)) b.Submit(o);
        b.Step();
        Assert.Equal(2, b.Ships[1].CurrentOrder!.Until);
        b.DrainEvents();
        OrderEnded? over = null;
        while (over == null && b.Tick < 3000) { b.Step(); over = b.DrainEvents().OfType<OrderEnded>().SingleOrDefault(); }
        Assert.Equal((0, "lost"), (over!.Order.Ship, over.Why));
        b.Step(); b.Step();
        Assert.Equal((SpaceOrderKind.Escort, 0, -1), (b.Ships[1].CurrentOrder!.Kind, b.Ships[1].CurrentOrder!.Target, b.Ships[1].CurrentOrder!.Until));
    }

    // m7-space-battle T637 (§35.5): nobody is at the mark, and the Mandate takes a Grudge that is in sight. Then the Rake it was sent at shows itself: within a second the Mandate goes at that one, as long as
    // a ship looks for a lost target (30 s). Later it stays with the Grudge: it is in another fight by then
    [Theory]
    [InlineData(20, 2)]
    [InlineData(280, 2)]
    [InlineData(400, 3)]
    public void TheHuntedOneComesFirst(int later, int target)
    {
        var calm = With(p => p with { DamagePercent = 1, RevealTicks = 0 });
        var b = Fight(calm, 1, Open, At("Mandate", 0, -6500, 0), At("Writ", 1200, -6500, 0), At("Rake", 0, 1000, 90), At("Grudge", -4500, 5500, 90));
        b.Step();
        Put(b.Ships[2], 6500, 6500); // far off, out of everybody's sight
        for (int k = 0; k < 3; k++) b.Step();
        b.Submit(SB.HuntTogether(b.View(0), new[] { 0 }, 2, _ => AttackManner.Close).Single());
        for (bool over = false; !over && b.Tick < 3000;) { b.Step(); over = b.DrainEvents().OfType<OrderEnded>().Any(); }
        var (x, y) = (b.Ships[0].M.Xmm / M, b.Ships[0].M.Ymm / M);
        for (int k = 0; k < later; k++) { Put(b.Ships[3], x - 3000, y + 1000); b.Step(); }
        Assert.Equal((SpaceOrderKind.Attack, 3), (b.Ships[0].CurrentOrder!.Kind, b.Ships[0].CurrentOrder!.Target));
        for (int k = 0; k < 15; k++) { Put(b.Ships[2], x + 2000, y + 1000); Put(b.Ships[3], x - 3000, y + 1000); b.Step(); }
        Assert.Equal((SpaceOrderKind.Attack, target), (b.Ships[0].CurrentOrder!.Kind, b.Ships[0].CurrentOrder!.Target));
    }

    // m7-space-battle T614: an ordered way stays as ordered: a move past the guns, a turn and backing up are the same to the millimetre with the slant and without
    [Fact]
    public void AnOrderedWayStaysAsOrdered()
    {
        var (b, c) = (Fly(Slanting(30)), Fly(Slanting(0)));
        for (int k = 0; k < 900; k++) { b.Step(); c.Step(); Assert.Equal(c.Ships.Skip(1).Select(s => s.M), b.Ships.Skip(1).Select(s => s.M)); }

        static SB Fly(SpaceData data)
        {
            var b = Fight(data, 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 0, -5500, 0), At("Wasp", 3000, -3000, 0), At("Wasp", -3000, -3000, 180));
            foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
            b.Submit(SpaceOrder.Move(1, (0, -2500 * M), (2500 * M, 3000 * M)));
            b.Submit(SpaceOrder.Move(2, (1500 * M, 0)));
            b.Submit(SpaceOrder.Back(3, -3000 * M, -1500 * M));
            return b;
        }
    }
}
