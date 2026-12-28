namespace Praedra.Core.AI;

/// <summary>
/// How well the computer opponent plays. Every level sees only its side's fog-of-war view and gets no hidden bonus (ai/12 D3, Paul
/// 2026-10-12: Hard is smarter, never a cheat; economy-ai D4). The Classic head start (more systems and forces at setup, setup-victory/02) is a
/// separate setup choice (StartPreset), so a player can mix the two. rule: ai/09 §6 (difficulty is an AI parameter set, not a head start).
/// </summary>
public enum AiLevel
{
    /// <summary>Today's AI, handicapped: slower reviews, one offensive at a time, sometimes a worse target, fewer scouts and spies.</summary>
    Easy,
    /// <summary>The DEFAULT AI (<see cref="SimpleAiParams"/> defaults) playing to win, plus the Collective's guerrilla (SafeHearth, Cells, Guerrilla).</summary>
    Medium,
    /// <summary>
    /// Medium plus every upgrade that beat Medium in a seeded tournament (sim tourney). Same view, same rules, same costs. What Hard adds (the
    /// fields AiLevelTests.Hard_IsSmarterNotRicher pins; the values live in AiLevels.For): both sides review the military more often and the Hand
    /// hunts the Hearth with more speculators; the Collective keeps more agents and raids out (Cells counts, watch looks, raid strikes), reaches
    /// farther, runs more campaigns at once, acts on older leader sightings and gathers to break Charter's walls at any time (siege muster; Medium
    /// only once it is far ahead); the Hand walls
    /// Charter thicker, scraps idle yards before warships in an upkeep crisis, never orders troops or transports it can't pay for, and builds its
    /// economy deeper (a shelled deep world counts as the front).
    /// </summary>
    Hard,
}

public static class AiLevels
{
    /// <summary>
    /// The AI parameters of a level, on top of <paramref name="baseParams"/> (DEFAULT: the SimpleAiParams defaults with fog on, the fair
    /// setting of every level). Each value below is AI tuning measured with `sim tourney`; ai/09 §6 and specs/ai/data/difficulty-table.csv
    /// give the axes (review delay, pick noise, concurrent offensives, scouting and search quality).
    /// </summary>
    public static SimpleAiParams For(AiLevel level, SimpleAiParams? baseParams = null)
    {
        var p = GamePlan(baseParams ?? new SimpleAiParams { UseFog = true });
        return level switch
        {
            // ai/09 §6 Easy column: reacts late (reviews about twice as far apart), one offensive at a time, 30% pick noise, few scouts and spies.
            AiLevel.Easy => p with
            {
                MilitaryEvery = 6, ProductionEvery = 8, EconomyEvery = 10, AgentsEvery = 4,
                PickNoisePercent = 30, MaxOffensives = 1, ScoutCount = 2, HqSpies = 2, SafeHearth = true,
                FoundYardsBelow = FoundBelow,
                // AI trainer 2026-11-28 (#445, Ponytail): Easy keeps ignoring inbound sightings (m5-fog-and-hq §N6d), as before the switch went on;
                // pouncing on an arrival-day tip is sharp play, and Easy is meant to be beaten. Measured at Medium only.
                UseInboundSightings = false,
                Pursue = false, // a second offensive at once, and Easy lets a beaten fleet go. rule: m7-pursuit §7
            },
            // AI trainer 2026-10-26 (Paul: Easy about today's AI, Medium balanced, Hard really hard; the Collective plays guerrilla). The guerrilla
            // switches are Collective-only (both sides play to win, PlayToWin below). Medium Hand against the Collective, 96 seeds (1-96), day 3000, fog, Hand / Collective / no winner,
            // on main 9a594a9 (the Hearth flees, #176): the old Medium (all three off) 83 / 5 / 8; Easy here 94 / 0 / 2; Medium here 28 / 36 / 32
            // (without SafeHearth 33 / 27 / 36); Hard here 13 / 58 / 25. Notes: specs/engine/ai-notes/2026-10-26-guerrilla-collective.md.
            // AI trainer 2026-10-27 (QA-58; Paul: the Collective goes after a harvester being built): HarvesterYardValue 2000 at Medium and Hard.
            // 96 seeds against a Hand that builds harvesters (scratch: upkeep once built, 4x build, 8 yards): 18 harvesters spiked in the yard
            // (0 without), sightings 43 vs 35, Hand / Collective / open 17 / 55 / 24 vs 18 / 53 / 25; Medium mirror 27 / 43 / 26 vs 29 / 43 / 24.
            // AI trainer 2026-11-07 (Paul: fix the Collective training too few troops): InvasionReadyAtRally at Medium and Hard (numbers there).
            // AI trainer 2026-11-07 (Paul: send Talented agents on Burn the Books at the right moment): BooksTalentWindow at Medium and Hard. Medium
            // mirror, 192 seeds, day 3000, fog, on main 7765d8a: Hand / Collective / open 45 / 93 / 54 off, 48 / 89 / 55 on (noise). Against the
            // Hand AI the window never opened (0 known-Talent tries, against 127 off, 93 of them foiled by a senser at Charter); it
            // matters only against a Hand whose sensers leave Charter where the Collective sees them. No burns in either run.
            // AI trainer 2026-11-20 (Paul: the Hand starts with a big military, the Collective must stay hard to kill): with BigHandStart and
            // CollectiveBaseDraw on, the Medium Collective reviews its military every 2 days (was 3, Hard 1; the Medium Hand keeps 3). Medium Hand against Medium
            // Collective, MedE, fog, day 3000, Hand / Collective / open: 192 seeds on main 561755b before the big start 15 / 135 / 42; big start
            // (4 Mandate, 12 Gleaner) 61 / 99 / 32; 96 seeds: 4 Mandate fleet, every 3 days 24 / 54 / 18; 3 Mandate fleet, every 2 days
            // 14 / 70 / 12; 192 seeds, 3 Mandate fleet, every 2 days 34 / 132 / 26. Notes: specs/engine/ai-notes/2026-11-20-big-hand-start.md.
            // AI trainer 2026-11-27 (the adaptive commander, Paul 2026-11-26 "push this to the max"; QA-126 neither AI built defences): at Medium
            // and Hard both sides wall their capital (FortifyWorlds 1: 2 shields and a Lien-150 on Charter / the Hearth's world), shell shields
            // they can beat before landing (SiegeShields), and the Collective picks each front's plan by fit (FrontPlans: Campaign, Bleed,
            // Starve) and remembers what failed where (FrontMemory). MedE, fog, day 3000, Hand / Collective / open: Medium mirror, 96 seeds,
            // 6 / 80 / 10 before, 7 / 64 / 25 with walls and the first Siege (Charter taken 80 times, not 124); 32 seeds with the Siege that
            // only shells what it can beat 2 / 22 / 8; Hard Collective 1 / 26 / 5 before, 1 / 24 / 7 after; Hand walling 3 worlds 3 / 17 / 12
            // without Siege, 3 / 26 / 3 with it. FrontPlans and FrontMemory cost nothing (79 vs 80 of 96 at Medium, 74 vs 75 at Hard). Cut: a
            // second front at Medium (69 of 96), Hand fronts (0 of 32), RoomFloor, ShellHoles, a stronger Outreach drive.
            // Notes: specs/engine/ai-notes/2026-11-27-commander-night-log.md.
            // AI trainer "Rooster" 2026-11-27 (the commander's Collective plan 11, Neutralise; Medium and Hard, via Neutralised below): Collective
            // fleets shell the last 1 to 3 Hand regiments off worlds leaning its way (support 41+), which then go neutral or join by support
            // (m2-control-and-capture §Control), anywhere, not only in a Neutralise front. MedE, fog, day 3000, main f5482cc, Hand / Collective / open
            // (Hearth lost): Medium mirror, 96 seeds, 11 / 57 / 28 (19) before, 1 / 77 / 18 (5) with it; Hard Hand walling 3 worlds against the
            // Medium Collective, 96 seeds, 14 / 50 / 32 (18) and 15 / 63 / 18 (21); Medium Hand walling 4 worlds with 2 batteries, 32 seeds,
            // 2 / 17 / 13 and 1 / 23 / 8; Medium Hand against the Hard Collective, 32 seeds, 2 / 19 / 11 and 0 / 23 / 9. Front-only (no
            // NeutraliseElsewherePercent) changed nothing (4 / 20 / 8 against 5 / 18 / 9). Notes: specs/engine/ai-notes/rooster-log.md.
            AiLevel.Medium => Neutralised(BestNavy(PlayToWin(p))) with { FortifyWorlds = 1, SiegeShields = true, FrontPlans = true, FrontMemory = true, CollectiveMilitaryEvery = MediumCollectiveMilitaryEvery, SafeHearth = true, Cells = true, Guerrilla = true, Campaign = true, StrandedAgentsHome = true, HarvesterYardValue = HarvesterYardHunt, InvasionReadyAtRally = true, BooksTalentWindow = true, FoundYardsBelow = FoundBelow, ShelledSitePenalty = ShelledSite, FoundYardSystems = FoundYards, DeepSitePenalty = MediumDeepSite,
                InciteMinSupport = InciteFloor, // the Collective incites only where its support is 41 or more, as Hard (2026-12-01)
                // far ahead, the Collective gathers one great fleet and ends the game (MediumFinishingSiege, Dev lead 2026-12-28)
                SiegeMusterPercent = HardSiegeMuster, SiegeMusterCycleDays = HardSiegeMusterCycle, SiegeMusterMaxDays = HardSiegeMusterHold,
                SiegeMusterCountAll = HardSiegeMusterCountAll, SiegeMusterStrike = HardSiegeMusterStrike, SiegeMusterFinishing = MediumFinishingSiege },
            // AI trainer 2026-10-17 (sim tourney, 16 seeds x both sides, Medium against Medium plus one change; a placebo change scored 55%, so
            // only a gap well above that counts): a military review every day (Medium every 3) took 63% of the systems, the one clear win of 15
            // tried. Probe speculators on the HQ hunt found the Hearth in 13 of 16 games against 8 for Medium without costing systems (51%); kept
            // because against a player the Hand wins by finding the HQ, not by holding every system.
            // AI trainer 2026-10-17 (QA-2): Hard also went after the enemy's last systems before neutral ones once five times bigger than the
            // enemy it knows; since 2026-10-18 every level does (FinishWhenAheadRatio DEFAULT 5, needed to end games under derived control).
            // AI trainer 2026-10-26: the Hard Collective keeps more agents out and raids more; on main f00fbb8 a Medium Hand won 24 of 96 against
            // Hard without these counts instead of 14 (more still cost wins: 32 forces, 16 missions, 6 looks and 4 raids gave 28 Hand wins).
            // AI trainer 2026-11-20 (the Hand's big start): the Hard Collective reaches one step farther with its agents and fleets (CellsHops,
            // GuerrillaHops 6, Medium 5); a drawn base can start far from the Hand. Medium Hand against the Hard Collective, MedE, fog, day 3000,
            // 192 seeds, Hand / Collective / open: before the big start 4 / 175 / 13; with it (3 Mandate fleet) 28 / 126 / 38 at reach 5,
            // 22 / 139 / 31 at reach 6 (Medium Collective 34 / 132 / 26). Its agent counts below no longer help (96 seeds: 15 / 66 / 15 with them,
            // 17 / 68 / 11 without) but are kept, as nothing better replaced them.
            AiLevel.Hard => Neutralised(BestNavy(PlayToWin(p))) with
            {
                MilitaryEvery = 1, HuntSpeculators = 8, SafeHearth = true, Cells = true, Guerrilla = true, Campaign = true, StrandedAgentsHome = true,
                CellsForcesWanted = 20, CellsSubversion = 10, WatchLooks = 4, RaidStrikes = 3, HarvesterYardValue = HarvesterYardHunt,
                FastPaceRaidValuePerFacility = HardFastPaceRaidValue, // at the fast build pace Hard keeps its raids (Rooster 2026-12-20)
                InvasionReadyAtRally = true, BooksTalentWindow = true, CellsHops = HardReach, GuerrillaHops = HardReach,
                FoundYardsBelow = FoundBelow, CampaignsAtOnce = 2, FoundYardSystems = FoundYards,
                FortifyWorlds = 1, SiegeShields = true, FrontPlans = true, FrontMemory = true, // the adaptive commander, as Medium (2026-11-27)
                CollectiveAbductionInfoDays = HardCollectiveAbductionInfoDays,
                ShelledSitePenalty = ShelledSite, // the Hand's safe economy sites, as Medium (2026-11-29)
                CharterShields = HardCharterShields, // the Hand's thick walls on Charter (2026-11-29)
                SiegeMusterPercent = HardSiegeMuster, // the Collective gathers to break those walls (Rooster 2026-11-30)
                SiegeMusterCycleDays = HardSiegeMusterCycle, SiegeMusterMaxDays = HardSiegeMusterHold, // never for good (#473)
                SiegeMusterCountAll = HardSiegeMusterCountAll, // the gate counts the whole fit navy (Rooster 2026-12-01)
                SiegeMusterStrike = HardSiegeMusterStrike, // a pile ready for Charter goes there (Rooster 2026-12-01)
                RefusedWallsFloor = HardRefusedWallsFloor, // a refused landing means two shield generators at least (Rooster 2026-12-01)
                SiegeStrikeFirst = HardSiegeStrikeFirst, // a ready pile strikes before it relieves, the Hearth apart (Rooster 2026-12-01)
                HearthRefugeStronger = HardHearthSafety, HearthGuardInTransit = HardHearthSafety, HearthBesiegedLeaves = HardHearthSafety, // the Hearth's moves (Rooster 2026-12-02)
                OpeningFrontDelayDays = HardOpeningFrontDelay, OpeningFrontChoices = HardOpeningFrontChoices, // the first blow is not foretold by the map (Rooster 2026-12-02)
                CampaignIdleDays = HardCampaignIdle, // a front that does nothing in its sector ends (Rooster 2026-12-02)
                CrisisScrapsSpareYards = true, OptionalBuildsPaid = true, // the Hand's upkeep crisis, measured together (2026-11-30, QA-140)
                DeepSitePenalty = HardDeepSite, // the Hand's mines and refineries away from the raiders (2026-11-30)
                // QA-141: a deep world shelled lately counts as the front. Hard mirror, 96 seeds (MedE 601-664, MedA 601-632), day 3000, Hand /
                // Collective / open: 12 / 29 / 55 off, 12 / 27 / 57 on; 9 of 96 games differ at all. A sane pick at no cost. Medium not measured yet.
                DeepSiteShelledFront = true,
                InciteMinSupport = InciteFloor, // the Collective incites only where its support is 41 or more (2026-12-01)
                // Paul 2026-12-04 card "Yes, Hard only": the Hard Hand pins the Hearth it has seen and reads its own shellings (Pinner's switches).
                PinHearthShips = HardPinHearthShips, HandReadsShellings = true,
                ReadTellsGarrison = HardReadTellsGarrison, // the Hard Hand reinforces the worlds where it sees the Collective's preparation (2026-12-05)
                GravityShipPercent = HardGravityShips, RegimentRoles = true, // the Hard Collective uses its Snares and all its regiments (Rooster 2026-12-08)
                // Paul 2026-12-08, use every tech: both Hard AIs build the Advanced training and construction yards and the Covenant II guns they
                // research. Hard mirror MedE 1813-2068, 256 games, 3000 days (H/C/open, Hearths lost): off 28/122/106, 75; Hand only 27/107/122, 88;
                // both sides 26/113/117, 71. MedA 1877-1940 (64), Hand only: 19/10/35 -> 20/15/29 (Maverick 2026-12-08, SimpleAiTechTests).
                AdvancedYards = true, CovenantBatteries = true,
                // Rooster 2026-12-09: the Hard Collective does not raid, Neutralise or shell the garrison of a world with Covenant guns seen or felt
                // (each gun destroys one shelling ship a day), except the world that wins the game; Wreckers go first. MedE 1813-1940, 128 games,
                // 3000 days (H/C/open, Hearths lost): Wall 11/30/87, 34 -> 13/44/71, 34; Grinder 22/51/55, 47 -> 22/58/48, 42; plain Hard
                // 12/50/66, 28 -> 14/53/61, 32 and on 5001-5128 25/51/52, 35 -> 24/47/57, 37 (CollectivePlansScenarioTests H1).
                HeavyGunsSense = true,
                // Paul 2026-12-09 "All A": the Hard Hand picks warships and the fighters for their bays by short New battles against the Collective
                // line it has seen (real battles turn on gunned ships with full bays; the strength formula gave bays no worth). Hand only. Hard
                // mirror MedE 1813-2068, 256 games, 3000 days, on main 95630e0 (H/C/open, Hearths lost): 39/96/121, 81 -> 41/95/120, 107 (paired
                // Hearth games 42 vs 68). The Collective arm (96 -> 66 wins) was cut (Maverick 2026-12-09, BattleYardstickTests).
                BattleYardstick = true,
                // Maverick 2026-12-10: the Hard Hand measures the fighter for its bays on its carrier with the most bays per price (Tender):
                // Threshers fill the bays instead of Gleaners and Sickles. Fresh MedE 2069-2324, 256 games, 3000 days, main 351d38e (H/C/open,
                // Hearths lost): 27/103/126, 70 -> 32/111/113, 100 (paired Hearth games 23 vs 53); half the trial battles (seed 440: 253 -> 119, BattleYardstickTests BY4).
                YardstickOneCarrier = true,
                // Rooster 2026-12-10: the Hearth's walls need research. The Collective's facility level was 1-2 at day 1000 (the Hand's 6): its
                // facility designer went on Diplomacy, sat as the Hearth's General or waited at the rally. Facility research jobs are worth 600,
                // designers count 20 leadership less for those posts and never wait for a fleet, and the Hearth's world keeps the best shields,
                // its Liens and 2 Covenant IIs. Hard mirror MedE on main 540cfc4, 3000 days (H/C/open, Hearths lost): 5001-5128 25/47/56, 58 ->
                // 13/53/62, 37; 5129-5256 24/55/49, 44 -> 14/68/46, 25 (HearthWallsTests).
                FacilityResearchValue = HardFacilityResearchValue, SpareDesigners = HardSpareDesigners, HearthCovenants = HardHearthCovenants,
                // Paul 2026-12-11 card "Ship it": the Hard Collective picks its fighter by trial battles against the Hand line it has seen. Hard
                // mirror MedE on main d96cf66, 3000 days (H/C/open, Hearths lost): 5001-5128 21/53/54, 57 -> 12/44/72, 55; 5129-5256 25/55/48, 46
                // -> 16/43/69, 48; late shellings a year +7% (FighterAnswerTests).
                FighterAnswer = true,
            },
            _ => p,
        };
    }

    /// <summary>
    /// A game plan at every level (AI trainer 2026-11-19; Paul: "Everytime I start a new game playing the Hand, the Collective ALWAYS capture
    /// Excubia ... I don't want the enemy to be predictable"). The AI's dice were seeded by the day only, and its strike piles took the best
    /// target, where the first ones from the Collective's rally often scored within 10% of each other: the same picture gave the same opening in
    /// every game. Now each game draws its liking for every sector (up to +PlanSectorSpread%) and system (up to +PlanSystemSpread%), redrawn every 180 days
    /// (until 2026-11-20 also dislikes, down to -30% and -15%: they held the first invasion back, median day 204 to 300; likes only, 228).
    /// The plan is the Collective's only (SimpleAi.PlanOn). 192 seeds, day 3000, fog, MedE start, on main 561755b, Hand / Collective / open, and
    /// the first Hand world the Collective invades (different worlds; share of the 3 most common): Medium mirror 24 / 136 / 32 (52; 43%) without,
    /// 15 / 135 / 42 (62; 36%) with; Medium Hand against the Hard Collective 3 / 169 / 20 (49; 46%) without, 4 / 175 / 13 (51; 35%) with.
    /// With the plan on both sides the mirror was 17 / 130 / 45. Notes: specs/engine/ai-notes/2026-11-19-game-plan.md.
    /// </summary>
    private static SimpleAiParams GamePlan(SimpleAiParams p) => p with { PlanSectorSpreadPercent = PlanSectorSpread, PlanSystemSpreadPercent = PlanSystemSpread };

    /// <summary>
    /// The Hard Collective aims Abductions at sightings up to 5 days old; the Hard Hand keeps the DEFAULT 2 (AI trainer 2026-11-28, QA-135
    /// follow-ups; Ponytail's #433 and #434 reviews: only the Collective must be hard to kill). Hard mirrors, 96 games (MedE 1-64, MedA 1-32),
    /// Collective Abductions succeeded / Hand Abductions succeeded / Hand-Collective-open: both 2 days 186 / 60 / 13-53-30; both 5 days (#434)
    /// 230 / 60 / 19-55-22; Collective 5 and Hand 2 (this) 246 / 62 / 15-59-22. Medium mirrors went the other way (#433), so Medium keeps 2.
    /// </summary>
    private const int HardCollectiveAbductionInfoDays = 5;

    /// <summary>
    /// The Hand's safe economy sites at Medium and Hard (AI trainer 2026-11-29): a mine or refinery site loses 10 per bombardment there in the
    /// last 60 days, ShelledSiteDays (10 and 30 gave the same games at Medium). Numbers: SimpleAiParams.ShelledSitePenalty. Easy keeps rebuilding where it is shelled.
    /// </summary>
    private const int ShelledSite = 10;

    /// <summary>
    /// The Hand's deep economy at Medium and Hard (AI trainer 2026-11-30): a new mine or refinery site loses this for each lane it lies short
    /// of being more than DeepSiteHops (4) lanes from the nearest enemy-held world. Hard mirror, day 3000, fog, MedE 601-856 + MedA 601-728 (384 seeds), Hand / Collective /
    /// open: off 34 / 216 / 134; 5: 49 / 145 / 190; 15 (this): 49 / 108 / 227. Medium mirror, MedE 601-728 + MedA 601-664 (192 seeds): off
    /// 11 / 155 / 26; 5 (this): 15 / 117 / 60; 15: 8 / 108 / 76 (fewer Hand wins). Numbers: SimpleAiParams.DeepSitePenalty. Easy builds where it likes.
    /// </summary>
    private const int MediumDeepSite = 5, HardDeepSite = 15;

    /// <summary>
    /// The Medium and Hard Collective send Incite Uprising only to worlds where its own support, as last seen, is at least this (AI trainer 2026-12-01,
    /// floor from Rooster: the line Neutralise uses for a flip by support). Before, 888 of 1013 Incites went where its support was 40 or less;
    /// Incite took 36% of its mission member-days, and only 3.8 of the Hand's 97 uprisings per game started under one. Hard mirror, day 3000,
    /// fog, MedE 601-792 + MedA 601-696 (288 seeds), Hand / Collective / open, Charter lost: off 35 / 134 / 119, 192; 41 (this) 27 / 154 / 107,
    /// 220 (fresh 192 alone: 21 / 85 / 86 against 18 / 100 / 74). Per game: Incite member-days 9,885 -> 6,498, uprisings started under an Incite
    /// 3.8 -> 23.4, Sabotage successes 48 -> 76. Also measured: InciteValue 100 37 / 146 / 105 (Incite time barely moved); InciteValue 0 on 192
    /// 16 / 110 / 66 (never shipped: Paul's doctrine "Collective incite"). Medium mirror, same 288 seeds, main 19b645e: off 19 / 178 / 91, Charter
    /// lost 259; 41 (this) 13 / 203 / 72, 265 (first 96: Sabotage successes 44 -> 97, uprisings under an Incite 2.8 -> 18.3). Starting the floor on
    /// day 1000 was tested and cut (#481: early Hand wins 20 vs 20 on 576 fresh seeds). Easy incites anywhere. Notes:
    /// specs/engine/ai-notes/2026-11-27-sparring-bots.md.
    /// </summary>
    private const int InciteFloor = 41;

    /// <summary>The Hand's shield generators on Charter at Hard (AI trainer 2026-11-29): 4, against 2 for every other Fortify world. Numbers:
    /// SimpleAiParams.CharterShields. 3 gave less (20 / 59 / 17 against 18 / 50 / 28 on MedE 601-664 + MedA 601-632).</summary>
    private const int HardCharterShields = 4;

    /// <summary>
    /// The Hard Hand pins the Hearth its picture shows with this many ships, and reads its own shellings there (HandReadsShellings): Paul
    /// 2026-12-04 card "Yes, Hard only" (Easy and Medium unchanged). The fewest ships the departure refusal needs (SparringBots.PinnerShips,
    /// m5-fog-and-hq §F6). Hard mirror, main e8af457, seeds 1365-1492, 3000 days, Hand / Collective / open (games where the Hand destroyed the
    /// Hearth): MedA 33 / 26 / 69 (38) plain, 36 / 27 / 65 (53) reads only, 39 / 25 / 64 (63) both (paired Hearth 7 against 32); MedE
    /// 4 / 63 / 61 (23) plain, 3 / 64 / 61 (33) both. Notes: specs/engine/ai-notes/2026-11-27-sparring-bots.md.
    /// </summary>
    private const int HardPinHearthShips = SparringBots.PinnerShips;

    /// <summary>
    /// The Hard Hand reads the Collective's tells (SimpleAiParams.ReadTellsGarrison, the Reader bot): up to 3 held worlds with 2 or more seen
    /// enemy missions or shellings within 60 map units over 90 days keep 4 regiments. Hard mirror, MedE, 3000 days, influence zones off,
    /// 256 games (1365-1620, main 6e9d082 and c2010f8), Hand / Collective / open, Hearths lost: plain 23/133/100, 82; this 38/124/94, 98
    /// (paired by seed: Hand wins 35 games only here against 20 only plain; Collective wins 45 against 54; Hearths 60 against 44). Zones on
    /// (MedE 1365-1492) 9/85/34 against 12/90/26; MedA 1365-1428 25/14/25 against 24/10/30: no harm there either.
    /// </summary>
    private const int HardReadTellsGarrison = SparringBots.ReaderGarrison;

    /// <summary>
    /// The Hard Collective's tech use (Rooster 2026-12-08; Paul 2026-12-08: the AIs research and use all the available tech and ships). A census
    /// of 64 Hard mirrors (main c1de933) found research at the top of every ladder but no Snare, Nhal Lookouts, Kiru Sparks or Ilmar Shade Guard
    /// ever built (ai-notes/2026-12-08-tech-census.md). SimpleAiParams.GravityShipPercent 10 (a tenth of the warships carry a gravity well) and
    /// RegimentRoles (the regiment class follows the job), the Collective only. Hard mirror, MedE, 3000 days, main c1de933, Hand / Collective /
    /// open, Hearths lost, two blocks of 128 (5001-5128, 5129-5256): base 20/47/61, 50 and 12/62/54, 43; Snares 16/49/63, 39 and 12/66/50, 32
    /// (paired Hearths saved 40, lost 18); regiments 15/49/64, 45 and 20/63/45, 40 (noise; kept as it uses the classes at no measured cost);
    /// both (block 2) 13/68/47, 31. Medium not measured.
    /// </summary>
    private const int HardGravityShips = 10;

    /// <summary>The Hard Collective's Hearth walls (Rooster 2026-12-10; numbers at the Hard settings): a facility research job is worth 600 (the
    /// plain research value is 250), a designer counts 20 leadership less for the Hearth's General and the fleet posts, 2 Covenant IIs on the Hearth.</summary>
    private const int HardFacilityResearchValue = 600, HardSpareDesigners = 20, HardHearthCovenants = 2;

    /// <summary>The Medium Collective's military review interval in days (AI trainer 2026-11-20, against the big Hand start; the Hand keeps 3).
    /// Rooster 2026-12-21: 2 -> 1, every day as at Hard. With the 600 start and the fast build pace the Medium Collective stood exactly on the
    /// unwalled-Hand floor (12 of 24) and the walled mirror floor (3 of 8); its undecided games were slow grinds (2 to 3% of the worlds per
    /// 250 days) and 74% of the Hand's retakes landed on Collective worlds with no regiment. Medium vs unwalled Medium, MedE, day 3000,
    /// Collective wins: seeds 1-120 62 -> 76 (paired 31 gained, 17 lost); walled mirror seeds 1-48 24 -> 32 (15 gained, 7 lost); the Hand's wins
    /// unchanged (0 -> 1 of 120, 1 -> 1 of 48). Measured on the Pip Okkel branch (m5/pip-okkel a82b9229). Cut on the way: valuing Hand worlds
    /// more once Charter fell, finishing at twice the Hand's worlds, and a regiment on worlds next to Hand worlds (all noise). Hard is untouched
    /// (its Collective already reviews every day).</summary>
    private const int MediumCollectiveMilitaryEvery = 1;

    /// <summary>The Hard Collective's CellsHops and GuerrillaHops (AI trainer 2026-11-20; DEFAULT 5).</summary>
    private const int HardReach = 6;

    /// <summary>The game plan's spreads at every level (AI trainer 2026-11-19).</summary>
    public const int PlanSectorSpread = 30, PlanSystemSpread = 15;

    /// <summary>FoundYardsBelow at every level, both sides (AI trainer 2026-11-20, m2-construction §Founding a construction yard): a side with no
    /// construction yard left founds one on its safest world. 1, not 2 (Dev lead: only once it has lost its yards): over 128 Medium mirrors
    /// (MedA, MedE, default start) "below 2" and "below 1" end alike (Hand 16 / 13 wins, Collective 99 / 95), so the second yard adds nothing.</summary>
    public const int FoundBelow = 1;

    /// <summary>HarvesterYardValue at Medium and Hard (AI trainer 2026-10-27, QA-58): a Spike team at a harvester in the yard, below a finished harvester (SpikeValue 3000), above any other mission.</summary>
    private const int HarvesterYardHunt = 2000;

    /// <summary>
    /// Play to win (AI trainer 2026-10-26, QA-56; Paul 2026-10-26: "long, unending wars are no fun, make the AI play to win"). Both sides, Medium
    /// and Hard. A pile strong enough for the game-winning system fetches the regiments for it while up to WinRushDefenders are believed there
    /// (the Hand used to shell a known Hearth guarded by 3+ regiments and leave), and the AI keeps three times the invasion troops and troop
    /// ships ready: a taken world needs its garrison, so a side that had won the war took four worlds per 250 days. Medium against Medium,
    /// 96 seeds, day 3000, fog, Hand / Collective / no winner, on 30ac893: seeds 1-96 20 / 34 / 42 before, 30 / 33 / 33 with these; seeds
    /// 97-192 19 / 34 / 43 before, 25 / 34 / 37 with these. Medium Hand against the Hard Collective (seeds 1-96): 11 / 60 / 25.
    /// AI trainer 2026-10-27 (slow wars): the Collective holding Charter keeps 8 diplomats out (AfterCharterDiplomats) to win over the people of
    /// its fresh conquests, whose garrisons hold all its regiments. On main 0829865, seeds 1-96: 30 / 33 / 33 before, 29 / 43 / 24 with it (16
    /// diplomats: 29 / 42 / 25; 8 diplomats all game long: 16 / 48 / 32, the Collective stronger but the wars no shorter).
    /// </summary>
    private static SimpleAiParams PlayToWin(SimpleAiParams p) => p with { WinRushDefenders = 20, InvasionRegimentTarget = 30, TroopCapacityTarget = 36, AfterCharterDiplomats = 8 };

    /// <summary>
    /// The best navy (AI trainer 2026-11-26; Paul 2026-11-26: whichever side the AI plays, it researches and builds every ship it can and strives
    /// for the best navy; better tech is no change of doctrine, the Collective keeps its hit and run). Both sides, Medium and Hard: a
    /// construction yard per 5 worlds (up to 30, their upkeep from the margin), shipyards stacked 5 to a system and Advanced once researched
    /// (a big ship finishes within MaxBuildDays), idle warships below half the best's strength per upkeep scrapped for it at the room cap,
    /// three ship research teams at value 600, 15 shipyards, and a tenth of the warships Hold ships (Edict, Barricade). MedE, fog, day 3000,
    /// 32 seeds each, on main fa533ec, before / after. Medium mirror: top-tier ships built per game (Hand Decree II, Injunction, Mandate II,
    /// Edict; Collective Jubilee, Shiv, Homeward, Barricade) Hand 0.3 / 3.1, Collective 3.2 / 18.8; Edicts 0 / 8 and Barricades 0 / 54 in
    /// all; ship research level at the end Hand 5.5 / 8, Collective 8 / 11; at day 1000 room Hand 1525 / 2100, Collective 2325 / 3325 and
    /// refined unspent Hand 1244 / 0, Collective 1671 / 0; Hand / Collective / open 4 / 21 / 7 and 1 / 26 / 5. Medium Hand against the Hard
    /// Collective: top-tier per game Hand 0.1 / 0.8, Collective 1.2 / 12.7 (Barricades 0 / 35); 1 / 25 / 6 and 2 / 28 / 2.
    /// Notes: specs/engine/ai-notes/2026-11-26-best-navy.md.
    /// </summary>
    private static SimpleAiParams BestNavy(SimpleAiParams p) => p with
    {
        WorldsPerConstructionYard = 5, MaxConstructionYards = 30, YardsFromMargin = true, ShipyardsPerSystem = 5, AdvancedShipyards = true,
        RefitBelowPercent = 50, ShipResearchMissions = 3, ShipResearchValue = 600, DesiredShipyards = 15, HoldShipPercent = 10,
        GarrisonsFirstHoldsNavy = true,
    };

    /// <summary>Neutralise at Medium and Hard (AI trainer "Rooster" 2026-11-27, numbers at Medium above): the Collective shells thin garrisons bare anywhere.
    /// </summary>
    /// <remarks>Rooster 2026-11-27 (Dev lead after #416: the refit found half as many idle ships, the warships being out shelling; Paul: the best navy):
    /// RefitAway with it. Collective refit scraps per 32 games, MedE, main 0a5c3b4: Medium mirror 38 without Neutralise, 17 with it, 32 with
    /// RefitAway too (Hand / Collective / open 4 / 18 / 10, 3 / 24 / 5, 2 / 21 / 9); Medium Hand against the Hard Collective 16, 9, 21
    /// (1 / 24 / 7, 0 / 28 / 4, 1 / 26 / 5). Wins move within noise (about 3 of 32).</remarks>
    /// <remarks>Rooster 2026-11-27 evening (with fog a fleet in orbit sees no facilities, so the Collective shelled shields it did not know of for
    /// no hits; Paul on #412: special forces aboard fleets, used hard): ShieldsFeltDays, RaidShieldsSeen and WreckShields with it. 96 seeds, MedE,
    /// main 94bf76b, Hand / Collective / open: Medium mirror 5 / 72 / 19 off, 7 / 80 / 9 shields felt and seen, 4 / 78 / 14 with the Wreckers
    /// too; walled Medium Hand (FortifyWorlds 4, FortifyBatteries 2) 3 / 76 / 17, 2 / 83 / 11, 4 / 87 / 5. Orbit sabotage vs the walled Hand:
    /// about 10 launched a game, about 4 in 10 started succeed. After review (#426, a shelling with no hits must not show the exact shields):
    /// noting the strike's P cost most of the walled gain (6 / 79 / 11 and 4 / 78 / 14), as the batteries ground ships before P is counted; noting
    /// the shelling fleets' own power (#430) gives 4 / 79 / 13 and 4 / 83 / 9. Notes: specs/engine/ai-notes/rooster-log.md.</remarks>
    private static SimpleAiParams Neutralised(SimpleAiParams p) => p with
    {
        Neutralise = true, NeutraliseElsewherePercent = NeutraliseAnywhere, RefitAway = true,
        ShieldsFeltDays = ShieldsFeltWindow, RaidShieldsSeen = true, WreckShields = true,
        FighterWaitMax = FightersWaiting, WinWallsForgetDays = WallsForgetDays, WinSiege = true,
        GuardedOriginWait = true, MissionRiskPercent = MissionRisk,
        // CampaignSkipWon (Rooster 2026-11-30, plan sense; 288 seeds, Hard mirror, main ce7d57c: 93 / 5 / 190 -> 92 / 5 / 191, no cost):
        // no front in a sector already won, so the fronts a player reads no longer flicker (seed 7: 86 one-day fronts -> 1)
        CampaignSkipWon = true,
    };

    /// <summary>
    /// FighterWaitMax at Medium and Hard (Rooster 2026-11-28; the Collective only): no new fighter order while two squadrons wait on the ground.
    /// 96 seeds, MedE, main 81990ff, Hand / Collective / open and Collective / Hand units lost in battle: Medium mirror 4 / 79 / 13, 5390 / 6492
    /// off, 4 / 78 / 14, 4389 / 6729 on; walled Medium Hand 4 / 83 / 9, 4660 / 5960 and 5 / 81 / 10, 3208 / 4767; Hard mirror 10 / 65 / 21,
    /// 4420 / 4057 and 6 / 72 / 18, 3205 / 4006. With the 120-day window (Ponytail #432; main a43252c, 96 seeds): Medium mirror 4 / 81 / 11 ->
    /// 3 / 84 / 9, Hard mirror 8 / 71 / 17 -> 9 / 69 / 18; games where the cap held more than 200 days in a row: 82 -> 42 (Medium), 73 -> 27 (Hard).
    /// </summary>
    private const int FightersWaiting = 2;

    /// <summary>
    /// WinWallsForgetDays at Medium and Hard (Rooster 2026-11-28; the Collective only): a look at Charter's facilities older than a year reads
    /// as unknown, as FogGroundForgetDays (365) forgets an old garrison; a landing refused for the shields there makes them count again
    /// (WallsRefused, Ponytail #436). 288 seeds (1-288), MedE, main b3979ed, Hand / Collective / open, Collective win mean day, wins by day
    /// 2000, off -> on: Hard mirror 24 / 211 / 53, 1950, 121 -> 27 / 211 / 50, 1910, 133; Medium mirror 10 / 248 / 30, 1951, 146 -> 9 / 250 / 29,
    /// 1872, 167; Medium Collective vs Maverick's Grinder Hand 11 / 229 / 48, 1980, 124 -> 9 / 233 / 46, 1903, 144. Hard seed 24: the Collective
    /// held 554 of 555 worlds and never struck Charter (0 regiments, 0 shields) behind a 1225-day-old look; on, it wins on day 2127.
    /// </summary>
    private const int WallsForgetDays = 365;

    // WinSiege at Medium and Hard (Rooster 2026-11-28; the Collective only, with SiegeShields): a pile that out-shells Charter's shields seen by
    // WinSiegeMarginPower (40) may pick the walled win target, and a shelling there that met fewer shields than two generators give reads as
    // walls down. 288 seeds (1-288), MedE, main ba6a7f7, Hand / Collective / open, Collective win mean day, wins by day 2000, off -> on:
    // Medium Collective vs Maverick's Grinder Hand 9 / 233 / 46, 1903, 144 -> 9 / 238 / 41, 1883, 157; Hard mirror 26 / 209 / 53, 1905, 133
    // -> 24 / 215 / 49, 1891, 138; Medium mirror 9 / 250 / 29, 1872, 167 -> 9 / 254 / 25, 1851, 176. Grinder seeds 18, 119, 192 and 227
    // (Collective 264 to 538 worlds, open at day 3000 behind Charter's two generators): all four Collective wins, days 2006 to 2890.

    /// <summary>
    /// GuardedOriginWait with MissionRiskPercent at Medium and Hard (QA-136, Rooster 2026-11-28; the Collective only). No team sets out past
    /// enemy ships in orbit, and the free leaders standing under them walk to the nearest held world with none seen; and the planner takes half
    /// the chance of losing the leader off a job's chance. Plans that make sense first: a Collective marching its leaders one after another past
    /// a Hand fleet looks stupid. 96 Hard mirror seeds, MedE, to day 1500 (the same seeds each way), Collective leaders captured, off -> wait and
    /// risk: 310 -> 286 = leaving 53 -> 0, at the target 94 -> 103, abducted 120 -> 156, caught on arrival 43 -> 27 (mission duels 147 -> 103,
    /// paired -0.46 a game, SE 0.23); wins Collective 15 -> 17, Hand 2 -> 1; Abductions of the two keys at Charter 72 -> 7 tries, none of them
    /// ever succeeded either way (the keys were taken elsewhere, 18 -> 21). Earlier version (no key-branch risk, commander 0), 288 seeds by day
    /// 2000, Hand / Collective / open: Hard mirror 22 / 230 / 36 -> 23 / 236 / 29; Medium mirror 11 / 253 / 24 -> 10 / 257 / 21; Medium
    /// Collective vs Grinder (96) 4 / 79 / 13 -> 3 / 85 / 8. Notes: specs/engine/ai-notes/rooster-log.md.
    /// </summary>
    private const int MissionRisk = 50;

    /// <summary>
    /// FoundYardSystems at Medium and Hard, the Collective only (Rooster 2026-11-29; Paul: "ai must SPEND! What would be the point is hoarding
    /// resources?"): the Collective sat on 1,200 to 1,950 refined from day 250 to 750 with 2 to 12 construction yards, so it founds more at once
    /// (m2-construction §Founding a construction yard) until 8 of its worlds have one. MedE, fog, 2000 days, main b3d1c6c, 288 seeds, Collective
    /// / Hand / open: Hard mirror 132 / 16 / 140 off, 160 / 6 / 122 on; Medium Collective vs the Grinder Hand 143 / 7 / 138 off, 160 / 1 / 127 on; refined unspent (8 seeds) day 500 1947 -> 441, day 750 1724 -> 100.
    /// Notes: specs/engine/ai-notes/rooster-log.md.
    /// </summary>
    private const int FoundYards = 8;

    /// <summary>
    /// SiegeMusterPercent at Hard (Rooster 2026-11-30; the Collective only, with WinSiege): once the fleets it can call shell 70% of what
    /// Charter's seen walls need, the piles too weak alone gather at the rally and break them together (repairs and new ships bring the rest).
    /// 288 seeds, MedE, 2,000 days, Collective / Hand / open, Hearth lost: Hard mirror (main 6dbb939) 72 / 8 / 208, 30 off; 120 / 7 / 161, 32 at 70;
    /// 87 / 7 / 194 at 100; 78 / 8 / 202 at 130. (Counting every armed fleet instead, 130 gave 123 / 8 / 157, but a pile could then wait at the
    /// rally for fleets that never come: Ponytail #473.) The Medium Collective vs the Grinder Hand (two-shield Charter, which WinSiege alone
    /// already breaks) lost 7 wins with the muster always on, so at Medium only once it is far ahead (MediumFinishingSiege). Notes: specs/engine/ai-notes/rooster-log.md.
    /// </summary>
    private const int HardSiegeMuster = 70;

    /// <summary>
    /// SiegeMusterCycleDays / SiegeMusterMaxDays at Hard (#473 review): the muster holds piles at most 180 days of every 240, so a pile never
    /// waits at the rally for good (a Collective fleet parked by Charter for 500 days would be a plan that makes no sense). Hard mirror, 288 seeds,
    /// C / H / open, Hearth lost, against 120 / 7 / 161, 32 unbounded: 180 of 240 111 / 7 / 170, 28; 300 of 360 112 / 7 / 169, 29; 120 of 180
    /// 106 / 8 / 174, 31 (also with a nearly whole pile kept through the release, 106). The bound costs about 9 wins; it is kept for plan sense.
    /// The window starts at a per-game offset (the game plan), so a player cannot time strikes to it: on main e166e6b 40 / 18 / 230, 40 against
    /// 43 / 15 / 230, 44 with fixed days (seeds +16 / -19, neutral).
    /// </summary>
    private const int HardSiegeMusterCycle = 240, HardSiegeMusterHold = 180;

    /// <summary>
    /// SiegeMusterCountAll at Hard (Rooster 2026-12-01): the muster's gate counts every fit armed fleet but the home guard, not only the idle
    /// ones (the callable part was about a tenth of the navy, so the gate almost never opened). Hard mirror, MedE, 2000 days, main 63433cb,
    /// C / H / open, Hearth lost: seeds 1-288 71 / 8 / 209, 34 -> 86 / 12 / 190, 39 (Collective wins 32 gained, 17 lost); seeds 289-576
    /// 63 / 4 / 221, 30 -> 82 / 6 / 200, 37 (35 gained, 16 lost). Both sets: +34 Collective wins, +6 Hand wins, +12 Hearths lost of 576
    /// (the piles leave the Hearth's region more often). Charter taken in 192 games of 288 against 154.
    /// </summary>
    private const bool HardSiegeMusterCountAll = true;

    /// <summary>
    /// SiegeMusterStrike at Hard (Rooster 2026-12-01): with the muster on, a pile that shells the whole need and carries the regiments Charter
    /// wants goes to Charter, not to a campaign world next door that PickTarget's tie-break may pick. Hard mirror, MedE, 2000 days, on SiegeMusterCountAll
    /// (Ponytail's guard fix in), C / H / open, Hearth lost: seeds 1-288 86 / 12 / 190, 40 -> 93 / 10 / 185, 37; seeds 289-576 82 / 6 / 200, 37 ->
    /// 98 / 5 / 185, 34. Both sets: +23 Collective wins (40 gained, 17 lost), -3 Hand wins, -6 Hearths lost; Charter taken in 432 games of 576 against 384.
    /// </summary>
    private const bool HardSiegeMusterStrike = true;

    /// <summary>
    /// SiegeMusterFinishing at Medium (Dev lead 2026-12-28): the gathering of Hard, but only once the Collective holds five times the worlds it
    /// knows the Hand to hold. Medium mirror, MedE, fog, day 3000, on #1122 (half of the leaders aboard a lost fleet are taken), Collective / Hand /
    /// open, Hearths lost: seeds 1-72 45 / 0 / 27, 7 -> 50 / 0 / 22, 7. Paired: seven games go another way at all, five open ones are won (days 2370
    /// to 2896), none is lost, one is won 48 days later and one 440 days sooner. Against the Grinder Hand, seeds 1-48: 29 / 0 / 19 -> 30 / 0 / 18, none
    /// lost (always on, the muster cost 7 wins there, see HardSiegeMuster). Counted before a threatened Hearth went first; with that: #1126.
    /// </summary>
    private const bool MediumFinishingSiege = true;

    /// <summary>
    /// RefusedWallsFloor at Hard (Rooster 2026-12-01): a landing refused for the shields since the last look means the shields seen are at least
    /// two of the weakest generator class, so the siege muster's need no longer falls to 41. Hard mirror, MedE, 2000 days, on #485's Hard,
    /// C / H / open, Hearth lost: seeds 1-288 93 / 10 / 185, 37 -> 95 / 10 / 183, 37; seeds 289-576 98 / 5 / 185, 34 -> 101 / 5 / 182, 34.
    /// Both sets: +5 Collective wins, none lost; Hand wins and Hearths unchanged; 566 of 576 games identical.
    /// </summary>
    private const bool HardRefusedWallsFloor = true;

    /// <summary>
    /// SiegeStrikeFirst at Hard (Rooster 2026-12-01): a pile ready for Charter strikes before it relieves a threatened world, unless the world is
    /// the Hearth's. Hard mirror, MedE, 2000 days, on #486's Hard, C / H / open, Hearth lost: seeds 1-288 95 / 10 / 183, 37 -> 99 / 10 / 179, 38;
    /// seeds 289-576 101 / 5 / 182, 34 -> 107 / 5 / 176, 35. Both sets: +10 Collective wins (25 gained, 15 lost), Hand wins unchanged, +2 Hearths
    /// lost (5 saved, 7 lost: noise); Charter taken in 453 games of 576 against 434.
    /// </summary>
    private const bool HardSiegeStrikeFirst = true;

    /// <summary>
    /// Hearth safety at Hard (Rooster 2026-12-02, rooster-log.md): HearthRefugeStronger, HearthGuardInTransit and HearthBesiegedLeaves (from 7
    /// ships seen, Ponytail #490). MedE, 2000 days, on #487's Hard, C / H / open, Hearth lost: Hard mirror seeds 1-288 99 / 10 / 179, 38 ->
    /// 113 / 4 / 171, 35; seeds 289-576 107 / 5 / 176, 35 -> 108 / 8 / 172, 27 (11 fewer Hearths lost of 576). Against Maverick's evolved Hand
    /// e0042, seeds 1301-1492: 57 / 11 / 124, 21 -> 69 / 2 / 121, 16. Against his Pinner (14 ships parked on the Hearth), seeds 1365-1492:
    /// 43 / 4 / 81, 33 -> 42 / 3 / 83, 22.
    /// </summary>
    private const bool HardHearthSafety = true;

    /// <summary>
    /// OpeningFrontDelayDays at Hard (Rooster 2026-12-02, ai-notes/2026-12-02-collective-plan-audit.md): the first front opens on day 60, after the
    /// Collective's first scouts and spies (the Dev lead's idea), and draws from the 8 best sectors in reach (HardOpeningFrontChoices). MedE first
    /// front, Hard mirror, seeds 1365-1492: in 5 sectors with Excubia, Charter and Castra 109 of 128 games before, in 35 sectors with the top
    /// three 55 of 128 after. Wins, H / C / open, Hearths lost: Hard mirror 1-288, 2000 days, 4 / 113 / 171, 35 -> 4 / 113 / 171, 27; Hard
    /// mirror 1365-1492, 3000 days, 4 / 93 / 31, 15 -> 9 / 92 / 27, 24; Maverick's Pinner (14 ships on the Hearth), same, 7 / 84 / 37, 35 ->
    /// 10 / 98 / 20, 36. Not a gain for the Collective: its extra wins are mostly the Pinner's open games ending (Ponytail #492). The cost is
    /// Hand +8 and Hearths lost +2 of 544 games. The 5-choice draw alone (no wait) spread less (top three 98 of 128) and cost more (Hand +12,
    /// Hearths +7).
    /// </summary>
    private const int HardOpeningFrontDelay = 60;

    /// <summary>OpeningFrontChoices at Hard: the 8 best sectors in reach for the opening fronts (HardOpeningFrontDelay has the numbers).</summary>
    private const int HardOpeningFrontChoices = 8;

    /// <summary>
    /// CampaignIdleDays at Hard (Rooster 2026-12-02, ai-notes/2026-12-02-collective-plan-audit.md, empty fronts): a front with no shelling, raid,
    /// landing, sabotage or incitement in its sector for 150 days ends. MedE, Hard mirror 1365-1492, 3000 days: fronts that ran 200+ days with
    /// nothing done in their sector 132 of 2151 -> 57 of 2510 (a game's first front 25 -> 7), landings inside a front 54.8% -> 57.3%. Wins, H / C
    /// / open, Hearths lost: that mirror 9 / 92 / 27, 24 -> 7 / 95 / 26, 19; Maverick's Pinner, same, 10 / 98 / 20, 36 -> 11 / 94 / 23, 31; Hard
    /// mirror 1-288, 2000 days, 4 / 113 / 171, 27 -> 7 / 116 / 165, 27. Win-neutral (Hand +2, Collective +2 of 544 games), Hearths lost -10
    /// (noise-sized). A 240-day bar did less (Collective -8 over the two 3000-day rows).
    /// </summary>
    private const int HardCampaignIdle = 150;

    /// <summary>
    /// FastPaceRaidValuePerFacility at Hard (Rooster 2026-12-20, #657): Hard keeps raiding at the fast pace as at the Classic one (the DEFAULT
    /// 5 is for Medium). Hard mirror, MedE 5001-5128, day 3000, fast pace, Hand / Collective / open and Hearths lost: 40 gives 17 / 28 / 83 and 58;
    /// 0 gives 15 / 38 / 75 and 74 (paired 34 Hearths lost, 18 saved). The Hearth comes first. Medium mirror on the same seeds: 40 gives
    /// 7 / 49 / 72 and 24; 0 gives 1 / 60 / 67 and 20.
    /// </summary>
    private const int HardFastPaceRaidValue = 40;

    /// <summary>ShieldsFeltDays at Medium and Hard: a shelling's lesson about the shields holds four months unless a look is newer.</summary>
    private const int ShieldsFeltWindow = 120;

    /// <summary>NeutraliseElsewherePercent at Medium and Hard: a world it can shell bare is worth a plain invasion target anywhere.</summary>
    private const int NeutraliseAnywhere = 100;

    /// <summary>The level named by a word (easy, medium, normal, hard; any case), or null.</summary>
    public static AiLevel? Parse(string? word) => word?.Trim().ToLowerInvariant() switch
    {
        "easy" => AiLevel.Easy,
        "medium" or "normal" => AiLevel.Medium,
        "hard" => AiLevel.Hard,
        _ => null,
    };
}
