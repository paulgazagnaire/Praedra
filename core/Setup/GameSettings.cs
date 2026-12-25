using Praedra.Core.Assault;
using Praedra.Core.Construction;
using Praedra.Core.Defenses;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Support;

namespace Praedra.Core.Setup;

/// <summary>
/// Every switch of the rule sheets that is a game setting, with the sheet's DEFAULT as the default value (a test checks each one against
/// the module's own default, so the two cannot drift apart). Settings are configuration: they are not part of a save, so
/// <see cref="GameHost.Load"/> takes them again. The number tables (<see cref="Economy"/>, <see cref="Support"/>, <see cref="Construction"/>)
/// are null for "the module's default numbers". rule: CLAUDE.md hard rule 7 (undecided rules are switches with the sheet's DEFAULT).
/// </summary>
public sealed record GameSettings
{
    // ---- setup. rule: m5-setup-and-victory §P1 Deal (DealMode)
    /// <summary>Anchored (DEFAULT, Decided Paul 2026-10-16, m5-setup-and-victory §Mode Anchored) or File (the five fixed day-one CSVs plus fixed-owners.csv, the build before that date).</summary>
    public DealMode DealMode { get; init; } = DealMode.Anchored;
    /// <summary>Numbers and switches of the Anchored deal. Null = the sheet's DEFAULTs.</summary>
    public DealParams? Deal { get; init; }
    /// <summary>
    /// Place the Classic fixed Hearth forces (<c>hq_unit</c> rows of new-game-forces.csv: 2 Collective Army, 1 Deckhands, 4 Swift,
    /// 2 Ox, standing on the HQ system) at setup. DEFAULT off: the Classic setup (part B of batch B4) turns it on together with
    /// <see cref="MinGarrison"/> 0; on the hand-made forces table alone the Classic garrison rule only makes the Hand richer.
    /// rule: m5-setup-and-victory §P6, §P7 ([EXE-own] 0x51ad90; B4 §7 step 2).
    /// </summary>
    public bool HqFixedForces { get; init; }
    /// <summary>
    /// Minimum garrison per held system at setup; null = <c>min_garrison</c> of new-game-forces.csv (1 until the Classic setup). Classic = 0
    /// (B4 §6, [EXE-own] 0x51ab20): the Classic setup (part B) sets 0 together with <see cref="HqFixedForces"/>. rule: m5-setup-and-victory §P6.
    /// </summary>
    public int? MinGarrison { get; init; }
    /// <summary>
    /// The Hand's big start (Paul 2026-11-19: the Hand has existed for a long time, so it starts with at least one big fleet and a decent
    /// number of troops spread across its systems): the <c>big_</c> rows of new-game-forces.csv replace the Hand's Home Fleet, its regiments
    /// at the base, and add one regiment in each sector it holds. DEFAULT on since the AI trainer's re-tune of the Collective (2026-11-20,
    /// with <see cref="CollectiveBaseDraw"/>); off = the start before. rule: m5-setup-and-victory §Starting forces.
    /// </summary>
    public bool BigHandStart { get; init; } = true;
    /// <summary>
    /// The Collective's base drawn per game (Paul 2026-11-19, card "Draw the Collective's home base per game, instead of always The Shoal?":
    /// "Per game"). Its yards, starting fleets and base regiments go to one Collective world drawn with the game generator among The Shoal and
    /// the Collective's worlds of the <c>base_draw_group</c> with at least <c>base_draw_free_energy</c> free energy (never the HQ), sorted by
    /// name; the drawn base gets support 100 and the Hand's day-0 full copy. Off = always The Shoal (Classic). DEFAULT on since the AI
    /// trainer's re-tune of the Collective (2026-11-20, with <see cref="BigHandStart"/>). rule: m5-setup-and-victory §Starting forces (Collective
    /// base drawn per game).
    /// </summary>
    public bool CollectiveBaseDraw { get; init; } = true;

    // ---- travel. rule: m1-travel §Rule (Decided Paul 2026-10-16)
    /// <summary>Routes (DEFAULT, New: free travel plus faster lanes) or Straight (Classic yardstick: the Classic straight line, no routes).</summary>
    public Praedra.Core.Travel.TravelMode Travel { get; init; } = Praedra.Core.Travel.TravelMode.Routes;

    // ---- fleets. rule: m1-forced-stop-and-blockade §Pull-out (Decided Paul 2026-10-16: only gravity-well ships stop fleets in flight)
    public ForcedStopTrigger ForcedStopTrigger { get; init; } = ForcedStopTrigger.GravityWellShip;

    // ---- economy. rule: m2-slots-and-resources, m2-mines-refineries-pools, m2-maintenance
    /// <summary>Both incident timers run. rule: m2-slots-and-resources §Do incidents run on pinned values.</summary>
    public bool IncidentsEnabled { get; init; } = true;
    /// <summary>rule: m2-mines-refineries-pools §Blockade and uprising.</summary>
    public bool BlockadeStopsMining { get; init; } = true;
    /// <summary>An uprising stops mines and refineries like a blockade. Classic = on; DEFAULT on (B5b §3, decision 2, Dev lead 2026-10-18). rule: m2-mines-refineries-pools §Blockade and uprising.</summary>
    public bool UprisingStopsMining { get; init; } = true;
    /// <summary>Suspended mines and refineries leave the capacity sums. Classic = on (B5b §3); DEFAULT off (Blockade pause, 2026-10-18; Paul's economy/02 blockade rule is the DEFAULT, Classic is the switch). rule: m2-maintenance §Capacity.</summary>
    public bool SuspendedLeaveCapacity { get; init; }
    /// <summary>A suspended mine's or refinery's running cycle: Pause (DEFAULT) or Abandon (Classic, B5b §3). rule: m2-mines-refineries-pools §Blockade and uprising (Blockade pause, 2026-10-18).</summary>
    public StopMode MineStopMode { get; init; } = StopMode.Pause;
    /// <summary>Build orders over the free upkeep are refused whole. Classic = refused; DEFAULT refused (B5b §7, decision 1, Dev lead 2026-10-18). rule: m2-maintenance §Overdraft.</summary>
    public bool RefuseOverdrawOrders { get; init; } = true;
    /// <summary>Armed (DEFAULT, Classic) or FreeRunning autoscrap timer (B5b §6). rule: m2-maintenance §Overdraft and autoscrap.</summary>
    public AutoscrapTimer AutoscrapTimer { get; init; } = AutoscrapTimer.Armed;
    /// <summary>rule: m2-maintenance §Rule (New) AutoscrapMode.</summary>
    public AutoscrapMode AutoscrapMode { get; init; } = AutoscrapMode.InfrastructureFirst;
    /// <summary>The own capital's defences are scrapped after every other building (DEFAULT on, Dev lead 2026-11-29, QA-138). rule: m2-maintenance §Rule (New) InfrastructureFirst step 2.</summary>
    public bool CapitalDefencesLast { get; init; } = true;
    /// <summary>Spare regiments go before every building in the autoscrap, one a firing (DEFAULT on, Paul 2026-12-03 "One trooper at a time"). rule: m2-maintenance §Rule (New) InfrastructureFirst 5.</summary>
    public bool SpareRegimentsFirst { get; init; } = true;
    /// <summary>With SpareRegimentsFirst: one firing scraps spare regiments until the overdraft ends (DEFAULT off). rule: m2-maintenance §Rule (New) InfrastructureFirst.</summary>
    public bool SpareRegimentsAtOnce { get; init; }
    /// <summary>rule: m2-slots-and-resources §Rule (New) SlotSource.</summary>
    public SlotSource SlotSource { get; init; } = SlotSource.Pinned;
    public EconomyParams? Economy { get; init; }

    // ---- lane tolls. rule: m6-lane-tolls §Switch, §Numbers (the numbers are data: data/design/lane-tolls.csv)
    /// <summary>Great-route links held at both ends add upkeep room; raiders cut them. DEFAULT on in New; off = Classic (no tolls, no timers, no events).
    /// rule: m6-lane-tolls §Switch.</summary>
    public bool LaneTolls { get; init; } = true;
    /// <summary>A link is held when its side holds both stops (DEFAULT on); off = either stop. rule: m6-lane-tolls §T-2.</summary>
    public bool TollNeedsBothStops { get; init; } = true;
    /// <summary>An armed fleet of the victim at a raided stop resets the timer (DEFAULT on). rule: m6-lane-tolls §T-5 Guard.</summary>
    public bool GuardStopsCut { get; init; } = true;
    /// <summary>A raid cuts its links a few at a time, nearest first (2/4/6/8 on days 4/7/10/12 with the data's ramp numbers) (DEFAULT on, Decided
    /// Paul 2026-12-04); off = the 2026-12-03 rule: nothing until RaidCutDelay days, then the whole reach. rule: m6-lane-tolls §T-5 Ramp.</summary>
    public bool RaidCutRamp { get; init; } = true;
    /// <summary>A raider at a stop with a completed defence facility of the victim cuts nothing (DEFAULT on; immunity Decided). rule: m6-lane-tolls §T-5 Defended stop.</summary>
    public bool DefendedStopsImmune { get; init; } = true;
    /// <summary>The enemy's toll income is never shown (DEFAULT on). rule: m6-lane-tolls §T-7.</summary>
    public bool EnemyTollsHidden { get; init; } = true;

    // ---- support. rule: m2-uprisings-and-garrison, m2-popular-support
    /// <summary>Classic = flat regiment count, New = weighted (the ruleset switch).</summary>
    public GarrisonRuleset SupportRuleset { get; init; } = GarrisonRuleset.Classic;
    /// <summary>The 30-day presence (blockade) timer. rule: m2-popular-support §Defaults (blockade_support_effect).</summary>
    public bool BlockadeSupportEffect { get; init; } = true;
    public SupportParams? Support { get; init; }

    // ---- influence zones. rule: m6-influence-zones §Switch (Paul 2026-12-04 numbers; default off until the Collective keeps its floor)
    public bool InfluenceZones { get; init; } = true; // on (Paul 2026-12-04, "After the Collective fix": both floors pass with zones on + overstretch 50); Classic value off. rule: m6-influence-zones §Switch
    public Praedra.Core.Influence.InfluenceParams? Influence { get; init; }

    // ---- construction. rule: m2-construction
    /// <summary>Deliveries pause at an armed enemy fleet. rule: m2-construction §Completion and delivery.</summary>
    public bool DeliveryForcedStop { get; init; } = true;
    /// <summary>rule: m2-construction §Lead review note, C20.</summary>
    public LostDestinationRule LostDestination { get; init; } = LostDestinationRule.Pause;
    public bool UnitDestinationMustBeControlled { get; init; } = true;
    /// <summary>A new order cancels the project in progress (the rule before B5b). DEFAULT false: it queues behind (B5b §7, inferred). rule: m2-construction §Projects and queues.</summary>
    public bool NewOrderReplacesProject { get; init; }
    /// <summary>
    /// The research gate: on = an item needs its research order at most the side's level in its track (or a setup grant); off = AllAvailable
    /// (the M3 stub). DEFAULT on once research is built (m5-research §Defaults; Paul decides the flip, question 1).
    /// rule: m5-research §Availability test.
    /// </summary>
    public bool RespectResearchOrder { get; init; } = true;
    /// <summary>The harvester class row can be built. rule: m3-ships-and-fighters §harvester as an ordinary class row.</summary>
    public bool HarvesterClassBuildable { get; init; } = true;
    /// <summary>
    /// Regiments an Indenture carries, replacing the class's Classic troop_capacity (1, capital-ships.csv). New, Decided (Paul 2026-12-08, "Ok
    /// for two": the fastest ship gets a real job as a quick lander, the Bond II stays the cheap bulk carrier). Null = the Classic value.
    /// DEFAULT 2. rule: m3-ships-and-fighters §Carrying (Indenture room).
    /// </summary>
    public int? IndentureTroopRoom { get; init; } = 2;
    /// <summary>
    /// The prices of data/design/price-changes.csv replace the Classic refined cost and maintenance of their classes (Decree II 63/51, Gleaner
    /// 2/2). New, Decided (Paul 2026-12-09, "All A": each class gets a price at which it has a job). Off = the Classic prices. DEFAULT on; a save
    /// from before the change (no PriceChanges key) loads off, the prices it was played with. rule: m3-ships-and-fighters §Price changes.
    /// </summary>
    public bool PriceChanges { get; init; } = true;
    /// <summary>
    /// Regiments and squadrons travel alone only through their side's supply network (lanes held at both ends and not cut, and the inside of the
    /// side's influence zone); elsewhere they need a ship. New, Decided (Paul 2026-12-18, "YES! BUILD THIS"). Off = they travel alone to any held
    /// system as before; Classic value off. DEFAULT on; a save from before the rule (no SupplyNetwork key) loads off. rule: m6-supply-network §Switch.
    /// </summary>
    public bool SupplyNetwork { get; init; } = true;
    /// <summary>The supply network joins each zone patch (the zone one cluster reaches) on its own; off = the whole zone of a side is one network.
    /// Decided off (Paul 2026-12-18 card: "Whole zone"). rule: m6-supply-network §N-1 Zone.</summary>
    public bool SupplyZonePatches { get; init; }
    /// <summary>
    /// The rows of data/design/troop-ship-changes.csv replace the Classic price and troop room of their classes (Bond 5 refined and 4 regiments,
    /// Bond II 8 and 6; Mule 5 and 4, Barge 12 and 12). New, Decided (Paul 2026-12-18: twice the troops, half the cost and build time). Off = the Classic numbers. DEFAULT on; a
    /// save from before the change (no TroopShipChanges key) loads off, the ships it was played with. rule: m3-ships-and-fighters §Troop ship changes.
    /// </summary>
    public bool TroopShipChanges { get; init; } = true;
    /// <summary>
    /// The skills of data/design/character-changes.csv replace the Classic base and variance of their leaders (Nine combat 10 + 20, espionage
    /// 110 + 10). New, Decided (Paul 2026-12-18, via the Lore Master: "yes, and BOOST espionage"). Off = the Classic records. DEFAULT on; a save
    /// from before the change (no CharacterChanges key) loads off, the leaders it rolled. rule: m5-characters-and-talent §Rolling the stats.
    /// </summary>
    public bool CharacterChanges { get; init; } = true;
    /// <summary>Yards stop under the Classic blockade flag instead of the economic blockade. rule: m2-construction §Suspension.</summary>
    public bool UseClassicBlockadeFlag { get; init; }
    /// <summary>A suspended yard's running cycle: Pause (DEFAULT, Paul economy/02 "shipyards are paused") or Abandon (Classic, B5b §3). rule: m2-construction §Suspension (Blockade pause, 2026-10-18).</summary>
    public StopMode YardStopMode { get; init; } = StopMode.Pause;
    /// <summary>A Construction Yard can be ordered on any held system with no construction yard; it builds itself. DEFAULT on (Paul 2026-11-20); off = Classic. rule: m2-construction §Founding a construction yard.</summary>
    public bool FoundConstructionYards { get; init; } = true;
    /// <summary>Mines, refineries and construction yards build in half the time, same price. DEFAULT on (Paul 2026-12-20); off = Classic. rule: m2-construction §Faster economy buildings.</summary>
    public bool FastEconomyBuildings { get; init; } = true;
    public ConstructionParams? Construction { get; init; }

    // ---- troops. rule: m3-troops-and-special-forces §Defaults
    /// <summary>UnloadRegiments only at a system the side holds (a neutral or enemy system is the assault's). rule: m3-troops-and-special-forces §Defaults (DEFAULT).</summary>
    public bool UnloadOnlyAtHeldSystem { get; init; } = true;
    /// <summary>A regiment travelling alone that the forced stop would hold is destroyed instead. Decided Paul 2026-11-02, default on (QA-85).
    /// rule: m3-troops-and-special-forces §Sending a regiment alone.</summary>
    public bool LoneRegimentsDie { get; init; } = true;

    // ---- control. rule: m2-control-and-capture
    /// <summary>
    /// How control is decided: Derived (Classic: troops on the planet, else support 60 or more) or AssaultOnly (the rule before B5a: support never
    /// changes control). DEFAULT Derived (Paul's card 2026-10-18 20:42: the only change that made the Collective AI hard to kill), with the AI's
    /// Classic garrison floor off (<see cref="Praedra.Core.AI.SimpleAiParams.ClassicGarrisonFloor"/>); AssaultOnly is the new-game option.
    /// rule: m2-control-and-capture §How control changes (B5a decision 1).
    /// </summary>
    public Praedra.Core.Control.ControlRule ControlRule { get; init; } = Praedra.Core.Control.ControlRule.Derived;
    /// <summary>The debug orders (DebugSetHolder under AssaultOnly, DebugSetSupport, DebugSetTroops, DebugSetDamage) are accepted only when this is on.</summary>
    public bool DebugOrdersEnabled { get; init; }

    // ---- defenses and bombardment. rule: m3-planetary-defenses §Defaults for undecided items; m3-bombardment §Defaults for undecided items
    /// <summary>Number tables and switches of the defense queries (assault gate, Harvester Shield counts for the gate). Null = the module's defaults.</summary>
    public DefenseParams? Defense { get; init; }
    /// <summary>
    /// Numbers and switches of the bombardment (admiral and General steps, die, Energy and Raw defence, the -20, the critical roll; the B7 switches
    /// BombardWastedHits, BatteryReturnFire, BombardFleetsTogether, BombardDamageScales, MilitaryCollateral on and HqBombardable off, the same in
    /// Classic and New, Dev lead 2026-10-19). Null = the module's defaults. rule: B7-bombardment §Collisions.
    /// </summary>
    public BombardParams? Bombard { get; init; }

    // ---- the harvester. rule: m5-harvester §Interfaces, §2, §4
    /// <summary>harvester switches and numbers (cap per system, TrenchRun, sector penalty). Null = the sheet's DEFAULTs. Refused values throw at attach.</summary>
    public Praedra.Core.Harvester.HarvesterParams? Harvester { get; init; }

    // ---- assault. rule: m3-assault §Defaults for undecided items
    /// <summary>Number table and switches of the assault (die, leadership step, thresholds, collateral mode, landing cap, passes, enemy fleet blocks). Null = the module's defaults.</summary>
    public AssaultParams? Assault { get; init; }

    // ---- battle. rule: m4-battle-classic §Defaults for undecided items; m4-retreat-damage-repair §Defaults
    /// <summary>Switches and numbers of the Classic battle and the retreat (SubsystemRolls, task forces, tactic, RetreatMode, HarvesterStalemate, AI sides). Null = the module's defaults.</summary>
    public Praedra.Core.Battle.BattleParams? Battle { get; init; }

    // ---- pursuit. rule: m7-pursuit §Switch, §Numbers
    /// <summary>The enemy fled, the side it attacked may go after it. DEFAULT on (Paul 2026-12-24); never in Classic, whatever this says. rule: m7-pursuit §Switch.</summary>
    public bool Pursuit { get; init; } = true;
    /// <summary>Numbers of the pursuit (longest hold, hot drives in the second battle). Null = the sheet's DEFAULTs. Refused values throw at attach.</summary>
    public Praedra.Core.Battle.PursuitParams? PursuitNumbers { get; init; }

    // ---- research. rule: m5-research §Defaults for undecided items
    /// <summary>Research switches (facility and mission income, cost and mission scaling, one class per rung, Sensor Station tier 2). Null = the module's defaults.</summary>
    public Praedra.Core.Research.ResearchParams? Research { get; init; }

    // ---- characters. rule: m5-characters-and-talent §Defaults for undecided items
    /// <summary>Character switches and numbers (Navigator, ride fleet, death, injury days, escape, Talent ranks, start extras...). Null = the sheet's DEFAULTs. Refused values throw at attach.</summary>
    public Praedra.Core.Characters.CharacterParams? Characters { get; init; }

    // ---- missions. rule: m5-missions §Defaults for undecided items
    /// <summary>Mission switches (table lookup, success rule, decoys, caps, Incite and Subdue modes, Sabotage skill and target, exposure hooks...). Null = the sheet's DEFAULTs. Refused values throw at attach.</summary>
    public Praedra.Core.Missions.MissionParams? Missions { get; init; }

    // ---- victory. rule: setup-victory/04-victory-conditions (HQ-Only flavour)
    /// <summary>Victory switches. Null = all on (DEFAULT).</summary>
    public Praedra.Core.Victory.VictoryRules? Victory { get; init; }

    // ---- fog of war and the Hearth. rule: m5-fog-and-hq §Defaults for undecided items
    /// <summary>Fog switches (ruleset, Heartland reports, passing fleets, recon, presence reveals HQ, sector clue, observed window, start full copy). Null = the sheet's DEFAULTs.</summary>
    public Praedra.Core.Fog.FogParams? Fog { get; init; }
    /// <summary>HQ move and loss switches and numbers (speed, cost, departure refusal, arrival support effect, capture rule). Null = the sheet's DEFAULTs.</summary>
    public Praedra.Core.Fog.HqParams? Hq { get; init; }
}
