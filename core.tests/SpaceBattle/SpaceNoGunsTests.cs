using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A ship without a gun never attacks: one tap for everybody does not send the Bond that he has to bring home at the enemy. rule: m7-space-battle §19.6 (order 230)</summary>
public class SpaceNoGunsTests
{
    // 0 Mandate, 1 Writ, 2 Bond (no gun), 3 Bond II (CIWS), 4 Barricade
    private static SB Convoy(SpaceTask? task = null) { var b = SB.Create(Open with { Task = task, Ships = [At("Mandate", 0, -3000, 0), At("Writ", -1500, -4000, 0), At("Bond", 1500, -4500, 0), At("Bond II", 0, -5500, 0), At("Barricade", 0, 5000, 180)] }, Clear, 1, false, true); b.Step(); return b; }

    private static List<SpaceEvent> Go(SB b, int ticks, bool shield)
    {
        var all = new List<SpaceEvent>();
        for (int k = 0; k < ticks && b.Result == null; k++)
        {
            b.Step(); all.AddRange(b.DrainEvents());
            foreach (var s in b.Ships.Where(s => !s.Gone)) { s.Hull = s.Class.HullMilli; if (s.Id != 4) s.Shield = s.Class.ShieldMilli; }
            b.Ships[4].Shield = shield ? b.Ships[4].Class.ShieldMilli : 0; b.Ships[4].LastHit = b.Tick;
        }
        return all;
    }

    private static SpaceTask? Home(string cls) => cls == "Bond II" ? new(SpaceTaskKind.Escort, 0, [1], 2700) : null; // it has guns: only a task keeps it out

    private static bool Attacks(SB b, SpaceEvent e) => e is OrderTaken { Order.Kind: SpaceOrderKind.Attack } t && t.Order.Ship < b.Ships.Count && !b.Ships[t.Order.Ship].Armed;

    // m7-space-battle T799: everybody is chosen and one enemy is tapped, with its shield up or down, seen or at its mark: the Bond flies along behind the biggest ship, on the side away from the enemy, and the Writ that covers the same
    // big ship has another place. When the shield falls the Writ goes in and the Bond does not
    [Fact]
    public void OneTapForEverybodyLeavesTheBondBehindABigShip()
    {
        var b = Convoy(); Go(b, 5, true);
        var orders = SB.AttackTogether(b.View(0), [0, 1, 2, 3], 4);
        Assert.Equal([0, 1, 2, 3], orders.Select(o => o.Ship).Order());
        Assert.True(orders.Single(o => o.Ship == 2) is { Kind: SpaceOrderKind.Escort, Target: 0, Until: -1, Bearing: SpaceMath.HalfTurn });
        Assert.All(orders.Where(o => o.Ship is 1 or 3), o => Assert.True(o is { Kind: SpaceOrderKind.Escort, Target: 0, Until: 4 }, $"{o}"));
        Assert.Equal(3, orders.Where(o => o.Kind == SpaceOrderKind.Escort).Select(o => o.Bearing).Distinct().Count());
        foreach (var o in orders) b.Submit(o);
        var all = Go(b, 1500, true); // it is slower than a Mandate: beside it only when that one has slowed down to fight
        (long X, long Y) Off(int i, int j) => (b.Ships[i].Motion.Xmm - b.Ships[j].Motion.Xmm, b.Ships[i].Motion.Ymm - b.Ships[j].Motion.Ymm); var (at, foe) = (Off(2, 0), Off(4, 0));
        Assert.InRange(SpaceMath.Length(at.X, at.Y), 1, 2500 * M); Assert.True((double)at.X * foe.X + (double)at.Y * foe.Y < 0, "the Mandate is between it and the enemy");
        all.AddRange(Go(b, 300, false));
        Assert.DoesNotContain(all, e => e is OrderRefused || Attacks(b, e));
        Assert.Contains(all, e => e is OrderTaken { Order: { Ship: 3, Kind: SpaceOrderKind.Attack, Target: 4 } });

        orders = SB.AttackTogether(b.View(0), [0, 1, 2, 3], 4); // the shield is down, and the Bond is where it should be: no new order for it
        Assert.Equal([0, 1, 3], orders.Select(o => o.Ship).Order()); Assert.All(orders, o => Assert.Equal(SpaceOrderKind.Attack, o.Kind));
        b.Submit(SpaceOrder.Stop(2)); Go(b, 2, false);
        var lost = b.View(0) with { Ships = b.View(0).Ships.RemoveAll(s => s.Id == 4), Marks = [new(4, b.Ships[4].Class, b.Ships[4].M, b.Tick)] };
        Assert.True(SB.HuntTogether(lost, [0, 1, 2, 3], 4, _ => AttackManner.Close).Single(o => o.Ship == 2) is { Kind: SpaceOrderKind.Escort, Target: 0, Until: -1 });
    }

    // m7-space-battle T824: a Bond on its way home flies on, and one that he put beside a friend stays there. Without a big friend that can shoot it keeps the order it has
    [Theory]
    [InlineData("home")]
    [InlineData("beside")]
    [InlineData("alone")]
    public void WhatItKeeps(string what)
    {
        var b = Convoy(); if (what == "alone") b.Ships[0].Systems[(int)SpaceSystem.Weapons] = 9;
        b.Submit(what switch { "home" => SpaceOrder.Retreat(2), "beside" => SpaceOrder.Escort(2, 1), _ => SpaceOrder.Move(2, (4000 * M, -4500 * M)) }); Go(b, 5, true);
        var had = b.View(0).Ship(2)!.Order;
        var orders = SB.AttackTogether(b.View(0), [0, 1, 2, 3], 4);
        Assert.Equal(what == "alone" ? [1, 3] : [0, 1, 3], orders.Select(o => o.Ship).Order());
        foreach (var o in orders) b.Submit(o); Go(b, 50, true);
        Assert.Equal(had!.Kind, b.View(0).Ship(2)!.Order!.Kind); Assert.Equal(had.Target, b.View(0).Ship(2)!.Order!.Target);
    }

    // m7-space-battle T821: only ships without a gun are chosen: the order is given and refused, so that somebody says why. A Mandate whose guns are all shot out counts as one of them
    [Fact]
    public void AloneItIsToldWhy()
    {
        var b = Convoy(); Go(b, 5, true);
        Assert.True(Assert.Single(SB.AttackTogether(b.View(0), [2], 4)) is { Ship: 2, Kind: SpaceOrderKind.Attack, Target: 4 });
        b.Ships[0].Systems[(int)SpaceSystem.Weapons] = 9;
        var orders = SB.AttackTogether(b.View(0), [0, 2], 4);
        Assert.Equal([(0, SpaceOrderKind.Attack), (2, SpaceOrderKind.Attack)], orders.Select(o => (o.Ship, o.Kind)));
        foreach (var o in orders) b.Submit(o);
        Assert.Equal(["guns", "guns"], Go(b, 2, true).OfType<OrderRefused>().Select(r => r.Why));
        Assert.Equal([1], SB.AttackTogether(b.View(0), [0, 1, 2], 4).Select(o => o.Ship)); // nobody big is left to stay behind
    }

    // m7-space-battle T822: the last gun is shot out while it covers, after it has gone in, or in an attack of its own with the shield down: it stays with its big friend or goes back to one, and never goes on at the enemy. A Mandate without a
    // friend that can shoot ends its attack
    [Theory]
    [InlineData(1, "covers")]
    [InlineData(1, "inside")]
    [InlineData(1, "attacks")]
    [InlineData(0, "attacks")]
    public void WithoutItsGunsItGoesInAtNobody(int who, string when)
    {
        var b = Convoy(); Go(b, 5, true);
        foreach (var o in when == "attacks" ? [SpaceOrder.Attack(who, 4)] : SB.AttackTogether(b.View(0), [0, 1], 4)) b.Submit(o);
        Go(b, 100, when != "attacks"); if (when == "inside") Go(b, 20, false);
        Assert.Equal(when == "covers" ? SpaceOrderKind.Escort : SpaceOrderKind.Attack, b.View(0).Ship(who)!.Order!.Kind);
        b.Ships[who].Systems[(int)SpaceSystem.Weapons] = 9;
        var all = Go(b, 200, false);
        Assert.DoesNotContain(all, e => Attacks(b, e)); var now = b.View(0).Ship(who)!.Order;
        if (who == 0) { Assert.Null(now); Assert.Contains(all, e => e is OrderEnded { Why: "guns", Order.Ship: 0 }); }
        else Assert.True(now is { Kind: SpaceOrderKind.Escort, Target: 0, Until: -1 }, $"{now}");
    }

    // m7-space-battle T823: no head of the computer sends a ship without a gun at anybody, on either side and in any grade: his Barges and Bonds do not attack either
    [Theory]
    [InlineData(AdmiralGrade.Easy)]
    [InlineData(AdmiralGrade.Normal)]
    [InlineData(AdmiralGrade.Hard)]
    public void NoHeadOfTheComputerDoesIt(AdmiralGrade grade)
    {
        var bad = new List<string>(); var seen = new HashSet<string>();
        for (ulong n = 1; n <= 2; n++)
        {
            var scene = SpaceScene.Of(SpaceGround.Load(Path.Combine(TestData.RepoRoot, "data", "design"), n % 2 == 0 ? "belt" : "shallows"), SpaceFleet.Parse("Mandate+Warrant+Writ+Bond*2"), SpaceFleet.Parse("Rake*2+Dodger*2+Barge*2"), (int)(n % 2), n, SpaceData.Default);
            var b = SB.Create(scene, SpaceData.Default, n, false, true); var heads = new ISpaceCommander[] { new ComputerAdmiral(0, grade, n), new ComputerAdmiral(1, grade, n) }; foreach (var s in b.Ships.Where(s => !s.Armed)) seen.Add(s.Class.Name);
            while (b.Result == null && b.Tick < 2000)
            {
                for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
                b.Step();
                foreach (var e in b.DrainEvents()) if (Attacks(b, e) || e is OrderRefused { Why: "guns" }) bad.Add($"start {n}, {b.Tick / 10} s: {e}");
            }
        }
        Assert.Equal(["Barge", "Bond"], seen.Order(StringComparer.Ordinal)); Assert.True(bad.Count == 0, $"{bad.Count}: " + string.Join("; ", bad.Take(5)));
    }

    // m7-space-battle T825: two Bonds, a Warrant close by, a Statute farther off, a Mandate that is on its way home: both go with the Statute, the biggest one that stays, each at a place of its own. One with dead engines is told nothing
    [Fact]
    public void WithTheBiggestShipThatStays()
    {
        var b = SB.Create(Open with { Ships = [At("Statute", -4500, -2000, 0), At("Bond", 0, -5000, 0), At("Bond", 1200, -5000, 0), At("Mandate", 0, -3300, 0), At("Warrant", 3600, -5000, 0), At("Barricade", 0, 6000, 180)] }, Clear, 1, false, true);
        b.Submit(SpaceOrder.Retreat(3)); b.Step();
        var orders = SB.AttackTogether(b.View(0), [0, 1, 2, 4], 5).Where(o => o.Ship is 1 or 2).ToList();
        Assert.Equal(2, orders.Count); Assert.All(orders, o => Assert.True(o is { Kind: SpaceOrderKind.Escort, Target: 0, Until: -1 }, $"{o}")); Assert.NotEqual(orders[0].Bearing, orders[1].Bearing);
        b.Ships[1].Systems[(int)SpaceSystem.Engines] = 9; b.Step();
        Assert.Equal([0, 2, 4], SB.AttackTogether(b.View(0), [0, 1, 2, 4], 5).Select(o => o.Ship).Order());
    }

    // m7-space-battle T826: with nobody in sight an escort scouts ahead of its friend, and when a small enemy goes for the stern the first escort guards that. A Bond does neither: the place that it flies to is always on the side of the bow's
    // back, for 150 s of flight; and with a Wasp behind the Mandate it is before the bow, away from the Wasp, while the Writ guards the stern, though the Bond comes before it.
    // T828: neither does the Bond II, which has guns, in a battle in which it has to come home
    [Theory]
    [InlineData("Bond")]
    [InlineData("Bond II")]
    public void ItDoesNotScout(string cls)
    {
        var b = SB.Create(Open with { Task = Home(cls), Ships = [At("Mandate", 0, -5000, 0), At(cls, 1500, -6500, 0), At("Writ", -1500, -6500, 0), At("Barricade", 0, 6900, 180)] }, With(p => p with { DamagePercent = 0 }), 1, false, true);
        b.Submit(SpaceOrder.Escort(1, 0, SpaceMath.HalfTurn)); b.Submit(SpaceOrder.Escort(2, 0)); b.Submit(SpaceOrder.Move(0, (0, -1500 * M))); long bond = long.MinValue, writ = long.MinValue;
        for (int k = 0; k < 1500; k++)
        {
            b.Step(); Put(b.Ships[3], 0, 6900); Assert.Null(b.View(0).Ship(3)); long y = b.Ships[0].M.Ymm;
            if (b.EscortPlace(1) is var (_, at)) bond = Math.Max(bond, at - y); if (b.EscortPlace(2) is var (_, to)) writ = Math.Max(writ, to - y);
        }
        Assert.InRange(bond, -3000 * M, -500 * M); Assert.True(writ > 500 * M, $"the Writ scouts: {writ / M} m ahead");
    }

    [Theory]
    [InlineData("Bond")]
    [InlineData("Bond II")]
    public void ItDoesNotGuardTheStern(string cls)
    {
        var b = SB.Create(Open with { Task = Home(cls), Ships = [At("Mandate", 0, 0, 0), At(cls, 1500, 0, 0), At("Writ", -1500, 0, 0), At("Wasp", 0, -4000, 0)] }, Harmless, 1, false, true);
        b.Submit(SpaceOrder.Escort(1, 0, SpaceMath.HalfTurn)); b.Submit(SpaceOrder.Escort(2, 0, SpaceMath.HalfTurn));
        for (int k = 0; k < 100; k++) { b.Step(); Put(b.Ships[3], 0, -4000); }
        Assert.True(b.EscortPlace(1)!.Value.Y > 0, $"the Bond {b.EscortPlace(1)}"); Assert.True(b.EscortPlace(2)!.Value.Y < 0, $"the Writ {b.EscortPlace(2)}");
    }

    // m7-space-battle T827: not to the biggest ship when that one cannot fly, or when an enemy in sight is between them: then the next biggest. An enemy beyond it does not count. When there is no other, the nearest
    [Theory]
    [InlineData("lame", 0)]
    [InlineData("past", 0)]
    [InlineData("none", 1)]
    [InlineData("", 1)]
    public void NotPastAnEnemyAndNotToAWreck(string what, int with)
    {
        var b = SB.Create(Open with { Ships = [At("Decree II", 0, -3500, 0), At("Mandate", 0, 3000, 180), At("Bond", 0, -5000, 0), what is "past" or "none" ? At("Rake", 1500, 500, 0) : At("Rake", 1000, 5500, 180)] }, Clear, 1, false, true); b.Step();
        if (what == "lame") b.Ships[1].Systems[(int)SpaceSystem.Engines] = 9; if (what == "none") b.Ships[0].Systems[(int)SpaceSystem.Weapons] = 9;
        Assert.Equal(with, SB.AttackTogether(b.View(0), [0, 1, 2], 3).Single(o => o.Ship == 2).Target);
    }

    // m7-space-battle T828: The Convoy, one tap for everybody: the Bond II has three small guns and stays out all the same, because it has to come home; it flies beside the Mandate like the Bond, never ahead of it, while the shield of the
    // enemy falls. Chosen alone, or with the Bond only, it goes. A Bond II in a battle that is about nobody covers and goes in as any small ship
    [Fact]
    public void WhoHasToComeHomeStaysOutOfEveryTap()
    {
        var b = Convoy(new SpaceTask(SpaceTaskKind.Escort, 0, [2, 3], 2700)); Go(b, 5, true);
        var orders = SB.AttackTogether(b.View(0), [0, 1, 2, 3], 4); Assert.Equal(4, orders.Length);
        Assert.All(orders.Where(o => o.Ship is 2 or 3), o => Assert.True(o is { Kind: SpaceOrderKind.Escort, Target: 0, Until: -1 }, $"{o}")); Assert.NotEqual(orders.Single(o => o.Ship == 2).Bearing, orders.Single(o => o.Ship == 3).Bearing);
        Assert.True(orders.Single(o => o.Ship == 1) is { Kind: SpaceOrderKind.Escort, Until: 4 });
        foreach (var o in orders) b.Submit(o);
        var all = Go(b, 300, true); all.AddRange(Go(b, 300, false));
        Assert.DoesNotContain(all, e => e is OrderRefused || e is OrderTaken { Order: { Kind: SpaceOrderKind.Attack, Ship: 2 or 3 } }); Assert.Contains(all, e => e is OrderTaken { Order: { Ship: 1, Kind: SpaceOrderKind.Attack, Target: 4 } });
        Assert.Contains(SB.AttackTogether(b.View(0), [3], 4), o => o is { Ship: 3, Kind: SpaceOrderKind.Attack, Target: 4 });
        Assert.Equal(3, Assert.Single(SB.WhoGoes(b.View(0), [2, 3]).Go));
        Assert.Contains(3, SB.WhoGoes(Convoy().View(0), [0, 1, 2, 3]).Go);
    }
}
