using Praedra.Core.Clock;
using Praedra.Core.Control;
using Praedra.Core.Economy;
using Praedra.Core.Setup;

namespace Praedra.Core.Tests.Economy;

// m6-lane-tolls: great-route links held at both ends pay upkeep room; raiders cut them; lost tolls never autoscrap. The sheet's fixture "Road"
// (A-B-C-D-E-F-G, capital D) is played on the real map: Charter (the Hand's capital) is the end of two great routes, Charter Road (Charter,
// Pyrite, Hartwell, Stibium, Ardlinn, Tiryal, Nalivol, Lowlight, Jaroo, ...) and Trunk Line (Charter, Gemina Major, Gemina Minor, Magnetite III,
// Nutrix, ...), so "Charter plus three stops on each" is the sheet's road of six links with the capital in the middle. Control is AssaultOnly and
// the incidents are off so the owners set here stay; the fleets used cost no upkeep so no autoscrap takes them.
public class LaneTollTests
{
    private static readonly string[] Road = { "Stibium", "Hartwell", "Pyrite", "Charter", "Gemina Major", "Gemina Minor", "Magnetite III" };
    private const string Away = "Mandoo"; // on no great route

    private static GameHost Host(GameSettings? s = null, TollParams? p = null)
    {
        var d = GameData.Default;
        var costs = d.Costs.WithMaintenance("Dodger", 0).WithMaintenance("Barge", 0).WithMaintenance("Mandate", 0);
        var data = d with { Costs = costs, Tolls = p ?? d.Tolls };
        return GameHost.New(1, (s ?? new GameSettings()) with { ControlRule = ControlRule.AssaultOnly, IncidentsEnabled = false }, data);
    }

    private static void Hold(GameHost h, Side side, params string[] systems) { foreach (var s in systems) h.Fleets.SetOwner(s, side); }

    private static void Days(GameHost h, int n) { for (int i = 0; i < n; i++) h.Game.Step(); }

    private static List<T> Events<T>(GameHost h, int from = 0) => h.Game.Events.Skip(from).OfType<T>().ToList();

    // ------------------------------------------------------------------ the links

    // m6-lane-tolls T-1: the 111 links of the five great routes; minor lanes and bridges are not toll links
    [Fact]
    public void T_1_OnlyTheGreatRoutesAreTollLinks()
    {
        var h = Host();
        Assert.Equal(111, h.Tolls.Links.Count);
        Assert.Equal(new[] { "Charter Road", "Long Haul", "Salt Lane", "Trunk Line", "Yard Road" }, h.Tolls.Links.Select(l => l.Route).Distinct());
        Assert.All(h.Tolls.Links, l => Assert.Equal(TollModule.GreatRouteKind, h.Data.Galaxy.FindLane(l.A, l.B)!.Kind));
        Assert.Equal(Enumerable.Range(0, 111), h.Tolls.Links.Select(l => l.Order));
        // stop order: Charter Road is walked from its first end, Charter
        Assert.Equal(new[] { "Charter", "Pyrite", "Hartwell", "Stibium" }, h.Tolls.Links.Where(l => l.Route == "Charter Road").Take(3).Select(l => l.A).Append("Stibium"));
    }

    // m6-lane-tolls T-1: a minor lane held at both ends never pays
    [Fact]
    public void T_1_MinorLanesNeverPay()
    {
        var h = Host();
        Assert.Equal("official", h.Data.Galaxy.FindLane("Marl", "Porphyry")!.Kind);
        Hold(h, Side.Hand, "Marl", "Porphyry");
        Days(h, 1);
        Assert.Empty(h.Tolls.HeldLinks(Side.Hand));
        Assert.Equal(0, h.Economy.TollRoom(Side.Hand));
    }

    // m6-lane-tolls T1: LaneTolls off: no toll room, no timers, no events, no saved toll state
    [Fact]
    public void T1_SwitchOffChangesNothing()
    {
        var h = Host(new GameSettings { LaneTolls = false });
        Hold(h, Side.Hand, Road);
        h.Fleets.AddFleet(Side.Collective, "Raider", new[] { "Dodger" }, "Charter");
        Days(h, 15);
        Assert.Equal(0, h.Economy.TollRoom(Side.Hand));
        Assert.Equal(h.Economy.BaseCapacity(Side.Hand), h.Economy.Capacity(Side.Hand));
        Assert.Equal(h.Economy.BaseCapacity(Side.Hand), h.Economy.ScrapCapacity(Side.Hand));
        Assert.Null(h.Game.State.Economy.Tolls);
        Assert.Empty(h.Tolls.PayingLinks(Side.Hand));
        Assert.Empty(Events<TollsCut>(h));
        Assert.Empty(Events<TollsCutByYou>(h));
        Assert.Empty(Events<TollsRestored>(h));
    }

    // m6-lane-tolls T1 (switch default): on in New; the module's own defaults are the settings' defaults
    [Fact]
    public void T1_SwitchDefaults()
    {
        var s = new GameSettings();
        Assert.True(s.LaneTolls); Assert.True(s.TollNeedsBothStops); Assert.True(s.GuardStopsCut); Assert.True(s.DefendedStopsImmune); Assert.True(s.EnemyTollsHidden);
        var h = GameHost.New(1);
        Assert.True(h.Tolls.LaneTolls); Assert.True(h.Economy.LaneTolls);
        Assert.True(h.Tolls.TollNeedsBothStops && h.Tolls.GuardStopsCut && h.Tolls.DefendedStopsImmune && h.Tolls.EnemyTollsHidden);
        Assert.Equal(new TollParams(), h.Tolls.Params);
    }

    // m6-lane-tolls §Numbers: the data file holds exactly the sheet's numbers (the record's defaults)
    [Fact]
    public void Numbers_TheFileIsTheSheet()
    {
        var p = TollParams.Load(Path.Combine(TestData.DesignDir, TollParams.FileName));
        Assert.Equal(new TollParams(), p);
        Assert.Equal((15, 500, 10, 20, 1, 10, 2), (p.TollPerLink, p.TollCap, p.CapitalBonusHandPercent, p.CapitalBonusCollectivePercent, p.CapitalJoinHops, p.RaidCutDelay, p.RaidCutReach));
        Assert.Equal(p, GameData.Default.Tolls);
    }

    // ------------------------------------------------------------------ price, stretches, capital bonus, cap

    // m6-lane-tolls T2: the road held whole with the capital in it: 6 joined links, floor(6 x 1650 / 100) = 99
    [Fact]
    public void T2_RoadWithTheCapital()
    {
        var h = Host();
        Hold(h, Side.Hand, Road);
        Days(h, 1);
        Assert.Equal(6, h.Tolls.PayingLinks(Side.Hand).Count);
        Assert.Equal(99, h.Economy.TollRoom(Side.Hand));
        Assert.Equal(h.Economy.BaseCapacity(Side.Hand) + 99, h.Economy.Capacity(Side.Hand));
    }

    // m6-lane-tolls T-3: a stretch of 5 stops is 4 links = 60, no capital needed (Decided: every held segment pays on its own)
    [Fact]
    public void T_3_FiveStopsPayFourLinks()
    {
        var h = Host();
        Hold(h, Side.Hand, "Ardlinn", "Tiryal", "Nalivol", "Lowlight", "Jaroo");
        Days(h, 1);
        Assert.Equal(4, h.Tolls.PayingLinks(Side.Hand).Count);
        Assert.Equal(60, h.Economy.TollRoom(Side.Hand));
    }

    // m6-lane-tolls T3: the middle stop neutral: two stretches, 4 links, 60; the capital is not held, so no bonus
    [Fact]
    public void T3_NeutralStopBreaksTheStretch()
    {
        var h = Host();
        Hold(h, Side.Hand, "Pyrite", "Hartwell", "Stibium", "Tiryal", "Nalivol", "Lowlight"); // Ardlinn neutral
        Days(h, 1);
        Assert.Equal(60, h.Economy.TollRoom(Side.Hand));
    }

    // m6-lane-tolls T4: only both stops pay: A and C held, B neutral, then B the enemy's: 0
    [Fact]
    public void T4_OneHeldStopPaysNothing()
    {
        var h = Host();
        Hold(h, Side.Hand, "Pyrite", "Stibium");
        Days(h, 1);
        Assert.Equal(0, h.Economy.TollRoom(Side.Hand));
        Hold(h, Side.Collective, "Hartwell");
        Days(h, 1);
        Assert.Equal(0, h.Economy.TollRoom(Side.Hand));
        Assert.Equal(0, h.Economy.TollRoom(Side.Collective));
        Hold(h, Side.Hand, "Hartwell");
        Days(h, 1);
        Assert.Equal(30, h.Economy.TollRoom(Side.Hand));
    }

    // m6-lane-tolls T-2 TollNeedsBothStops off (the switch): a link pays when either stop is held
    [Fact]
    public void T_2_EitherStopSwitch()
    {
        var h = Host(new GameSettings { TollNeedsBothStops = false });
        Hold(h, Side.Hand, "Ardlinn");
        Days(h, 1);
        Assert.Equal(30, h.Economy.TollRoom(Side.Hand)); // Stibium-Ardlinn and Ardlinn-Tiryal
    }

    // m6-lane-tolls T-3: the bonus is in hundredths and the side's total is rounded down once: 3 joined Hand links = floor(49.5) = 49, not 3 x 16
    [Fact]
    public void T_3_HandBonusRoundsDownOnce()
    {
        var h = Host();
        Hold(h, Side.Hand, "Charter", "Pyrite", "Hartwell", "Stibium");
        Days(h, 1);
        Assert.Equal(49, h.Economy.TollRoom(Side.Hand));
        Assert.Equal(16, TollModule.RoomFor(0, 1, 10, new TollParams()));   // one joined Hand link: 16.5
        Assert.Equal(33, TollModule.RoomFor(0, 2, 10, new TollParams()));
        Assert.Equal(309, TollModule.RoomFor(14, 6, 10, new TollParams())); // the sheet's example: floor(30900 / 100)
    }

    // m6-lane-tolls T5: the Hearth one lane from a Collective stretch: 2 joined links, floor(2 x 1800 / 100) = 36
    [Fact]
    public void T5_HearthOneLaneAway()
    {
        var h = Host();
        Assert.Equal("official", h.Data.Galaxy.FindLane("Arithmos", "Stibium")!.Kind);
        Hold(h, Side.Collective, "Stibium", "Ardlinn", "Tiryal", "Arithmos");
        h.Game.State.Scenario.HqSystem = "Arithmos";
        Days(h, 1);
        Assert.Equal(36, h.Economy.TollRoom(Side.Collective));
        Assert.Equal(18, TollModule.RoomFor(0, 1, 20, new TollParams()));
    }

    // m6-lane-tolls T6: the same with CapitalJoinHops 0: the Hearth must be a stop, so 30
    [Fact]
    public void T6_HearthMustBeAStopWithZeroHops()
    {
        var h = Host(p: new TollParams { CapitalJoinHops = 0 });
        Hold(h, Side.Collective, "Stibium", "Ardlinn", "Tiryal", "Arithmos");
        h.Game.State.Scenario.HqSystem = "Arithmos";
        Days(h, 1);
        Assert.Equal(30, h.Economy.TollRoom(Side.Collective));
    }

    // m6-lane-tolls T-4: two lanes from the stretch is not joined (DEFAULT one hop): Gnomon -> Arithmos -> Stibium
    [Fact]
    public void T_4_TwoLanesAwayIsNotJoined()
    {
        var h = Host();
        var g = h.Data.Galaxy;
        Assert.NotNull(g.FindLane("Gnomon", "Arithmos"));
        Assert.All(new[] { "Stibium", "Ardlinn", "Tiryal" }, s => Assert.Null(g.FindLane("Gnomon", s)));
        Hold(h, Side.Collective, "Stibium", "Ardlinn", "Tiryal", "Gnomon");
        h.Game.State.Scenario.HqSystem = "Gnomon";
        Days(h, 1);
        Assert.Equal(30, h.Economy.TollRoom(Side.Collective));
    }

    // m6-lane-tolls T-4: no bonus while the Hearth moves (none until it arrives)
    [Fact]
    public void T_4_NoBonusWhileTheHearthMoves()
    {
        var h = Host();
        Hold(h, Side.Collective, "Stibium", "Ardlinn", "Tiryal", "Arithmos");
        h.Game.State.Scenario.HqSystem = "Arithmos";
        h.Game.State.Scenario.Hq.Status = Praedra.Core.Fog.HqStatus.InTransit;
        Assert.Null(h.Tolls.CapitalOf(Side.Collective));
    }

    // m6-lane-tolls T-4: the stretch is the connected paying network: a junction joins two routes, so a link of the other route is joined too
    [Fact]
    public void T_4_StretchCrossesJunctions()
    {
        var h = Host();
        // Pyrite is on Charter Road and Long Haul: the Long Haul links at Pyrite reach Charter through Pyrite
        var lh = h.Tolls.LinksAt("Pyrite").Where(l => l.Route == "Long Haul").ToList();
        Assert.Equal(2, lh.Count);
        Hold(h, Side.Hand, "Charter", "Pyrite");
        Hold(h, Side.Hand, lh.Select(l => l.Other("Pyrite")).ToArray());
        Days(h, 1);
        Assert.Equal(49, h.Economy.TollRoom(Side.Hand)); // 3 joined links: floor(3 x 16.5)
    }

    // m6-lane-tolls T7: 40 plain links pay 600, capped to 500; the bonus applies before the cap
    [Fact]
    public void T7_Cap()
    {
        Assert.Equal(500, TollModule.RoomFor(40, 0, 10, new TollParams()));
        Assert.Equal(495, TollModule.RoomFor(33, 0, 10, new TollParams()));
        Assert.Equal(500, TollModule.RoomFor(30, 4, 10, new TollParams())); // 450 + 66 = 516: the bonus counts before the cap
        var h = Host();
        var stops = h.Tolls.Links.SelectMany(l => new[] { l.A, l.B }).Distinct().ToArray();
        Hold(h, Side.Hand, stops);
        Days(h, 1);
        Assert.Equal(111, h.Tolls.PayingLinks(Side.Hand).Count);
        Assert.Equal(500, h.Economy.TollRoom(Side.Hand));
    }

    // ------------------------------------------------------------------ raids

    private static (GameHost H, int Raider) RoadWithRaider(GameSettings? s = null, string at = "Charter", string ship = "Dodger")
    {
        var h = Host(s);
        Hold(h, Side.Hand, Road);
        int raider = h.Fleets.AddFleet(Side.Collective, "Raider", new[] { ship }, at);
        return (h, raider);
    }

    // m6-lane-tolls T8: an armed Collective fleet at the capital: the countdown runs 9..1, the cut starts in the 6.65 where the counter is 10 and
    // takes the four links one stop around it; the far links are no longer joined to the capital: 99 -> 30. Events for both sides.
    [Fact]
    public void T8_RaiderCutsOnDayTen()
    {
        var (h, _) = RoadWithRaider();
        var countdown = new List<int>();
        for (int d = 1; d <= 9; d++)
        {
            h.Game.Step();
            int days = h.Tolls.RaidDays("Charter", Side.Hand);
            Assert.Equal(d, days);
            countdown.Add(h.Tolls.Params.RaidCutDelay - days);
            Assert.Equal(99, h.Economy.TollRoom(Side.Hand)); // under 10 days nothing is cut
        }
        Assert.Equal(new[] { 9, 8, 7, 6, 5, 4, 3, 2, 1 }, countdown);
        Assert.Empty(Events<TollsCut>(h));
        h.Game.Step();
        Assert.Equal(10, h.Tolls.RaidDays("Charter", Side.Hand));
        var cut = Assert.Single(Events<TollsCut>(h));
        var expected = new[] { "Charter Road:Charter-Pyrite", "Charter Road:Pyrite-Hartwell", "Trunk Line:Charter-Gemina Major", "Trunk Line:Gemina Major-Gemina Minor" };
        Assert.Equal(Side.Hand, cut.Side); Assert.Equal("Charter", cut.Stop);
        Assert.Equal(expected, cut.Links.Items);
        var byYou = Assert.Single(Events<TollsCutByYou>(h));
        Assert.Equal((Side.Collective, Side.Hand), (byYou.Side, byYou.Victim));
        Assert.Equal(expected, h.Tolls.CutLinks(Side.Hand).Select(l => l.Key));
        Assert.Equal(30, h.Economy.TollRoom(Side.Hand));
        Assert.Equal(cut.Day, h.Game.Day); // hook time T = K + 1
        // the cut lasts while it stays, with no new event
        Days(h, 4);
        Assert.Single(Events<TollsCut>(h));
        Assert.Equal(30, h.Economy.TollRoom(Side.Hand));
    }

    // m6-lane-tolls T9: the raider leaves on day 15: TollsRestored in that Step's 6.65, toll room back to 99
    [Fact]
    public void T9_LeavingRestoresTheSameDay()
    {
        var (h, raider) = RoadWithRaider();
        Days(h, 14);
        Assert.Equal(30, h.Economy.TollRoom(Side.Hand));
        h.Fleets.SubmitMove(Side.Collective, raider, Away); // departs in step 2 of the next Step
        h.Game.Step();
        var back = Assert.Single(Events<TollsRestored>(h));
        Assert.Equal(Assert.Single(Events<TollsCut>(h)).Links, back.Links);
        Assert.Equal(99, h.Economy.TollRoom(Side.Hand));
        Assert.Equal(0, h.Tolls.RaidDays("Charter", Side.Hand));
        Assert.Empty(h.Tolls.RaidTimers(Side.Hand));
    }

    // m6-lane-tolls T10: a one-day gap resets the count: days 1 to 6, gone day 7, back days 8 to 17: the cut comes on day 17, not day 10
    [Fact]
    public void T10_OneDayGapResets()
    {
        var (h, raider) = RoadWithRaider();
        Days(h, 6);
        Assert.Equal(6, h.Tolls.RaidDays("Charter", Side.Hand));
        h.Game.State.Fleets[raider].At = Away;
        Days(h, 1);
        Assert.Equal(0, h.Tolls.RaidDays("Charter", Side.Hand));
        h.Game.State.Fleets[raider].At = "Charter";
        Days(h, 9);  // days 8 to 16
        Assert.Equal(9, h.Tolls.RaidDays("Charter", Side.Hand));
        Assert.Empty(Events<TollsCut>(h));
        Days(h, 1);  // day 17
        Assert.Single(Events<TollsCut>(h));
        Assert.Equal(17, h.Game.Day);
    }

    // m6-lane-tolls T11: a Hand armed fleet at the same stop (a guard) keeps the counter at 0: nothing is cut
    [Fact]
    public void T11_GuardStopsTheTimer()
    {
        // armed fleets of both sides at one system fight in step 5 of the full game, so the rule is shown on a game with the fleets, the economy,
        // the defences and the tolls only (no battle module): both fleets stand at Charter at 6.65 every day
        foreach (bool rule in new[] { true, false })
        {
            var d = GameData.Default;
            var g = new Game(1);
            var fleets = Praedra.Core.Fleets.FleetModule.Attach(g, d.Galaxy, d.Ships, d.Blockade);
            var eco = EconomyModule.Attach(g, d.Galaxy, d.Slots, d.Costs.WithMaintenance("Dodger", 0).WithMaintenance("Mandate", 0), fleets);
            var def = Praedra.Core.Defenses.DefenseModule.Attach(eco, fleets, d.Defenses);
            var tolls = TollModule.Attach(g, d.Galaxy, fleets, eco, def, d.Tolls);
            tolls.GuardStopsCut = rule;
            foreach (var s in Road) fleets.SetOwner(s, Side.Hand);
            fleets.AddFleet(Side.Collective, "Raider", new[] { "Dodger" }, "Charter");
            fleets.AddFleet(Side.Hand, "Guard", new[] { "Mandate" }, "Charter");
            for (int day = 1; day <= 12; day++)
            {
                g.Step();
                Assert.Equal(2, fleets.FleetsAt("Charter").Count);
                Assert.Equal(rule ? 0 : day, tolls.RaidDays("Charter", Side.Hand));
            }
            Assert.Equal(rule ? 0 : 1, g.Events.OfType<TollsCut>().Count());
            Assert.Equal(rule ? 99 : 30, eco.TollRoom(Side.Hand));
        }
    }

    // m6-lane-tolls T12: two Collective fleets taking turns with no empty day make one timer: the cut comes on day 10
    [Fact]
    public void T12_FleetsTakingTurnsShareOneTimer()
    {
        var (h, a) = RoadWithRaider();
        int b = h.Fleets.AddFleet(Side.Collective, "Second", new[] { "Dodger" }, Away);
        Days(h, 5);
        h.Game.State.Fleets[a].At = Away;
        h.Game.State.Fleets[b].At = "Charter";
        Days(h, 4);
        Assert.Equal(9, h.Tolls.RaidDays("Charter", Side.Hand));
        Days(h, 1);
        Assert.Single(Events<TollsCut>(h));
        Assert.Equal(10, h.Game.Day);
    }

    // m6-lane-tolls T13: a completed defence facility at the raided stop: no timer, nothing cut
    [Fact]
    public void T13_DefendedStopCutsNothing()
    {
        var (h, _) = RoadWithRaider();
        h.Economy.AddFacility("Charter", FacilityKind.Lien150);
        Assert.True(h.Tolls.IsDefended("Charter", Side.Hand));
        Days(h, 20);
        Assert.Equal(0, h.Tolls.RaidDays("Charter", Side.Hand));
        Assert.Empty(Events<TollsCut>(h));
        Assert.Equal(99, h.Economy.TollRoom(Side.Hand));
    }

    // m6-lane-tolls T-5: a facility still being built does not defend; the picture version answers from the caller's facilities
    [Fact]
    public void T_5_DefendedTestTruthAndPicture()
    {
        var h = Host();
        Hold(h, Side.Hand, "Charter");
        h.Economy.AddFacility("Charter", FacilityKind.EscrowI, completed: false);
        Assert.False(h.Tolls.IsDefended("Charter", Side.Hand));
        h.Economy.AddFacility("Charter", FacilityKind.CovenantI);
        Assert.True(h.Tolls.IsDefended("Charter", Side.Hand));
        Assert.False(h.Tolls.IsDefended("Charter", Side.Collective)); // the victim's own defence only
        Assert.True(h.Tolls.IsDefendedBy(new Dictionary<string, int> { ["Lode Escrow II"] = 1 }));
        Assert.False(h.Tolls.IsDefendedBy(new Dictionary<string, int> { ["Mine"] = 3, ["Lode Escrow II"] = 0 }));
        Assert.True(h.Tolls.IsDefendedBy(c => c == "Mordant Lien-150"));
        Assert.False(h.Tolls.IsDefendedBy(_ => false));
    }

    // m6-lane-tolls T14: a raider at the undefended Pyrite next to a defended Charter still cuts the link to Charter
    [Fact]
    public void T14_DefenceProtectsOnlyItsOwnStop()
    {
        var (h, _) = RoadWithRaider(at: "Pyrite");
        h.Economy.AddFacility("Charter", FacilityKind.Lien150);
        Days(h, 10);
        var cut = Assert.Single(Events<TollsCut>(h));
        Assert.Equal(new[] { "Charter Road:Charter-Pyrite", "Charter Road:Pyrite-Hartwell", "Charter Road:Hartwell-Stibium" }, cut.Links.Items);
        Assert.Equal(49, h.Economy.TollRoom(Side.Hand)); // the three Trunk Line links, still joined to Charter
    }

    // m6-lane-tolls T15: an unarmed Collective fleet (attack 0 only) sitting 20 days cuts nothing
    [Fact]
    public void T15_UnarmedFleetCutsNothing()
    {
        var (h, raider) = RoadWithRaider(ship: "Barge");
        Assert.False(Praedra.Core.Fleets.CombatStrength.IsArmed(h.Fleets.Classes(h.Game.State.Fleets[raider])));
        Days(h, 20);
        Assert.Equal(0, h.Tolls.RaidDays("Charter", Side.Hand));
        Assert.Empty(Events<TollsCut>(h));
        Assert.Equal(99, h.Economy.TollRoom(Side.Hand));
    }

    // m6-lane-tolls T16: the reach: 4 links on an ordinary stop, 2 at a route end, up to 8 where two routes cross (DEFAULT, no cap); a raider at
    // the Nutrix junction with everything around held cuts all 8
    [Fact]
    public void T16_JunctionReach()
    {
        var h = Host();
        Assert.Equal(4, h.Tolls.CutReach("Hartwell").Count);
        Assert.Equal(2, h.Tolls.CutReach("Headcount").Count);
        Assert.Equal(8, h.Tolls.CutReach("Nutrix").Count);
        Assert.Equal(8, h.Tolls.CutReach("Ouvaren").Count);
        Assert.Equal(7, h.Tolls.CutReach("Pyrite").Count);   // Charter Road ends at Charter, one stop on
        Assert.Empty(h.Tolls.CutReach(Away));
        var reach = h.Tolls.CutReach("Nutrix");
        Assert.Equal(reach.OrderBy(l => l.Order), reach);
        Hold(h, Side.Hand, reach.SelectMany(l => new[] { l.A, l.B }).Distinct().ToArray());
        Assert.Equal(8, h.Tolls.WouldCut("Nutrix", Side.Hand).Count);
        Assert.Empty(h.Tolls.WouldCut("Nutrix", Side.Collective));
        h.Fleets.AddFleet(Side.Collective, "Raider", new[] { "Dodger" }, "Nutrix");
        Days(h, 10);
        Assert.Equal(8, Assert.Single(Events<TollsCut>(h)).Links.Items.Count);
        Assert.Equal(0, h.Economy.TollRoom(Side.Hand));
    }

    // m6-lane-tolls T-5 No skim: the raider's side earns nothing from the cut; its own tolls are unchanged
    [Fact]
    public void T_5_NoSkim()
    {
        var (h, _) = RoadWithRaider();
        Hold(h, Side.Collective, "Ardlinn", "Tiryal", "Nalivol");
        Days(h, 1);
        Assert.Equal(30, h.Economy.TollRoom(Side.Collective));
        int before = h.Economy.Capacity(Side.Collective);
        Days(h, 12);
        Assert.Single(Events<TollsCut>(h));
        Assert.Equal(30, h.Economy.TollRoom(Side.Collective));
        Assert.Equal(before, h.Economy.Capacity(Side.Collective));
    }

    // ------------------------------------------------------------------ upkeep room and autoscrap

    // m6-lane-tolls T-6: the high-water rule as one function
    [Fact]
    public void T_6_NextMark()
    {
        Assert.Equal(99, TollModule.NextMark(load: 440, baseRoom: 350, tollRoom: 99, mark: 0));  // fits: H = tolls
        Assert.Equal(99, TollModule.NextMark(440, 350, 30, 99));                              // over after a cut: H kept
        Assert.Equal(120, TollModule.NextMark(500, 350, 120, 99));                            // over, more tolls: H rises
        Assert.Equal(30, TollModule.NextMark(378, 350, 30, 99));                              // fits again: H resets to today's tolls
        Assert.Equal(0, TollModule.NextMark(100, 350, 0, 99));
    }

    private static GameHost RoadWithLoad(out int raider, int regiments)
    {
        var (h, r) = RoadWithRaider(at: Away);
        raider = r;
        for (int i = 0; i < 7; i++) { h.Economy.AddFacility("Magnetite III", FacilityKind.Mine); h.Economy.AddFacility("Magnetite III", FacilityKind.Refinery); }
        for (int i = 0; i < regiments; i++) h.Economy.AddObject(Side.Hand, "Tranches", "Stibium");
        return h;
    }

    // m6-lane-tolls T17: capacity 350, tolls 99, load 438: a raid cuts the tolls to 30: build room is short (free -58) but H stays 99, so no
    // autoscrap timer is armed and nothing is scrapped
    [Fact]
    public void T17_LostTollsNeverAutoscrap()
    {
        var h = RoadWithLoad(out int raider, 146);
        Days(h, 1);
        Assert.Equal((350, 99, 438), (h.Economy.BaseCapacity(Side.Hand), h.Economy.TollRoom(Side.Hand), h.Economy.Load(Side.Hand)));
        Assert.Equal(99, h.Economy.TollMark(Side.Hand));
        h.Game.State.Fleets[raider].At = "Charter";
        Days(h, 10);
        Assert.Equal(30, h.Economy.TollRoom(Side.Hand));
        Assert.Equal(-58, h.Economy.Free(Side.Hand));               // build orders wait
        Assert.Equal(99, h.Economy.TollMark(Side.Hand));
        Assert.Equal(449, h.Economy.ScrapCapacity(Side.Hand));
        Days(h, 25);
        Assert.Equal(0, h.Game.State.Economy.Hand.ScrapDue);
        Assert.Null(h.Economy.DaysToNextAutoscrap(Side.Hand, h.Game.Day));
        Assert.DoesNotContain(Events<ObjectScrapped>(h), e => e.Side == Side.Hand);
    }

    // m6-lane-tolls T18: as T17, then the Hand loses a mine (capacity 300): 438 > 300 + 99, a real overdraft: the timer is armed and autoscrap fires
    [Fact]
    public void T18_RealOverdraftStillScraps()
    {
        var h = RoadWithLoad(out int raider, 146);
        Days(h, 1);
        h.Game.State.Fleets[raider].At = "Charter";
        Days(h, 10);
        var mine = h.Economy.Objects.First(o => o.Class == FacilityKinds.ClassName(FacilityKind.Mine));
        h.Economy.RemoveObject(mine.Id);
        Assert.Equal(300, h.Economy.BaseCapacity(Side.Hand));
        Days(h, 1);
        Assert.NotEqual(0, h.Game.State.Economy.Hand.ScrapDue);
        Assert.NotNull(h.Economy.DaysToNextAutoscrap(Side.Hand, h.Game.Day));
        Days(h, 11);
        Assert.Contains(Events<ObjectScrapped>(h), e => e.Side == Side.Hand && e.Reason == "Autoscrap");
    }

    // m6-lane-tolls T19: while cut, the load drops to fit base room plus today's tolls: H resets to today's tolls (30); when the raid ends the
    // tolls come back and H follows them
    [Fact]
    public void T19_HighWaterMarkResets()
    {
        var h = RoadWithLoad(out int raider, 146);
        Days(h, 1);
        h.Game.State.Fleets[raider].At = "Charter";
        Days(h, 10);
        Assert.Equal(99, h.Economy.TollMark(Side.Hand));
        foreach (var r in h.Economy.Objects.Where(o => o.Class == "Tranches").Take(20).Select(o => o.Id).ToList()) h.Economy.RemoveObject(r);
        Assert.Equal(378, h.Economy.Load(Side.Hand));
        Days(h, 1);
        Assert.Equal(30, h.Economy.TollMark(Side.Hand));
        h.Game.State.Fleets[raider].At = Away;
        Days(h, 1);
        Assert.Equal(99, h.Economy.TollRoom(Side.Hand));
        Assert.Equal(99, h.Economy.TollMark(Side.Hand));
    }

    // ------------------------------------------------------------------ what each side sees, determinism, saves

    // m6-lane-tolls T21: the enemy's toll room is hidden; each toll event goes to its own side only
    [Fact]
    public void T21_EnemyTollsHidden()
    {
        var (h, _) = RoadWithRaider();
        Days(h, 10);
        Assert.Equal(30, h.Tolls.TollRoomSeenBy(Side.Hand, Side.Hand));
        Assert.Null(h.Tolls.TollRoomSeenBy(Side.Collective, Side.Hand));
        Assert.Equal(0, h.Tolls.TollRoomSeenBy(Side.Collective, Side.Collective));
        var cut = Events<TollsCut>(h).Single();
        var byYou = Events<TollsCutByYou>(h).Single();
        Assert.Equal(1, h.Game.AudienceOf(cut.Index));   // the Hand only
        Assert.Equal(2, h.Game.AudienceOf(byYou.Index)); // the Collective only
        var shown = GameHost.New(1, new GameSettings { EnemyTollsHidden = false });
        Assert.Equal(0, shown.Tolls.TollRoomSeenBy(Side.Collective, Side.Hand));
    }

    // m6-lane-tolls T20: same seed, same setup, twice: the same tolls, events and state hash every day
    [Fact]
    public void T20_Deterministic()
    {
        var (a, _) = RoadWithRaider();
        var (b, _) = RoadWithRaider();
        for (int d = 0; d < 20; d++)
        {
            a.Game.Step(); b.Game.Step();
            Assert.Equal(a.StateHash(), b.StateHash());
            Assert.Equal(a.Economy.TollRoom(Side.Hand), b.Economy.TollRoom(Side.Hand));
        }
        Assert.Equal(a.Game.Events, b.Game.Events);
    }

    // m6-lane-tolls T20 (saves): a raid in progress saves and loads with the same state hash and plays on the same
    [Fact]
    public void T20_SaveLoadRoundTrip()
    {
        var (h, _) = RoadWithRaider();
        Days(h, 12);
        Assert.NotNull(h.Game.State.Economy.Tolls);
        string save = h.SaveWithSettings();
        var l = GameHost.Load(save, h.Settings, h.Data);
        Assert.Equal(h.StateHash(), l.StateHash());
        Assert.Equal(h.Economy.TollRoom(Side.Hand), l.Economy.TollRoom(Side.Hand));
        Assert.Equal(12, l.Tolls.RaidDays("Charter", Side.Hand));
        Assert.True(l.Tolls.RaidTimers(Side.Hand).Single().Cutting);
        Days(h, 5); Days(l, 5);
        Assert.Equal(h.StateHash(), l.StateHash());
    }

    // m6-lane-tolls T22: an old save (no toll state) loads with tolls on: H = 0, no timers, and the game goes on and starts paying
    [Fact]
    public void T22_OldSaveWithoutTollState()
    {
        var text = File.ReadAllText(Path.Combine(TestData.RepoRoot, "core.tests", "Setup", "saves", "before-praedra-rename.txt"));
        Assert.DoesNotContain("\"Tolls\"", text);
        var l = GameHost.Load(text);
        Assert.True(l.Settings.LaneTolls);
        Assert.Null(l.Game.State.Economy.Tolls);
        Assert.Equal(0, l.Economy.TollMark(Side.Hand));
        Assert.Equal(0, l.Economy.TollRoom(Side.Hand));
        l.Game.Step();
        Assert.NotNull(l.Game.State.Economy.Tolls);
        Assert.Equal(l.Tolls.RoomOf(Side.Hand, l.Tolls.PayingLinks(Side.Hand)), l.Economy.TollRoom(Side.Hand));
    }
}
