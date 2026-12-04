using Praedra.Core.Clock;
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
    /// <summary>With RaidCutRamp off: days in a row a raider stays before it cuts the whole reach. Decided (Paul 2026-12-03). rule: m6-lane-tolls §T-5 Ramp off, RaidCutDelay.</summary>
    public int RaidCutDelay { get; init; } = 10;
    /// <summary>Links cut along each great route in each direction from the raided stop: 2 = the link at the stop and the next one beyond the
    /// neighbour ("one stop around it"). Decided reach (Paul 2026-12-03); no cap at a junction is DEFAULT (open question 2). rule: m6-lane-tolls §T-5 Cut.</summary>
    public int RaidCutReach { get; init; } = 2;
    /// <summary>With RaidCutRamp on: the counter days on which the cut grows by RampLinksPerStep, ascending (4, 7, 10, 12: nothing on days 1 to 3,
    /// the reach of 8 cut on day 12). Decided (Paul 2026-12-04: nothing until the raider's day 4, 8 links on day 12). rule: m6-lane-tolls §T-5 Ramp
    /// RampStepDays. In the file: the days separated by semicolons, as the lists of new-game-forces.csv.</summary>
    public ValueList<int> RampStepDays { get; init; } = new(new[] { 4, 7, 10, 12 });
    /// <summary>With RaidCutRamp on: links added to the cut at each ramp step. Decided (Paul 2026-12-04: "grow 2 links"). rule: m6-lane-tolls §T-5 Ramp RampLinksPerStep.</summary>
    public int RampLinksPerStep { get; init; } = 2;

    /// <summary>The integer unit of the toll sums: hundredths of a room point (one round-down per side). rule: m6-lane-tolls §T-3.</summary>
    public const int Hundredths = 100;

    public static TollParams Load(string path) => Parse(File.ReadAllText(path), Path.GetFileName(path));

    public static TollParams Parse(string text, string source = FileName)
    {
        var t = CsvTable.Parse(text, source);
        t.Require("key", "value", "source");
        var values = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var lists = new SortedDictionary<string, ValueList<int>>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            var key = t.Get(r, "key").Trim();
            if (values.ContainsKey(key) || lists.ContainsKey(key)) throw new DataLoadException($"{t.Where(r)}: duplicate key '{key}'.");
            if (key == "ramp_step_days") lists[key] = ParseDays(t.Get(r, "value"), t.Where(r));
            else values[key] = t.GetInt(r, "value");
        }
        int Need(string k) => values.TryGetValue(k, out var v) ? v : throw new DataLoadException($"{source}: missing key '{k}'.");
        ValueList<int> DayList(string k) => lists.TryGetValue(k, out var v) ? v : throw new DataLoadException($"{source}: missing key '{k}'.");
        var p = new TollParams
        {
            TollPerLink = Need("toll_per_link"),
            TollCap = Need("toll_cap"),
            CapitalBonusHandPercent = Need("capital_bonus_hand_percent"),
            CapitalBonusCollectivePercent = Need("capital_bonus_collective_percent"),
            CapitalJoinHops = Need("capital_join_hops"),
            RaidCutDelay = Need("raid_cut_delay_days"),
            RaidCutReach = Need("raid_cut_reach_links"),
            RampStepDays = DayList("ramp_step_days"),
            RampLinksPerStep = Need("ramp_links_per_step"),
        };
        if (p.TollPerLink < 0 || p.TollCap < 0 || p.CapitalBonusHandPercent < 0 || p.CapitalBonusCollectivePercent < 0 || p.CapitalJoinHops < 0)
            throw new DataLoadException($"{source}: toll numbers must not be negative.");
        if (p.RaidCutDelay < 1) throw new DataLoadException($"{source}: raid_cut_delay_days must be at least 1.");
        if (p.RaidCutReach < 1) throw new DataLoadException($"{source}: raid_cut_reach_links must be at least 1.");
        if (p.RampLinksPerStep < 1) throw new DataLoadException($"{source}: ramp_links_per_step must be at least 1.");
        return p;
    }

    /// <summary>"4;7;10;12" -> 4, 7, 10, 12: at least one day, each at least 1, strictly ascending.</summary>
    private static ValueList<int> ParseDays(string text, string where)
    {
        var days = new List<int>();
        foreach (var item in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(item, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var d) || d < 1)
                throw new DataLoadException($"{where}: ramp_step_days must be days of at least 1 separated by ';', found '{text}'.");
            if (days.Count > 0 && d <= days[^1]) throw new DataLoadException($"{where}: ramp_step_days must be ascending, found '{text}'.");
            days.Add(d);
        }
        if (days.Count == 0) throw new DataLoadException($"{where}: ramp_step_days needs at least one day.");
        return new ValueList<int>(days);
    }
}
