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
}

/// <summary>
/// The task of a battle: one side guards these ships until they have jumped, the other one came to stop them. Both sides know it. The battle ends with it. rule: m7-space-battle §31.7
/// </summary>
/// <param name="Side">The side that guards.</param>
/// <param name="Ships">The ships it is about, by id.</param>
/// <param name="Ready">The first tick in which their jump drives can count down: until then they have to be kept alive. Without it the convoy is gone before the enemy has come.</param>
public sealed partial record SpaceTask(SpaceTaskKind Kind, int Side, ImmutableArray<int> Ships, int Ready)
{
    /// <summary>
    /// The task of a row of <see cref="SpaceFight.File"/> for the ships of this scene: <c>escort: Bond+Bond II after 210 s</c>; null when there is none. All ships of these classes count.
    /// </summary>
    internal static SpaceTask? Of(string words, SpaceScene scene, SpaceData data, string name)
    {
        if (words.Length == 0) return null;
        var m = Escort().Match(words);
        if (!m.Success) throw new DataLoadException($"{SpaceFight.File}: '{name}' has the task '{words}'; known is 'escort: Class+Class after 210 s'.");
        var classes = m.Groups["ships"].Value.Split('+').Select(c => c.Trim()).ToArray();
        var ships = Enumerable.Range(0, scene.Ships.Length).Where(i => classes.Contains(scene.Ships[i].Class)).ToImmutableArray();
        if (classes.FirstOrDefault(c => !ships.Any(i => scene.Ships[i].Class == c)) is { } missing) throw new DataLoadException($"{SpaceFight.File}: '{name}' has no '{missing}' to escort.");
        int side = data[scene.Ships[ships[0]].Class].Side;
        if (ships.Any(i => data[scene.Ships[i].Class].Side != side)) throw new DataLoadException($"{SpaceFight.File}: '{name}' escorts ships of both sides.");
        return new SpaceTask(SpaceTaskKind.Escort, side, ships, int.Parse(m.Groups["s"].Value, NumberStyles.None, CultureInfo.InvariantCulture) * SecondTicks);
    }

    [GeneratedRegex(@"^escort: (?<ships>.+) after (?<s>[0-9]{1,4}) s$")]
    private static partial Regex Escort();

    private const int SecondTicks = 10; // rule: m7-space-battle §1.1

    /// <summary>How many of its ships are still on the field, and how many have got away.</summary>
    public (int There, int Away) Count(IReadOnlyList<SpaceShip> ships) =>
        (Ships.Count(i => ships[i].Fate == ShipFate.OnField), Ships.Count(i => ships[i].Fate is ShipFate.Left or ShipFate.GotAway));
}
