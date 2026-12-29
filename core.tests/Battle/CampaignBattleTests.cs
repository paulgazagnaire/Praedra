using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Praedra.Core.SpaceBattle;

namespace Praedra.Core.Tests.Battle;

/// <summary>The battles of the campaign in free flight: what goes in, what comes out, and that the day does with it what it always did. rule: m7-campaign-battles</summary>
public class CampaignBattleTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly CampaignPlaces Places = GameData.Default.Space!.Value;

    private static BattleWorld World(ulong seed = 1, BattleRuleset rules = BattleRuleset.Space) => new(new BattleParams { Ruleset = rules }, seed);

    private static int _next;
    private static BattleUnit Unit(string cls, int carrier = 0, double hull = 1, params int[] hits)
    {
        var c = Fleets.World.Ships.Value[cls]; bool ship = Places.Data[cls].Fighter == null;
        var u = new BattleUnit { ObjectId = Interlocked.Increment(ref _next), Side = (Side)Places.Data[cls].Side, Class = c, IsCapital = ship, HullMax = ship ? c.Hull : 96, Carrier = carrier };
        u.Hull = Math.Floor(u.HullMax * hull);
        hits.CopyTo(u.Hits, 0);
        return u;
    }

    private static BattleUnit Harvester() => new() { ObjectId = Interlocked.Increment(ref _next), Side = Side.Hand, Class = Fleets.World.Ships.Value[EconomyModule.HarvesterClass], IsCapital = true, HullMax = 25_000, Hull = 25_000 };

    private static CampaignForce Force(params BattleUnit[] units)
    {
        for (int i = 0; i < units.Length; i++) units[i].Index = i;
        return new CampaignForce("Nowhere", 7, units);
    }

    // m7-campaign-battles CB1: it is off until Paul has played it
    [Fact]
    public void CB1_NewStaysTheDefault() => Assert.Equal(BattleRuleset.New, new BattleParams().Ruleset);

    // m7-campaign-battles CB2: one draw a battle, the events of any battle of today, and the same day twice is the same to the last number
    [Fact]
    public void CB2_ADayWithABattle()
    {
        int raiders = 0, guard = 0;
        BattleWorld Day()
        {
            var w = World();
            w.Fleets.SetOwner("A", Side.Collective); w.Fleets.SetOwner("B", Side.Hand);
            raiders = w.Fleets.AddFleet(Side.Collective, "raiders", new[] { "Rake", "Wasp", "Wasp" }, "B"); guard = w.Fleets.AddFleet(Side.Hand, "guard", new[] { "Mandate", "Writ" }, "B");
            w.Run();
            return w;
        }
        var one = Day(); var two = Day();
        Assert.Equal(1, one.Game.Rng.Draws);
        var end = one.Events<Praedra.Core.Battle.BattleEnded>().Single().Result;
        Assert.Equal(one.Events<UnitDestroyed>().Count, end.HandLosses + end.CollectiveLosses);
        // each side by itself: whoever it is that goes, his fleet goes and nobody else's
        bool Goes(int fleet) => one.Events<FleetRetreated>().Any(r => r.From == "B" && r.Fleet == fleet);
        Assert.Equal((end.Collective == BattleOutcome.Retreated, end.Hand == BattleOutcome.Retreated), (Goes(raiders), Goes(guard)));
        Assert.True(end.Seconds > 10);
        Assert.Equal(one.Game.Events.Select(e => e.ToString()), two.Game.Events.Select(e => e.ToString()));
        Assert.Equal(GameSave.StateHash(one.Game), GameSave.StateHash(two.Game));
    }

    // m7-campaign-battles CB3: hull and counters go in as they are and come back as the battle left them; the second jump drive is the campaign's alone
    [Fact]
    public void CB3_DamageGoesInAndComesBack()
    {
        var hurt = Unit("Mandate", 0, 0.4, 1, 2, 3, 2, 1, 1); var foe = Unit("Mule");
        var f = Force(hurt, foe); var fight = CampaignFight.Of(f, Places);
        var there = fight.Scene.Ships.Single(s => s.Class == "Mandate");
        Assert.Equal(new[] { 1, 2, 3, 2, 1 }, there.Hits);
        Assert.Equal(1_100_000, there.HullMilli);
        var outcome = fight.Outcome(fight.Fight(AdmiralGrade.Normal));
        var after = outcome.Units.Items.Single(u => u.Unit == hurt.ObjectId);
        Assert.Equal(1_100, after.Hull); // a Mule has no gun that could hurt it
        Assert.Equal(new[] { 1, 2, 3, 2, 1, 1 }, after.Hits.Items);
        var result = outcome.Write(f);
        Assert.Equal((1100.0, true), (hurt.Hull, hurt.Alive));
        Assert.Equal(BattleOutcome.Victorious, result.HandOutcome);
        Assert.NotEqual(BattleOutcome.Victorious, result.CollectiveOutcome);
    }

    /// <summary>Who is on the field at the start, by the numbers of the campaign.</summary>
    private static List<int> Start(CampaignFight fight, Side side) => fight.Ships.Where((u, i) => u.Side == side && !fight.Scene.Ships[i].Waits).Select(u => u.ObjectId).ToList();

    // m7-campaign-battles CB4: the eight strongest start, as hurt as they are, and no troop ship among them; the others wait, strongest first and the troop ship last, and do as the rest of their side when
    // they never came
    [Fact]
    public void CB4_TheEightStrongestStart()
    {
        var weak = Unit("Mandate", 0, 0.05); var bond = Unit("Bond"); var writs = Enumerable.Range(0, 3).Select(_ => Unit("Writ")).ToArray();
        var big = Enumerable.Range(0, 6).Select(_ => Unit("Mandate")).ToArray();
        var fight = CampaignFight.Of(Force(big.Concat(writs).Append(bond).Append(weak).Append(Unit("Mule")).ToArray()), Places);
        var hand = Start(fight, Side.Hand);
        Assert.Equal(8, hand.Count);
        Assert.Equal(new[] { weak.ObjectId, bond.ObjectId }, fight.Ships.Where((_, i) => fight.Scene.Ships[i].Waits).Select(u => u.ObjectId).Skip(1));
        Assert.All(big, u => Assert.Contains(u.ObjectId, hand));
        Assert.DoesNotContain(bond.ObjectId, hand); Assert.DoesNotContain(weak.ObjectId, hand);
        var outcome = fight.Outcome(fight.Fight(AdmiralGrade.Easy));
        Assert.All(outcome.Units.Items.Where(u => u.Unit == bond.ObjectId || u.Unit == weak.ObjectId), u => Assert.Equal((false, null), (u.Left, u.Loss)));
        // with fewer than eight others the troop ship is in it
        Assert.Contains(bond.ObjectId, Start(CampaignFight.Of(Force(big[0], bond, Unit("Mule")), Places), Side.Hand));
    }

    // m7-campaign-battles CB56: a field kept the ninth in the Deep while the eight were destroyed: it flees, and is not in the same battle again the next day; without a jump drive it stays where it is
    [Theory]
    [InlineData(0, true)]
    [InlineData(4, false)]
    public void CB56_WhoWasShutOutFlees(int jumpHits, bool flees)
    {
        var dodgers = Enumerable.Range(0, 8).Select(_ => Unit("Dodger")).ToArray(); var ninth = Unit("Dodger", 0, 0.5);
        ninth.Hits[(int)SpaceSystem.Jump] = jumpHits;
        var fight = CampaignFight.Of(Force(dodgers.Append(ninth).Append(Unit("Mandate")).Append(Unit("Subpoena")).ToArray()), Places);
        var b = fight.Battle(); int ninthAt = fight.Ships.ToList().FindIndex(u => u.ObjectId == ninth.ObjectId);
        Assert.Equal(ShipFate.Waiting, b.Ships[ninthAt].Fate);
        b.Submit(SpaceOrder.Field(b.Ships.Single(x => x.Class.HasField).Id, FieldSwitch.On));
        for (int i = 0; i < 60; i++) b.Step();
        foreach (var x in b.Ships) if (x.Side == 1) x.Gone = true;
        b.Step();
        Assert.Equal((0, ShipFate.Waiting), (b.Result!.Winner, b.Ships[ninthAt].Fate));
        var after = fight.Outcome(b).Units.Items.Single(u => u.Unit == ninth.ObjectId);
        Assert.Equal((flees, null), (after.Left, after.Loss));
    }

    // m7-campaign-battles CB19: when one of the eight is lost the next one comes in its place, with its damage and its squadrons, and what becomes of it comes back; of those that never came nobody is hurt
    [Fact]
    public void CB19_TheRestComesOutOfTheDeep()
    {
        var dodgers = Enumerable.Range(0, 8).Select(_ => Unit("Dodger")).ToArray(); var ark = Unit("Ark", 0, 0.5); var ox = Unit("Ox", ark.ObjectId); var last = Unit("Mule");
        var force = Force(dodgers.Append(ark).Append(ox).Append(last).Append(Unit("Mandate")).Append(Unit("Decree")).Append(Unit("Writ")).ToArray());
        var fight = CampaignFight.Of(force, Places);
        // the Ark is worth more than a Dodger even with half its hull, so it starts and one of them waits
        Assert.Contains(ark.ObjectId, Start(fight, Side.Collective));
        int waits = fight.Scene.Ships.Select((s, i) => (s, i)).First(x => x.s.Waits).i;
        Assert.Equal((dodgers[7].ObjectId, true), (fight.Ships[waits].ObjectId, fight.Scene.Ships[^1].Waits));
        // the first is lost by our own hand: a computer that loses three at once runs, and then nobody comes any more (CB49)
        var b = fight.Battle(); int relief = b.Data.Params.ReliefTicks;
        b.Step(); b.Ships.First(s => s.Class.Name == "Dodger" && !s.Gone).Gone = true;
        for (int i = 0; i < relief; i++) { b.Step(); Assert.Equal(ShipFate.Waiting, b.Ships[waits].Fate); }
        for (int i = 0; i < 20; i++) b.Step();
        Assert.Equal(ShipFate.OnField, b.Ships[waits].Fate);
        b = fight.Fight(AdmiralGrade.Hard);
        var outcome = fight.Outcome(b);
        Assert.True(outcome.Fits(force));
        for (int i = 0; i < fight.Ships.Count; i++)
        {
            var after = outcome.Units.Items.Single(a => a.Unit == fight.Ships[i].ObjectId);
            Assert.Equal(b.Ships[i].Fate == ShipFate.Destroyed, after.Loss == UnitLossReason.Combat);
            if (b.Ships[i].Fate == ShipFate.Waiting) Assert.Equal((int)fight.Ships[i].Hull, after.Hull);
        }
    }

    // m7-campaign-battles CB27: the player says who comes next; who starts stays as it is, whoever is not named comes after, and the outcome belongs to the same battle
    [Fact]
    public void CB27_ThePlayerSaysWhoComesNext()
    {
        var rakes = Enumerable.Range(0, 8).Select(_ => Unit("Rake")).ToArray(); var wasp = Unit("Wasp"); var dodger = Unit("Dodger"); var mule = Unit("Mule");
        var force = Force(rakes.Append(wasp).Append(dodger).Append(mule).Append(Unit("Mandate")).ToArray());
        int[] Wait(CampaignFight f) => f.Ships.Where((_, i) => f.Scene.Ships[i].Waits).Select(u => u.ObjectId).ToArray();
        var asIs = CampaignFight.Of(force, Places); var strongest = Wait(asIs);
        Assert.Equal(mule.ObjectId, strongest[^1]);
        var other = CampaignFight.Of(force, Places, new[] { mule.ObjectId, rakes[0].ObjectId });
        Assert.Equal(new[] { mule.ObjectId, strongest[0], strongest[1] }, Wait(other));
        Assert.Equal(Start(asIs, Side.Collective), Start(other, Side.Collective));
        Assert.True(other.Outcome(other.Fight(AdmiralGrade.Easy)).Fits(asIs.Force));
    }

    // m7-campaign-battles CB20: a waiting ship that is set to leave never comes on the field: it is gone with those that left, though its side stays
    [Fact]
    public void CB20_WhoIsToLeaveDoesNotComeFirst()
    {
        var shy = Unit("Mule"); shy.Elusive = true;
        var fight = CampaignFight.Of(Force(Enumerable.Range(0, 8).Select(_ => Unit("Rake")).Append(shy).Append(Unit("Bond")).ToArray()), Places);
        Assert.DoesNotContain(shy.ObjectId, fight.Ships.Select(u => u.ObjectId));
        var after = fight.Outcome(fight.Fight(AdmiralGrade.Easy)).Units.Items;
        Assert.Equal((true, null), after.Where(a => a.Unit == shy.ObjectId).Select(a => (a.Left, a.Loss)).Single());
        Assert.Contains(after, a => a is { Left: false, Loss: null } && a.Unit != shy.ObjectId);
    }

    // m7-campaign-battles CB5: who was there first stands at the near end; nobody attacks when both came today; the planet's squadrons fly with their ships and go down again
    [Fact]
    public void CB5_WhoWasThereFirstDefends()
    {
        CampaignForce Meet(int defender) => Force(Unit("Mandate"), Unit("Sickle"), Unit("Sickle"), Unit("Rake")) with { Defender = defender };
        var held = CampaignFight.Of(Meet(0), Places);
        Assert.Equal((1, 0), (held.Scene.Attacker, held.Scene.FirstSide));
        Assert.Equal((0, 1), (CampaignFight.Of(Meet(1), Places).Scene is var s ? (s.Attacker, s.FirstSide) : default));
        Assert.Equal(-1, CampaignFight.Of(Meet(-1), Places).Scene.Attacker);
        Assert.Equal(new[] { "Sickle", "Sickle" }, held.Scene.Squadrons.Select(q => q.Class));
        Assert.All(held.Scene.Squadrons, q => Assert.Equal(-1, q.Carrier));
        var after = held.Outcome(held.Fight(AdmiralGrade.Normal));
        Assert.All(after.Units.Items.Where(u => u.Hits.Items.Count == 0 && u.Loss == null), u => Assert.Equal((0, false), (u.Carrier, u.Left)));
    }

    private static BattleWorld OverB(string wing, int squadrons, string[] foes, BattleRuleset rules = BattleRuleset.Space)
    {
        var w = World(1, rules);
        w.Fleets.SetOwner("A", Side.Collective); w.Fleets.SetOwner("B", Side.Hand);
        for (int i = 0; i < squadrons; i++) w.Eco.AddObject(Side.Hand, wing, "B");
        w.Fleets.AddFleet(Side.Collective, "raiders", foes, "B");
        w.Run();
        return w;
    }

    // m7-campaign-battles CB6: squadrons on the ground can do nothing to ships that are covered and stay there, whoever they are: a warship, or troop ships beside one with CIWS. The blockade begins although they are there
    [Theory]
    [InlineData("Wasp")]
    [InlineData("Rake", "Mule", "Mule")]
    [InlineData("Mule", "Mule")] // four CIWS guns: they cover each other
    public void CB6_SquadronsAloneStayOnTheGround(params string[] foes)
    {
        var w = OverB("Thresher", 6, foes);
        Assert.Empty(w.Events<BattleStarted>());
        Assert.Equal(0, w.Game.Rng.Draws);
        Assert.Equal(6, w.Fleets.BasedSquadrons("B", Side.Hand).Count());
        Assert.True(w.Fleets.IsBlockadedClassic("B"));
    }

    // m7-campaign-battles CB24: a troop ship that comes alone has nobody to cover it: two squadrons of bombers destroy it, a dogfighter or two only see it off, and none of them is lost. The day never waits for it
    [Theory]
    [InlineData("Thresher", 2, true)]
    [InlineData("Winnower", 2, true)]
    [InlineData("Gleaner", 1, false)]
    [InlineData("Sickle", 2, false)]
    public void CB24_ATroopShipThatComesAlone(string wing, int squadrons, bool destroyed)
    {
        var w = OverB(wing, squadrons, new[] { "Mule" });
        var end = w.Events<Praedra.Core.Battle.BattleEnded>().Single().Result;
        Assert.Equal((BattleOutcome.Victorious, 0, destroyed ? 1 : 0), (end.Hand, end.HandLosses, end.CollectiveLosses));
        Assert.Equal(!destroyed, w.Events<FleetRetreated>().Any(r => r.From == "B"));
        Assert.Equal(squadrons, w.Fleets.BasedSquadrons("B", Side.Hand).Count());
        Assert.False(w.Fleets.IsBlockadedClassic("B"));

        var asks = World(); asks.Fleets.SetOwner("B", Side.Hand); for (int i = 0; i < squadrons; i++) asks.Eco.AddObject(Side.Hand, wing, "B");
        asks.Fleet(Side.Collective, "B", "Mule", 1); asks.Battles.Asks = _ => true; asks.Run();
        Assert.False(asks.Game.Waits); Assert.NotEmpty(asks.Events<BattleStarted>());
    }

    // m7-campaign-battles CB25: the squadrons of a harvester without a guard fly for it: it stays, for a troop ship can do nothing to it
    [Fact]
    public void CB25_TheSquadronsOfAHarvester()
    {
        var h = new BattleUnit { ObjectId = Interlocked.Increment(ref _next), Side = Side.Hand, Class = Fleets.World.Ships.Value[EconomyModule.HarvesterClass], IsCapital = true, HullMax = 25_000, Hull = 25_000 };
        var wing = Enumerable.Range(0, 3).Select(_ => Unit("Thresher", h.ObjectId)).ToArray(); var mule = Unit("Mule");
        var fight = CampaignFight.Of(Force(wing.Append(h).Append(mule).ToArray()), Places);
        Assert.True(fight.SquadronsOnly);
        var after = fight.Outcome(fight.Fight(AdmiralGrade.Normal)).Units.Items.ToDictionary(u => u.Unit);
        Assert.Equal((25_000, false, null), (after[h.ObjectId].Hull, after[h.ObjectId].Left, after[h.ObjectId].Loss));
        Assert.All(wing, q => Assert.Equal((null, h.ObjectId), (after[q.ObjectId].Loss, after[q.ObjectId].Carrier)));
        Assert.Equal(UnitLossReason.Combat, after[mule.ObjectId].Loss);
    }

    // m7-campaign-battles CB26: at every place squadrons without a ship come out on the field and find the troop ship, whoever was there first; in the dark one of three may get away
    [Fact]
    public void CB26_TheyFindItEverywhere()
    {
        var odd = new List<string>();
        foreach (var system in SystemPlaces.Load(Path.Combine(TestData.RepoRoot, "data", "design")).GroupBy(p => p.Value).Select(g => g.First().Key))
        {
            int away = 0; string name = "";
            for (ulong dice = 1; dice <= 3; dice++)
            {
                var mule = Unit("Mule"); var fight = CampaignFight.Of(Force(Unit("Thresher"), Unit("Thresher"), Unit("Thresher"), mule) with { System = system, Defender = system.Length % 2, Seed = dice }, Places);
                Assert.All(fight.Scene.Squadrons, q => Assert.True(SpaceMath.Length(q.X, q.Y) < fight.Scene.RadiusMm));
                name = fight.Scene.Name;
                if (fight.Outcome(fight.Fight(AdmiralGrade.Normal)).Units.Items.Single(u => u.Unit == mule.ObjectId).Loss == null) away++;
            }
            if (away > 1) odd.Add($"{system}: {name} {away} of 3");
        }
        Assert.Empty(odd);
    }

    // m7-campaign-battles CB7: with nowhere to flee to nobody leaves, and who is given up on the field is lost; the jump counter is not touched
    [Fact]
    public void CB7_NowhereToFleeTo()
    {
        var mule = Unit("Mule"); var guard = Unit("Mandate");
        var f = Force(mule, guard) with { Trapped = ImmutableArray.Create(false, true) }; var fight = CampaignFight.Of(f, Places);
        var after = fight.Outcome(fight.Fight(AdmiralGrade.Normal));
        Assert.NotNull(after.Units.Items.Single(u => u.Unit == mule.ObjectId).Loss);
        // the same Mule gets away where there is somewhere to go
        fight = CampaignFight.Of(Force(Unit("Mule"), Unit("Mandate")), Places);
        Assert.Contains(fight.Outcome(fight.Fight(AdmiralGrade.Normal)).Units.Items, u => u.Left);
        // the stronger side is the trapped one: its counter comes back as it went in
        var held = Unit("Mandate"); f = Force(Unit("Mule"), held) with { Trapped = ImmutableArray.Create(true, false) }; fight = CampaignFight.Of(f, Places);
        Assert.Equal(new int[6], fight.Outcome(fight.Fight(AdmiralGrade.Normal)).Units.Items.Single(u => u.Unit == held.ObjectId).Hits.Items);
    }

    // m7-campaign-battles CB44: a Mule with nowhere to flee to among warships is lost, whoever works it out, also when its close-in guns could do something to the engines of one whose shield generator is dead:
    // that is no weapon to win with. Without this the same battle came back for 39 days (seed 4, Longquay)
    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void CB44_NoBattleComesBackEveryDay(int generatorHits)
    {
        var mule = Unit("Mule"); var f = Force(mule, Unit("Mandate", 0, 0.7, generatorHits), Unit("Decree"), Unit("Tender"), Unit("Bond II")) with { Trapped = ImmutableArray.Create(false, true), Defender = 0 };
        var fight = CampaignFight.Of(f, Places);
        Assert.Equal(1, fight.Scene.Runs);
        Assert.All(new[] { fight.AtOnce(), fight.Outcome(fight.Fight(AdmiralGrade.Normal)) }, o => Assert.NotNull(o.Units.Items.Single(u => u.Unit == mule.ObjectId).Loss));
    }

    // m7-campaign-battles CB8: a squadron whose ship is lost goes aboard another one with room, else down to the planet if it is theirs, else it is lost
    [Theory]
    [InlineData(true, -1, 1)]  // a second carrier with room
    [InlineData(false, 0, 2)]  // no carrier, but the planet
    [InlineData(false, -1, 3)] // neither
    public void CB8_ASquadronWithoutItsShip(bool other, int owner, int becomes)
    {
        // the Tender lets its squadrons out at once; the enemy wants nothing but the Tender, and pays for it
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var tender = Unit("Tender", 0, 0.33, 4, 0, 0, 3); var second = Unit("Tender"); var wing = new[] { Unit("Sickle", tender.ObjectId), Unit("Sickle", tender.ObjectId) };
            var hand = Enumerable.Repeat("Subpoena", 3).Select(c => Unit(c)).Append(tender).Concat(other ? new[] { second } : Array.Empty<BattleUnit>());
            var fight = CampaignFight.Of(Force(hand.Concat(wing).Append(Unit("Rake")).Append(Unit("Rake")).ToArray()) with { Seed = seed, Owner = owner }, Places);
            var b = fight.Battle(); int prey = Enumerable.Range(0, b.Ships.Count).Single(i => fight.Ships[i] == tender);
            var heads = new[] { fight.Admiral(0, AdmiralGrade.Normal), new SimpleEnemy(1) };
            b.Submit(SpaceOrder.Launch(prey));
            while (b.Result == null)
            {
                b.Step();
                for (int side = 0; side < 2; side++)
                    foreach (var o in heads[side].Think(b.View(side))) if (side == 0 && b.Ships.All(x => x.Id != o.Ship || x.Id != prey) || side == 1 && b.Ships[prey].Gone) b.Submit(o);
                if (!b.Ships[prey].Gone && b.Tick % 100 == 1) foreach (var rake in b.Ships.Where(x => x.Side == 1 && !x.Gone)) b.Submit(b.View(1).Ship(prey) != null ? SpaceOrder.Attack(rake.Id, prey) : SpaceOrder.Move(rake.Id, (b.Ships[prey].Motion.Xmm, b.Ships[prey].Motion.Ymm)));
            }
            var after = fight.Outcome(b).Units.Items.ToDictionary(u => u.Unit);
            if (after[tender.ObjectId].Loss == null || other && after[second.ObjectId].Loss != null) continue;
            foreach (var q in wing.Select(q => after[q.ObjectId]).Where(q => q.Loss != UnitLossReason.Combat))
            {
                Assert.Equal(becomes, q.Loss == UnitLossReason.NoBerth ? 3 : q.Carrier == 0 ? 2 : q.Carrier == second.ObjectId ? 1 : 0);
                return;
            }
        }
        Assert.Fail("In eight battles no squadron outlived its ship.");
    }

    // m7-campaign-battles CB9: hunted ships are met by the hunters right behind them, their drives hot
    [Fact]
    public void CB9_TheChaseBeginsInContact()
    {
        var scene = CampaignFight.Of(Force(Unit("Mandate"), Unit("Writ"), Unit("Rake")) with { Hunted = 1, Defender = 1 }, Places).Scene;
        Assert.Equal((1, 0, -1), (scene.HotSide, scene.Attacker, scene.Places));
        var hunter = scene.Ships.First(s => s.Class == "Mandate"); var rake = scene.Ships.Single(s => s.Class == "Rake");
        Assert.InRange(SpaceMath.Length(hunter.X - rake.X, hunter.Y - rake.Y), 1_500_000, 7_000_000);
    }

    // m7-campaign-battles CB10: who is far too weak leaves at once, and of a mixed side the fleets that are set to
    [Fact]
    public void CB10_WhoRuns()
    {
        HashSet<int> Leaving(CampaignFight fight, int side)
        {
            var b = fight.Battle(); b.Step();
            return fight.Admiral(side, AdmiralGrade.Normal).Think(b.View(side)).Where(o => o.Kind == SpaceOrderKind.Retreat).Select(o => fight.Ships[o.Ship].ObjectId).ToHashSet();
        }
        var wasps = new[] { Unit("Wasp"), Unit("Wasp") };
        var weak = CampaignFight.Of(Force(wasps.Append(Unit("Mandate")).Append(Unit("Mandate")).ToArray()), Places);
        Assert.Equal(wasps.Select(u => u.ObjectId).ToHashSet(), Leaving(weak, 1));
        Assert.Empty(Leaving(weak, 0));
        var sly = Unit("Writ"); sly.Elusive = true;
        Assert.Equal(new HashSet<int> { sly.ObjectId }, Leaving(CampaignFight.Of(Force(sly, Unit("Mandate"), Unit("Rake"), Unit("Rake")), Places), 0));
    }

    // m7-campaign-battles CB48: a side worth less than 60 of 100 runs at once, one worth more does not, and never the guard of a harvester. Its squadrons go at the enemy until the ships are through half their count, or
    // its fastest armed ship does when it has none; then they leave too
    [Fact]
    public void CB48_WhoRunsLeavesARearGuard()
    {
        CampaignFight Meet(params BattleUnit[] all) => CampaignFight.Of(Force(all) with { Defender = 0 }, Places);
        static long Worth(CampaignFight f, Side s) => f.Ships.Where(u => u.Side == s).Sum(u => (long)f.Data[u.Class.Name].Worth);
        (Withdrawal Head, Praedra.Core.SpaceBattle.SpaceBattle Ended, List<(int Tick, SpaceOrder Order)> Orders) Play(CampaignFight fight, int side)
        {
            var b = fight.Battle(); var heads = new[] { fight.Admiral(0, AdmiralGrade.Normal), fight.Admiral(1, AdmiralGrade.Normal) }; var told = new List<(int, SpaceOrder)>();
            while (b.Result == null)
            {
                b.Step();
                for (int s = 0; s < 2; s++) foreach (var o in heads[s].Think(b.View(s))) { b.Submit(o); if (s == side) told.Add((b.Tick, o)); }
            }
            return ((Withdrawal)heads[side], b, told);
        }
        // a Mandate, a Warrant and a Writ against three Rakes: 51 of 100. The Warrant covers the two others
        var weak = Meet(Unit("Rake"), Unit("Rake"), Unit("Rake"), Unit("Mandate"), Unit("Warrant"), Unit("Writ"));
        Assert.InRange(Worth(weak, Side.Hand) * 100 / Worth(weak, Side.Collective), 33, 59);
        var (head, ended, orders) = Play(weak, 0); int guard = head.Guard;
        Assert.True(head.Runs); Assert.False(head.WingsGuard); Assert.Equal("Warrant", weak.Ships[guard].Class.Name);
        Assert.Equal(2, orders.Count(o => o.Tick == 1 && o.Order.Kind == SpaceOrderKind.Retreat));
        Assert.Contains(orders, o => o.Order.Ship == guard && o.Order.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Move);
        if (ended.Ships[guard].Fate != ShipFate.Destroyed) Assert.Contains(orders, o => o.Order.Ship == guard && o.Order.Kind == SpaceOrderKind.Retreat);
        Assert.All(ended.Ships.Where(s => s.Side == 0 && s.Id != guard), s => Assert.NotEqual(ShipFate.Destroyed, s.Fate));
        // over 60 it stays; and whoever guards a harvester stays whatever comes
        Assert.DoesNotContain(Play(Meet(Unit("Rake"), Unit("Mandate")), 1).Orders, o => o.Tick == 1 && o.Order.Kind == SpaceOrderKind.Retreat);
        var guards = Meet(Unit("Rake"), Unit("Rake"), Unit("Rake"), Unit("Warrant"), Unit("Warrant"), Harvester()); Assert.IsNotType<Withdrawal>(guards.Admiral(0, AdmiralGrade.Normal));
        // every jump drive has to charge first, and the guard comes at the others for that time, even when it knows of nobody yet
        BattleUnit[] strong = Enumerable.Repeat("Mandate", 4).Append("Decree").Append("Decree").Append("Warrant").Append("Rake").Append("Rake").Append("Rake").Append("Dodger").Select(c => Unit(c)).ToArray();
        int charged = weak.Data.Params.ChargeTicks + weak.Data.Params.JumpTicks;
        var before = Play(Meet(strong), 1); Assert.Equal("Dodger", before.Ended.Ships[before.Head.Guard].Class.Name);
        Assert.Equal(3, before.Orders.Count(o => o.Tick == 1 && o.Order.Kind == SpaceOrderKind.Retreat)); Assert.Contains(before.Orders, o => o.Tick == 1 && o.Order.Kind == SpaceOrderKind.Move && o.Order.Ship == before.Head.Guard);
        Assert.All(before.Ended.Ships.Where(s => s.Side == 1 && s.Fate == ShipFate.Left), s => Assert.True(s.Tally.GoneAt >= charged));
        // the same with a Subpoena: its field holds them, so they turn and go for it, with everything that has guns; when it is gone they run again
        var held = Meet(strong.Take(5).Concat(strong.Skip(7)).Append(Unit("Subpoena", 0, 0.1)).ToArray()); int warder = Enumerable.Range(0, held.Ships.Count).Single(i => held.Ships[i].Class.Name == "Subpoena"); var kept = Play(held, 1);
        Assert.Equal(4, kept.Orders.Where(o => o.Order.Kind == SpaceOrderKind.Attack && o.Order.Target == warder).Select(o => o.Order.Ship).Distinct().Count());
        int freed = kept.Ended.Ships[warder].Tally.GoneAt; Assert.True(freed > 0); Assert.Contains(kept.Orders, o => o.Tick >= freed && o.Order.Kind == SpaceOrderKind.Retreat);
        // with squadrons those do it, and the ship they belong to gets most of them home
        var tender = Unit("Tender"); var wings = new[] { Unit("Sickle"), Unit("Sickle"), Unit("Thresher") }; foreach (var w in wings) w.Carrier = tender.ObjectId;
        var (carrier, flown, sent) = Play(Meet(wings.Append(tender).Append(Unit("Mandate")).Append(Unit("Rake")).Append(Unit("Rake")).Append(Unit("Rake")).ToArray()), 0);
        Assert.True(carrier.WingsGuard); Assert.Equal(-1, carrier.Guard);
        Assert.Contains(sent, o => o.Order.Ship >= flown.Ships.Count && o.Order.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Move);
        Assert.Contains(sent, o => o.Order.Ship >= flown.Ships.Count && o.Order.Kind == SpaceOrderKind.Recall);
    }

    // m7-campaign-battles CB60: the head that guards a harvester knows that it must stay, the raider's does not
    [Fact]
    public void CB60_TheGuardOfAHarvesterKnowsIt()
    {
        var fight = CampaignFight.Of(Force(Unit("Rake"), Unit("Rake"), Unit("Rake"), Unit("Warrant"), Unit("Warrant"), Harvester()) with { Defender = 0 }, Places);
        Assert.True(Assert.IsType<ComputerAdmiral>(fight.Admiral(0, AdmiralGrade.Normal)).Stays);
        Assert.IsType<Withdrawal>(fight.Admiral(1, AdmiralGrade.Normal));
        Assert.False(Assert.IsType<ComputerAdmiral>(SpaceFight.Head(fight.Scene, 1, AdmiralGrade.Normal, 7)).Stays);
    }

    // m7-campaign-battles CB61: no badly hurt big ship leaves the guard of a harvester while the others fight on: a Mandate and two Warrants against a Rake and a Grudge. Before, the Mandate went home with 36 to 39 of 100 of its hull, the
    // Rake destroyed the Warrants, and the harvester fell while the Mandate lived
    [Theory, InlineData(23760ul), InlineData(142545ul), InlineData(182140ul)]
    public void CB61_NoHurtShipLeavesTheGuardOfAHarvester(ulong seed)
    {
        var h = Harvester(); var force = Force(h, Unit("Mandate"), Unit("Warrant"), Unit("Warrant"), Unit("Rake"), Unit("Grudge")) with { Defender = 0, Seed = seed };
        var fight = CampaignFight.Of(force, Places); var b = fight.Fight(AdmiralGrade.Normal); var after = fight.Outcome(b).Units.Items;
        output.WriteLine($"{b.Tick / 10} s: {string.Join(", ", b.Ships.Select(s => $"{s.Class.Name} {s.Fate} {s.Hull * 100 / s.Class.HullMilli}"))}");
        Assert.Null(after.Single(a => a.Unit == h.ObjectId).Loss);
        Assert.DoesNotContain(b.Ships, s => s.Side == 0 && s.Fate == ShipFate.Left);
    }

    // m7-campaign-battles CB57: a field holds those who run, and they are on their way to where it comes from. It goes off: they go on, for it may come back. It goes off because its ship is gone: they run at once
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CB57_WhenTheShipOfTheFieldIsGoneTheyRunAtOnce(bool gone)
    {
        var fight = CampaignFight.Of(Force("Mandate Mandate Mandate Mandate Decree Decree Subpoena Rake Rake Rake Dodger".Split(' ').Select(c => Unit(c)).ToArray()) with { Defender = 0 }, Places);
        var b = fight.Battle(); int warder = b.Ships.Single(s => s.Class.HasField).Id; b.Submit(SpaceOrder.Field(warder, FieldSwitch.On)); var head = (Withdrawal)fight.Admiral(1, AdmiralGrade.Normal); SpaceView v;
        do { b.Step(); v = b.View(1); foreach (var o in head.Think(v)) b.Submit(o); }
        while (v.Trapped is not { Ship: -1 } || v.Ships.Count(s => s.Side == 1 && s.Order?.Kind == SpaceOrderKind.Move) < 4 || v.Tick % 10 != 1);
        Assert.True(head.Runs); Assert.Equal(-1, head.Jailer);
        var then = head.Think(v with { Tick = v.Tick + 10, Trapped = null, KnownGone = gone ? ImmutableArray.Create(warder) : ImmutableArray<int>.Empty });
        Assert.Equal(gone ? 3 : 0, then.Count(o => o.Kind == SpaceOrderKind.Retreat)); // the fastest covers them
    }

    // m7-campaign-battles CB55: one and the same battle at Charter has the same rules whoever leads it: a person from the screen, his Admiral in the day, or two computers; flown or on the sand table. The jump drives charge
    [Fact]
    public void CB55_TheSameRulesWhoeverLeads()
    {
        int charged = Places.Data.Params.ChargeTicks + Places.Data.Params.JumpTicks; var ends = new List<string>();
        foreach (bool person in new[] { true, false })
            foreach (var use in new[] { SpaceTableUse.Never, SpaceTableUse.Hopeless })
            {
                var w = new BattleWorld(new BattleParams { Ruleset = BattleRuleset.Space, SpaceTable = use }, 1, TestData.Synthetic(new[] { ("Charter", 0, 0), ("B", 100, 0) }, new[] { ("Charter", "B") }));
                w.Battles.SetControllers(handAi: !person, collectiveAi: true); w.Fleets.SetOwner("Charter", Side.Hand); w.Fleets.SetOwner("B", Side.Collective);
                w.Fleets.AddFleet(Side.Hand, "guard", new[] { "Mandate", "Mandate", "Mandate", "Mandate", "Decree", "Decree", "Warrant" }, "Charter"); w.Fleets.AddFleet(Side.Collective, "raid", new[] { "Rake", "Rake", "Rake", "Dodger" }, "Charter");
                CampaignFight? asked = null; Praedra.Core.SpaceBattle.SpaceBattle? flown = null; var fights = w.Battles.SpaceFighter!;
                w.Battles.Asks = f => { asked = f; return false; }; w.Battles.SpaceFighter = f => flown = fights(f);
                w.Run(); var end = w.Events<Praedra.Core.Battle.BattleEnded>().Single().Result;
                Assert.True(asked!.RunsAtOnce(1)); Assert.True(end.Seconds * 10 >= charged); Assert.Equal(use == SpaceTableUse.Never, flown != null);
                if (flown != null) Assert.True(First(flown) >= charged && First(asked.SeenBy(0).Fight(AdmiralGrade.Normal)) >= charged);
                ends.Add($"{use}: {end.Seconds} s, {end.HandLosses} and {end.CollectiveLosses} lost");
            }
        output.WriteLine(string.Join("; ", ends)); Assert.Equal(ends.Take(2), ends.Skip(2));
        static int First(Praedra.Core.SpaceBattle.SpaceBattle b) => b.Ships.Where(s => s.Side == 1 && s.Fate == ShipFate.Left).Min(s => s.Tally.GoneAt);
    }

    // m7-campaign-battles CB49: a fair fight is fought until a hull has been hit and one side is worth less than 75 of 100 of the other: then it leaves with everything, and more get away than when it stays
    [Fact]
    public void CB49_WhoIsLosingLeaves()
    {
        int away = 0, of = 0, ran = 0;
        for (ulong n = 1; n <= 12; n++)
        {
            var fight = CampaignFight.Of(Force(Unit("Mandate"), Unit("Warrant"), Unit("Writ"), Unit("Rake"), Unit("Rake"), Unit("Wasp")) with { Seed = n }, Places);
            var b = fight.Battle(); var heads = new[] { fight.Admiral(0, AdmiralGrade.Normal), fight.Admiral(1, AdmiralGrade.Normal) }; var went = new[] { -1, -1 }; bool hit = false;
            while (b.Result == null)
            {
                b.Step(); hit |= b.Ships.Any(s => s.Hull < s.Class.HullMilli);
                for (int s = 0; s < 2; s++) { foreach (var o in heads[s].Think(b.View(s))) b.Submit(o); if (went[s] < 0 && ((Withdrawal)heads[s]).Runs) { went[s] = b.Tick; Assert.True(hit); } }
            }
            for (int s = 0; s < 2; s++) if (went[s] >= 0) { ran++; of += b.Ships.Count(x => x.Side == s); away += b.Ships.Count(x => x.Side == s && x.Fate is ShipFate.Left or ShipFate.GotAway); }
        }
        output.WriteLine($"{ran} sides ran in 12 battles, {away} of their {of} ships got away");
        Assert.InRange(ran, 6, 24); Assert.InRange(away * 100 / of, 20, 100);
    }

    // m7-campaign-battles CB11: wherever eight big ships meet eight others, there is room for them, or they meet in The Shallows
    [Fact]
    public void CB11_RoomAtEveryPlace()
    {
        var odd = new List<string>();
        foreach (var system in SystemPlaces.Load(Path.Combine(TestData.RepoRoot, "data", "design")).GroupBy(p => p.Value).Select(g => g.First().Key))
        {
            var units = Enumerable.Repeat("Mandate", 6).Append("Tender").Append("Tender").Concat(Enumerable.Repeat("Homeward", 6)).Append("Ark").Append("Ark").Select(c => Unit(c)).ToArray();
            var scene = CampaignFight.Of(Force(units) with { System = system, Defender = 0 }, Places).Scene;
            Assert.Equal(16, scene.Ships.Length);
            if (scene.Name != Places.At(system, false).Id) odd.Add($"{system}: {Places.At(system, false).Id}");
        }
        Assert.Empty(odd);
    }

    // m7-campaign-battles CB12: a game saved in the middle goes on the same, with the ruleset it was begun with
    [Fact]
    public void CB12_SavedInTheMiddle()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 6, Preset = StartPreset.MedA, Settings = new GameSettings { Battle = new BattleParams { Ruleset = BattleRuleset.Space } } });
        string sys = host.HqSystem!;
        host.Fleets.AddFleet(Side.Hand, "raid", new[] { "Mandate", "Writ" }, sys); host.Fleets.AddFleet(Side.Collective, "guard", new[] { "Rake", "Rake", "Wasp" }, sys);
        var twin = GameHost.Load(host.SaveWithSettings());
        Assert.Equal(BattleRuleset.Space, twin.Battles.Params.Ruleset);
        for (int i = 0; i < 3; i++) { host.Game.Step(); twin.Game.Step(); }
        Assert.NotEmpty(host.Game.Events.OfType<Praedra.Core.Battle.BattleEnded>());
        Assert.Equal(GameSave.StateHash(host.Game), GameSave.StateHash(twin.Game));
    }

    // m7-campaign-battles CB17: the harvester never comes on the field: its guard fights, and it stands or falls with them; its own squadrons fly with the guard
    [Fact]
    public void CB17_TheHarvesterAndItsGuard()
    {
        (CampaignForce Force, CampaignFight Fight, CampaignOutcome Outcome, BattleUnit Harvester, BattleUnit Aboard) Fought(string guard, params string[] foes)
        {
            var h = Harvester(); var aboard = Unit("Sickle", h.ObjectId);
            var f = Force(new[] { h, Unit(guard), aboard }.Concat(foes.Select(c => Unit(c))).ToArray()); var fight = CampaignFight.Of(f, Places);
            return (f, fight, fight.Outcome(fight.Fight(AdmiralGrade.Normal)), h, aboard);
        }
        var won = Fought("Mandate", "Mule");
        Assert.Equal(new[] { "Mandate", "Mule" }, won.Fight.Scene.Ships.Select(s => s.Class));
        Assert.Equal(-1, Assert.Single(won.Fight.Scene.Squadrons).Carrier);
        Assert.Equal(won.Harvester.ObjectId, Assert.Single(won.Fight.Squadrons).Carrier); // by this the screen calls it "from the harvester" and not "from" the world below
        UnitAfter Of(CampaignOutcome o, BattleUnit u) => o.Units.Items.Single(a => a.Unit == u.ObjectId);
        Assert.Equal((25_000, false, null), (Of(won.Outcome, won.Harvester).Hull, Of(won.Outcome, won.Harvester).Left, Of(won.Outcome, won.Harvester).Loss));
        Assert.Equal(won.Harvester.ObjectId, Of(won.Outcome, won.Aboard).Carrier);
        var lost = Fought("Bond", "Rake", "Rake"); // the Bond runs or dies: either way nobody is left with the harvester
        Assert.Equal(UnitLossReason.Combat, Of(lost.Outcome, lost.Harvester).Loss);
        Assert.Equal(BattleOutcome.Victorious, lost.Outcome.Write(lost.Force).CollectiveOutcome);
    }

    // m7-campaign-battles CB18: without a guard there is no battle: an enemy warship destroys it, a troop ship does nothing to it
    [Theory]
    [InlineData("Wasp", true)]
    [InlineData("Mule", false)]
    public void CB18_TheHarvesterAlone(string foe, bool lost)
    {
        var w = World();
        w.Fleets.SetOwner("B", Side.Hand);
        w.Fleets.AddFleet(Side.Hand, "harvester", new[] { EconomyModule.HarvesterClass }, "B"); w.Fleets.AddFleet(Side.Collective, "foe", new[] { foe }, "B");
        w.Run();
        Assert.Equal(lost ? 1 : 0, w.Events<UnitDestroyed>().Count);
        Assert.Equal(lost ? 1 : 0, w.Events<Praedra.Core.Battle.BattleEnded>().Count(e => e.Result is { Hand: BattleOutcome.Annihilated, Collective: BattleOutcome.Victorious, Seconds: 0 }));
        Assert.Equal(lost ? 1 : 0, w.Game.Rng.Draws);
    }

    // m7-campaign-battles CB30: a battle that one side only runs from is worked out on the sand table; with the switch at Never it is flown. Both know every unit, and neither gives a hull point back
    [Theory]
    [InlineData(SpaceTableUse.Never, 1)]
    [InlineData(SpaceTableUse.Hopeless, 0)]
    public void CB30_AHopelessBattleIsNotFlown(SpaceTableUse use, int flown)
    {
        var w = new BattleWorld(new BattleParams { Ruleset = BattleRuleset.Space, SpaceTable = use });
        w.Fleets.SetOwner("A", Side.Collective); w.Fleets.SetOwner("B", Side.Hand);
        w.Fleets.AddFleet(Side.Collective, "lost", new[] { "Wasp" }, "B"); w.Fleets.AddFleet(Side.Hand, "guard", new[] { "Mandate", "Mandate", "Writ" }, "B");
        int fought = 0; var fly = w.Battles.SpaceFighter; w.Battles.SpaceFighter = f => { fought++; return fly(f); };
        w.Run();
        Assert.Equal(flown, fought);
        Assert.NotEqual(BattleOutcome.Victorious, w.Events<Praedra.Core.Battle.BattleEnded>().Single().Result.Collective);
        Assert.Equal(1, w.Game.Rng.Draws);
    }

    // m7-campaign-battles CB31: whatever meets, what the table makes of it is an outcome that could have been: every unit once, hull and counters in their bounds, a squadron on a ship that is there
    [Fact]
    public void CB31_TheTablesOutcomeFits()
    {
        var kinds = Places.Data.Classes.Where(c => c.Fighter == null).OrderBy(c => c.Name, StringComparer.Ordinal).ToList(); var wings = Places.Data.Classes.Where(c => c.Fighter != null).OrderBy(c => c.Name, StringComparer.Ordinal).ToList();
        var rng = new GameRng(3); int gone = 0;
        for (int n = 0; n < 60; n++)
        {
            var units = new List<BattleUnit>();
            for (int side = 0; side < 2; side++)
            {
                var own = kinds.Where(c => c.Side == side).ToList(); var fly = wings.Where(c => c.Side == side).ToList();
                for (int i = rng.NextInt(1, 6); i > 0; i--)
                {
                    var ship = Unit(own[rng.NextInt(0, own.Count - 1)].Name, 0, rng.NextInt(20, 100) / 100.0, rng.NextInt(0, 2), rng.NextInt(0, 2), rng.NextInt(0, 2), rng.NextInt(0, 2), rng.NextInt(0, 4));
                    units.Add(ship); if (rng.NextInt(0, 2) == 0) units.Add(Unit(fly[rng.NextInt(0, fly.Count - 1)].Name, ship.ObjectId));
                }
            }
            var force = Force(units.ToArray()) with { Seed = (ulong)n, Trapped = ImmutableArray.Create(n % 5 == 0, n % 7 == 0) };
            if (CampaignFight.Unguarded(force, Places.Data) != null) continue;
            var outcome = CampaignFight.Of(force, Places).AtOnce();
            Assert.True(outcome.Fits(force), $"{n}");
            gone += outcome.Units.Items.Count(a => a.Loss != null);
        }
        Assert.True(gone > 60, $"{gone}");
    }

    // m7-campaign-battles CB32: which battles go to the table: those one side only runs from, unless a chase has caught it; all; or none
    [Fact]
    public void CB32_WhichBattlesGoToTheTable()
    {
        var weak = CampaignFight.Of(Force(Unit("Wasp"), Unit("Mandate"), Unit("Mandate")), Places); var even = CampaignFight.Of(Force(Unit("Rake"), Unit("Mandate")), Places);
        var caught = CampaignFight.Of(Force(Unit("Wasp"), Unit("Mandate"), Unit("Mandate")) with { Hunted = 1 }, Places);
        bool[] Table(SpaceTableUse use) => new[] { weak, even, caught }.Select(f => f.IsForTable(use)).ToArray();
        Assert.Equal(new[] { false, false, false }, Table(SpaceTableUse.Never));
        Assert.Equal(new[] { true, false, false }, Table(SpaceTableUse.Hopeless));
        Assert.Equal(new[] { true, true, true }, Table(SpaceTableUse.Always));
        Assert.Equal(SpaceTableUse.Hopeless, new BattleParams().SpaceTable);
    }

    // m7-campaign-battles CB33: whoever has nothing that can hurt an enemy starts 5 km from the nearest enemy that can, whether it arrives or lies there; so do small warships alone, whose guns stop at a shield
    [Theory]
    [InlineData("Bond", "Rake+Wasp*2", 0)]
    [InlineData("Bond", "Rake+Wasp*2", 1)]
    [InlineData("Bond*2+Bond II", "Homeward*3+Rake*2+Wasp*3", 1)]
    [InlineData("Mandate*2+Writ", "Mule", 0)]
    [InlineData("Mandate*2+Writ", "Mule*2", 1)]
    [InlineData("Mandate*2+Writ", "Mule*2", -1)]
    [InlineData("Mandate*2+Writ", "Wasp*2", 0)]
    public void CB33_AloneAmongEnemies(string hand, string collective, int defender)
    {
        int lone = hand.StartsWith("Bond") ? 0 : 1;
        foreach (string system in SystemPlaces.Load(Path.Combine(TestData.RepoRoot, "data", "design")).GroupBy(p => p.Value.Place).Select(g => g.First().Key))
        {
            var fight = CampaignFight.Of(Force(new[] { hand, collective }.SelectMany(f => SpaceFleet.Parse(f).Ships).Select(s => Unit(s.Class)).ToArray()) with { System = system, Defender = defender }, Places);
            Assert.Equal((lone, -1, defender < 0 ? -1 : 1 - defender), (fight.Scene.Runs, fight.Scene.Places, fight.Scene.Attacker));
            var b = fight.Battle(); var own = b.Ships.Where(s => s.Side == lone).ToList(); var armed = b.Ships.Where(s => s.Side != lone && own.Any(o => b.CanHurt(s, o, false)));
            Assert.InRange(armed.Min(f => own.Min(o => SpaceMath.Length(f.Motion.Xmm - o.Motion.Xmm, f.Motion.Ymm - o.Motion.Ymm))) / 1000, 4_500, 5_500);
            Assert.Equal(own.Count, fight.Admiral(lone, AdmiralGrade.Normal).Think(Ticked(b).View(lone)).Count(o => o.Kind == SpaceOrderKind.Retreat));
            Assert.True(fight.IsForTable(SpaceTableUse.Hopeless));
        }
        static Praedra.Core.SpaceBattle.SpaceBattle Ticked(Praedra.Core.SpaceBattle.SpaceBattle b) { b.Step(); return b; }
    }

    // m7-campaign-battles CB59: the number draws where a lone ship is met, also where no line tried has room enough: at The Ice Ring 35 of 40 were met at the same two spots, now 9
    [Fact]
    public void CB59_NotAllAtOneSpot()
    {
        string there = SystemPlaces.Load(Path.Combine(TestData.RepoRoot, "data", "design")).First(p => p.Value.Place == "icering").Key;
        var meet = Enumerable.Range(1, 40).Select(n => CampaignFight.Of(Force(Unit("Mule"), Unit("Mandate")) with { System = there, Defender = 1, Seed = (ulong)n }, Places).Scene.Ships)
            .Select(s => (Lone: s.Single(x => x.Class == "Mule"), Armed: s.Single(x => x.Class == "Mandate"))).ToList();
        static bool Near(SpaceStart a, SpaceStart b) => SpaceMath.Length(a.X - b.X, a.Y - b.Y) < 1_000_000;
        Assert.InRange(meet.Max(a => meet.Count(b => Near(a.Lone, b.Lone) && Near(a.Armed, b.Armed))), 1, 15);
    }

    // m7-campaign-battles CB45: any two ships make a battle, whole, without a generator or without a gun, with squadrons and without, also where nothing but the squadrons of one can hurt the other
    [Fact]
    public void CB45_AnyTwoShipsMakeABattle()
    {
        var classes = Places.Data.Classes.Where(c => c.Fighter == null).ToList(); int runs = 0;
        foreach (var hand in classes.Where(c => c.Side == 0))
            foreach (var collective in classes.Where(c => c.Side == 1))
                for (int k = 0; k < 9; k++)
                {
                    BattleUnit Hurt(SpaceClass c, int how) => how switch { 0 => Unit(c.Name), 1 => Unit(c.Name, 0, 1, 4), _ => Unit(c.Name, 0, 1, 0, 4) };
                    var a = Hurt(hand, k / 3); var b = Hurt(collective, k % 3); var there = new List<BattleUnit> { a, b };
                    if (hand.Hangar > 0) there.Add(Unit("Thresher", a.ObjectId)); if (collective.Hangar > 0) there.Add(Unit("Ox", b.ObjectId));
                    if (CampaignFight.Of(Force(there.ToArray()) with { Defender = k % 2 }, Places).Scene.Runs >= 0) runs++;
                }
        Assert.True(runs > 100, $"{runs}");
    }

    // m7-campaign-battles CB34: whoever had no weapon to begin with does not get away by lying there; and with nobody armed, or both, the battle starts as it did
    [Fact]
    public void CB34_LyingThereIsNoWayOut()
    {
        var alone = CampaignFight.Of(Force(Unit("Bond"), Unit("Rake")), Places).Battle();
        while (alone.Tick < 1_000) alone.Step(); // nobody leads anybody
        Assert.Null(alone.Result);
        Assert.Equal((0, true), (SpaceRecord.Of(alone.Record.Lines()).Runs, alone.Scene.Runs == 0)); // and a record of it knows
        Assert.Equal(-1, CampaignFight.Of(Force(Unit("Bond"), Unit("Mule")), Places).Scene.Runs);
        Assert.Equal(-1, CampaignFight.Of(Force(Unit("Mandate"), Unit("Rake")), Places).Scene.Runs);
    }

    /// <summary>Seven meetings of an unarmed fleet with an armed one at each of the twelve places.</summary>
    private static List<CampaignForce> Lone() => Lone(Twelve);
    /// <summary>The places CB35 was counted at, in that order, for the number of a meeting is its place in the row. A place that comes later answers for itself (<see cref="CB35_AndAtEveryPlaceThatCameSince"/>).</summary>
    private static readonly string[] Twelve = { "rings", "storm", "night", "belt", "shallows", "moon", "ice", "veil", "graveyard", "charter", "yard", "harvested" };
    private static List<CampaignForce> Lone(params string[] at)
    {
        var first = SystemPlaces.Load(Path.Combine(TestData.RepoRoot, "data", "design")).GroupBy(p => p.Value.Place).ToDictionary(g => g.Key, g => g.First().Key); var places = at.Select(p => first[p]).ToList();
        var pairs = new[] { "Mule+Mandate", "Mule+Decree+Writ", "Mule+Mandate+Statute+Writ*2", "Barge+Mandate+Writ", "Bond+Rake+Wasp*2", "Bond+Homeward+Rake+Dodger*2", "Bond II+Rake" };
        return pairs.SelectMany(f => places.Select(p => (f, p))).Select((k, i) => Force(SpaceFleet.Parse(k.f).Ships.Select(s => Unit(s.Class)).ToArray()) with { System = k.p, Seed = (ulong)i + 1, Defender = i % 2 }).ToList();
    }

    // m7-campaign-battles CB35: of the unarmed ships that meet a warship about two in three are destroyed and one gets away: on the table, over ten numbers each
    [Fact]
    public void CB35_TwoInThreeAreCaught()
    {
        int lost = Lone().Sum(f => Enumerable.Range(1, 10).Count(n => CampaignFight.Of(f with { Seed = f.Seed + 1_000UL * (ulong)n }, Places).AtOnce().Units.Items.Any(u => u.Loss != null)));
        Assert.InRange(lost * 100 / 840, 55, 78);
    }

    // m7-campaign-battles CB35: the same share at every place that has come since, each for itself: seven meetings, sixty numbers each, so that chance alone does not make it red
    [Fact]
    public void CB35_AndAtEveryPlaceThatCameSince()
    {
        var since = SystemPlaces.Load(Path.Combine(TestData.RepoRoot, "data", "design")).Values.Select(p => p.Place).Distinct().Except(Twelve).Order(StringComparer.Ordinal).ToArray();
        var shares = since.Select(place => (Place: place, Lost: Lone(place).SelectMany(f => Enumerable.Range(1, 60).Select(n => f with { Seed = f.Seed + 1_000UL * (ulong)n })).AsParallel().Count(f => CampaignFight.Of(f, Places).AtOnce().Units.Items.Any(u => u.Loss != null)) * 100 / 420)).ToArray();
        Assert.True(shares.All(s => s.Lost is >= 55 and <= 78), string.Join(", ", shares.Select(s => $"{s.Place}: {s.Lost} of 100")));
    }

    // m7-campaign-battles CB35: and in earnest, each of the eighty-four once
    [Fact, Trait("Category", "Play")]
    public void CB35_TwoInThreeAreCaughtInEarnest()
    {
        int lost = 0; var endless = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(Lone(), f =>
        {
            var fight = CampaignFight.Of(f, Places); var b = fight.Fight(AdmiralGrade.Normal);
            if (b.Ships.Any(s => s.Fate == ShipFate.Destroyed)) Interlocked.Increment(ref lost);
            if (b.Result!.Reason == SpaceEndReason.Cap) endless.Add(f.System);
        });
        Assert.Empty(endless);
        Assert.InRange(lost, 47, 66); // the same share as when there were ninety-one: 55 to 78 of 100
    }

    private static CampaignBrief Brief(CampaignForce force, Side side, CampaignKnows? knows = null) => CampaignBrief.Of(CampaignFight.Of(force, Places), Places, side, knows ?? CampaignKnows.Nothing, c => Fleets.World.Ships.Value.TryGetValue(c, out var k) ? k : null);
    private static CampaignKnows SeenThere(params (string Class, int Count)[] seen)
    {
        SortedDictionary<string, int> Of(bool ship) => new(seen.Where(s => (!Places.Data.Has(s.Class) || Places.Data[s.Class].Fighter == null) == ship).ToDictionary(s => s.Class, s => s.Count));
        return new CampaignKnows(Of(true), Of(false), false, false);
    }

    // m7-campaign-battles CB40: who is come upon sees all that come out, but not that more wait; who comes knows only what it saw there before, and not whether they have an Admiral
    [Fact]
    public void CB40_TheCardTellsOnlyWhatOneCanKnow()
    {
        var force = Force(Enumerable.Range(0, 10).Select(_ => Unit("Rake")).Append(Unit("Mandate")).Append(Unit("Writ")).Append(Unit("Bond")).ToArray()) with { Defender = 0, Leadership = ImmutableArray.Create(-1, 60) };
        var home = Brief(force, Side.Hand);
        Assert.Equal((8, 3, 0, false, true), (home.Theirs.Count, home.Own.Count, home.Waiting.Count, home.HasAdmiral, home.EnemyHasAdmiral));
        var comes = Brief(force, Side.Collective);
        Assert.Equal((0, 8, 2, true, null, null), (comes.Theirs.Count, comes.Own.Count, comes.Waiting.Count, comes.HasAdmiral, comes.EnemyHasAdmiral, comes.Play(0, AdmiralGrade.Normal)));
        Assert.Equal(BattleMatters.Unknown, comes.Matters);
        comes = Brief(force, Side.Collective, SeenThere(("Writ", 1), ("Mandate", 2), ("Sickle", 3)));
        Assert.Equal(new[] { "Mandate", "Mandate", "Writ" }, comes.Theirs.Select(u => u.Class.Name));
        Assert.All(comes.Theirs, u => Assert.True(u.ObjectId < 0 && u.Hull == u.HullMax));
        // all that it saw, also more than eight, the strongest first and with their squadrons, whatever their names are; a harvester is no ship of the battle, but its squadrons are
        comes = Brief(force, Side.Collective, SeenThere(("Bond", 9), ("Warrant", 1), ("Mandate", 1), (EconomyModule.HarvesterClass, 1), ("Sickle", 8)));
        Assert.Equal(new[] { "Mandate", "Warrant" }, comes.Theirs.Take(2).Select(u => u.Class.Name));
        Assert.Equal(11, comes.Theirs.Count);
    }

    // m7-campaign-battles CB41: "wins about 6 of 10" is played with what this side knows: scouts that are wrong make it wrong; the real battle stays as it is; a chase says how many are likely caught
    [Fact]
    public void CB41_TheForecastIsAsWrongAsTheScouts()
    {
        var force = Force(Unit("Rake"), Unit("Rake"), Unit("Mandate"), Unit("Mandate"), Unit("Mandate"), Unit("Mandate")) with { Defender = 0 };
        static CampaignForecast All(CampaignBrief b) => CampaignForecast.Of(Enumerable.Range(0, CampaignBrief.Plays).AsParallel().AsOrdered().Select(i => b.Play(i, AdmiralGrade.Normal)!).ToList())!;
        static int Forecast(CampaignBrief b) => All(b).WinsOfTen;
        int home = Forecast(Brief(force, Side.Hand));
        Assert.InRange(home, 8, 10);
        int Hopes(params (string, int)[] seen) => Forecast(Brief(force, Side.Collective, SeenThere(seen)));
        Assert.InRange(Hopes(("Mandate", 4)), 0, 2);
        Assert.InRange(Hopes(("Writ", 1)), 8, 10);
        Assert.Equal(home, Forecast(Brief(force, Side.Hand)));
        Assert.Equal(6, Brief(force, Side.Collective, SeenThere(("Writ", 1))).Fight.Scene.Ships.Length);
        // a chase: both know the same, so what the hunter is likely to catch is what the hunted is likely to lose
        var chase = Force(Unit("Bond"), Unit("Writ"), Unit("Rake"), Unit("Rake"), Unit("Wasp")) with { Hunted = 0, Defender = -1 };
        var (hunter, hunted) = (All(Brief(chase, Side.Collective)), All(Brief(chase, Side.Hand)));
        Assert.Equal((hunter.Killed, hunter.Lost), (hunted.Lost, hunted.Killed));
        Assert.InRange(hunter.Killed, 1, 2);
        static CampaignForecast Sum(params (int P, int K, int L)[] t) => CampaignForecast.Of(t.Select(x => new CampaignTrial(x.P, x.K, x.L)).ToList())!;
        Assert.Equal(new CampaignForecast(6, 2, 1), Sum((2, 3, 0), (2, 3, 0), (2, 2, 1), (0, 0, 1), (0, 1, 1)));
        Assert.Null(CampaignForecast.Of(Array.Empty<CampaignTrial>()));
        Assert.Equal((0, 5, 10), (Sum((0, 0, 4)).WinsOfTen, Sum((1, 0, 0), (1, 0, 0)).WinsOfTen, Sum((2, 0, 0)).WinsOfTen));
    }

    // m7-campaign-battles CB42: when the player is asked: a chase, a leader, a seat, a harvester, troop ships to save, a fair fight, an enemy nobody has seen; not a sure thing
    [Fact]
    public void CB42_WhenThePlayerIsAsked()
    {
        BattleUnit[] Ships(params string[] all) => all.Select(c => Unit(c)).ToArray();
        CampaignForce Home(params string[] all) => Force(Ships(all)) with { Defender = 0 };
        Assert.Equal(BattleMatters.Fair, Brief(Home("Mandate", "Writ", "Rake", "Wasp"), Side.Hand).Matters);
        var sure = Home("Mandate", "Writ", "Rake"); // one ship, worth 73 of 100
        Assert.Null(Brief(sure, Side.Hand).Matters);
        Assert.Equal((true, false, false), (Brief(sure, Side.Hand).Asked(AskBefore.Always), Brief(sure, Side.Hand).Asked(AskBefore.WhenItMatters), Brief(sure, Side.Hand).Asked(AskBefore.Never)));
        Assert.Equal(BattleMatters.Leader, Brief(sure, Side.Hand, CampaignKnows.Nothing with { Leader = true }).Matters);
        Assert.Equal(BattleMatters.Seat, Brief(sure, Side.Hand, CampaignKnows.Nothing with { Seat = true }).Matters);
        Assert.Equal(BattleMatters.Chase, Brief(sure with { Hunted = 1 }, Side.Hand).Matters);
        Assert.Equal(BattleMatters.Chase, Brief(sure with { Hunted = 1 }, Side.Collective).Matters);
        // they are worth 41 of 100 and will run: that is no fair fight, and the card may say so (CB50). To the others it is one that their own Admiral would run from. Where nobody can flee to nobody runs
        var strong = Brief(Home("Mandate", "Mandate", "Rake", "Mule"), Side.Hand); Assert.Equal((null, true, false), (strong.Matters, strong.TheyRun, strong.AdmiralRuns));
        Assert.Null(Brief(Home("Mandate", "Mandate", "Rake", "Mule"), Side.Hand, CampaignKnows.Nothing with { Leader = true, Seat = true }).Matters);
        Assert.Equal(BattleMatters.Leader, Brief(Home("Mandate", "Mandate", "Subpoena", "Rake", "Mule"), Side.Hand, CampaignKnows.Nothing with { Leader = true }).Matters); // but it can hold them
        // a Subpoena that waits in the Deep comes only when a ship is lost: it holds nobody, and the card does not promise it
        var late = Brief(Home(Enumerable.Repeat("Mandate", 8).Append("Subpoena").Append("Rake").Append("Rake").ToArray()), Side.Hand, CampaignKnows.Nothing with { Leader = true });
        Assert.Equal("Subpoena", late.Waiting.Single().Class.Name); Assert.Null(late.Holder); Assert.True(late.TheyRun); Assert.Null(late.Matters);
        Assert.Null(Brief(Home("Mandate", "Mandate", "Mule"), Side.Hand, CampaignKnows.Nothing with { Leader = true }).Matters); // unarmed, and nothing else to decide than whether to shoot
        var small = Brief(Home("Mandate", "Mandate", "Rake", "Mule"), Side.Collective, SeenThere(("Mandate", 2))); Assert.Equal((false, true), (small.TheyRun, small.AdmiralRuns));
        var shut = Brief(Home("Mandate", "Mandate", "Rake", "Mule") with { Trapped = ImmutableArray.Create(false, true) }, Side.Hand); Assert.False(shut.TheyRun);
        var fair = Brief(Home("Mandate", "Writ", "Rake", "Wasp"), Side.Hand); Assert.False(fair.TheyRun || fair.AdmiralRuns);
        var lone = Home("Bond", "Rake", "Rake"); var run = Brief(lone, Side.Hand);
        Assert.Equal((BattleMatters.CanSaveSomething, 0), (run.Matters, run.Runs));
        Assert.Null(Brief(lone with { Trapped = ImmutableArray.Create(true, false) }, Side.Hand).Matters);
        // two troop ships that meet can do nothing to each other
        var look = Brief(Home("Bond", "Bond", "Mule", "Mule"), Side.Hand); Assert.True(look.Fight.Harmless); Assert.False(look.Asked(AskBefore.Always) || look.Asked(AskBefore.WhenItMatters));
        var planet = Brief(Force(Unit("Thresher"), Unit("Bond")) with { Defender = 1 }, Side.Hand); // squadrons alone never ask: nobody to lead
        Assert.False(planet.Asked(AskBefore.Always));
    }

    // m7-campaign-battles CB43: in a whole game the host knows the leaders with the fleet, the capital, and what was seen there
    [Fact]
    public void CB43_TheHostKnows()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 6, Preset = StartPreset.MedA, Settings = new GameSettings { Battle = new BattleParams { Ruleset = BattleRuleset.Space } } });
        string sys = host.HqSystem!;
        host.Fleets.AddFleet(Side.Hand, "raid", new[] { "Mandate", "Writ" }, sys); host.Fleets.AddFleet(Side.Collective, "guard", new[] { "Rake", "Rake", "Wasp" }, sys);
        CampaignBrief? hand = null, collective = null;
        host.Battles.Asks = f => { if (f.Force.System == sys) (hand, collective) = (host.Battles.Brief(f, Side.Hand), host.Battles.Brief(f, Side.Collective)); return false; };
        host.Game.Step();
        Assert.Equal(BattleMatters.Seat, collective!.Matters);
        Assert.NotEqual(BattleMatters.Seat, hand!.Matters);
        Assert.NotEmpty(collective.Theirs);
    }

    // m7-campaign-battles CB46: a fleet that comes sees who is there before the day's battle, but the card tells what its side knew that morning: nobody, or whom it had seen there, and when
    [Fact]
    public void CB46_WhoComesKnowsWhatItKnewThatMorning()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 6, Preset = StartPreset.MedA, Settings = new GameSettings { Battle = new BattleParams { Ruleset = BattleRuleset.Space } } });
        var galaxy = host.Data.Galaxy; var state = host.Game.State;
        CampaignBrief? Come(string at, Side comes)
        {
            var goal = galaxy.Systems.First(x => x.Name == at);
            string from = galaxy.Systems.Where(x => x.Name != at && !state.Fleets.Values.Any(f => f.At == x.Name)).OrderBy(x => (long)(x.MapX - goal.MapX) * (x.MapX - goal.MapX) + (long)(x.MapY - goal.MapY) * (x.MapY - goal.MapY)).ThenBy(x => x.Name, StringComparer.Ordinal).First().Name;
            int fleet = host.Fleets.AddFleet(comes, "comes", new[] { "Mandate", "Warrant" }, from); host.Game.Submit(n => new MoveFleetOrder(n, comes, fleet, at));
            CampaignBrief? card = null; host.Battles.Asks = f => { if (f.Force.System == at && card == null) card = host.Battles.Brief(f, comes); return false; };
            for (int day = 0; day < 60 && card == null; day++) host.Game.Step();
            return card;
        }
        string dark = galaxy.Systems.Select(x => x.Name).Where(n => host.Fleets.OwnerOf(n) == null && host.Fog.Picture(Side.Hand, n)?.Fleets == null && !state.Fleets.Values.Any(f => f.At == n)).Order(StringComparer.Ordinal).First();
        host.Fleets.AddFleet(Side.Collective, "guard", new[] { "Rake", "Wasp" }, dark);
        var blind = Come(dark, Side.Hand)!;
        Assert.Equal((true, 0, null, BattleMatters.Unknown), (blind.Blind, blind.Theirs.Count, blind.SeenDay, blind.Matters));

        string home = galaxy.Systems.Select(x => x.Name).Where(n => host.Fleets.OwnerOf(n) == Side.Hand && !state.Fleets.Values.Any(f => f.At == n)).Order(StringComparer.Ordinal).First();
        host.Fleets.AddFleet(Side.Collective, "raid", new[] { "Rake", "Wasp" }, home);
        host.Battles.Asks = null; host.Game.Step(); // his people there have seen them for a night
        var seen = Come(home, Side.Hand)!;
        Assert.Equal((true, 2), (seen.Blind, seen.Theirs.Count));
        Assert.Equal(host.Game.Day - 1, seen.SeenDay); // the battle was yesterday's, and its morning's picture was a day's work old
    }

    // m7-campaign-battles CB21: the big ships that die at a system lie there in the next battle at that system and nowhere else, for 200 days; a game without any is saved as it always was
    [Fact]
    public void CB21_TheFieldRemembers()
    {
        (BattleWorld World, List<CampaignFight> Fights) Fought(int days)
        {
            var w = new BattleWorld(new BattleParams { Ruleset = BattleRuleset.Space, WreckDays = days, SpaceTable = SpaceTableUse.Never }, 1); // all of them flown: the sand table has no field to remember
            var fights = new List<CampaignFight>(); w.Battles.SpaceFighter = f => { fights.Add(f); return f.Fight(AdmiralGrade.Normal); };
            w.Fleets.SetOwner("B", Side.Hand); w.Fleets.SetOwner("C", Side.Collective);
            Assert.DoesNotContain("Wrecks", GameSave.Save(w.Game));
            // until a ship dies in the field; one that is given up there with a dead jump drive leaves no wreck
            for (int k = 0; k < 8 && !w.Events<UnitDestroyed>().Any(u => u.Reason == UnitLossReason.Combat); k++) { w.Fleet(Side.Hand, "B", "Mandate", 2); w.Fleet(Side.Collective, "B", "Grudge", 3); w.Run(); }
            return (w, fights);
        }
        var (w, fights) = Fought(200); int day = w.Game.Day - 1;
        Assert.Empty(fights[0].Scene.Ground!.Wrecks);
        var left = Assert.Single(w.Game.State.Battle.Wrecks!); Assert.Equal("B", left.Key);
        Assert.All(left.Value, l => Assert.Equal(day, l.Day));
        Assert.Equal(w.Events<UnitDestroyed>().Count(u => u.Day == w.Game.Day && u.Reason == UnitLossReason.Combat), left.Value.Count);

        // the next battle there has it, another system has not; it is in the save, and the loaded game plays the same
        var twin = GameSave.Load(GameSave.Save(w.Game));
        Assert.Equal(left.Value, twin.State.Battle.Wrecks!["B"]); Assert.Equal(GameSave.StateHash(w.Game), GameSave.StateHash(twin));
        w.Fleet(Side.Collective, "B", "Wasp", 2); w.Fleet(Side.Collective, "C", "Rake", 1); w.Fleet(Side.Hand, "C", "Writ", 1);
        int before = fights.Count; w.Run();
        CampaignFight At(string system) => fights.Skip(before).Single(f => f.Ships.Any(u => u.Class.Name == (system == "B" ? "Wasp" : "Rake")));
        var lying = At("B").Scene.Ground!.Wrecks.Select(o => o.ToString()).ToList();
        Assert.NotEmpty(lying); Assert.All(lying, o => Assert.Contains(left.Value, l => l.Wreck == o));
        Assert.Equal(lying.Count, At("B").Scene.Rocks.Count(r => r.Size == "wreck"));
        Assert.Empty(At("C").Scene.Ground!.Wrecks);

        // switched off nothing is kept
        Assert.Null(Fought(0).World.Game.State.Battle.Wrecks);
    }

    // m7-campaign-battles CB22: after so many days it is gone, for the battle and from the save; the newest battle comes first, and twelve are kept
    [Fact]
    public void CB22_AndForgets()
    {
        var w = new BattleWorld(new BattleParams { Ruleset = BattleRuleset.Space, WreckDays = 5, SpaceTable = SpaceTableUse.Never }, 1);
        var seen = new List<int>();
        w.Battles.SpaceFighter = f => { seen.Add(f.Scene.Ground!.Wrecks.Length); return f.Fight(AdmiralGrade.Normal); };
        w.Fleets.SetOwner("B", Side.Hand); w.Fleet(Side.Hand, "B", "Mandate", 1);
        string[] old = Enumerable.Range(0, 12).Select(i => new OldWreck("Rake", -550 + 100 * i, 620, 0, 47).ToString()).ToArray();
        w.Game.State.Battle.Wrecks = new(StringComparer.Ordinal) { ["B"] = old.Select((o, i) => new LeftWreck(i < 2 ? 0 : -3, o)).ToList(), ["D"] = new() { new LeftWreck(-4, old[0]) } };
        w.Fleet(Side.Collective, "B", "Wasp", 1); w.Run(); // day 0: all of them still count, six lie there at most; D's is a day younger than too old
        Assert.InRange(Assert.Single(seen), 1, 6);
        Assert.Equal(12, w.Game.State.Battle.Wrecks!["B"].Count); Assert.True(w.Game.State.Battle.Wrecks.ContainsKey("D"));
        w.Run(2);
        w.Fleet(Side.Collective, "B", "Wasp", 1); w.Run(); // day 3: only the two of day 0 are left at B, nothing at D
        Assert.Equal(old.Take(2), w.Game.State.Battle.Wrecks!["B"].Select(l => l.Wreck)); Assert.False(w.Game.State.Battle.Wrecks.ContainsKey("D"));
        w.Run(4);
        w.Fleet(Side.Collective, "B", "Wasp", 1); w.Run();
        Assert.Equal(0, seen[^1]); Assert.Null(w.Game.State.Battle.Wrecks);
        Assert.DoesNotContain("Wrecks", GameSave.Save(w.Game));
    }
}
