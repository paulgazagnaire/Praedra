using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>What has become of a ship in a battle that was played on the sand table; the hull in thousandths of a point, GoneAt in seconds, -1 = it is still there. rule: m7-space-battle §34.2</summary>
public readonly record struct TableShip(SpaceClass Class, ShipFate Fate, long Hull, ImmutableArray<int> Hits, int GoneAt, long Done);

/// <summary>How a battle ended that nobody watched. Winner: 0 the Hand, 1 the Collective, -1 nobody. SquadronsGone: for each squadron of the scene the second in which it was lost, -1 = it lives. rule: m7-space-battle §34.2</summary>
public sealed record TableResult(int Winner, int Seconds, ImmutableArray<TableShip> Ships, ImmutableArray<int> SquadronsGone);

/// <summary>
/// A whole battle in a few thousandths of a second: for the battles of the campaign that nobody plays, and for the chance on the button "Your Admiral fights". Two admirals of the same skill on the
/// table that the computer admiral thinks with, played to the end. rule: m7-space-battle §34
/// </summary>
public static class TableBattle
{
    /// <summary>Plays the scene. The same number gives the same battle, another one another. <paramref name="leaving"/>: ships that do nothing but leave.</summary>
    public static TableResult Fight(SpaceScene scene, SpaceData data, ulong number, ImmutableSortedSet<int>? leaving = null, TableDials? dials = null)
    {
        var after = new SandTable(data, scene).Whole(scene, number, dials ?? data.Table, leaving ?? ImmutableSortedSet<int>.Empty, out int seconds, out var squadrons);
        // who is alone on the field has won; when both are still there, who has lost less. rule: m7-space-battle §15.1, §15.2
        bool hand = Array.Exists(after, p => p.Side == 0 && !p.Gone), coll = Array.Exists(after, p => p.Side == 1 && !p.Gone);
        long Lost(int side) => after.Where(p => p.Side == side && p.Gone && !p.Away && !p.Deep).Sum(p => (long)data[scene.Ships[p.Id].Class].Cost);
        int winner = hand != coll ? hand ? 0 : 1 : Lost(0) == Lost(1) ? -1 : Lost(0) < Lost(1) ? 0 : 1;
        return new(winner, seconds, after.Select(p => new TableShip(data[scene.Ships[p.Id].Class], p.Deep ? ShipFate.Waiting : !p.Gone ? ShipFate.OnField : p.Away ? ShipFate.Left : ShipFate.Destroyed,
            Math.Max(0, p.Hull), ImmutableArray.Create(p.GeneratorHits, p.WeaponHits, p.BeamHits, p.EngineHits, p.JumpHits), p.GoneAt, p.Done)).ToImmutableArray(), squadrons);
    }

    /// <summary>
    /// "wins about 6 of 10": the scene played so many times, every other one by other luck. A battle that nobody wins counts half. Only as good as the scene is: whoever asks puts into it
    /// the enemies that the side knows of. rule: m7-space-battle §34.4
    /// </summary>
    public static int Chance(SpaceScene scene, SpaceData data, int side, ulong number, int plays = Plays)
    {
        int won = 0;
        for (int i = 0; i < plays; i++) won += Fight(scene, data, number + (ulong)i).Winner is var w && w == side ? 2 : w < 0 ? 1 : 0;
        return Math.Clamp((won * 100 + plays) / (2 * plays), 1, 99);
    }

    public const int Plays = 20; // for one chance. DEFAULT. rule: m7-space-battle §34.4
}

/// <summary>The numbers of a whole battle on the table, fitted to battles between two Normal admirals: <c>data/design/space-table.csv</c>, whole numbers. rule: m7-space-battle §34.3</summary>
public sealed record TableDials
{
    public const string File = "space-table.csv";
    /// <summary>Percent: a ship does up to so much more or less than its guns should.</summary>
    public int Luck { get; init; }
    /// <summary>Percent: and a whole side up to so much more, the other one so much less.</summary>
    public int Day { get; init; }
    /// <summary>Decimetres: an enemy that near wakes whoever waits.</summary>
    public int MeetDm { get; init; }
    /// <summary>And nobody waits for longer than this.</summary>
    public int WaitS { get; init; }
    /// <summary>Percent of its hull: a big ship below it leaves while others stay to cover it.</summary>
    public int LeavePercent { get; init; }
    /// <summary>From one strike of the bombers to the next.</summary>
    public int RearmS { get; init; }
    /// <summary>Percent: the chance of a bomber to be lost in a strike.</summary>
    public int StrikeLoss { get; init; }
    /// <summary>Percent of the worth of the enemy's hunters that is taken off the bombers' load.</summary>
    public int Hunters { get; init; }
    /// <summary>Percent of their load that a strike brings.</summary>
    public int Wing { get; init; }
    /// <summary>Percent: a ship likes each of its targets up to so much more or less than what is plain, all through the battle; so not everybody shoots at the same one.</summary>
    public int Taste { get; init; }
    /// <summary>Of ten thousand: the chance of a squadron to be shot down in a second, once the first shell has hit and when the enemy has enough to do it.</summary>
    public int WingLoss { get; init; }
    /// <summary>Percent of the engine hits by close-in guns that the computer admiral's own table counts.</summary>
    public int Bite { get; init; }
    /// <summary>Of a thousand: the least chance in a second under fire that the shield generator is hit.</summary>
    public int ShieldRoll { get; init; }
    /// <summary>Percent: the chance of a squadron to be lost with the ship it came on.</summary>
    public int AboardLoss { get; init; }

    /// <summary>Percent, by class: what its guns do in a real battle, of what they would do on the table, where every ship always stands right. A row <c>Fire Mandate</c>; no row = 100.</summary>
    public ImmutableSortedDictionary<string, int> Fire { get; init; } = ImmutableSortedDictionary<string, int>.Empty;
    public int FireOf(SpaceClass c) => Fire.GetValueOrDefault(c.Name, 100);
    private const string FireRow = "Fire ";

    public static TableDials Load(string designDir)
    {
        var t = CsvTable.Load(Path.Combine(designDir, File));
        t.Require("key", "value", "tag", "source");
        var d = new TableDials(); var fire = ImmutableSortedDictionary.CreateBuilder<string, int>(StringComparer.Ordinal);
        var left = typeof(TableDials).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.PropertyType == typeof(int)).ToDictionary(p => p.Name); // lookup only
        for (int r = 0; r < t.RowCount; r++)
        {
            string key = t.Get(r, "key").Trim();
            if (!int.TryParse(t.Get(r, "value").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) || v < 0) throw new DataLoadException($"{t.Where(r)}: '{key}' must be a whole number.");
            if (key.StartsWith(FireRow, StringComparison.Ordinal) && fire.TryAdd(key[FireRow.Length..], v)) continue;
            if (!left.Remove(key, out var p)) throw new DataLoadException($"{t.Where(r)}: '{key}' is unknown, or there twice.");
            p.SetValue(d, v);
        }
        if (left.Count > 0) throw new DataLoadException($"{File}: no row for '{left.Keys.Order(StringComparer.Ordinal).First()}'.");
        return d with { Fire = fire.ToImmutable() };
    }
}
