using Praedra.Core.Data;
using Praedra.Core.Economy;

namespace Praedra.Core.Ships;

/// <summary>
/// New price and troop room for troop ships, read from <c>data/design/troop-ship-changes.csv</c> (name, cost, maint, troop_capacity, source;
/// each row carries its source tag). Applied over the ship classes and the cost table when GameSettings.TroopShipChanges is on (DEFAULT); off =
/// the Classic numbers. Build time follows cost (m2-construction), so half the cost is half the build time. rule: m3-ships-and-fighters
/// §Troop ship changes.
/// </summary>
public sealed class TroopShipChanges
{
    public const string FileName = "troop-ship-changes.csv";

    /// <summary>The rows in class-name order (ordinal).</summary>
    public IReadOnlyList<(string Name, int Cost, int Maintenance, int TroopCapacity)> Rows { get; }

    private TroopShipChanges(IReadOnlyList<(string, int, int, int)> rows) { Rows = rows; }

    /// <summary>No changes (a module attached without the data).</summary>
    public static TroopShipChanges None { get; } = new(Array.Empty<(string, int, int, int)>());

    public static TroopShipChanges Load(string path, IReadOnlyDictionary<string, ShipClass> ships, CostData costs) =>
        File.Exists(path) ? Parse(File.ReadAllText(path), ships, costs, Path.GetFileName(path)) : None;

    public static TroopShipChanges Parse(string text, IReadOnlyDictionary<string, ShipClass> ships, CostData costs, string source = FileName)
    {
        var t = CsvTable.Parse(text, source);
        t.Require("name", "cost", "maint", "troop_capacity", "source");
        var rows = new SortedDictionary<string, (int, int, int)>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            var name = t.Get(r, "name").Trim();
            if (!ships.ContainsKey(name) || !costs.TryGet(name, out _)) throw new DataLoadException($"{t.Where(r)}: unknown ship class '{name}'.");
            if (rows.ContainsKey(name)) throw new DataLoadException($"{t.Where(r)}: duplicate class '{name}'.");
            int cost = t.GetInt(r, "cost"), maint = t.GetInt(r, "maint"), room = t.GetInt(r, "troop_capacity");
            if (cost < 1 || maint < 0 || room < 0) throw new DataLoadException($"{t.Where(r)}: cost must be at least 1, maint and troop_capacity not negative.");
            rows[name] = (cost, maint, room);
        }
        return new TroopShipChanges(rows.Select(kv => (kv.Key, kv.Value.Item1, kv.Value.Item2, kv.Value.Item3)).ToList());
    }

    /// <summary>The ship classes with these troop rooms. rule: m3-ships-and-fighters §Troop ship changes.</summary>
    public IReadOnlyDictionary<string, ShipClass> ApplyRoom(IReadOnlyDictionary<string, ShipClass> ships)
    {
        if (Rows.Count == 0) return ships;
        var copy = new SortedDictionary<string, ShipClass>(StringComparer.Ordinal);
        foreach (var kv in ships) copy[kv.Key] = kv.Value;
        foreach (var (name, _, _, room) in Rows) copy[name] = copy[name] with { TroopCapacity = room };
        return copy;
    }

    /// <summary>The cost table with these prices. rule: m3-ships-and-fighters §Troop ship changes.</summary>
    public CostData ApplyPrice(CostData costs)
    {
        foreach (var (name, cost, maint, _) in Rows) costs = costs.WithPrice(name, cost, maint);
        return costs;
    }
}
