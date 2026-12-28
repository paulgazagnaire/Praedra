using Praedra.Core.Assault;
using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Control;
using Praedra.Core.Defenses;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Ships;
using Praedra.Core.Support;
using Praedra.Core.Troops;

namespace Praedra.Core.Setup;

/// <summary>
/// The composition root: the one place that loads the data, creates the <see cref="Game"/> and attaches every module in the right order
/// with their cross-wiring. A new game and a loaded game both come from here, so nobody re-implements the attach order (a save holds state
/// only; after <see cref="GameSave.Load"/> every module attaches again to the loaded game).
///
/// Attach order (it decides the order of hooks inside a slot, and what each module may read):
///   1. FleetModule      (steps 1-5; everyone reads owners and fleets from it)
///   2. EconomyModule    (6.4, 6.5, 6.7; reads fleets)
///   3. SupportModule    (6.1-6.3; reads economy and fleets; wires <see cref="EconomyModule.IsHarvesterSector"/>)
///   4. ConstructionModule (3, 4 after the fleets; 6.6; serves the refined line from the economy's event; yards stop in an uprising from support;
///      its UnitAppeared event is wired to <see cref="FleetModule.OnUnitAppeared"/>: new ships join the spare fleet)
///   5. TroopModule     (step 1 load and unload orders; reads fleets; the construction event also announces regiments and special forces)
///   6. ControlModule    (derived control: recomputed after every support change and every change in the regiments standing on a system; the flip
///      and its sector step; calls support and construction; B5a)
///   7. DefenseModule, BombardmentModule (defense queries; the Bombard order and slot 5.1; reads fleets, economy and support, calls support's ChangeSupport)
///   7a. TollModule (lane tolls, slot 6.65 when LaneTolls is on; reads fleets, owners, the defence facilities and the economy's load; the economy's
///      Capacity adds its toll room and the autoscrap reads its high-water mark). rule: m6-lane-tolls
///   7b. HarvesterModule (the Destroy System order and slot 5.1 after the bombardment's hook, the sector flag at 5.6, the one-per-system build cap, the
///      HarvesterDeployed notice; reads fleets, economy, support, control, construction and defenses; its character, mission and fog hooks are wired
///      once those modules exist). rule: m5-harvester
///   8. AssaultModule (the Assault order and slot 5.2; reads troops, defenses and bombardment; the landing makes control's recompute flip the world)
///   9. BattleModule (slot 5), RepairModule (slot 6.8)
///  10. FogModule (MoveHq; slot 2 after the fleet departures, slot 3 HQ arrival after the fleet arrivals and deliveries, 3.1 sightings, 5.4 live
///      refresh, 6.8 log pruning after repair; listens to control's HolderChanged; sets the game's event audience). rule: m5-fog-and-hq §F8
///  11. ResearchModule (slot 6.9; reads economy and fleets; construction's research gate reads its levels)
///  12. CharacterModule (orders; slots 2 and 3 after the fleets, 6.10; wires bombardment's AdmiralLeadership, assault's FleetGeneralLeadership and
///      SystemGeneralLeadership, the fleet Navigator speed and fleet-removal hooks, control's HolderChanged and CharactersAtCapture, support's incident codes 3-5). rule: m5-characters-and-talent
///  13. MissionModule (orders; slots 2 and 3 after the characters, 5.3 after assault and before the fog refresh; wires the characters' IsOnMission and
///      MissionMembershipEnded, the fog's AgentsAt, support's incident terms and per-incident hook). rule: m5-missions
///  14. VictoryModule (slot 6.11, the last day-end slot; must stay last; reads the characters' captured and dead states)
/// Cross-wiring done inside the Attach calls: support into economy (harvester flag) and construction (uprising stops yards),
/// construction into economy (refined line, removed objects) and control (cancel projects on capture).
///
/// The host does not deal a starting position: it makes the Game and the modules only. Setup (owners, facilities, stockpile, the economy's
/// <see cref="EconomyModule.SetupNewGame"/>) is the caller's, M5's for the real game and <see cref="TestCampaign"/>'s for the soak test.
/// rule: engine/03-code-layout.md (modules attach to one Game); m1-clock-and-orders §Seeded random numbers rule 10.
/// </summary>
public sealed class GameHost
{
    public Game Game { get; }
    public GameData Data { get; }
    public GameSettings Settings { get; }
    public FleetModule Fleets { get; }
    public EconomyModule Economy { get; }
    public SupportModule Support { get; }
    public ConstructionModule Construction { get; }
    /// <summary>The supply network (regiments and squadrons alone). rule: m6-supply-network.</summary>
    public Praedra.Core.Supply.SupplyNetwork Network { get; }
    public TroopModule Troops { get; }
    public ControlModule Control { get; }
    /// <summary>The defense queries the assault and bombardment call. rule: m3-planetary-defenses §Queries.</summary>
    public DefenseModule Defenses { get; }
    /// <summary>Lane tolls: toll room per side, raid timers and cuts (slot 6.65), the read API for the AI and the screens. rule: m6-lane-tolls.</summary>
    public TollModule Tolls { get; }
    /// <summary>Influence zones (slot 6.2 after the support timers when InfluenceZones is on). rule: m6-influence-zones.</summary>
    public Praedra.Core.Influence.InfluenceModule Influence { get; }
    public BombardmentModule Bombardment { get; }
    /// <summary>The harvester: Destroy System (slot 5.1), the sector flag (5.6), the build cap. rule: m5-harvester.</summary>
    public Praedra.Core.Harvester.HarvesterModule Harvester { get; }
    /// <summary>The Assault order and slot 5.2. rule: m3-assault.</summary>
    public AssaultModule Assault { get; }
    /// <summary>The Classic battle, step 5 after the contacts and before slots 5.1 and 5.2. rule: m4-battle-classic.</summary>
    public Praedra.Core.Battle.BattleModule Battles { get; }
    public Praedra.Core.Battle.PursuitModule Pursuits { get; }
    /// <summary>Strategic ship repair, slot 6.8. rule: m4-retreat-damage-repair §5.</summary>
    public Praedra.Core.Repair.RepairModule Repair { get; }

    /// <summary>Research levels, points and the facility tick, slot 6.9. rule: m5-research.</summary>
    public Praedra.Core.Research.ResearchModule Research { get; }

    /// <summary>Victory check (slot 6.11, last; runs only in a game made by <see cref="NewGame"/>): <c>Victory.Winner</c> is null while the game runs. rule: setup-victory/04.</summary>
    public Praedra.Core.Victory.VictoryModule Victory { get; }

    /// <summary>Characters, posts, leadership, capture and death, Talent (slots 2, 3, 6.10). rule: m5-characters-and-talent.</summary>
    public Praedra.Core.Characters.CharacterModule Characters { get; }
    /// <summary>What moves loyalty (B2c).</summary>
    public Praedra.Core.Characters.LoyaltyModule Loyalty { get; }

    /// <summary>Agent missions: teams, decoys, detection, success rolls and effects (slots 2, 3, 5.3). rule: m5-missions.</summary>
    public Praedra.Core.Missions.MissionModule Missions { get; }

    /// <summary>Fog of war (each side's picture, the read API for the AI and UI) and the Hearth. rule: m5-fog-and-hq.</summary>
    public Praedra.Core.Fog.FogModule Fog { get; }

    /// <summary>The Hearth system (where it stands, or stood when destroyed), null in transit or if none. rule: m5-fog-and-hq §F5.</summary>
    public string? HqSystem => Game.State.Scenario.HqSystem;

    /// <summary>Is the system explored in the side's picture (dealt at setup, then widened by fleets, holdings and reveals)? rule: m5-fog-and-hq §F1.</summary>
    public bool IsExplored(string system, Praedra.Core.Clock.Side side) => Fog.IsExplored(side, system);

    /// <summary>
    /// The move preview for one of the side's fleets: the path, hops, arrival day and the known traps on the way, from the side's own
    /// picture (never the truth). The MoveFleet order with the same waypoints flies exactly this path. rule: m1-travel §Path rule (3), (5);
    /// m5-fog-and-hq §N8 (what a side may read). A trap = a system passed on the way whose picture shows an enemy fleet with a gravity-well
    /// ship, however old the look (the age is given; DEFAULT, the sheet names no cut-off). Strength blockades are not traps: only gravity-well
    /// ships pull fleets out of the deep (m1-forced-stop-and-blockade, Paul 2026-10-16).
    /// </summary>
    public MovePlan PlanMove(Praedra.Core.Clock.Side side, int fleetId, string destination, IReadOnlyList<string>? waypoints = null)
    {
        var none = Array.Empty<string>();
        if (!Game.State.Fleets.TryGetValue(fleetId, out var fleet) || fleet.Side != side)
            return new MovePlan(Praedra.Core.Travel.PathStatus.UnknownSystem, none, Array.Empty<int>(), Array.Empty<bool>(), 0, Array.Empty<KnownTrap>());
        var path = Fleets.PlanPath(fleet, destination, waypoints);
        if (!path.Ok) return new MovePlan(path.Status, none, Array.Empty<int>(), Array.Empty<bool>(), 0, Array.Empty<KnownTrap>());
        var names = path.Names(Fleets.Galaxy);
        var route = new List<bool>();
        for (int i = 0; i + 1 < names.Count; i++)
            route.Add(Fleets.Travel != Praedra.Core.Travel.TravelMode.Straight && Fleets.Galaxy.FindLane(names[i], names[i + 1]) != null);
        return new MovePlan(path.Status, names, path.HopTicks, route, Game.Day + path.TotalTicks, KnownTraps(side, names));
    }

    /// <summary>The known traps on a path (start and end excluded), from the side's own picture: see <see cref="PlanMove"/>. Used for fleet
    /// moves and for anything else that travels and can be pulled out (a regiment sent alone, a ship sent to join a fleet).</summary>
    public List<KnownTrap> KnownTraps(Praedra.Core.Clock.Side side, IReadOnlyList<string> names)
    {
        var view = Fog.ViewFor(side);
        var traps = new List<KnownTrap>();
        for (int i = 1; i + 1 < names.Count; i++)
        {
            var seen = view.Picture(names[i])?.Fleets;
            if (seen == null) continue;
            bool gravity = seen.Value.Any(fp => fp.Side != side && fp.Ships.Any(kv => kv.Value > 0
                && Fleets.ShipClasses.TryGetValue(kv.Key, out var c) && c.GravityWellProjector > 0));
            if (gravity) traps.Add(new KnownTrap(names[i], seen.Stamp));
        }
        return traps;
    }

    /// <summary>The Indenture class name (Classic id 135).</summary>
    public const string IndentureClass = "Indenture";

    /// <summary>
    /// The ship classes with the Indenture's troop room set by the setting (null or no Indenture row: the classes unchanged, Classic).
    /// rule: m3-ships-and-fighters §Carrying (Indenture room).
    /// </summary>
    internal static IReadOnlyDictionary<string, ShipClass> WithIndentureRoom(IReadOnlyDictionary<string, ShipClass> ships, int? room)
    {
        if (room is not int r || !ships.TryGetValue(IndentureClass, out var c) || c.TroopCapacity == r) return ships;
        if (r < 0) throw new ArgumentOutOfRangeException(nameof(room), "IndentureTroopRoom cannot be negative.");
        var copy = new SortedDictionary<string, ShipClass>(StringComparer.Ordinal);
        foreach (var kv in ships) copy[kv.Key] = kv.Value;
        copy[IndentureClass] = c with { TroopCapacity = r };
        return copy;
    }

    private GameHost(Game game, GameData data, GameSettings settings)
    {
        Game = game; Data = data; Settings = settings;
        var ships = WithIndentureRoom(data.Ships, settings.IndentureTroopRoom);
        if (settings.TroopShipChanges) ships = data.TroopShips.ApplyRoom(ships); // rule: m3-ships-and-fighters §Troop ship changes
        Fleets = FleetModule.Attach(game, data.Galaxy, ships, data.Blockade, settings.ForcedStopTrigger, data.NewBattle, settings.Travel);

        // rule: m5-harvester §1 Upkeep (Paul 2026-10-27): the harvester's upkeep is a setting over the Classic data value
        var costs = (settings.Harvester ?? new Praedra.Core.Harvester.HarvesterParams()).Upkeep is int up && data.Costs.TryGet(EconomyModule.HarvesterClass, out _)
            ? data.Costs.WithMaintenance(EconomyModule.HarvesterClass, up) : data.Costs;
        if (settings.PriceChanges) costs = data.Prices.Apply(costs); // rule: m3-ships-and-fighters §Price changes
        if (settings.TroopShipChanges) costs = data.TroopShips.ApplyPrice(costs); // rule: m3-ships-and-fighters §Troop ship changes
        Economy = EconomyModule.Attach(game, data.Galaxy, data.Slots, costs, Fleets, settings.Economy);
        Economy.IncidentsEnabled = settings.IncidentsEnabled;
        Economy.BlockadeStopsMining = settings.BlockadeStopsMining;
        Economy.AutoscrapMode = settings.AutoscrapMode;
        Economy.CapitalDefencesLast = settings.CapitalDefencesLast;
        Economy.UprisingStopsMining = settings.UprisingStopsMining;
        Economy.SuspendedLeaveCapacity = settings.SuspendedLeaveCapacity;
        Economy.MineStopMode = settings.MineStopMode;
        Economy.AutoscrapTimer = settings.AutoscrapTimer;
        Economy.SlotSource = settings.SlotSource;

        Support = SupportModule.Attach(game, data.Galaxy, Economy, Fleets, data.Weights, settings.Support);
        Economy.SpareRegimentsFirst = settings.SpareRegimentsFirst;
        Economy.SpareRegimentsAtOnce = settings.SpareRegimentsAtOnce;
        Economy.RequiredGarrisonOf = Support.RequiredGarrison;
        Support.Ruleset = settings.SupportRuleset;
        Support.BlockadeSupportEffect = settings.BlockadeSupportEffect;
        Economy.IsInUprising = Support.IsUprising; // an uprising stops mines and refineries (B5b §3)

        Construction = ConstructionModule.Attach(game, Fleets, Economy, settings.Construction, Support);
        Construction.DeliveryForcedStop = settings.DeliveryForcedStop;
        Construction.LostDestination = settings.LostDestination;
        Construction.LoneRegimentsDie = settings.LoneRegimentsDie;
        Construction.UnitDestinationMustBeControlled = settings.UnitDestinationMustBeControlled;
        Construction.RespectResearchOrder = settings.RespectResearchOrder;
        Construction.HarvesterClassBuildable = settings.HarvesterClassBuildable;
        Construction.UseClassicBlockadeFlag = settings.UseClassicBlockadeFlag;
        Construction.YardStopMode = settings.YardStopMode;
        Construction.RefuseOverdrawOrders = settings.RefuseOverdrawOrders;
        Construction.NewOrderReplacesProject = settings.NewOrderReplacesProject;
        Construction.FoundConstructionYards = settings.FoundConstructionYards;
        Construction.FastEconomyBuildings = settings.FastEconomyBuildings;

        Troops = TroopModule.Attach(game, Fleets, data.Troops);
        Troops.UnloadOnlyAtHeldSystem = settings.UnloadOnlyAtHeldSystem;

        // A finished or delivered ship joins its side's spare fleet at its system (m3-fleets §New ships: the spare fleet); a finished or
        // delivered regiment or special force is announced (m3-troops-and-special-forces §Where it runs).
        Construction.UnitAppeared += (ctx, obj, how) =>
        {
            Fleets.OnUnitAppeared(ctx, obj, how == UnitAppearance.Delivered ? ShipJoinCause.Delivered : ShipJoinCause.Completed);
            Troops.OnUnitAppeared(ctx, obj);
        };

        Control = ControlModule.Attach(game, data.Galaxy, Fleets, Economy, Support, Construction);
        Control.Rule = settings.ControlRule;
        Control.DebugOrdersEnabled = settings.DebugOrdersEnabled;
        Fleets.DebugOrdersEnabled = settings.DebugOrdersEnabled;

        Defenses = DefenseModule.Attach(Economy, Fleets, data.Defenses, settings.Defense);
        // Lane tolls: slot 6.65 (after the yards, before autoscrap); reads fleets, owners, the defences and the economy's load. rule: m6-lane-tolls
        Tolls = TollModule.Attach(game, data.Galaxy, Fleets, Economy, Defenses, data.Tolls, settings.LaneTolls);
        Tolls.TollNeedsBothStops = settings.TollNeedsBothStops;
        Tolls.GuardStopsCut = settings.GuardStopsCut;
        Tolls.RaidCutRamp = settings.RaidCutRamp;
        Tolls.DefendedStopsImmune = settings.DefendedStopsImmune;
        Tolls.EnemyTollsHidden = settings.EnemyTollsHidden;
        Influence = Praedra.Core.Influence.InfluenceModule.Attach(game, data.Galaxy, Fleets, Economy, Support, settings.Influence, settings.InfluenceZones);
        // rule: m6-supply-network: regiments and squadrons travel alone only through the network (after the tolls and the zones it reads)
        Network = new Praedra.Core.Supply.SupplyNetwork(data.Galaxy, Fleets, Economy, Tolls, Influence, settings.SupplyNetwork) { ZonePatches = settings.SupplyZonePatches };
        Fleets.Network = Network; Construction.Network = Network;
        // rule: m6-influence-zones §Areas (Paul 2026-12-04, 8B): with zones on, every rule that walked a sector walks the area around the world
        int area = settings.InfluenceZones ? Influence.Params.AreaRadius : 0;
        Control.AreaRadius = area;
        Control.AreaWorlds = settings.InfluenceZones ? Influence.Params.RippleWorlds : 0;
        Bombardment = BombardmentModule.Attach(game, Economy, Fleets, Support, Defenses, settings.Bombard);
        // After the bombardment (its slot 5.1 hook runs first) and before the assault. rule: m5-harvester §2 ("resolved in slot 5.1 after the bombardment hook")
        Harvester = Praedra.Core.Harvester.HarvesterModule.Attach(game, data.Galaxy, Fleets, Economy, Support, Control, Construction, settings.Harvester, data.Population);
        Harvester.AreaRadius = area;
        Harvester.AreaWorlds = settings.InfluenceZones ? Influence.Params.RippleWorlds : 0; // rule: m6-influence-zones §Areas S2 (Paul 2026-12-21)
        Construction.UnitAppeared += Harvester.OnUnitAppeared; // after the fleet module's handler (the ship has joined its fleet): HarvesterDeployed
        Assault = AssaultModule.Attach(game, Economy, Fleets, Troops, Control, Defenses, Bombardment, settings.Assault);
        // Slot 5: registered after the fleet module's contact hook, so it runs after it, and (slot 5 precedes 5.1 and 5.2) before bombardment and assault.
        Battles = Praedra.Core.Battle.BattleModule.Attach(game, data.Galaxy, Fleets, Economy, settings.Battle, data.NewBattle, data.Space);
        Pursuits = Praedra.Core.Battle.PursuitModule.Attach(game, Fleets, Battles, settings.Pursuit, settings.PursuitNumbers); // slot 5, right after the battles
        Repair = Praedra.Core.Repair.RepairModule.Attach(game, Fleets, data.Repair); // slot 6.8
        Battles.HasShipyard = Repair.HasOwnYard; // rule: m7-campaign-battles §Where
        Repair.YardSuspended = Construction.IsSuspendedAt; // a blockade or an uprising drops FastRepair. rule: m4-retreat-damage-repair §5
        Fog = Praedra.Core.Fog.FogModule.Attach(game, data.Galaxy, Fleets, Economy, Support, Control, settings.Fog, settings.Hq); // after repair (shares 6.8)
        Fog.AreaRadius = area;
        Research = Praedra.Core.Research.ResearchModule.Attach(game, Economy, Fleets, data.Research, settings.Research); // slot 6.9, after repair
        Construction.ResearchOrderReached = Research.OrderReached; // the research gate reads the side's levels. rule: m5-research §Availability test
        // Characters: slots 2 and 3 after the fleets, 6.10 after research. The three M3 leadership hooks, the Navigator speed, the system General
        // cleared on a holder change and the uprising incident codes 3 to 5. rule: m5-characters-and-talent §Where it runs in the day Step.
        Characters = Praedra.Core.Characters.CharacterModule.Attach(game, Fleets,
            settings.CharacterChanges ? data.Characters.WithChanges() : data.Characters, settings.Characters); // rule: m5-characters-and-talent §Rolling the stats
        Bombardment.AdmiralLeadership = Characters.AdmiralLeadership;
        Battles.Fought += Characters.OnFought; // rule: m5-characters-and-talent §Riding (Aboard a destroyed fleet)
        Battles.AdmiralLeadership = Characters.AdmiralLeadership; // rule: m4-battle-new §8 step 4 (Admiral boosts fighters)
        // rule: m7-campaign-battles §What the card says: the picture this side has of the enemy's fleets there, its own leaders and its seat
        Battles.Knows = (system, side) =>
        {
            var known = Fog.KnownThisMorning(side, system); var seen = known?.Fleets.Where(f => f.Side != side).ToList() ?? new();
            SortedDictionary<string, int> Count(Func<Praedra.Core.Fog.FleetPicture, IEnumerable<KeyValuePair<string, int>>> of) =>
                new(seen.SelectMany(of).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Sum(p => p.Value)), StringComparer.Ordinal);
            bool leader = game.State.Fleets.Values.Any(f => f.At == system && f.Side == side && Characters.AttachedTo(f.Id).Any(c => c.Side == side));
            return new(Count(f => f.Ships), Count(f => f.Squadrons), leader, Tolls.CapitalOf(side) == system) { Day = known?.Day };
        };
        // rule: B7-bombardment §4.3: the holder's General standing on the system multiplies the batteries' return fire (the system General post is
        // cleared on a holder change, so its holder is the system's)
        Bombardment.BatteryGeneralLeadership = Characters.SystemGeneralLeadership;
        Bombardment.IsHearth = s => s == HqSystem; // read only with HqBombardable (B7 C9, DEFAULT off)
        Assault.FleetGeneralLeadership = Characters.FleetGeneralLeadership;
        Assault.SystemGeneralLeadership = Characters.SystemGeneralLeadership;
        Control.HolderChanged += Characters.OnHolderChanged;
        Control.CharactersAtCapture = Characters.OnCapture; // prisoners freed, characters leave (B5a section 5)
        Support.CharacterIncident = Characters.UprisingIncident;
        // What moves loyalty: the four triggers react to their events as they are emitted. rule: m5-characters-and-talent §Loyalty and betrayal (B2c)
        Loyalty = Praedra.Core.Characters.LoyaltyModule.Attach(game, Characters, Fleets, Economy, data.Troops);
        // Missions: orders, slots 2 and 3 after the characters, 5.3; wires the characters' IsOnMission and membership end, the fog's AgentsAt and the
        // support module's incident terms. rule: m5-missions §Where it runs in the day Step.
        Missions = Praedra.Core.Missions.MissionModule.Attach(game, Fleets, Economy, Support, Troops, Research, Characters, Fog, data.Missions, settings.Missions);
        Missions.FacilityFamily = cls => data.Defenses.TryGetClass(cls, out var dc) ? dc.Family : 0; // rule: m5-missions §3 (B2d: the Mordant Lien-150 test)
        // The escape attempt's inputs: ESCAPETB from mission-tables.csv (unless the settings give one) and the captor's special forces on the planet.
        // rule: m5-characters-and-talent §Escape (B2e §3)
        if (Characters.EscapeTable == null && data.Missions.Escape is { } esc) Characters.EscapeTable = esc.Select(r => (r.Threshold, r.Value)).ToList();
        Characters.SpecialForcesOnPlanet = Missions.SpecialForcesOnPlanet;
        Missions.Recruit = Characters.Recruit; // rule: m5-missions §6 Recruitment (Recruitment pick, 2026-10-18)
        // The harvester's hooks into the characters, missions and fog (they attach after it). rule: m5-harvester §2 effects 3, 4, 6; §5
        Harvester.MissionsEnded = Missions.OnSystemDestroyed;
        Harvester.CharacterRoll = Characters.HarvesterStrike;
        Harvester.CharacterRelocate = Characters.HarvesterRelocate;
        Harvester.FogNotice = Fog.OnSystemDestroyed;
        Missions.HasHarvester = Harvester.IsSpikeTarget; // a finished harvester, or one in the yards (m5-harvester §5 SpikeInYard)
        Missions.DestroyHarvester = Harvester.Destroy;
        History.Attach(game, Economy, Construction); // slot 6.10: each side's day for the economy cards' charts (display only, outside the state)
        Victory = Praedra.Core.Victory.VictoryModule.Attach(game, settings.Victory); // slot 6.11, the last day-end slot; must stay last
        Victory.Keys = data.Characters.VictoryKeys;
        Victory.IsCaptured = Characters.IsCaptured;
        Victory.IsDead = Characters.IsDead;
        Characters.DeathRefused = Victory.RefusesDeath;
    }

    /// <summary>A new, empty game (day 0, no owners, no objects) with every module attached. <paramref name="data"/> null = the repository's data.</summary>
    public static GameHost New(ulong seed, GameSettings? settings = null, GameData? data = null) =>
        DeadWorlds(new(new Game(seed), data ?? GameData.Default, settings ?? new GameSettings()));

    /// <summary>A new, empty game on a given generator (tests pass a stub that returns queued draws).</summary>
    public static GameHost New(GameRng rng, GameSettings? settings = null, GameData? data = null) =>
        DeadWorlds(new(new Game(rng), data ?? GameData.Default, settings ?? new GameSettings()));

    /// <summary>Even an empty game has the worlds harvested before the game dead (no draw), so a save of it loads unchanged. rule: m5-harvester §2b</summary>
    private static GameHost DeadWorlds(GameHost h)
    {
        if (h.Harvester.SetupHarvestedBeforeGame().Count > 0) h.Fog.LearnHarvestedBeforeGame(h.Game.Day);
        return h;
    }

    /// <summary>
    /// Take cut objects (<paramref name="cut"/>) out of every build queue and delivery of an old save. A project whose current unit goes starts
    /// its next unit from zero progress; a project left empty takes its next queued order or ends. QA-46.
    /// </summary>
    private static void DropCutUnits(ConstructionState c, HashSet<int> cut)
    {
        foreach (var d in c.Deliveries.Where(kv => cut.Contains(kv.Value.Object)).Select(kv => kv.Key).ToList()) c.Deliveries.Remove(d);
        foreach (var (system, by) in c.Projects.ToList())
        {
            foreach (var (family, p) in by.ToList())
            {
                if (p.Units.Count > 0 && cut.Contains(p.Units[0])) p.Progress = 0;
                p.Units.RemoveAll(cut.Contains);
                if (p.Next != null)
                {
                    foreach (var q in p.Next) q.Units.RemoveAll(cut.Contains);
                    p.Next.RemoveAll(q => q.Units.Count == 0);
                    if (p.Next.Count == 0) p.Next = null;
                }
                if (p.Units.Count == 0 && p.Next != null)
                {
                    p.Units = p.Next[0].Units; p.Destination = p.Next[0].Destination; p.Progress = 0;
                    p.Next.RemoveAt(0);
                    if (p.Next.Count == 0) p.Next = null;
                }
                if (p.Units.Count == 0) by.Remove(family);
            }
            if (by.Count == 0) c.Projects.Remove(system);
        }
    }

    /// <summary>
    /// A game from a save (<see cref="GameSave.Save"/> or <see cref="SaveWithSettings"/>), with every module attached again. Settings are not in the
    /// plain save: pass them again. A save written by <see cref="SaveWithSettings"/> carries every game setting (QA-17); they are used when
    /// <paramref name="settings"/> is null, and passed settings replace them whole. It also carries the battle ruleset; it is applied when
    /// <paramref name="settings"/> does not already set <see cref="GameSettings.Battle"/>. A save without the header loads with the DEFAULT ruleset (New since 2026-10-18).
    /// It may also carry the AI memory line (<see cref="AiMemoryFor"/>); a save without it loads with an empty memory.
    /// rule: m4-battle-new §Rule (New) (ruleset switch, DEFAULT New, Paul 2026-10-18)
    /// </summary>
    public static GameHost Load(string saveJson, GameSettings? settings = null, GameData? data = null)
    {
        var (ruleset, afterHeader) = ReadHeader(saveJson);
        data ??= GameData.Default;
        var (saved, body) = ReadSettings(afterHeader, data.Names);
        bool upgradedTrainers = settings == null && saved != null && afterHeader.Length > body.Length
            && afterHeader[..(afterHeader.Length - body.Length)].Contains(OldTrainerPick, StringComparison.Ordinal);
        settings ??= saved ?? new GameSettings();
        if (ruleset != null && settings.Battle == null)
            settings = settings with { Battle = new Praedra.Core.Battle.BattleParams { Ruleset = ruleset.Value } };
        var (memories, afterMemory) = ReadAiMemory(body, data.Names);
        var (history, afterHistory) = ReadHistory(afterMemory);
        var (screenNotes, core) = ReadScreenNotes(afterHistory);
        var host = new GameHost(GameSave.Load(data.Names.Apply(core)), data, settings); // a save from before the Praedra names loads renamed
        // a save from before a cut (data/design/cut-classes.csv: Classic's planet-killer shield) loses those objects, silently
        var cut = host.Economy.Objects.Where(o => data.Names.Cut.Contains(o.Class)).Select(o => o.Id).OrderBy(i => i).ToList();
        if (cut.Count > 0) DropCutUnits(host.Game.State.Construction, cut.ToHashSet()); // QA-46: one still being built or delivered goes too
        foreach (int id in cut) host.Economy.RemoveObject(id);
        host._aiMemory.AddRange(memories);
        if (history != null) { host.History.Hand = history.Hand; host.History.Collective = history.Collective; }
        host.ScreenNotes = screenNotes;
        // rule: m5-characters-and-talent §Rule (New) 4b: a save pinned to Random was upgraded to Pair (UpgradeSettingsJson): set up its trainer pairs
        if (upgradedTrainers && host.Characters.Params.TrainerPick == Praedra.Core.Characters.TrainerPick.Pair) host.Characters.SetUpTrainers();
        // rule: m5-characters-and-talent §Posts (Commander merged into Admiral, Paul 2026-11-27): an older save's Commanders become passengers
        host.Characters.RetireCommanders();
        // rule: m5-harvester §2b: a save from before the worlds harvested before the game were on the map gets them dead, as a new game does
        if (host.Harvester.SetupHarvestedBeforeGame().Count > 0) host.Fog.LearnHarvestedBeforeGame(host.Game.Day);
        return host;
    }

    // ------------------------------------------------------------------ the AI's memory (QA-1)

    private readonly List<Praedra.Core.AI.AiMemory> _aiMemory = new(); // one per (side, fog), found by search, saved sorted

    /// <summary>
    /// The simple AI's memory of its side's event feed for this game (one per side and fog setting; made on first use). It lives with the game,
    /// not with an AI object, so a new AI on this game, or on a game loaded from <see cref="SaveWithSettings"/>, reads the same notes.
    /// </summary>
    public Praedra.Core.AI.AiMemory AiMemoryFor(Side side, bool fog)
    {
        foreach (var m in _aiMemory) if (m.Side == side && m.Fog == fog) return m;
        var made = new Praedra.Core.AI.AiMemory { Side = side, Fog = fog };
        _aiMemory.Add(made);
        return made;
    }

    private const string AiMemoryTag = "AI-MEMORY ";
    private static readonly System.Text.Json.JsonSerializerOptions AiMemoryJson = new()
    {
        WriteIndented = false, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault,
    };

    // The AI memory line: "AI-MEMORY [json]" between the header and the core save, only when an AI has played this game. A save without it
    // (older saves, games without an AI) loads with an empty memory.
    private string AiMemoryLine()
    {
        if (_aiMemory.Count == 0) return "";
        foreach (var m in _aiMemory) m.CatchUp?.Invoke(); // the last Step's events, not yet noted by the AI (AiMemory.CatchUp)
        var list = _aiMemory.OrderBy(m => m.Side).ThenBy(m => m.Fog).Select(m => m.ForSave(Game.Day, Fog.GroundStamp)).ToList();
        return AiMemoryTag + System.Text.Json.JsonSerializer.Serialize(list, AiMemoryJson) + "\n";
    }

    private static (List<Praedra.Core.AI.AiMemory> Memories, string Core) ReadAiMemory(string body, NameMigrations names)
    {
        if (!body.StartsWith(AiMemoryTag, StringComparison.Ordinal)) return (new(), body);
        int nl = body.IndexOf('\n');
        if (nl < 0) throw new InvalidDataException("AI memory line without a game");
        var list = System.Text.Json.JsonSerializer.Deserialize<List<Praedra.Core.AI.AiMemory>>(names.Apply(body[AiMemoryTag.Length..nl]), AiMemoryJson)
            ?? throw new InvalidDataException("empty AI memory");
        return (list, body[(nl + 1)..]);
    }

    public string Save() => GameSave.Save(Game);

    // ------------------------------------------------------------------ the screen's notes (2026-12-20)

    /// <summary>
    /// What the screen keeps of its own in the save, as plain text (the yards' Destination, Paul 2026-12-20: "inside the save"). Not game
    /// state: outside the state and its hash, never read by the rules; the core only carries it.
    /// </summary>
    public string ScreenNotes { get; set; } = "";

    private const string ScreenNotesTag = "SCREEN-NOTES ";

    // The line: "SCREEN-NOTES {json string}" after the economy history and before the core save, only when there are notes. A save without it
    // (older saves) loads with none.
    private string ScreenNotesLine() =>
        string.IsNullOrEmpty(ScreenNotes) ? "" : ScreenNotesTag + System.Text.Json.JsonSerializer.Serialize(ScreenNotes) + "\n";

    private static (string Notes, string Core) ReadScreenNotes(string body)
    {
        if (!body.StartsWith(ScreenNotesTag, StringComparison.Ordinal)) return ("", body);
        int nl = body.IndexOf('\n');
        if (nl < 0) throw new InvalidDataException("screen notes line without a game");
        return (System.Text.Json.JsonSerializer.Deserialize<string>(body[ScreenNotesTag.Length..nl]) ?? "", body[(nl + 1)..]);
    }

    // ------------------------------------------------------------------ the economy history (Refined and Upkeep cards, 2026-11-30)

    /// <summary>Each side's last days, for the economy cards' charts (<see cref="EconomyHistory"/>). Display only: outside the state and its hash.</summary>
    public EconomyHistory History { get; } = new();

    private const string HistoryTag = "ECONOMY-HISTORY ";

    // The history line: "ECONOMY-HISTORY {json}" after the AI memory line and before the core save, once a day has been recorded. A save without it
    // (older saves) loads with an empty history.
    private string HistoryLine() =>
        History.Hand.Count == 0 && History.Collective.Count == 0 ? "" : HistoryTag + System.Text.Json.JsonSerializer.Serialize(History) + "\n";

    private static (EconomyHistory? History, string Core) ReadHistory(string body)
    {
        if (!body.StartsWith(HistoryTag, StringComparison.Ordinal)) return (null, body);
        int nl = body.IndexOf('\n');
        if (nl < 0) throw new InvalidDataException("economy history line without a game");
        return (System.Text.Json.JsonSerializer.Deserialize<EconomyHistory>(body[HistoryTag.Length..nl]) ?? new EconomyHistory(), body[(nl + 1)..]);
    }

    private const string HeaderTag = "PRAEDRA-CORE 1 battle=";
    private const string OldHeaderTag = "REBELLION-CORE 1 battle="; // saves written before the Praedra rename (2026-10-19) still load

    /// <summary>
    /// The save plus a first line naming the battle ruleset ("PRAEDRA-CORE 1 battle=Classic|New"), so a loaded game fights by the same rules,
    /// then a line with every game setting ("SETTINGS {json}", QA-17), then, when an AI has played this game, a line with the AI's memory
    /// ("AI-MEMORY [json]"), so a loaded game's AI plans as before (QA-1). The game state itself is unchanged (<see cref="StateHash"/> includes
    /// none of these lines). rule: m4-battle-new §Rule (New); m1-clock-and-orders K12, K16 (a loaded game continues as before)
    /// </summary>
    public string SaveWithSettings() =>
        HeaderTag + (Settings.Battle ?? new Praedra.Core.Battle.BattleParams()).Ruleset + "\n"
        + SettingsTag + System.Text.Json.JsonSerializer.Serialize(Pinned(Settings), SettingsJson) + "\n" + AiMemoryLine() + HistoryLine() + ScreenNotesLine() + Save();

    // ------------------------------------------------------------------ the settings line (QA-17)

    private const string SettingsTag = "SETTINGS ";

    // Enums by name (a reordered enum cannot change an old save's meaning); value tuples need fields; the delegates the host wires at
    // attach (leadership queries, victory lookups) are not settings and are left out.
    private static readonly System.Text.Json.JsonSerializerOptions SettingsJson = new()
    {
        WriteIndented = false, IncludeFields = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
        TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                ti =>
                {
                    for (int i = ti.Properties.Count - 1; i >= 0; i--)
                        if (typeof(Delegate).IsAssignableFrom(ti.Properties[i].PropertyType)) ti.Properties.RemoveAt(i);
                },
            },
        },
    };

    /// <summary>
    /// The settings with every null number table replaced by the module's own default (what attach does with a null), so the save holds the
    /// values this game was played with: a DEFAULT changed after the save does not change the loaded game.
    /// </summary>
    internal static GameSettings Pinned(GameSettings s) => s with
    {
        Deal = s.Deal ?? new DealParams(),
        Economy = s.Economy ?? new EconomyParams(),
        Support = s.Support ?? new SupportParams(),
        Construction = s.Construction ?? new ConstructionParams(),
        Defense = s.Defense ?? new DefenseParams(),
        Bombard = s.Bombard ?? new BombardParams(),
        Harvester = s.Harvester ?? new Praedra.Core.Harvester.HarvesterParams(),
        Assault = s.Assault ?? new AssaultParams(),
        Battle = s.Battle ?? new Praedra.Core.Battle.BattleParams(),
        PursuitNumbers = s.PursuitNumbers ?? new Praedra.Core.Battle.PursuitParams(),
        Research = s.Research ?? new Praedra.Core.Research.ResearchParams(),
        Characters = s.Characters ?? new Praedra.Core.Characters.CharacterParams(),
        Missions = s.Missions ?? new Praedra.Core.Missions.MissionParams(),
        Victory = s.Victory ?? new Praedra.Core.Victory.VictoryRules(),
        Fog = s.Fog ?? new Praedra.Core.Fog.FogParams(),
        Hq = s.Hq ?? new Praedra.Core.Fog.HqParams(),
        Influence = s.Influence ?? new Praedra.Core.Influence.InfluenceParams(),
    };

    private static (GameSettings? Settings, string Body) ReadSettings(string body, NameMigrations names)
    {
        if (!body.StartsWith(SettingsTag, StringComparison.Ordinal)) return (null, body); // saves made before QA-17: the caller's or the DEFAULT settings
        int nl = body.IndexOf('\n');
        if (nl < 0) throw new InvalidDataException("settings line without a game");
        // QA-41: settings name systems and units too (Fog.CapitalSystem, Support.PacifierClass...), so a save from before the Praedra names
        // gets its settings renamed like its state. Renamed first, then upgraded: a value upgrade matches today's key names (QA-123: the old
        // ForceTraining* keys kept the slow training speed)
        var s = System.Text.Json.JsonSerializer.Deserialize<GameSettings>(UpgradeSettingsJson(names.Apply(body[SettingsTag.Length..nl])), SettingsJson)
            ?? throw new InvalidDataException("empty settings line");
        return (s, body[(nl + 1)..]);
    }

    // Saves written before the Praedra rename (2026-10-19, QA-24) name the Classic values "Original": map them to today's names. The JSON is
    // compact (WriteIndented false), so each old token is exact.
    private static readonly (string Old, string New)[] RenamedSettings =
    {
        ("\"BattleRng\":\"Original\"", "\"BattleRng\":\"Classic\""),
        ("\"TaskForces\":\"Original\"", "\"TaskForces\":\"Classic\""),
        ("\"StartCastOfficers\":\"Original\"", "\"StartCastOfficers\":\"Classic\""),
        ("\"KeyDuelCapture\":\"Original\"", "\"KeyDuelCapture\":\"Classic\""),
        ("\"KeyTargetGuards\":\"Original\"", "\"KeyTargetGuards\":\"Classic\""),
        ("\"OriginalRngSeed\":", "\"ClassicRngSeed\":"),
        ("\"OriginalRngWarmup\":", "\"ClassicRngWarmup\":"),
    };

    /// <summary>
    /// The capital-and-control run a save pinned before 2026-11-24 (180 days, the old DEFAULT; no setting ever let a player choose another
    /// value). Paul raised it to 240 ("Make it 240 days") and wants the games he already has under way to follow, so a pinned 180 loads as
    /// 240 (QA-121). rule: m5-setup-and-victory §Capital and control.
    /// </summary>
    internal const int OldDominanceDays = 180;
    /// <summary>What a pinned <see cref="OldDominanceDays"/> becomes: the 2026-11-24 value, fixed, so a later change of the DEFAULT needs its own step.</summary>
    internal const int NewDominanceDays = 240;

    private static readonly System.Text.RegularExpressions.Regex OldDominance =
        new("\"DominanceDays\":" + OldDominanceDays + "(?=[,}])", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// The trainer rule a save pinned before 2026-11-25 (Random, the old DEFAULT; no setting ever let a player choose it). Paul fixed the trainers
    /// to The Chair and Cassia, and Nobody and Ledger, after finding The Chair could not train in the game he is playing, so a pinned Random
    /// loads as Pair, the trainers set up at load (only then: a Pair save loads unchanged). rule: m5-characters-and-talent §Rule (New) 4b.
    /// </summary>
    private const string OldTrainerPick = "\"TrainerPick\":\"Random\"", NewTrainerPick = "\"TrainerPick\":\"Pair\"";

    /// <summary>
    /// The sabotage pick a save pinned before 2026-11-26 (RandomFacility, the old DEFAULT; no setting lets a player choose it). Paul ruled
    /// "target defence infrastructures first (cannons and shields), then yards and mines equally", so a pinned RandomFacility loads as
    /// DefencesFirst, as the 240-day win did for old saves (QA-121). rule: m5-missions §6 Sabotage.
    /// </summary>
    private const string OldSabotagePick = "\"SabotageTargetMode\":\"RandomFacility\"", NewSabotagePick = "\"SabotageTargetMode\":\"DefencesFirst\"";

    /// <summary>
    /// The training speed a save pinned before 2026-11-25 (chance 50, gain 25: the slower 2026-10-18 DEFAULTs; no setting ever let a player choose
    /// them). Paul chose Classic speed (card B) for the game he is playing too, so that exact pair loads as Classic 100 and 50.
    /// rule: m5-characters-and-talent §Talent (Rule (New), training speed).
    /// </summary>
    internal const int OldTrainingChancePercent = 50, OldTrainingGainPercent = 25;
    private static readonly System.Text.RegularExpressions.Regex OldTrainingSpeed = new(
        "\"TalentTrainingGainPercent\":" + OldTrainingGainPercent + "(?=[,}])(?<between>.*?)\"TalentTrainingChancePercent\":" + OldTrainingChancePercent + "(?=[,}])",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// The Hearth tip odds a save pinned before 2026-11-27 (20 and 50 permille, the old DEFAULTs; no setting ever let a player choose them).
    /// Paul chose better spy odds ("5 to 7%") after QA's UI game found no path to the Hearth, so pinned 20 and 50 load as 60 and 150, as the
    /// 240-day win did for old saves (QA-121). rule: m5-fog-and-hq §N6a.
    /// </summary>
    internal const int OldHearthTipPermille = 20, NewHearthTipPermille = 60, OldHearthTipSectorPermille = 50, NewHearthTipSectorPermille = 150;
    private static readonly System.Text.RegularExpressions.Regex OldHearthTip =
        new("\"HearthTipPermille\":" + OldHearthTipPermille + "(?=[,}])", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    private static readonly System.Text.RegularExpressions.Regex OldHearthTipSector =
        new("\"HearthTipSectorPermille\":" + OldHearthTipSectorPermille + "(?=[,}])", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// The scrap order a save pinned between #496 and #499 (2026-12-03: SpareRegimentsFirst false, the DEFAULT then; no screen sets it, so false
    /// is never a player choice). Paul picked "One trooper at a time", so a pinned false loads as true (Dev lead and Ponytail on #499).
    /// SpareRegimentsAtOnce is left as saved. rule: m2-maintenance §Rule (New) InfrastructureFirst 5.
    /// </summary>
    private const string OldSpareFirst = "\"SpareRegimentsFirst\":false", NewSpareFirst = "\"SpareRegimentsFirst\":true";

    /// <summary>
    /// Leader loyalty, set aside (Paul 2026-12-03: "Let's remove the loyalty from the game for now"): a save pinned with betrayal or the
    /// loyalty triggers on (the DEFAULTs until then; no screen sets them) loads with both off. Loyalty values already drifted stay as saved and
    /// no longer matter while betrayal is off. rule: m5-missions §3 Betrayal; m5-characters-and-talent §Loyalty and betrayal.
    /// </summary>
    private static readonly (string Old, string New)[] LoyaltySetAside =
        { ("\"Betrayal\":true", "\"Betrayal\":false"), ("\"LoyaltyTriggers\":true", "\"LoyaltyTriggers\":false") };

    /// <summary>
    /// Influence zones went on by default with #515 (Paul 2026-12-04/05). A save from before that keeps the map it was played on: no
    /// InfluenceZones key (saves before #507) = sectors, so it loads with zones off; a zones game saved with no numbers table ("Influence":null,
    /// before #515 pinned it) keeps the overstretch it had then (0), not today's DEFAULT 50. A game is never switched to zones mid-game: the
    /// Collective AI's sector fronts and the sector rules' state are not rebuilt for areas. rule: m6-influence-zones §Switch.
    /// </summary>
    private static string UpgradeInfluence(string json)
    {
        if (!json.Contains("\"InfluenceZones\":", StringComparison.Ordinal) && json.StartsWith('{'))
            json = "{\"InfluenceZones\":false" + (json.Length > 2 ? "," : "") + json[1..];
        return json.Replace("\"Influence\":null", "\"Influence\":{\"OverstretchWorlds\":0}", StringComparison.Ordinal);
    }

    /// <summary>
    /// The Indenture's room went from Classic's 1 to 2 with #532 (Paul 2026-12-08). A save from before that has no IndentureTroopRoom key, so it
    /// loads with null (Classic's 1), the room it was played with: a DEFAULT changed after the save does not change the loaded game (QA-146).
    /// rule: m3-ships-and-fighters §Carrying (Indenture room).
    /// </summary>
    private static string UpgradeIndentureRoom(string json)
    {
        if (!json.Contains("\"IndentureTroopRoom\":", StringComparison.Ordinal) && json.StartsWith('{'))
            json = "{\"IndentureTroopRoom\":null" + (json.Length > 2 ? "," : "") + json[1..];
        return json;
    }

    /// <summary>
    /// The price changes came with Paul's "All A" (2026-12-09). A save from before that has no PriceChanges key, so it loads off (the Classic
    /// prices it was played with), as QA-146 keeps the Indenture's old room. rule: m3-ships-and-fighters §Price changes.
    /// </summary>
    private static string UpgradePriceChanges(string json)
    {
        if (!json.Contains("\"PriceChanges\":", StringComparison.Ordinal) && json.StartsWith('{'))
            json = "{\"PriceChanges\":false" + (json.Length > 2 ? "," : "") + json[1..];
        return json;
    }

    /// <summary>
    /// The supply network came on 2026-12-18. A save from before that has no SupplyNetwork key, so it loads off (troops travelled alone to any
    /// held system), as with the price changes. rule: m6-supply-network §Switch.
    /// </summary>
    private static string UpgradeSupplyNetwork(string json)
    {
        if (!json.Contains("\"SupplyNetwork\":", StringComparison.Ordinal) && json.StartsWith('{'))
            json = "{\"SupplyNetwork\":false" + (json.Length > 2 ? "," : "") + json[1..];
        return json;
    }

    /// <summary>
    /// The Bond and Bond II changes came on 2026-12-18. A save from before that has no TroopShipChanges key, so it loads off (the ships it was
    /// played with), as with the price changes. rule: m3-ships-and-fighters §Troop ship changes.
    /// </summary>
    private static string UpgradeTroopShipChanges(string json)
    {
        if (!json.Contains("\"TroopShipChanges\":", StringComparison.Ordinal) && json.StartsWith('{'))
            json = "{\"TroopShipChanges\":false" + (json.Length > 2 ? "," : "") + json[1..];
        return json;
    }

    /// <summary>
    /// Nine's new skills came on 2026-12-18. A save from before that has no CharacterChanges key, so it loads off (the Classic records its leaders
    /// were rolled from), as with the price changes. rule: m5-characters-and-talent §Rolling the stats.
    /// </summary>
    private static string UpgradeCharacterChanges(string json)
    {
        if (!json.Contains("\"CharacterChanges\":", StringComparison.Ordinal) && json.StartsWith('{'))
            json = "{\"CharacterChanges\":false" + (json.Length > 2 ? "," : "") + json[1..];
        return json;
    }

    /// <summary>
    /// The lying-in-wait limit a save pinned before 2026-12-04 (30 days, the old DEFAULT; no screen sets it). Paul raised it to 90 ("90") and wants
    /// running games to follow, as the 240-day win did for old saves (QA-121, #377), so a pinned 30 loads as 90. rule: m5-missions §Targets (Lying in wait).
    /// </summary>
    internal const int OldAmbushWaitMaxDays = 30, NewAmbushWaitMaxDays = 90;
    private static readonly System.Text.RegularExpressions.Regex OldAmbushWait =
        new("\"AmbushWaitMaxDays\":" + OldAmbushWaitMaxDays + "(?=[,}])", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static string UpgradeSettingsJson(string json)
    {
        json = OldTrainingSpeed.Replace(json, m => "\"TalentTrainingGainPercent\":" + Praedra.Core.Characters.CharacterParams.ClassicTrainingGainPercent
            + m.Groups["between"].Value + "\"TalentTrainingChancePercent\":" + Praedra.Core.Characters.CharacterParams.ClassicTrainingChancePercent);
        foreach (var (o, n) in RenamedSettings) json = json.Replace(o, n, StringComparison.Ordinal);
        json = json.Replace(OldTrainerPick, NewTrainerPick, StringComparison.Ordinal);
        json = OldDominance.Replace(json, "\"DominanceDays\":" + NewDominanceDays);
        json = json.Replace(OldSabotagePick, NewSabotagePick, StringComparison.Ordinal);
        json = OldHearthTip.Replace(json, "\"HearthTipPermille\":" + NewHearthTipPermille);
        json = OldHearthTipSector.Replace(json, "\"HearthTipSectorPermille\":" + NewHearthTipSectorPermille);
        json = json.Replace(OldSpareFirst, NewSpareFirst, StringComparison.Ordinal);
        foreach (var (o, n) in LoyaltySetAside) json = json.Replace(o, n, StringComparison.Ordinal);
        json = OldAmbushWait.Replace(json, "\"AmbushWaitMaxDays\":" + NewAmbushWaitMaxDays);
        json = UpgradeInfluence(json);
        json = UpgradeIndentureRoom(json);
        json = UpgradePriceChanges(json);
        json = UpgradeCharacterChanges(json);
        json = UpgradeSupplyNetwork(json);
        json = UpgradeTroopShipChanges(json);
        // FastEconomyBuildings (Paul 2026-12-20, #657) has NO upgrade on purpose: a save from before it has no key, so it loads with the DEFAULT
        // (on) and running games get the faster mines, refineries and construction yards too (QA-161, logged by design). Do not add a loader
        // that pins old saves to false. rule: m2-construction §Faster economy buildings
        // Pursuit (Paul 2026-12-24) has none either, for the same reason: running games get it. rule: m7-pursuit §Switch
        // Battle.New.BasedSquadronsFight (Development lead 2026-12-25) has none either: it repairs a fault (QA-206), so running games get it. rule: m4-battle-new §11.6
        return json;
    }

    private static (Praedra.Core.Battle.BattleRuleset? Ruleset, string Body) ReadHeader(string text)
    {
        string? tag = text.StartsWith(HeaderTag, StringComparison.Ordinal) ? HeaderTag
            : text.StartsWith(OldHeaderTag, StringComparison.Ordinal) ? OldHeaderTag : null;
        if (tag == null) return (null, text);
        int nl = text.IndexOf('\n');
        if (nl < 0) throw new InvalidDataException("save header without a body");
        string name = text[tag.Length..nl].Trim();
        if (!Enum.TryParse(name, false, out Praedra.Core.Battle.BattleRuleset r) || !Enum.IsDefined(r))
            throw new InvalidDataException("unknown battle ruleset in save: " + name);
        return (r, text[(nl + 1)..]);
    }
    public string StateHash() => GameSave.StateHash(Game);
}
