using Praedra.Core.Data;

namespace Praedra.Core.Economy;

/// <summary>
/// The numbers of the lane tolls, read from <c>data/design/lane-tolls.csv</c> (key, value, source; each row carries its source tag). The defaults
/// here equal the file (a test pins them), so a module attached without the data behaves as the game. rule: m6-lane-tolls §Numbers.
/// </summary>
public sealed record TollParams
{
    public const string FileName = "lane-tolls.csv";

    /// <summary>Upkeep room per paying link. Decided (Paul 2026-12-03). rule: m6-lane-tolls §T-3 TollPerLink.</summary>
    public int TollPerLink { get; init; } = 15;
    /// <summary>Most toll room per side, after the capital bonus. Decided (Paul 2026-12-03). rule: m6-lane-tolls §T-3 TollCap.</summary>
    public int TollCap { get; init; } = 500;
    /// <summary>Percent added to each paying link of a stretch joined to the Hand's capital. Decided (Paul 2026-12-03). rule: m6-lane-tolls §T-3 CapitalBonusHand.</summary>
    public int CapitalBonusHandPercent { get; init; } = 10;
    /// <summary>Percent added to each paying link of a stretch joined to the Hearth. Decided (Paul 2026-12-03, a starting value). rule: m6-lane-tolls §T-3 CapitalBonusColl.</summary>
    public int CapitalBonusCollectivePercent { get; init; } = 20;
    /// <summary>Lanes (any kind) from the capital to a stop of a stretch for the stretch to be joined; 0 = the capital is a stop. DEFAULT. rule: m6-lane-tolls §T-4 CapitalJoinHops.</summary>
    public int CapitalJoinHops { get; init; } = 1;
    /// <summary>Days in a row a raider stays before it cuts. Decided (Paul 2026-12-03). rule: m6-lane-tolls §T-5 RaidCutDelay.</summary>
    public int RaidCutDelay { get; init; } = 10;
    /// <summary>Links cut along each great route in each direction from the raided stop: 2 = the link at the stop and the next one beyond the
    /// neighbour ("one stop around it"). Decided reach (Paul 2026-12-03); no cap at a junction is DEFAULT (open question 2). rule: m6-lane-tolls §T-5 Cut.</summary>
    public int RaidCutReach { get; init; } = 2;

    /// <summary>The integer unit of the toll sums: hundredths of a room point (one round-down per side). rule: m6-lane-tolls §T-3.</summary>
    public const int Hundredths = 100;

    public static TollParams Load(string path) => Parse(File.ReadAllText(path), Path.GetFileName(path));

    public static TollParams Parse(string text, string source = FileName)
    {
        var t = CsvTable.Parse(text, source);
        t.Require("key", "value", "source");
        var values = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            var key = t.Get(r, "key").Trim();
            if (!values.TryAdd(key, t.GetInt(r, "value"))) throw new DataLoadException($"{t.Where(r)}: duplicate key '{key}'.");
        }
        int Need(string k) => values.TryGetValue(k, out var v) ? v : throw new DataLoadException($"{source}: missing key '{k}'.");
        var p = new TollParams
        {
            TollPerLink = Need("toll_per_link"),
            TollCap = Need("toll_cap"),
            CapitalBonusHandPercent = Need("capital_bonus_hand_percent"),
            CapitalBonusCollectivePercent = Need("capital_bonus_collective_percent"),
            CapitalJoinHops = Need("capital_join_hops"),
            RaidCutDelay = Need("raid_cut_delay_days"),
            RaidCutReach = Need("raid_cut_reach_links"),
        };
        if (p.TollPerLink < 0 || p.TollCap < 0 || p.CapitalBonusHandPercent < 0 || p.CapitalBonusCollectivePercent < 0 || p.CapitalJoinHops < 0)
            throw new DataLoadException($"{source}: toll numbers must not be negative.");
        if (p.RaidCutDelay < 1) throw new DataLoadException($"{source}: raid_cut_delay_days must be at least 1.");
        if (p.RaidCutReach < 1) throw new DataLoadException($"{source}: raid_cut_reach_links must be at least 1.");
        return p;
    }
}
