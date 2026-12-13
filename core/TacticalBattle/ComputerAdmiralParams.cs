using System.Reflection;
using Praedra.Core.Data;

namespace Praedra.Core.TacticalBattle;

/// <summary>
/// Every number of the computer admiral (Admiral's spec 10-computer-admiral-spec.md, drafts 1 and 2), with the sheet's value as the default. The data
/// file <c>data/design/tactical-admiral.csv</c> (key, value, tag, source) carries the same values; a test pins it. Times in ticks, ratios in percent.
/// rule: m7-battle-tactical §16.4
/// </summary>
public sealed record ComputerAdmiralParams
{
    public const string File = "tactical-admiral.csv";

    /// <summary>The admiral never parks on or moves through a row due to close within this many ticks (Admiral, QA-154). rule: §16.4.10</summary>
    public int CloseAvoidTicks { get; init; } = 300;
    /// <summary>A unit gets a new order at most once in this many ticks (3 s). rule: §16.4 (limits)</summary>
    public int OrderGapTicks { get; init; } = 30;
    /// <summary>Last-seen markers count in the read for this long (30 s). rule: §16.4 (read)</summary>
    public int MarkerMemoryTicks { get; init; } = 300;
    /// <summary>The share of a side's raw firepower whose ships must reach R for R to be the side's reach (50%). rule: §16.4 (read, draft 2 item 5)</summary>
    public int ReachSharePercent { get; init; } = 50;
    /// <summary>reachEdge at or above this: we out-range them; at or below minus this: they out-range us. rule: §16.4 (close)</summary>
    public int ReachEdgeTiles { get; init; } = 2;
    /// <summary>A defender's scouts go no further than this from its line. rule: §16.4 (find)</summary>
    public int DefenderScoutTiles { get; init; } = 8;
    /// <summary>Two rows from this many capital ships; rows this far apart. rule: §16.4 (bodies, draft 2 item 6)</summary>
    public int SecondRowMin { get; init; } = 6;
    public int RowGapTiles { get; init; } = 2;
    /// <summary>The longest the line waits to be in place before every ship attacks (30 s). rule: §16.4 (close: enter reach together)</summary>
    public int FormWaitTicks { get; init; } = 300;
    /// <summary>A defender springs when this many enemy capital ships, or half its seen ones, are within its reach. rule: §16.4 (close)</summary>
    public int SpringShips { get; init; } = 3;
    /// <summary>The focus is dropped after this long unseen (5 s). rule: §16.4 (fight)</summary>
    public int FocusLostTicks { get; init; } = 50;
    /// <summary>Interceptors attack enemy squadrons within this many tiles of the line. rule: §16.4 (fight)</summary>
    public int WingGuardTiles { get; init; } = 6;
    /// <summary>A wing under this share of its craft is recalled; launched again above the second. rule: §16.4 (fight)</summary>
    public int WingRecallPercent { get; init; } = 40;
    public int WingRelaunchPercent { get; init; } = 80;
    /// <summary>A ship under this hull share counts as crippled. rule: §16.4 (Collective leave a)</summary>
    public int CripplePercent { get; init; } = 30;

    /// <summary>Version 2: the Collective's leave layer (its character) on top of the shared fighting core; off = it fights to the floor like the
    /// Hand. rule: m7-battle-tactical §16.5.8 (Admiral on #609)</summary>
    public bool CollectiveCharacter { get; init; } = true;

    /// <summary>Version 2: the attacker's search route is drawn per battle (the Hand: centre HandCentreIn5 times in 5, else west or east; the
    /// Collective: west or east), so openings vary with the seed (spec 10 test 9, T92). rule: m7-battle-tactical §16.5.3</summary>
    public bool SeedRoutes { get; init; } = true;

    /// <summary>Version 2: a ship whose target stands inside its longest reach and outside the target's own stops there and fires (spec 10's
    /// "longer guns keep distance"): 0 never (the engine's Attack brings the strongest side's whole broadside into reach), 1 the Hand's style only,
    /// 2 both. DEFAULT 0 (rules lead, measured: the Hand +16 wins in 200 against the script on the fair matchup, but against "attack nearest"
    /// 173 to 85 on the main one and 184 to 171 on fair; the Collective loses by it everywhere).
    /// rule: §16.5.4</summary>
    public int HoldLongReach { get; init; } = 0;

    /// <summary>Version 2: how far west or east of the centre the drawn route's mid-field tile lies, in percent of half the field's radius
    /// (version 1: 100). rule: m7-battle-tactical §16.5.3</summary>
    public int RouteShiftPercent { get; init; } = 100;

    /// <summary>Version 2: how many lanes the drawn route chooses among (odd; 3 = west, centre, east), spaced evenly out to RouteShiftPercent.
    /// rule: m7-battle-tactical §16.5.2</summary>
    public int RouteLanes { get; init; } = 3;

    /// <summary>Version 2, the Collective's leave after a hit: 0 = when the strength ratio has dropped CollectiveHitDropPoints under its ratio at
    /// contact and is under CollectiveHitLeaveRatio (version 1's case a); above 0 = when the cost it has lost reaches this percent of the cost it
    /// has seen the enemy lose. rule: m7-battle-tactical §16.5.8</summary>
    public int CollectiveTradeTurnPercent { get; init; } = 100;
    /// <summary>Version 2, the Collective's hit must be worth the trip (Admiral on report 21: "a raid that kills a 14-cost escort is not a visible
    /// hit"): the hit counts only once the cost it has destroyed or crippled reaches this percent of the enemy cost it has seen; until then it
    /// fights on unless outmatched (ratio under CollectiveLeaveRatio). 0 = any hit counts. rule: m7-battle-tactical §16.5.8</summary>
    public int CollectiveHitMinPercent { get; init; } = 0;
    /// <summary>Version 2, the Collective's leave after a hit waits this long after its first shot (Admiral on the field-size sweep: the first
    /// exchange on a short approach should not decide the battle). 0 = no wait. rule: m7-battle-tactical §16.5.8</summary>
    public int CollectiveTradeGraceTicks { get; init; } = 0;
    /// <summary>With this little quiet left before its field closes, an attacker goes for a marker (60 s). rule: §16.4 (find)</summary>
    public int QuietGoTicks { get; init; } = 600;
    /// <summary>The Hand's admiral takes the centre route this many times in 5. rule: §16.4 (characters)</summary>
    public int HandCentreIn5 { get; init; } = 3;
    /// <summary>Interdiction fields go on from the first sighting at this ratio or more: the Hand, the Collective. rule: §16.4 (characters)</summary>
    public int HandInterdictRatio { get; init; } = 90;
    public int CollectiveInterdictRatio { get; init; } = 150;
    /// <summary>The Hand leaves under this ratio (or with its flagship and half its line gone). rule: §16.4 (characters)</summary>
    public int HandLeaveRatio { get; init; } = 35;
    /// <summary>The Hand's rearguard (switch, DEFAULT on; Admiral, Step 6 B2): when the Hand breaks off, an armed ship that cannot get out stays
    /// and fights, its strongest side to the nearest enemy: no working hyperdrive, or no working engines (the low-hull clause was deleted by the
    /// Admiral: it cost escapes and bought nothing). A ship already on its way out keeps going. rule: §16.4.11</summary>
    public bool HandRearguard { get; init; } = true;
    /// <summary>Unarmed hulls stand off behind the line (switch, DEFAULT on; Admiral, Step 6.2): a ship born with no weapon (a troop or cargo
    /// ship) holds no line slot and stands behind the line's centre outside the enemy's reach. rule: §16.4.12</summary>
    public bool UnarmedStandOff { get; init; } = true;
    /// <summary>The Collective leaves (a) after a kill or cripple under the first ratio, (b) under the second whatever happened, (c) this long after
    /// the first shot under the third; it stays at the third or more. rule: §16.4 (characters)</summary>
    public int CollectiveHitLeaveRatio { get; init; } = 110;
    /// <summary>Case (a) also needs the ratio this many points under its ratio when the shooting started: it leaves when the trade turns, not after
    /// the first scratch (Admiral on #585: DEFAULT 15; 0 = any hit). rule: §16.4 (characters)</summary>
    public int CollectiveHitDropPoints { get; init; } = 15;
    public int CollectiveLeaveRatio { get; init; } = 60;
    public int CollectiveLateTicks { get; init; } = 2400;
    public int CollectiveStayRatio { get; init; } = 130;

    /// <summary>Version 2, the Collective's character: the trade has turned only when the cost it has lost exceeds the cost it has seen the enemy
    /// lose by more than this percent of its own starting cost; with it on, a hit side under CollectiveLeaveRatio leaves at once (0 = off: any
    /// deficit turns it). rule: m7-battle-tactical §16.5.8 (Admiral on report 23)</summary>
    public int CollectiveTradeMarginPercent { get; init; } = 0;
    /// <summary>Version 2, the Collective's character: once fire has been exchanged it does not leave under HandLeaveRatio until it has lost a
    /// capital ship; refusing battle happens before the first shot or not at all (Admiral 2026-12-13: a First battle where the Collective leaves
    /// unhurt half the time is the fleeing AI the Steam data punishes). Admiral DEFAULT on (2026-12-13, report 23 appendix E). rule: m7-battle-tactical §16.5.8</summary>
    public bool CollectiveStaysOnceFired { get; init; } = true;
    /// <summary>A floor under the floor for CollectiveStaysOnceFired: past this many ticks after the first shot the Beaten leave is open again,
    /// lost ship or not (0 = no limit). Measured lever (Ponytail on #609: a hopeless Collective otherwise waits to lose a ship). rule: §16.5.8</summary>
    public int CollectiveStayMaxTicks { get; init; } = 0;
    /// <summary>A floor under CollectiveStaysOnceFired measured by strength, not time (Admiral on #609 follow-up): once fired it still leaves at
    /// once as Beaten when its read falls under this ratio, a fleet it has no business fighting (0 = never). Admiral DEFAULT 25 (2026-12-13: the
    /// highest of 15-35 that keeps the First battle marks; report 23 appendix E5). rule: §16.5.8</summary>
    public int CollectiveStayBreakRatio { get; init; } = 25;
    /// <summary>Hit first, then leave (Paul's wording; Admiral on the QA r362 mirrors): after a kill or cripple that puts the Collective ahead in
    /// cost traded (enemy cost seen lost minus own cost lost) by at least this percent of the enemy's starting cost as seen, it leaves, once and
    /// completely, the notice naming the hit (0 = off: it leaves only when the trade turns against it). DEFAULT 0 while measured. rule: §16.5.8</summary>
    public int CollectiveLeadLeavePercent { get; init; } = 0;
    /// <summary>Covered withdrawal (Admiral on report 23 appendix G: two thirds of the Collective's losses come after its leave order): on the leave
    /// decision its hurt ships (hull under CoverHurtPercent) and slow ones (below the fleet's fastest) go first; the healthy fast ones keep
    /// fighting until every goer is within CoverJumpWaitTicks of jumping, gone or unable to get out, or CoverMaxTicks have passed, then go
    /// themselves. Off = everyone goes at once. DEFAULT off while measured. rule: §16.5.8</summary>
    public bool CollectiveCoverWithdrawal { get; init; } = false;
    public int CoverHurtPercent { get; init; } = 75;
    public int CoverJumpWaitTicks { get; init; } = 50;
    public int CoverMaxTicks { get; init; } = 600;
    /// <summary>Leave behind debris (the cheap variant of the covered withdrawal): every ship takes the nearest edge away from the enemy whose line
    /// to the enemy's mean crosses known debris, when its path is no more than this percent longer than the plain nearest edge away (0 = off).
    /// DEFAULT off while measured. rule: §16.5.8</summary>
    public int LeaveBehindDebrisPercent { get; init; } = 0;
    /// <summary>The trade read on capital ships only (Admiral on appendix G, candidate b): own and enemy losses count only ships destroyed or
    /// crippled (under CripplePercent), not hull scratches. DEFAULT off while measured. rule: §16.5.8</summary>
    public bool CollectiveTradeShipsOnly { get; init; } = false;
    /// <summary>Finish the cripple (Admiral on report 23 H2): before an exit after the first shot, if a crippled enemy capital ship is within reach
    /// of its line, the Collective fights it until it dies or this long has passed, then leaves as decided; not under CollectiveStayBreakRatio
    /// (0 = off). Admiral DEFAULT 150 (2026-12-13, report 23 H3: the smaller of 150 and 250; the Rake mirror lead halves, no seat loses more
    /// than 5 points). rule: §16.5.8</summary>
    public int CollectiveFinishTicks { get; init; } = 150;
    /// <summary>Version 2's fleet target is kept this long after it was last seen (10 s, the script's focus memory). rule: §16.4.5</summary>
    public int TargetMemoryTicks { get; init; } = 100;
    /// <summary>Version 2's fleet target changes only for a kill at most this share of the current one's time (70%: 30% quicker). rule: §16.4.5</summary>
    public int RetargetPercent { get; init; } = 70;
    /// <summary>Version 2's blind advance moves in bounds of this many tiles (the script's 4). rule: §16.4.4</summary>
    public int BoundTiles { get; init; } = 4;
    /// <summary>Version 2's defender takes version 1's hold position at deployment (switch; Step 7 measures it). rule: §16.4.3</summary>
    public bool DefenderHoldPosition { get; init; }
    /// <summary>Version 2: a free Hold-beam ship holds the best enemy it may hold once the line engages, and the line kills it (switch; Step 7
    /// add-on a). rule: §16.4.6</summary>
    public bool OffensivePin { get; init; }
    /// <summary>Version 2: with no enemy squadron near our capital ships, the wings go for the biggest enemy capital ship (switch; Step 7 add-on b).
    /// rule: §16.4.9</summary>
    public bool WingsOnBiggest { get; init; }
    /// <summary>Version 2: squadrons handled as the script does, a wing as one body on the threat nearest its lead squadron (switch; Admiral on
    /// report 21, fair Hand seat dissection, report 22). rule: §16.5.5</summary>
    public bool WingsAsWings { get; init; }
    /// <summary>Version 2: a capital ship whose class hull + shield is under this percent of its side's mean stands back with the unarmed hulls
    /// while a sturdier ship holds the line (0 = off; report 23 dissection). rule: §16.5.9</summary>
    public int FragileBackPercent { get; init; } = 0;

    /// <summary>A line ship does not come into its reach of the target more than this many ticks before the line's slowest ship; it waits
    /// unless an enemy has it in reach (0 = off). rule: §16.5.9 (report 23)</summary>
    public int EnterTogetherTicks { get; init; } = 0;
    /// <summary>Version 2's target rule: 0 quickest kill in reach (v3w), 1 the script's focus, 2 the script's score re-ranked, 3 value rate,
    /// 4 the script's score in reach else the nearest, 5 rule 2 when stronger else 0, 6 cost destroyed per second in reach (report 23)
    /// (Step 7 measures them). rule: §16.5</summary>
    public int TargetRule { get; init; }
    /// <summary>A defender picks its hold position among this many best by its generator. rule: §16.4 (deploy)</summary>
    public int DeployChoices { get; init; } = 3;

    /// <summary>Reads <see cref="File"/>: every key must name a property, every property must have a row.</summary>
    public static ComputerAdmiralParams Load(string designDir)
    {
        var t = CsvTable.Load(Path.Combine(designDir, File));
        t.Require("key", "value", "tag", "source");
        var p = new ComputerAdmiralParams();
        var props = Props();
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            string key = t.Get(r, "key").Trim();
            var prop = props.FirstOrDefault(x => x.Name == key) ?? throw new DataLoadException($"{t.Where(r)}: unknown key '{key}'.");
            if (!seen.Add(key)) throw new DataLoadException($"{t.Where(r)}: key '{key}' twice.");
            if (t.Get(r, "tag").Trim().Length == 0) throw new DataLoadException($"{t.Where(r)}: '{key}' has no tag.");
            string v = t.Get(r, "value").Trim();
            object val = prop.PropertyType == typeof(bool)
                ? v switch { "on" or "true" or "1" => true, "off" or "false" or "0" => false, _ => throw new DataLoadException($"{t.Where(r)}: '{key}' must be on or off.") }
                : int.TryParse(v, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var i) ? i
                : throw new DataLoadException($"{t.Where(r)}: '{key}' must be a whole number.");
            var copy = p with { };
            prop.SetValue(copy, val);
            p = copy;
        }
        foreach (var prop in props) if (!seen.Contains(prop.Name)) throw new DataLoadException($"{File}: no row for '{prop.Name}'.");
        return p;
    }

    public static IReadOnlyList<PropertyInfo> Props() => typeof(ComputerAdmiralParams).GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(x => x.CanWrite && (x.PropertyType == typeof(int) || x.PropertyType == typeof(bool))).OrderBy(x => x.Name, StringComparer.Ordinal).ToList();
}
