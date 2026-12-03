using Praedra.Core.Clock;
using Praedra.Core.Data;

namespace Praedra.Core.Setup;

/// <summary>The five day-one start presets (setup-victory/09 §3 totals). Suffix a = player is the Collective, e = player is the Hand.</summary>
public enum StartPreset { Easy, MedA, MedE, HardA, HardE }

public static class StartPresets
{
    public static string Key(StartPreset p) => p switch
    {
        StartPreset.Easy => "easy", StartPreset.MedA => "med_a", StartPreset.MedE => "med_e",
        StartPreset.HardA => "hard_a", StartPreset.HardE => "hard_e", _ => throw new ArgumentOutOfRangeException(nameof(p)),
    };

    public static StartPreset Parse(string key) => key.Trim().ToLowerInvariant() switch
    {
        "easy" => StartPreset.Easy, "med_a" => StartPreset.MedA, "med_e" => StartPreset.MedE,
        "hard_a" => StartPreset.HardA, "hard_e" => StartPreset.HardE,
        _ => throw new ArgumentException($"Unknown preset '{key}' (easy, med_a, med_e, hard_a, hard_e)."),
    };

    /// <summary>The side the preset is meant for. Easy: Collective (DEFAULT; the file has no player column).</summary>
    public static Side PlayerSide(StartPreset p) => p is StartPreset.MedE or StartPreset.HardE ? Side.Hand : Side.Collective;
}

/// <summary>One row of a day-one file (setup-victory/09 §1).</summary>
public sealed record DayOneRow(string Name, Side? Owner, int CollectiveSupport, bool Weak, bool ExploredAll, bool ExploredOwner, bool IsHq);

/// <summary>One row of day-one-anchors.csv: a system with a fixed day-one owner (Neutral = locked neutral, null owner) and an optional fixed Collective support.</summary>
public sealed record AnchorRow(string System, Side? Owner, int? CollectiveSupport, string Source)
{
    public const string FileName = "day-one-anchors.csv";

    public static IReadOnlyList<AnchorRow> Load(string path)
    {
        var t = CsvTable.Load(path);
        t.Require("system", "owner", "collective_support", "source");
        var rows = new List<AnchorRow>();
        for (int r = 0; r < t.RowCount; r++)
        {
            Side? owner = t.Get(r, "owner").Trim() switch
            { "Hand" => Side.Hand, "Collective" => Side.Collective, "Neutral" => null, var x => throw new DataLoadException($"{t.Where(r)}: owner '{x}' (Hand, Collective or Neutral).") };
            string sup = t.Get(r, "collective_support").Trim();
            int? support = sup.Length == 0 ? null : t.GetInt(r, "collective_support");
            if (support is < 0 or > 100) throw new DataLoadException($"{t.Where(r)}: collective_support {support} is outside 0..100.");
            rows.Add(new AnchorRow(t.Get(r, "system").Trim(), owner, support, t.Get(r, "source").Trim()));
        }
        return rows;
    }
}

/// <summary>One row of blocs-totals.csv: holdings totals (anchors, Charter, The Shoal and the HQ included) and the strong/weak shares of a preset.</summary>
public sealed record BlocsTotals(int CollectiveTotal, int HandTotal, int CollectiveStrong, int CollectiveWeak, int HandStrong, int HandWeak)
{
    public const string FileName = "blocs-totals.csv";

    public static IReadOnlyDictionary<StartPreset, BlocsTotals> Load(string path)
    {
        var t = CsvTable.Load(path);
        t.Require("preset", "collective_total", "hand_total", "collective_strong", "collective_weak", "hand_strong", "hand_weak", "source");
        var d = new Dictionary<StartPreset, BlocsTotals>();
        for (int r = 0; r < t.RowCount; r++)
        {
            var p = StartPresets.Parse(t.Get(r, "preset"));
            if (d.ContainsKey(p)) throw new DataLoadException($"{t.Where(r)}: preset '{t.Get(r, "preset")}' appears twice.");
            d[p] = new BlocsTotals(t.GetInt(r, "collective_total"), t.GetInt(r, "hand_total"), t.GetInt(r, "collective_strong"), t.GetInt(r, "collective_weak"),
                t.GetInt(r, "hand_strong"), t.GetInt(r, "hand_weak"));
        }
        foreach (StartPreset p in Enum.GetValues<StartPreset>())
            if (!d.ContainsKey(p)) throw new DataLoadException($"{path}: no row for preset '{StartPresets.Key(p)}'.");
        return d;
    }
}

/// <summary>One fleet row of new-game-forces.csv: ships and squadrons by class and count, placed at the side's base or second site. <see cref="Name"/> labels the row only: setup renames every fleet "Fleet n" (B4 §12).</summary>
public sealed record ForceFleet(Side Side, string Name, bool AtBase, IReadOnlyList<string> Ships, IReadOnlyList<string> Squadrons);

/// <summary>The starting-forces table <c>new-game-forces.csv</c> (all DEFAULT, playable slice 2026-10-12): numbers per side.</summary>
public sealed class ForcesTable
{
    public const string FileName = "new-game-forces.csv";
    private readonly Dictionary<(Side, string), string> _params = new();
    public List<(Side Side, string Kind, int Count)> BaseFacilities { get; } = new();
    public List<(Side Side, string Kind, int Count)> SiteFacilities { get; } = new();
    /// <summary>The big start's extra site facilities (kind <c>big_site_facility</c>): with <see cref="GameSettings.BigHandStart"/> they are added to the
    /// side's <see cref="SiteFacilities"/>. Paul 2026-11-20 (the Hand starts with a second construction yard). rule: m5-setup-and-victory §Starting forces.</summary>
    public List<(Side Side, string Kind, int Count)> BigSiteFacilities { get; } = new();

    /// <summary>The side's site facilities, plus its <c>big_site_facility</c> rows when <paramref name="big"/>.</summary>
    public IEnumerable<(Side Side, string Kind, int Count)> SiteFacilitiesOf(Side s, bool big) =>
        SiteFacilities.Concat(big ? BigSiteFacilities : new()).Where(f => f.Side == s);
    public List<ForceFleet> Fleets { get; } = new();
    /// <summary>The fixed forces of the Hearth system (kind <c>hq_unit</c>): regiments and squadrons placed on the system, not in a fleet. rule: m5-setup-and-victory §P7 (B4 §7 step 2).</summary>
    public List<(Side Side, string Class, int Count)> HqUnits { get; } = new();

    public string Str(Side s, string key) => _params.TryGetValue((s, key), out var v) ? v : throw new DataLoadException($"{FileName}: missing param '{key}' for {s}.");
    public int Int(Side s, string key) => int.Parse(Str(s, key), System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>The big start's fleets (kind <c>big_fleet</c>): with <see cref="GameSettings.BigHandStart"/> one replaces the side's fleet of the
    /// same name. Paul 2026-11-19 (the Hand starts with a big military).</summary>
    public List<ForceFleet> BigFleets { get; } = new();
    /// <summary>The bigger start's added fleets (kind <c>more_fleet</c>): with <see cref="GameSettings.BiggerHandStart"/> they join the side's fleets.
    /// Paul 2026-12-02 (a bigger Hand starting military).</summary>
    public List<ForceFleet> MoreFleets { get; } = new();

    /// <summary>The <c>more_</c> row of <paramref name="key"/> when <paramref name="more"/> and the side has one, else 0 (the bigger start's additions).</summary>
    public int More(Side s, string key, bool more) => more && _params.ContainsKey((s, "more_" + key)) ? Int(s, "more_" + key) : 0;

    /// <summary><paramref name="key"/>, or its <c>big_</c> row when <paramref name="big"/> and the side has one (the big start).</summary>
    public int Int(Side s, string key, bool big) => big && _params.ContainsKey((s, "big_" + key)) ? Int(s, "big_" + key) : Int(s, key);

    /// <summary>The side's fleets, each replaced by its <c>big_fleet</c> row of the same name when <paramref name="big"/>.</summary>
    public IEnumerable<ForceFleet> FleetsOf(Side s, bool big) =>
        Fleets.Where(f => f.Side == s).Select(f => big ? BigFleets.FirstOrDefault(b => b.Side == s && b.Name == f.Name) ?? f : f);

    public static ForcesTable Load(string path)
    {
        var t = CsvTable.Load(path);
        t.Require("kind", "side", "key", "value", "source");
        var f = new ForcesTable();
        for (int r = 0; r < t.RowCount; r++)
        {
            string kind = t.Get(r, "kind").Trim(), key = t.Get(r, "key").Trim(), value = t.Get(r, "value").Trim();
            var sides = t.Get(r, "side").Trim() switch
            {
                "Hand" => new[] { Side.Hand }, "Collective" => new[] { Side.Collective }, "*" => new[] { Side.Hand, Side.Collective },
                var x => throw new DataLoadException($"{t.Where(r)}: side must be Hand, Collective or *, not '{x}'."),
            };
            foreach (var side in sides)
                switch (kind)
                {
                    case "param": f._params[(side, key)] = value; break;
                    case "base_facility": f.BaseFacilities.Add((side, key, int.Parse(value))); break;
                    case "site_facility": f.SiteFacilities.Add((side, key, int.Parse(value))); break;
                    case "big_site_facility": f.BigSiteFacilities.Add((side, key, int.Parse(value))); break;
                    case "hq_unit": f.HqUnits.Add((side, key, int.Parse(value))); break;
                    case "fleet" or "big_fleet" or "more_fleet":
                        {
                            var at = key.Split('@');
                            var parts = value.Split('/');
                            (kind == "fleet" ? f.Fleets : kind == "big_fleet" ? f.BigFleets : f.MoreFleets).Add(new ForceFleet(side, at[0], at.Length < 2 || at[1] == "base", Expand(parts[0]), parts.Length > 1 ? Expand(parts[1]) : Array.Empty<string>()));
                            break;
                        }
                    default: throw new DataLoadException($"{t.Where(r)}: unknown kind '{kind}'.");
                }
        }
        return f;
    }

    /// <summary>"A*2;B" -> A, A, B.</summary>
    private static List<string> Expand(string list)
    {
        var res = new List<string>();
        foreach (var item in list.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var p = item.Split('*');
            int n = p.Length > 1 ? int.Parse(p[1]) : 1;
            for (int i = 0; i < n; i++) res.Add(p[0].Trim());
        }
        return res;
    }
}

/// <summary>The data files of a new game: the five day-one CSVs and the starting forces. Read once. Not part of <see cref="GameData"/> (additive).</summary>
public sealed class NewGameData
{
    public IReadOnlyDictionary<StartPreset, IReadOnlyList<DayOneRow>> DayOne { get; }
    public ForcesTable Forces { get; }
    /// <summary>fixed-owners.csv: (system, owner or null = neutral). rule: m5-setup-and-victory §Fixed owners (Decided).</summary>
    public IReadOnlyList<(string System, Side? Owner)> FixedOwners { get; }

    /// <summary>day-one-anchors.csv, file order. rule: m5-setup-and-victory §Mode Anchored (step 1).</summary>
    public IReadOnlyList<AnchorRow> Anchors { get; }
    /// <summary>blocs-totals.csv by preset. rule: m5-setup-and-victory §Mode Anchored (totals table).</summary>
    public IReadOnlyDictionary<StartPreset, BlocsTotals> Totals { get; }

    private NewGameData(IReadOnlyDictionary<StartPreset, IReadOnlyList<DayOneRow>> dayOne, ForcesTable forces, IReadOnlyList<(string, Side?)> fixedOwners,
        IReadOnlyList<AnchorRow> anchors, IReadOnlyDictionary<StartPreset, BlocsTotals> totals)
    { DayOne = dayOne; Forces = forces; FixedOwners = fixedOwners; Anchors = anchors; Totals = totals; }

    private static readonly Lazy<NewGameData> _default = new(() => Load(GameData.FindRepoRoot()));
    public static NewGameData Default => _default.Value;

    public static NewGameData Load(string repoRoot)
    {
        string design = Path.Combine(repoRoot, "data", "design");
        var dict = new Dictionary<StartPreset, IReadOnlyList<DayOneRow>>();
        foreach (StartPreset p in Enum.GetValues<StartPreset>())
            dict[p] = LoadDayOne(Path.Combine(design, "day-one", $"day-one-{StartPresets.Key(p)}-seed1.csv"));
        var ft = CsvTable.Load(Path.Combine(design, "fixed-owners.csv"));
        ft.Require("system", "owner");
        var fixedOwners = new List<(string, Side?)>();
        for (int r = 0; r < ft.RowCount; r++)
            fixedOwners.Add((ft.Get(r, "system").Trim(), ft.Get(r, "owner").Trim() switch
            { "Hand" => Side.Hand, "Collective" => Side.Collective, "Neutral" => null, var x => throw new DataLoadException($"{ft.Where(r)}: owner '{x}'.") }));
        return new NewGameData(dict, ForcesTable.Load(Path.Combine(design, ForcesTable.FileName)), fixedOwners,
            AnchorRow.Load(Path.Combine(design, AnchorRow.FileName)), BlocsTotals.Load(Path.Combine(design, BlocsTotals.FileName)));
    }

    private static IReadOnlyList<DayOneRow> LoadDayOne(string path)
    {
        var t = CsvTable.Load(path);
        t.Require("name", "start_owner", "start_collective_support", "start_weak", "start_explored_all", "start_explored_owner", "is_hq");
        var rows = new List<DayOneRow>();
        for (int r = 0; r < t.RowCount; r++)
        {
            Side? owner = t.Get(r, "start_owner").Trim() switch
            {
                "Hand" => Side.Hand, "Collective" => Side.Collective, "neutral" => null,
                var x => throw new DataLoadException($"{t.Where(r)}: start_owner '{x}'."),
            };
            rows.Add(new DayOneRow(t.Get(r, "name").Trim(), owner, t.GetInt(r, "start_collective_support"), t.GetInt(r, "start_weak") == 1,
                t.GetInt(r, "start_explored_all") == 1, t.GetInt(r, "start_explored_owner") == 1, t.GetInt(r, "is_hq") == 1));
        }
        return rows;
    }
}
