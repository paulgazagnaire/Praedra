using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The chase: they got away, and whoever held the field goes after them. rule: m7-pursuit §C</summary>
public class SpaceChaseTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data, SpaceParams.Load(Design));
    private static readonly SpaceGround Shallows = SpaceGround.Load(Design, "shallows");
    private static int HotTicks => Real.Params.HotDriveTicks;

    private static SB Fought(SB b, ISpaceCommander hand, ISpaceCommander collective)
    {
        var led = new[] { hand, collective };
        while (b.Result == null) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o); }
        return b;
    }

    /// <summary>A raid that was beaten off: the Mandate holds the field, some of the raiders are gone and some have left. Two of three such raids end so, the fourth is one of them.</summary>
    private static SB First(ulong seed = 4, Admirals led = default) => Fought(SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Of("Mandate", "Writ", "Writ"), SpaceFleet.Of("Rake", "Wasp", "Wasp", "Wasp"), -1, seed, Real) with { Admirals = led }, Real, seed), new SimpleEnemy(0), new RaidEnemy(1));

    // m7-pursuit C1: who may go after whom: the side that holds the field, while somebody got away and it has a ship that can jump
    [Fact]
    public void WhoMay()
    {
        var b = First();
        Assert.Equal(0, b.Result!.Winner);
        Assert.Contains(b.Ships, s => s.Side == 1 && s.Fate == ShipFate.Left);
        Assert.True(SpaceChase.Can(b, 0));
        Assert.False(SpaceChase.Can(b, 1), "the side that ran has nobody to go after");
        Assert.False(SpaceChase.Can(SB.Create(b.Scene, Real, 1), 0), "the battle is not over");
        // nobody got away
        var all = Fought(SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Of("Mandate", "Mandate"), SpaceFleet.Of(new[] { "Rake" }), 1, 0, Real), Real, 1), new SimpleEnemy(0), new SimpleEnemy(1));
        Assert.Equal((0, ShipFate.Destroyed), (all.Result!.Winner, all.Ships[2].Fate));
        Assert.False(SpaceChase.Can(all, 0));
        Assert.Null(SpaceChase.WhyNot(all, 0));
        Assert.Throws<InvalidOperationException>(() => SpaceChase.Start(all, 0, Shallows, 1));
        // nobody left who can jump
        var hurt = new SpaceFleet(ImmutableArray.Create(new FleetShip("Mandate") { Hits = ImmutableArray.Create(0, 0, 0, 0, 4) }, new FleetShip("Mandate") { Hits = ImmutableArray.Create(0, 0, 0, 4, 0) }));
        var stuck = Fought(SB.Create(SpaceScene.Of(Shallows, hurt, SpaceFleet.Of("Wasp"), 1, 0, Real), Real, 1), new SimpleEnemy(0), new SimpleEnemy(1));
        Assert.Equal((0, ShipFate.GotAway), (stuck.Result!.Winner, stuck.Ships[2].Fate));
        Assert.False(SpaceChase.Can(stuck, 0));
        Assert.Equal(2, SpaceChase.WhyNot(stuck, 0)!.Count);
        Assert.Equal(new[] { 0, 1 }, SpaceChase.StayBehind(stuck, 0).Select(s => s.Id));
    }

    // m7-pursuit C1: a chase in which the hunters can hurt nobody is not offered: the Mandate that won cannot jump, and a Writ alone does nothing to a Wasp whose shield is up again
    [Fact]
    public void WhoCanHurtNobody()
    {
        SB With(int jump)
        {
            var hand = new SpaceFleet(ImmutableArray.Create(new FleetShip("Mandate") { Hits = ImmutableArray.Create(0, 0, 0, 0, jump) }, new FleetShip("Writ")));
            return Fought(SB.Create(SpaceScene.Of(Shallows, hand, SpaceFleet.Of("Wasp"), 1, 0, Real), Real, 1), new SimpleEnemy(0), new SimpleEnemy(1));
        }
        var alone = With(SpaceDamage.Broken);
        Assert.Equal("Writ", Assert.Single(SpaceChase.Hunters(alone, 0)).Class.Name);
        Assert.False(SpaceChase.Can(alone, 0));
        Assert.Equal("Mandate", Assert.Single(SpaceChase.WhyNot(alone, 0)!).Class.Name); // it could, but it cannot jump: the card names it
        Assert.Equal("Mandate", Assert.Single(SpaceChase.StayBehind(alone, 0)).Class.Name); // the card says who does not go (order 119)
        Assert.Throws<InvalidOperationException>(() => SpaceChase.Start(alone, 0, Shallows, 1));
        var both = With(0);
        Assert.True(SpaceChase.Can(both, 0));
        Assert.Null(SpaceChase.WhyNot(both, 0));
        Assert.Empty(SpaceChase.StayBehind(both, 0));
        Assert.Null(SpaceChase.WhyNot(both, 1)); // the side that ran
    }

    // m7-pursuit C7: with nothing left that can hurt the hunters it is a flight and no fight: troop ships, a Tender, also with its squadrons, for they take no shield down. A Mandate beside them, and it is one; or a hunter whose shield is broken for good, and bombers for him
    [Theory]
    [InlineData("Bond+Bond II", true)]
    [InlineData("Bond+Tender", true)]
    [InlineData("Bond+Mandate", false)]
    [InlineData("Bond+Tender(Gleaner)", true)]
    [InlineData("Bond+Tender(Thresher)", true)]
    [InlineData("Bond+Tender(Thresher)", false, true)]
    [InlineData("Bond+Tender(Gleaner)", true, true)] // no bomber, and a Rake has armour
    [InlineData("Bond II+Tender", true, true)] // CIWS does something to bare engines, and that wins nothing
    [InlineData("Bond+Bond", true, true)]
    public void OnlyAFlight(string ran, bool flight, bool bare = false)
    {
        var broken = Enum.GetValues<SpaceSystem>().Select(s => bare && s == SpaceSystem.ShieldGen ? SpaceDamage.Broken : 0).ToImmutableArray();
        var b = SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Parse(ran), new SpaceFleet(ImmutableArray.Create(new FleetShip("Rake") { Hits = broken }, new FleetShip("Grudge"), new FleetShip("Wasp"))), 0, 0, Real), Real, 1);
        Assert.False(SpaceChase.OnlyFlight(b, 1)); // nobody has run yet
        Fought(b, new RunsAtOnce(0), new SimpleEnemy(1));
        Assert.Contains(b.Ships, s => s.Side == 0 && s.Fate is ShipFate.Left or ShipFate.GotAway);
        Assert.Equal(flight, SpaceChase.OnlyFlight(b, 1)); var chase = SpaceChase.Start(b, 1, Shallows, 1).Battle(); Assert.Equal((flight, false), (chase.OnlyFlees(0), chase.OnlyFlees(1))); // the chase itself knows it too, before its first tick
    }

    // m7-pursuit C13: what a flight will come to: each of those who ran is told of once, caught, perhaps, or away, none of the hunters is lost, and the same question has the same answer
    [Fact]
    public void AFlightForetold()
    {
        var b = SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Of("Bond", "Bond", "Bond"), SpaceFleet.Of("Rake", "Grudge"), 0, 0, Real), Real, 1); Fought(b, new RunsAtOnce(0), new SimpleEnemy(1));
        var chase = SpaceChase.Start(b, 1, Shallows, 1); ChaseOutlook Asked() => chase.ExpectFlight(() => new SimpleEnemy(0), () => new SimpleEnemy(1)); var told = Asked(); var again = Asked();
        Assert.True(SpaceChase.OnlyFlight(b, 1)); Assert.Equal(SpaceChase.Hunted(b, 1).Select(s => s.Id), told.Sure.Concat(told.Maybe).Concat(told.Gone).Order()); Assert.Empty(told.Lost); Assert.False(told.Turn);
        Assert.Equal((string.Join(" ", told.Sure), string.Join(" ", told.Maybe), string.Join(" ", told.Gone)), (string.Join(" ", again.Sure), string.Join(" ", again.Maybe), string.Join(" ", again.Gone)));
    }

    /// <summary>Everybody leaves in the first second.</summary>
    private sealed class RunsAtOnce(int side) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v) => v.Ships.Where(s => s.Side == side && s.Order?.Kind != SpaceOrderKind.Retreat).Select(s => SpaceOrder.Retreat(s.Id)).ToList();
    }

    // m7-pursuit C2: the crews of the hunters mend their engines on the way, down to ChaseEngineHits; those who ran do not
    [Fact]
    public void CrewsMendTheEngines()
    {
        ImmutableArray<int> Lame(int engines) => Enum.GetValues<SpaceSystem>().Select(s => s == SpaceSystem.Engines ? engines : 0).ToImmutableArray();
        var hand = new SpaceFleet(ImmutableArray.Create(new FleetShip("Mandate") { Hits = Lame(3) }, new FleetShip("Mandate") { Hits = Lame(1) }));
        var b = Fought(SB.Create(SpaceScene.Of(Shallows, hand, new SpaceFleet(ImmutableArray.Create(new FleetShip("Wasp") { Hits = Lame(2) })), 1, 0, Real), Real, 1), new SimpleEnemy(0), new SimpleEnemy(1));
        Assert.Equal((0, 3, 1, 2), (b.Result!.Winner, b.Ships[0].Hits(SpaceSystem.Engines), b.Ships[1].Hits(SpaceSystem.Engines), b.Ships[2].Hits(SpaceSystem.Engines)));
        var s = SpaceChase.Start(b, 0, Shallows, 1).Battle();
        Assert.Equal(new[] { 1, 1, 2 }, s.Ships.Select(x => x.Hits(SpaceSystem.Engines)));
    }

    // m7-pursuit C2: the second battle: another place, both fleets as they are, shields full, the hunted with hot drives; the same battle and number give the same chase
    [Fact]
    public void ShipsAsTheyAre()
    {
        var b = First();
        var c = SpaceChase.Start(b, 0, Shallows, 5);
        var s = c.Battle();
        var hunters = SpaceChase.Hunters(b, 0).ToList(); var hunted = SpaceChase.Hunted(b, 0).ToList();
        Assert.Equal((0, 1, 1), (s.Scene.Attacker, s.Scene.HotSide, s.Scene.Ships.Length - hunters.Count - hunted.Count + 1));
        Assert.All(hunters.Concat(hunted).Zip(s.Ships), p =>
        {
            Assert.Equal((p.First.Class.Name, p.First.Hull), (p.Second.Class.Name, p.Second.Hull));
            foreach (var k in Enum.GetValues<SpaceSystem>()) Assert.Equal(k == SpaceSystem.Engines && p.First.Side == 0 ? Math.Min(p.First.Hits(k), Real.Params.ChaseEngineHits) : p.First.Hits(k), p.Second.Hits(k));
            if (p.Second.Hits(SpaceSystem.ShieldGen) < SpaceDamage.Broken) Assert.Equal(SpaceDamage.ShieldCap(p.Second.Class, p.Second.Hull), p.Second.Shield);
        });
        Assert.Contains(s.Ships, x => x.Hull < x.Class.HullMilli);
        var same = SpaceChase.Start(b, 0, Shallows, 5).Battle();
        Assert.Equal(s.StateHash(), same.StateHash());
        Assert.NotEqual(s.Scene.Ships.Select(x => (x.X, x.Y)), SpaceChase.Start(b, 0, Shallows, 6).Scene.Ships.Select(x => (x.X, x.Y)));
    }

    // m7-space-battle T262: each Admiral goes along into the chase, aboard the most powerful ship that is in it
    [Fact]
    public void TheAdmiralsGoAlong()
    {
        // the first raid of these that somebody gets away from: which one that is changes with every rule of the battle
        var b = Enumerable.Range(1, 20).Select(n => First((ulong)n, new Admirals(80, 41))).First(x => SpaceChase.Can(x, 0));
        var s = SpaceChase.Start(b, 0, Shallows, 5).Battle();
        Assert.Equal(new Admirals(80, 41), s.Scene.Admirals);
        for (int side = 0; side < 2; side++)
        {
            Assert.Equal(s.Ships.Where(x => x.Side == side).Max(x => x.Class.Cost), s.Ships[s.Flagship(side)].Class.Cost);
            Assert.Equal((side, side == 0 ? 20 : 10), (s.Ships[s.Flagship(side)].Side, s.AdmiralPercent(side)));
        }
    }

    // m7-pursuit C2: a chase takes the squadrons along that are left, with their own carrier; whose carrier does not go moves in where a place is free, or stays behind
    [Fact]
    public void SquadronsThatAreLeft()
    {
        var hand = new SpaceFleet(ImmutableArray.Create(new FleetShip("Mandate") { Squadrons = ImmutableArray.Create("Sickle", "Sickle", "Thresher", "Thresher") }, new FleetShip("Writ"), new FleetShip("Writ")));
        var them = new SpaceFleet(ImmutableArray.Create(new FleetShip("Rake") { Squadrons = ImmutableArray.Create("Fang", "Fang")[..Math.Min(2, Real["Rake"].Hangar)] }, new FleetShip("Wasp"), new FleetShip("Wasp"), new FleetShip("Wasp")));
        int chases = 0, lost = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var b = Fought(SB.Create(SpaceScene.Of(Shallows, hand, them, 1, seed, Real), Real, seed), new SimpleEnemy(0), new RaidEnemy(1));
            if (!SpaceChase.Can(b, 0)) continue;
            chases++;
            var c = SpaceChase.Start(b, 0, Shallows, seed);
            foreach (int side in new[] { 0, 1 })
            {
                var before = (side == 0 ? SpaceChase.Hunters(b, 0) : SpaceChase.Hunted(b, 0)).ToList();
                var alive = b.Fighters.Where(f => f.Side == side && f.Fate != ShipFate.Destroyed).ToList();
                var ships = c.Scene.Ships.Where(s => Real[s.Class].Side == side).ToList();
                Assert.Equal(Math.Min(alive.Count, before.Sum(s => s.Class.Hangar)), ships.Sum(s => s.Squadrons.Length));
                Assert.All(before.Zip(ships), p => Assert.True(p.Second.Squadrons.Length >= alive.Count(f => f.Carrier == p.First.Id) && p.Second.Squadrons.Length <= p.First.Class.Hangar));
                lost += b.Fighters.Count(f => f.Side == side) - alive.Count;
            }
            Assert.All(c.Battle().Fighters, f => Assert.Equal((f.Class.HullMilli, true), (f.Hull, !f.Out)));
        }
        Assert.True(chases > 0 && lost > 0, $"{chases} chases, {lost} squadrons lost before them: this test sees nothing");
    }

    // m7-pursuit C2: they flee to another place than the one of the battle, and every other place comes up
    [Fact]
    public void AnotherPlace()
    {
        var b = First();
        var places = new[] { "belt", "shallows", "ice", "veil" }.Select(id => Shallows with { Id = id }).ToList();
        var met = Enumerable.Range(0, 30).Select(n => SpaceChase.Refuge(places, b, (ulong)n).Id).ToHashSet();
        Assert.Equal(new[] { "belt", "ice", "veil" }, met.Order(StringComparer.Ordinal));
        Assert.Equal("shallows", SpaceChase.Refuge(new[] { Shallows }, b, 3).Id); // there is only this one
    }

    // m7-pursuit C3: a hunted ship that lies at the edge waits there for its drive; its count begins in the tick in which the drives are cold, and the preview said so
    [Fact]
    public void HotDrives()
    {
        var data = With(p => p with { DamagePercent = 0, Fog = false });
        int hot = data.Params.HotDriveTicks;
        foreach (int side in new[] { -1, 1 })
        {
            var b = SB.Create(new SpaceScene("open", 7_500_000, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceStart>.Empty) with { Ships = ImmutableArray.Create(At("Mandate", 0, 0, 0), At("Wasp", 5000, 0, 90)), HotSide = side }, data, 1, false, true);
            Assert.Equal(side == 1 ? hot : 0, b.Scene.HotUntil(1, data.Params)); Assert.Equal(0, b.Scene.HotUntil(0, data.Params));
            var order = SpaceOrder.Retreat(1);
            var shown = b.Preview(order);
            for (int k = 0; k < 5 && shown!.LeavesAt < 0; k++) { b.Step(); shown = b.Preview(order, shown); }
            b.Submit(order with { Shown = shown });
            var events = new List<SpaceEvent>();
            int said = -1;
            while (b.Result == null && b.Tick < 2 * hot) { b.Step(); if (said < 0) said = b.View(1).Ship(1)?.LeavesAt ?? -1; events.AddRange(b.DrainEvents()); }
            var count = events.OfType<ShipJumps>().Where(e => e.Ship == 1).Select(e => e.At).Distinct().Single();
            Assert.Equal(count, events.OfType<ShipLeft>().First().Tick);
            Assert.Equal(said, count);
            if (side == 1) Assert.Equal(hot + data.Params.JumpTicks, count); else Assert.True(count < hot, $"with cold drives it is gone at {count}");
        }
    }

    // m7-pursuit C12: a hunted ship that comes to the edge before its drive is cold does not lie down there: it flies on along the edge, also while the count runs, and is gone when the preview said
    [Theory]
    [InlineData("Wasp")]
    [InlineData("Dodger")]
    [InlineData("Rake")]
    [InlineData("Homeward")]
    [InlineData("Barricade")]
    public void NobodyLiesStillAtTheEdge(string runner)
    {
        const int Hot = 1500; // long enough for the slowest one to get there
        var data = With(p => p with { HotDriveTicks = Hot, DamagePercent = 0, ShellDamagePercent = 0, TorpedoPercent = 0 });
        foreach (var place in SpaceGround.All(Design))
        {
            var b = SB.Create(SpaceScene.InChase(place, SpaceFleet.Parse("Mandate"), SpaceFleet.Parse(runner), 0, 2_600_000, 1, data) with { HotSide = 1 }, data, 1, false, true);
            var s = b.Ships.Single(x => x.Side == 1); b.Submit(SpaceOrder.Retreat(s.Id));
            int came = -1, still = 0, most = 0;
            while (b.Result == null && !s.Gone && b.Tick < Hot + data.Params.JumpTicks + 100)
            {
                b.Step();
                bool there = SpaceMath.Length(s.M.Xmm, s.M.Ymm) >= b.Scene.RadiusMm - data.Params.EdgeM * 1000L;
                if (came < 0 && there) came = b.Tick;
                if (came >= 0 && !s.Gone) most = Math.Max(most, still = s.M.Speed * 100 < s.Class.TopSpeed * 15 ? still + 1 : 0);
            }
            Assert.True(came >= 0 && came < Hot, $"{place.Id}: at the edge after {came}");
            Assert.Equal((place.Id, Hot + data.Params.JumpTicks), (place.Id, s.Tally.GoneAt));
            output.WriteLine($"{place.Id}: at the edge after {came}, at most {most} ticks still in a row"); Assert.True(most <= 40, $"{place.Id}: it lay still for {most} ticks in a row");
        }
    }

    // m7-pursuit C12, with the drive's real time: the slowest one that runs has to turn in long before the edge. Among stones it still stops now and then, so it is counted: of 36 starts 30 stopped before 2026-12-27, 12 since
    [Fact]
    public void AMandateSeldomStopsAtTheEdge()
    {
        var data = With(p => p with { DamagePercent = 0, ShellDamagePercent = 0, TorpedoPercent = 0 });
        var stops = new List<string>(); int starts = 0;
        foreach (var place in SpaceGround.All(Design))
            for (ulong number = 1; number <= 3; number++)
            {
                var b = SB.Create(SpaceScene.InChase(place, SpaceFleet.Parse("Barricade"), SpaceFleet.Parse("Mandate"), 1, 2_600_000, number, data) with { HotSide = 0 }, data, number, false, true);
                var s = b.Ships.Single(x => x.Side == 0); b.Submit(SpaceOrder.Retreat(s.Id));
                bool there = false; int still = 0, most = 0;
                while (b.Result == null && !s.Gone)
                {
                    b.Step(); there |= SpaceMath.Length(s.M.Xmm, s.M.Ymm) >= b.Scene.RadiusMm - data.Params.EdgeM * 1000L;
                    if (there && !s.Gone) most = Math.Max(most, still = s.M.Speed * 100 < s.Class.TopSpeed * 15 ? still + 1 : 0);
                }
                starts++; if (most > 40) stops.Add($"{place.Id}/{number}: {most}");
            }
        output.WriteLine($"{stops.Count} of {starts}: {string.Join(", ", stops)}"); Assert.True(stops.Count <= starts / 2, $"{stops.Count} of {starts} stopped: {string.Join(", ", stops)}");
    }

    // m7-pursuit C4: hunted ships that can hurt nobody have not got away yet: the battle goes on until they are destroyed or have jumped
    [Fact]
    public void HelplessButNotAway()
    {
        var scene = SpaceScene.Of(Shallows, SpaceFleet.Of("Mandate", "Mandate"), SpaceFleet.Of("Wasp", "Wasp"), 0, 1, Real);
        var free = Fought(SB.Create(scene, Real, 1), new SimpleEnemy(0), new SimpleEnemy(1));
        Assert.Equal(SpaceEndReason.Helpless, free.Result!.Reason);
        var hunted = Fought(SB.Create(scene with { HotSide = 1 }, Real, 1), new SimpleEnemy(0), new HuntedEnemy(1, new SimpleEnemy(1)));
        Assert.True(hunted.Result!.Reason is SpaceEndReason.Left or SpaceEndReason.Destroyed, $"{hunted.Result.Reason}");
        Assert.All(hunted.Ships.Where(s => s.Fate == ShipFate.Left), s => Assert.True(s.Tally.GoneAt >= HotTicks + Real.Params.JumpTicks));
        Assert.DoesNotContain(hunted.Ships, s => s.Fate == ShipFate.GotAway);
    }

    // m7-pursuit C5: one chase, and the end counts both battles
    [Fact]
    public void OneChaseAndItsEnd()
    {
        var b = First();
        var c = SpaceChase.Start(b, 0, Shallows, 2);
        var s = Fought(c.Battle(), new SimpleEnemy(0), new HuntedEnemy(1, new SimpleEnemy(1)));
        Assert.False(SpaceChase.Can(s, 0)); Assert.False(SpaceChase.Can(s, 1));
        var end = c.End(s);
        int Gone(SB x, int side) => x.Ships.Count(q => q.Side == side && q.Fate == ShipFate.Destroyed);
        Assert.Equal((2, 4, Gone(b, 1) + Gone(s, 1), Gone(b, 0) + Gone(s, 0)), (end.Battles, end.Hunted, end.Destroyed, end.OwnLost));
        Assert.Equal(end.Hunted, end.Destroyed + end.GotAway);
        Assert.Equal("Two battles, 5 of 6 enemy ships destroyed, 1 of yours lost", new ChaseEnd(0, 2, 6, 5, 1, 1).Words());
        Assert.Equal("One battle, 0 of 1 enemy ship destroyed, none of yours lost", new ChaseEnd(0, 1, 1, 0, 1, 0).Words());
    }

    // m7-pursuit C6: the record holds both battles; both are fought again to the millimetre, and the chase that comes out of the first one is the second one
    [Fact]
    public void BothBattlesAgain()
    {
        var b = First();
        var c = SpaceChase.Start(b, 0, Shallows, 2);
        var s = c.Battle();
        var led = new ISpaceCommander[] { new SimpleEnemy(0), new HuntedEnemy(1, new SimpleEnemy(1)) };
        while (s.Result == null && s.Tick < 900) { s.Step(); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(s.View(side))) s.Submit(o); }
        var (first, second) = SpaceChase.Read(c.Lines(s));
        var one = first.Again(Design, Real); var two = second!.Again(Design, Real);
        Assert.Null(first.PartsAt); Assert.Null(second.PartsAt);
        Assert.Equal((b.StateHash(), s.StateHash()), (one.StateHash(), two.StateHash()));
        Assert.Equal(1, two.Scene.HotSide);
        var once = SpaceChase.Start(one, 0, Shallows, 2);
        Assert.Equal((c.Dice, c.Scene.Ships.Length), (once.Dice, once.Scene.Ships.Length));
        Assert.Equal(c.Battle().StateHash(), once.Battle().StateHash());
        var alone = SpaceChase.Read(b.Record.Lines());
        Assert.Null(alone.Second); Assert.Equal(b.Tick, alone.First.Ticks);
    }

    // m7-pursuit C11: one transport that ran, with two Rakes behind it, is dead before the player could give an order: that chase is over at once. One that may last, or from which somebody may get away, is a battle; 0 makes
    // every chase one. The same chase always comes to the same end
    [Fact]
    public void OverBeforeItBegins()
    {
        var b = Fought(SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Of("Bond"), SpaceFleet.Of("Rake", "Rake", "Wasp"), 1, 3, Real), Real, 3), new SimpleEnemy(0), new SimpleEnemy(1));
        Assert.Equal((1, ShipFate.GotAway), (b.Result!.Winner, b.Ships[0].Fate));
        static ISpaceCommander Head(int side) => new SimpleEnemy(side);
        var c = SpaceChase.Start(b, 1, SpaceGround.Load(Design, "night"), 1);
        var quick = c.Quick(Head);
        Assert.NotNull(quick);
        Assert.InRange(quick.Tick, 10, Real.Params.QuickChaseTicks);
        Assert.Equal((1, ShipFate.Destroyed), (quick.Result!.Winner, quick.Ships.Single(s => s.Side == 0).Fate));
        Assert.Equal(quick.StateHash(), c.Quick(Head)!.StateHash());
        Assert.Equal("Two battles, 1 of 1 enemy ship destroyed, none of yours lost", c.End(quick).Words());
        var never = SpaceData.Load(Data, SpaceParams.Load(Design) with { QuickChaseTicks = 0 });
        var shown = Fought(SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Of("Bond"), SpaceFleet.Of("Rake", "Rake", "Wasp"), 1, 3, never), never, 3), new SimpleEnemy(0), new SimpleEnemy(1));
        Assert.Null(SpaceChase.Start(shown, 1, SpaceGround.Load(Design, "night"), 1).Quick(Head));
        // raiders that ran from a Mandate and two Writs, some of them hardly hurt: at once only when the whole chase really is over in that time with nobody away
        int battles = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var raid = First(seed);
            if (!SpaceChase.Can(raid, 0)) continue;
            var hunt = SpaceChase.Start(raid, 0, SpaceGround.Load(Design, "night"), seed);
            var whole = Fought(hunt.Battle(), Head(0), new HuntedEnemy(1, Head(1)));
            bool over = whole.Tick <= Real.Params.QuickChaseTicks && whole.Ships.All(s => s.Side == 0 || s.Fate == ShipFate.Destroyed);
            Assert.Equal(over, hunt.Quick(Head) != null);
            if (!over) battles++;
        }
        Assert.InRange(battles, 1, 6);
    }
}
