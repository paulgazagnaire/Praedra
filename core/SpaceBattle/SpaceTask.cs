using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>What a fight is about, when it is not about who holds the field. rule: m7-space-battle §31.7</summary>
public enum SpaceTaskKind
{
    /// <summary>One side brings some of its ships out of the battle alive, the other one stops them.</summary>
    Escort,
    /// <summary>One side comes for ships of the other that cannot get away, destroys them and gets home again. rule: m7-space-battle §31.8</summary>
    Raid,
    /// <summary>One side comes for a place of the ground: it wins when one of its big ships has stood there for so long without a break. rule: m7-space-battle §31.9</summary>
    Hold,
}

/// <summary>
/// The task of a battle: one side guards these ships until they have jumped, the other one came to stop them. Both sides know it. The battle ends with it. rule: m7-space-battle §31.7
/// </summary>
/// <param name="Side">The side that guards.</param>
/// <param name="Ships">The ships it is about, by id.</param>
/// <param name="Ready">The first tick in which their jump drives can count down: until then they have to be kept alive. Without it the convoy is gone before the enemy has come. In a raid: never. Hold: so many ticks one of them has to stand there.</param>
/// <param name="Home">Raid: the raiders have to bring so many percent of what they came with home, by cost. Else 0.</param>
public sealed partial record SpaceTask(SpaceTaskKind Kind, int Side, ImmutableArray<int> Ships, int Ready, int Home = 0)
{
    /// <summary>Hold: the place it is about. Else null.</summary>
    public GroundMark? Place { get; init; }

    /// <summary>Escort: every one of them has to get away, and the first one lost decides it (<c>escort all: Bond+Bond II after 270 s</c>); else one of them is enough. rule: m7-space-battle §31.7</summary>
    public bool All { get; init; }
    /// <summary>Hold: only one of them at a time counts: the flagship when it is there, else the first that came, and when that one is lost or leaves the strongest that stands there, from the beginning. The flagship takes over a count that has begun. Else each has a count of its own, side by side. rule: m7-space-battle §31.9</summary>
    public bool OneCount { get; init; }

    private const int NeverTicks = 100_000_000; // these ships lie in a dock: their drives are cold for longer than any battle lasts
    private const int SecondTicks = 10; // rule: m7-space-battle §1.1

    /// <summary>The mark of the place that a task is about (<c>hold: Tabularium for 60 s</c>), for a chart before there is a battle; null for any other task. rule: m7-space-battle §31.9</summary>
    public static GroundMark? Prize(string words, SpaceGround ground) =>
        Hold().Match(words) is { Success: true } h && ground.Marks.FirstOrDefault(k => k.Name == h.Groups["place"].Value) is { Name: not null } place ? place : null;

    /// <summary>
    /// The task of a row of <see cref="SpaceFight.File"/> for the ships of this scene: <c>escort: Bond+Bond II after 210 s</c>, <c>raid: Tender home 50</c>, <c>hold: Tabularium for 60 s</c>; null when there is none.
    /// All ships of these classes count.
    /// </summary>
    internal static SpaceTask? Of(string words, SpaceScene scene, SpaceData data, string name)
    {
        if (words.Length == 0) return null;
        if (Hold().Match(words) is { Success: true } h)
        {
            if (scene.Ground?.Marks.FirstOrDefault(k => k.Name == h.Groups["place"].Value) is not { Name: not null } place) throw new DataLoadException($"{SpaceFight.File}: '{name}' is about '{h.Groups["place"].Value}', and its place has no mark of that name.");
            if (scene.Attacker < 0) throw new DataLoadException($"{SpaceFight.File}: '{name}' is about a place, and nobody attacks it.");
            return new SpaceTask(SpaceTaskKind.Hold, 1 - scene.Attacker, ImmutableArray<int>.Empty, Number(h, "n") * SecondTicks) { Place = place, OneCount = h.Groups["one"].Success };
        }
        bool raid = words.StartsWith("raid:", StringComparison.Ordinal);
        var m = (raid ? Raid() : Escort()).Match(words);
        if (!m.Success) throw new DataLoadException($"{SpaceFight.File}: '{name}' has the task '{words}'; known are 'escort: Class+Class after 210 s', 'escort all: Class+Class after 210 s', 'raid: Class home 50' and 'hold: Place for 60 s', with ' one at a time' or without.");
        var classes = m.Groups["ships"].Value.Split('+').Select(c => c.Trim()).ToArray();
        var ships = Enumerable.Range(0, scene.Ships.Length).Where(i => classes.Contains(scene.Ships[i].Class)).ToImmutableArray();
        if (classes.FirstOrDefault(c => !ships.Any(i => scene.Ships[i].Class == c)) is { } missing) throw new DataLoadException($"{SpaceFight.File}: '{name}' has no '{missing}' for its task.");
        int side = data[scene.Ships[ships[0]].Class].Side;
        if (ships.Any(i => data[scene.Ships[i].Class].Side != side)) throw new DataLoadException($"{SpaceFight.File}: the task of '{name}' is about ships of both sides.");
        int n = Number(m, "n");
        return raid ? new SpaceTask(SpaceTaskKind.Raid, side, ships, NeverTicks, n) : new SpaceTask(SpaceTaskKind.Escort, side, ships, n * SecondTicks) { All = m.Groups["all"].Success };
    }

    private static int Number(Match m, string group) => int.Parse(m.Groups[group].Value, NumberStyles.None, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^hold: (?<place>.+) for (?<n>[1-9][0-9]{0,2}) s(?<one> one at a time)?$")]
    private static partial Regex Hold();

    [GeneratedRegex(@"^escort(?<all> all)?: (?<ships>.+) after (?<n>[0-9]{1,4}) s$")]
    private static partial Regex Escort();

    [GeneratedRegex(@"^raid: (?<ships>.+) home (?<n>[0-9]{1,2})$")]
    private static partial Regex Raid();

    /// <summary>This ship lies cold in its dock, and a raid has come for it: it leaves neither during the battle nor after it, for a chase. rule: m7-space-battle §31.8</summary>
    public bool Docks(int ship) => Kind == SpaceTaskKind.Raid && Ships.Contains(ship);

    /// <summary>This ship has to come home: it stays out of every order that a side gives to all its ships together. rule: m7-space-battle §19.6 (order 230)</summary>
    public bool BringsHome(int ship) => Kind == SpaceTaskKind.Escort && Ships.Contains(ship);

    /// <summary>How many of its ships are still on the field, and how many have got away.</summary>
    public (int There, int Away) Count(IReadOnlyList<SpaceShip> ships) =>
        (Ships.Count(i => ships[i].Fate == ShipFate.OnField), Ships.Count(i => ships[i].Fate is ShipFate.Left or ShipFate.GotAway));

    /// <summary>So many percent of what the raiders came with, by cost, are not destroyed. rule: m7-space-battle §31.8</summary>
    public int RaidersLeft(IReadOnlyList<SpaceShip> ships)
    {
        long Cost(bool all) => ships.Where(s => s.Side != Side && (all || s.Fate != ShipFate.Destroyed)).Sum(s => (long)s.Class.Cost);
        return (int)(Cost(false) * 100 / Math.Max(1, Cost(true)));
    }

    /// <summary>
    /// This ship can never leave any more: its engines are dead, or its jump drive is broken, and nobody mends either during a battle. Whoever came to stop it has done that, as long as one of them is still there. rule: m7-space-battle §31.7, §19.3
    /// </summary>
    private bool Stopped(IReadOnlyList<SpaceShip> ships, int ship) => Kind == SpaceTaskKind.Escort && ships[ship].Fate == ShipFate.OnField
        && (ships[ship].EnginesOut || ships[ship].Hits(SpaceSystem.Jump) >= SpaceDamage.Broken) && ships.Any(s => s.Side != Side && s.Fate == ShipFate.OnField);

    /// <summary>Who has won when it ends as things stand: the guard, unless all these ships are lost or stopped for good, and in a raid enough raiders are left as well; a place is lost only when it has been held to the end.</summary>
    public int Stands(IReadOnlyList<SpaceShip> ships) => Kind == SpaceTaskKind.Hold ? Over(ships) ? 1 - Side : Side :
        (All ? !Ships.Any(i => Lost(ships, i)) : Ships.Any(i => !Lost(ships, i))) || Kind == SpaceTaskKind.Raid && RaidersLeft(ships) < Home ? Side : 1 - Side;

    /// <summary>
    /// The battle ends in this tick: the last of its ships has jumped, is lost, or can never leave any more; in a raid, the last raider has gone home; or one of them has held the place for long enough. When the raiders are all destroyed, or everybody else is, it ends as any battle does.
    /// </summary>
    internal bool Over(IReadOnlyList<SpaceShip> ships) => Kind == SpaceTaskKind.Hold ? ships.Any(s => s.Holds >= Ready) : Kind == SpaceTaskKind.Raid
        ? ships.All(s => s.Side == Side || s.Gone) && ships.Any(s => s.Side != Side && s.Fate == ShipFate.Left)
        : All && Ships.Any(i => Lost(ships, i)) || Ships.All(i => ships[i].Fate != ShipFate.OnField || Stopped(ships, i));
    private bool Lost(IReadOnlyList<SpaceShip> ships, int ship) => ships[ship].Fate == ShipFate.Destroyed || Stopped(ships, ship);
}
