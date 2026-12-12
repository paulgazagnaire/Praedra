using System.Text.Json;
using Xunit;

namespace Praedra.Core.Tests.Ships;

/// <summary>
/// The battle's ship models (godot/art/ships/index.json, written by tools/ship-models/convert.js) cover exactly the classes of
/// data/design/combat-ship-stats.csv: a renamed class must not leave a model behind, or a class without its model or stand-in.
/// Brief: specs/space-combat/tactical/02-brief-battle-screen-lead.md step 1 (models).
/// </summary>
public class ShipModelIndexTests
{
    // 02-brief-battle-screen-lead SM1
    [Fact]
    public void SM1_ModelIndexClassesEqualCombatShipStatsNames()
    {
        var index = Path.Combine(TestData.RepoRoot, "godot", "art", "ships", "index.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(index));
        var models = doc.RootElement.GetProperty("classes").EnumerateArray()
            .Select(c => c.GetProperty("class").GetString()!).OrderBy(n => n, StringComparer.Ordinal).ToList();

        var stats = Praedra.Core.Data.CsvTable.Load(Path.Combine(TestData.DesignDir, "combat-ship-stats.csv"));
        var names = Enumerable.Range(0, stats.RowCount).Select(r => stats.Get(r, "name"))
            .OrderBy(n => n, StringComparer.Ordinal).ToList();

        Assert.Equal(names.Count, models.Distinct().Count());
        Assert.Equal(names, models);
    }
}
