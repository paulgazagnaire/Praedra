using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Setup;

namespace Praedra.Core.Tests.Battle;

// Squadrons based on a planet fight without a ship of their side (m4-battle-new §10, §11.6; QA-206, Development lead 2026-12-25), switch
// NewBattleParams.BasedSquadronsFight, DEFAULT on. Before, such a side had lost at second 0 and all its squadrons with it.
// Barge (Collective) and Bond (Hand) carry no gun at all. A Mule carries one laser on each flank.
public class BasedSquadronTests
{
    private const string Barge = "Barge", Bond = "Bond", Mule = "Mule", Gleaner = "Gleaner", Thresher = "Thresher", Ox = "Ox", Swift = "Swift", Mandate = "Mandate", Dodger = "Dodger";

    private static BattleParams Rules(bool fight = true, int tickCap = 1800) => new()
    {
        Ruleset = BattleRuleset.New, SubsystemRolls = false, New = new NewBattleParams { BasedSquadronsFight = fight, TickCap = tickCap },
    };

    private static (ClassicBattleResult R, IReadOnlyList<BattleUnit> U) Fight(BattleParams p, (string, int)[] collective, (string, int)[] hand, ulong seed = 1,
        bool aCan = true, bool eCan = true, bool carry = false, Action<IReadOnlyList<BattleUnit>>? prepare = null, OnContactMode[]? alert = null) =>
        QuickBattle.Run(p, NewBattleTests.Ships, collective, hand, seed, aCan, eCan, alert, null, carry, prepare);

    private static List<BattleUnit> Squads(IReadOnlyList<BattleUnit> u, Side side) => u.Where(x => x.Side == side && !x.IsCapital).ToList();
    private static BattleUnit Ship(IReadOnlyList<BattleUnit> u, Side side) => u.Single(x => x.Side == side && x.IsCapital);

    [Fact]
    public void TheSwitchIsOnByDefault() => Assert.True(new NewBattleParams().BasedSquadronsFight);

    // ---------------------------------------------------------------- N20 an unarmed transport

    // m4-battle-new N20: 19 Ox on their planet against one unarmed Bond: they can hurt it, so it runs at once (§11.2); all 19 live and stay based
    [Fact]
    public void N20_SquadronsDriveAnUnarmedTransportAway()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var (r, u) = Fight(Rules(), new[] { (Ox, 19) }, new[] { (Bond, 1) }, seed);
            Assert.Equal((BattleOutcome.Victorious, BattleOutcome.Retreated), (r.CollectiveOutcome, r.HandOutcome));
            Assert.Equal(5, r.Seconds);
            Assert.Equal((19, 0), (r.CollectiveSurvivors, r.CollectiveLosses));
            Assert.All(Squads(u, Side.Collective), q => Assert.True(q.Alive && !q.Left && q.Carrier == 0 && q.NewCarrier == 0));
            Assert.True(Ship(u, Side.Hand).Left);
        }
    }

    // m4-battle-new N20: the same, but the Bond has nowhere to go: they shoot it down
    [Fact]
    public void N20_SquadronsShootDownAnUnarmedTransportThatCannotRun()
    {
        var (r, u) = Fight(Rules(), new[] { (Ox, 19) }, new[] { (Bond, 1) }, eCan: false);
        Assert.Equal((BattleOutcome.Victorious, BattleOutcome.Annihilated), (r.CollectiveOutcome, r.HandOutcome));
        Assert.Equal(UnitLossReason.Combat, Ship(u, Side.Hand).Loss);
        Assert.InRange(r.Seconds, 11, 60); // they fire from second 11 (§10)
        Assert.Equal(19, r.CollectiveSurvivors);
    }

    // m4-battle-new N21 (§11.4, §11.6): Gleaners have only lasers, which never get through a shield, and a Barge has no gun: both strengths are 0. The side
    // with squadrons on its planet holds it, so the stalemate flags the transport alone: it leaves, or is destroyed when it cannot. The battle has an end.
    [Theory]
    [InlineData(true, BattleOutcome.Retreated)]
    [InlineData(false, BattleOutcome.Annihilated)]
    public void N21_WhenNeitherCanHurtTheOtherTheTransportGoes(bool canLeave, BattleOutcome barge)
    {
        var (r, u) = Fight(Rules(), new[] { (Barge, 1) }, new[] { (Gleaner, 19) }, aCan: canLeave);
        Assert.Equal((BattleOutcome.Victorious, barge), (r.HandOutcome, r.CollectiveOutcome));
        Assert.InRange(r.Seconds, 1200, 1206);
        Assert.Equal(19, r.HandSurvivors);
        if (!canLeave) Assert.Equal(UnitLossReason.Stalemate, Ship(u, Side.Collective).Loss);
    }

    // ---------------------------------------------------------------- N22 a transport of their own beside them

    // m4-battle-new N22: with one own Bond beside them the 19 Gleaners hold their planet against the Barge as they do alone; the Bond stays too
    [Fact]
    public void N22_WithATransportOfTheirOwnTheyHoldThePlanetToo()
    {
        var (r, _) = Fight(Rules(), new[] { (Barge, 1) }, new[] { (Bond, 1), (Gleaner, 19) });
        Assert.Equal((BattleOutcome.Victorious, BattleOutcome.Retreated), (r.HandOutcome, r.CollectiveOutcome));
        Assert.False(r.HandRetreated);
        Assert.Equal(20, r.HandSurvivors);
    }

    // m4-battle-new N22 (§11.6): the Bond runs from an Ark and its fighters at second 0, the squadrons stay and fight;
    // before, they were lost for want of a berth in that same second
    [Fact]
    public void N22_WhenTheirTransportRunsTheyStayAndFight()
    {
        var (nb, units) = QuickBattle.PrepareNew(Rules(), NewBattleTests.Ships, new[] { ("Ark", 1), ("Fang", 6) }, new[] { (Bond, 1), (Gleaner, 2) }, 1, logEvents: true);
        var r = nb.Run();
        Assert.Equal(new SideRetreatedStep(Side.Hand, 0), r.Steps.First()); // the Bond jumps (it may still be shot in the five seconds of it)
        Assert.All(Squads(units, Side.Hand), q =>
        {
            Assert.Contains(nb.Log!, e => e.Unit == q.ObjectId && e.Kind is "hit" or "miss"); // each of them fired
            Assert.True(!q.Destroyed || (q.Loss != UnitLossReason.NoBerth && q.LostAt >= 11));
        });
    }

    // m4-battle-new N22 (§11.6): squadrons with a hyperdrive stay on their planet too when the ships of their side run (only the stalemate sends them away)
    [Fact]
    public void N22_SquadronsWithAHyperdriveStayWhenTheShipsRun()
    {
        var (nb, units) = QuickBattle.PrepareNew(Rules(), NewBattleTests.Ships, new[] { (Mule, 1), (Swift, 2) }, new[] { (Mandate, 1) }, 1, logEvents: true);
        nb.Run();
        Assert.Equal(0, nb.Log!.Single(e => e.Kind == "jump" && e.Unit == Ship(units, Side.Collective).ObjectId).T);
        Assert.All(Squads(units, Side.Collective), q => Assert.DoesNotContain(nb.Log!, e => e.Kind == "jump" && e.Unit == q.ObjectId && e.T < 1200));
    }

    // m4-battle-new N22 (§11.2, §11.6): their drives do not make a retreat of ships that cannot jump: the Mule is not left behind as lost, it fights on
    [Fact]
    public void N22_TheirDrivesDoNotLetShipsRunThatCannotJump()
    {
        var (r, u) = Fight(Rules(), new[] { (Mule, 1), (Swift, 2) }, new[] { (Mandate, 1) }, prepare: x => Ship(x, Side.Collective).Hits[ObjectRegistry.HyperdriveCounter] = 2);
        Assert.Equal(new RetreatRefusedStep(Side.Collective, RetreatRefusal.NoHyperdrive), r.Steps.First());
        Assert.Equal(UnitLossReason.Combat, Ship(u, Side.Collective).Loss);
        Assert.True(Ship(u, Side.Collective).LostAt > 0);
    }

    // ---------------------------------------------------------------- N23 squadrons that lose

    // m4-battle-new N23: 3 Gleaners against 2 Dodgers (flak): they are shot down one by one, not lost at second 0
    [Fact]
    public void N23_SquadronsThatLoseAreShotDown()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var (r, u) = Fight(Rules(), new[] { (Dodger, 2) }, new[] { (Gleaner, 3) }, seed);
            Assert.Equal((BattleOutcome.Victorious, BattleOutcome.Annihilated), (r.CollectiveOutcome, r.HandOutcome));
            Assert.All(Squads(u, Side.Hand), q => Assert.Equal(UnitLossReason.Combat, q.Loss));
            Assert.True(r.Seconds > 11);
        }
    }

    // m4-battle-new N23 (§11.4, §11.6): when the time is up and the squadrons are the weaker side, those with a hyperdrive jump, the others are destroyed: no
    // battle leaves both sides at the system to meet again every day
    [Theory]
    [InlineData(Swift, true)]
    [InlineData("Fang", false)]
    public void N23_AtTheEndOfTheTimeTheWeakerSquadronsLeaveOrAreDestroyed(string squadron, bool canLeave)
    {
        // 14 seconds: launched at 5, in the fight from 11, some still alive
        var (r, u) = Fight(Rules(tickCap: 14), new[] { (squadron, 6) }, new[] { (Mandate, 1) }, aCan: canLeave);
        var q = Squads(u, Side.Collective);
        Assert.Equal(BattleOutcome.Victorious, r.HandOutcome);
        Assert.Equal(canLeave ? BattleOutcome.Retreated : BattleOutcome.Annihilated, r.CollectiveOutcome);
        Assert.All(q, x => Assert.True(x.Destroyed || (x.Left && x.JumpedAlone)));
        if (canLeave) Assert.Contains(q, x => x.Left); else Assert.Contains(q, x => x.Loss == UnitLossReason.Stalemate);
    }

    // m4-battle-new N23 (§10): a squadron under six craft at the end is lost, also when it holds the planet
    [Fact]
    public void N23_ASquadronUnderSixCraftIsLostAtTheEnd()
    {
        var (r, u) = Fight(Rules(), new[] { (Ox, 2) }, new[] { (Bond, 1) }, prepare: x => Squads(x, Side.Collective)[1].Hull = 40); // 5 craft
        var q = Squads(u, Side.Collective);
        Assert.False(q[0].Destroyed);
        Assert.Equal(UnitLossReason.Combat, q[1].Loss);
        Assert.Equal(BattleOutcome.Victorious, r.CollectiveOutcome);
    }

    // ---------------------------------------------------------------- N24 squadrons that came with a carrier

    // m4-battle-new N24 (§10): the carrier dies while its squadrons fly and no ship of the side is left. When the battle is over, the based squadrons that live
    // stay on the planet; those of the carrier have no berth and are lost, as before
    [Fact]
    public void N24_SquadronsOfACarrierStillNeedABerth()
    {
        BattleUnit? nest = null;
        var (nb, units) = QuickBattle.PrepareNew(Rules(), NewBattleTests.Ships, new[] { ("Nest", 1), (Ox, 12) }, new[] { (Mandate, 3) }, 1, false, false, carry: true,
            prepare: x => { nest = Ship(x, Side.Collective); nest.Hull = nest.HullMax = 1100; }); // big enough to live until they have launched
        var carried = Squads(units, Side.Collective).Where(q => q.Carrier != 0).ToList();
        var based = Squads(units, Side.Collective).Except(carried).ToList();
        Assert.Equal((6, 6), (carried.Count, based.Count));
        var r = nb.Run();
        Assert.True(nest!.Destroyed && nest.LostAt >= 5, $"the Nest died at {nest.LostAt}");
        Assert.Equal(BattleOutcome.Victorious, r.CollectiveOutcome);
        Assert.All(carried, q => Assert.True(q.Destroyed));
        Assert.Contains(carried, q => q.Loss == UnitLossReason.NoBerth);
        Assert.Contains(based, q => q.Alive);
        Assert.DoesNotContain(based, q => q.Destroyed && q.Loss == UnitLossReason.NoBerth);
    }

    // ---------------------------------------------------------------- N25 the switch

    // m4-battle-new N25: BasedSquadronsFight off = as before: a side with no ship has lost at second 0 and all its squadrons with it; a retreat of its ships
    // takes them all
    [Fact]
    public void N25_SwitchOffIsAsBefore()
    {
        foreach (var (squadron, ship) in new[] { (Gleaner, Mule), (Gleaner, Barge), (Thresher, Mule) })
        {
            var (r, u) = Fight(Rules(fight: false), new[] { (ship, 1) }, new[] { (squadron, 19) });
            Assert.Equal((0, 19, 0L), (r.Seconds, r.HandLosses, r.Draws));
            Assert.Equal((BattleOutcome.Victorious, BattleOutcome.Annihilated), (r.CollectiveOutcome, r.HandOutcome));
            Assert.All(Squads(u, Side.Hand), q => Assert.Equal(UnitLossReason.NoBerth, q.Loss));
        }
        var (r2, u2) = Fight(Rules(fight: false), new[] { (Mule, 1) }, new[] { (Bond, 1), (Gleaner, 19) });
        Assert.Equal((5, 19, 1), (r2.Seconds, r2.HandLosses, r2.HandSurvivors));
        Assert.All(Squads(u2, Side.Hand), q => Assert.Equal((UnitLossReason.NoBerth, 0), (q.Loss, q.LostAt)));
    }

    // m4-battle-new N25: the switch changes nothing in a battle without based squadrons
    [Fact]
    public void N25_TheSwitchChangesNothingWithoutBasedSquadrons()
    {
        (long, int, int, int, string) Run(bool on, ulong seed)
        {
            var (r, u) = Fight(Rules(on), new[] { ("Nest", 2), (Ox, 12), ("Ark", 1) }, new[] { (Mandate, 1), (Thresher, 6), (Dodger, 2) }, seed, carry: true);
            return (r.Draws, r.Seconds, r.CollectiveLosses, r.HandLosses, string.Join(";", u.Select(x => $"{x.Hull:R},{x.Alive},{x.Left},{x.Carrier}")));
        }
        for (ulong seed = 1; seed <= 10; seed++) Assert.Equal(Run(false, seed), Run(true, seed));
    }

    // ---------------------------------------------------------------- N26 squadrons only on both sides, and a fleet that will not fight

    // m4-battle-new N26: based squadrons of both sides at one system (Swifts that flew there alone, m3-fleets F16): they fight; before, both sides lost all
    [Fact]
    public void N26_SquadronsOnBothSidesFightEachOther()
    {
        var (r, _) = Fight(Rules(), new[] { (Swift, 6) }, new[] { (Gleaner, 2) });
        Assert.Equal((BattleOutcome.Victorious, BattleOutcome.Annihilated), (r.CollectiveOutcome, r.HandOutcome));
        Assert.True(r.CollectiveSurvivors > 0 && r.Seconds > 11);
        Assert.Equal(2, Fight(Rules(fight: false), new[] { (Swift, 6) }, new[] { (Gleaner, 2) }).R.HandLosses);
        Assert.Equal(6, Fight(Rules(fight: false), new[] { (Swift, 6) }, new[] { (Gleaner, 2) }).R.CollectiveLosses);
    }

    // m4-battle-new N26 (m4-battle-classic §1.3): a fleet set to Retreat leaves based squadrons at second 0 as it leaves ships
    [Fact]
    public void N26_AFleetSetToRetreatLeavesThemAtOnce()
    {
        var alert = new OnContactMode[2]; alert[(int)Side.Hand] = OnContactMode.Retreat;
        var (r, _) = Fight(Rules(), new[] { (Ox, 3) }, new[] { (Mandate, 1) }, alert: alert);
        Assert.Equal((BattleOutcome.Retreated, 5, 3), (r.HandOutcome, r.Seconds, r.CollectiveSurvivors));
    }

    // ---------------------------------------------------------------- N27 in the campaign

    private static BattleWorld World(bool fight = true, BattleRuleset ruleset = BattleRuleset.New, int tickCap = 1800) => new(Rules(fight, tickCap) with { Ruleset = ruleset });

    // m4-battle-new N27: a Barge comes to a world held by six Gleaner squadrons: one battle, it goes back where it came from, the squadrons are still based there,
    // and the next days are quiet. Classic does the same (the model of the rule)
    [Theory]
    [InlineData(BattleRuleset.New)]
    [InlineData(BattleRuleset.Classic)]
    public void N27_ATransportIsTurnedBackAndTheSquadronsStayOnTheirPlanet(BattleRuleset ruleset)
    {
        var w = World(ruleset: ruleset);
        w.Fleets.SetOwner("A", Side.Collective); w.Fleets.SetOwner("B", Side.Hand);
        var squads = Enumerable.Range(0, 6).Select(_ => w.Eco.AddObject(Side.Hand, Gleaner, "B")).ToList();
        int fleet = w.Fleet(Side.Collective, "A", Barge, 1);
        w.Fleets.SubmitMove(Side.Collective, fleet, "B");
        w.Run(60);
        var end = Assert.Single(w.Events<BattleEnded>()).Result;
        Assert.Equal((BattleOutcome.Victorious, BattleOutcome.Retreated), (end.Hand, end.Collective));
        Assert.Equal("A", w.F(fleet).At);
        Assert.All(squads, id => Assert.Equal(("B", 0), (w.Obj(id).System!, w.Obj(id).AboardShip)));
        Assert.Empty(w.Events<UnitDestroyed>());
        Assert.Equal(GameSave.StateHash(w.Game), GameSave.StateHash(GameSave.Load(GameSave.Save(w.Game))));
    }

    // m4-battle-new N27: with nowhere to go the transport is destroyed; one battle, not one a day. Classic does the same
    [Theory]
    [InlineData(BattleRuleset.New)]
    [InlineData(BattleRuleset.Classic)]
    public void N27_ATransportWithNowhereToGoIsDestroyedInOneBattle(BattleRuleset ruleset)
    {
        var w = World(ruleset: ruleset);
        foreach (var s in new[] { "A", "B", "C", "D" }) w.Fleets.SetOwner(s, Side.Hand);
        int squad = w.Eco.AddObject(Side.Hand, Gleaner, "B"), fleet = w.Fleet(Side.Collective, "B", Barge, 1);
        w.Run(5);
        Assert.Equal(BattleOutcome.Victorious, Assert.Single(w.Events<BattleEnded>()).Result.Hand);
        Assert.False(w.Game.State.Fleets.ContainsKey(fleet));
        Assert.Equal("B", w.Obj(squad).System);
    }

    // m4-battle-new N27 (m1-forced-stop-and-blockade, based squadrons are presence): squadrons that lose are gone after one battle and the enemy ship blockades
    [Fact]
    public void N27_SquadronsThatLoseAreGoneAndTheBlockadeBegins()
    {
        var w = World();
        w.Fleets.SetOwner("B", Side.Hand);
        int squad = w.Eco.AddObject(Side.Hand, Gleaner, "B");
        w.Fleet(Side.Collective, "B", Dodger, 3);
        w.Run(3);
        Assert.Equal(BattleOutcome.Victorious, Assert.Single(w.Events<BattleEnded>()).Result.Collective);
        Assert.False(w.Game.State.Economy.Objects.ContainsKey(squad));
        Assert.True(w.Fleets.IsBlockadedClassic("B"));
    }

    // m4-battle-new N27 (§11.4, §11.6; m4-retreat-damage-repair §3): squadrons with a hyperdrive that are the weaker side when the time is up are based at the
    // next system of their side afterwards, and the enemy ship has the planet to itself: no battle the next day
    [Fact]
    public void N27_SquadronsSentAwayByTheClockAreBasedAtTheNextSystem()
    {
        var w = World(tickCap: 14);
        w.Fleets.SetOwner("B", Side.Collective); w.Fleets.SetOwner("D", Side.Collective);
        var squads = Enumerable.Range(0, 3).Select(_ => w.Eco.AddObject(Side.Collective, Swift, "B")).ToList();
        w.Fleet(Side.Hand, "B", Mandate, 1);
        w.Run(3);
        Assert.Equal(BattleOutcome.Retreated, Assert.Single(w.Events<BattleEnded>()).Result.Collective);
        Assert.Equal("D", Assert.Single(w.Events<SquadronsRelocated>()).To);
        Assert.All(squads, id => Assert.Equal(("D", 0), (w.Obj(id).System!, w.Obj(id).AboardShip)));
    }

    // m4-battle-new N27, the switch off in the campaign: the squadrons are gone the day the transport comes
    [Fact]
    public void N27_SwitchOffInTheCampaign()
    {
        var w = World(fight: false);
        w.Fleets.SetOwner("B", Side.Hand);
        w.Eco.AddObject(Side.Hand, Gleaner, "B");
        w.Fleet(Side.Collective, "B", Barge, 1);
        w.Run();
        Assert.Equal((BattleOutcome.Victorious, 0), (w.Events<BattleEnded>().Single().Result.Collective, w.Events<BattleEnded>().Single().Result.Seconds));
        Assert.Equal(UnitLossReason.NoBerth, w.Events<UnitDestroyed>().Single().Reason);
    }

    // m4-battle-new N27 (§Switch; m1-clock-and-orders K12): a save keeps the switch; a save from before it has no key and loads with the DEFAULT, so a running
    // game gets the repair
    [Fact]
    public void N27_SavesKeepTheSwitchAndOldSavesGetTheRepair()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA, Settings = new GameSettings { Battle = Rules(fight: false) } });
        string save = host.SaveWithSettings();
        Assert.Contains("\"BasedSquadronsFight\":false", save);
        Assert.False(GameHost.Load(save).Settings.Battle!.New.BasedSquadronsFight);
        var old = GameHost.Load(save.Replace("\"BasedSquadronsFight\":false,", ""));
        Assert.True(old.Settings.Battle!.New.BasedSquadronsFight);
        Assert.Equal(host.StateHash(), old.StateHash());
    }
}
