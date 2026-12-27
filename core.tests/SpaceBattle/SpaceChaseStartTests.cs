using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A chase begins in contact, and what the hunted do then. rule: m7-pursuit §C3, §C4</summary>
public class SpaceChaseStartTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));

    // m7-pursuit C7: at every place the hunters come out behind the hunted, both bows the same way, with nothing in between; both sides see the other from the first tick on, nobody puts ships
    // down first, and the first shell of the hunters is under way within 20 s
    [Fact]
    public void RightBehindThem()
    {
        long reach = Real["Mandate"].LongReachMm * Real.Params.ChaseReachPercent / 100;
        int all = 0, late = 0, hidden = 0;
        foreach (var ground in SpaceGround.All(Design))
            for (ulong number = 1; number <= 3; number++)
            {
                var scene = SpaceScene.InChase(ground, SpaceFleet.Of("Mandate", "Writ", "Writ"), SpaceFleet.Of("Rake", "Wasp", "Wasp"), 0, reach, number, Real) with { HotSide = 1 };
                Assert.Equal(-1, scene.Places);
                var (hunter, hunted) = (scene.Ships[0], scene.Ships[3]);
                Assert.True(Math.Abs(SpaceMath.Delta(hunter.Heading, hunted.Heading)) <= 20 * SpaceMath.Degree, $"{ground.Id} {number}: their bows point different ways");
                int to = SpaceMath.Direction(hunted.X - hunter.X, hunted.Y - hunter.Y);
                Assert.True(Math.Abs(SpaceMath.Delta(hunter.Heading, to)) < 45 * SpaceMath.Degree, $"{ground.Id} {number}: the Rake is not ahead of the Mandate");
                var b = SB.Create(scene, Real, number, false, true);
                all++;
                var lead = new SimpleEnemy(0); var flees = new HuntedEnemy(1, new SimpleEnemy(1));
                b.Step();
                hidden += b.View(0).Ships.Count(s => s.Side == 1) == 3 && b.View(1).Ships.Count(s => s.Side == 0) == 3 ? 0 : 1;
                while (b.Result == null && b.FirstShot[0] < 0 && b.Tick < 600)
                {
                    foreach (var o in lead.Think(b.View(0)).Concat(flees.Think(b.View(1)))) b.Submit(o);
                    b.Step();
                }
                if (b.FirstShot[0] is < 0 or > 200) { late++; output.WriteLine($"{ground.Id} {number}: first shell {b.FirstShot[0]}"); }
            }
        output.WriteLine($"{all} chases, {late} without a shell in 20 s, {hidden} with somebody out of sight at the start");
        Assert.True(late * 20 <= all && hidden * 10 <= all, $"{all} chases, {late} without a shell in 20 s, {hidden} with somebody out of sight at the start");
    }

    // m7-pursuit C7: a ship that would start in a cloud or on a rock makes room, but not right in front of the others: at 1.8 km the first broadside is the last. Before this rule half of the chases of
    // four ships after four in The Dust Ring began so, and 63 of 100 in The Plume
    [Theory]
    [InlineData("Mandate+Writ*2", "Rake+Wasp*2")]
    [InlineData("Mandate+Decree+Writ*2", "Ark+Rake*2+Mule")]
    [InlineData("Rake*2+Ark+Wasp", "Mandate+Bond+Writ")]
    public void NobodyMakesRoomInFrontOfTheOthers(string hunters, string hunted)
    {
        var (one, other) = (SpaceFleet.Parse(hunters), SpaceFleet.Parse(hunted)); int n = one.Ships.Length;
        var near = SpaceGround.All(Design).SelectMany(g => Enumerable.Range(1, 100).Select(k => (Ground: g, Number: (ulong)k))).AsParallel().AsOrdered().Select(k =>
        {
            var at = SpaceScene.InChase(k.Ground, one, other, Real[one.Ships[0].Class].Side, 2_600_000, k.Number, Real).Ships;
            return (k.Ground.Id, k.Number, Apart: at.Take(n).SelectMany(a => at.Skip(n).Select(b => SpaceMath.Length(a.X - b.X, a.Y - b.Y))).Min() / 1000);
        }).ToList();
        foreach (var place in near.GroupBy(k => k.Id)) output.WriteLine($"{place.Key}: nearest {place.Min(k => k.Apart)} m, {place.Count(k => k.Apart < 1_800)} of {place.Count()} nearer than 1800 m");
        Assert.All(near, k => Assert.True(k.Apart >= 1_500, $"{k.Id} {k.Number}: {k.Apart} m between two of them"));
        Assert.True(near.Count(k => k.Apart < 1_800) * 10 <= near.Count, $"{near.Count(k => k.Apart < 1_800)} of {near.Count} chases begin nearer than 1800 m");
    }

    // m7-pursuit C7: a troop ship and a carrier start on the side of their big guns that is turned away from the enemy: the hunters' behind the line, those of the hunted in front of it; and the
    // fleets stand as far apart as ever, however the rocks lie
    [Theory]
    [InlineData("Mandate*2+Bond+Writ", "Rake+Mule+Wasp*2", "Bond", "Mule")]
    [InlineData("Rake*2+Mule+Wasp", "Mandate+Bond+Writ*2", "Mule", "Bond")]
    public void TroopShipsStandOnTheFarSide(string hunters, string hunted, string behind, string before)
    {
        var (one, other) = (SpaceFleet.Parse(hunters), SpaceFleet.Parse(hunted));
        Assert.True(new[] { behind, before }.All(n => SpaceScene.Part(Real[n]) == FleetPart.Rear));
        foreach (var ground in SpaceGround.All(Design))
        {
            var scene = SpaceScene.InChase(ground, one, other, Real[one.Ships[0].Class].Side, 2_600_000, 1, Real);
            var (hunter, prey) = (scene.Ships[0], scene.Ships[one.Ships.Length]);
            long Apart(SpaceStart a, string b) => scene.Ships.Where(s => s.Class == b).Min(s => SpaceMath.Length(s.X - a.X, s.Y - a.Y));
            output.WriteLine($"{ground.Id}: {Apart(prey, hunter.Class) / 1000} m, {behind} {Apart(prey, behind) / 1000}, {before} {Apart(hunter, before) / 1000}");
            Assert.True(Apart(prey, behind) > Apart(prey, hunter.Class), $"{ground.Id}: the {behind} of the hunters stands in front");
            Assert.True(Apart(hunter, before) > Apart(hunter, prey.Class), $"{ground.Id}: the {before} of the hunted stands between the fleets");
            Assert.InRange(SpaceMath.Length(prey.X - hunter.X, prey.Y - hunter.Y), 1_800_000, 4_000_000);
        }
    }

    // m7-pursuit C7: with an Edict among the hunters they come out at the full reach of its guns, all others at four fifths of theirs
    [Fact]
    public void AnEdictGivesThemRoom()
    {
        var ground = SpaceGround.Load(Design, "night");
        long Reach(string big, SpaceData data)
        {
            var (hunters, hunted) = (SpaceFleet.Of(big, "Writ"), SpaceFleet.Of("Barricade"));
            var scene = SpaceChase.InContact(SpaceScene.Of(ground, hunters, hunted, -1, 1, data), ground, hunters, hunted, 0, 1, data);
            return SpaceMath.Length(scene.Ships[0].X - scene.Ships[2].X, scene.Ships[0].Y - scene.Ships[2].Y);
        }
        var same = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), Real.Params with { ChaseReachHugePercent = Real.Params.ChaseReachPercent });
        Assert.InRange(Reach("Edict", Real) * 100 / Reach("Edict", same), 120, 130);
        Assert.Equal(Reach("Mandate", same), Reach("Mandate", Real));
    }

    // m7-pursuit C7: the same number, the same places; another number, others
    [Fact]
    public void TheNumberDrawsWhere()
    {
        var ground = SpaceGround.Load(Design, "ice");
        SpaceScene Of(ulong n) => SpaceScene.InChase(ground, SpaceFleet.Of("Mandate"), SpaceFleet.Of("Rake"), 0, 3_000_000, n, Real);
        Assert.Equal(Of(4).Ships.Select(s => (s.X, s.Y, s.Heading)), Of(4).Ships.Select(s => (s.X, s.Y, s.Heading)));
        Assert.True(Enumerable.Range(1, 12).Select(n => Of((ulong)n).Ships[1].Heading / (30 * SpaceMath.Degree)).Distinct().Count() > 4, "they always fly the same way");
    }

    // m7-pursuit C7: another start of a chase is a chase as well: behind them, as far away as before, their drives hot
    [Fact]
    public void AnotherStartIsStillAChase()
    {
        var scene = SpaceScene.InChase(SpaceGround.Load(Design, "ice"), SpaceFleet.Of("Mandate"), SpaceFleet.Of("Rake"), 0, 3_000_000, 1, Real) with { HotSide = 1 };
        foreach (ulong n in new ulong[] { 1, 2, 3 })
        {
            var again = scene.Start(n, Real);
            Assert.Equal(1, again.HotSide);
            Assert.InRange(SpaceMath.Length(again.Ships[1].X - again.Ships[0].X, again.Ships[1].Y - again.Ships[0].Y), 2_000_000, 4_000_000);
        }
    }

    // m7-pursuit C8: who can get away runs at once, the slowest turns round for the others; where nobody is faster than the hunters, or the hunted are the stronger ones, nobody runs
    [Theory]
    [InlineData("Mandate*2+Warrant", "Grudge+Dodger*2", "Grudge")]
    [InlineData("Mandate*2+Warrant", "Barge+Wasp*2", "")]                 // it has no guns: it holds no door
    [InlineData("Mandate*2+Warrant", "Rake+Wasp*2", "Rake")]
    [InlineData("Mandate*2+Warrant", "Grudge+Hauler", "Grudge Hauler")]
    [InlineData("Mandate", "Wasp*3", "")]
    [InlineData("Writ*2", "Rake*2+Wasp", "Rake Rake Wasp")]
    public void WhoHoldsTheDoor(string hunters, string hunted, string stand)
    {
        var b = SB.Create(SpaceScene.InChase(SpaceGround.Load(Design, "night"), SpaceFleet.Parse(hunters), SpaceFleet.Parse(hunted), 0, 2_600_000, 1, Real) with { HotSide = 1 }, Real, 1, false, true);
        var flees = new HuntedEnemy(1, new SimpleEnemy(1));
        for (int k = 0; k < 30; k++) { foreach (var o in flees.Think(b.View(1))) b.Submit(o); b.Step(); }
        Assert.Equal(stand, string.Join(" ", b.Ships.Where(s => s.Side == 1 && s.Order?.Kind != SpaceOrderKind.Retreat).Select(s => s.Class.Name)));
    }

    // m7-pursuit C10: who runs, runs in two parties, the dearest ship in one and the second in the other: at every place they make for two places at the edge, far from each other, the others go with
    // one of the two, and nobody runs back into the hunters
    [Fact]
    public void TwoWaysOut()
    {
        foreach (var place in SpaceGround.All(Design))
            foreach (int apart in new[] { Real.Params.DoorsApartM, 0 })
            {
                var data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { DoorsApartM = apart });
                var b = SB.Create(SpaceScene.InChase(place, SpaceFleet.Parse("Mandate*2"), SpaceFleet.Parse("Dodger*2+Wasp*2"), 0, 2_600_000, 1, data) with { HotSide = 1 }, data, 1, false, true);
                var hunter = b.Ships.First(s => s.Side == 0).M; var flees = new HuntedEnemy(1, new SimpleEnemy(1));
                for (int k = 0; k < 30 && b.Ships.Any(s => s.Side == 1 && s.Order == null); k++) { foreach (var o in flees.Think(b.View(1))) b.Submit(o); b.Step(); }
                var to = b.Ships.Where(s => s.Side == 1).OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).Select(s => (s, P: s.Order!.Points[^1])).ToArray();
                long Between(int i, int j) => SpaceMath.Length(to[i].P.X - to[j].P.X, to[i].P.Y - to[j].P.Y) / 1000;
                output.WriteLine($"{place.Id}, {apart} m: {Between(0, 1)} m between the two dearest, the others {Math.Min(Between(0, 2), Between(1, 2))} and {Math.Min(Between(0, 3), Between(1, 3))} m from one of them");
                Assert.All(to, t => Assert.True(SpaceMath.Length(t.P.X - hunter.Xmm, t.P.Y - hunter.Ymm) > SpaceMath.Length(t.s.M.Xmm - hunter.Xmm, t.s.M.Ymm - hunter.Ymm), $"{place.Id}: {t.s.Class.Name} runs into the hunters"));
                if (apart == 0) continue;
                Assert.True(Between(0, 1) > apart * 3 / 4, $"{place.Id}: {Between(0, 1)} m between the two dearest"); // these places lie 800 m short of the edge
                foreach (int k in new[] { 2, 3 }) Assert.True(Math.Min(Between(0, k), Between(1, k)) < apart * 3 / 4, $"{place.Id}: number {k} goes a way of its own");
            }
    }

    // m7-pursuit C8: whoever held the door leaves when the drives are cold and nobody is in sight, also when its fleet is the stronger one: there is nobody left to fight
    [Fact]
    public void NobodyInSightMeansGo()
    {
        var quiet = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { QuietEnds = false, HelplessTicks = 0 }); // it holds its fire whatever hits it, and the battle goes on whatever is left of it
        var b = SB.Create(SpaceScene.InChase(SpaceGround.Load(Design, "night"), SpaceFleet.Parse("Decree"), SpaceFleet.Parse("Rake*3"), 0, 2_600_000, 1, quiet) with { HotSide = 1 }, quiet, 1, false, true);
        var flees = new HuntedEnemy(1, new SimpleEnemy(1));
        var decree = b.Ships.Single(s => s.Side == 0);
        b.Submit(SpaceOrder.Behave(decree.Id, SpaceBehaviour.Passive)); // a ship that fires is seen from everywhere
        bool AllGo() => b.Ships.Where(s => s.Side == 1).All(s => s.Order?.Kind == SpaceOrderKind.Retreat);
        for (int k = 0; k < 20; k++) { foreach (var o in flees.Think(b.View(1))) b.Submit(o); b.Step(); }
        Assert.False(AllGo());
        for (int k = b.Tick; k < Real.Params.HotDriveTicks - 10; k++) { decree.Hull = decree.Class.HullMilli; b.Step(); }
        Assert.Null(b.Result);
        var rake = b.Ships.First(s => s.Side == 1);
        Put(decree, rake.M.Xmm > 0 ? -5_500 : 5_500, rake.M.Ymm > 0 ? -4_000 : 4_000);
        for (int k = 0; k < 30; k++) { foreach (var o in flees.Think(b.View(1))) b.Submit(o); b.Step(); }
        Assert.DoesNotContain(b.View(1).Ships, s => s.Side == 0);
        Assert.True(AllGo());
    }

    // m7-pursuit C9: the computer goes after those who ran when it is clearly the stronger one, by cost and hull that is left: the Hand from 130 % on, the Collective from 200 % on, and never on Easy
    [Theory]
    [InlineData(0, 130)]
    [InlineData(1, 200)]
    public void ItComesWhenItIsClearlyStronger(int hunter, int percent)
    {
        var (stays, runs) = hunter == 0 ? ("Mandate", "Rake") : ("Rake", "Mandate");
        var (one, other) = (SpaceFleet.Of(new[] { stays, stays }), SpaceFleet.Of(new[] { runs }));
        var b = SB.Create(SpaceScene.Of(SpaceGround.Load(Design, "shallows"), hunter == 0 ? one : other, hunter == 0 ? other : one, hunter, 1, Real), Real, 1);
        var ran = b.Ships.Single(s => s.Side != hunter);
        b.Submit(SpaceOrder.Retreat(ran.Id));
        while (b.Result == null) b.Step();
        Assert.Equal((hunter, ShipFate.Left), (b.Result.Winner, ran.Fate));
        ran.Hull = ran.Class.HullMilli / 2; // so that two of the others can be worth enough
        long theirs = ran.Class.Worth * 100L * ran.Hull / ran.Class.HullMilli;
        var mine = b.Ships.Where(s => s.Side == hunter).ToArray();
        void Left(int of) { foreach (var s in mine) s.Hull = theirs * of / 100 * s.Class.HullMilli / (200L * s.Class.Worth); } // together they are worth so many percent of the one that ran
        Left(percent + 2);
        Assert.True(SpaceChase.Comes(b, hunter, AdmiralGrade.Normal) && SpaceChase.Comes(b, hunter, AdmiralGrade.Hard));
        Assert.False(SpaceChase.Comes(b, hunter, AdmiralGrade.Easy));
        Assert.False(SpaceChase.Comes(b, 1 - hunter, AdmiralGrade.Hard));
        Left(percent - 2);
        Assert.False(SpaceChase.Comes(b, hunter, AdmiralGrade.Hard));
    }

    // m7-pursuit C13: whoever is much faster than the fastest hunter that could hurt it and has most of its hull cannot be caught; a crippled one can, and one that is hardly faster. The computer does not come after ships it cannot catch
    [Fact]
    public void WhoCanBeCaught()
    {
        var b = SB.Create(SpaceScene.Of(SpaceGround.Load(Design, "shallows"), SpaceFleet.Parse("Mandate*3"), SpaceFleet.Parse("Rake+Dodger+Wasp"), 0, 1, Real), Real, 1);
        SpaceShip Of(string name) => b.Ships.Single(s => s.Class.Name == name);
        foreach (var s in b.Ships.Where(s => s.Side == 1)) b.Submit(SpaceOrder.Retreat(s.Id));
        while (b.Result == null) b.Step();
        Assert.Equal(0, b.Result.Winner);
        Assert.Equal(3, SpaceChase.Hunted(b, 0).Count());
        string Prey() => string.Join(" ", SpaceChase.Prey(b, 0).Select(s => s.Class.Name).Order(StringComparer.Ordinal));
        Assert.Equal("Dodger Rake", Prey());
        Assert.True(SpaceChase.Comes(b, 0, AdmiralGrade.Normal));
        var wasp = Of("Wasp");
        wasp.Hull = wasp.Class.HullMilli / 4;
        Assert.Equal("Dodger Rake Wasp", Prey());
        wasp.Hull = wasp.Class.HullMilli;
        Of("Rake").Left = Of("Dodger").Left = false; // now these two are among the dead, and only the Wasp is left
        Assert.Equal("", Prey());
        Assert.True(SpaceChase.Can(b, 0));
        Assert.False(SpaceChase.Comes(b, 0, AdmiralGrade.Hard));
    }

    // m7-pursuit C13: a fast hunter that can hurt nobody makes nobody catchable
    [Fact]
    public void WhoCannotHurtThemCatchesNobody()
    {
        var b = Fled("Mandate*3+Indenture", "Dodger+Wasp");
        Assert.Contains(SpaceChase.Hunters(b, 0), s => s.Class.Name == "Indenture");
        long Speed(string name) => Flight.TopSpeed(Real[name], 0);
        Assert.True(Speed("Indenture") > Speed("Mandate") && Speed("Wasp") * 100 < Speed("Indenture") * 130, "the Indenture is no longer fast enough for this test");
        Assert.Equal(new[] { "Dodger" }, SpaceChase.Prey(b, 0).Select(s => s.Class.Name));
    }

    // m7-pursuit C13: what will come of a chase is asked of the chase itself: who is caught by every head, by some, by none; the ids are those of the battle before it, and the same question gets the same answer
    [Theory]
    [InlineData("Mandate*2+Writ*2", "Rake+Wasp*2", "Rake", 20)]
    [InlineData("Decree+Writ", "Nest+Dodger", "Nest", 25)]
    public void TheChaseItselfSaysWhoIsCaught(string hand, string collective, string hurt, int percent)
    {
        var b = Fled(hand, collective); var lame = b.Ships.Single(s => s.Class.Name == hurt); lame.Hull = lame.Class.HullMilli * percent / 100;
        var chase = SpaceChase.Start(b, 0, SpaceChase.Refuge(SpaceGround.All(Design), b, 1), 1);
        ChaseOutlook Ask() => chase.Expect([() => new ComputerAdmiral(0, AdmiralGrade.Normal, chase.Dice), () => new SimpleEnemy(0)], () => new ComputerAdmiral(1, AdmiralGrade.Normal, chase.Dice));
        var o = Ask(); string Names(IEnumerable<int> ids) => string.Join(" ", ids.Select(i => b.Ships[i].Class.Name));
        output.WriteLine($"caught {Names(o.Sure)}; perhaps {Names(o.Maybe)}; gone {Names(o.Gone)}; may be lost {Names(o.Lost)}; they turn: {o.Turn}");
        Assert.Equal(SpaceChase.Hunted(b, 0).Select(s => s.Id), o.Sure.Concat(o.Maybe).Concat(o.Gone).Order());
        Assert.Contains(lame.Id, o.Sure);
        Assert.NotEmpty(o.Gone);
        Assert.False(o.Turn || o.Beaten);
        var again = Ask();
        Assert.Equal((Names(o.Sure), Names(o.Maybe), Names(o.Lost)), (Names(again.Sure), Names(again.Maybe), Names(again.Lost)));
    }

    // m7-pursuit C13, C4b: those who ran are the stronger ones now: they turn round and win, and the outlook says so
    [Fact]
    public void WhoIsStrongerTurnsRound()
    {
        var b = Fled("Mandate*2", "Rake*2+Wasp"); foreach (var s in b.Ships.Where(s => s.Side == 0)) s.Hull = s.Class.HullMilli / 5;
        var chase = SpaceChase.Start(b, 0, SpaceChase.Refuge(SpaceGround.All(Design), b, 1), 1);
        var o = chase.Expect([() => new SimpleEnemy(0)], () => new SimpleEnemy(1));
        Assert.True(o.Turn && o.Beaten);
        Assert.Equal(SpaceChase.Hunters(b, 0).Select(s => s.Id), o.Lost);
    }

    /// <summary>A battle from which the whole Collective ran before anybody was hurt.</summary>
    private static SB Fled(string hand, string collective)
    {
        var b = SB.Create(SpaceScene.Of(SpaceGround.Load(Design, "shallows"), SpaceFleet.Parse(hand), SpaceFleet.Parse(collective), 0, 1, Real), Real, 1);
        foreach (var s in b.Ships.Where(s => s.Side == 1)) b.Submit(SpaceOrder.Retreat(s.Id));
        while (b.Result == null) b.Step();
        Assert.Equal(0, b.Result.Winner);
        return b;
    }
}
