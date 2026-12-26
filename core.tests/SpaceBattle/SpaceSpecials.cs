using System.Collections.Immutable;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>
/// The four ships with gear of their own (Subpoena, Snare, Edict, Barricade) for the tests of what that gear does. A class that has no flight data in the repository gets some here, from
/// 25-ship-specs, with one turret on each side: the tests look at the gear, not at the ship.
/// </summary>
internal static class SpaceSpecials
{
    private static readonly string Repo = Path.Combine(TestData.RepoRoot, "data");
    private static readonly (string Name, int Burn, int Quarter, int Length, int Width)[] Ships =
        { ("Subpoena", 150, 400, 700, 200), ("Snare", 150, 400, 555, 250), ("Edict", 300, 600, 2700, 700), ("Barricade", 120, 250, 975, 300) };
    private static readonly (string Data, string Row, int Along, int Across)[] Sides = { ("fore", "bow", 200, 0), ("aft", "stern", -200, 0), ("port", "port", 0, -50), ("starboard", "starboard", 0, 50) };
    private static readonly Lazy<string> Folder = new(Make);

    /// <summary>A side that can hurt nobody has not lost here, as in <see cref="SpaceFights.With"/>.</summary>
    public static SpaceData With(Func<SpaceParams, SpaceParams>? change = null)
    {
        var p = SpaceParams.Load(Path.Combine(Repo, "design")) with { HelplessTicks = 0 };
        return SpaceData.Load(Folder.Value, SpaceFights.Dialled(change?.Invoke(p) ?? p));
    }

    private static string Make()
    {
        string to = Path.Combine(AppContext.BaseDirectory, "space-specials");
        foreach (string sub in new[] { "design", "classic" }) Directory.CreateDirectory(Path.Combine(to, sub));
        foreach (string file in Directory.GetFiles(Path.Combine(Repo, "design"), "*.csv")) File.Copy(file, Path.Combine(to, "design", Path.GetFileName(file)), true);
        File.Copy(Path.Combine(Repo, "classic", "capital-ships.csv"), Path.Combine(to, "classic", "capital-ships.csv"), true);
        string ships = Path.Combine(to, "design", SpaceData.ShipsFile), turrets = Path.Combine(to, "design", "space-turrets.csv");
        var have = SpaceData.Load(Repo).Names.ToHashSet();
        var guns = CsvTable.Load(Path.Combine(to, "design", "weapons.csv"));
        foreach (var s in Ships.Where(s => !have.Contains(s.Name)))
        {
            File.AppendAllText(ships, $"{s.Name},{s.Burn},{s.Quarter},{s.Length},{s.Width},on,test\n");
            foreach (var side in Sides) File.AppendAllText(turrets, $"{s.Name},turret,{side.Row},{side.Along},{side.Across},roof,,,,,test\n");
            for (int r = 0; r < guns.RowCount; r++)
                if (guns.Get(r, "name") == s.Name && guns.Get(r, "weapon") is "heavy_cannon" or "ion_cannon" or "laser_cannon" && guns.Get(r, "name") == s.Name)
                {
                    string side = Sides.First(x => x.Data == guns.Get(r, "arc")).Row, gun = guns.Get(r, "weapon") switch { "heavy_cannon" => "heavy", "ion_cannon" => "pulse", _ => "ciws" };
                    File.AppendAllText(turrets, $"{s.Name},battery,,,,,{gun},{side},{guns.Get(r, "guns")},{side},test\n");
                }
        }
        return to;
    }

    public static readonly SpaceScene Empty = SpaceFights.Scene("first") with { Rocks = ImmutableArray<SpaceShape>.Empty, Gas = ImmutableArray<SpaceShape>.Empty };
}
