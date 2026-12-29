using Praedra.Core.Data;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The table of deep seas under The Shallows (order 221 of the big night). Screens only; what can go wrong is a name.</summary>
public class SpaceSeasTests
{
    // every line is a world that is fought over in The Shallows, once, with a share of 0 to 100 and the words of its lore
    [Fact]
    public void EveryLineIsAWorldOfTheShallows()
    {
        string design = Path.Combine(TestData.RepoRoot, "data", "design");
        var places = CsvTable.Load(Path.Combine(design, "system-battle-place.csv"));
        var shallows = Enumerable.Range(0, places.RowCount).Where(r => places.Get(r, "place").Trim() == "shallows").Select(r => places.Get(r, "system").Trim()).ToHashSet(StringComparer.Ordinal);
        var seas = CsvTable.Load(Path.Combine(design, "space-seas.csv")); seas.Require("system", "shoals_pct", "lore", "tag", "source");
        var names = Enumerable.Range(0, seas.RowCount).Select(r => seas.Get(r, "system").Trim()).ToArray();
        Assert.NotEmpty(names); Assert.Equal(names.Distinct(StringComparer.Ordinal), names);
        Assert.Empty(names.Where(n => !shallows.Contains(n)));
        for (int r = 0; r < seas.RowCount; r++) { Assert.InRange(seas.GetInt(r, "shoals_pct"), 0, 100); foreach (string c in new[] { "lore", "tag", "source" }) Assert.NotEqual("", seas.Get(r, c).Trim()); }
        Assert.DoesNotContain("Empty Reef", names); // the world the place itself shows
    }
}
