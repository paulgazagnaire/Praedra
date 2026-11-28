using System.Globalization;
using Praedra.Core.Clock;
using Praedra.Core.Data;

namespace Praedra.Core.Missions;

/// <summary>
/// The mission kinds, numbered by their MISSNSD record id (Traced, missions/01). Only the agent missions, Reconnaissance, the three Research
/// missions and Move/Return run in this core; the story records exist so the data loads and are refused <c>HiddenKind</c>.
/// rule: m5-missions §Mission records (data).
/// </summary>
public enum MissionKind
{
    Move = 0x01, Return = 0x02, Autorouting = 0x03, Adrift = 0x04,
    Diplomacy = 0x10, Rescue = 0x11, Sabotage = 0x12, Espionage = 0x13, Reconnaissance = 0x15, Recruitment = 0x16, Abduction = 0x17,
    ShipResearch = 0x20, FacilityResearch = 0x21, TroopResearch = 0x22,
    InciteUprising = 0x40, SpikeTheHarvester = 0x41, TrainTalent = 0x42, Leave = 0x45, Retreat = 0x46,
    SubdueUprising = 0x80, Assassination = 0x81, Repossession = 0x83,
    /// <summary>
    /// Burn the Books: not a Classic record (MISSNSD ids end at 0x83), a design row in data/design/mission-records.csv. Design kinds take ids from
    /// 0x100 up so they never meet a Classic DAT id. rule: m5-missions §6b (New, Paul picked the mission 2026-11-04).
    /// </summary>
    BurnTheBooks = 0x100,
}

/// <summary>
/// One MISSNSD row (data/classic/mission-records.csv, copied from the Classic file) plus its Foilable flag (data/design/mission-foilable.csv,
/// the sheet's DEFAULT fall-back table). Timer = <c>TimerMin + rand(0..TimerSpread)</c> days. rule: m5-missions §Mission records (data), §3 (Foilable).
/// </summary>
/// <remarks>
/// B2d: <see cref="GuardChecks"/> is MISSNSD word 14 (0 = the mission check never runs, only Repossession; 0x520b80) and <see cref="Foilable"/> is word 15
/// <c>can_resign</c> (0x520b90: the mission ends when foiled; 0x5346b0: a member may leave after a duel), read from the records file when it has the
/// column; the design fall-back table is used otherwise. rule: m5-missions §1, §3 Foilable, §4 (Traced B2d).
/// </remarks>
public sealed record MissionRecord(MissionKind Kind, bool Collective, bool Hand, int TimerMin, int TimerSpread, bool Hidden, bool Repeats,
    string? Table, int SpecialForceMask, bool Foilable, bool GuardChecks = true)
{
    public bool AvailableTo(Side side) => side == Side.Collective ? Collective : Hand;
}

/// <summary>One row of a lookup table: at or above <see cref="Threshold"/> the value is <see cref="Value"/> (a percent). rule: m5-missions §Mission tables.</summary>
public readonly record struct TableRow(int Threshold, int Value);

/// <summary>
/// The numbers of the mission sheet that are data (key,value,source; each row carries its tag): the GNPRTB rows of data/classic/mission-numbers.csv
/// merged with data/design/mission-numbers.csv (numbers that are not one file value).
/// rule: m5-missions §Numbers; CLAUDE.md hard rule 6.
/// </summary>
public sealed record MissionNumbers(
    int RollDie, int DetectionConstant, int DecoyOfficerPercent, int DetectionOfficerPercent,
    int DiplomacyOwnLow, int DiplomacyOwnHigh, int DiplomacyNeutralLow, int DiplomacyNeutralHigh, int SubdueLow, int SubdueHigh,
    int InciteSupport, int AgentLeadershipDivisor, int ResearchSkillGain, int GroupSpeed, int RunnerLines, int MidwifeCharacterId)
{
    public const string FileName = "mission-numbers.csv";

    public static MissionNumbers Parse(string text, string source = FileName) => Parse(CsvTable.Parse(text, source));

    public static MissionNumbers Parse(CsvTable t)
    {
        string source = t.Source;
        t.Require("key", "value");
        var v = new Dictionary<string, int>(StringComparer.Ordinal); // lookup only
        for (int r = 0; r < t.RowCount; r++)
            if (!v.TryAdd(t.Get(r, "key").Trim(), t.GetInt(r, "value"))) throw new DataLoadException($"{t.Where(r)}: duplicate key.");
        int I(string k) => v.TryGetValue(k, out var x) ? x : throw new DataLoadException($"{source}: missing key '{k}'.");
        return new MissionNumbers(I("RollDie"), I("DetectionConstant"), I("DecoyOfficerPercent"), I("DetectionOfficerPercent"),
            I("DiplomacyOwnLow"), I("DiplomacyOwnHigh"), I("DiplomacyNeutralLow"), I("DiplomacyNeutralHigh"), I("SubdueLow"), I("SubdueHigh"),
            I("InciteSupport"), I("AgentLeadershipDivisor"), I("ResearchSkillGain"), I("GroupSpeed"), I("RunnerLines"), I("MidwifeCharacterId"));
    }
}

/// <summary>
/// Every mission data file, read once and immutable: the MISSNSD records, the Foilable fall-back, the ten *MSTB tables and FOILTB (every row, copied
/// from the Classic files), the numbers, and the decoy table (FDECOYTB; TDECOYTB was identical). Data without a
/// decoy table (<see cref="DecoyTable"/> null) refuses a decoy <c>RuleMissing</c>. rule: m5-missions §Mission records, §Mission tables, §3;
/// B1-own-importer §Work 4 (Missing rules 1 and 2 were filled when the files were copied).
/// </summary>
public sealed class MissionData
{
    public const string RecordsFile = "mission-records.csv", TablesFile = "mission-tables.csv", FoilableFile = "mission-foilable.csv",
        KeyTargetsFile = "assassination-key-targets.csv";
    public const string FoilTable = "FOILTB";
    /// <summary>The escape-duel table (B2d §5). rule: m5-missions §4.</summary>
    public const string EvadeTable = "RLEVADTB";
    /// <summary>ESCAPETB, the prisoner's escape chance (B2e §3 step 5). rule: m5-characters-and-talent §Escape.</summary>
    public const string EscapeTableName = "ESCAPETB";
    /// <summary>The decoy table's name in mission-tables.csv (FDECOYTB and TDECOYTB are byte-identical: one table). rule: B1-own-importer §Work 1, 4.</summary>
    public const string DecoyTableName = "FDECOYTB";

    private readonly SortedDictionary<MissionKind, MissionRecord> _records;
    private readonly SortedDictionary<string, IReadOnlyList<TableRow>> _tables;

    public MissionNumbers Numbers { get; }
    /// <summary>
    /// Key targets of Assassination: character roster id to cap percent (data/design/assassination-key-targets.csv). Empty = none. Lookup only, never iterated.
    /// rule: m5-missions §6a (Decided Paul 2026-10-16; numbers Proposal, missions/09 §4).
    /// </summary>
    public IReadOnlyDictionary<int, int> KeyTargets { get; }
    /// <summary>
    /// Key targets of Assassination only (kinds = assassination): roster id to cap percent. They meet the Assassination key rules (exposure gate,
    /// one capped roll, kill or kidnap) and nothing else: their Abduction and duel capture stay as for any leader. Lookup only, never iterated.
    /// rule: m5-missions §6a (Decided Paul 2026-11-28, card "Kill, but hard": Ledger and Midwife join the key list like Nobody, at most 4% a try).
    /// </summary>
    public IReadOnlyDictionary<int, int> AssassinationKeyTargets { get; }
    /// <summary>The decoy table (FDECOYTB and TDECOYTB are byte-identical: one table). Null = Missing: decoys are refused RuleMissing.</summary>
    public IReadOnlyList<TableRow>? DecoyTable { get; }

    public MissionData(IEnumerable<MissionRecord> records, IReadOnlyDictionary<string, IReadOnlyList<TableRow>> tables, MissionNumbers numbers,
        IReadOnlyList<TableRow>? decoyTable = null, IReadOnlyDictionary<int, int>? keyTargets = null, IReadOnlyDictionary<int, int>? assassinationKeyTargets = null)
    {
        KeyTargets = keyTargets ?? new Dictionary<int, int>();
        AssassinationKeyTargets = assassinationKeyTargets ?? new Dictionary<int, int>();
        _records = new SortedDictionary<MissionKind, MissionRecord>();
        foreach (var r in records)
            if (!_records.TryAdd(r.Kind, r)) throw new DataLoadException($"missions: kind {r.Kind} appears twice.");
        _tables = new SortedDictionary<string, IReadOnlyList<TableRow>>(StringComparer.Ordinal);
        foreach (var kv in tables) _tables[kv.Key] = Check(kv.Key, kv.Value);
        foreach (var r in _records.Values)
            if (r.Table != null && !_tables.ContainsKey(r.Table)) throw new DataLoadException($"missions: kind {r.Kind} names table '{r.Table}' which is not loaded.");
        if (!_tables.ContainsKey(FoilTable)) throw new DataLoadException($"missions: table {FoilTable} is missing.");
        Numbers = numbers;
        DecoyTable = decoyTable == null ? null : Check("decoy", decoyTable);
    }

    private static IReadOnlyList<TableRow> Check(string name, IReadOnlyList<TableRow> rows)
    {
        if (rows.Count == 0) throw new DataLoadException($"missions: table {name} has no rows.");
        for (int i = 1; i < rows.Count; i++)
            if (rows[i].Threshold <= rows[i - 1].Threshold) throw new DataLoadException($"missions: table {name} is not sorted by threshold.");
        return rows.ToList();
    }

    public IReadOnlyCollection<MissionRecord> Records => _records.Values;
    /// <summary>RLEVADTB, the escape duel's table; null when the data has none (the duel is then refused RuleMissing). rule: m5-missions §4 (B2d §5).</summary>
    public IReadOnlyList<TableRow>? Evade => _tables.TryGetValue(EvadeTable, out var t) ? t : null;
    /// <summary>ESCAPETB (B2e §3); null when the data has none (an escape attempt is then refused RuleMissing). rule: m5-characters-and-talent §Escape.</summary>
    public IReadOnlyList<TableRow>? Escape => _tables.TryGetValue(EscapeTableName, out var t) ? t : null;
    public bool TryGet(MissionKind kind, out MissionRecord record) => _records.TryGetValue(kind, out record!);
    public MissionRecord Get(MissionKind kind) => _records.TryGetValue(kind, out var r) ? r : throw new KeyNotFoundException($"No mission record {kind}.");
    public IReadOnlyList<TableRow> Table(string name) => _tables.TryGetValue(name, out var t) ? t : throw new KeyNotFoundException($"No mission table {name}.");
    public IReadOnlyList<TableRow> Foil => _tables[FoilTable];

    /// <summary>The same data with another decoy table, or none (tests).</summary>
    public MissionData WithDecoyTable(IReadOnlyList<TableRow>? decoy) => new(_records.Values, _tables, Numbers, decoy, KeyTargets, AssassinationKeyTargets);

    /// <summary>
    /// Records from data/classic merged with data/design (the design rows: Burn the Books, m5-missions §6b); tables from data/classic; numbers from
    /// data/classic merged with data/design; the rest from data/design. rule: B1-own-importer §Work 3, 4.
    /// </summary>
    public static MissionData Load(string original, string design) => Parse(
        CsvTable.LoadMerged(original, design, RecordsFile), CsvTable.Load(Path.Combine(original, TablesFile)),
        CsvTable.LoadMerged(original, design, MissionNumbers.FileName), CsvTable.Load(Path.Combine(design, FoilableFile)),
        File.ReadAllText(Path.Combine(design, KeyTargetsFile)));

    /// <summary>rule: m5-missions §6a (assassination-key-targets.csv: character, name, cap_percent, source).</summary>
    public static IReadOnlyDictionary<int, int> ParseKeyTargets(string csv) => ParseKeyTargetFile(csv).Both;

    /// <summary>
    /// rule: m5-missions §6a (assassination-key-targets.csv: character, name, cap_percent, source, optional kinds). kinds blank or "both" = a key
    /// target of Assassination and Abduction; "assassination" = of Assassination only (Paul 2026-11-28, Ledger and Midwife).
    /// </summary>
    public static (IReadOnlyDictionary<int, int> Both, IReadOnlyDictionary<int, int> AssassinationOnly) ParseKeyTargetFile(string csv)
    {
        var k = CsvTable.Parse(csv, KeyTargetsFile);
        k.Require("character", "name", "cap_percent", "source");
        bool kinds = k.HasColumn("kinds");
        var both = new Dictionary<int, int>(); var asn = new Dictionary<int, int>(); // lookup only
        for (int r = 0; r < k.RowCount; r++)
        {
            int cap = k.GetInt(r, "cap_percent");
            if (cap < 0 || cap > 100) throw new DataLoadException($"{k.Where(r)}: cap_percent {cap} is not a percent.");
            int id = k.GetInt(r, "character");
            string kind = kinds ? k.Get(r, "kinds").Trim() : "";
            var into = kind is "" or "both" ? both : kind == "assassination" ? asn
                : throw new DataLoadException($"{k.Where(r)}: kinds '{kind}' is not both or assassination.");
            if (both.ContainsKey(id) || asn.ContainsKey(id)) throw new DataLoadException($"{k.Where(r)}: duplicate character.");
            into.Add(id, cap);
        }
        return (both, asn);
    }

    public static MissionData Parse(string recordsCsv, string tablesCsv, string numbersCsv, string foilableCsv, string? keyTargetsCsv = null) =>
        Parse(CsvTable.Parse(recordsCsv, RecordsFile), CsvTable.Parse(tablesCsv, TablesFile), CsvTable.Parse(numbersCsv, MissionNumbers.FileName),
            CsvTable.Parse(foilableCsv, FoilableFile), keyTargetsCsv);

    /// <summary>
    /// The table named <see cref="DecoyTableName"/> in the tables file becomes <see cref="DecoyTable"/> (not a lookup table of a kind); without
    /// it the data has no decoy table. rule: m5-missions §3 decoy phase; B1-own-importer §Work 4.
    /// </summary>
    public static MissionData Parse(CsvTable t, CsvTable tt, CsvTable numbers, CsvTable f, string? keyTargetsCsv = null)
    {
        f.Require("kind", "foilable");
        var foil = new Dictionary<MissionKind, bool>(); // lookup only
        for (int r = 0; r < f.RowCount; r++) foil[ParseKind(f, r)] = f.GetInt(r, "foilable") == 1;

        t.Require("dat_id", "kind", "collective", "hand", "timer_min", "timer_spread", "hidden", "repeats", "table", "special_force_mask");
        var recs = new List<MissionRecord>();
        for (int r = 0; r < t.RowCount; r++)
        {
            var kind = ParseKind(t, r);
            if (Hex(t, r, "dat_id") != (int)kind) throw new DataLoadException($"{t.Where(r)}: dat_id does not match kind {kind}.");
            bool fo;
            if (t.HasColumn("can_resign")) fo = t.GetInt(r, "can_resign") != 0; // rule: B2d §6 (MISSNSD word 15)
            else if (!foil.TryGetValue(kind, out fo)) throw new DataLoadException($"{FoilableFile}: no row for kind {kind}.");
            bool guards = !t.HasColumn("guard_checks") || t.GetInt(r, "guard_checks") != 0; // rule: B2d §2 (MISSNSD word 14)
            string table = t.Get(r, "table").Trim();
            int min = t.GetInt(r, "timer_min"), spread = t.GetInt(r, "timer_spread");
            if (min < 0 || spread < 0) throw new DataLoadException($"{t.Where(r)}: negative timer.");
            recs.Add(new MissionRecord(kind, t.GetInt(r, "collective") == 1, t.GetInt(r, "hand") == 1, min, spread,
                t.GetInt(r, "hidden") == 1, t.GetInt(r, "repeats") == 1, table.Length == 0 ? null : table, Hex(t, r, "special_force_mask"), fo, guards));
        }

        tt.Require("table", "threshold", "value");
        var tables = new SortedDictionary<string, List<TableRow>>(StringComparer.Ordinal);
        for (int r = 0; r < tt.RowCount; r++)
        {
            string name = tt.Get(r, "table").Trim();
            int v = tt.GetInt(r, "value");
            if (v < 0 || v > 100) throw new DataLoadException($"{tt.Where(r)}: value {v} is not a percent.");
            if (!tables.TryGetValue(name, out var list)) tables[name] = list = new List<TableRow>();
            list.Add(new TableRow(tt.GetInt(r, "threshold"), v));
        }
        IReadOnlyList<TableRow>? decoy = null;
        if (tables.TryGetValue(DecoyTableName, out var d)) { decoy = d; tables.Remove(DecoyTableName); }
        var keys = keyTargetsCsv == null ? ((IReadOnlyDictionary<int, int> Both, IReadOnlyDictionary<int, int> AssassinationOnly)?)null : ParseKeyTargetFile(keyTargetsCsv);
        return new MissionData(recs, tables.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<TableRow>)kv.Value, StringComparer.Ordinal),
            MissionNumbers.Parse(numbers), decoy, keys?.Both, keys?.AssassinationOnly);
    }

    private static MissionKind ParseKind(CsvTable t, int r) =>
        Enum.TryParse<MissionKind>(t.Get(r, "kind").Trim(), out var k) && Enum.IsDefined(k) ? k : throw new DataLoadException($"{t.Where(r)}: unknown mission kind '{t.Get(r, "kind")}'.");

    private static int Hex(CsvTable t, int row, string col)
    {
        string v = t.Get(row, col).Trim();
        if (v.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) v = v[2..];
        return int.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int x) ? x
            : throw new DataLoadException($"{t.Where(row)}: '{t.Get(row, col)}' is not a hex number.");
    }
}
