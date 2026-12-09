using Praedra.Core.Data;

namespace Praedra.Core.Economy;

/// <summary>
/// New prices for classes too weak for their Classic price, read from <c>data/design/price-changes.csv</c> (name, cost, maint, source; each row
/// carries its source tag). Applied over the cost table when GameSettings.PriceChanges is on (DEFAULT); off = the Classic prices.
/// rule: m3-ships-and-fighters §Price changes.
/// </summary>
public sealed class PriceChanges
{
    public const string FileName = "price-changes.csv";

    /// <summary>The rows in class-name order (ordinal).</summary>
    public IReadOnlyList<(string Name, int Cost, int Maintenance)> Rows { get; }

    private PriceChanges(IReadOnlyList<(string, int, int)> rows) { Rows = rows; }

    /// <summary>No changes (a module attached without the data).</summary>
    public static PriceChanges None { get; } = new(Array.Empty<(string, int, int)>());

    public static PriceChanges Load(string path, CostData costs) => Parse(File.ReadAllText(path), costs, Path.GetFileName(path));

    public static PriceChanges Parse(string text, CostData costs, string source = FileName)
    {
        var t = CsvTable.Parse(text, source);
        t.Require("name", "cost", "maint", "source");
        var rows = new SortedDictionary<string, (int, int)>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            var name = t.Get(r, "name").Trim();
            if (!costs.TryGet(name, out _)) throw new DataLoadException($"{t.Where(r)}: unknown class '{name}'.");
            if (rows.ContainsKey(name)) throw new DataLoadException($"{t.Where(r)}: duplicate class '{name}'.");
            int cost = t.GetInt(r, "cost"), maint = t.GetInt(r, "maint");
            if (cost < 1 || maint < 0) throw new DataLoadException($"{t.Where(r)}: cost must be at least 1 and maint not negative.");
            rows[name] = (cost, maint);
        }
        return new PriceChanges(rows.Select(kv => (kv.Key, kv.Value.Item1, kv.Value.Item2)).ToList());
    }

    /// <summary>The cost table with these prices. rule: m3-ships-and-fighters §Price changes.</summary>
    public CostData Apply(CostData costs)
    {
        foreach (var (name, cost, maint) in Rows) costs = costs.WithPrice(name, cost, maint);
        return costs;
    }
}
