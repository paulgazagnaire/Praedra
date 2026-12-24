using System;
using System.Globalization;
using System.Linq;
using Praedra.Core.Data;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What the player's screen of the space battle needs to know and no rule counts: data/design/space-screen.csv (key, value, tag, source). The rules' own numbers are in space-battle.csv.
/// Every row must be there exactly once, with its tag, as there.
/// </summary>
public sealed record SpaceScreen(bool StopAtFirstContact, int CiwsSlugsPerSecond)
{
    const string File = "space-screen.csv";

    public static SpaceScreen Load(string designDir)
    {
        var t = CsvTable.Load(System.IO.Path.Combine(designDir, File)); t.Require("key", "value", "tag", "source"); var rows = Enumerable.Range(0, t.RowCount).ToDictionary(r => t.Get(r, "key").Trim(), r => r);
        string Of(string key) => rows.Remove(key, out int r) ? t.Get(r, "tag").Trim() != "" ? t.Get(r, "value").Trim() : throw new DataLoadException($"{t.Where(r)}: '{key}' has no tag.") : throw new DataLoadException($"{File}: no row for '{key}'.");
        var s = new SpaceScreen(Of(nameof(StopAtFirstContact)) switch { "on" => true, "off" => false, _ => throw new DataLoadException($"{File}: '{nameof(StopAtFirstContact)}' must be on or off.") },
            int.TryParse(Of(nameof(CiwsSlugsPerSecond)), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0 ? n : throw new DataLoadException($"{File}: '{nameof(CiwsSlugsPerSecond)}' must be a whole number above 0."));
        return rows.Count == 0 ? s : throw new DataLoadException($"{File}: unknown key '{rows.Keys.Order(StringComparer.Ordinal).First()}'.");
    }
}
