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
}

/// <summary>
/// The task of a battle: one side guards these ships until they have jumped, the other one came to stop them. Both sides know it. The battle ends with it. rule: m7-space-battle §31.7
/// </summary>
/// <param name="Side">The side that guards.</param>
/// <param name="Ships">The ships it is about, by id.</param>
/// <param name="Ready">The first tick in which their jump drives can count down: until then they have to be kept alive. Without it the convoy is gone before the enemy has come. In a raid: never.</param>
/// <param name="Home">Raid: the raiders have to bring so many percent of what they came with home, by cost. Else 0.</param>
public sealed partial record SpaceTask(SpaceTaskKind Kind, int Side, ImmutableArray<int> Ships, int Ready, int Home = 0)
{
    private const int NeverTicks = 100_000_000; // these ships lie in a dock: their drives are cold for longer than any battle lasts
    private const int SecondTicks = 10; // rule: m7-space-battle §1.1

    /// <summary>
    /// The task of a row of <see cref="SpaceFight.File"/> for the ships of this scene: <c>escort: Bond+Bond II after 210 s</c>, <c>escort: Homeward</c>, <c>raid: Tender home 50</c>; null when there
    /// is none. All ships of these classes count.
    /// </summary>
    internal static SpaceTask? Of(string words, SpaceScene scene, SpaceData data, string name)
    {
        if (words.Length == 0) return null;
        bool raid = words.StartsWith("raid:", StringComparison.Ordinal);
        var m = (raid ? Raid() : Escort()).Match(words);
        if (!m.Success) throw new DataLoadException($"{SpaceFight.File}: '{name}' has the task '{words}'; known are 'escort: Class+Class after 210 s' and 'raid: Class home 50'.");
        var classes = m.Groups["ships"].Value.Split('+').Select(c => c.Trim()).ToArray();
        var ships = Enumerable.Range(0, scene.Ships.Length).Where(i => classes.Contains(scene.Ships[i].Class)).ToImmutableArray();
        if (classes.FirstOrDefault(c => !ships.Any(i => scene.Ships[i].Class == c)) is { } missing) throw new DataLoadException($"{SpaceFight.File}: '{name}' has no '{missing}' for its task.");
        int side = data[scene.Ships[ships[0]].Class].Side;
        if (ships.Any(i => data[scene.Ships[i].Class].Side != side)) throw new DataLoadException($"{SpaceFight.File}: the task of '{name}' is about ships of both sides.");
        int n = m.Groups["n"].Success ? int.Parse(m.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture) : 0;
        return raid ? new SpaceTask(SpaceTaskKind.Raid, side, ships, NeverTicks, n) : new SpaceTask(SpaceTaskKind.Escort, side, ships, n * SecondTicks);
    }

    [GeneratedRegex(@"^escort: (?<ships>.+?)( after (?<n>[0-9]{1,4}) s)?$")]
    private static partial Regex Escort();

    [GeneratedRegex(@"^raid: (?<ships>.+) home (?<n>[0-9]{1,2})$")]
    private static partial Regex Raid();

    /// <summary>How many of its ships are still on the field, and how many have got away.</summary>
    public (int There, int Away) Count(IReadOnlyList<SpaceShip> ships) =>
        (Ships.Count(i => ships[i].Fate == ShipFate.OnField), Ships.Count(i => ships[i].Fate is ShipFate.Left or ShipFate.GotAway));

    /// <summary>So many percent of what the raiders came with, by cost, are not destroyed. rule: m7-space-battle §31.8</summary>
    public int RaidersLeft(IReadOnlyList<SpaceShip> ships)
    {
        long Cost(bool all) => ships.Where(s => s.Side != Side && (all || s.Fate != ShipFate.Destroyed)).Sum(s => (long)s.Class.Cost);
        return (int)(Cost(false) * 100 / Math.Max(1, Cost(true)));
    }

    /// <summary>Who has won when it ends as things stand: the guard, unless all these ships are lost, and in a raid enough raiders are left as well.</summary>
    public int Stands(IReadOnlyList<SpaceShip> ships) =>
        Ships.Any(i => ships[i].Fate != ShipFate.Destroyed) || Kind == SpaceTaskKind.Raid && RaidersLeft(ships) < Home ? Side : 1 - Side;

    /// <summary>
    /// The battle ends in this tick: the last of its ships has jumped or is lost; in a raid, the last raider has gone home. When the raiders are all destroyed, or everybody else is, it ends as any battle does.
    /// </summary>
    internal bool Over(IReadOnlyList<SpaceShip> ships) => Kind == SpaceTaskKind.Raid
        ? ships.All(s => s.Side == Side || s.Gone) && ships.Any(s => s.Side != Side && s.Fate == ShipFate.Left)
        : Ships.All(i => ships[i].Fate != ShipFate.OnField);
}
