using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

// Difficulty levels of the computer opponent (core/AI/AiLevel.cs). The rules: ai/09 §6 (difficulty is an AI parameter set, not a head start),
// ai/12 D3 and economy-ai D4 (Paul 2026-10-12: Hard is smarter, never a cheat; the AI plays fair with fog of war at every level).
public class AiLevelTests
{
    private readonly ITestOutputHelper _out;
    public AiLevelTests(ITestOutputHelper o) { _out = o; }

    // ai/12 D3: every level reads only its side's fog-of-war view.
    [Theory]
    [InlineData(AiLevel.Easy)]
    [InlineData(AiLevel.Medium)]
    [InlineData(AiLevel.Hard)]
    public void EveryLevel_PlaysWithFog(AiLevel level) => Assert.True(AiLevels.For(level).UseFog);

    // ai/09 §6: Medium is the SimpleAiParams defaults with fog on, plus the Collective's guerrilla switches (AI trainer 2026-10-26, Paul: Medium
    // is balanced). The switches are DEFAULT off so the play tests pinned on the default params keep measuring what they measured; so those tests
    // measure Medium's Hand, and a Collective without the guerrilla. The Hand never reads the switches.
    // Since 2026-10-26 Medium also plays to win (AiLevels.PlayToWin: the win rush, three times the invasion troops, and since 2026-10-27 the
    // Collective's diplomats after Charter), for both sides.
    // Since 2026-10-27 the guerrilla also hunts a harvester seen in the yard (HarvesterYardValue, QA-58), and since 2026-11-07 the Collective
    // counts only the troops at its rally system as ready to invade (InvasionReadyAtRally, AI trainer), and sends known Talent on Burn the
    // Books only while it believes no known senser is at Charter (BooksTalentWindow). Since 2026-11-20 (the Hand's big start) the Medium
    // Collective reviews its military every 2 days (every day since 2026-12-21), the Hand every 3 (CollectiveMilitaryEvery). Since 2026-11-26 the Collective runs sector
    // campaigns at Medium and Hard (Campaign), and both sides walk agents stranded in an enemy system home first (StrandedAgentsHome).
    private static readonly string[] Guerrilla = { nameof(SimpleAiParams.SafeHearth), nameof(SimpleAiParams.Cells), nameof(SimpleAiParams.Guerrilla), nameof(SimpleAiParams.HarvesterYardValue), nameof(SimpleAiParams.InvasionReadyAtRally), nameof(SimpleAiParams.BooksTalentWindow), nameof(SimpleAiParams.CollectiveMilitaryEvery), nameof(SimpleAiParams.Campaign), nameof(SimpleAiParams.StrandedAgentsHome) };
    // AI trainer 2026-11-19: the game plan is on at every level (AiLevels.GamePlan), off in the SimpleAiParams DEFAULT.
    // AI trainer 2026-11-20: both sides found a construction yard when short of them (m2-construction §Founding), Easy only when none is left.
    private static readonly string[] Founding = { nameof(SimpleAiParams.FoundYardsBelow), nameof(SimpleAiParams.FoundYardSystems) };
    // the best navy (AI trainer 2026-11-26), SimpleAiNavyTests
    private static readonly string[] Navy =
    {
        nameof(SimpleAiParams.WorldsPerConstructionYard), nameof(SimpleAiParams.MaxConstructionYards), nameof(SimpleAiParams.YardsFromMargin),
        nameof(SimpleAiParams.ShipyardsPerSystem), nameof(SimpleAiParams.AdvancedShipyards), nameof(SimpleAiParams.RefitBelowPercent),
        nameof(SimpleAiParams.ShipResearchMissions), nameof(SimpleAiParams.ShipResearchValue), nameof(SimpleAiParams.DesiredShipyards),
        nameof(SimpleAiParams.HoldShipPercent), nameof(SimpleAiParams.GarrisonsFirstHoldsNavy),
    };
    // AI trainer 2026-11-27: the adaptive commander's shipped plans at Medium and Hard (SimpleAiCommanderTests)
    private static readonly string[] Commander = { nameof(SimpleAiParams.FortifyWorlds), nameof(SimpleAiParams.SiegeShields), nameof(SimpleAiParams.FrontPlans), nameof(SimpleAiParams.FrontMemory),
        nameof(SimpleAiParams.Neutralise), nameof(SimpleAiParams.NeutraliseElsewherePercent), nameof(SimpleAiParams.RefitAway),
        nameof(SimpleAiParams.ShieldsFeltDays), nameof(SimpleAiParams.RaidShieldsSeen), nameof(SimpleAiParams.WreckShields), nameof(SimpleAiParams.FighterWaitMax), nameof(SimpleAiParams.WinWallsForgetDays), nameof(SimpleAiParams.WinSiege), nameof(SimpleAiParams.GuardedOriginWait), nameof(SimpleAiParams.MissionRiskPercent),
        nameof(SimpleAiParams.ShelledSitePenalty), nameof(SimpleAiParams.CampaignSkipWon), nameof(SimpleAiParams.DeepSitePenalty), nameof(SimpleAiParams.InciteMinSupport),
        // far ahead, the Collective gathers one great fleet and ends the game (Dev lead 2026-12-28, CollectivePlansScenarioTests M9)
        nameof(SimpleAiParams.SiegeMusterPercent), nameof(SimpleAiParams.SiegeMusterCycleDays), nameof(SimpleAiParams.SiegeMusterMaxDays), nameof(SimpleAiParams.SiegeMusterCountAll), nameof(SimpleAiParams.SiegeMusterStrike), nameof(SimpleAiParams.SiegeMusterFinishing) }; // Rooster 2026-11-27, SimpleAiCollectivePlansTests; ShelledSiteTests (Maverick 2026-11-29); DeepSiteTests (Maverick 2026-11-30); InciteFloorTests (Maverick 2026-12-01)
    private static readonly string[] GamePlan = { nameof(SimpleAiParams.PlanSectorSpreadPercent), nameof(SimpleAiParams.PlanSystemSpreadPercent) };
    private static readonly string[] PlayToWin = { nameof(SimpleAiParams.WinRushDefenders), nameof(SimpleAiParams.InvasionRegimentTarget), nameof(SimpleAiParams.TroopCapacityTarget), nameof(SimpleAiParams.AfterCharterDiplomats) };

    [Fact]
    public void Medium_IsTheDefaultAiPlayingToWinPlusTheGuerrilla()
    {
        var d = new SimpleAiParams { UseFog = true }; var m = AiLevels.For(AiLevel.Medium);
        foreach (var prop in typeof(SimpleAiParams).GetProperties().Where(p => !Guerrilla.Contains(p.Name) && !PlayToWin.Contains(p.Name) && !GamePlan.Contains(p.Name) && !Founding.Contains(p.Name) && !Navy.Contains(p.Name) && !Commander.Contains(p.Name) && (p.PropertyType.IsValueType || p.PropertyType == typeof(double?))))
            Assert.True(Equals(prop.GetValue(d), prop.GetValue(m)), $"{prop.Name}: default {prop.GetValue(d)}, Medium {prop.GetValue(m)}");
        Assert.True(m.SafeHearth && m.Cells && m.Guerrilla && m.HarvesterYardValue > 0 && m.InvasionReadyAtRally && m.BooksTalentWindow);
        // AI trainer 2026-11-26 (Paul: plans that make sense): the Collective's sector campaigns, SimpleAiCampaignTests
        Assert.True(m.Campaign && AiLevels.For(AiLevel.Hard).Campaign && !AiLevels.For(AiLevel.Easy).Campaign && !d.Campaign);
        // AI trainer 2026-11-26: agents stranded in an enemy system walk home first, SimpleAiCampaignTests
        Assert.True(m.StrandedAgentsHome && AiLevels.For(AiLevel.Hard).StrandedAgentsHome && !AiLevels.For(AiLevel.Easy).StrandedAgentsHome && !d.StrandedAgentsHome);
        Assert.True(m.CollectiveMilitaryEvery > 0 && m.CollectiveMilitaryEvery < m.MilitaryEvery && d.CollectiveMilitaryEvery == 0);
        // AI trainer 2026-11-20 (Paul: a losing side must rebuild and fight to the end, smarter only): founding yards, off in the DEFAULT
        Assert.True(m.FoundYardsBelow > 0 && d.FoundYardsBelow == 0 && AiLevels.For(AiLevel.Easy).FoundYardsBelow > 0);
        // Rooster 2026-11-29 (Paul: "ai must SPEND"): the Collective founds yard worlds in parallel at Medium and Hard, not at Easy
        Assert.True(m.FoundYardSystems > 0 && AiLevels.For(AiLevel.Hard).FoundYardSystems > 0 && AiLevels.For(AiLevel.Easy).FoundYardSystems == 0 && d.FoundYardSystems == 0);
        Assert.False(d.SafeHearth || d.Cells || d.Guerrilla || d.HarvesterYardValue > 0 || d.InvasionReadyAtRally || d.BooksTalentWindow);
        Assert.True(m.PlanSectorSpreadPercent > 0 && m.PlanSystemSpreadPercent > 0 && d.PlanSectorSpreadPercent == 0 && d.PlanSystemSpreadPercent == 0);
        foreach (var level in new[] { AiLevel.Easy, AiLevel.Hard }) Assert.Equal(m.PlanSectorSpreadPercent, AiLevels.For(level).PlanSectorSpreadPercent);
        Assert.True(m.WinRushDefenders > d.WinRushDefenders && m.InvasionRegimentTarget > d.InvasionRegimentTarget && m.TroopCapacityTarget > d.TroopCapacityTarget && m.AfterCharterDiplomats > d.MaxDiplomats);
    }

    // ai/09 §6 Easy column: slower reviews, pick noise, one offensive at a time, fewer scouts and spies; nothing that changes the rules or the view.
    [Fact]
    public void Easy_IsHandicappedOnlyByJudgment()
    {
        var m = AiLevels.For(AiLevel.Medium); var e = AiLevels.For(AiLevel.Easy);
        Assert.True(e.MilitaryEvery > m.MilitaryEvery && e.ProductionEvery > m.ProductionEvery && e.EconomyEvery > m.EconomyEvery);
        Assert.True(e.PickNoisePercent > 0 && m.PickNoisePercent == 0);
        Assert.Equal(1, e.MaxOffensives);
        Assert.True(e.ScoutCount < m.ScoutCount && e.HqSpies < m.HqSpies);
        Assert.Equal(m.UseFog, e.UseFog);
    }

    // ai/12 D3 (Paul 2026-10-12: Hard is smarter, never a cheat): Hard changes only judgment, a military review every day and probe speculators on
    // the HQ hunt (bought at the normal price); every other parameter, the view included, is Medium's. (Finishing the war when far ahead was
    // Hard only until 2026-10-18; it is now every level's DEFAULT, see SimpleAiParams.FinishWhenAheadRatio.)
    [Fact]
    public void Hard_IsSmarterNotRicher()
    {
        var m = AiLevels.For(AiLevel.Medium); var h = AiLevels.For(AiLevel.Hard);
        Assert.True(h.MilitaryEvery < m.MilitaryEvery);
        Assert.True(h.HuntSpeculators > 0 && m.HuntSpeculators == 0);
        // AI trainer 2026-10-26: the Hard Collective keeps more agents out and raids more (Collective-only values; the Hand never reads them)
        // (AI trainer 2026-11-20: Medium's Collective-only review interval is not set at Hard, whose MilitaryEvery 1 is faster for both sides)
        Assert.Equal(0, h.CollectiveMilitaryEvery);
        var changed = new HashSet<string> { nameof(SimpleAiParams.MilitaryEvery), nameof(SimpleAiParams.CollectiveMilitaryEvery), nameof(SimpleAiParams.HuntSpeculators),
                                            nameof(SimpleAiParams.CellsForcesWanted), nameof(SimpleAiParams.CellsSubversion),
                                            nameof(SimpleAiParams.WatchLooks), nameof(SimpleAiParams.RaidStrikes),
                                            nameof(SimpleAiParams.CellsHops), nameof(SimpleAiParams.GuerrillaHops), // reach 6, AI trainer 2026-11-20
                                            nameof(SimpleAiParams.CampaignsAtOnce), // two campaigns at once, AI trainer 2026-11-26 (Paul: more simultaneous attacks with difficulty)
                                            nameof(SimpleAiParams.CollectiveAbductionInfoDays), // the Hard Collective acts on sightings up to 5 days old, its own knowledge (AI trainer 2026-11-28, QA-135)
                                            nameof(SimpleAiParams.CharterShields), // the Hard Hand walls Charter thicker, built and paid as any shield (AI trainer 2026-11-29, CharterShieldsTests)
                                            nameof(SimpleAiParams.CrisisScrapsSpareYards), nameof(SimpleAiParams.OptionalBuildsPaid), // the Hard Hand's upkeep crisis: idle yards before warships, no unpaid troops (AI trainer 2026-11-30, QA-140, CrisisSpareYardsTests)
                                            nameof(SimpleAiParams.DeepSitePenalty), nameof(SimpleAiParams.DeepSiteShelledFront), // the Hard Hand builds its economy deeper, 15 against Medium 5, and a deep world shelled lately counts as the front (AI trainer 2026-11-30, DeepSiteTests, QA-141)
                                            nameof(SimpleAiParams.SiegeMusterFinishing), // the Hard Collective gathers to break Charter's thick walls whenever it can (Rooster 2026-11-30), Medium only once it is far ahead (Dev lead 2026-12-28, CollectivePlansScenarioTests M9); how is the same at both
                                            nameof(SimpleAiParams.RefusedWallsFloor), // a refused landing means two shield generators at least (Rooster 2026-12-01, CollectivePlansScenarioTests W3)
                                            nameof(SimpleAiParams.SiegeStrikeFirst), // a ready pile strikes before it relieves, the Hearth apart (Rooster 2026-12-01, CollectivePlansScenarioTests M8)
                                            nameof(SimpleAiParams.HearthRefugeStronger), nameof(SimpleAiParams.HearthGuardInTransit), nameof(SimpleAiParams.HearthBesiegedLeaves), // the Hearth's moves (Rooster 2026-12-02, HearthSafetyScenarioTests)
                                            nameof(SimpleAiParams.OpeningFrontDelayDays), nameof(SimpleAiParams.OpeningFrontChoices), // the first blow is not foretold by the map (Rooster 2026-12-02, CollectivePlansScenarioTests O1, O2)
                                            nameof(SimpleAiParams.CampaignIdleDays), // a front that does nothing in its sector ends (Rooster 2026-12-02, CollectivePlansScenarioTests I1)
                                            nameof(SimpleAiParams.PinHearthShips), nameof(SimpleAiParams.HandReadsShellings), // the Hard Hand pins the Hearth (Paul 2026-12-04 card, HandPlansScenarioTests P1)
                                            nameof(SimpleAiParams.ReadTellsGarrison), // the Hard Hand reads the Collective's tells (2026-12-05, HandPlansScenarioTests R2)
                                            nameof(SimpleAiParams.GravityShipPercent), nameof(SimpleAiParams.RegimentRoles), // the Hard Collective uses its Snares and regiments (Rooster 2026-12-08, CollectiveTechUseTests)
                                            nameof(SimpleAiParams.HeavyGunsSense), // the Hard Collective keeps its ships out from under Covenant guns (Rooster 2026-12-09)
                                            nameof(SimpleAiParams.FastPaceRaidValuePerFacility), // at the fast build pace Hard keeps its raids, Medium conquers (Rooster 2026-12-20, FastPaceRaids below)
                                            nameof(SimpleAiParams.FacilityResearchValue), nameof(SimpleAiParams.SpareDesigners), nameof(SimpleAiParams.HearthCovenants), // the Hard Collective researches and builds the Hearth's walls (Rooster 2026-12-10, HearthWallsTests)
                                            nameof(SimpleAiParams.FighterAnswer), // the Hard Collective answers the Hand's fighters (Paul 2026-12-11, FighterAnswerTests)
                                            nameof(SimpleAiParams.BattleYardstick), nameof(SimpleAiParams.YardstickOneCarrier), // the Hard Hand buys by battles against the line it has seen, fighters on its best-value carrier (Maverick 2026-12-09/10, BattleYardstickTests)
                                            nameof(SimpleAiParams.AdvancedYards), nameof(SimpleAiParams.CovenantBatteries) }; // both Hard AIs build their advanced yards and Covenant IIs (Maverick 2026-12-08, SimpleAiTechTests)
        foreach (var prop in typeof(SimpleAiParams).GetProperties().Where(p => !changed.Contains(p.Name) && (p.PropertyType.IsValueType || p.PropertyType == typeof(string))))
            Assert.True(Equals(prop.GetValue(m), prop.GetValue(h)), $"{prop.Name}: Medium {prop.GetValue(m)}, Hard {prop.GetValue(h)}");
    }

    // m2-construction §Faster economy buildings FE-AI (Rooster 2026-12-20, #657): while mines, refineries and construction yards build at the
    // fast pace a raid is undone in half the time, so the Medium Collective values raids low there (5, not 0: raids stay, Ponytail on #657) and
    // takes worlds instead; Hard keeps its Classic-pace raid value (with 0 its Hearth fell more often). The Classic pace reads RaidValuePerFacility as before.
    [Fact]
    public void FastPaceRaids()
    {
        var m = AiLevels.For(AiLevel.Medium); var h = AiLevels.For(AiLevel.Hard);
        Assert.Equal(5, new SimpleAiParams().FastPaceRaidValuePerFacility);
        Assert.Equal(5, m.FastPaceRaidValuePerFacility);
        Assert.True(m.FastPaceRaidValuePerFacility > 0 && m.FastPaceRaidValuePerFacility < m.RaidValuePerFacility);
        Assert.Equal(h.RaidValuePerFacility, h.FastPaceRaidValuePerFacility);
    }

    // QA-135 follow-up (AI trainer 2026-11-28): the Hard Collective aims Abductions at sightings up to 5 days old, the Hard Hand at 2 (the DEFAULT).
    [Fact]
    public void HardCollective_ActsOnOlderSightingsThanTheHand()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.Equal(5, new SimpleAi(host, Side.Collective, hard).Params.AbductionInfoDays);
        Assert.Equal(2, new SimpleAi(host, Side.Hand, hard).Params.AbductionInfoDays);
        Assert.Equal(2, new SimpleAi(host, Side.Collective, AiLevels.For(AiLevel.Medium)).Params.AbductionInfoDays);
    }

    // A level sits on top of the base parameters the caller gives (a test or the runner may turn other switches).
    [Fact]
    public void Level_KeepsTheBaseParameters()
    {
        var b = new SimpleAiParams { UseFog = true, UseHarvester = false };
        Assert.False(AiLevels.For(AiLevel.Easy, b).UseHarvester);
        Assert.Equal(b with { SafeHearth = true, Cells = true, Guerrilla = true, HarvesterYardValue = 2000, InvasionReadyAtRally = true, BooksTalentWindow = true, CollectiveMilitaryEvery = 1, FoundYardsBelow = 1, PlanSectorSpreadPercent = 30, PlanSystemSpreadPercent = 15, WinRushDefenders = 20, InvasionRegimentTarget = 30, TroopCapacityTarget = 36, AfterCharterDiplomats = 8,
            WorldsPerConstructionYard = 5, MaxConstructionYards = 30, YardsFromMargin = true, ShipyardsPerSystem = 5, AdvancedShipyards = true,
            RefitBelowPercent = 50, ShipResearchMissions = 3, ShipResearchValue = 600, DesiredShipyards = 15, HoldShipPercent = 10, GarrisonsFirstHoldsNavy = true, Campaign = true, StrandedAgentsHome = true,
            FortifyWorlds = 1, SiegeShields = true, FrontPlans = true, FrontMemory = true, Neutralise = true, NeutraliseElsewherePercent = 100, RefitAway = true,
            ShieldsFeltDays = 120, RaidShieldsSeen = true, WreckShields = true, FighterWaitMax = 2, WinWallsForgetDays = 365, WinSiege = true, GuardedOriginWait = true, MissionRiskPercent = 50, ShelledSitePenalty = 10, FoundYardSystems = 8, CampaignSkipWon = true, DeepSitePenalty = 5, InciteMinSupport = 41,
            SiegeMusterPercent = 70, SiegeMusterCycleDays = 240, SiegeMusterMaxDays = 180, SiegeMusterCountAll = true, SiegeMusterStrike = true, SiegeMusterFinishing = true }, AiLevels.For(AiLevel.Medium, b));
    }

    [Theory]
    [InlineData("easy", AiLevel.Easy)]
    [InlineData("Normal", AiLevel.Medium)]
    [InlineData("MEDIUM", AiLevel.Medium)]
    [InlineData("hard", AiLevel.Hard)]
    public void Parse_ReadsTheLevelNames(string word, AiLevel level) => Assert.Equal(level, AiLevels.Parse(word));

    // ai/09 §6 row "concurrent offensive jobs": with MaxOffensives 1 the side never has two armed fleets (scouts aside) flying at once to
    // systems it does not hold. Measured on seed 2: 1 at most over 500 days.
    // A leg that only stops on the way to a held system is no offensive (2026-10-17, merge of main #57 into m0/importer: on seed 2 the Hand
    // sent fleets 329 on day 391 and 557 on day 397 to relieve Ilt, a held system under threat; the way was blocked, so each order flew the
    // first leg of the way around, to neutral Endevar, and the two were counted as two offensives at once on days 397-398. Relief is allowed
    // at any count, SimpleAiParams.MaxOffensives).
    [Trait("Category", "Play")]
    [Fact]
    public void Easy_RunsAtMostOneOffensiveAtATime()
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 2, Preset = StartPreset.MedA, Settings = Praedra.Core.Tests.Setup.DealSettings.ClassicLoyalty }); // the seed was picked with leader loyalty on
        var easy = AiLevels.For(AiLevel.Easy);
        var m = new AiMatch(h, easy, easy);
        int worst = 0, launches = 0;
        var goal = new Dictionary<int, string>(); // fleet id -> the goal of its last trip that stops on the way
        for (int day = 0; day < 500; day++)
        {
            m.Step();
            foreach (var o in m.Hand.Submitted.Concat(m.Collective.Submitted).Where(o => o.Kind == "Move"))
            {
                var w = o.Detail.Split(' ');
                int id = int.Parse(w[1]); int k = o.Detail.IndexOf(SimpleAi.OnTheWayTo, StringComparison.Ordinal);
                if (k >= 0) goal[id] = o.Detail[(k + SimpleAi.OnTheWayTo.Length)..]; else goal.Remove(id);
            }
            foreach (var side in new[] { Side.Hand, Side.Collective })
            {
                int n = h.Game.State.Fleets.Values.Count(f => f.Side == side && f.Ships.Count > 0 && f.Transit is { } t && h.Fleets.OwnerOf(t.Path[^1]) != side
                                                             && !(goal.TryGetValue(f.Id, out var g) && h.Fleets.OwnerOf(g) == side)
                                                             && h.Fleets.StrengthOf(f) > 0 && !IsScout(h, f));
                worst = Math.Max(worst, n);
            }
            launches += m.Hand.Submitted.Concat(m.Collective.Submitted).Count(o => o.Kind == "Move");
        }
        _out.WriteLine($"most armed fleets flying to systems not held at once: {worst}; moves {launches}");
        Assert.True(worst <= 1, $"{worst} armed fleets flew to systems not held at once");
        Assert.True(launches > 0);
    }

    private static bool IsScout(GameHost h, Praedra.Core.Fleets.Fleet f) =>
        f.Ships.Count == 1 && h.Economy.Find(f.Ships[0]) is { } o && o.Class is "Bond" or "Mule";
}
