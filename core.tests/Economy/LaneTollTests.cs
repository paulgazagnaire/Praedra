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
        Assert.True(s.RaidCutRamp);
        var h = GameHost.New(1);
        Assert.True(h.Tolls.LaneTolls); Assert.True(h.Economy.LaneTolls);
        Assert.True(h.Tolls.TollNeedsBothStops && h.Tolls.GuardStopsCut && h.Tolls.DefendedStopsImmune && h.Tolls.EnemyTollsHidden && h.Tolls.RaidCutRamp);
        Assert.False(GameHost.New(1, new GameSettings { RaidCutRamp = false }).Tolls.RaidCutRamp);
        Assert.Equal(new TollParams(), h.Tolls.Params);
    }

    // m6-lane-tolls §Numbers: the data file holds exactly the sheet's numbers (the record's defaults)
    [Fact]
    public void Numbers_TheFileIsTheSheet()
    {
        var p = TollParams.Load(Path.Combine(TestData.DesignDir, TollParams.FileName));
        Assert.Equal(new TollParams(), p);
        Assert.Equal((15, 500, 10, 20, 1, 10, 2), (p.TollPerLink, p.TollCap, p.CapitalBonusHandPercent, p.CapitalBonusCollectivePercent, p.CapitalJoinHops, p.RaidCutDelay, p.RaidCutReach));
        Assert.Equal(new[] { 4, 7, 10, 12 }, p.RampStepDays.Items);
        Assert.Equal(2, p.RampLinksPerStep);
        Assert.Equal(p, GameData.Default.Tolls);
    }

    // m6-lane-tolls §Numbers: the ramp days are a ';' list, ascending, each at least 1
    [Fact]
    public void Numbers_RampDaysList()
    {
        string File(string days) => string.Join("\n", "key,value,source", "toll_per_link,15,x", "toll_cap,500,x", "capital_bonus_hand_percent,10,x",
            "capital_bonus_collective_percent,20,x", "capital_join_hops,1,x", "raid_cut_delay_days,10,x", "raid_cut_reach_links,2,x",
            $"ramp_step_days,{days},x", "ramp_links_per_step,2,x");
        Assert.Equal(new[] { 2, 5 }, TollParams.Parse(File("2; 5")).RampStepDays.Items);
        Assert.Equal(new[] { 6 }, TollParams.Parse(File("6")).RampStepDays.Items);
        foreach (var bad in new[] { "7;4", "4;4", "0;3", "x", "" })
            Assert.Throws<Praedra.Core.Data.DataLoadException>(() => TollParams.Parse(File(bad)));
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

    // m6-lane-tolls T-4: the screens' query names the links that earn the bonus: all 6 with the capital on the road, none once its stretch is broken off
    [Fact]
    public void T_4_JoinedLinksQuery()
    {
        var h = Host();
        Hold(h, Side.Hand, Road);
        Days(h, 1);
        Assert.Equal(h.Tolls.PayingLinks(Side.Hand), h.Tolls.JoinedLinks(Side.Hand));
        Assert.Equal(10, h.Tolls.BonusPercentOf(Side.Hand));
        Assert.Equal(20, h.Tolls.BonusPercentOf(Side.Collective));
        var h2 = Host();
        Hold(h2, Side.Hand, "Pyrite", "Hartwell", "Stibium", "Tiryal", "Nalivol", "Lowlight"); // Ardlinn neutral, the capital not held
        Days(h2, 1);
        Assert.Empty(h2.Tolls.JoinedLinks(Side.Hand));
        Assert.Equal(4, h2.Tolls.PayingLinks(Side.Hand).Count);
        Assert.True(h.Tolls.NearCapital(Side.Hand, "Charter"));
        Assert.True(h.Tolls.NearCapital(Side.Hand, "Pyrite"));      // one lane from Charter (CapitalJoinHops 1)
        Assert.False(h.Tolls.NearCapital(Side.Hand, "Stibium"));
        Assert.False(h2.Tolls.NearCapital(Side.Hand, "Pyrite"));    // the capital not held: no capital, nothing near it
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

    private static readonly GameSettings RampOff = new() { RaidCutRamp = false }; // the 2026-12-03 rule (m6-lane-tolls §T-5 Ramp off)

    private static (GameHost H, int Raider) RoadWithRaider(GameSettings? s = null, string at = "Charter", string ship = "Dodger")
    {
        var h = Host(s);
        Hold(h, Side.Hand, Road);
        int raider = h.Fleets.AddFleet(Side.Collective, "Raider", new[] { ship }, at);
        return (h, raider);
    }

    // m6-lane-tolls T8: RaidCutRamp off: an armed Collective fleet at the capital: the countdown runs 9..1, the cut starts in the 6.65 where the
    // counter is 10 and takes the four links one stop around it; the far links are no longer joined to the capital: 99 -> 30. Events for both sides.
    [Fact]
    public void T8_RaiderCutsOnDayTen()
    {
        var (h, _) = RoadWithRaider(RampOff);
        var countdown = new List<int>();
        for (int d = 1; d <= 9; d++)
        {
            h.Game.Step();
            int days = h.Tolls.RaidDays("Charter", Side.Hand);
            Assert.Equal(d, days);
            countdown.Add(h.Tolls.DaysToMoreCut(days, 4)!.Value);
            Assert.Equal(h.Tolls.Params.RaidCutDelay - days, countdown[^1]);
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

    // m6-lane-tolls T9: as T8 (ramp off), the raider leaves on day 15: TollsRestored in that Step's 6.65, toll room back to 99
    [Fact]
    public void T9_LeavingRestoresTheSameDay()
    {
        var (h, raider) = RoadWithRaider(RampOff);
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

    // m6-lane-tolls T10: RaidCutRamp off: a one-day gap resets the count: days 1 to 6, gone day 7, back days 8 to 17: the cut comes on day 17, not day 10
    [Fact]
    public void T10_OneDayGapResets()
    {
        var (h, raider) = RoadWithRaider(RampOff);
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

    // m6-lane-tolls T11: a Hand armed fleet at the same stop (a guard) keeps the counter at 0: nothing is cut (ramp on, DEFAULT; with GuardStopsCut
    // off the ramp cuts 2 links on day 4 and 2 more on day 7)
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
            Assert.True(tolls.RaidCutRamp);
            Assert.Equal(rule ? 0 : 2, g.Events.OfType<TollsCut>().Count());
            Assert.Equal(rule ? 99 : 30, eco.TollRoom(Side.Hand));
        }
    }

    // m6-lane-tolls T12: two Collective fleets taking turns with no empty day make one timer: ramp off, the cut comes on day 10
    [Fact]
    public void T12_FleetsTakingTurnsShareOneTimer()
    {
        var (h, a) = RoadWithRaider(RampOff);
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

    // m6-lane-tolls T12 (ramp on, DEFAULT): the same turns make one timer: 2 links on day 4, 2 more on day 7 (the second fleet came on day 6)
    [Fact]
    public void T12_FleetsTakingTurnsShareOneTimer_Ramp()
    {
        var (h, a) = RoadWithRaider();
        int b = h.Fleets.AddFleet(Side.Collective, "Second", new[] { "Dodger" }, Away);
        Days(h, 3);
        Assert.Empty(Events<TollsCut>(h));
        Days(h, 2);                                // days 4 and 5
        Assert.Equal(4, Assert.Single(Events<TollsCut>(h)).Day);
        h.Game.State.Fleets[a].At = Away;
        h.Game.State.Fleets[b].At = "Charter";
        Days(h, 2);                                // days 6 and 7: the second fleet keeps the count
        Assert.Equal(7, h.Tolls.RaidDays("Charter", Side.Hand));
        Assert.Equal(new[] { 4, 7 }, Events<TollsCut>(h).Select(e => e.Day));
        Assert.Empty(Events<TollsRestored>(h));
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
        Days(h, 7); // ramp on (DEFAULT): ring 1 on day 4, the ring 2 link on day 7; the reach of the Road here is 3
        var cuts = Events<TollsCut>(h);
        Assert.Equal(new[] { 4, 7 }, cuts.Select(e => e.Day));
        Assert.Equal(new[] { "Charter Road:Charter-Pyrite", "Charter Road:Pyrite-Hartwell", "Charter Road:Hartwell-Stibium" }, cuts.SelectMany(e => e.Links.Items));
        Assert.Equal(new[] { "Charter Road:Charter-Pyrite", "Charter Road:Pyrite-Hartwell", "Charter Road:Hartwell-Stibium" }, h.Tolls.CutLinks(Side.Hand).Select(l => l.Key));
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

    // m6-lane-tolls T16: the reach: 4 links on an ordinary stop, 2 at a route end, up to 8 where two routes cross (Decided, no cap); a raider at
    // the Nutrix junction with everything around held cuts all 8 (ramp off here: at once on day 10; the ramp is T24)
    [Fact]
    public void T16_JunctionReach()
    {
        var h = Host(RampOff);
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
        Assert.Equal(30, h.Economy.TollRoom(Side.Hand));                   // the Road fully cut
        Assert.Equal(2, Events<TollsCut>(h).Count);                         // days 4 and 7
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
        Assert.Equal(2, Events<TollsCut>(h).Count);     // ramp on: days 4 and 7
        Assert.Equal(2, Events<TollsCutByYou>(h).Count);
        Assert.All(Events<TollsCut>(h), cut => Assert.Equal(1, h.Game.AudienceOf(cut.Index)));       // the Hand only
        Assert.All(Events<TollsCutByYou>(h), byYou => Assert.Equal(2, h.Game.AudienceOf(byYou.Index))); // the Collective only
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

    // ------------------------------------------------------------------ the ramp (RaidCutRamp, DEFAULT on; RampStepDays 4;7;10;12, RampLinksPerStep 2)

    private static readonly string[] CharterRing1 = { "Charter Road:Charter-Pyrite", "Trunk Line:Charter-Gemina Major" };
    private static readonly string[] CharterRing2 = { "Charter Road:Pyrite-Hartwell", "Trunk Line:Gemina Major-Gemina Minor" };

    // m6-lane-tolls T-5 Ramp: links cut = min(reach, 2 x the listed days <= counter): 0 on days 1-3, 2 on 4-6, 4 on 7-9, 6 on 10-11, 8 from 12;
    // ramp off: nothing before RaidCutDelay, then the whole reach
    [Fact]
    public void T_5_RampCount()
    {
        var h = Host();
        int[] junction = { 0, 0, 0, 0, 2, 2, 2, 4, 4, 4, 6, 6, 8, 8, 8 };   // index = counter
        int[] plain = { 0, 0, 0, 0, 2, 2, 2, 4, 4, 4, 4, 4, 4, 4, 4 };
        for (int d = 1; d < junction.Length; d++)
        {
            Assert.Equal(junction[d], h.Tolls.CutCount(d, 8));
            Assert.Equal(plain[d], h.Tolls.CutCount(d, 4));
            Assert.Equal(Math.Min(7, junction[d]), h.Tolls.CutCount(d, 7));
        }
        h.Tolls.RaidCutRamp = false;
        for (int d = 1; d < 15; d++) Assert.Equal(d >= 10 ? 8 : 0, h.Tolls.CutCount(d, 8));
    }

    // m6-lane-tolls T23: ramp on, raider at the capital (an ordinary stop, reach 4) from day 1: days 1-3 nothing cut, 99; days 4-6 ring 1 (the two
    // links at Charter) cut, 66 (the far two links of each side are still joined to Charter by one lane); from day 7 ring 2 too, 30. TollsCut and
    // TollsCutByYou on day 4 and day 7, each with the 2 newly cut links only.
    [Fact]
    public void T23_RampAtAnOrdinaryStop()
    {
        var (h, _) = RoadWithRaider();
        var room = new List<int>();
        for (int d = 1; d <= 14; d++) { h.Game.Step(); room.Add(h.Economy.TollRoom(Side.Hand)); }
        Assert.Equal(new[] { 99, 99, 99, 66, 66, 66, 30, 30, 30, 30, 30, 30, 30, 30 }, room);
        var cuts = Events<TollsCut>(h);
        Assert.Equal(new[] { 4, 7 }, cuts.Select(e => e.Day));
        Assert.Equal(CharterRing1, cuts[0].Links.Items);
        Assert.Equal(CharterRing2, cuts[1].Links.Items);
        Assert.All(cuts, e => Assert.Equal((Side.Hand, "Charter"), (e.Side, e.Stop)));
        var byYou = Events<TollsCutByYou>(h);
        Assert.Equal(cuts.Select(e => (e.Day, e.Links)), byYou.Select(e => (e.Day, e.Links)));
        Assert.All(byYou, e => Assert.Equal((Side.Collective, Side.Hand), (e.Side, e.Victim)));
        Assert.Equal(CharterRing1.Concat(CharterRing2).OrderBy(k => h.Tolls.LinkOf(k)!.Order), h.Tolls.CutLinks(Side.Hand).Select(l => l.Key));
        Assert.Empty(Events<TollsRestored>(h));
    }

    private static GameHost JunctionRaid(string stop)
    {
        var h = Host();
        Hold(h, Side.Hand, h.Tolls.CutReach(stop).SelectMany(l => new[] { l.A, l.B }).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray());
        h.Fleets.AddFleet(Side.Collective, "Raider", new[] { "Dodger" }, stop);
        return h;
    }

    // m6-lane-tolls T24: ramp on, raider at a junction of two routes with reach 8 (Nutrix; Ouvaren too): 2, 4, 6, 8 links cut on days 4, 7, 10,
    // 12, nothing on days 1-3; ring 1 (the 4 links at the stop) before any ring 2 link; inside a ring by route name, then stop order
    [Fact]
    public void T24_RampAtAJunction()
    {
        foreach (var stop in new[] { "Nutrix", "Ouvaren" })
        {
            var h = JunctionRaid(stop);
            Assert.Equal(8, h.Tolls.WouldCut(stop, Side.Hand).Count);
            var count = new List<int>();
            for (int d = 1; d <= 14; d++) { h.Game.Step(); count.Add(h.Tolls.CutLinks(Side.Hand).Count); }
            Assert.Equal(new[] { 0, 0, 0, 2, 2, 2, 4, 4, 4, 6, 6, 8, 8, 8 }, count);
            var cuts = Events<TollsCut>(h);
            Assert.Equal(new[] { 4, 7, 10, 12 }, cuts.Select(e => e.Day));
            var order = cuts.SelectMany(e => e.Links.Items).Select(k => h.Tolls.LinkOf(k)!).ToList();
            Assert.Equal(h.Tolls.CutOrder(stop), order);
            Assert.All(order.Take(4), l => Assert.True(l.Touches(stop)));   // ring 1 first
            Assert.All(order.Skip(4), l => Assert.False(l.Touches(stop)));  // then ring 2
            foreach (var ring in new[] { order.Take(4).ToList(), order.Skip(4).ToList() })
                Assert.Equal(ring.OrderBy(l => l.Route, StringComparer.Ordinal).ThenBy(l => l.Order), ring); // route name, then stop order
            Assert.Equal(0, h.Economy.TollRoom(Side.Hand));
        }
    }

    // m6-lane-tolls T25: ramp on, raider at Pyrite (reach 7): 2, 4, 6, 7 links on days 4, 7, 10, 12
    [Fact]
    public void T25_RampAtPyrite()
    {
        var h = JunctionRaid("Pyrite");
        Assert.Equal(7, h.Tolls.WouldCut("Pyrite", Side.Hand).Count);
        var count = new List<int>();
        for (int d = 1; d <= 14; d++) { h.Game.Step(); count.Add(h.Tolls.CutLinks(Side.Hand).Count); }
        Assert.Equal(new[] { 0, 0, 0, 2, 2, 2, 4, 4, 4, 6, 6, 7, 7, 7 }, count);
        Assert.Equal(new[] { (4, 2), (7, 2), (10, 2), (12, 1) }, Events<TollsCut>(h).Select(e => (e.Day, e.Links.Items.Count)));
    }

    // m6-lane-tolls T26: ramp on, raider at Charter days 1-5, gone day 6, back day 7: 2 links cut on days 4-5; all restored on day 6
    // (TollsRestored); back on day 7 the counter is 1, and the next cut comes on day 10
    [Fact]
    public void T26_RampOneDayGapResets()
    {
        var (h, raider) = RoadWithRaider();
        Days(h, 5);
        Assert.Equal(CharterRing1, Assert.Single(Events<TollsCut>(h)).Links.Items);
        Assert.Equal(66, h.Economy.TollRoom(Side.Hand));
        h.Game.State.Fleets[raider].At = Away;
        Days(h, 1);                                                    // day 6
        var back = Assert.Single(Events<TollsRestored>(h));
        Assert.Equal(6, back.Day);
        Assert.Equal(CharterRing1, back.Links.Items);
        Assert.Equal(99, h.Economy.TollRoom(Side.Hand));
        Assert.Empty(h.Tolls.RaidTimers(Side.Hand));
        h.Game.State.Fleets[raider].At = "Charter";
        Days(h, 1);                                                    // day 7
        Assert.Equal(1, h.Tolls.RaidDays("Charter", Side.Hand));
        Days(h, 2);                                                    // days 8, 9
        Assert.Single(Events<TollsCut>(h));
        Assert.Equal(99, h.Economy.TollRoom(Side.Hand));
        Days(h, 1);                                                    // day 10
        var again = Events<TollsCut>(h);
        Assert.Equal(new[] { 4, 10 }, again.Select(e => e.Day));
        Assert.Equal(CharterRing1, again[1].Links.Items);              // starts again at 2, nearest first
    }

    // m6-lane-tolls T27: ramp on, raider at Charter from day 1, a Hand armed fleet arrives on day 5: that day the counter is 0 and the 2 cut links
    // are restored. Armed fleets of both sides at one system fight in step 5 of the full game, so (as T11) a game with the fleets, the economy,
    // the defences and the tolls only.
    [Fact]
    public void T27_RampGuardRestores()
    {
        var d = GameData.Default;
        var g = new Game(1);
        var fleets = Praedra.Core.Fleets.FleetModule.Attach(g, d.Galaxy, d.Ships, d.Blockade);
        var eco = EconomyModule.Attach(g, d.Galaxy, d.Slots, d.Costs.WithMaintenance("Dodger", 0).WithMaintenance("Mandate", 0), fleets);
        var def = Praedra.Core.Defenses.DefenseModule.Attach(eco, fleets, d.Defenses);
        var tolls = TollModule.Attach(g, d.Galaxy, fleets, eco, def, d.Tolls);
        Assert.True(tolls.RaidCutRamp);
        foreach (var s in Road) fleets.SetOwner(s, Side.Hand);
        fleets.AddFleet(Side.Collective, "Raider", new[] { "Dodger" }, "Charter");
        for (int day = 1; day <= 4; day++) g.Step();
        Assert.Equal(CharterRing1, Assert.Single(g.Events.OfType<TollsCut>()).Links.Items);
        Assert.Equal(66, eco.TollRoom(Side.Hand));
        fleets.AddFleet(Side.Hand, "Guard", new[] { "Mandate" }, "Charter");
        g.Step();                                                      // day 5
        Assert.Equal(0, tolls.RaidDays("Charter", Side.Hand));
        var back = Assert.Single(g.Events.OfType<TollsRestored>());
        Assert.Equal(5, back.Day);
        Assert.Equal(CharterRing1, back.Links.Items);
        Assert.Empty(tolls.CutLinks(Side.Hand));
        Assert.Equal(99, eco.TollRoom(Side.Hand));
        for (int day = 6; day <= 14; day++) g.Step();
        Assert.Single(g.Events.OfType<TollsCut>());
    }

    // m6-lane-tolls T28: ramp on, raider at a stop with a completed defence: nothing cut on any day, no timer
    [Fact]
    public void T28_RampDefendedStopCutsNothing()
    {
        foreach (var stop in new[] { "Charter", "Nutrix" })
        {
            var h = stop == "Charter" ? RoadWithRaider().H : JunctionRaid(stop);
            h.Economy.AddFacility(stop, FacilityKind.CovenantI);
            for (int d = 1; d <= 14; d++)
            {
                h.Game.Step();
                Assert.Equal(0, h.Tolls.RaidDays(stop, Side.Hand));
                Assert.Empty(h.Tolls.CutLinks(Side.Hand));
            }
            Assert.Empty(Events<TollsCut>(h));
        }
    }

    // m6-lane-tolls T29: RaidCutRamp off is the 2026-12-03 rule (as T8): nothing cut before the counter is 10, then the whole reach at once in one
    // event; at a junction all 8 on day 10. The old-AI game with the switch off gives the pin from before the ramp (SimpleAiAgentsTests).
    [Fact]
    public void T29_RampOffIsTheOldRule()
    {
        var (h, _) = RoadWithRaider(RampOff);
        Assert.False(h.Tolls.RaidCutRamp);
        for (int d = 1; d <= 9; d++) { h.Game.Step(); Assert.Empty(h.Tolls.CutLinks(Side.Hand)); Assert.Equal(99, h.Economy.TollRoom(Side.Hand)); }
        h.Game.Step();
        var cut = Assert.Single(Events<TollsCut>(h));
        Assert.Equal((10, 4), (cut.Day, cut.Links.Items.Count));
        Assert.Equal(cut.Links.Items, h.Tolls.CutLinks(Side.Hand).Select(l => l.Key)); // link order, as before the ramp
        Days(h, 5);
        Assert.Single(Events<TollsCut>(h));
        var j = Host(RampOff);
        Hold(j, Side.Hand, j.Tolls.CutReach("Nutrix").SelectMany(l => new[] { l.A, l.B }).Distinct().ToArray());
        j.Fleets.AddFleet(Side.Collective, "Raider", new[] { "Dodger" }, "Nutrix");
        Days(j, 9);
        Assert.Empty(Events<TollsCut>(j));
        Days(j, 1);
        Assert.Equal(8, Assert.Single(Events<TollsCut>(j)).Links.Items.Count);
    }

    // m6-lane-tolls T30: the alert's numbers (the text is built from them in the viewer, GameScreen.Attention.cs): at a junction of reach 8,
    // day 1 "tolls cut in 3 days"; day 4 "2 links cut, more in 3 days"; day 10 "6 links cut, more in 2 days"; once the reach is cut, no "more"
    // (day 12 there; day 7 at the Road's Charter, reach 4). Ramp off: "tolls cut in N days", N = RaidCutDelay - counter.
    [Fact]
    public void T30_RampAlertNumbers()
    {
        var h = JunctionRaid("Nutrix");
        var seen = new Dictionary<int, (bool Cutting, int Cut, int? K)>();
        for (int d = 1; d <= 13; d++)
        {
            h.Game.Step();
            var r = Assert.Single(h.Tolls.RaidTimers(Side.Hand));
            Assert.Equal(d, r.Days);
            seen[d] = (r.Cutting, r.CutLinks.Count, h.Tolls.DaysToMoreCut(r.Days, h.Tolls.WouldCut("Nutrix", Side.Hand).Count));
        }
        Assert.Equal((false, 0, (int?)3), seen[1]);
        Assert.Equal((false, 0, (int?)1), seen[3]);
        Assert.Equal((true, 2, (int?)3), seen[4]);
        Assert.Equal((true, 4, (int?)3), seen[7]);
        Assert.Equal((true, 6, (int?)2), seen[10]);
        Assert.Equal((true, 6, (int?)1), seen[11]);
        Assert.Equal((true, 8, (int?)null), seen[12]);
        Assert.Equal((true, 8, (int?)null), seen[13]);
        Assert.Equal(3, h.Tolls.DaysToMoreCut(4, 4));
        Assert.Null(h.Tolls.DaysToMoreCut(7, 4));                      // an ordinary stop is fully cut on day 7
        h.Tolls.RaidCutRamp = false;
        Assert.Equal(9, h.Tolls.DaysToMoreCut(1, 4));
        Assert.Null(h.Tolls.DaysToMoreCut(10, 4));
    }

    // m6-lane-tolls T20 (saves, ramp on): a raid saved mid-ramp (day 5, 2 links cut) loads with the same state hash, and both games cut the next
    // 2 links on day 7 with the same events
    [Fact]
    public void T20_SaveLoadMidRamp()
    {
        var (h, _) = RoadWithRaider();
        Days(h, 5);
        Assert.Equal(2, h.Tolls.CutLinks(Side.Hand).Count);
        var l = GameHost.Load(h.SaveWithSettings(), null, h.Data);
        Assert.True(l.Settings.RaidCutRamp);
        Assert.Equal(h.StateHash(), l.StateHash());
        Assert.Equal(66, l.Economy.TollRoom(Side.Hand));
        int hFrom = h.Game.Events.Count, lFrom = l.Game.Events.Count;
        Days(h, 3); Days(l, 3);
        Assert.Equal(h.StateHash(), l.StateHash());
        Assert.Equal(CharterRing2, Assert.Single(Events<TollsCut>(l, lFrom)).Links.Items);
        Assert.Equal(Events<TollsCut>(h, hFrom).Single().Links, Events<TollsCut>(l, lFrom).Single().Links);
    }

    /// <summary>A save of a ramp-off game with RaidCutRamp taken out of its settings line (as main wrote it before the ramp), loaded with the
    /// ramp on (DEFAULT); same state hash.</summary>
    private static GameHost OldSave(GameHost h)
    {
        string text = h.SaveWithSettings();
        Assert.Contains("\"RaidCutRamp\":false", text);
        text = System.Text.RegularExpressions.Regex.Replace(text, "\"RaidCutRamp\":false,?", "");
        Assert.DoesNotContain("RaidCutRamp", text);
        var l = GameHost.Load(text, null, h.Data);
        Assert.True(l.Settings.RaidCutRamp);
        Assert.True(l.Tolls.RaidCutRamp);
        Assert.Equal(h.StateHash(), l.StateHash());
        return l;
    }

    // m6-lane-tolls T22 (ramp): a save from before the ramp (its settings line has no RaidCutRamp) loads with the ramp on (DEFAULT) and its running
    // timers go on: a counter of 5 with nothing cut cuts ring 1 on its next day (6 is past the ramp day 4) and ring 2 on day 7; a full cut from
    // the old rule (counter 12) stays whole with no new event
    [Fact]
    public void T22_OldSaveWithARunningTimer()
    {
        var (running, _) = RoadWithRaider(RampOff);
        Days(running, 5);
        Assert.Equal(5, running.Tolls.RaidDays("Charter", Side.Hand));
        Assert.False(Assert.Single(running.Tolls.RaidTimers(Side.Hand)).Cutting);
        var a = OldSave(running);
        int from = a.Game.Events.Count;
        Days(a, 1);                                                    // counter 6
        Assert.Equal(CharterRing1, Assert.Single(Events<TollsCut>(a, from)).Links.Items);
        Assert.Equal(66, a.Economy.TollRoom(Side.Hand));
        Days(a, 1);                                                    // counter 7
        Assert.Equal(CharterRing2, Events<TollsCut>(a, from)[1].Links.Items);
        Assert.Equal(30, a.Economy.TollRoom(Side.Hand));

        var (cut, _) = RoadWithRaider(RampOff);
        Days(cut, 12);
        Assert.Equal(4, cut.Tolls.CutLinks(Side.Hand).Count);
        var b = OldSave(cut);
        from = b.Game.Events.Count;
        Days(b, 3);
        Assert.Empty(Events<TollsCut>(b, from));
        Assert.Equal(4, b.Tolls.CutLinks(Side.Hand).Count);
        Assert.Equal(30, b.Economy.TollRoom(Side.Hand));
    }

    // m6-lane-tolls T31: ramp on, raider at the Nutrix junction, 4 cut on day 7 (ring 1); the Collective takes the far end of one cut link before
    // day 8: that link (and the ring 2 link beyond it) leaves the count, and on day 8 the next nearest held link in reach is cut with its own
    // TollsCut, still 4 cut. The Hand takes the stop back before day 9: the link rejoins the count, is cut again with its own TollsCut, and the
    // ring 2 link it displaces pays again with no event.
    [Fact]
    public void T31_RampCountsHeldLinks()
    {
        var h = JunctionRaid("Nutrix");
        Days(h, 7);
        var ring1 = h.Tolls.CutOrder("Nutrix").Take(4).ToList();
        Assert.Equal(ring1.Select(l => l.Key).OrderBy(k => h.Tolls.LinkOf(k)!.Order), h.Tolls.CutLinks(Side.Hand).Select(l => l.Key));
        var lost = ring1[0];
        string far = lost.Other("Nutrix");
        int from = h.Game.Events.Count;
        Hold(h, Side.Collective, far);
        Assert.False(h.Tolls.IsHeld(lost, Side.Hand));
        var heldOrder = h.Tolls.CutOrder("Nutrix").Where(l => h.Tolls.IsHeld(l, Side.Hand)).ToList();
        Days(h, 1);                                                    // day 8
        Assert.Equal(8, h.Tolls.RaidDays("Nutrix", Side.Hand));
        var cut8 = h.Tolls.CutLinks(Side.Hand);
        Assert.Equal(4, cut8.Count);
        Assert.DoesNotContain(lost, cut8);
        Assert.Equal(heldOrder.Take(4).OrderBy(l => l.Order), cut8);   // the 4 nearest still held
        var next = Assert.Single(heldOrder.Take(4), l => !ring1.Contains(l));
        var e8 = Assert.Single(Events<TollsCut>(h, from));
        Assert.Equal(8, e8.Day);
        Assert.Equal(new[] { next.Key }, e8.Links.Items);
        Assert.Equal(new[] { next.Key }, Assert.Single(Events<TollsCutByYou>(h, from)).Links.Items);
        Assert.Empty(Events<TollsRestored>(h, from));

        from = h.Game.Events.Count;
        Hold(h, Side.Hand, far);
        Days(h, 1);                                                    // day 9: retaken, it rejoins the count
        Assert.Equal(ring1.OrderBy(l => l.Order), h.Tolls.CutLinks(Side.Hand));
        var e9 = Assert.Single(Events<TollsCut>(h, from));
        Assert.Equal(9, e9.Day);
        Assert.Equal(new[] { lost.Key }, e9.Links.Items);
        Assert.Empty(Events<TollsRestored>(h, from));                   // the displaced ring 2 link pays again with no event
    }

    // m6-lane-tolls T32: a save from before the ramp with a raider at the Nutrix junction on counter 10, all 8 links cut (the old rule), loads with
    // the ramp on: its next day (counter 11) has the ramp count, 6 cut, with no event; on day 12 the 2 nearest missing links are cut again, 8
    [Fact]
    public void T32_OldSaveAtAJunctionMidRaid()
    {
        var old = Host(RampOff);
        Hold(old, Side.Hand, old.Tolls.CutReach("Nutrix").SelectMany(l => new[] { l.A, l.B }).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray());
        old.Fleets.AddFleet(Side.Collective, "Raider", new[] { "Dodger" }, "Nutrix");
        Days(old, 10);
        Assert.Equal(10, old.Tolls.RaidDays("Nutrix", Side.Hand));
        Assert.Equal(8, old.Tolls.CutLinks(Side.Hand).Count);
        var l = OldSave(old);
        Assert.Equal(8, l.Tolls.CutLinks(Side.Hand).Count);           // as saved, until its next slot 6.65
        int from = l.Game.Events.Count;
        Days(l, 1);                                                    // counter 11
        Assert.Equal(11, l.Tolls.RaidDays("Nutrix", Side.Hand));
        Assert.Equal(l.Tolls.CutOrder("Nutrix").Take(6).OrderBy(x => x.Order), l.Tolls.CutLinks(Side.Hand));
        Assert.Empty(Events<TollsCut>(l, from));
        Assert.Empty(Events<TollsRestored>(l, from));                  // the 2 far links pay again silently
        Assert.Empty(Events<TollsCutByYou>(l, from));
        Days(l, 1);                                                    // counter 12
        Assert.Equal(8, l.Tolls.CutLinks(Side.Hand).Count);
        Assert.Equal(l.Tolls.CutOrder("Nutrix").Skip(6).Select(x => x.Key), Assert.Single(Events<TollsCut>(l, from)).Links.Items);
        Assert.Equal(0, l.Economy.TollRoom(Side.Hand));
    }
}
