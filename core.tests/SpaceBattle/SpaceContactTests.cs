using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Contacts: ships seen by their engines, and ships that keep quiet. rule: m7-space-battle §24 (77-ground-and-specials part D)</summary>
public class SpaceContactTests
{
    private static readonly SpaceData Foggy = SpaceSpecials.With(p => p with { Guns = false });

    private static void Steps(SB b, int n) { for (int k = 0; k < n; k++) b.Step(); }
    private static bool Burns(SpaceShip s) => s.Thrust != Thrust.None;
    private static long Apart(SB b) => Away(b.Ships[0].Motion, b.Ships[1].Motion);

    // m7-space-battle T237: a ship that passes at 1.3 times the sight of a Mandate is a contact while its engines burn, and for 10 s after: within 250 m of where it is, but never exactly there, with its size and no name; never seen. When it has been dark for longer there is none
    [Theory]
    [InlineData("Rake", ContactSize.Medium)]
    [InlineData("Wasp", ContactSize.Small)]
    [InlineData("Mandate", ContactSize.Large)]
    public void BurningEnginesShow(string who, ContactSize size)
    {
        string eyes = who == "Mandate" ? "Rake" : "Mandate";
        int sight = Foggy[eyes].SightMm / 1000;
        var b = Fight(Foggy, 1, Empty, At(eyes, 0, 0, 0), At(who, sight * 13 / 10, -2000, 0));
        int side = b.Ships[0].Side, burnt = 0, shown = 0, dark = 0;
        b.Submit(SpaceOrder.Move(1, (sight * 13 / 10 * M, 2000 * M)));
        int last = -1000;
        for (int k = 0; k < 900; k++)
        {
            b.Step();
            Assert.False((b.Ships[1].SeenBy >> side & 1) != 0);
            bool near = Apart(b) <= sight * 3L / 2 * M;
            var c = b.View(side).Contacts;
            Assert.True(c.Length <= 1);
            if (Burns(b.Ships[1]) && near) { burnt++; last = b.Tick; }
            if (b.Tick - last > 110) { Assert.Empty(c); if (near) dark++; }
            if (c.Length == 0) continue;
            shown++;
            Assert.Equal(size, c[0].Size);
            Assert.InRange(SpaceMath.Length(c[0].X - b.Ships[1].Motion.Xmm, c[0].Y - b.Ships[1].Motion.Ymm), 80 * M, 260 * M);
            Assert.Null(b.View(side).Ship(1));
        }
        Assert.True(burnt > 20 && shown > burnt && dark > 50, $"burnt {burnt}, shown {shown}, dark {dark}");
        Assert.Empty(b.View(null).Contacts);
    }

    // m7-space-battle T238: a contact becomes the ship in the tick in which it is seen, and the event says which it is; its number stays the same until then. When it is lost again and burns, it gets another number
    [Fact]
    public void ItBecomesTheShip()
    {
        int sight = Foggy["Mandate"].SightMm / 1000;
        var b = Fight(Foggy, 1, Empty, At("Mandate", 0, 0, 0), At("Rake", sight * 14 / 10, 0, 270));
        b.Submit(SpaceOrder.Move(1, (sight / 2 * M, 0)));
        var told = new List<SpaceEvent>();
        while (b.Tick < 1000 && b.View(0).Ship(1) == null) { b.Step(); told.AddRange(b.DrainEvents(0)); if (b.Tick > 5 && b.View(0).Ship(1) == null) Assert.Equal(1, Assert.Single(b.View(0).Contacts).Number); }
        Assert.Empty(b.View(0).Contacts);
        Assert.Equal(new[] { (1, true, -1), (1, false, 1) }, told.OfType<ContactChanged>().Select(c => (c.Number, c.On, c.Ship)));
        Assert.Equal(b.Tick, told.OfType<ContactChanged>().Last().Tick);
        Assert.Equal(b.Tick, told.OfType<SightChanged>().Last().Tick);
        b.Submit(SpaceOrder.Move(1, (sight * 14 / 10 * M, 0)));
        while (b.Tick < 3000 && b.View(0).Contacts.IsEmpty) b.Step();
        Assert.Equal(2, Assert.Single(b.View(0).Contacts).Number);
        Assert.Null(b.View(0).Ship(1));
        Assert.DoesNotContain(b.DrainEvents(1), e => e is ContactChanged { Side: 0 });
    }

    // m7-space-battle T239: no contact through a rock, and none in a cloud that the eyes are not in
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RocksAndGasHideIt(bool rock)
    {
        int sight = Foggy["Mandate"].SightMm / 1000, far = sight * 13 / 10;
        var ball = ImmutableArray.Create(new SpaceShape(1, "small", ImmutableArray.Create(new Circle(rock ? sight / 2 * M : far * M, 0, (rock ? 300 : 800) * M))));
        var scene = rock ? Empty with { Rocks = ball } : Empty with { Gas = ball };
        foreach (bool open in new[] { false, true })
        {
            var b = Fight(Foggy, 1, open ? Empty : scene, At("Mandate", 0, 0, 0), At("Wasp", far, -100, 0));
            b.Submit(SpaceOrder.Move(1, (far * M, 100 * M)));
            int seen = 0;
            for (int k = 0; k < 100; k++) { b.Step(); seen += b.View(0).Contacts.Length; }
            Assert.Equal(open, seen > 0);
        }
    }

    // m7-space-battle T240: an order to go to a contact follows it, and is an attack in the manner that was asked for once it is seen what it is; a Passive ship only goes there; a contact that nobody knows is refused, and an attack on what is behind it too
    [Theory]
    [InlineData(SpaceBehaviour.Defensive)]
    [InlineData(SpaceBehaviour.Passive)]
    public void GoAndLook(SpaceBehaviour how)
    {
        int sight = Foggy["Mandate"].SightMm / 1000;
        var b = Fight(Foggy, 1, Empty, At("Mandate", -2000, -2000, 0), At("Rake", -2000 + sight * 14 / 10, -2000, 0));
        b.Submit(SpaceOrder.Behave(0, how));
        b.Submit(SpaceOrder.Move(1, (-2000 * M, 3500 * M)));
        while (b.Tick < 100 && b.View(0).Contacts.IsEmpty) b.Step();
        int number = b.View(0).Contacts[0].Number;
        Assert.Equal("nocontact", b.WhyNot(SpaceOrder.Towards(0, number + 1)));
        Assert.Equal("unseen", b.WhyNot(SpaceOrder.Attack(0, 1)));
        var o = SpaceOrder.Towards(0, number, AttackManner.KeepAway);
        Assert.Null(b.WhyNot(o));
        var p = b.Preview(o);
        for (int k = 0; k < 40 && p!.Searching; k++) p = b.Preview(o, p);
        Assert.NotNull(p!.Plan);
        b.Submit(o with { Shown = p });
        b.Step();
        Assert.Equal(p.Plan!.Mark, b.Ships[0].CurrentPlan!.Mark);
        var goals = new HashSet<(long, long)>();
        while (b.Tick < 2000 && b.View(0).Ship(1) == null)
        {
            Assert.Equal((SpaceOrderKind.Move, number), (b.Ships[0].CurrentOrder!.Kind, b.Ships[0].CurrentOrder!.Contact));
            goals.Add(b.Ships[0].CurrentOrder!.Points[0]);
            b.Step();
        }
        Assert.True(goals.Count > 2, $"{goals.Count}");
        Steps(b, 10);
        var now = b.Ships[0].CurrentOrder!;
        if (how == SpaceBehaviour.Passive) Assert.Equal((SpaceOrderKind.Move, 0), (now.Kind, now.Contact));
        else Assert.Equal((SpaceOrderKind.Attack, 1, AttackManner.KeepAway), (now.Kind, now.Target, now.Manner));
    }

    // m7-space-battle T497: the enemy that a contact turned out to be was the player's choice: out of sight it is looked for, although another one stands in reach
    [Fact]
    public void WhatHeSentItToStaysItsTarget()
    {
        int sight = Foggy["Mandate"].SightMm / 1000;
        var b = Fight(Foggy, 1, Empty, At("Mandate", -2000, -2000, 0), At("Rake", -2000 + sight * 14 / 10, -2000, 0), At("Homeward", -2000, 5000, 90));
        b.Submit(SpaceOrder.Behave(2, SpaceBehaviour.Passive));
        b.Submit(SpaceOrder.Move(1, (-2000 * M, 3500 * M)));
        while (b.Tick < 100 && b.View(0).Contacts.IsEmpty) b.Step();
        b.Submit(SpaceOrder.Towards(0, b.View(0).Contacts.First(c => c.X > -1500 * M).Number));
        while (b.Tick < 2000 && b.Ships[0].CurrentOrder is not { Kind: SpaceOrderKind.Attack }) { Put(b.Ships[2], -2000, 7000); b.Step(); }
        Assert.Equal(1, b.Ships[0].CurrentOrder!.Target);
        b.SetEngineHits(1, Flight.EnginesOut); // it does not fly back by itself
        for (int k = 0; k < 60; k++) { Motion m = b.Ships[0].M; Put(b.Ships[1], 5000, -5000); Put(b.Ships[2], m.Xmm / M, m.Ymm / M + 1700); b.Step(); }
        Assert.Equal((false, true), ((b.Ships[1].SeenBy & 1) != 0, (b.Ships[2].SeenBy & 1) != 0));
        Assert.Equal((SpaceOrderKind.Attack, 1), (b.Ships[0].CurrentOrder!.Kind, b.Ships[0].CurrentOrder!.Target));
    }

    // m7-space-battle T241: a Passive ship whose engines are dark is seen from three quarters of the distance, any other one from all of it; the view and the preview of the order say so
    [Theory]
    [InlineData(SpaceBehaviour.Defensive, 100)]
    [InlineData(SpaceBehaviour.Passive, 75)]
    public void QuietIsSeenLater(SpaceBehaviour how, int percent)
    {
        int sight = Foggy["Mandate"].SightMm / 1000;
        var b = Fight(Foggy, 1, Empty, At("Rake", 0, 0, 90), At("Mandate", 0, -6000, 0));
        var p = b.Preview(SpaceOrder.Behave(0, how))!.Showing!;
        Assert.Equal(new Showing(sight * percent / 100, sight * 3 / 2, how == SpaceBehaviour.Passive), p);
        b.Submit(SpaceOrder.Behave(0, how));
        b.Submit(SpaceOrder.Move(1, (0, 0)));
        while (b.Tick < 3000 && (b.Ships[0].SeenBy >> b.Ships[1].Side & 1) == 0) b.Step();
        Assert.InRange(Apart(b), sight * (percent - 2) / 100 * M, (sight * percent / 100 + 20) * M);
        Assert.Equal(new Showing(sight * percent / 100, 0, how == SpaceBehaviour.Passive), b.View(b.Ships[0].Side).Ship(0)!.Showing);
        Assert.Null(b.View(b.Ships[1].Side).Ship(0)!.Showing);
    }

    // m7-space-battle T283: a hit ends Passive: the ship says so once and fires back; told again while it is being hit it means it, whatever hits it; an attack order ends it too; with QuietEnds off only an order about its fire does
    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void QuietEndsByItself(bool ends)
    {
        var b = Fight(SpaceSpecials.With(p => p with { DamagePercent = 0, QuietPercent = 100, QuietEnds = ends }), 1, Open, At("Mandate", 0, 0, 90), At("Rake", 0, 2900, 90));
        ShipView Mine() => b.View(b.Ships[0].Side).Ship(0)!;
        List<SpaceEvent> Next(int ticks) { var all = new List<SpaceEvent>(); for (int k = 0; k < ticks; k++) { b.Step(); all.AddRange(b.DrainEvents()); } return all; }
        static bool Found(SpaceEvent e) => e is OrderTaken { OwnWill: true, Order: { Ship: 0, Kind: SpaceOrderKind.Behaviour, Behaviour: SpaceBehaviour.Defensive } };
        b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));

        var all = Next(600);
        int hit = all.OfType<TurnLanded>().First(l => l.Target == 0 && l.Hits > 0).Tick;
        Assert.Equal(ends ? 1 : 0, all.Count(Found));
        Assert.Equal(ends, all.OfType<TurnFired>().Any(f => f.Ship == 0));
        Assert.DoesNotContain(all.OfType<TurnFired>(), f => f.Ship == 0 && f.Tick < hit);
        if (ends) Assert.Equal(hit, all.OfType<OrderTaken>().Single(Found).Tick);
        Assert.Equal((ends ? SpaceBehaviour.Defensive : SpaceBehaviour.Passive, false), (Mine().Behaviour!.Value, Mine().StaysQuiet));

        b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
        all = Next(600);
        Assert.Contains(all.OfType<TurnLanded>(), l => l.Target == 0 && l.Hits > 0);
        Assert.Equal("", string.Join("; ", all.Where(e => Found(e) || e is TurnFired { Ship: 0 }).Take(3)));
        Assert.Equal((SpaceBehaviour.Passive, true), (Mine().Behaviour!.Value, Mine().StaysQuiet));

        b.Submit(SpaceOrder.Attack(0, 1));
        Assert.Contains(Next(300).OfType<TurnFired>(), f => f.Ship == 0 && f.Target == 1);
        Assert.Equal((ends ? SpaceBehaviour.Defensive : SpaceBehaviour.Passive, !ends), (Mine().Behaviour!.Value, Mine().StaysQuiet));
    }

    // m7-space-battle T283, second half (order 162): a shell that was meant for somebody else strikes a quiet ship: it is hurt, stays quiet and silent, and nobody on the shooter's side learns that it lies there; its own side hears of
    // every hit. The first shell that is meant for it ends that
    [Fact]
    public void AStrayFindsNobody()
    {
        var b = Fight(SpaceSpecials.With(p => p with { QuietPercent = 1, LeadErrorPercent = 0, AimErrorMilliDegrees = 0 }), 1, Open, At("Mandate", 0, 0, 0), At("Barricade", 0, 3600, 90), At("Rake", 0, 1800, 90));
        b.Submit(SpaceOrder.Behave(2, SpaceBehaviour.Passive)); b.Submit(SpaceOrder.Attack(0, 1));
        var at = b.Ships.Select(s => s.M).ToArray(); int struck = 0;
        while (b.Tick < 900)
        {
            b.Step();
            foreach (var s in b.Ships) { s.M = at[s.Id]; s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; }
            struck += b.DrainEvents(1).OfType<TurnLanded>().Where(l => l.Target == 2).Sum(l => l.Hits);
            Assert.DoesNotContain(b.DrainEvents(0), e => e is TurnLanded { Target: 2 });
            Assert.Null(b.View(0).Ship(2)); Assert.Empty(b.View(0).Contacts);
        }
        Assert.True(struck >= 20, $"{struck} hits");
        Assert.Equal((struck, SpaceBehaviour.Passive, 0), (b.Ships[0].Tally.Strays, b.Ships[2].Behaviour, b.Ships[2].Tally.Fired));
    }

    // m7-space-battle T240: towards a contact to take hold of it: refused without a beam, and the preview shows a way like any other (QA-192)
    [Fact]
    public void TowardsAContactToHoldIt()
    {
        int sight = Foggy["Edict"].SightMm / 1000;
        var b = Fight(Foggy, 1, Empty, At("Edict", 0, 0, 0), At("Rake", sight * 13 / 10, -2000, 0), At("Writ", -3000, -3000, 0));
        b.Submit(SpaceOrder.Move(1, (sight * 7 / 10 * M, 0)));
        while (b.Tick < 600 && b.View(0).Contacts.IsEmpty) b.Step();
        int number = b.View(0).Contacts[0].Number;
        Assert.Equal("nobeam", b.WhyNot(SpaceOrder.Towards(2, number, AttackManner.Hold)));
        var order = SpaceOrder.Towards(0, number, AttackManner.Hold);
        Assert.Null(b.WhyNot(order));
        var shown = b.Preview(order);
        for (int k = 0; k < 50 && shown!.Searching; k++) shown = b.Preview(order, shown);
        Assert.NotNull(shown!.Plan);
        Assert.Null(shown.Holds);
        b.Submit(order with { Shown = shown });
        while (b.Tick < 3000 && b.Ships[0].Order is not { Kind: SpaceOrderKind.Attack }) b.Step();
        Assert.Equal((AttackManner.Hold, 1), (b.Ships[0].Order!.Manner, b.Ships[0].Order!.Target));
    }

    // m7-space-battle T242: contacts change nothing in a battle in which nobody follows one; one in which a ship does is fought again from its record to the same state
    [Fact]
    public void TheRecordKnowsThem()
    {
        string design = Path.Combine(TestData.RepoRoot, "data", "design");
        ulong Fought(int contacts, bool go)
        {
            var data = SpaceSpecials.With(p => p with { ContactPercent = contacts });
            var b = SB.Create(SpaceScene.Of(SpaceGround.Load(design, "shallows"), SpaceFleet.Of("Mandate", "Writ"), SpaceFleet.Of("Rake", "Wasp"), 0, 1, data), data, 5, true);
            b.Submit(SpaceOrder.Move(0, (0, 0))); b.Submit(SpaceOrder.Move(2, (0, 0))); b.Submit(SpaceOrder.Move(3, (1000 * M, 1000 * M)));
            bool went = false;
            for (int k = 0; k < 1500 && b.Result == null; k++)
            {
                b.Step();
                if (!go || went || b.View(0).Contacts.IsEmpty) continue;
                went = true;
                b.Submit(SpaceOrder.Towards(1, b.View(0).Contacts[0].Number));
            }
            if (!go) return b.StateHash();
            Assert.True(went);
            Assert.Contains(b.Log!.Lines, l => l.Contains("\"contact\",\"side\""));
            Assert.Contains(b.Record.Lines(), l => l.StartsWith("order") && l.Contains("+contact"));
            var again = SpaceRecord.Of(b.Record.Lines());
            Assert.Equal(b.StateHash(), again.Again(design, data).StateHash());
            Assert.Null(again.PartsAt);
            return b.StateHash();
        }
        Assert.Equal(Fought(100, false), Fought(150, false));
        Fought(150, true);
    }
}
