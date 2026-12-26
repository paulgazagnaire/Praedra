using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Ships;

namespace Praedra.Core.SpaceBattle;

/// <summary>The setting "Ask me before a battle". rule: m7-campaign-battles §When the player is asked</summary>
public enum AskBefore { Always, WhenItMatters, Never }

/// <summary>Why a battle is worth the player's time; the first one that is true. rule: m7-campaign-battles §When the player is asked</summary>
public enum BattleMatters { Chase, Leader, Seat, Harvester, CanSaveSomething, Fair, Unknown }

/// <summary>What the campaign knows about a system that the field does not, for one side. rule: m7-campaign-battles §What the card says</summary>
/// <param name="Ships">Ships of the enemy that this side has seen there, by class; that may be long ago. Only for whoever comes to them.</param>
/// <param name="Squadrons">Squadrons of the enemy that it has seen there, by class.</param>
/// <param name="Leader">A leader of this side is with its fleets there.</param>
/// <param name="Seat">It is the capital of this side, or its headquarters are there.</param>
public sealed record CampaignKnows(IReadOnlyDictionary<string, int> Ships, IReadOnlyDictionary<string, int> Squadrons, bool Leader, bool Seat)
{
    public static readonly CampaignKnows Nothing = new(ImmutableSortedDictionary<string, int>.Empty, ImmutableSortedDictionary<string, int>.Empty, false, false);
    /// <summary>The day of the picture those ships are from; null = it has none.</summary>
    public int? Day { get; init; }
}

/// <summary>How one battle of the forecast ended for the side that asks. rule: m7-campaign-battles §What the card says</summary>
/// <param name="Points">2 = its Admiral won, 1 = nobody did, 0 = the other.</param>
/// <param name="Killed">Ships of the enemy that were destroyed.</param>
/// <param name="Lost">Its own ships that were destroyed.</param>
public sealed record CampaignTrial(int Points, int Killed, int Lost);

/// <summary>What the battles of <see cref="CampaignBrief.Play"/> come to. rule: m7-campaign-battles §What the card says</summary>
/// <param name="WinsOfTen">"Your Admiral wins about 6 of 10": 0 = it hardly ever wins, 10 = nearly always.</param>
/// <param name="Killed">So many of theirs it destroys, on average. In a chase: how many the hunter is likely to catch.</param>
/// <param name="Lost">So many of its own it loses, on average.</param>
public sealed record CampaignForecast(int WinsOfTen, int Killed, int Lost)
{
    private const int Win = 2, Ten = 10;

    /// <summary>Null when nothing was played.</summary>
    public static CampaignForecast? Of(IReadOnlyCollection<CampaignTrial> played)
    {
        if (played.Count == 0) return null;
        int Mean(int sum, int of) => (2 * sum + of) / (2 * of); // to the nearest, a half goes up
        return new CampaignForecast(Mean(played.Sum(t => t.Points) * Ten, Win * played.Count), Mean(played.Sum(t => t.Killed), played.Count), Mean(played.Sum(t => t.Lost), played.Count));
    }
}

/// <summary>
/// All that the card before a battle of the campaign can say to one side, and whether it is asked at all. No words: those are the screen's. Nothing in it tells what this side cannot know.
/// rule: m7-campaign-battles §What the card says
/// </summary>
public sealed class CampaignBrief
{
    private const int FairPercent = 40;  // the weaker side is worth at least two fifths of the stronger. rule: m7-campaign-battles §When the player is asked
    private const int FairShips = 2;
    private const ulong OtherDice = 7919; // far enough from the number of the battle itself, and from the next one

    private readonly CampaignPlaces _places;
    private readonly CampaignForce _believed;
    private readonly int _side;

    private CampaignBrief(CampaignFight fight, CampaignPlaces places, CampaignForce believed, int side) { Fight = fight; _places = places; _believed = believed; _side = side; }

    public CampaignFight Fight { get; }
    /// <summary>The ships of this side that start, strongest first, and those that wait in the Deep, the next one first.</summary>
    public required IReadOnlyList<BattleUnit> Own { get; init; }
    public required IReadOnlyList<BattleUnit> Waiting { get; init; }
    /// <summary>
    /// The ships of the enemy as this side knows them, strongest first. Who is come upon sees all that come out of the Deep, but not how many wait there. Who comes to others knows only what it has seen there before,
    /// and all of that, also more than eight.
    /// </summary>
    public required IReadOnlyList<BattleUnit> Theirs { get; init; }
    /// <summary>It comes to them, and what it knows of them is what it saw there before.</summary>
    public required bool Blind { get; init; }
    /// <summary>The day it saw them there; null = it never did, or it sees them now.</summary>
    public int? SeenDay { get; private init; }
    /// <summary>The side that has nothing to hurt the enemy with, comes out right beside them and can only run; -1 = nobody. Of an enemy it has not seen for a while: as it imagines it. rule: m7-campaign-battles §Alone among enemies</summary>
    public int Runs { get; private init; } = -1;
    /// <summary>What it knows of them is so much weaker that they will probably run at once instead of fighting; never where nowhere is left to run to. A guess of this side, not a promise. rule: m7-campaign-battles §Who runs, §What the card says</summary>
    public bool TheyRun { get; private init; }
    /// <summary>Its own Admiral would run at once: it is far too weak. rule: m7-campaign-battles §Who runs</summary>
    public bool AdmiralRuns { get; private init; }
    /// <summary>The own ship that starts and can keep others from jumping away, by its field before one with a beam, dearest first; null when none can. One that waits in the Deep comes only when a ship is lost: too late for them. rule: m7-campaign-battles §When the player is asked</summary>
    public BattleUnit? Holder { get; private init; }
    /// <summary>The side that is hunted down here; -1 = nobody.</summary>
    public int Hunted => Fight.Force.Hunted;
    public bool HasAdmiral => Fight.Force.Leadership[_side] >= 0;
    /// <summary>The enemy's Admiral is known to whoever knows the enemy's ships.</summary>
    public bool? EnemyHasAdmiral => Blind ? null : Fight.Force.Leadership[1 - _side] >= 0;
    /// <summary>Null: not worth the player's time.</summary>
    public BattleMatters? Matters { get; private init; }

    /// <summary>So many battles make a forecast. DEFAULT. rule: m7-campaign-battles §What the card says</summary>
    public const int Plays = 10;

    /// <summary>
    /// One battle of the forecast: the real battle between the two real admirals, against the enemies this side knows of, with other dice than the one that is about to be fought. Null when it knows of no
    /// enemy. It takes as long as a battle that nobody looks at (2 s, some 27) and touches nothing, so the screen plays them side by side in the background. rule: m7-campaign-battles §What the card says
    /// </summary>
    public CampaignTrial? Play(int nth, AdmiralGrade grade)
    {
        if (Theirs.Count == 0 || Own.Count == 0) return null;
        var ended = CampaignFight.Of(_believed with { Seed = Fight.Force.Seed + OtherDice + (ulong)nth }, _places).Fight(grade);
        int Lost(int side) => ended.Ships.Count(s => s.Side == side && s.Fate == ShipFate.Destroyed);
        return new CampaignTrial(ended.Result!.Winner is var w && w == _side ? 2 : w < 0 ? 1 : 0, Lost(1 - _side), Lost(_side));
    }

    /// <summary>Is the player asked, with this setting? rule: m7-campaign-battles §When the player is asked</summary>
    public bool Asked(AskBefore setting) => !Fight.SquadronsOnly && !Fight.Harmless && (setting == AskBefore.Always || setting == AskBefore.WhenItMatters && Matters != null);

    public static CampaignBrief Of(CampaignFight fight, CampaignPlaces places, Side of, CampaignKnows knows, Func<string, ShipClass?> classes)
    {
        int side = (int)of; var data = places.Data; var force = fight.Force;
        // whoever was there first is come upon; in a chase, and when both come, nobody is surprised
        bool blind = force.Hunted < 0 && force.Defender == 1 - side;
        var starts = Enumerable.Range(0, fight.Ships.Count).ToLookup(i => fight.Scene.Ships[i].Waits, i => fight.Ships[i]);
        var own = starts[false].Where(u => u.Side == of).ToList(); var waits = starts[true].Where(u => u.Side == of).ToList();
        var theirs = blind ? Seen(knows, 1 - side, classes) : starts[false].Where(u => u.Side != of).ToList();
        var ships = theirs.Where(u => u.IsCapital && data.Has(u.Class.Name)).OrderByDescending(u => CampaignFight.Worth(u, data)).ThenBy(u => u.Class.Name, StringComparer.Ordinal).ThenBy(u => u.ObjectId).ToList();
        // the battle as this side imagines it: its own ships as they are, and the others as it knows them
        var believed = force;
        if (blind) believed = force with { Units = force.Units.Where(u => u.Side == of).Concat(theirs).ToList(), Trapped = force.Trapped.SetItem(1 - side, false), Leaves = force.Leaves.SetItem(1 - side, false), Leadership = force.Leadership.SetItem(1 - side, -1) };
        else believed = force with { Units = force.Units.Where(u => u.Side == of || !starts[true].Contains(u) && !starts[true].Any(w => w.ObjectId == u.Carrier)).ToList() };
        bool TooWeak(int s) => ships.Count > 0 && own.Count > 0 && !force.Trapped[s] && CampaignFight.TooWeak(believed, s, data); bool theyRun = TooWeak(1 - side);
        int runs = !blind || fight.Scene.Runs == side ? fight.Scene.Runs : ships.Count > 0 && own.Count > 0 ? CampaignFight.Of(believed, places).Scene.Runs : -1;
        var holder = own.Where(u => data[u.Class.Name] is { HasField: true } or { HasBeam: true } && u.Hits[(int)SpaceSystem.HoldBeam] < SpaceDamage.Broken).OrderByDescending(u => data[u.Class.Name].HasField).FirstOrDefault();
        return new CampaignBrief(fight, places, believed, side)
        {
            Own = own, Waiting = waits, Theirs = ships, Blind = blind, SeenDay = blind && ships.Count > 0 ? knows.Day : null, Runs = runs, TheyRun = runs < 0 && theyRun, AdmiralRuns = runs < 0 && TooWeak(side),
            Holder = holder, Matters = Why(force, side, own, waits, ships, knows, holder == null && (theyRun || runs == 1 - side), data),
        };
    }

    private static BattleMatters? Why(CampaignForce force, int side, List<BattleUnit> own, List<BattleUnit> waits, List<BattleUnit> theirs, CampaignKnows knows, bool gone, SpaceData data)
    {
        if (force.Hunted >= 0) return BattleMatters.Chase; // ordered and waited for
        // they will be gone before anybody has fought: only for whoever can hold them. The report asks him whether he goes after them
        if (gone) return null;
        if (knows.Leader) return BattleMatters.Leader;
        if (knows.Seat) return BattleMatters.Seat;
        if (force.Units.Any(u => (int)u.Side == side && u.IsCapital && !data.Has(u.Class.Name))) return BattleMatters.Harvester;
        if (theirs.Count == 0) return BattleMatters.Unknown;
        long mine = own.Concat(waits).Sum(u => CampaignFight.Worth(u, data)), other = theirs.Sum(u => CampaignFight.Worth(u, data));
        if (mine < other && own.Concat(waits).Any(u => CampaignFight.IsTransport(data[u.Class.Name]) && !force.Trapped[side] && u.Hits[(int)SpaceSystem.Jump] < SpaceDamage.Broken)) return BattleMatters.CanSaveSomething;
        return own.Count >= FairShips && theirs.Count >= FairShips && Math.Min(mine, other) * 100 >= Math.Max(mine, other) * FairPercent ? BattleMatters.Fair : null;
    }

    /// <summary>Units for what was seen: whole, for nobody saw their damage; the squadrons aboard whoever has room for them. Their ids are below zero: they are nobody's.</summary>
    private static List<BattleUnit> Seen(CampaignKnows knows, int side, Func<string, ShipClass?> classes)
    {
        var all = new List<BattleUnit>();
        BattleUnit? Unit(string name, bool ship) => classes(name) is not { } c ? null
            : new BattleUnit { Index = all.Count, ObjectId = -1 - all.Count, Side = (Side)side, Class = c, IsCapital = ship, HullMax = ship ? c.Hull : 1, Hull = ship ? c.Hull : 1 };
        foreach (var (name, n) in knows.Ships.OrderBy(s => s.Key, StringComparer.Ordinal)) for (int i = 0; i < n; i++) if (Unit(name, true) is { } u) all.Add(u);
        var berths = all.SelectMany(u => Enumerable.Repeat(u.ObjectId, u.Class.FighterCapacity)).ToList(); int taken = 0;
        foreach (var (name, n) in knows.Squadrons.OrderBy(s => s.Key, StringComparer.Ordinal))
            for (int i = 0; i < n; i++) if (Unit(name, false) is { } u) { if (taken < berths.Count) u.Carrier = berths[taken++]; all.Add(u); }
        return all;
    }
}
