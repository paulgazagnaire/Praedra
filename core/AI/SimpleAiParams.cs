using Praedra.Core.Clock;

namespace Praedra.Core.AI;

/// <summary>
/// Every number of the simple computer opponent. These are tuning values of the AI, not rules of the game: no rule sheet fixes them
/// (the Classic AI notes in specs/ai/ describe the Classic behaviour only in outline), so each is a DEFAULT chosen here and is
/// overridable per side. Strength numbers are percent of the reference force REF (3 Mandates, m4-battle-new §12),
/// the scale of <see cref="Praedra.Core.Fleets.FleetModule.StrengthOf"/>: 100 = as strong as REF.
/// </summary>
public sealed partial record SimpleAiParams
{
    // ---- how often each area is reviewed (a side's reviews are offset by its side number so the two sides do not all act on one day)
    /// <summary>Days between economy reviews (mines, refineries, yards). DEFAULT.</summary>
    public int EconomyEvery { get; init; } = 7;
    /// <summary>Days between production reviews (ships, fighters, regiments). DEFAULT.</summary>
    public int ProductionEvery { get; init; } = 5;
    /// <summary>Days between military reviews (merge, load, move, bombard, assault). DEFAULT.</summary>
    public int MilitaryEvery { get; init; } = 3;
    /// <summary>
    /// The Collective's own military review interval, Collective only like the guerrilla switches; 0 = <see cref="MilitaryEvery"/> (AI trainer
    /// 2026-11-20, against the Hand's big start: the same interval for the Hand made the Hand AI far stronger, Medium mirror on 96 seeds Hand /
    /// Collective / open 40 / 36 / 20 with both sides at 2 days against 14 / 70 / 12 with the Collective alone). DEFAULT 0; AiLevels sets it at Medium.
    /// </summary>
    public int CollectiveMilitaryEvery { get; init; }

    // ---- economy and budget
    /// <summary>Maintenance room kept free after every purchase (m2-maintenance: load above capacity makes the autoscrap fire). DEFAULT.</summary>
    public int MaintenanceMargin { get; init; } = 100;
    /// <summary>Shipyards and training facilities the AI wants to own (queued ones count). DEFAULT.</summary>
    public int DesiredShipyards { get; init; } = 9;
    public int DesiredTrainingFacilities { get; init; } = 4;
    public int DesiredConstructionYards { get; init; } = 3;
    /// <summary>Construction yards the AI builds before any other yard (they are the engine of every other build). DEFAULT.</summary>
    public int EarlyConstructionYards { get; init; } = 2;
    /// <summary>Yards of one family stack on one system up to this many (they share one project and finish it faster; m2-construction §Build time). DEFAULT.</summary>
    public int YardsPerSystem { get; init; } = 3;
    /// <summary>The second and later yards are only ordered when the refined pool holds at least this much. DEFAULT.</summary>
    public int ExtraYardRefinedReserve { get; init; } = 40;

    // ---- the navy (AI trainer 2026-11-26; Paul: whichever side the AI plays, it researches and builds every ship it can and strives for the
    // best navy possible, by spending and research only, never a bonus). Each DEFAULT keeps the AI as it was; AiLevels sets them at Medium and Hard.
    /// <summary>
    /// One construction yard more is wanted per this many populated held worlds (plus one), up to <see cref="MaxConstructionYards"/>, never fewer
    /// than <see cref="DesiredConstructionYards"/>; 0 = <see cref="DesiredConstructionYards"/> only. Construction yards build the mines and
    /// refineries that are the room (m2-maintenance §Capacity). DEFAULT 0.
    /// </summary>
    public int WorldsPerConstructionYard { get; init; }
    public int MaxConstructionYards { get; init; } = 12;
    /// <summary>
    /// A construction yard may be paid from <see cref="MaintenanceMargin"/> (the room kept free after every purchase), so a side at its room cap
    /// can still build the yards that grow its room. DEFAULT false (measured 2026-11-26: the Hand AI sat at its cap with 1 to 4 construction
    /// yards on 100 to 140 worlds and 1,000+ refined unspent).
    /// </summary>
    public bool YardsFromMargin { get; init; }
    /// <summary>Shipyards stack on one system up to this many (bigger ships finish within MaxBuildDays: ceil(cost / yards) x 4 days); 0 = <see cref="YardsPerSystem"/>. DEFAULT 0.</summary>
    public int ShipyardsPerSystem { get; init; }
    /// <summary>New shipyards are Advanced Shipyards (half the cycle, m2-construction §Families) once researched. DEFAULT false.</summary>
    public bool AdvancedShipyards { get; init; }
    /// <summary>
    /// Use every tech (Paul 2026-12-08: "properly research and use all the available tech"): new training facilities and construction yards are
    /// the Advanced kind once researched (Advanced Training Facility, Advanced Construction Yard: same cost and upkeep, half the cycle,
    /// m2-construction §Families), as <see cref="AdvancedShipyards"/> does for shipyards. The Hand AI researched both in every game and built
    /// neither (census, 2026-12-08). DEFAULT false.
    /// </summary>
    public bool AdvancedYards { get; init; }
    /// <summary>
    /// Refit: when the best warship a free shipyard can build does not fit the room but the refined pool pays for it, idle armed warships whose
    /// strength per upkeep is below this percent of the best's are scrapped to make room for it (at most <see cref="RefitShipsPerReview"/> a
    /// production review). 0 = off. DEFAULT 0.
    /// </summary>
    public int RefitBelowPercent { get; init; }
    public int RefitShipsPerReview { get; init; } = 2;
    /// <summary>
    /// Ship research missions out at once, each at its own system with a shipyard (m5-research CanResearch); the other tracks keep one. Research
    /// points from missions are the main road up the ladder (yards add one point a tick, costs scale with the galaxy). DEFAULT 1.
    /// </summary>
    public int ShipResearchMissions { get; init; } = 1;
    /// <summary>The value of a ship research job (0 = <see cref="ResearchValue"/>). DEFAULT 0.</summary>
    public int ShipResearchValue { get; init; }
    /// <summary>
    /// Hold ships (AI trainer 2026-11-26; Paul: the best navy includes the ships that pin a leaving enemy, which suits hit and run too): while
    /// fewer than this percent of the side's armed warships (built or ordered) hold a leaving ship in battle (New battle with
    /// HoldBeamsHoldRetreat on and hold_beam_power at least HoldBeamMinPower: the Edict, the Barricade), the shipyards pick the best of those
    /// that fits first. 0 = off. DEFAULT 0. rule: m4-retreat-damage-repair §6.
    /// </summary>
    public int HoldShipPercent { get; init; }
    /// <summary>
    /// Gravity ships (Rooster 2026-12-08; Paul 2026-12-08: the AI uses all the ships it has): while fewer than this percent of the side's armed
    /// warships (built or ordered) carry a gravity-well projector (the Snare; the Collective only: Subpoenas in the Hand's piles were noise,
    /// Maverick 2026-12-05), the shipyards pick the best of
    /// those that fits first, after the Hold ships. Under the DEFAULT forced-stop trigger (GravityWellShip, Paul 2026-10-16) only such a ship
    /// pulls a passing enemy fleet out of the deep, and with any armed ship it puts an economic blockade on the system it stands at (mines, yards
    /// and research there stop). The refit never scraps one. 0 = off. DEFAULT 0. rule: ai tuning; m1-forced-stop-and-blockade §Rule, §Update 2026-10-12.
    /// </summary>
    public int GravityShipPercent { get; init; }

    // ---- production
    /// <summary>Regiments kept on the system whose loss ends the game (Charter for the Hand, the Hearth for the Collective), at least. DEFAULT.</summary>
    public int CriticalGarrison { get; init; } = 8;
    /// <summary>
    /// The Classic AI's garrison floor (B6b §3): on every own world below 70 support it wants min((79 - s) / 10, 6) regiments (doubled in an uprising),
    /// and 9 on its special world (the Hearth for the Collective, Charter for the Hand); it builds toward that and never moves a regiment that
    /// would leave a world below it. Replaces the B5a last-regiment guard (a weaker form: 1 below 60). It belongs to derived control
    /// (GameSettings.ControlRule = Derived) but stays DEFAULT off under it: with it on, 14 of 32 Hard mirror games had no winner by day 3000 against
    /// 8 with it off, and the Medium mirror failed the games-end floor (AI trainer, 2026-10-18). Off = the rule's need, <see cref="CriticalGarrison"/>
    /// on the critical world, and the B5a guard.
    /// </summary>
    public bool ClassicGarrisonFloor { get; init; }
    /// <summary>Most regiments in one garrison order. DEFAULT.</summary>
    public int GarrisonBatch { get; init; } = 4;
    /// <summary>
    /// Garrisons first (Medium mirror seed 10, Dev lead 2026-10-19): while the side is far ahead (FinishWhenAheadRatio), its garrison orders go
    /// to the worlds in uprising first and then to the worlds with the fewest regiments, shrink to what the upkeep pays for, the upkeep every
    /// garrison still short of its need would take is kept from new ships, and it wants one more training facility per
    /// GarrisonShortPerTrainingFacility regiments short (up to MaxTrainingFacilities). Without it a winning side spent its upkeep on warships it
    /// did not need (seed 10 Hand, day 2500: 4239 of about 5700 upkeep on capital ships against 8 Collective systems) and trained about 45
    /// regiments per 250 days at 4 facilities, while uprisings killed 45-80 and the worlds left with none went to the Collective by support.
    /// Measured (seeds 1-16, Medium mirror and Medium against Hard both ways): no-winner games 8 of 48 (10 off), seed 10 a Hand win.
    /// rule: ai tuning (New AI rule, no sheet); m2-uprisings-and-garrison §Required garrison N. DEFAULT.
    /// </summary>
    public bool GarrisonsFirst { get; init; } = true;
    /// <summary>GarrisonsFirst: one more training facility wanted per this many regiments the garrisons are short. DEFAULT.</summary>
    public int GarrisonShortPerTrainingFacility { get; init; } = 20;
    /// <summary>GarrisonsFirst: most training facilities the side wants. DEFAULT.</summary>
    public int MaxTrainingFacilities { get; init; } = 12;
    /// <summary>
    /// GarrisonsFirstHoldsNavy (AI trainer 2026-11-26, with the best navy): with GarrisonsFirst and the garrisons short, the side orders no new
    /// warships and no refit, and a training facility it wants comes before its other yards. With the best navy's yards and refit on, the
    /// far-ahead Hand otherwise trained about half the regiments (GarrisonsFirst_AFarAheadSideTrainsMoreGarrisonTroops). Off by default,
    /// on with the best navy (AiLevels.BestNavy). rule: ai tuning; m2-uprisings-and-garrison §Required garrison N.
    /// </summary>
    public bool GarrisonsFirstHoldsNavy { get; init; }
    /// <summary>
    /// StrandedAgentsHome (AI trainer 2026-11-26): an own character standing free, off any fleet, in a system the enemy holds (an escaped
    /// member stands free at the place of the check, m5-missions §Foiled) walks to the nearest held system before any mission. Without it the
    /// planner sends missions from there, every one is checked at the origin (talent sensing, detection) and foiled at once: seed 1 MedE, Medium
    /// mirror, a Collective agent at Charter started 11 Espionage missions in 22 days, each sensed by The Chair or Ravilla before leaving.
    /// Officers aboard fleets there are not moved. Off by default, on in Medium and Hard (AiLevels). rule: ai tuning (no sheet).
    /// </summary>
    public bool StrandedAgentsHome { get; init; }
    // ---- the player's advisor (Sibyl). rule: m6-advisor-sibyl (Paul 2026-11-16: "Both", "aggressively develop infrastructure"). DEFAULT values.
    /// <summary>A calm world keeps the garrison of its support minus this many points (one more regiment within 5 of a step). rule: m6-advisor-sibyl §Manage Garrisons 2.</summary>
    public int AdvisorBufferSupport { get; init; } = 5;
    /// <summary>
    /// Free upkeep room every advisor order leaves (regiments, uprisings included, and yards): two mine and refinery pairs of capacity, so one
    /// capacity loss does not start the autoscrap on the player's yards (QA-106). rule: m6-advisor-sibyl §Manage Garrisons 6, §Manage Production 1a.
    /// </summary>
    public int AdvisorUpkeepMargin { get; init; } = 100;
    /// <summary>Sibyl founds a construction yard when the side has fewer than this many (QA-116, 2026-11-20; DEFAULT 1: only with none left). rule: m6-advisor-sibyl §Manage Production 0a.</summary>
    public int AdvisorFoundYardsBelow { get; init; } = 1;
    /// <summary>
    /// Below this much free upkeep room, with Manage Production on, an idle construction yard builds a mine or refinery before a training
    /// facility or a construction yard, so lost capacity comes back before more upkeep is added (QA-107). rule: m6-advisor-sibyl §Manage Production 0.
    /// </summary>
    public int AdvisorRebuildRoom { get; init; } = 200;
    /// <summary>
    /// Construction yards come before more training facilities (m6-advisor-sibyl §Manage Production 1a) only while at least this much upkeep room
    /// is free and a training facility is finished; below it the garrisons' training facilities come first (QA-109). DEFAULT.
    /// </summary>
    public int AdvisorYardsFirstRoom { get; init; } = 300;
    /// <summary>Most training facilities the advisor builds to. rule: m6-advisor-sibyl §Manage Garrisons 9.</summary>
    public int AdvisorMaxTrainingFacilities { get; init; } = 12;
    /// <summary>One more training facility per this many regiments still short. rule: m6-advisor-sibyl §Manage Garrisons 9.</summary>
    public int AdvisorShortPerTrainingFacility { get; init; } = 8;
    /// <summary>Most construction yards the advisor builds to. rule: m6-advisor-sibyl §Manage Production 1a.</summary>
    public int AdvisorMaxConstructionYards { get; init; } = 12;
    /// <summary>One construction yard wanted per this many populated held worlds (plus one). rule: m6-advisor-sibyl §Manage Production 1a.</summary>
    public int AdvisorWorldsPerConstructionYard { get; init; } = 4;
    /// <summary>
    /// Sibyl sends spare regiments standing on one held world to another short of its garrison, before she trains new ones (Paul 2026-12-20: "she
    /// must be able to move existing regiments from systems to systems"). rule: m6-advisor-sibyl §Manage Garrisons 7. Decided: on.
    /// </summary>
    public bool AdvisorMoveRegiments { get; init; } = true;
    /// <summary>Longest trip, in days, she sends a spare regiment on (about one regiment's training time). rule: m6-advisor-sibyl §Manage Garrisons 7. DEFAULT.</summary>
    public int AdvisorMoveMaxDays { get; init; } = 30;
    /// <summary>
    /// The troop ship classes whose presence (with free room), queue or delivery marks a world as the player's loading point; warships that carry a
    /// few regiments do not. rule: m6-advisor-sibyl §Manage Garrisons 7a; m3-ships-and-fighters §Troop ship changes (Bond, Bond II, Mule, Barge),
    /// Indenture (the Hand's fast troop ship, Paul 2026-12-08). DEFAULT.
    /// </summary>
    public IReadOnlyList<string> AdvisorTroopShips { get; init; } = new[] { "Barge", "Bond", "Bond II", "Indenture", "Mule" };

    /// <summary>Regiments (aboard or waiting at the rally system, or queued for it) the AI keeps ready to invade. DEFAULT.</summary>
    public int InvasionRegimentTarget { get; init; } = 10;
    /// <summary>Troop slots the AI wants on its ships. DEFAULT.</summary>
    public int TroopCapacityTarget { get; init; } = 12;
    /// <summary>
    /// HandFerryShips (Maverick 2026-12-18, #636; rule: m6-supply-network §N-6, "AI transport work: AI trainers"): the Hand AI keeps up to this
    /// many lone troop ships (Transport, Bond II) as ferries, with Rooster's Collective ferry code (SimpleAiFerry.cs, FerryShips): the garrisons of
    /// held worlds no training yard reaches through the supply network are loaded from spare regiments (or trained at the nearest yard) and landed
    /// by ship. 0 = off: those worlds get no new regiments, and the Hand's conquests far from its yards stay bare (TaskForces check: 10 garrison
    /// regiments ordered by day 1200 on seed 4 instead of 84 with the network off; on ends sooner on 5 of 12 seeds, floor 7). Hand only, never
    /// the advisor. DEFAULT 1: 2 ferries put the Medium mirror under Paul's DefaultStart Collective floor (MedE seeds 1-8: 2 of 8 won, floor 3).
    /// With 1 (garrisons only, below; 2026-12-19 on m6/supply-network 3dad1b6): TaskForces seeds 1-12 on wins 10, sooner on 10; DefaultStart MedE
    /// 4 of 8; unwalled Hand 14 of 24; Medium mirror MedA seeds 1-48 C/H/open 12/4/32 against 12/5/31 with none (paired: 5 games open only with
    /// it, 4 only without). A ferry never takes a lone transport at the rally or flying there (SimpleAiFerry.cs, Ponytail on #638).
    /// </summary>
    public int HandFerryShips { get; init; } = 1;
    /// <summary>
    /// HandFerryRally (Maverick 2026-12-18, #636; rule: m6-supply-network §N-6): Hand ferries also carry the rally's invasion regiments when no yard
    /// reaches the rally (as the Collective's do). DEFAULT false, garrisons only: the TaskForces check needs only the garrisons, and invasion troops by ferry cost Paul's unwalled-Hand mark (Medium Collective wins of 24, seeds 1-24: no ferry 15,
    /// with them 10, garrisons only 15; mark 12).
    /// </summary>
    public bool HandFerryRally { get; init; }
    /// <summary>
    /// HandFerryShelledDays (Maverick 2026-12-18, #636; rule: m6-supply-network §N-6): Hand ferries skip a world the enemy shelled within this many
    /// days (regiments landed under the guns die there). 0 = off. DEFAULT 60: garrisons-only ferry, unwalled mark 13 of 24 at 0, 15 at 60.
    /// </summary>
    public int HandFerryShelledDays { get; init; } = 60;
    /// <summary>Most fighters in one order. DEFAULT.</summary>
    public int FightersPerOrder { get; init; } = 4;
    /// <summary>Most capital ships in one order. DEFAULT.</summary>
    public int MaxShipsPerOrder { get; init; } = 4;
    /// <summary>A warship is only ordered when the yards of the shipyard system finish it within this many days (m2-construction §Build time: ceil(cost / yards) x 4). DEFAULT.</summary>
    public int MaxBuildDays { get; init; } = 230;
    /// <summary>A ship's price for the strength-per-price choice is refined cost plus this many times its upkeep. DEFAULT.</summary>
    public int UpkeepWeight { get; init; } = 3;
    /// <summary>One ship order keeps its yard busy at most this many days (count x build days), but at least one ship. DEFAULT.</summary>
    public int MaxOrderDays { get; init; } = 160;
    /// <summary>The enemy force a purchase is measured against (strength per price, FleetModule's CombatStrength). DEFAULT: the other side's typical line.</summary>
    public IReadOnlyList<string> ReferenceEnemy(Side side) => side == Side.Hand ? new[] { "Ark", "Ark", "Mender" } : new[] { "Mandate", "Mandate", "Decree" };

    // ---- military
    /// <summary>The fleets at the capital keep adding up (lowest id first) until they reach this strength; they are the home defence and never leave. DEFAULT.</summary>
    public int HomeDefenceStrength { get; init; } = 60;
    /// <summary>A strike fleet leaves its base only when at least this strong. DEFAULT.</summary>
    public int LaunchStrength { get; init; } = 40;
    /// <summary>Own strength must be this percent of the enemy fleets standing at a target (or a relief target). DEFAULT.</summary>
    public int AttackOddsPercent { get; init; } = 150;
    /// <summary>A battle lost (annihilated) at a system is remembered this many days; the odds asked there are multiplied by <see cref="LossOddsFactor"/>. DEFAULT.</summary>
    public int LossMemoryDays { get; init; } = 150;
    public int LossOddsFactor { get; init; } = 3;
    /// <summary>How much of a squadron's strength counts when buying ships (percent). Fights are weighed on capital ships only. DEFAULT: the measure overrates squadrons.</summary>
    public int FighterTrustPercent { get; init; } = 0;
    /// <summary>
    /// BattleYardstick (Paul 2026-12-09, "All A"): warships and the fighter for their bays are chosen by short New battles, fought to the end,
    /// against the enemy line the side has sighted (drones and fighters included), not by the strength formula against ReferenceEnemy.
    /// SimpleAiBattleYardstick.cs. The Hand's only (the Collective arm was cut on measurement). DEFAULT off; on at Hard (AiLevel).
    /// </summary>
    public bool BattleYardstick { get; init; }
    /// <summary>BattleYardstick: enemy fleet pictures no older than this many days make the line. DEFAULT.</summary>
    public int YardstickSightedDays { get; init; } = 360;
    /// <summary>BattleYardstick: the sighted line is scaled to about this price (refined cost plus UpkeepWeight x upkeep per unit). DEFAULT.</summary>
    public int YardstickLinePrice { get; init; } = 800;
    /// <summary>
    /// BattleYardstick: the fighter for the bays is measured on one carrier, the buildable one with the most bays for its price, instead of
    /// each fighter on its best carrier (QA-147 found the every-carrier version buys cheap fighters that lose in big bays). DEFAULT off.
    /// </summary>
    public bool YardstickOneCarrier { get; init; }
    /// <summary>BattleYardstick: battles per candidate (fixed seeds 1..N). DEFAULT.</summary>
    public int YardstickSeeds { get; init; } = 1;
    /// <summary>BattleYardstick: most ships of one class in a test package (the cheap classes stay quick to fight). DEFAULT.</summary>
    public int YardstickMaxShips { get; init; } = 12;
    /// <summary>The AI keeps squadrons at no more than this percent of its fighter berths (their upkeep is real, their worth uncertain). DEFAULT.</summary>
    public int FighterFillPercent { get; init; } = 60;
    /// <summary>A pile (with the fleets already there) goes to relieve a held system when its power is at least this percent of the enemy fleets on or heading to it. DEFAULT.</summary>
    public int DefendOddsPercent { get; init; } = 110;
    /// <summary>A fleet standing with enemy fleets leaves when its power is below this percent of theirs. DEFAULT.</summary>
    public int RetreatOddsPercent { get; init; } = 80;
    /// <summary>
    /// The AI goes after an enemy that attacked it and fled (switch Pursuit), when its fleets as they are now are at least this strong, in percent of what it saw flee and what it knows
    /// of at the refuge: the Hand goes often, the Collective when it can win cheaply (Admiral 2026-12-24). rule: m7-pursuit §7.
    /// </summary>
    public bool Pursue { get; init; } = true;
    public int HandPursueOddsPercent { get; init; } = 130;
    public int CollectivePursueOddsPercent { get; init; } = 200;
    /// <summary>Enemy fleets are hunted only when at most this many ticks away. DEFAULT.</summary>
    public int HuntTicks { get; init; } = 60;
    /// <summary>The system that wins the game (the Hearth for the Hand, Charter for the Collective) is attacked from any distance once a pile is this strong (percent of REF). DEFAULT.</summary>
    public int WinStrikeStrength { get; init; } = 40;
    /// <summary>A system lost to the enemy this many days ago or less is worth double as a target. DEFAULT.</summary>
    public int RetakeDays { get; init; } = 200;
    /// <summary>Attacking regiments wanted per defending regiment, in percent (the duels favour the defender; m3-assault §Resolution). DEFAULT.</summary>
    public int RegimentsPerDefenderPercent { get; init; } = 200;
    /// <summary>Regiments aboard before a fleet leaves for an assault. DEFAULT.</summary>
    public int MinLaunchRegiments { get; init; } = 2;
    /// <summary>Targets are systems of the other side or neutral ones at most this many lanes from a system the side holds. DEFAULT.</summary>
    public int TargetHops { get; init; } = 2;
    /// <summary>The AI stops shelling a system after this many bombardments in 30 days. DEFAULT.</summary>
    public int MaxBombardmentsPer30Days { get; init; } = 4;
    /// <summary>
    /// Fleets that only retreat: when enemy fleets retreated from this side's fleets at least RunnerRetreats times within RunnerMemoryDays at a
    /// system or next to it (the side's own event feed), enemy fleets there are no longer hunted for their own sake (the morale retreat of
    /// m4-battle-classic jumps them to a neighbour, so the hunt turns into a chase with no losses). The system stays a target for an assault. DEFAULT.
    /// </summary>
    public int RunnerRetreats { get; init; } = 1;
    public int RunnerMemoryDays { get; init; } = 30;
    /// <summary>A battle where this side's fleets retreated counts like an annihilation for the odds asked there (LossOddsFactor for LossMemoryDays). DEFAULT.</summary>
    public bool RetreatCountsAsLoss { get; init; } = true;
    /// <summary>
    /// No trip stops (destination included) at a system where the side's fleets retreated within RunnerMemoryDays (it is no target or relief
    /// meanwhile), nor stops on the way where enemy fleets the side sees now outmatch the fleets leaving (RetreatOddsPercent): the forced stop
    /// and the morale retreat would only bounce the fleet back. With fog, scouts also skip trips that stop where armed enemy ships were seen lately. DEFAULT.
    /// </summary>
    public bool AvoidBlockedPaths { get; init; } = true;
    /// <summary>
    /// With fog, a stop on the way at a system the picture shows enemy-held counts as blocked unless its fleets are seen there now: the side
    /// cannot see a gravity well it has not looked at, and the enemy's capital always has one at the start (a fogged strike pile flew
    /// through Charter and was pulled out and destroyed on the v5 map). The router then goes around (free travel). DEFAULT (lead 2026-10-16).
    /// </summary>
    public bool FogAvoidEnemyStops { get; init; } = true;

    /// <summary>
    /// A lone home guard stronger than HomeDefenceStrength splits off its newest armed ships as a strike group, so new ships built at a
    /// shipyard world don't sit merged into the guard all game (the Collective pile parked on its HQ on the v5 map). DEFAULT (lead 2026-10-16).
    /// </summary>
    public bool SplitHomeSurplus { get; init; } = true;

    /// <summary>
    /// A fleet going around a blocked stop sends one order with waypoints for the whole detour (the router's waypoints, m1-travel §Path rule (3);
    /// Paul approved the AI adding its own waypoints, 2026-10-16 19:37). Off = one leg at a time, planning again on arrival with what the side sees then. DEFAULT off (lead 2026-10-16): measured on the v5 map,
    /// on made two play tests miss their win (Collective vs passive Hand, fogged Hand seed 3), because a committed detour cannot react. The AI trainer may revisit it.
    /// </summary>
    public bool DetourWithWaypoints { get; init; } = false;
    /// <summary>
    /// A detour whose first stop is a system the side does not hold ends instead at the first held stop of the way around (SimpleAi.DetourLeg),
    /// so the fleet does not forget its trip at a stranger's system and turn back (AI trainer 2026-10-17: a strike pile bounced between its
    /// rally system and a Hand stop for 200 days on the v5 map). DEFAULT off: with this and InvasionBatchesOnly on, Medium against
    /// Medium without them took 54% of the systems over 16 seeds x both sides, inside the 55% a placebo change scored, and the single-seed
    /// play tests took other courses (fogged Hand seed 3 had no winner by day 1900). Off = the AI of before.
    /// </summary>
    public bool DetourToHeldStop { get; init; } = false;
    /// <summary>
    /// The invasion regiments the AI counts as ready (InvasionRegimentTarget) are those aboard and the spares standing at least
    /// MinLaunchRegiments together; a lone spare on a far system is not counted (AI trainer 2026-10-17: thirty lone starting regiments on
    /// Collective worlds stopped every invasion build on the v5 map). DEFAULT off, measured with DetourToHeldStop (see there); alone it took the
    /// passive Collective's HQ on day 748 instead of 1282 but ended the AI-vs-AI seed 5 game on day 214 with no battle. Off = every spare counts.
    /// </summary>
    public bool InvasionBatchesOnly { get; init; } = false;
    /// <summary>
    /// The Collective counts as ready for InvasionRegimentTarget only the regiments aboard its ships and the spares standing at its rally
    /// system, where the strike piles load; spares left on other worlds no longer stop the training (AI trainer 2026-11-07, Paul "fix" the
    /// Collective training too few troops). Without it the Collective counted about 45 spares scattered over its worlds as an invasion force,
    /// built almost nothing more and kept about 900 of its upkeep room unused on day 500, while the Hand's shelling killed those spares (4,431
    /// Collective regiments lost to bombardment in 96 games). Medium mirror, 96 seeds (1-96), day 3000, fog, main aeb5f12, Hand / Collective /
    /// no winner: off 26 / 36 / 34, on 19 / 48 / 29; Medium Hand against the Hard Collective: off 15 / 55 / 26, on 11 / 69 / 16. Collective only
    /// (the Hand never reads it). DEFAULT off (Medium and Hard turn it on; Easy keeps the old count).
    /// </summary>
    public bool InvasionReadyAtRally { get; init; }
    /// <summary>A strike pile of WinStrikeStrength fetches the regiments for the game-winning system first when at most this many regiments are believed there (-1 = never). DEFAULT.</summary>
    public int WinRushDefenders { get; init; } = 2;
    /// <summary>Target value added to the enemy HQ the side knows (KnownEnemyHq), and to the game-winning system for a pile of WinStrikeStrength
    /// (the Hand's known HQ, the Collective's Charter). AI tuning, the values of before as DEFAULTs.</summary>
    public int KnownHqValue { get; init; } = 200;
    /// <summary>
    /// Pin the Hearth (adaptive commander plan 5, AI trainer "Maverick" 2026-12-01): a Hand strike pile of at least this many ships goes to the
    /// Hearth world its own picture shows (KnownEnemyHq) and stays in orbit there, landing when it can, instead of leaving; its blockade keeps
    /// the Hearth from leaving (m5-fog-and-hq §F6 departure refusal: 100 - 5 x ships - 2 x fighters below 31, so 14 ships alone pin it) while
    /// the strike comes, and strike piles fetch troops for the pinned Hearth whatever garrison they believe there (WinRushDefenders). Hand only,
    /// a sparring tool (the Pinner bot, with HandReadsShellings). Measured against the Hard Collective, main e11dffa, MedE 1365-1492, 128 games,
    /// games where the Hearth fell: plain Hard 19, HandReadsShellings alone 30, both 40 (paired, pin over reads: 1 against 11, z 2.9).
    /// 0 = off. DEFAULT 0; the Hard level sets 14 (Paul 2026-12-04 card "Yes, Hard only", AiLevels.HardPinHearthShips).
    /// </summary>
    public int PinHearthShips { get; init; }
    /// <summary>
    /// Pin the Hearth: the pin holds only while the Hand's sighting of the Hearth (its picture's KnownHq stamp) is at most this many days old;
    /// older, the ships return to their other work (Dev lead on #488: a Hearth that left under failed looks kept 14 ships on an empty world).
    /// 0 = no limit. Measured with Pinner, Hard Collective, main a851328, MedE 1365-1492, 128 games: 180 days took 34 Hearths against 40 with no
    /// limit (paired 4 against 10), with the same wins (12/77/39 against 12/78/38): a stale pin costs little and a capped one lets Hearths go.
    /// The cap reads the sighting's age, not how long the pin has failed: ships in orbit do not refresh that sighting (m5-fog-and-hq §N5/§N6:
    /// only a recon look, a full copy or a tip writes it; a fleet's presence writes it only with PresenceRevealsHq, off by default), so the
    /// cap also lifts pins that still hold the Hearth, which likely explains most of the 6 Hearths it let go. DEFAULT 0 (Pinner keeps it).
    /// </summary>
    public int PinHearthMaxDays { get; init; }
    /// <summary>
    /// HandReadsShellings (AI trainer "Maverick" 2026-12-02, Dev lead on #488): the Hand reads its own shellings and refused landings as the
    /// Collective does (ShieldsFeltDays, WinWallsForgetDays, WinWallsFeltDown at its win target, the Hearth its picture shows: SimpleAiHandPlans.cs
    /// SiegeReadsOn). Hard Collective, main e11dffa, MedE 1365-1492, 128 games, Hand / Collective / open, Hearth lost: plain Hard 7/80/41, 19;
    /// this alone 11/75/42, 30 (paired, Hearth 6 against 17, z 2.3). DEFAULT off; the Hard level turns it on (Paul 2026-12-04 card "Yes, Hard only").
    /// </summary>
    public bool HandReadsShellings { get; init; }
    /// <summary>
    /// Read the tells (the Reader sparring bot, AI trainer "Maverick" 2026-12-04, asked by Rooster): a Collective invasion is prepared by
    /// sabotage and espionage on a world's defences, then incitement, then a landing 30 to 90 days later, and a human Hand that sees two
    /// sabotages near one world reinforces it. The Hand counts the enemy missions its own feed showed it (TellSeen: foiled, seen inbound,
    /// detected, an own facility sabotaged) and the enemy's shellings of its worlds over the last ReadTellsDays; a held world with at least
    /// ReadTellsMin of them within ReadTellsRadius map units is told, the ReadTellsWorlds most told kept. Fog only, no cheats: nothing the
    /// Hand's feed did not show. A told world keeps at least ReadTellsGarrison regiments (the garrison builder sends them; never loaded off).
    /// Hard mirror, MedE 1365-1492, 3000 days, Hand / Collective / open, Hearths lost, plain Hard against 4 here: zones off 9/71/48, 40 against
    /// 20/65/43, 43 (paired Hand wins 18 against 7); zones on 9/85/34, 34 against 12/90/26, 29; MedA 1365-1428 25/14/25, 36 against 24/10/30, 36.
    /// Fresh MedE 1493-1620, zones off: 14/62/52, 42 against 18/59/51, 55. The Hard level sets 4 since 2026-12-05 (AiLevels.HardReadTellsGarrison). A watch fleet at the most told world as well (the first Reader) lost the war: zones off 0/113/15,
    /// 60 Hearths, watch alone 2/106/20; cut. The tells never pointed at the Hearth: in 36 of 37 Hearths the Reader took that plain Hard did
    /// not, the Hand had seen no tell within 60 map units of it in the 90 days before. 0 = off (DEFAULT; Easy and Medium). Hand only.
    /// </summary>
    public int ReadTellsGarrison { get; init; }
    /// <summary>Read the tells: days a tell counts (Rooster's 90: the landing follows the preparation by 30 to 90 days). DEFAULT 90.</summary>
    public int ReadTellsDays { get; init; } = 90;
    /// <summary>Read the tells: map units around a held world in which its tells count (FrontAreaRadius's 60). DEFAULT 60.</summary>
    public int ReadTellsRadius { get; init; } = 60;
    /// <summary>Read the tells: tells (distinct system and day) a held world needs around it to be told ("two sabotages near one world"). DEFAULT 2.</summary>
    public int ReadTellsMin { get; init; } = 2;
    /// <summary>Read the tells: at most this many told worlds, the most told first (ties by name). DEFAULT 3.</summary>
    public int ReadTellsWorlds { get; init; } = 3;
    public int WinTargetValue { get; init; } = 400;
    /// <summary>
    /// A fleet that has shelled a target lands when it carries what PickTarget asked (Need of half the believed defenders), not the full Need again.
    /// Off = the AI of before (it shelled and left forever when the believed garrison stayed at the unseen guess). DEFAULT true (m6 stall fix).
    /// </summary>
    public bool ShelledLandingNeed { get; init; } = true;
    /// <summary>A fleet whose ships average below this hull percent stays (or goes) to a shipyard instead of launching. DEFAULT.</summary>
    public int RepairBelowPercent { get; init; } = 70;

    // ---- difficulty handicaps (ai/09 §6, specs/ai/data/difficulty-table.csv; AiLevels sets them per level). DEFAULT = off (the Medium AI).
    /// <summary>
    /// Pick noise: the chance (percent) that a strike pile takes a random one of its three best targets instead of the best (private generator).
    /// ai/09 §6 row "pick noise" (Easy 30). DEFAULT 0.
    /// </summary>
    public int PickNoisePercent { get; init; }

    /// <summary>
    /// Game plan spread (AI trainer 2026-11-19; Paul: "the Collective ALWAYS captures Excubia ... I don't want the enemy to be predictable").
    /// Collective only, like the guerrilla switches: the Hand AI stays a straightforward machine (Paul 2026-11-19).
    /// The AI's private generator is seeded from the game as well as the day (<see cref="AiMemory.Plan"/>), and each game draws its own liking
    /// for every sector and every system: a sector's targets are worth up to this many percent more to it in this game (never less, since 2026-11-20). The liking is
    /// redrawn every <see cref="PlanDays"/>, so the front moves during a game too. 0 = the same picture gives the same plan in every game (the AI
    /// of before). DEFAULT 0; AiLevels sets it for every level.
    /// </summary>
    public int PlanSectorSpreadPercent { get; init; }
    /// <summary>The same liking per system, on top of the sector's (percent either way). DEFAULT 0; AiLevels sets it for every level.</summary>
    public int PlanSystemSpreadPercent { get; init; }
    /// <summary>Days a game plan's liking lasts before it is drawn again (AI trainer 2026-11-19). DEFAULT 180.</summary>
    public int PlanDays { get; init; } = 180;

    /// <summary>
    /// Campaigns (AI trainer 2026-11-26; Paul 2026-11-26, "VERY important": the AI builds plans that make sense; the Collective weakens a
    /// sector's defences and threats by sabotage before it invades, and the preparation hints at what is coming). The side picks one enemy
    /// sector within reach (one of the <see cref="CampaignChoices"/> best, this game's draw, not the last one), prepares it for
    /// <see cref="CampaignPrepareDays"/> (missions there worth <see cref="CampaignAgentPercent"/>, sabotage aimed at defences, looks, raids worth
    /// <see cref="CampaignRaidPercent"/>), then strikes (invasions there worth <see cref="CampaignStrikePercent"/>) until it holds
    /// <see cref="CampaignHoldPercent"/> of the sector's populated worlds or <see cref="CampaignMaxDays"/> pass. The Collective only: the same plan made
    /// the AI Hand lose 31 of 32 Medium mirrors, so the Hand's needs its own design. Off = no campaign (DEFAULT); on at Medium and Hard.
    /// The values below were tuned on 32 Medium mirrors (AI trainer 2026-11-26, notes specs/engine/ai-notes/2026-11-26-campaign-game-log.md).
    /// </summary>
    public bool Campaign { get; init; }

    /// <summary>
    /// Fortify (AI trainer 2026-11-26; the adaptive commander, specs/engine/ai-notes/2026-11-26-adaptive-commander.md, plan 1 of both sides;
    /// strategy note 2026-11-26-how-to-win.md §2.1: neither AI ever built a battery or a shield). The side's construction yards put
    /// <see cref="FortifyShields"/> shield generators (Escrow II once researched, else Escrow I) and <see cref="FortifyBatteries"/> batteries
    /// (Lien-150) on its first <see cref="FortifyWorlds"/> key worlds: the capital (the Hand's Charter, the Collective's Hearth world), then the
    /// worlds with the most yards, then the most mines. Two complete shields forbid an assault (m3-assault check 4) and each battery shoots one
    /// landing regiment (m3-assault §1). The capital comes right after the first shipyard and training facility; the other key worlds only
    /// while the refined stock is at <see cref="ExtraYardRefinedReserve"/> or more. 0 = never (DEFAULT, the AI before 2026-11-26).
    /// </summary>
    public int FortifyWorlds { get; init; }
    /// <summary>Shield generators wanted on each Fortify world (<see cref="FortifyWorlds"/>); 2 = assault-proof (m3-assault check 4).</summary>
    public int FortifyShields { get; init; } = 2;
    /// <summary>
    /// Thick walls on Charter (AI trainer 2026-11-29: Charter falls by assault in every Collective win, mostly days 800-1650): the Hand's
    /// Fortify wants this many shield generators on Charter instead of <see cref="FortifyShields"/>. Each absorbs its strength from a bombarding
    /// pile's power (m3-bombardment §2), so the Collective's sieges hit nothing until they mass more than the walls absorb. Hand only (the
    /// Collective walling its Hearth's world the same took the Hand's gain away). 0 = <see cref="FortifyShields"/> (DEFAULT); AiLevels sets 4 at
    /// Hard. Hard mirror, fog, day 3000, Hand / Collective / open, 384 games (MedE 601-856, MedA 601-728), main f010918: off 58/249/77 with
    /// Charter lost in 306 games, 4 shields 70/225/89 with Charter lost in 255; on the 288 games not used to pick it, 42/185/61 against 52/175/61.
    /// Notes (Ponytail on #465): Charter's walls take 5 of its energy slots (4 shields and the Fortify battery), the battery comes after the 4 shields,
    /// 2 builds later than with 2, and a stand-in capital after Charter falls gets FortifyShields (2), as the switch names Charter itself.
    /// </summary>
    public int CharterShields { get; init; }
    /// <summary>
    /// Optional stock paid now (AI trainer 2026-11-29, QA r272: seed 755 Hard mirror, the Hand ordered a Bond and 4 Pacifiers with 0 refined, and
    /// its own upkeep-crisis scraps took them 20 to 70 days later): invasion regiments and troop transports are ordered only when the refined
    /// pool already pays for them (m2-construction: a yard waits for refined, so an unpaid order sits while the upkeep room it booked can vanish).
    /// Garrison regiments and warships keep their usual rules. Hand only. false = off (DEFAULT); Hard sets it with <see cref="CrisisScrapsSpareYards"/>
    /// (measured together, see there).
    /// </summary>
    public bool OptionalBuildsPaid { get; init; }

    /// <summary>
    /// Spare yards before warships in an upkeep crisis (AI trainer 2026-11-30, QA-140: seeds 752 and 755 Hard mirror, MedA, the Hand lost mines,
    /// scrapped 500+ upkeep of its warships by order, kept 9 advanced shipyards and 6 training facilities idle, then lost its worlds and, last,
    /// its construction yards). When on, PlanUpkeepCrisis offers the side's idle shipyards and training facilities beyond
    /// <see cref="CrisisKeepYards"/> per family first, highest upkeep first. Construction yards are never offered (they build the mines and
    /// refineries that end the overdraft). Hand only. false = off (DEFAULT). Hard sets it, with <see cref="OptionalBuildsPaid"/>: Hard mirror, fog, day 3000, main
    /// ce7d57c, 384 games (MedE 601-856, MedA 601-728), Hand / Collective / open 26/255/103 off, 37/217/130 both on; on the 288 games not
    /// used before, 18/200/70 against 29/164/95. Medium (192 games) gained nothing: 11/155/26 off, 7/152/33 both, 8/155/29 this alone,
    /// 10/155/27 OptionalBuildsPaid alone, so Medium keeps both off. The construction yards the Hand loses to autoscrap did not drop (1693
    /// against 1751 at Hard): they go when the mine worlds are lost, below what any order can save.
    /// </summary>
    public bool CrisisScrapsSpareYards { get; init; }

    /// <summary>Shipyards and training facilities each kept by CrisisScrapsSpareYards (busy ones first, then advanced ones, then lowest id). DEFAULT 2.</summary>
    public int CrisisKeepYards { get; init; } = 2;

    /// <summary>
    /// Deep economy (AI trainer 2026-11-30): a new mine or refinery site loses this much score for each lane it lies short of being more than
    /// DeepSiteHops lanes from the nearest world the side sees enemy-held (Nearby graph): next to one it loses DeepSiteHops times this,
    /// DeepSiteHops + 1 lanes away or more nothing. So the Hand builds its economy where the raiders reach last. By day 1000 the
    /// Collective's shelling destroys about 76 Hand facilities per game (Hard mirror, MedE 601-632). Hand only. 0 = off (DEFAULT).
    /// </summary>
    public int DeepSitePenalty { get; init; }
    /// <summary>Deep economy: a site more than this many lanes from the enemy counts as safe (DeepSitePenalty). DEFAULT 4.</summary>
    public int DeepSiteHops { get; init; } = 4;
    /// <summary>
    /// Deep economy (QA-141, AI trainer 2026-11-30): a site the enemy shelled within ShelledSiteDays counts as next to the enemy (the whole
    /// DeepSitePenalty x DeepSiteHops), however deep it lies, so a deep world just shelled is no more attractive than the front. Needs
    /// ShelledSitePenalty on (its notes). Without it, at Hard the deep penalty (up to 60) swamped the shelled one (10 per shelling) and the
    /// share of new Hand mines and refineries on worlds shelled in the last 60 days rose from 1.0% to 1.8%. Off (DEFAULT).
    /// </summary>
    public bool DeepSiteShelledFront { get; init; }
    /// <summary>Batteries (Lien-150) wanted on each Fortify world (<see cref="FortifyWorlds"/>).</summary>
    public int FortifyBatteries { get; init; } = 1;
    /// <summary>
    /// Use every tech (Paul 2026-12-08): each Fortify world also keeps as many heavy batteries (Mordant Covenant II, once researched) as it
    /// keeps Lien-150s. A Lien-150 fires ion, which drains a bombarding ship's shields and grounds it but never harms its hull; a Covenant
    /// fires heavy cannon at the hull, so after the Liens' shots it can destroy the ship (B7-bombardment §4). Covenant II has 5000 attack for 4
    /// upkeep; Covenant I (800 for 7) is never chosen. The Hand AI researched Covenant II and built none (census, 2026-12-08). DEFAULT false.
    /// </summary>
    public bool CovenantBatteries { get; init; }
    /// <summary>
    /// Guard raided worlds (AI trainer 2026-11-27, the economy guard under every plan; Paul 2026-11-27: "a management layer under each of them,
    /// ensuring the basic requirements for managing resources"): a held world with the side's mines or refineries that was shelled in the last
    /// GuardRaidedDays gets GuardRaidedShields shield generators, up to GuardRaidedWorlds worlds, the most shelled first, right after the key worlds
    /// (Fortify). Measured 2026-11-27 (seeds 1-8, day 1000): the Medium Hand lost 41 mines and refineries per game to Collective shelling, and 59%
    /// of those strikes had power under 40 (one Escrow I absorbs 40, m3-bombardment §2). 0 = off (DEFAULT).
    /// </summary>
    public int GuardRaidedDays { get; init; }
    public int GuardRaidedShields { get; init; } = 2;
    public int GuardRaidedWorlds { get; init; } = 6;
    /// <summary>
    /// Capital alarm (AI trainer 2026-11-27, the sparring Hand; a human keeps its fleet home when its capital is in danger, not all the time):
    /// for CapitalAlarmDays after an enemy fleet stood on the critical world (Charter for the Hand, the Hearth's world for the Collective) or a
    /// world one lane from it, or fought or shelled there, the home guard wants the task-force strength (the strongest enemy fleet known, with
    /// TaskForceMarginPercent) instead of HomeDefenceStrength, strike piles go home while it is short, and the world keeps CapitalAlarmGarrison
    /// regiments. Measured 2026-11-27: every Charter fall in seeds 1-8 was a landing with no Hand ship at Charter and 0-3 regiments on it, while
    /// a home guard of 200 at all times starved the Hand (0 wins of 32). 0 = off (DEFAULT).
    /// </summary>
    public int CapitalAlarmDays { get; init; }
    public int CapitalAlarmGarrison { get; init; } = 16;
    /// <summary>
    /// Shelled garrison (AI trainer 2026-11-27, the sparring Hand's answer to the Collective's Neutralise plan: a human reinforces a world being
    /// shelled): a held world with a bombardment in the side's notes of the last ShelledGarrisonDays keeps at least ShelledGarrison regiments
    /// (the garrison builder sends them; they are never loaded off it). 0 = off (DEFAULT).
    /// </summary>
    public int ShelledGarrison { get; init; }
    public int ShelledGarrisonDays { get; init; } = 120;
    /// <summary>
    /// The garrison planner counts the side's fighter squadrons on the ground the way the rule does (m2-uprisings-and-garrison §Fighters back the
    /// garrison: half a regiment each, at most half of what the regiments give, nothing alone; Paul 2026-11-28 "make sure they do"): a world
    /// needs the fewest regiments that reach its garrison target with the squadrons standing there, the regiments above that are spare, and
    /// squadrons a garrison leans on are neither loaded onto a fleet nor scrapped for upkeep. Building fighters for this is never worth it (a
    /// Tranches regiment gives 1 G for 3 upkeep, a Gleaner half a G for 3), so the AI only counts the squadrons it already has. Both sides and the
    /// advisor (Sibyl) read it. DEFAULT on (AI trainer A/B 2026-11-29, main 34a6a3c, Medium vs Medium, 96 games each (MedE 601-664, MedA
    /// 601-632), Hand / Collective / open, off -> Hand only -> both sides: plain Hand 6/83/7 -> 5/83/8 -> 5/84/7, Hand uprisings 3889 -> 4050
    /// -> 3962; Grinder 10/70/16 -> 12/71/13 -> 10/70/16, Hand uprisings 4426 -> 4288 -> 4374). Wins do not move: few squadrons wait on the
    /// ground. False = regiments only, as before.
    /// </summary>
    public bool GarrisonCountsFighters { get; init; } = true;
    public int CampaignPrepareDays { get; init; } = 120;
    public int CampaignMaxDays { get; init; } = 420;
    public int CampaignHoldPercent { get; init; } = 70;
    public int CampaignChoices { get; init; } = 3;
    /// <summary>
    /// Campaigns at once (AI trainer 2026-11-26; Paul 2026-11-26: the Collective starts scattered in the Farreach and can attack from several
    /// angles at once, the number of simultaneous attacks can rise with difficulty). Each runs as the first, in its own sector at least
    /// CampaignApartHops lanes from the others' worlds when it can be. DEFAULT 1; Hard 2 (AiLevels). rule: ai tuning.
    /// </summary>
    public int CampaignsAtOnce { get; init; } = 1;
    /// <summary>CampaignsAtOnce: the fewest lanes between a new campaign's sector and any world of another running campaign's sector. DEFAULT.</summary>
    public int CampaignApartHops { get; init; } = 2;
    public int CampaignAgentPercent { get; init; } = 500;
    public int CampaignRaidPercent { get; init; } = 300;
    public int CampaignStrikePercent { get; init; } = 800;
    /// <summary>Campaign strike: an invasion outside the campaign's sector is worth this percent (100 = unchanged).</summary>
    public int CampaignOffTargetPercent { get; init; } = 40;
    /// <summary>Campaign preparation: a fresh invasion outside the campaign's sector is worth this percent (100 = unchanged; a retake never changes).</summary>
    public int CampaignPrepareOffTargetPercent { get; init; } = 40;
    /// <summary>Campaign: a Sabotage in the campaign's sector is also worth this per defence seen there (shields and batteries guard the invasion).</summary>
    public int CampaignDefenceValue { get; init; } = 120;

    /// <summary>
    /// Front plans (AI trainer 2026-11-26; Paul 2026-11-26: the commander uses different strategies per front on Medium and Hard). Each new
    /// campaign (a front) picks the plan that fits its sector best, a different one from the other fronts when it can: Campaign (sabotage the
    /// defences, then invade: the plan before 2026-11-26), Bleed (incite uprisings, so the Hand must double its garrisons) or Starve (raids and
    /// sabotage on mines and yards). The fit reads only the side's picture of the sector. Off = every front is a Campaign (DEFAULT).
    /// Design: specs/engine/ai-notes/2026-11-26-adaptive-commander.md §3-§4.
    /// </summary>
    public bool FrontPlans { get; init; }
    /// <summary>Bleed fronts (<see cref="FrontPlans"/>): an Incite Uprising there is worth this percent more again (on top of CampaignAgentPercent).</summary>
    public int BleedIncitePercent { get; init; } = 300;
    /// <summary>Starve fronts (<see cref="FrontPlans"/>): a raid there is worth this percent, in the preparation and the strike alike.</summary>
    public int StarveRaidPercent { get; init; } = 600;
    /// <summary>Starve fronts (<see cref="FrontPlans"/>): a sabotage there is worth this percent more again (on top of CampaignAgentPercent).</summary>
    public int StarveSabotagePercent { get; init; } = 200;
    /// <summary>
    /// Front memory (AI trainer 2026-11-26; Paul 2026-11-26: a plan that failed because of specific conditions may work in a different setting):
    /// each ended front leaves a verdict with the conditions it ran in (AiVerdict), and a new front's plan fit is raised or cut only by the
    /// verdicts of the same plan in the same conditions, fading after <see cref="FrontMemoryFadeDays"/>. Needs <see cref="FrontPlans"/>. Off = no
    /// memory (DEFAULT).
    /// </summary>
    public bool FrontMemory { get; init; }
    /// <summary>Front memory (<see cref="FrontMemory"/>): after this many days a verdict counts half as much.</summary>
    public int FrontMemoryFadeDays { get; init; } = 180;
    /// <summary>
    /// Hand fronts (AI trainer 2026-11-26, experiment; Paul 2026-11-26: the Hand expands in several directions too): the Hand runs campaigns
    /// (<see cref="Campaign"/>) as well. Off = the Collective only (DEFAULT; the Collective's campaign made the Hand lose 31 of 32 mirrors).
    /// </summary>
    public bool HandFronts { get; init; }
    /// <summary>
    /// Safe economy sites (AI trainer 2026-11-29: Collective raids kill ~53 Hand mines and refineries a game, five worlds take 74% of the hits,
    /// and the Hand rebuilt on the freed slots): a new Hand mine or refinery site's score loses this much per enemy bombardment at the world in
    /// the side's notes of the last <see cref="ShelledSiteDays"/>. Hand only (the Collective gained nothing from it). 0 = off (DEFAULT); AiLevels sets
    /// it at Medium and Hard. MedE 601-664 + MedA 601-632, fog, day 3000, Hand / Collective / open, main f3d8ed7: Medium mirror 5/83/8 off,
    /// 8/73/15 at 10 (Hand mine/refinery pairs at day 1000 +25%); Hard mirror 12/70/14 off, 17/63/16 at 10 (+7%); Grinder 11/70/15 off, 13/70/13 at 10.
    /// </summary>
    public int ShelledSitePenalty { get; init; }
    /// <summary>ShelledSitePenalty: how far back the bombardments count, in days (the fog memory's 60 days, FogKillMemoryDays, as measured). DEFAULT.</summary>
    public int ShelledSiteDays { get; init; } = 60;
    /// <summary>
    /// Hand raids (AI trainer 2026-11-27, sparring bots): the Hand uses the Guerrilla odds, reach and raids (<see cref="Guerrilla"/>) as the
    /// Collective does, so a Hand sparring bot can play the raider a human plays: shell the Collective's mines, refineries and yards rather than
    /// take worlds. Off = Guerrilla is the Collective's only (DEFAULT).
    /// </summary>
    public bool HandRaids { get; init; }
    /// <summary>
    /// Siege (AI trainer 2026-11-26; the adaptive commander's Siege plan): a fleet carrying troops at a world whose seen shields forbid an
    /// assault (m3-assault check 4) shells it with the Military target (m3-bombardment: shields are Military targets, no support cost), up to
    /// MaxBombardmentsPer30Days, instead of leaving at once. Off = it leaves (DEFAULT, the AI before 2026-11-26).
    /// </summary>
    public bool SiegeShields { get; init; }
    /// <summary>
    /// Room floor (AI trainer 2026-11-26, QA-127): while the side's free upkeep room is under this, its construction yards build mines and
    /// refineries before anything else and found no construction yard from the margin (YardsFromMargin). 0 = off (DEFAULT).
    /// </summary>
    public int RoomFloor { get; init; }
    /// <summary>
    /// Yard systems (AI trainer 2026-11-27, QA-127: the Medium Hand had 2-3 yard systems at day 200, each building one thing at a time, so its
    /// bombarded mines and refineries never came back): while the side has fewer systems with a construction yard than this, it founds more
    /// (m2-construction §Founding a construction yard), up to FoundYardsAtOnce at once, from the upkeep margin, while refined is at least
    /// ExtraYardRefinedReserve. The Collective only (Rooster 2026-11-29, Paul "AI must SPEND": at day 250 the Hard Collective held 1,237 refined
    /// and 1,435 upkeep room unspent with 2 construction yards and 1 shipyard; the Hand version measured flat on 2026-11-27). 0 = off (DEFAULT).
    /// </summary>
    public int FoundYardSystems { get; init; }
    /// <summary>Yard systems: foundings at once (FoundYardSystems).</summary>
    public int FoundYardsAtOnce { get; init; } = 2;
    /// <summary>
    /// Shell game (AI trainer 2026-11-26; the adaptive commander's Collective plan 2): with fog and SafeHearth, the Collective walls this many
    /// bolt-holes besides the Hearth's world (FortifyShields shields and FortifyBatteries batteries each, as Fortify; quiet held worlds far from
    /// the Hand, walled ones kept first), and a moving Hearth prefers a walled world by ShellWalledScore (m5-fog-and-hq §F6; m3-assault check 4:
    /// two complete shields forbid an assault). 0 = off (DEFAULT).
    /// </summary>
    public int ShellHoles { get; init; }
    /// <summary>Shell game: score a walled world (FortifyShields complete shields) gets as the Hearth's destination; a lane of distance from the Hand is 1000.</summary>
    public int ShellWalledScore { get; init; } = 3000;
    /// <summary>Campaign preparation: Espionage looks out at once on the sector's enemy worlds whose picture is older than CampaignLookDays, each worth CampaignLookValue.</summary>
    public int CampaignLooks { get; init; } = 2;
    public int CampaignLookDays { get; init; } = 60;
    public int CampaignLookValue { get; init; } = 400;
    /// <summary>
    /// Most offensives at once: armed own fleets flying to, or standing on, a system the side does not hold. A strike pile does not pick a new
    /// target while that many are out (it still relieves held systems). ai/09 §6 row "concurrent offensive jobs" (Easy 1). DEFAULT no limit.
    /// </summary>
    public int MaxOffensives { get; init; } = int.MaxValue;

    // ---- fog of war. rule: m5-fog-and-hq §N8 (the AI reads exactly what its side sees)
    /// <summary>
    /// Read the other side only through the side's KnowledgeView (pictures, own sightings, filtered events, own HQ belief). DEFAULT false for
    /// now so the existing AI behaviour and tests do not change; the owner's decision (economy-ai D4, ai/12 D3) is that the AI plays fair, so
    /// this is to become true once the M6 AI reads the view itself.
    /// </summary>
    public bool UseFog { get; init; }
    /// <summary>With fog, the regiments assumed on an enemy-held system whose ground forces the side has never seen (a system its picture shows neutral: none). DEFAULT (AI tuning, no rule).</summary>
    public int FogUnknownDefenders { get; init; } = 2;

    // ---- fog: scouting (m6 fog AI; ai/12 P7, ai/07 §7 "spend scouts where probability / travel time is highest"). All AI tuning, DEFAULT.
    // A scout is a fleet of exactly one ship of a scout class with nothing aboard; the AI keeps up to ScoutCount of them (fewer when their
    // upkeep would pass ScoutUpkeepBudget), splitting one off a pile or building one, and sends each to the system whose picture is most
    // worth refreshing (unexplored, stale, enemy-held, or a likely Hearth for the Hand) per day of travel.
    /// <summary>Scouts wanted (fog only). DEFAULT.</summary>
    public int ScoutCount { get; init; } = 4;
    /// <summary>Most upkeep (maintenance points) all scouts together may cost. DEFAULT.</summary>
    public int ScoutUpkeepBudget { get; init; } = 60;
    /// <summary>Scout classes by side, first available wins for builds (cheap upkeep first). DEFAULT.</summary>
    public IReadOnlyList<string> ScoutClasses(Side side) => side == Side.Hand ? HandScouts : CollectiveScouts;
    public IReadOnlyList<string> HandScouts { get; init; } = new[] { "Bond" };
    public IReadOnlyList<string> CollectiveScouts { get; init; } = new[] { "Mule" };
    /// <summary>Scouts look at systems at most this many lanes from a held system (Hand: HQ candidates at any distance). DEFAULT.</summary>
    public int ScoutHops { get; init; } = 4;
    /// <summary>Scouting value of a never-explored system. DEFAULT.</summary>
    public int ScoutUnexploredValue { get; init; } = 100;
    /// <summary>A picture this many days old is fully stale (value 100 for scouting; full staleness margin for estimates). DEFAULT.</summary>
    public int StaleDays { get; init; } = 120;
    /// <summary>A stale picture of an enemy-held system is worth this many times a neutral one for scouting. DEFAULT.</summary>
    public int ScoutEnemyFactor { get; init; } = 2;
    /// <summary>Scouts avoid systems where the picture shows armed enemy ships seen within this many days. DEFAULT.</summary>
    public int ScoutAvoidFleetDays { get; init; } = 30;
    /// <summary>A scout tries at most this many of its best targets for a trip that stops nowhere near armed enemy ships or a recent own retreat. DEFAULT.</summary>
    public int ScoutPathChecks { get; init; } = 8;
    /// <summary>
    /// Scouts strike off for this many days a system where ScoutRefusedTimes unarmed trips of the side (a scout, a lone troop ship) were
    /// turned away or destroyed: no target, no stop on the way. Since squadrons on a planet fight alone (QA-206, #824) a lone Bond flew into
    /// the same Fangs again and again (Dev lead, seed 7: 23 times at Vorsa). By side: Hand DEFAULT 360 (8 Hard games: Hand scout bounces
    /// 117 -> 71, none left at the same world inside the window but lone-ship standoffs), Collective DEFAULT 0. 0 = off (the AI of before).
    /// </summary>
    public int ScoutRefusedDays(Side side) => side == Side.Hand ? HandScoutRefusedDays : CollectiveScoutRefusedDays;
    public int HandScoutRefusedDays { get; init; } = 360;
    public int CollectiveScoutRefusedDays { get; init; } = 0;
    /// <summary>Turn-aways within ScoutRefusedDays that strike a system off. DEFAULT.</summary>
    public int ScoutRefusedTimes { get; init; } = 1;
    /// <summary>Hand: HQ belief adds up to this much scouting value (at the highest belief). DEFAULT.</summary>
    public int ScoutBeliefValue { get; init; } = 150;
    /// <summary>
    /// Scouts kept on top of ScoutCount as explorers (the lowest fleet ids): each goes to the nearest system the side has never explored, at any
    /// distance (no ScoutHops limit), over a trip that ScoutPathClear allows; with none left they scout as the others. AI trainer 2026-10-17
    /// (QA-2): the value per day of travel always picked a stale system near home, so in seed 3 the Hand never explored six systems in
    /// 3000 days, the Hearth (The Notch) among them, and the game stalled with the Collective holding 9 systems and no forces. DEFAULT 1 at
    /// every level (lead 2026-10-17: an AI that never finds the HQ is a bug, not a difficulty). 0 = none (the AI of before).
    /// </summary>
    public int ExplorerScouts { get; init; } = 1;

    // ---- fog: estimates from the last-seen picture (ai/02 §5 principle 2: age matters). DEFAULT.
    /// <summary>Enemy fleets of a picture older than this are forgotten when choosing targets. DEFAULT.</summary>
    public int FogFleetMemoryDays { get; init; } = 120;
    /// <summary>A fully stale picture (StaleDays old) asks this much more (percent) of the odds and of the regiments. DEFAULT.</summary>
    public int FogStaleMarginPercent { get; init; } = 50;
    /// <summary>
    /// The ground forces (group D) of an enemy-held system last seen more than this many days ago are forgotten: the AI assumes
    /// FogUnknownDefenders (FogUnknownWinDefenders on the winning system) as if never seen. Only espionage, an assault or holding the system
    /// shows group D (m5-fog-and-hq §F1), so an old count is never refreshed by a fleet passing by, and with the staleness margin it only grew.
    /// An assault on a wrong guess shows the true garrison, so a bad guess corrects itself. AI trainer 2026-10-17 (QA-5): in seed 8 Hard the
    /// Hand, holding 375-449 systems, never took Two Crowns and Hal Taru (0 regiments each from day 2400) because it still believed the 6
    /// regiments it saw there around day 1250 (9 with the margin, so 18 regiments asked aboard). 0 = never forget (the AI of before).
    /// </summary>
    public int FogGroundForgetDays { get; init; } = 365;

    /// <summary>
    /// The Classic AI's leader marks (B6c §7): the six story characters (Nobody, Mae Abara, The Chair, Ravilla, Ledger, Midwife) are never fleet or army
    /// commanders, The Chair is never a diplomat, and the Hand keeps The Chair at the Seat of Power while it holds it (The Chair home;
    /// SimpleAiAgents.ChairHome). The leaders' ban from Incite, Rescue, Sabotage and Abduction is already this AI's rule for every major
    /// character (NoKeyKinds). QA-8 (2026-10-18): without it The Chair stood on Charter 1-7% of days, so the Seat of Power was off ~95%
    /// of the game, and he was captured on missions. DEFAULT false (2026-10-18, the Dev lead's audit under Paul's 07:43 rule: Classic AI behaviour
    /// belongs to the Classic AI yardstick, not the default AI; QA-12: on, Medium mirror Hand wins fell from 13/16 to 5/16 and 11 of 16 games
    /// had no winner). No Classic AI level exists yet; until one does, turn it on with `sim tourney --a-params LeaderMarks=true` or in code (QA-15).
    /// </summary>
    public bool LeaderMarks { get; init; }
    /// <summary>Mae Abara's character id, one of the B6c §7 leaders: MJCHARSD 576 (data/design/roster.csv).</summary>
    public int MaeAbaraId { get; init; } = 576;
    /// <summary>
    /// B6c §7 The Chair home: the planner starts only once the side has nobody left to recruit (ctrl+0xa4 == 0), so The Chair recruits and
    /// subdues until then (QA-12: kept home from day one he no longer put down uprisings, and Hand wins fell from 13/16 to 5/16). DEFAULT on
    /// (Classic). Off = home from day one (#68).
    /// </summary>
    public bool ChairHomeAfterRecruiting { get; init; } = true;
    /// <summary>Regiments assumed on the enemy's game-winning system (Charter for the Collective, a known HQ) when its ground was never seen. DEFAULT.</summary>
    public int FogUnknownWinDefenders { get; init; } = 8;
    /// <summary>Bombardments of the game-winning system in 30 days at most (with fog the AI cannot see the shelling work). DEFAULT.</summary>
    public int FogWinBombardmentsPer30Days { get; init; } = 8;
    /// <summary>Regiments killed by own bombardments (the side's own reports) are taken off an unseen garrison guess for this many days. DEFAULT.</summary>
    public int FogKillMemoryDays { get; init; } = 60;
    /// <summary>Systems the picture shows enemy-held are targets up to this many lanes from a held system (others: TargetHops). DEFAULT.</summary>
    public int FogEnemyTargetHops { get; init; } = 4;
    /// <summary>
    /// Finishing the war: when the side holds at least this many times the systems it knows the enemy to hold, an enemy-held target is worth
    /// FinishValuePercent of its value (neutral systems near home otherwise win on value per day of travel, and the beaten side lives on in
    /// its last systems). AI trainer 2026-10-17 (QA-2): in seed 3 the Hand held 355 systems against 20 Collective systems it knew, with 0 or 1
    /// regiment each, and kept taking neutrals for 800 days. 0 = off (the AI of before). DEFAULT 5 at every level since the derived-control
    /// default (AI trainer 2026-10-18, Hard only before): under Derived the side far ahead kept taking empty neutral worlds (need 1 regiment)
    /// over enemy worlds it guessed at 2 defenders (need 4), and the Medium mirror on seeds 1-8 had 4 games with no winner by day 3000; with
    /// it, 1. Hard still beats Medium (64.8% of the systems over 32 games).
    /// </summary>
    public int FinishWhenAheadRatio { get; init; } = 5;
    public int FinishValuePercent { get; init; } = 400;

    // ---- fog: the Hand's belief map of the Hearth (ai/07 §7 "Hand: belief-map search", ai/12 D1 Decided YES; m5-fog-and-hq §N7 clues).
    // Weight per system, from the Hand's picture only. A system the picture shows Collective-held (the HQ stands only on Collective systems,
    // §N7 4) or never explored (outer only) can hold the HQ; signs of a capital (fleets, regiments, facilities seen, Collective sightings) add
    // weight; a fresh group C look that showed no HQ (The Shoal's day-0 copy, captures) wipes it out, and the weight returns as that look ages.
    /// <summary>Weight of a never-explored, non-Heartland system. DEFAULT.</summary>
    public int BeliefUnexplored { get; init; } = 30;
    /// <summary>Weight of a system the picture shows Collective-held. DEFAULT.</summary>
    public int BeliefCollectiveHeld { get; init; } = 100;
    /// <summary>Weight of a system the picture shows neutral or Hand, once that picture is older than BeliefOwnerTrustDays. DEFAULT.</summary>
    public int BeliefStaleOther { get; init; } = 10;
    public int BeliefOwnerTrustDays { get; init; } = 90;
    /// <summary>A group C look without the HQ clears the system; the weight comes back linearly over this many days. DEFAULT.</summary>
    public int BeliefClearedDays { get; init; } = 300;
    /// <summary>Added per Collective capital ship last seen at the system (picture group E, up to FogFleetMemoryDays old). DEFAULT.</summary>
    public int BeliefPerShipSeen { get; init; } = 10;
    /// <summary>Added per facility of the picture (group C). DEFAULT.</summary>
    public int BeliefPerFacilitySeen { get; init; } = 5;
    /// <summary>Added per Collective regiment of the picture (group D). DEFAULT.</summary>
    public int BeliefPerRegimentSeen { get; init; } = 5;
    /// <summary>Added per Collective fleet sighting at the system in the side's log, at most BeliefSightingCap. DEFAULT.</summary>
    public int BeliefPerSighting { get; init; } = 5;
    public int BeliefSightingCap { get; init; } = 50;
    /// <summary>
    /// Collective support seen above BeliefSupportFloor adds (support - floor)^2 / BeliefSupportDivisor (setup puts the HQ at support 100,
    /// setup-victory/09 §2, and the Collective keeps its capital loyal; the picture's group B shows the value). DEFAULT.
    /// </summary>
    public int BeliefSupportFloor { get; init; } = 50;
    public int BeliefSupportDivisor { get; init; } = 25;
    /// <summary>Added per other system of the same sector the picture shows Collective-held (the HQ sits in the Collective's heartland). DEFAULT.</summary>
    public int BeliefPerSectorAlly { get; init; } = 5;
    /// <summary>Weight multiplier for systems of a sector named by an HQ sector clue (only when the clue rule is on). DEFAULT.</summary>
    public int BeliefSectorClueFactor { get; init; } = 4;
    /// <summary>Target value added to a Collective system at the highest belief (strike piles of WinStrikeStrength go at any distance). DEFAULT.</summary>
    public int SearchValue { get; init; } = 300;

    // ---- fog: the Collective hides its HQ by risk (ai/07 §7 "Collective: hide, bait and run"; ai/12 D1 Decided YES).
    // Risk of a system = Hand fleet sightings in the side's log of the last ObservedWindowDays, weighted by lanes from it, plus Hand
    // systems next to it. The HQ moves (MoveHq) when its risk reaches HqMoveRisk and its last move is HqMoveCooldownDays old, to the held,
    // non-dead-end system with the least risk and the most room from the Hand.
    /// <summary>Risk per Hand fleet sighting at the system itself, one lane away, two lanes away. DEFAULT.</summary>
    public int HqRiskHere { get; init; } = 100;
    public int HqRiskNear { get; init; } = 40;
    public int HqRiskFar { get; init; } = 15;
    /// <summary>Risk per neighbouring system the picture shows Hand. DEFAULT.</summary>
    public int HqRiskEnemyNeighbour { get; init; } = 25;
    /// <summary>The HQ moves at this risk. DEFAULT.</summary>
    public int HqMoveRisk { get; init; } = 100;
    /// <summary>Days between HQ moves at least (each arrival costs 10 support in the sector, m5-fog-and-hq §F6). DEFAULT.</summary>
    public int HqMoveCooldownDays { get; init; } = 90;
    /// <summary>A destination needs at least this many lanes (no dead ends: a one-fleet blockade traps the HQ, ai/07 §7). DEFAULT.</summary>
    public int HqMinLanes { get; init; } = 2;
    /// <summary>
    /// SafeHearth (AI trainer 2026-10-26): the Collective stops killing its own Hearth. Traced on main f00fbb8, 12 Medium mirrors: the Hand
    /// never learned the HQ in any of them, yet every Hearth fell, 9 of 12 within days of a move: the arrival costs 10 support
    /// (m5-fog-and-hq §F6), and the AI moved it to a world with 0 or 1 regiment, which then turned (m2-control-and-capture: JoinSupport 60)
    /// or lost its last regiment to an uprising. With it on, a destination needs HearthGarrisonMargin regiments above what the world will need
    /// after the drop (and at least HearthMinRegiments), and each other own world of the sector that the drop would leave short costs
    /// HearthSectorLossScore; a Hand fleet of scouts only (they cannot reveal the HQ: §F2, PresenceRevealsHq off) weighs HearthScoutRiskPercent of
    /// a fleet's risk, and a Hand agent seen (AgentDetected) weighs HearthAgentRiskPercent. Off = the AI of before. DEFAULT off (every level turns it on).
    /// </summary>
    public bool SafeHearth { get; init; }
    public int HearthGarrisonMargin { get; init; } = 2;
    public int HearthMinRegiments { get; init; } = 3;
    public int HearthSectorLossScore { get; init; } = 2000;
    public int HearthScoutRiskPercent { get; init; } = 0;
    public int HearthAgentRiskPercent { get; init; } = 200;
    /// <summary>SafeHearth: Diplomacy on the Hearth's own world while its Collective support is below this, worth HearthDiplomacyValue. DEFAULT.</summary>
    public int HearthDiplomacyBelow { get; init; } = 85;
    public int HearthDiplomacyValue { get; init; } = 1500;
    /// <summary>SafeHearth: the Hearth's own world counts as about to turn (it moves as if at risk) while its Collective support is under
    /// JoinSupport (m2-control-and-capture) + HearthShortSupportMargin and its regiments are under its required garrison (m2-uprisings-and-garrison)
    /// + HearthShortRegimentMargin. DEFAULT.</summary>
    public int HearthShortSupportMargin { get; init; } = 10;
    public int HearthShortRegimentMargin { get; init; } = 1;

    // ---- characters and missions (m6 AI; ai/05 §4-5 and §7b, ai/12 P8 and P9). All AI tuning, DEFAULT. The rules they act through are
    // m5-characters-and-talent (posts, MoveCharacter) and m5-missions (StartMission, CancelMission); the odds are the core's own tables
    // (MissionModule.Lookup, FoilChance, DetectionX). With UseFog the AI reads only its side's knowledge for every target and defender count.
    /// <summary>
    /// Use characters (fleet and system posts) and missions. DEFAULT true. False = the AI of before characters and missions, byte for byte
    /// (no character or mission order, nothing else changes).
    /// </summary>
    public bool UseCharactersAndMissions { get; init; } = true;
    /// <summary>Days between character and mission reviews (offset by the side number like the other reviews). DEFAULT.</summary>
    public int AgentsEvery { get; init; } = 2;
    /// <summary>Lowest leadership for a fleet or system post (ai/05 §5: Classic's commander slots ask 50). DEFAULT.</summary>
    public int OfficerMinLeadership { get; init; } = 50;
    /// <summary>A fleet gets officers when its capital ships are at least this strong (percent of REF, as LaunchStrength). DEFAULT.</summary>
    public int OfficerFleetStrength { get; init; } = 20;
    /// <summary>At most this many fleets (the strongest) get officers; the rest of the leaders go on missions. DEFAULT.</summary>
    public int OfficerFleets { get; init; } = 3;
    /// <summary>Hand with fog: characters kept for the HQ hunt (best espionage first) while the HQ is unknown or due a re-check. DEFAULT.</summary>
    public int HqSpies { get; init; } = 4;
    /// <summary>Lowest espionage of an HQ spy (ai/05 §4: Classic's floor for espionage kinds is 51). DEFAULT.</summary>
    public int SpyMinEspionage { get; init; } = 51;
    /// <summary>HQ search targets: this many systems of the highest search score (belief weighted by room and lanes, see SpyRoomPercent). DEFAULT.</summary>
    public int HqSearchTargets { get; init; } = 5;
    /// <summary>
    /// The Collective hides its HQ far from the Hand and never in a dead end (ai/07 §7; the Collective AI's own HqMinLanes): a search target's
    /// belief is raised SpyRoomPercent x r x r percent, r = lanes from the nearest Hand system (at most SpyRoomCap), and cut to
    /// SpyDeadEndPercent with fewer than HqMinLanes lanes; a system where an own look was foiled within SpyFoilMemoryDays is skipped. DEFAULT.
    /// </summary>
    public int SpyRoomPercent { get; init; } = 25;
    public int SpyRoomCap { get; init; } = 8;
    public int SpyDeadEndPercent { get; init; } = 50;
    public int SpyFoilMemoryDays { get; init; } = 120;
    /// <summary>
    /// A known HQ whose look was foiled is looked at again only after this many days (its garrison must be seen before an assault, and a
    /// foiled team suffers nothing, m5-missions OnTeamExposed none; but each detected spy warns the Collective). 0 = at once. DEFAULT.
    /// </summary>
    public int HqRecheckFoilDays { get; init; } = 30;
    /// <summary>
    /// Hand with fog: probe speculators (special forces whose mission bit allows Reconnaissance, m5-missions §Special forces) kept for the HQ hunt
    /// while the HQ is unknown. Each free one goes alone on a Reconnaissance of the best HQ search target not already looked at (the deeper
    /// list of SpeculatorSearchTargets), so the characters keep the best targets and the speculators sweep the rest. A look that succeeds clears the
    /// system on the belief map; a cheap speculator is what a player sends (cost 1, upkeep 1). 0 = none (DEFAULT, the Medium AI).
    /// </summary>
    public int HuntSpeculators { get; init; }
    public string HuntSpeculatorClass { get; init; } = "Speculators";
    public int SpeculatorSearchTargets { get; init; } = 24;
    /// <summary>For the spies a candidate whose owner the side has never seen weighs at least this (the belief map gives it BeliefUnexplored). DEFAULT.</summary>
    public int SpyUnexploredBelief { get; init; } = 120;
    /// <summary>Spies farther than SpyBaseSlackTicks from the held system nearest the SpyBaseTargets best search targets move there first. DEFAULT.</summary>
    public int SpyBaseTargets { get; init; } = 3;
    public int SpyBaseSlackTicks { get; init; } = 15;
    /// <summary>A known HQ is looked at again when the Hand's picture of it is this many days old (it may have moved: m5-fog-and-hq §N5). DEFAULT.</summary>
    public int HqRecheckDays { get; init; } = 60;
    /// <summary>Mission values (the planner's units: value x chance / (travel days + MissionTravelBias)). DEFAULT.</summary>
    public int HqSearchValue { get; init; } = 1000;
    public int HqRecheckValue { get; init; } = 1000;
    /// <summary>Espionage counts this percent of Reconnaissance for the same chance (it also shows the ground forces and extra systems). DEFAULT.</summary>
    public int EspionageOverReconPercent { get; init; } = 125;
    /// <summary>
    /// Recruitment (B6c §7 list item 1): at most this many running while the side has anyone left to recruit (Classic: 2), each by a character of
    /// leadership at least RecruitMinLeadership (Classic: 80; leaders allowed, so The Chair, Ravilla and Mae Abara recruit), worth RecruitValue
    /// (DEFAULT: above every other job, as the Classic list checks it first). 0 = no Recruitment (the AI before QA-12).
    /// </summary>
    public int MaxRecruiters { get; init; } = 2;
    public int RecruitMinLeadership { get; init; } = 80;
    public int RecruitValue { get; init; } = 1000;
    public int SubdueValue { get; init; } = 900;
    public int RescueValue { get; init; } = 800;
    public int AbductionValue { get; init; } = 500;
    /// <summary>Diplomacy on an own system: DiplomacyValue x (DiplomacyStopSupport - support) / DiplomacyStopSupport; neutral: NeutralDiplomacyPercent of that. DEFAULT.</summary>
    public int DiplomacyValue { get; init; } = 400;
    public int NeutralDiplomacyPercent { get; init; } = 60;
    public int InciteValue { get; init; } = 300;
    /// <summary>
    /// InciteMinSupport (AI trainer 2026-11-30, Rooster's idea): the Collective sends no Incite Uprising to a world where its own support, as last
    /// seen, is below this (m2-uprisings-and-garrison: an uprising starts and a world turns where the holder's support is low). Hard mirror, 16 games:
    /// 888 of 1013 Incites went where the Collective's support was 40 or less. Medium and Hard set 41 (AiLevels, 288-seed numbers there). 0 = off (DEFAULT).
    /// </summary>
    public int InciteMinSupport { get; init; }
    /// <summary>Sabotage: per facility the picture shows at the target. DEFAULT.</summary>
    public int SabotageValuePerFacility { get; init; } = 60;
    public int ResearchValue { get; init; } = 250;
    public int MissionTravelBias { get; init; } = 10;
    /// <summary>A mission is started only when its estimated chance (not detected x success, percent) is at least this. DEFAULT.</summary>
    public int MissionMinOddsPercent { get; init; } = 15;
    /// <summary>Repeating missions (Diplomacy, Incite, Subdue, Research) ask at least this per iteration. DEFAULT.</summary>
    public int RepeatMinOddsPercent { get; init; } = 10;
    /// <summary>Own systems below this own support get Diplomacy; a Diplomacy mission is cancelled once its target reaches DiplomacyStopSupport. DEFAULT.</summary>
    public int DiplomacyOwnBelow { get; init; } = 60;
    public int DiplomacyStopSupport { get; init; } = 75;
    /// <summary>Neutral systems at most this many lanes from a held system get Diplomacy (the border). DEFAULT.</summary>
    public int DiplomacyHops { get; init; } = 1;
    /// <summary>Most diplomats out at once. DEFAULT.</summary>
    public int MaxDiplomats { get; init; } = 3;
    /// <summary>
    /// The Collective holding Charter keeps up to this many diplomats out (MaxDiplomats otherwise). AI trainer 2026-10-27 (slow wars): after
    /// Charter falls, each world the Collective takes needs a garrison of about four (its people back the Hand), so its regiments all stand in
    /// garrisons; Medium mirror seed 16 held 85 worlds against 150 for years. 0 = MaxDiplomats always (DEFAULT; Medium and Hard: 8).
    /// </summary>
    public int AfterCharterDiplomats { get; init; }
    /// <summary>Lowest skill sent per kind (ai/05 §4: Classic's floors are diplomacy 69, incite/subdue 49, combat kinds 51, research 10). DEFAULT.</summary>
    public int DiplomacyMinSkill { get; init; } = 60;
    public int LeadershipMinSkill { get; init; } = 49;
    public int CombatMinSkill { get; init; } = 51;
    public int ResearchMinSkill { get; init; } = 30;
    /// <summary>Collective: most Incite and Sabotage missions out at once (only on enemy systems where no defender is believed). DEFAULT.</summary>
    public int MaxSubversion { get; init; } = 2;
    /// <summary>
    /// Guerrilla fleets (AI trainer 2026-10-26, Paul's brief: elusive, hit and run, avoid even fights). Collective only; the Hand AI ignores it. On:
    /// the fleets attack only at GuerrillaAttackOddsPercent (not AttackOddsPercent), leave a fight below GuerrillaRetreatOddsPercent (not
    /// RetreatOddsPercent), and raid: a strike pile that can bombard but cannot take a Hand world shells its civilian targets (m3-bombardment
    /// §3 Civilian: mines, refineries, yards) where no Hand fleet is seen, RaidStrikes times in 30 days, then moves on; a raid is worth
    /// RaidValuePerFacility per facility seen. The Hand's upkeep room is 50 x min(mines, refineries) (m2-maintenance), so lost mines and
    /// refineries make it scrap ships. DEFAULT off (Medium and Hard turn it on).
    /// </summary>
    public bool Guerrilla { get; init; }

    /// <summary>
    /// With fewer construction yards than this (finished and queued), the side founds one on its safest world (m2-construction §Founding a
    /// construction yard), one at a time. DEFAULT 0 (off). AI trainer 2026-11-20 (Paul: a losing side "needs to adapt, regroup, conquer unexplored
    /// system, reproduce a military and fight until it's dying breath"; smarter only, no bonus): the stalled games ended with a Collective that had
    /// lost every construction yard (seed 1 MedA: its base and the 3 yards stacked on Unbought, gone by day 600), so it never built a mine, a
    /// refinery or a yard again, and its upkeep room shrank with every world it lost while 6000 refined sat unspent. Both sides read it.
    /// </summary>
    public int FoundYardsBelow { get; init; }
    public int GuerrillaAttackOddsPercent { get; init; } = 200;
    public int GuerrillaRetreatOddsPercent { get; init; } = 120;
    public int RaidStrikes { get; init; } = 2;
    public int RaidValuePerFacility { get; init; } = 40;
    /// <summary>
    /// Harvester yard hunt (AI trainer 2026-10-27; Paul 2026-10-27: when the Collective's spies spot a harvester being built it goes after
    /// that shipyard world with raiders and saboteurs, "Obviously"). Collective only; the Hand AI ignores it. A Hand world where the side sees a
    /// harvester under construction (m5-fog-and-hq §N6b HarvesterQueued, from a picture at most HarvesterBuildSeenDays old; no fog: the truth)
    /// gets up to HarvesterYardSaboteurs Spike the Harvester missions worth HarvesterYardValue each (m5-harvester §5 SpikeInYard, Paul
    /// 2026-10-27: a success destroys the unfinished harvester; at any distance, defenders or not) and is a raid target worth HarvesterYardValue more
    /// for the strike piles, at any distance. With Cells, Espionage looks (worth WatchValue, up to WatchLooks more) go to Hand worlds at any
    /// distance with at least HarvesterWatchShipyards shipyards seen and a facility picture older than WatchStaleDays, most shipyards first:
    /// a harvester is built where shipyards are stacked (ceil(584 / yards) x 4 days, m2-construction §Build time); a build already seen is looked
    /// at again first once its sighting is older than WatchStaleDays (QA-60), so the hunt keeps up while it runs. DEFAULT 0 = off.
    /// </summary>
    public int HarvesterYardValue { get; init; }
    /// <summary>How old a HarvesterQueued sighting may be for the harvester yard hunt, days (a build takes hundreds). DEFAULT 400.</summary>
    public int HarvesterBuildSeenDays { get; init; } = 400;
    /// <summary>Most Spike the Harvester missions out at once at one harvester yard (HarvesterYardValue). DEFAULT 3.</summary>
    public int HarvesterYardSaboteurs { get; init; } = 3;
    /// <summary>Shipyards seen that make a Hand world worth a look for a harvester build (HarvesterYardValue). DEFAULT 3.</summary>
    public int HarvesterWatchShipyards { get; init; } = 3;
    /// <summary>
    /// The odds floor for the harvester yard hunt's Spike missions and its re-looks at a build already seen, in place of MissionMinOddsPercent
    /// (QA-60, 2026-10-28: the Hand builds where its yards and defenders are stacked, and at 15% guarded yards drew no Spike and no re-look).
    /// 96 seeds against a Hand that builds harvesters: 27 spiked in the yard vs 18 at 15%, wins unchanged (17 / 55 / 24); Medium mirror
    /// 27 / 42 / 27 vs 27 / 43 / 26. At Charter with 16-19 defenders the not-detected chance is under 1% (m5-missions), so even 1 sends no
    /// Spike there: the any-distance raid is the hunt's tool at a fortress yard. DEFAULT 1 (applies only with HarvesterYardValue on).
    /// </summary>
    public int HarvesterYardMinOddsPercent { get; init; } = 1;
    /// <summary>
    /// Cells, the Collective's agent cells behind the lines (named Underground until 2026-11-25: Paul keeps "The Underground" for a future third faction; AI trainer 2026-10-26; Paul 2026-10-26: the Collective plays guerrilla, "always spying and sabotaging, a real pain"). Collective
    /// only; the Hand AI ignores it. On: (1) Incite and Sabotage go to enemy worlds up to CellsHops lanes out even where defenders are believed,
    /// the planner's expected value (detection and success from the core's own tables, m5-missions §3) deciding, with up to CellsSubversion
    /// out at once; (2) Spike the Harvester (m5-missions §6, m5-harvester §5) wherever the side's picture shows the harvester, worth SpikeValue;
    /// (3) WatchLooks Espionage missions keep the pictures of enemy worlds within reach fresh (ground older than WatchStaleDays, most facilities
    /// first), worth WatchValue; (4) special forces as mission agents (SpecialForceAgents, Collective only), CellsForcesWanted of
    /// CellsForces. Uses only missions the rules already have. DEFAULT off (Medium and Hard turn it on).
    /// </summary>
    public bool Cells { get; init; }
    /// <summary>
    /// Reach of the Cells in Nearby steps from a held world. 4 until the sector spread (#290, 2026-11-12): spreading the outer sectors,
    /// where the Collective starts, cut the Hand worlds within 4 steps of the Collective's start (seeds 1-8) from 600 (394 links) and 584 (280
    /// links) to 436; within 5 steps there are 590. DEFAULT 5 (with GuerrillaHops; numbers there).
    /// </summary>
    public int CellsHops { get; init; } = 5;
    /// <summary>
    /// Guerrilla reach (AI trainer 2026-11-12, sector spread #290): with Guerrilla on, the Collective's fleets take enemy worlds the picture shows
    /// up to this many Nearby steps out as targets (raids and landings), where FogEnemyTargetHops (both sides, 4) would stop them. Medium Hand
    /// against Medium Collective, seeds 1-192, day 3000, Hand / Collective / no winner: 394 links (main 4359b9b) 51 / 92 / 49; spread map
    /// (main e2f19d9) 58 / 89 / 45; CellsHops 5 alone 59 / 88 / 45; with GuerrillaHops 5 too 40 / 104 / 48 (by day 1000: Sabotage
    /// 3412 / 3177 / 4196 / 4081, raids 5112 / 5682 / 5490 / 6369). DEFAULT 5 (applies only with Guerrilla on: Medium and Hard).
    /// </summary>
    public int GuerrillaHops { get; init; } = 5;
    public int CellsSubversion { get; init; } = 6;
    public int SpikeValue { get; init; } = 3000;
    public int SpikeSeenDays { get; init; } = 10;
    public int WatchLooks { get; init; } = 2;
    public int WatchValue { get; init; } = 250;
    public int WatchStaleDays { get; init; } = 60;
    public int CellsForcesWanted { get; init; } = 12;
    public IReadOnlyList<string> CellsForces { get; init; } = new[] { "Wreckers", "Strikers", "Listeners" };
    /// <summary>
    /// Special forces as mission agents (QA-6; B6c §7: the Classic AI's Sabotage, Recon, espionage-team and Abduction/Assassination filters admit
    /// special forces, inferred from the mask; B6b §9: it keeps at least 8 of them). On: the AI keeps SpecialForcesWanted special forces of its
    /// AgentForceClasses and sends each free one alone on any planned mission whose record's mask holds its class bit (m5-missions §Special
    /// forces), scored like a character with its class columns as skills. A character goes first on a tie. Off = the AI of before. DEFAULT off
    /// (2026-10-18, the Dev lead's call): on, both arms of the stall test land more and its 1.5x floor fails (85 against 58).
    /// </summary>
    public bool SpecialForceAgents { get; init; }
    /// <summary>Special forces of the agent classes kept, built or queued (B6b §9: "at least 8"). DEFAULT 8.</summary>
    public int SpecialForcesWanted { get; init; } = 8;
    /// <summary>
    /// The agent classes built, fewest first (list order on a tie): one per kind of job the AI plans (m5-missions §Special forces masks).
    /// Collective: Wreckers (Sabotage, Rescue, Abduction), Strikers (Incite, Subdue). Hand: Auditors (Espionage on the HQ hunt), Notaries
    /// (Rescue, Abduction), Closers (Subdue). The Listeners are left out: the Collective plans no Espionage. DEFAULT.
    /// </summary>
    public IReadOnlyList<string> AgentForceClasses(Side side) => side == Side.Hand ? HandAgentForces : Cells ? CellsForces : CollectiveAgentForces;
    public IReadOnlyList<string> CollectiveAgentForces { get; init; } = new[] { "Wreckers", "Strikers" };
    public IReadOnlyList<string> HandAgentForces { get; init; } = new[] { "Auditors", "Notaries", "Closers" };
    /// <summary>A picture's owner is trusted for a mission target (Diplomacy on neutral, Incite) when at most this old. DEFAULT.</summary>
    public int MissionOwnerTrustDays { get; init; } = 60;
    /// <summary>
    /// An enemy character is an Abduction target only when the side's own feed placed it at a system it sees, or its picture's group D showed it,
    /// within this many days. DEFAULT 2 (AI trainer 2026-11-28, QA-135; was 5): leaders move, and since the AI's teams fly to the sighting (#431)
    /// an older one mostly lands on an empty world. Medium mirrors, 96 games: TargetInvalid Abductions 2353 -> 1909, successes 317 -> 343,
    /// Hand/Collective/open 9/69/18 -> 9/72/15; Hard mirrors, 32 games: TargetInvalid 653 -> 620, successes 85 -> 78, 3/20/9 both.
    /// </summary>
    public int AbductionInfoDays { get; init; } = 2;
    /// <summary>
    /// The side's own inbound sightings (m5-fog-and-hq §N6d: a leader its spies saw on his way to a system) are Abduction candidates at his
    /// destination, counted from his reach day; a team that lands first lies in wait (m5-missions §Targets). Reads only the side's
    /// KnowledgeView. DEFAULT on (AI trainer A/B 2026-11-28, main 7ef7963, Medium vs Medium Collective, 96 fresh games each (MedE 501-564,
    /// MedA 501-532), off -> on, Hand / Collective / open and Abduction successes / started: plain Hand 6/74/16 -> 6/74/16, Hand 34/840 ->
    /// 44/958, Collective 201/1698 -> 240/1876; Grinder Hand 13/67/16 -> 10/67/19, Hand 55/1137 -> 81/1214, Collective 200/1537 -> 206/1665).
    /// More kidnappings land, wins do not move. False = the AI ignores inbound sightings.
    /// </summary>
    public bool UseInboundSightings { get; init; } = true;
    /// <summary>The Collective's own <see cref="AbductionInfoDays"/> when above 0 (the Hand keeps AbductionInfoDays). 0 = the same as the Hand. DEFAULT 0; Hard sets 5 (AiLevels).</summary>
    public int CollectiveAbductionInfoDays { get; init; }
    /// <summary>
    /// The planner reads a key target's Abduction chance as the core rolls it, min(table, cap_percent) (m5-missions §6a.3; the caps are the
    /// key-target file: The Chair 2, Ravilla 4, Nobody 4, Mae Abara 2), so it values those jobs honestly and the odds floor (MissionMinOddsPercent)
    /// applies. false = the AI before (the table alone: 95% believed where 2% is real). DEFAULT true (Dev lead, 2026-10-19).
    /// </summary>
    public bool AbductionKeyCap { get; init; } = true;
    /// <summary>
    /// The side's standard victory keys (the characters it must capture to win) are exempt from MissionMinOddsPercent: with honest capped odds
    /// (AbductionKeyCap) the floor turned them into "never try", while repeated 2-4% tries were the only route to the capture term (Dev lead
    /// 2026-10-19, #93). They compete on value x honest chance like any job. false = the floor applies. DEFAULT true.
    /// </summary>
    public bool VictoryKeysSkipOddsFloor { get; init; } = true;
    /// <summary>
    /// Value of an Abduction of one of the side's victory keys once it is ahead (FinishWhenAheadRatio, or for the Collective Charter held or
    /// destroyed), so a key outranks routine jobs then; before that, the ordinary major value (AbductionValue x 2). 0 = always the ordinary
    /// value. DEFAULT (AI tuning, no rule).
    /// </summary>
    public int VictoryKeyValue { get; init; } = 20000;
    /// <summary>
    /// Key hunt (QA round 29, 2026-10-18), the Collective only: with fog, while it is ahead (FinishWhenAheadRatio, or holding or having destroyed
    /// Charter, its place term) and still needs The Chair or Ravilla captured to win (its standard victory keys), it sends spies (Espionage)
    /// to look for them: first where its pictures last showed one (within KeyInfoDays), then across the systems its picture shows Hand-held,
    /// nearest first, skipping one whose ground it saw within KeyLookDays or where a look was foiled within SpyFoilMemoryDays. A look that
    /// finds a key makes him an Abduction target as before. The spies only look: the AI never reads where a key truly is. Without it the
    /// Collective AI saw The Chair and Ravilla on almost no day of 3000 (QA seeds 9 and 13 Medium mirror, 2 and 5 Medium Hand vs Hard Collective:
    /// Charter held from day 1250-2250, no key seen after, no capture). With it the keys are found and abducted at, but not captured: the
    /// key-target caps (2% The Chair, 4% Ravilla; m5-missions §6a) and the fleet gate (Ravilla riding a fleet) hold. On the Hand side it cost the
    /// Medium mirror its floor (seeds 1-8: 4 games without a winner instead of 1), so the Hand is left out. New AI rule (no sheet).
    /// false = the AI before. DEFAULT true.
    /// </summary>
    public bool KeyHunt { get; init; } = true;
    /// <summary>Key hunt: most Espionage missions the side runs at once while hunting (all its Espionage missions count). DEFAULT.</summary>
    public int KeyHuntLooks { get; init; } = 4;
    /// <summary>Key hunt: a system whose ground (group D, which shows the characters there) the side saw within this many days is not looked at again. DEFAULT.</summary>
    public int KeyLookDays { get; init; } = 90;
    /// <summary>Key hunt: a key's last picture sighting guides the first look when at most this many days old. DEFAULT.</summary>
    public int KeyInfoDays { get; init; } = 120;
    /// <summary>Key hunt: value of one look (doubled where a key was last seen). DEFAULT.</summary>
    public int KeyHuntValue { get; init; } = 900;
    /// <summary>
    /// Hand key hunt (AI trainer 2026-12-22, for the Dev lead: on the five-harvested-worlds map the Hand destroyed the Hearth and then never
    /// ended the war, SimpleAiTaskForceTests seeds 8, 9, 11, 12). With fog, once the Hearth is destroyed (both sides learn it from HqDestroyed,
    /// m5-fog-and-hq §F7), the Hand hunts the Collective's standard victory keys as the Collective hunts its own (KeyHunt): spies look for them,
    /// a key it has seen is an Abduction target worth VictoryKeyValue, and its piles strike the Collective-held world where its picture last saw
    /// a key free (within KeyInfoDays) as the game-winning system (WinTarget: any distance, troops fetched first, WinTargetValue), the strike
    /// group staying one pile when no task force alone beats the fleets believed there. It also carries HandEndgameRegiments to every landing,
    /// so a pro-Collective world it takes is not lost again to the next uprising. Reads the side's picture only. Hand only. New AI rule (no
    /// sheet). false = the AI before. DEFAULT true.
    /// </summary>
    public bool HandKeyHunt { get; init; } = true;
    /// <summary>
    /// Hand key hunt: once the Hearth is destroyed, a Hand strike pile short of this many regiments (as far as its troop room goes) goes back to
    /// the rally to load the spare regiments there before it picks a target, and lands them all. Only at the rally: the spares on other worlds
    /// are the ferries' sources, and fetching them anywhere left the Hand's ferries empty (SimpleAiHandFerryTests seed 4, no load by day 1200).
    /// Without the extra regiments: one or two regiments on a world of high Collective support fell to its first
    /// uprising incidents and the world went back to the Collective, again and again (seed 8: Holdfast changed hands ten times in 550 days).
    /// 0 = off. DEFAULT.
    /// </summary>
    public int HandEndgameRegiments { get; init; } = 4;
    /// <summary>
    /// Hand key hunt: once the Hearth is destroyed, the Hand keeps two endgame loads of spare regiments (twice HandEndgameRegiments, or twice
    /// HandHoldMax with HandHoldLanding) standing or in training at its rally (invasion regiments, trained at the yard nearest it, within its
    /// upkeep budget), so its strike piles load their endgame regiments there instead of taking the spares the ferries need. Without it,
    /// HandHoldLanding alone won the task-force test below on 9 of 12 seeds on the five-harvested-worlds map (11 with it). false = the AI
    /// before. DEFAULT true.
    /// </summary>
    public bool HandEndgameTraining { get; init; } = true;
    /// <summary>
    /// Hand key hunt: once the Hearth is destroyed, a Hand pile strikes a Collective-held world only with the regiments that end the uprising its
    /// capture starts: the required garrison N of the Hand at the support its picture last saw there, doubled for the uprising
    /// (m2-uprisings-and-garrison §Required garrison N), at most HandHoldMax; and its endgame load (HandEndgameRegiments) grows to HandHoldMax.
    /// Without it 1-3 regiments landed on a world of 70-90% Collective support died to the uprising's incidents and the world went back to the
    /// Collective (#677 map, TaskForces seeds 6-8). It leans on HandEndgameTraining: a landing waits for the hold garrison only while the
    /// rally has a spare regiment to load, so with no spares there (training off, or the spares all taken) piles land 1-3 regiments again
    /// (HandHoldLanding alone won the task-force test on 9 of 12 seeds on that map). false = the AI before. DEFAULT true.
    /// </summary>
    public bool HandHoldLanding { get; init; } = true;
    /// <summary>Hand key hunt: most regiments HandHoldLanding asks for one landing (and the endgame load it sets). DEFAULT.</summary>
    public int HandHoldMax { get; init; } = 8;
    /// <summary>
    /// Blind hunt (QA-19, 2026-10-19), both sides: with fog, when the side's picture shows no system held by the other side while the game goes
    /// on, the side hunts for what it has lost sight of. Its scouts rank the systems by how long ago it last looked (no StaleDays ceiling: a look
    /// 1200 days old outranks one 200 days old), nearest first among equals; its piles take any system it has not looked at for BlindStaleDays
    /// (within ScoutHops) as a target worth up to BlindValue more, by the age of that look; and its spies (Espionage, up to BlindLooks at once) go
    /// to the oldest looks first. It reads only the side's own picture: a fleet or spy that arrives sees what is there, and the usual rules then
    /// take it. Without it the AI ran out of targets with the other side still in play (QA round 31, seed 15 Medium mirror: the last Collective
    /// system, empty and one lane from Hand space, last seen on day 1790; the Hand sat for 500+ days with no winner). New AI rule (no
    /// sheet). false = the AI before. DEFAULT true.
    /// </summary>
    public bool BlindHunt { get; init; } = true;
    /// <summary>Blind hunt: a system the side last looked at more than this many days ago is a pile target (and a spy target). DEFAULT.</summary>
    public int BlindStaleDays { get; init; } = 180;
    /// <summary>Blind hunt: a look this many days old or older earns the whole BlindValue; younger ones a share by age. DEFAULT.</summary>
    public int BlindAgeDays { get; init; } = 720;
    /// <summary>Blind hunt: most value a stale system adds as a pile target (KnownEnemyHq adds 200, the win target 400). DEFAULT.</summary>
    public int BlindValue { get; init; } = 400;
    /// <summary>Blind hunt: most Espionage missions the side runs at once while blind (all its Espionage missions count). DEFAULT.</summary>
    public int BlindLooks { get; init; } = 3;
    /// <summary>Blind hunt: value of one spy look. DEFAULT.</summary>
    public int BlindLookValue { get; init; } = 900;
    /// <summary>
    /// Task forces (QA-2, 2026-10-19), both sides: the strike fleets idle on one held system used to merge into one pile that takes one target at
    /// a time, so a side far ahead won slowly or not at all (QA seeds: a Hand of 70 ships against 3 took 12-22 systems per 250 days, empty
    /// ones mostly, and day 3000 came first). With it the fleets there form up to TaskForceMax piles, each at least TaskForceStrength (see
    /// below), and a fleet that alone is at least twice that splits off ships worth TaskForceStrength (one split a review). Piles of one group
    /// pick different targets (the system that wins the game excepted). A side that is not much stronger than the enemy's strongest fleet it
    /// knows of keeps one pile, as before. New AI rule (no sheet). false = the AI before. DEFAULT true.
    /// </summary>
    public bool TaskForces { get; init; } = true;
    /// <summary>Task forces: most piles formed on one system in a review. DEFAULT.</summary>
    public int TaskForceMax { get; init; } = 4;
    /// <summary>
    /// Task forces: a task force is at least this percent of the strongest enemy fleet the side knows of (its picture, older sightings fading by
    /// TaskForceFadePercent; all enemy fleets without fog), and at least LaunchStrength. DEFAULT.
    /// </summary>
    public int TaskForceMarginPercent { get; init; } = 150;
    /// <summary>
    /// Task forces (QA-20): with fog, an enemy fleet the side last saw more than FogFleetMemoryDays ago still counts for the task-force size,
    /// fading by this percent of its strength per 100 days beyond that (0 = never fades). DEFAULT 25: a sighting counts whole for 120 days and
    /// is gone after 520. Measured (seeds 1-16, Medium mirror and Medium against Hard both ways): no-winner games 10 of 48 at 25, 12 at 5 and
    /// 10 with sightings forgotten after 120 days (the #95 rule); Medium mirror seed 12 ends at 25 and 5, not when forgotten.
    /// </summary>
    public int TaskForceFadePercent { get; init; } = 25;
    /// <summary>
    /// Key characters (the majors: Nobody, Ledger, Midwife, Mae Abara, Ravilla, The Chair) count this percent of their mission value (others are
    /// preferred) and never go on Rescue, Abduction, Sabotage or Incite (ai/05 §4: the original keeps its leaders off those). With
    /// m5-characters-and-talent MajorsCanDie on (DEFAULT off) they also stay off every mission where any defender is believed. DEFAULT.
    /// </summary>
    public int KeyCharacterValuePercent { get; init; } = 50;
    /// <summary>
    /// Burn the Books (m5-missions §6b AI): the Collective sends one free character on it when Charter is Hand-held (as the side sees it), the
    /// books still stand, no Burn the Books mission of its own is out, and the character's chance min(SBTGMSTB(input), BooksCapPercent) is above
    /// 0 with the defence facilities and shields it sees at Charter. Majors never go (KeyCharacterValuePercent: leaders stay off guarded raids).
    /// DEFAULT true (AI trainer 2026-11-05, ai tuning, on the m5-missions §6b rule of #254: no guards, 1% cap, Talent needed): 96 Medium
    /// mirrors, 3,000 days, main fa2ce12: on, 456 tries, 4 burned, 0 agents lost, wins Hand 28 / Collective 41 / open 27, the same totals as
    /// off. Under the old rule (main 3885f31: guards, 3% cap) it was 414 tries, 0 burned, 32 agents captured, so it was off from #253 to here.
    /// </summary>
    public bool BurnTheBooks { get; init; } = true;
    /// <summary>
    /// Days the Collective waits after its own Burn the Books fails or is foiled before it tries again (without it, seed 1 sent 54 attempts in
    /// 700 days, all foiled, and an escaped character went again two days later). DEFAULT 180 (Dev lead 2026-11-04); the AI trainer owns the tuning.
    /// </summary>
    public int BooksRetryDays { get; init; } = 180;
    /// <summary>
    /// Burn the Books (m5-missions §6b AI): the Collective picks its agent by skill alone, blind to the hidden Talent requirement, as a player
    /// would. DEFAULT true (Decided by Paul 2026-11-06, card "AI gambles blind"; QA-95: agents with discovered Talent were sensed by The Chair
    /// at Charter on all 223 tries, so the aware-only pick never burned). Off: only characters with discovered Talent are sent (QA-93).
    /// </summary>
    public bool BooksBlindPick { get; init; } = true;
    /// <summary>
    /// Burn the Books with Talent at the right moment (AI trainer 2026-11-07; Paul 2026-11-07 "Yep" to the Collective sending Talented agents
    /// on Burn the Books at the right moment): while the Collective believes no known Hand Talent senser stands at Charter (a public talented
    /// character, or one its own characters discovered: m5-missions §3a; with fog its latest word within BooksSenserInfoDays, and a public one
    /// with no word is believed at Charter), it sends a character whose Talent it knows (aware) before any other job takes him. While one is
    /// believed there it never sends an aware character (the senser would foil the try) and picks the others as before (BooksBlindPick).
    /// Collective only. DEFAULT off.
    /// </summary>
    public bool BooksTalentWindow { get; init; }
    /// <summary>
    /// BooksTalentWindow: how long the Collective trusts its last word on where a known Hand senser stands (feed notes, group D sightings, its
    /// picture of Charter showing him absent). AI trainer 2026-11-07, QA-97: within AbductionInfoDays (5) the window never opened, as the
    /// Collective rarely has five-day-fresh word on both The Chair and Cassia Ravilla. DEFAULT 180 (ai tuning). Measured, Medium mirror (the
    /// Hand AI keeps The Chair at Charter), 192 seeds, day 3000, fog, Hand / Collective / open: 5 days 48 / 89 / 55 with 0 known-Talent tries;
    /// 180 days 49 / 92 / 51 with 45 tries, 21 of them foiled by a senser (stale word), against 127 and 93 with the window off. Medium
    /// Collective against a passive Hand with The Chair placed off Charter, seeds 1-36 to day 1500: 3 known-Talent tries at 5 days, 8 at 180.
    /// </summary>
    public int BooksSenserInfoDays { get; init; } = 180;
    /// <summary>
    /// BooksTalentWindow, fog (AI trainer 2026-11-07, QA-97 round 145: the Collective rarely looked at Charter, so its window stayed shut): while
    /// a known-Talent agent stands free and Burn the Books could start, a spy looks at Charter when the Collective's group D picture there is
    /// older than BooksCharterLookDays, worth BooksCharterLookValue (as KeyHuntValue). DEFAULT 30 days (0 = no look), 900 (ai tuning).
    /// With it (and the aware pass waiting only after a foiled try, not a failed roll): Medium Collective against a passive Hand with The Chair
    /// placed off Charter, seeds 1-36 to day 1500, known-Talent tries 8 -> 125 and 3 burns (0 before); Medium mirror, 192 seeds, day 3000, fog,
    /// Hand / Collective / open 49 / 92 / 51 -> 51 / 92 / 49, known-Talent tries 45 -> 119 (21 -> 47 foiled by a senser), no burns.
    /// </summary>
    public int BooksCharterLookDays { get; init; } = 30;
    /// <summary>BooksTalentWindow: the worth of that look at Charter among the spies' jobs (DEFAULT 900, as KeyHuntValue and BlindLookValue; ai tuning).</summary>
    public int BooksCharterLookValue { get; init; } = 900;

    // ---- what to build, by side (first class that is buildable, researched and affordable wins). Class names of unit-and-facility-costs.csv. DEFAULT.
    public string Transport(Side side) => side == Side.Hand ? "Bond II" : "Barge";
    public string Fighter(Side side) => side == Side.Hand ? "Gleaner" : "Swift";
    public string GarrisonRegiment(Side side) => side == Side.Hand ? "Tranches" : "Militia";
    public string InvasionRegiment(Side side) => side == Side.Hand ? "Pacifiers" : "Deckhands";
    /// <summary>
    /// RegimentRoles (Rooster 2026-12-08; Paul 2026-12-08: the AI researches and uses all the tech it has; the Collective only; a Hand
    /// version made no gain, Maverick 2026-12-08): the regiment class follows the job instead of the two fixed classes above. Among the side's researched regiment classes (data/classic/troop-regiments.csv, ties:
    /// cheaper, then ordinal name): a garrison on an exposed world (the critical world, the Hearth's next world, a world shelled within
    /// ShelledGarrisonDays) takes the toughest, the most defense plus bombardment_defense (a duel and a shell hit); any other garrison takes the
    /// most weight in G (data/design/garrison-weights.csv) per refined cost plus UpkeepWeight x upkeep; an invasion takes the most attack per
    /// regiment, as a transport berth holds one regiment whatever its class. rule: ai tuning; m2-uprisings-and-garrison §Garrison G,
    /// B7-bombardment §5.4, m3-ground-combat duels. DEFAULT false (the fixed classes).
    /// </summary>
    public bool RegimentRoles { get; init; }

    // ---- the harvester. rule: m5-harvester §6 (Computer opponent)
    /// <summary>
    /// The Hand AI builds, keeps, escorts and fires the harvester at the Hearth it knows. DEFAULT true (m5-harvester §6). False = the AI
    /// of before: it never builds one and treats a harvester it happens to own as any ship.
    /// </summary>
    public bool UseHarvester { get; init; } = true;
    /// <summary>A harvester is queued only when the maintenance headroom left after adding its upkeep is at least this percent of the capacity. DEFAULT 10 (m5-harvester §6.1).</summary>
    public int HarvesterHeadroomMarginPercent { get; init; } = 10;
    /// <summary>
    /// Strength (FleetModule.StrengthOf scale) of the escort that must stand with the harvester before it leaves. Null = the economic blockade
    /// threshold E from the blockade data (3 Decrees). DEFAULT null (m5-harvester §6.3).
    /// </summary>
    public double? HarvesterEscortStrength { get; init; }
}
