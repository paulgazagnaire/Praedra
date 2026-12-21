using Praedra.Core.Clock;
using Praedra.Core.Data;

namespace Praedra.Core.Characters;

public enum CharacterKind { Major, Minor }

/// <summary>The seven skills, in the fixed creation draw order. rule: m5-characters-and-talent §Rolling the stats (draw order 1).</summary>
public enum Skill { Diplomacy = 0, Espionage = 1, ShipDesign = 2, TroopTraining = 3, FacilityDesign = 4, Combat = 5, Leadership = 6 }

/// <summary>
/// One character record (data, never changes): identity, skill bases and variances, loyalty, Talent odds and level, the capability flags and the
/// navigator speed. rule: m5-characters-and-talent §The character object. Classic values come from MJCHARSD / MNCHARSD (data/classic/characters.csv,
/// column meaning unverified vs Classic); added heroes from data/design/added-heroes.csv (Proposal stats).
/// </summary>
public sealed record CharacterClass(
    int Id, string Name, Side Side, CharacterKind Kind,
    IReadOnlyList<int> SkillBase, IReadOnlyList<int> SkillVariance,
    int LoyaltyBase, int LoyaltyVariance,
    int TalentProbability, bool KnownTalent, int TalentLevelBase, int TalentLevelVariance,
    bool CanAdmiral, bool CanCommander, bool CanGeneral, bool UnableToBetray, bool TalentTrainer,
    int NavigatorSpeed, bool Added, bool InGame, bool NeverTalented = false, bool CannotDie = false)
{
    public const int SkillCount = 7;

    /// <summary>The rank or title the record's name starts with ("Admiral", "Project Director"), or "" when it has none. Display only: rules,
    /// saves and victory keys use <see cref="Name"/>. Source: data/design/character-ranks.csv (the lore heading is the name without it; Paul 2026-11-22).</summary>
    public string Rank { get; init; } = "";
    private readonly string? _shownName;
    /// <summary>The name shown to the player: <see cref="Name"/> without <see cref="Rank"/> ("Lucan Mordant"). Display only.</summary>
    public string ShownName { get => _shownName ?? Name; init => _shownName = value; }

    public bool Can(CharacterPost post) => post switch
    {
        CharacterPost.Admiral => CanAdmiral, CharacterPost.Commander => CanCommander, CharacterPost.General => CanGeneral, _ => true,
    };
}

public enum StartRule { FixedSystem, FixedHq, RandomLocation, Extras }

/// <summary>One row of start-cast.csv, in file order (= placement order). rule: m5-setup-and-victory §P9.</summary>
public sealed record StartCastRow(int Character, StartRule Rule, string Place, bool Officer);

/// <summary>A victory term naming a character (victory-rules.csv kind CharacterCaptured). rule: m5-setup-and-victory §Victory.</summary>
public sealed record VictoryKey(bool Standard, Side Side, int Character);

/// <summary>One added hero breaking a stat-ceiling rule (the AddedHeroLimits import check). rule: m5-characters-and-talent CH32; heroes/stat-ceiling.</summary>
public sealed record HeroLimitViolation(int Character, string Name, int Rule, string Detail);

/// <summary>One row of character-changes.csv: Praedra's own base and variance for one skill of one record. rule: m5-characters-and-talent §Rolling the stats.</summary>
public readonly record struct SkillChange(int Character, Skill Skill, int Base, int Variance);

/// <summary>One fixed Talent trainer: the character and the Talent he starts with (null = his own). rule: m5-characters-and-talent §Rule (New) 4b.</summary>
public readonly record struct TrainerRow(int Character, int? StartTalent);

/// <summary>
/// The character data files: the 60 original records, the added heroes, the roster (which records are in the game), the navigator table, the
/// start cast and the character terms of the victory rules. Read once, immutable. rule: m5-characters-and-talent §The character object.
/// </summary>
public sealed class CharacterData
{
    public const string OriginalFile = "characters.csv", AddedFile = "added-heroes.csv", RosterFile = "roster.csv",
        NavigatorFile = "navigator_speed.csv", StartCastFile = "start-cast.csv", VictoryFile = "victory-rules.csv",
        RanksFile = "character-ranks.csv", TrainersFile = "talent-trainers.csv", ChangesFile = "character-changes.csv";

    /// <summary>Every record (in the game or not), by id ascending.</summary>
    public IReadOnlyList<CharacterClass> All { get; }
    /// <summary>Records in the game (roster in_game = 1), by id ascending.</summary>
    public IReadOnlyList<CharacterClass> Roster { get; }
    public IReadOnlyList<StartCastRow> StartCast { get; }
    public IReadOnlyList<VictoryKey> VictoryKeys { get; }
    /// <summary>
    /// The fixed Talent trainers (data/design/talent-trainers.csv), by id ascending: who trains and awakens under <see cref="TrainerPick.Pair"/>,
    /// and the Talent each starts with (null = his own). rule: m5-characters-and-talent §Rule (New) 4b (Paul 2026-11-25).
    /// </summary>
    public IReadOnlyList<TrainerRow> Trainers { get; }
    /// <summary>
    /// Praedra's own skill numbers over records (data/design/character-changes.csv), in file order. Not applied to <see cref="All"/>, which keeps
    /// the Classic values: a game applies them through <see cref="WithChanges"/> when GameSettings.CharacterChanges is on (DEFAULT).
    /// </summary>
    public IReadOnlyList<SkillChange> Changes { get; }
    private readonly Dictionary<int, CharacterClass> _byId; // lookup only

    public CharacterData(IEnumerable<CharacterClass> all, IEnumerable<StartCastRow>? startCast = null, IEnumerable<VictoryKey>? victoryKeys = null,
        IEnumerable<TrainerRow>? trainers = null, IEnumerable<SkillChange>? changes = null)
    {
        All = all.OrderBy(c => c.Id).ToList();
        _byId = All.ToDictionary(c => c.Id);
        Roster = All.Where(c => c.InGame).ToList();
        StartCast = (startCast ?? Array.Empty<StartCastRow>()).ToList();
        VictoryKeys = (victoryKeys ?? Array.Empty<VictoryKey>()).ToList();
        Trainers = (trainers ?? Array.Empty<TrainerRow>()).OrderBy(t => t.Character).ToList();
        Changes = (changes ?? Array.Empty<SkillChange>()).ToList();
    }

    /// <summary>A copy with <see cref="Changes"/> written into the records (and no changes left to apply). rule: m5-characters-and-talent §Rolling the stats.</summary>
    public CharacterData WithChanges()
    {
        if (Changes.Count == 0) return this;
        var all = All.ToList();
        foreach (var ch in Changes)
        {
            int i = all.FindIndex(c => c.Id == ch.Character);
            if (i < 0) throw new KeyNotFoundException($"No character record {ch.Character} for a skill change.");
            var sb = all[i].SkillBase.ToList(); var sv = all[i].SkillVariance.ToList();
            sb[(int)ch.Skill] = ch.Base; sv[(int)ch.Skill] = ch.Variance;
            all[i] = all[i] with { SkillBase = sb, SkillVariance = sv };
        }
        return new CharacterData(all, StartCast, VictoryKeys, Trainers);
    }

    /// <summary>Is this character one of the fixed trainers of <see cref="Trainers"/>? rule: m5-characters-and-talent §Rule (New) 4b.</summary>
    public bool IsListedTrainer(int id) => Trainers.Any(t => t.Character == id);

    public CharacterClass Get(int id) => _byId.TryGetValue(id, out var c) ? c : throw new KeyNotFoundException($"No character record {id}.");
    public bool TryGet(int id, out CharacterClass c) => _byId.TryGetValue(id, out c!);

    public static CharacterData Load(string original, string design)
    {
        var nav = new Dictionary<int, int>();
        var nt = CsvTable.Load(Path.Combine(design, NavigatorFile));
        nt.Require("id", "speed");
        for (int r = 0; r < nt.RowCount; r++) nav[nt.GetInt(r, "id")] = nt.GetInt(r, "speed");

        var inGame = new Dictionary<int, bool>();
        var neverTalented = new HashSet<int>(); // membership test only
        var cannotDie = new HashSet<int>(); // membership test only
        var rt = CsvTable.Load(Path.Combine(design, RosterFile));
        rt.Require("id", "in_game");
        // rule: m5-characters-and-talent §Capture, injury, death, freeing 3 (Cannot die, Paul 2026-12-21): 1 = every Kill becomes an Injure
        bool hasDeathless = rt.HasColumn("cannot_die");
        bool hasNever = rt.HasColumn("never_talented"); // m5-characters-and-talent Q17 (Paul 2026-10-18): 1 = never in the talented draw (the Repossessors)
        for (int r = 0; r < rt.RowCount; r++)
        {
            inGame[rt.GetInt(r, "id")] = rt.GetInt(r, "in_game") == 1;
            if (hasNever && rt.Get(r, "never_talented").Trim() == "1") neverTalented.Add(rt.GetInt(r, "id"));
            if (hasDeathless && rt.Get(r, "cannot_die").Trim() == "1") cannotDie.Add(rt.GetInt(r, "id"));
        }

        var all = new List<CharacterClass>();
        all.AddRange(Rows(CsvTable.Load(Path.Combine(original, OriginalFile)), false, nav, inGame, neverTalented, cannotDie));
        all.AddRange(Rows(CsvTable.Load(Path.Combine(design, AddedFile)), true, nav, inGame, neverTalented, cannotDie));
        if (all.Select(c => c.Id).Distinct().Count() != all.Count) throw new DataLoadException("characters: a character id appears twice.");
        foreach (var id in nav.Keys.Concat(inGame.Keys))
            if (!all.Any(c => c.Id == id)) throw new DataLoadException($"characters: id {id} in {RosterFile} or {NavigatorFile} has no record.");
        var changes = ReadChanges(all, Path.Combine(design, ChangesFile));
        ApplyRanks(all, Path.Combine(design, RanksFile));

        var cast = new List<StartCastRow>();
        var ct = CsvTable.Load(Path.Combine(design, StartCastFile));
        ct.Require("character", "rule", "place", "officer");
        for (int r = 0; r < ct.RowCount; r++)
        {
            var rule = Enum.TryParse<StartRule>(ct.Get(r, "rule").Trim(), out var x) ? x : throw new DataLoadException($"{ct.Where(r)}: unknown rule.");
            int id = ct.GetInt(r, "character");
            if (rule != StartRule.Extras && !all.Any(c => c.Id == id && c.InGame)) throw new DataLoadException($"{ct.Where(r)}: character {id} is not in the roster.");
            cast.Add(new StartCastRow(id, rule, ct.Get(r, "place").Trim(), ct.GetInt(r, "officer") == 1));
        }

        var keys = new List<VictoryKey>();
        var vt = CsvTable.Load(Path.Combine(design, VictoryFile));
        vt.Require("mode", "side", "kind", "subject");
        for (int r = 0; r < vt.RowCount; r++)
        {
            if (vt.Get(r, "kind").Trim() != "CharacterCaptured") continue;
            int id = vt.GetInt(r, "subject");
            if (!all.Any(c => c.Id == id && c.InGame)) throw new DataLoadException($"{vt.Where(r)}: victory character {id} is not in the roster."); // m5-setup-and-victory P0.4, V18
            keys.Add(new VictoryKey(vt.Get(r, "mode").Trim() == "Standard", ParseSide(vt.Get(r, "side"), vt, r), id));
        }
        // rule: m5-characters-and-talent §Rule (New) 4b (Paul 2026-11-25): the fixed trainer pairs; an optional file (none = nobody listed)
        var trainers = new List<TrainerRow>();
        string tf = Path.Combine(design, TrainersFile);
        if (File.Exists(tf))
        {
            var tt = CsvTable.Load(tf);
            tt.Require("id", "start_talent");
            for (int r = 0; r < tt.RowCount; r++)
            {
                int id = tt.GetInt(r, "id");
                if (!all.Any(c => c.Id == id && c.InGame)) throw new DataLoadException($"{tt.Where(r)}: trainer {id} is not in the roster.");
                string st = tt.Get(r, "start_talent").Trim();
                trainers.Add(new TrainerRow(id, st.Length == 0 ? null : tt.GetInt(r, "start_talent")));
            }
            if (trainers.Select(t => t.Character).Distinct().Count() != trainers.Count) throw new DataLoadException($"{TrainersFile}: a trainer appears twice.");
        }
        return new CharacterData(all, cast, keys, trainers, changes);
    }

    /// <summary>Reads Praedra's own skill numbers over records: each row sets one skill's base and variance, by the column names of characters.csv
    /// (dip, esp, ship, troop, fac, com, lead). The name must be the record's name exactly, so a wrong id fails the load, and one skill of a record
    /// is set once. A missing file changes nothing. The records are not changed here (see <see cref="WithChanges"/>). rule: m5-characters-and-talent
    /// §Rolling the stats (no clamp: a value may exceed 100).</summary>
    private static List<SkillChange> ReadChanges(List<CharacterClass> all, string path)
    {
        var list = new List<SkillChange>();
        if (!File.Exists(path)) return list;
        var t = CsvTable.Load(path);
        t.Require("id", "name", "skill", "base", "variance");
        var seen = new HashSet<(int, string)>(); // membership test only
        for (int r = 0; r < t.RowCount; r++)
        {
            int id = t.GetInt(r, "id"), b = t.GetInt(r, "base"), v = t.GetInt(r, "variance");
            string name = t.Get(r, "name").Trim(), col = t.Get(r, "skill").Trim();
            var rec = all.FirstOrDefault(c => c.Id == id) ?? throw new DataLoadException($"{t.Where(r)}: character {id} has no record.");
            if (rec.Name != name) throw new DataLoadException($"{t.Where(r)}: '{name}' is not the name of character {id} ('{rec.Name}').");
            int k = Array.IndexOf(SkillColumns, col);
            if (k < 0) throw new DataLoadException($"{t.Where(r)}: unknown skill '{col}'.");
            if (!seen.Add((id, col))) throw new DataLoadException($"{t.Where(r)}: character {id} '{col}' is set twice.");
            if (b < 0 || v < 0) throw new DataLoadException($"{t.Where(r)}: base and variance are 0 or more.");
            list.Add(new SkillChange(id, (Skill)k, b, v));
        }
        return list;
    }

    /// <summary>Splits the rank off the shown name: each row of character-ranks.csv must be "rank name" = the record's name exactly, so a renamed
    /// record fails the load instead of showing a wrong name. A missing file leaves every name whole. Display only (Paul 2026-11-22).</summary>
    private static void ApplyRanks(List<CharacterClass> all, string path)
    {
        if (!File.Exists(path)) return;
        var t = CsvTable.Load(path);
        t.Require("id", "rank", "name");
        for (int r = 0; r < t.RowCount; r++)
        {
            int id = t.GetInt(r, "id");
            string rank = t.Get(r, "rank").Trim(), name = t.Get(r, "name").Trim();
            int i = all.FindIndex(c => c.Id == id);
            if (i < 0) throw new DataLoadException($"{t.Where(r)}: character {id} has no record.");
            if (rank.Length == 0 || name.Length == 0 || all[i].Name != rank + " " + name)
                throw new DataLoadException($"{t.Where(r)}: '{rank} {name}' is not the name of character {id} ('{all[i].Name}').");
            all[i] = all[i] with { Rank = rank, ShownName = name };
        }
    }

    private static Side ParseSide(string s, CsvTable t, int r) => s.Trim() switch
    {
        "Hand" => Side.Hand, "Collective" => Side.Collective, var x => throw new DataLoadException($"{t.Where(r)}: side '{x}'."),
    };

    private static readonly string[] SkillColumns = { "dip", "esp", "ship", "troop", "fac", "com", "lead" };

    private static IEnumerable<CharacterClass> Rows(CsvTable t, bool added, Dictionary<int, int> nav, Dictionary<int, bool> inGame, HashSet<int> neverTalented, HashSet<int> cannotDie)
    {
        t.Require("kind", "name", "id", "collective", "hand", "loy", "loyv", "tprob", "knowntalent", "tlvl", "tlvlv", "admiral", "commander", "general", "nobetray", "trainer");
        for (int r = 0; r < t.RowCount; r++)
        {
            int id = t.GetInt(r, "id");
            bool all = t.GetInt(r, "collective") == 1, emp = t.GetInt(r, "hand") == 1;
            if (all == emp) throw new DataLoadException($"{t.Where(r)}: a character serves exactly one side.");
            var kind = t.Get(r, "kind").Trim() switch
            {
                "major" => CharacterKind.Major, "minor" => CharacterKind.Minor, var k => throw new DataLoadException($"{t.Where(r)}: kind '{k}'."),
            };
            yield return new CharacterClass(id, t.Get(r, "name").Trim(), all ? Side.Collective : Side.Hand, kind,
                SkillColumns.Select(c => t.GetInt(r, c)).ToList(), SkillColumns.Select(c => t.GetInt(r, c + "v")).ToList(),
                t.GetInt(r, "loy"), t.GetInt(r, "loyv"),
                t.GetInt(r, "tprob"), t.GetInt(r, "knowntalent") == 1, t.GetInt(r, "tlvl"), t.GetInt(r, "tlvlv"),
                t.GetInt(r, "admiral") == 1, t.GetInt(r, "commander") == 1, t.GetInt(r, "general") == 1, t.GetInt(r, "nobetray") == 1, t.GetInt(r, "trainer") == 1,
                nav.TryGetValue(id, out var s) ? s : Travel.TravelFormula.DefaultSpeed, // 100 unless listed (Proposal)
                added, inGame.TryGetValue(id, out var g) && g, neverTalented.Contains(id), cannotDie.Contains(id));
        }
    }

    // ------------------------------------------------------------------ AddedHeroLimits (import check, not a game rule)

    /// <summary>Stat-ceiling numbers (heroes/stat-ceiling, Proposal).</summary>
    public const int CeilingLeadership = 89, CeilingOther = 80, CeilingCombat = 95, CeilingTalentProbability = 50, CeilingTalentLevel = 40;

    /// <summary>
    /// The AddedHeroLimits check (DEFAULT on, an import check only): every added record against heroes/stat-ceiling rules 1 (leadership at most 89),
    /// 2 (one signature skill may reach 90 or more, every other at most 80), 3 (combat at most 95), 4 (Talent probability at most 50, level at most
    /// 40, never known Talent, never trainer), 6 (at most two of the three roles) and 7 (some variance). Values are base + variance. The original
    /// records are exempt. rule: m5-characters-and-talent §Rolling the stats, CH32.
    /// </summary>
    public IReadOnlyList<HeroLimitViolation> AddedHeroLimitViolations()
    {
        var res = new List<HeroLimitViolation>();
        foreach (var c in All.Where(c => c.Added))
        {
            int Max(Skill s) => c.SkillBase[(int)s] + c.SkillVariance[(int)s];
            if (Max(Skill.Leadership) > CeilingLeadership) res.Add(new(c.Id, c.Name, 1, $"leadership {Max(Skill.Leadership)}"));
            var high = Enumerable.Range(0, CharacterClass.SkillCount).Select(i => (Skill)i).Where(s => Max(s) > CeilingOther).ToList();
            if (high.Count > 1) res.Add(new(c.Id, c.Name, 2, string.Join(", ", high.Select(s => $"{s} {Max(s)}"))));
            if (Max(Skill.Combat) > CeilingCombat) res.Add(new(c.Id, c.Name, 3, $"combat {Max(Skill.Combat)}"));
            if (c.TalentProbability > CeilingTalentProbability || c.TalentLevelBase + c.TalentLevelVariance > CeilingTalentLevel || c.KnownTalent || c.TalentTrainer)
                res.Add(new(c.Id, c.Name, 4, "Talent"));
            if ((c.CanAdmiral ? 1 : 0) + (c.CanCommander ? 1 : 0) + (c.CanGeneral ? 1 : 0) > 2) res.Add(new(c.Id, c.Name, 6, "three roles"));
            if (c.SkillVariance.All(v => v == 0)) res.Add(new(c.Id, c.Name, 7, "no variance"));
        }
        return res;
    }
}
