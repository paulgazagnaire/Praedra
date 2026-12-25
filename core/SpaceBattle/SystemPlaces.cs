using System.Collections.Immutable;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>Where a battle at a system is fought: the place's id, and how it is turned there, see <see cref="SpaceGround.Turned"/>.</summary>
public readonly record struct SystemPlace(string Place, int Turned, bool Mirrored)
{
    public SpaceGround Ground(string designDir) => SpaceGround.Load(designDir, Place).Turned(Turned, Mirrored);

    /// <summary>
    /// The same place for whoever attacks here. The list says how the defender sees it, and a player always stands at the near edge, start 0: when he attacks, the place is turned another half round.
    /// rule: 78-the-campaign-fights §The rules 11
    /// </summary>
    public SystemPlace FromTheOtherSide() => this with { Turned = (Turned + 180) % 360 };
}

/// <summary>
/// Which place each system of the galaxy has, always the same one. A world whose defender holds an Orbital Shipyard is The Yard as long as he does; whoever starts the battle decides that, here stands
/// the place without a yard. rule: 78-the-campaign-fights §The rules 10
/// </summary>
public static class SystemPlaces
{
    public const string FileName = "system-battle-place.csv";

    public static ImmutableSortedDictionary<string, SystemPlace> Load(string designDir) => Load(CsvTable.Load(Path.Combine(designDir, FileName)));

    internal static ImmutableSortedDictionary<string, SystemPlace> Load(CsvTable t)
    {
        t.Require("system", "place", "turned", "mirrored", "why", "source");
        var all = ImmutableSortedDictionary.CreateBuilder<string, SystemPlace>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            string system = t.Get(r, "system").Trim(), mirrored = t.Get(r, "mirrored").Trim();
            int turned = t.GetInt(r, "turned");
            if (turned is not (0 or 90 or 180 or 270)) throw new DataLoadException($"{t.Where(r)}: a place turns by 0, 90, 180 or 270 degrees, not by {turned}.");
            if (mirrored is not ("yes" or "no")) throw new DataLoadException($"{t.Where(r)}: mirrored is yes or no, not '{mirrored}'.");
            if (!all.TryAdd(system, new SystemPlace(t.Get(r, "place").Trim(), turned, mirrored == "yes"))) throw new DataLoadException($"{t.Where(r)}: '{system}' has a place already.");
        }
        return all.ToImmutable();
    }
}
