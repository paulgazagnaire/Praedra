using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// A battle of the campaign on the field of the new battles: who starts, where, with what damage, and what comes of it. Nothing here knows the campaign and nothing there knows the field: a
/// <see cref="CampaignForce"/> goes in, a <see cref="CampaignOutcome"/> comes out, whoever led the ships. rule: m7-campaign-battles
/// </summary>
public sealed partial class CampaignFight
{
    /// <summary>So many squadrons of a side are in the battle at once; the others wait aboard, or stay on the ground. DEFAULT. rule: m7-campaign-battles §More than eight</summary>
    public const int MostSquadrons = 24;
    /// <summary>A side worth less than this share of the other does not begin to fight: it runs at once. 95 battles of whole games: under 60 it wins 2 of 55 and loses 94 of 100 of its worth when it stays, 18 when it runs (New: 33). DEFAULT. rule: m7-campaign-battles §Who runs</summary>
    private const int RunsPercent = 60;
    /// <summary>And from the first hit on, a side worth less than this share of the enemies it knows of leaves with everything. Between 75 and 100 it loses 42 of 100 then instead of 82. DEFAULT. rule: m7-campaign-battles §Who runs</summary>
    private const int LosingPercent = 75;
    private const int TicksPerSecond = 10;
    private const int OtherStarts = 4; // so many more starts are tried where the ships of one find no room
    private const int KnownHits = 5; // of the campaign's six counters those of SpaceSystem, in the same order; the sixth, the second jump drive, stays as it is

    /// <summary>Who met, as they were before it.</summary>
    public CampaignForce Force { get; }
    private readonly ImmutableArray<BattleUnit> _ships, _squadrons; // by their numbers in the battle

    private readonly CampaignPlaces _places;

    private CampaignFight(CampaignForce force, CampaignPlaces places, SpaceScene scene, ImmutableArray<BattleUnit> ships, ImmutableArray<BattleUnit> squadrons)
    {
        Force = force; _places = places; Data = places.Data; Scene = scene; _ships = ships; _squadrons = squadrons;
    }

    public SpaceData Data { get; }
    /// <summary>Neither side has anything to hurt the other with: they look at each other, and nobody is asked about it. rule: m7-campaign-battles §When the player is asked</summary>
    public bool Harmless { get; private init; }
    /// <summary>The ships at their places. Its number and its dice come from the seed of the force, so the same force gives the same battle.</summary>
    public SpaceScene Scene { get; }
    private ulong Dice => Force.Seed + 1;
    /// <summary>The unit of the campaign behind each ship of the battle, by its number.</summary>
    public IReadOnlyList<BattleUnit> Ships => _ships;
    /// <summary>And behind each squadron.</summary>
    public IReadOnlyList<BattleUnit> Squadrons => _squadrons;

    /// <param name="waiting">Those of the player's ships that wait come out of the Deep in this order (object ids); whoever is not named comes after them, strongest first. Who starts stays as it is. rule: m7-campaign-battles §More than eight</param>
    public static CampaignFight Of(CampaignForce force, CampaignPlaces places, IReadOnlyList<int>? waiting = null) => Of(force, places, -1, waiting);
    /// <summary>The same forces at the same place, but this side stands at the near edge, where a player always stands; in a chase the hunter does, and beside a fleet that can only run the other one.
    /// What comes of it goes into the day like that of the other. rule: 78-the-campaign-fights §The rules 11</summary>
    public CampaignFight SeenBy(int side, IReadOnlyList<int>? waiting = null) => Of(Force, _places, side, waiting);

    /// <summary>As this side began the battle of this record: whoever goes on with it, or ends it, has his waiting ships in the order they had then. rule: m7-campaign-battles §More than eight</summary>
    public CampaignFight AsBegun(int side, SpaceRecord record)
    {
        var plain = SeenBy(side); var order = new List<int>();
        var left = Enumerable.Range(0, plain.Ships.Count).Where(i => plain.Scene.Ships[i].Waits && (int)plain.Ships[i].Side == side).ToList();
        foreach (var s in record.Ships.Where(s => s.Waits)) // two that look the same are the same to the battle
            if (left.FindIndex(i => plain.Scene.Ships[i] is var o && o.Class == s.Class && o.HullMilli == s.HullMilli && o.Hits.SequenceEqual(s.Hits) && o.Squadrons.SequenceEqual(s.Squadrons)) is >= 0 and var at) { order.Add(plain.Ships[left[at]].ObjectId); left.RemoveAt(at); }
        return SeenBy(side, order);
    }

    private static CampaignFight Of(CampaignForce force, CampaignPlaces places, int near, IReadOnlyList<int>? waiting)
    {
        var data = places.Data;
        var all = new[] { InOrder(force, 0, data), InOrder(force, 1, data) };
        var ships = all.Select(s => s.Take(SpaceFleet.MostShips).ToList()).ToArray(); // the others come when there is room for them
        if (ships.All(s => s.Count == 0)) throw new ArgumentException($"{force.System}: a battle needs a ship.");
        var aboard = all.SelectMany(s => s).ToDictionary(s => s.ObjectId, s => Aboard(force, s, data)); // lookup only
        var based = new[] { Based(force, 0, ships[0], aboard, data), Based(force, 1, ships[1], aboard, data) };
        SpaceFleet Fleet(int side) => new(ships[side].Select(Whole).ToImmutableArray()) { Leadership = force.Leadership[side], SquadronsOnly = ships[side].Count == 0 };
        FleetShip Whole(BattleUnit u) => new(u.Class.Name)
        {
            HullMilli = (long)(u.Hull * data[u.Class.Name].HullMilli / u.HullMax),
            Hits = Enumerable.Range(0, KnownHits).Select(i => force.Trapped[(int)u.Side] && i == (int)SpaceSystem.Jump ? SpaceDamage.Broken : u.Hits[i]).ToImmutableArray(),
            Squadrons = aboard[u.ObjectId].Select(q => q.Class.Name).ToImmutableArray(),
        };
        // the first fleet stands at the near end of the place, or it hunts
        int first = force.Hunted >= 0 ? 1 - force.Hunted : near >= 0 ? near : force.Defender >= 0 ? force.Defender : 0;
        bool alone = ships.Any(s => s.Count == 0); // squadrons without a ship: they know where the ship came out, and are fast enough from anywhere
        int attacker = alone ? -1 : force.Hunted >= 0 ? first : force.Defender >= 0 ? 1 - force.Defender : -1;
        var scene = Placed(places, force, first, (ground, number) => SpaceScene.Of(ground, Fleet(first), Fleet(1 - first), attacker, number, data));
        var there = SpaceBattle.Create(scene, data, force.Seed); // only to ask who can hurt whom, with warm shields (m7-space-battle §12.12): two Mules do not win against two Mandates because their shields are cold for a minute
        bool[] helpless = { there.IsHelpless(0, true), there.IsHelpless(1, true) };
        // the side that has nothing to hurt an enemy with while the other one has
        int runs = force.Hunted >= 0 ? -1 : alone ? ships[0].Count > 0 ? 0 : 1 : helpless[0] == helpless[1] ? -1 : helpless[0] ? 0 : 1;
        if (alone) scene = scene with { HotSide = force.Hunted, Runs = runs };
        else if (force.Hunted >= 0) scene = Placed(places, force, first, (ground, number) => SpaceChase.InContact(scene, ground, Fleet(first), Fleet(1 - first), attacker, number, data)) with { HotSide = force.Hunted };
        else if (runs >= 0)
        {
            first = 1 - runs;
            // the place as whoever was there first sees it, whoever is armed: these starts are counted (CB33)
            scene = Placed(places, force, force.Defender >= 0 ? force.Defender : first, (ground, number) => Beside(ground, Fleet(first), Fleet(runs), attacker, number, data)) with { Runs = runs };
        }
        scene = scene with { MostSquadrons = MostSquadrons, Charges = force.Hunted < 0 && runs < 0 };
        // the numbers of the battle: ships of the first fleet, then of the other, then those that wait, in the same order; squadrons ship by ship, then those of the planet
        var order = ships[first].Concat(ships[1 - first]).ToList();
        var wanted = (waiting ?? Array.Empty<int>()).ToList();
        foreach (int side in new[] { first, 1 - first })
        {
            var waits = all[side].Skip(SpaceFleet.MostShips).Where(u => !u.Elusive).OrderBy(u => wanted.IndexOf(u.ObjectId) is >= 0 and var nth ? nth : int.MaxValue).ToList(); // whoever is to leave does not come at all
            if (waits.Count > 0) scene = scene.WithReserve(side, waits.Select(Whole), data);
            order.AddRange(waits);
        }
        for (int side = 0; side < 2; side++) scene = scene.WithBased(side, based[side].Select(q => q.Class.Name).ToList(), data, !alone && (force.Hunted >= 0 || runs >= 0));
        return new CampaignFight(force, places, scene, order.ToImmutableArray(), order.SelectMany(u => aboard[u.ObjectId]).Concat(based[0]).Concat(based[1]).ToImmutableArray())
            { Harmless = !alone && helpless[0] && helpless[1] && based.All(q => q.Count == 0) };
    }

    // ---- who starts. rule: m7-campaign-battles §More than eight

    /// <summary>The strongest first, as hurt as they are, troop ships last: the first eight start, the others come out of the Deep in this order.</summary>
    private static List<BattleUnit> InOrder(CampaignForce force, int side, SpaceData data) =>
        Flying(force, side, data).OrderBy(u => IsTransport(data[u.Class.Name])).ThenByDescending(u => Worth(u, data)).ThenBy(u => u.ObjectId).ToList();
    private static IEnumerable<BattleUnit> Of(CampaignForce force, int side, bool ships) => force.Units.Where(u => (int)u.Side == side && u.IsCapital == ships);
    /// <summary>The ships of a side that can be on the field. The harvester never is: it has no weapon, its guard fights for it. rule: m7-campaign-battles §The harvester</summary>
    private static IEnumerable<BattleUnit> Flying(CampaignForce force, int side, SpaceData data) => Of(force, side, true).Where(u => data.Has(u.Class.Name));
    /// <summary>A harvester without a guard cannot drive anybody away, so any ship with guns has all the time it needs; a troop ship's few CIWS guns do not count. rule: m7-campaign-battles §The harvester</summary>
    internal static bool CanDestroyIt(SpaceClass c) => !c.Batteries.IsEmpty && !IsTransport(c);
    /// <summary>
    /// Squadrons without a ship of theirs can do something to these ships: one of them has no gun that hurts a shield, and all of them together have too few CIWS guns to cover it (m7-space-battle §14.16), wherever they
    /// fly. A troop ship that comes alone. rule: m7-campaign-battles §What is a battle
    /// </summary>
    internal static bool OpenToSquadrons(IEnumerable<string> ships, SpaceData data)
    {
        var there = ships.Where(data.Has).Select(c => data[c]).ToList();
        return there.Any(c => c.Small) && there.Sum(c => c.Batteries.Where(b => b.Gun == GunKind.Ciws).Sum(b => b.Shells)) < data.Params.CoverGuns;
    }
    internal static bool IsTransport(SpaceClass c) => c.Troops > 0 && c.Hangar == 0 && c.Small;
    public static long Worth(BattleUnit u, SpaceData data) => (long)(data[u.Class.Name].Worth * 100L * u.Hull / u.HullMax);

    /// <summary>The squadrons that this ship brings, by id, as many as it has room for.</summary>
    private static List<BattleUnit> Aboard(CampaignForce force, BattleUnit ship, SpaceData data) =>
        force.Units.Where(u => !u.IsCapital && u.Carrier == ship.ObjectId).OrderBy(u => u.ObjectId).Take(data[ship.Class.Name].Hangar).ToList();

    /// <summary>The squadrons of the planet that go up with the ships that start, and those of the harvester, as many as there is room for beside those. rule: m7-campaign-battles §Who stands where</summary>
    private static List<BattleUnit> Based(CampaignForce force, int side, List<BattleUnit> start, Dictionary<int, List<BattleUnit>> aboard, SpaceData data) =>
        Of(force, side, false).Where(u => u.Carrier == 0 || !aboard.ContainsKey(u.Carrier) && force.Units.Any(c => c.ObjectId == u.Carrier && !data.Has(c.Class.Name)))
            .OrderBy(u => u.ObjectId).Take(Math.Max(0, MostSquadrons - start.Sum(s => aboard[s.ObjectId].Count))).ToList();

    // ---- where they start. rule: m7-campaign-battles §Who stands where, §The chase

    private static SpaceScene Placed(CampaignPlaces places, CampaignForce force, int side, Func<SpaceGround, ulong, SpaceScene> at)
    {
        var here = places.At(force.System, force.Shipyard, force.Hunted < 0 && force.Defender == 1 - side);
        // where these ships find no room among the wrecks, the wrecks are gone; where they find none at the place of the system, they meet where there is room for everybody
        var grounds = new List<SpaceGround> { here, places.Built(new SystemPlace(CampaignPlaces.Open, 0, false)) };
        if (!force.Wrecks.IsEmpty) grounds.Insert(0, here with { Wrecks = force.Wrecks }); // rule: m7-campaign-battles §The field remembers
        for (int k = 0; ; k++)
        {
            var ground = grounds[Math.Min(k / OtherStarts, grounds.Count - 1)];
            try { return at(ground, force.Seed + (ulong)k); }
            catch (ArgumentException) when (k < grounds.Count * OtherStarts) { }
        }
    }

    // ---- alone among enemies. rule: m7-campaign-battles §Alone among enemies

    private const long BesideThemM = 5_000; // from a ship that can hurt nobody to the nearest enemy that can. Admiral, 2026-12-25

    /// <summary>
    /// The unarmed fleet close to the armed one, so far off that <see cref="BesideThemM"/> lie between the nearest two that count. The place is that of a chase, but the ships that have to run look at the
    /// others and must turn round first: with their bows away 20 of 91 were destroyed, so 61 (2026-12-25; in New 113 of 168).
    /// </summary>
    private static SpaceScene Beside(SpaceGround ground, SpaceFleet armed, SpaceFleet runs, int attacker, ulong number, SpaceData data)
    {
        long wanted = BesideThemM * 1000, apart = wanted, off = long.MaxValue; SpaceScene? best = null;
        for (int tries = 0; tries < Nearer * (1 + OtherNumbers) && off > (tries < Nearer ? NearEnoughMm : MostOffMm); tries++)
        {
            if (tries % Nearer == 0) apart = wanted;
            var scene = SpaceScene.InChase(ground, armed, runs, attacker, apart, number + (ulong)(tries / Nearer), data);
            scene = scene with { Ships = scene.Ships.Select((s, i) => i < armed.Ships.Length ? s : s with { Heading = SpaceMath.Wrap(s.Heading + SpaceMath.HalfTurn) }).ToImmutableArray() };
            var there = SpaceBattle.Create(scene, data, number);
            var pairs = there.Ships.Take(armed.Ships.Length).SelectMany(f => there.Ships.Skip(armed.Ships.Length).Select(o => (From: f, To: o))).ToList();
            if (pairs.Any(p => there.CanHurt(p.From, p.To, false))) pairs.RemoveAll(p => !there.CanHurt(p.From, p.To, false)); // else it is their squadrons that can: they come from any of their ships
            long least = pairs.Min(p => SpaceMath.Length(p.From.Motion.Xmm - p.To.Motion.Xmm, p.From.Motion.Ymm - p.To.Motion.Ymm));
            if (Math.Abs(least - wanted) < off) (off, best) = (Math.Abs(least - wanted), scene);
            apart = Math.Max(0, apart + (wanted - least) * (tries % Nearer < Nearer / 2 ? 2 : 1) / 2); // another distance may lead to another place: smaller steps after a while
        }
        return best!;
    }

    // the ships of a fleet do not stand in its middle, and rocks push them aside: so often the distance is put right at most, until it is right to within so much. DEFAULT
    private const int Nearer = 8;
    private const long NearEnoughMm = 200_000;
    // a rock that pushes a ship to one side of it or to the other leaves no distance in between: further off than this, and the dice are thrown again, so often at most
    private const long MostOffMm = 500_000;
    private const int OtherNumbers = 2;

    // ---- who leads

    /// <summary>
    /// Who leads this side when no player does: the computer admiral of this grade, who knows when it is lost (<see cref="Withdrawal"/>); hunted ships as <see cref="HuntedEnemy"/> has it. Whoever is
    /// to leave does so at once. leaves: its player has said so on the card (78-the-campaign-fights, part F). rule: m7-campaign-battles §Who runs
    /// </summary>
    public ISpaceCommander Admiral(int side, AdmiralGrade grade, bool leaves = false)
    {
        var head = SpaceFight.Enemy(Scene, side, grade, Force.Seed);
        if (Scene.HotSide == side) return new HuntedEnemy(side, head);
        bool all = leaves || Force.Leaves[side] || Scene.Runs == side;
        var ids = Enumerable.Range(0, _ships.Length).Where(i => (int)_ships[i].Side == side && (all || _ships[i].Elusive)).ToImmutableSortedSet();
        if (!ids.IsEmpty) head = new LeavingShips(side, ids, head);
        return all || Guards(Force, side, Data) ? head : new Withdrawal(side, TooWeak(Force, side, Data), LosingPercent, head);
    }

    /// <summary>The ships of this side, by number, that only leave: all of them when their fleets are set to or they are far too weak, else those of the fleets that are. rule: m7-campaign-battles §Who runs</summary>
    private ImmutableSortedSet<int> Leaving(int side)
    {
        bool runs = Force.Leaves[side] || Scene.Runs == side || TooWeak(Force, side, Data);
        return Enumerable.Range(0, _ships.Length).Where(i => (int)_ships[i].Side == side && (runs || _ships[i].Elusive)).ToImmutableSortedSet();
    }

    /// <summary>This side is far too weak and runs at once, whoever leads it but a player. In a chase the hunted do as <see cref="HuntedEnemy"/> has it. rule: m7-campaign-battles §Who runs</summary>
    internal static bool TooWeak(CampaignForce force, int side, SpaceData data)
    {
        long Side(int s) => Flying(force, s, data).Sum(u => Worth(u, data));
        return force.Hunted != side && !Guards(force, side, data) && Side(side) * 100 < Side(1 - side) * RunsPercent;
    }
    /// <summary>Its harvester is there and falls when nobody of these stays: they never run. Admiral, 2026-12-26. rule: m7-campaign-battles §Who runs, §The harvester</summary>
    private static bool Guards(CampaignForce force, int side, SpaceData data) => Of(force, side, true).Any(u => !data.Has(u.Class.Name));

    /// <summary>Without a player this side does not fight here at all: it is too weak, unarmed, or set to leave, and runs from the first second. Not said of a chase. rule: m7-campaign-battles §Who runs</summary>
    public bool RunsAtOnce(int side) => Scene.HotSide != side && _ships.Any(u => (int)u.Side == side) && Leaving(side).Count == _ships.Count(u => (int)u.Side == side);

    /// <summary>One side has no ship here, only squadrons that hunt ships that nobody covers. rule: m7-campaign-battles §What is a battle</summary>
    public bool SquadronsOnly => Enumerable.Range(0, 2).Any(side => _ships.All(s => (int)s.Side != side));

    /// <summary>Two computer admirals of the same grade fight it to its end; leaves: the side that only wants to get away, -1 = none. rule: m7-campaign-battles §Who computes</summary>
    public SpaceBattle Fight(AdmiralGrade grade, int leaves = -1) => Finish(Battle(), grade, leaves);
    /// <summary>The same from where a battle of this scene stands now: its player has gone.</summary>
    public SpaceBattle Finish(SpaceBattle b, AdmiralGrade grade, int leaves = -1)
    {
        var heads = new[] { Admiral(0, grade, leaves == 0), Admiral(1, grade, leaves == 1) };
        while (b.Result == null)
        {
            b.Step();
            for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
        }
        return b;
    }

    /// <summary>Ready for its first tick.</summary>
    public SpaceBattle Battle(bool log = false, bool events = false) => SpaceBattle.Create(Scene, Data, Dice, log, events);

    // ---- what comes out. rule: m7-campaign-battles §What comes out

    /// <summary>It is fought at the place of its system, not at the one where there is room for everybody.</summary>
    private bool Home => Scene.Name == _places.At(Force.System, Force.Shipyard).Id;

    /// <summary>What the campaign takes from a battle of this scene that is over.</summary>
    public CampaignOutcome Outcome(SpaceBattle ended)
    {
        int end = (ended.Result ?? throw new InvalidOperationException("The battle is not over.")).Tick / TicksPerSecond;
        return Outcome(end, ended.Result.Winner, i => new Ended(ended.Ships[i]), i => ended.Fighters[i].Fate == ShipFate.Destroyed ? ended.Fighters[i].Tally.GoneAt / TicksPerSecond : -1,
            Home ? ended.Wrecks.Select(w => w.ToString()) : Enumerable.Empty<string>()); // what lies in The Shallows because there was no room at home is nothing that this system remembers
    }

    /// <summary>A ship after the battle; GoneAt in seconds; Leaves: it was told to.</summary>
    private readonly record struct Ended(SpaceClass Class, ShipFate Fate, long Hull, ImmutableArray<int> Hits, int GoneAt, bool Leaves)
    {
        public Ended(SpaceShip s) : this(s.Class, s.Fate, s.Hull, Enumerable.Range(0, KnownHits).Select(i => s.Hits((SpaceSystem)i)).ToImmutableArray(), s.Tally.GoneAt / TicksPerSecond, s.Order?.Kind == SpaceOrderKind.Retreat) { }
    }

    /// <summary>The same for whoever played it: how long it took, what became of each ship, and in which second each squadron was lost, -1 = it lives.</summary>
    private CampaignOutcome Outcome(int end, int winner, Func<int, Ended> ship, Func<int, int> squadron, IEnumerable<string> wrecks)
    {
        var after = new SortedDictionary<int, UnitAfter>();
        for (int i = 0; i < _ships.Length; i++) if (ship(i) is { Fate: not ShipFate.Waiting } then) after[_ships[i].ObjectId] = Ship(_ships[i], then, end, winner < 0);
        // the ships that did not come out of the Deep do as the others: where all of those are gone, they are gone too, unless nobody got away; and whoever is to leave leaves. Those that a field kept out while
        // the enemy destroyed all the others flee, if they can: else it would be the same battle again the next day. rule: m7-campaign-battles §More than eight; m7-space-battle §21.6
        var came = _ships.Where(s => after.ContainsKey(s.ObjectId)).Select(s => (s.Side, After: after[s.ObjectId])).ToList();
        foreach (var u in Force.Units.Where(u => u.IsCapital && Data.Has(u.Class.Name) && !after.ContainsKey(u.ObjectId)))
        {
            var own = came.Where(s => s.Side == u.Side).Select(s => s.After).ToList();
            bool jumps = u.Hits[(int)SpaceSystem.Jump] < SpaceDamage.Broken, beaten = winner == 1 - (int)u.Side && !Force.Trapped[(int)u.Side];
            after[u.ObjectId] = Whole(u, u.Elusive && jumps || own.All(a => a.Loss != null || a.Left) && (own.Any(a => a.Left) || beaten && jumps), u.Carrier, end);
        }
        var lost = Enumerable.Range(0, _squadrons.Length).Where(i => squadron(i) >= 0).ToDictionary(i => _squadrons[i].ObjectId, squadron); // lookup only
        return Settled(Force, Data, after, lost, end) with { Wrecks = new ValueList<string>(wrecks.ToList()) };
    }

    /// <summary>
    /// The harvester without a guard: an enemy warship destroys it, there is nothing to fight about. Null when it is a battle, or nothing happens. rule: m7-campaign-battles §The harvester
    /// </summary>
    public static CampaignOutcome? Unguarded(CampaignForce force, SpaceData data) =>
        Enumerable.Range(0, 2).Any(side => Of(force, side, true).Any() && !Flying(force, side, data).Any() && Flying(force, 1 - side, data).Any(u => CanDestroyIt(data[u.Class.Name])))
            ? Settled(force, data, new SortedDictionary<int, UnitAfter>(force.Units.Where(u => u.IsCapital && data.Has(u.Class.Name)).ToDictionary(u => u.ObjectId, u => Whole(u, false, 0, 0))), new(), 0) : null;

    /// <summary>What becomes of those who depend on others, once it is known what became of the ships that fought: the harvester, and the squadrons.</summary>
    private static CampaignOutcome Settled(CampaignForce force, SpaceData data, SortedDictionary<int, UnitAfter> after, Dictionary<int, int> lost, int end)
    {
        // its guard decides over the harvester: when none of them stays, it is lost; one that had none is lost to whoever can destroy it. rule: m7-campaign-battles §The harvester
        bool Stands(BattleUnit harvester)
        {
            var guard = Flying(force, (int)harvester.Side, data).ToList();
            return guard.Count > 0 ? guard.Any(g => after[g.ObjectId] is { Loss: null, Left: false }) : !Flying(force, 1 - (int)harvester.Side, data).Any(u => CanDestroyIt(data[u.Class.Name]));
        }
        foreach (var u in force.Units.Where(u => u.IsCapital && !after.ContainsKey(u.ObjectId)).ToList())
            after[u.ObjectId] = Stands(u) ? Whole(u, false, 0, end) : Lost(u, UnitLossReason.Combat, end);
        var homeless = new List<BattleUnit>();
        var berths = new SortedDictionary<int, int>(); // free ones, by ship
        foreach (var u in force.Units.Where(u => u.IsCapital && after[u.ObjectId].Loss == null)) berths[u.ObjectId] = u.Class.FighterCapacity;
        foreach (var q in force.Units.Where(u => !u.IsCapital).OrderBy(u => u.ObjectId))
        {
            if (lost.TryGetValue(q.ObjectId, out int at)) after[q.ObjectId] = Lost(q, UnitLossReason.Combat, at);
            else if (q.Carrier == 0) after[q.ObjectId] = Whole(q, false, 0, end);
            else if (berths.ContainsKey(q.Carrier)) { berths[q.Carrier]--; after[q.ObjectId] = Whole(q, after[q.Carrier].Left, q.Carrier, end); }
            else homeless.Add(q);
        }
        // whose ship is lost: aboard another one, a ship that stays before one that left; else down to the planet, if it is theirs
        foreach (var q in homeless)
        {
            int to = berths.Where(b => b.Value > 0 && force.Units.Any(u => u.ObjectId == b.Key && u.Side == q.Side)).OrderBy(b => after[b.Key].Left).ThenBy(b => b.Key).Select(b => b.Key).FirstOrDefault();
            if (to != 0) { berths[to]--; after[q.ObjectId] = Whole(q, after[to].Left, to, end); }
            else after[q.ObjectId] = force.Owner == (int)q.Side ? Whole(q, false, 0, end) : Lost(q, UnitLossReason.NoBerth, end);
        }
        return new CampaignOutcome(end, new ValueList<UnitAfter>(after.Values.ToList()));
    }

    private UnitAfter Ship(BattleUnit u, Ended s, int end, bool drawn)
    {
        if (s.Fate == ShipFate.Destroyed) return Lost(u, UnitLossReason.Combat, s.GoneAt);
        bool trapped = Force.Trapped[(int)u.Side], jumps = s.Hits[(int)SpaceSystem.Jump] < SpaceDamage.Broken;
        // its side has lost and it could do nothing any more: it got away, but only with a jump drive that works and somewhere to go. The table calls that leaving too
        if (s.Fate is ShipFate.GotAway or ShipFate.Left && !jumps) return Lost(u, trapped ? UnitLossReason.Combat : UnitLossReason.NoHyperdrive, end);
        var hits = Enumerable.Range(0, u.Hits.Length).Select(i => i >= KnownHits || trapped && i == (int)SpaceSystem.Jump ? u.Hits[i] : s.Hits[i]).ToList();
        // half a point rounds up, and whoever lives has one
        int hull = (int)Math.Clamp((s.Hull * (long)u.HullMax * 2 + s.Class.HullMilli) / (2 * s.Class.HullMilli), 1, (long)u.HullMax);
        // a battle that ends because nobody can hurt anybody does not keep whoever was on the way out: the ship would be in the same battle the next day
        bool onItsWay = drawn && s.Fate == ShipFate.OnField && s.Leaves && jumps && !trapped;
        return new UnitAfter(u.ObjectId, hull, new ValueList<int>(hits), s.Fate is ShipFate.Left or ShipFate.GotAway || onItsWay, 0, null, s.Fate == ShipFate.Left ? s.GoneAt : end);
    }

    private static UnitAfter Whole(BattleUnit u, bool left, int carrier, int end) => new(u.ObjectId, (int)u.Hull, new ValueList<int>(u.IsCapital ? u.Hits.ToList() : new List<int>()), left, carrier, null, end);
    private static UnitAfter Lost(BattleUnit u, UnitLossReason why, int second) => new(u.ObjectId, 0, new ValueList<int>(new List<int>()), false, 0, why, second);
}

/// <summary>These ships of a side leave at once, by the shortest way that does not lie past an enemy; the rest fights as its own head tells it. rule: m7-campaign-battles §Who runs</summary>
internal sealed class LeavingShips(int side, ImmutableSortedSet<int> ships, ISpaceCommander fights) : ISpaceCommander
{
    private const int ThinkTicks = 10; // rule: m7-space-battle §18

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = new List<SpaceOrder>();
        // who cannot leave any more fights on with the others
        var gone = v.Ships.Where(s => s.Side == side && ships.Contains(s.Id) && s.CannotLeave == null).ToList();
        if (v.Tick % ThinkTicks == 1) foreach (var s in gone) if (s.Order?.Kind != SpaceOrderKind.Retreat) orders.Add(SimpleEnemy.Away(v, s));
        orders.AddRange(fights.Think(v).Where(o => gone.All(s => s.Id != o.Ship)));
        return orders;
    }
}
