using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Several ships are sent at one enemy with one click: the small ones cover the biggest of them until the shield is down. rule: m7-space-battle §19.6 (order 121)</summary>
public class SpaceCoveringTests
{
    private static SB Siege(ulong seed = 1) => SB.Create(Open with { Ships = [At("Mandate", 0, -3000, 0), At("Decree II", 2500, -3000, 0), At("Writ", -1500, -4000, 0), At("Writ", 1200, -4500, 0), At("Barricade", 0, 5000, 180), At("Wasp", 3500, 5000, 180)] }, Clear, seed, false, true);

    private static void Go(SB b, int ticks, bool shield)
    {
        for (int k = 0; k < ticks && b.Result == null; k++)
        {
            b.Step();
            for (int i = 0; i < b.Ships.Count; i++) if (!b.Ships[i].Gone) { b.Ships[i].Hull = b.Ships[i].Class.HullMilli; if (i != 4) b.Ships[i].Shield = b.Ships[i].Class.ShieldMilli; }
            b.Ships[4].Shield = shield ? b.Ships[4].Class.ShieldMilli : 0; b.Ships[4].LastHit = b.Tick;
        }
    }

    private static long Apart(SpaceShip a, SpaceShip c) => SpaceMath.Length(a.Motion.Xmm - c.Motion.Xmm, a.Motion.Ymm - c.Motion.Ymm);

    // m7-space-battle T493: a Mandate, a Decree II and two Writs are sent at a Barricade with one click. The Writs stay with the Mandate, one on each side, as long as the shield holds; they go in when it is
    // down and come back when it is up again. An order that somebody else gives ends it
    [Fact]
    public void TheSmallOnesCoverTheBiggest()
    {
        var b = Siege(); b.Step();
        var orders = SB.AttackTogether(b.View(0), [0, 1, 2, 3], 4);
        Assert.Equal([SpaceOrder.Attack(0, 4), SpaceOrder.Attack(1, 4)], orders.Take(2));
        Assert.All(orders.Skip(2), o => Assert.True(o is { Kind: SpaceOrderKind.Escort, Target: 0, Until: 4 }, $"{o}"));
        Assert.NotEqual(orders[2].Bearing, orders[3].Bearing);
        foreach (var o in orders) b.Submit(o);
        Go(b, 900, true); // on the way a Writ falls behind, it is slower than a Mandate; once the Mandate has slowed down to fight they are beside it
        Assert.All(new[] { 2, 3 }, i => Assert.InRange(Apart(b.Ships[i], b.Ships[0]), 1, 2500 * M));
        Assert.All(new[] { 2, 3 }, i => Assert.Equal(4, b.View(0).Ship(i)!.Order!.Until));

        Go(b, 20, false);
        Assert.All(new[] { 2, 3 }, i => Assert.True(b.View(0).Ship(i)!.Order is { Kind: SpaceOrderKind.Attack, Target: 4, Covers: true }));
        long was = Apart(b.Ships[2], b.Ships[4]);
        Go(b, 200, false);
        Assert.True(Apart(b.Ships[2], b.Ships[4]) < was - 500 * M || was < 2500 * M);

        Go(b, 20, true);
        Assert.All(new[] { 2, 3 }, i => Assert.True(b.View(0).Ship(i)!.Order is { Kind: SpaceOrderKind.Escort, Target: 0, Until: 4 }));
        b.Submit(SpaceOrder.Attack(2, 5));
        Go(b, 20, false);
        Assert.True(b.View(0).Ship(2)!.Order is { Kind: SpaceOrderKind.Attack, Target: 5, Covers: false });
        Assert.True(b.View(0).Ship(3)!.Order is { Kind: SpaceOrderKind.Attack, Target: 4 });
    }

    // m7-space-battle T683: the same from 30 starts that differ by up to 300 m and 10 degrees. When the shield is down both Writs go in at once, past the big friends in front of them: 20 s later each is at least 500 m
    // nearer, or within 2 km. (One in five flew off to the side in a loop before, because it took the friend ahead of it for a wall that stops where it is)
    [Fact]
    public void TheyGoInPastTheirFriends()
    {
        var scene = Siege().Scene;
        var late = new List<string>();
        for (int k = 1; k <= 30; k++)
        {
            var rng = new GameRng((ulong)k);
            var ships = scene.Ships.Select(s => s with { X = s.X + rng.NextInt(-300, 301) * M, Y = s.Y + rng.NextInt(-300, 301) * M, Heading = SpaceMath.Wrap(s.Heading + rng.NextInt(-10, 11) * (long)Deg) });
            var b = SB.Create(scene with { Ships = [.. ships] }, Clear, 1, false, true);
            b.Step();
            foreach (var o in SB.AttackTogether(b.View(0), [0, 1, 2, 3], 4)) b.Submit(o);
            Go(b, 900, true); Go(b, 20, false);
            var was = new[] { 2, 3 }.Select(i => Apart(b.Ships[i], b.Ships[4])).ToArray();
            Go(b, 200, false);
            for (int i = 0; i < 2; i++) if (Apart(b.Ships[2 + i], b.Ships[4]) is var now && now > was[i] - 500 * M && now > 2000 * M) late.Add($"start {k} Writ {2 + i}: {was[i] / M} to {now / M} m");
        }
        Assert.True(late.Count <= 1, string.Join("; ", late));
    }

    // m7-space-battle T494: whom they cover is gone: they cover the next biggest one that attacks; with none left they attack for themselves. Their target is gone: the order is over
    [Fact]
    public void TheCoveredOneIsLost()
    {
        var b = Siege(2); b.Step();
        foreach (var o in SB.AttackTogether(b.View(0), [0, 1, 2, 3], 4)) b.Submit(o);
        Go(b, 100, true);
        Kill(b, 0); Go(b, 20, true);
        Assert.All(new[] { 2, 3 }, i => Assert.True(b.View(0).Ship(i)!.Order is { Kind: SpaceOrderKind.Escort, Target: 1, Until: 4 }, $"{b.View(0).Ship(i)!.Order}"));
        Kill(b, 1); Go(b, 20, true);
        Assert.All(new[] { 2, 3 }, i => Assert.True(b.View(0).Ship(i)!.Order is { Kind: SpaceOrderKind.Attack, Target: 4 }, $"{b.View(0).Ship(i)!.Order}"));

        b = Siege(3); b.Step();
        foreach (var o in SB.AttackTogether(b.View(0), [0, 1, 2, 3], 4)) b.Submit(o);
        Go(b, 100, true); b.DrainEvents();
        Kill(b, 4); b.Step();
        Assert.Equal([0, 1, 2, 3], b.DrainEvents().OfType<OrderEnded>().Where(e => e.Why == "gone").Select(e => e.Order.Ship).Order());

        static void Kill(SB b, int ship) { b.Ships[ship].Shield = 0; b.Ships[ship].Hull = 0; b.Step(); Assert.True(b.Ships[ship].Gone, $"{ship} lives"); }
    }

    // m7-space-battle T495: nobody big among them, or a target without armour or without a shield: each attacks for itself. What cannot be covered, or whom, is refused; the record keeps the order
    [Fact]
    public void WhenNobodyCovers()
    {
        var b = Siege(4); b.Step();
        Assert.All(SB.AttackTogether(b.View(0), [2, 3], 4), o => Assert.Equal(SpaceOrderKind.Attack, o.Kind));
        Assert.All(SB.AttackTogether(b.View(0), [0, 2, 3], 5), o => Assert.Equal(SpaceOrderKind.Attack, o.Kind));
        b.Ships[4].Shield = 0;
        Assert.All(SB.AttackTogether(b.View(0), [0, 2, 3], 4), o => Assert.Equal(SpaceOrderKind.Attack, o.Kind));
        b.Ships[4].Shield = b.Ships[4].Class.ShieldMilli; b.DrainEvents();
        b.Submit(SpaceOrder.Cover(2, 0, 1)); b.Submit(SpaceOrder.Cover(3, 0, 99)); b.Step();
        Assert.Equal(["friend", "friend"], b.DrainEvents().OfType<OrderRefused>().Select(e => e.Why));
        b.Submit(SpaceOrder.Cover(2, 0, 4, 90 * Deg)); b.Submit(SpaceOrder.Attack(3, 4) with { Covers = true });
        Go(b, 50, true);
        var lines = b.Record.Lines().ToList();
        Assert.Contains(lines, l => l.Contains("+until4", StringComparison.Ordinal)); Assert.Contains(lines, l => l.Contains("+covers", StringComparison.Ordinal));
        Assert.Equal(lines, SpaceRecord.Of(lines).Lines());
    }
}
