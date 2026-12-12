using Praedra.Core.Battle;
using Praedra.Core.Data;

namespace Praedra.Core.TacticalBattle;

/// <summary>How many tiles a hull covers. rule: m7-battle-tactical §4.1</summary>
public enum Footprint { Single = 0, Line3 = 1, Block3 = 2 }

/// <summary>One battery in thousandths: arc, weapon, guns, shot damage (milli), reload (beats), reach (tiles). rule: m7-battle-tactical §3, §10.</summary>
public sealed record TBattery(Arc Arc, WeaponKind Weapon, int Guns, long ShotMilli, int Reload, int Reach);

/// <summary>One weapon row of the table in thousandths: multipliers and hit thresholds by target size. rule: m4-battle-new §2 (today), m7-battle-tactical §10.</summary>
public sealed class TWeapon
{
    public required WeaponKind Kind { get; init; }
    public required long VsShield { get; init; }
    public required long VsHull { get; init; }
    public required long VsFighter { get; init; }
    public required bool FighterUsesManeuverRatio { get; init; }
    /// <summary>Hit chance in thousandths by <see cref="SizeClass"/>.</summary>
    public required int[] HitMilli { get; init; }
    /// <summary>floor(hit x 2^32): a draw hits when below it. rule: m4-battle-new §Random draws</summary>
    public required uint[] Threshold { get; init; }
}

/// <summary>
/// The combat data of one class for the tactical battle, all integers: today's per-gun data (weapons.csv, combat-ship-stats.csv) in thousandths, plus
/// detection (Classic), Hold beam reach, hyperdrive components and footprint. rule: m7-battle-tactical §3, §4, §10.
/// </summary>
public sealed class TClass
{
    public required string Name { get; init; }
    public required int Index { get; init; }
    public required int Side { get; init; } // 0 Hand, 1 Collective (as Praedra.Core.Clock.Side)
    public required int Cost { get; init; }
    public required long HullMilli { get; init; }
    public required long ShieldPoolMilli { get; init; }
    public required long RegenMilli { get; init; }
    public required long DeflectionMilli { get; init; }
    public required SizeClass Size { get; init; }
    public required int Sublight { get; init; }
    public required int Maneuver { get; init; }
    public required int Hyperdrive { get; init; }
    public required int HyperdriveComponents { get; init; }
    public required int FighterSquadrons { get; init; }
    public required int GravityWell { get; init; }
    public required int HoldBeamPower { get; init; }
    public required int HoldBeamReach { get; init; }
    public required int Detection { get; init; }
    public required int Sight { get; init; }
    public required Footprint Footprint { get; init; }
    public required IReadOnlyList<TBattery> Batteries { get; init; }
    public int Torpedoes { get; init; }
    public long TorpedoMilli { get; init; }
    public int TorpedoReach { get; init; }

    public bool IsSquadron => Size == SizeClass.Fighter;
    public int ManeuverOrOne => Math.Max(1, Maneuver);
    public int FootprintTiles => Footprint switch { Footprint.Line3 => 3, Footprint.Block3 => 9, _ => 1 };
    public bool HasWeapon => Batteries.Count > 0 || Torpedoes > 0;
    public int LongestReach
    {
        get
        {
            int r = TorpedoReach;
            foreach (var b in Batteries) r = Math.Max(r, b.Reach);
            return r;
        }
    }
}

/// <summary>
/// The class table of the tactical battle, read from the CSVs as text and turned into thousandths (no floating point in the folder: Admiral change 2).
/// rule: m7-battle-tactical §3 (scale table), §4.1 (footprints), §10 (today's gun data).
/// </summary>
public sealed class TacticalData
{
    public const string FootprintsFile = "tactical-footprints.csv";

    private readonly SortedDictionary<string, TClass> _byName;
    private readonly TWeapon[] _weapons;
    public IReadOnlyList<TClass> Classes { get; }
    public TWeapon Weapon(WeaponKind k) => _weapons[(int)k];

    private TacticalData(SortedDictionary<string, TClass> byName, TWeapon[] weapons)
    {
        _byName = byName; _weapons = weapons;
        Classes = byName.Values.OrderBy(c => c.Index).ToList();
    }

    public TClass Class(string name) => _byName.TryGetValue(name, out var c) ? c : throw new DataLoadException($"tactical battle: no class named '{name}'.");
    public bool TryClass(string name, out TClass c) => _byName.TryGetValue(name, out c!);

    private static readonly Lazy<TacticalData> _default = new(() => Load(Path.Combine(Setup.GameData.FindRepoRoot(), "data"), new TacticalParams()));
    /// <summary>The repository's data with default parameters.</summary>
    public static TacticalData Default => _default.Value;

    /// <summary>Loads from <c>data/</c> (design and classic folders). rule: m7-battle-tactical §3.</summary>
    public static TacticalData Load(string dataDir, TacticalParams p)
    {
        string design = Path.Combine(dataDir, "design"), classic = Path.Combine(dataDir, "classic");
        var stats = CsvTable.Load(Path.Combine(design, NewBattleData.StatsFile));
        var weapons = CsvTable.Load(Path.Combine(design, NewBattleData.WeaponsFile));
        var tables = CsvTable.Load(Path.Combine(design, NewBattleData.TablesFile));
        var caps = CsvTable.Load(Path.Combine(classic, "capital-ships.csv"));
        var fighters = CsvTable.Load(Path.Combine(classic, "fighters.csv"));
        var feet = CsvTable.Load(Path.Combine(design, FootprintsFile));
        return Build(stats, weapons, tables, caps, fighters, feet, p);
    }

    private static TacticalData Build(CsvTable st, CsvTable wt, CsvTable tt, CsvTable caps, CsvTable fighters, CsvTable feet, TacticalParams p)
    {
        var w = ParseTables(tt);
        st.Require("name", "id", "side", "cost", "hull", "shield_pool", "shield_regen_per_s", "shield_deflection", "size_class", "sublight",
            "maneuver", "hyperdrive", "fighter_squadrons", "gravity_well", "Hold beam");
        wt.Require("name", "arc", "weapon", "guns", "shot_damage", "reload_s", "range_dat");
        caps.Require("name", "detection", "hold_beam_range", "hyperdrive", "hyperdrive_if_damaged");
        fighters.Require("name", "detection");
        feet.Require("name", "footprint", "source");

        var detection = new Dictionary<string, int>(StringComparer.Ordinal); // lookup only
        var holdRange = new Dictionary<string, int>(StringComparer.Ordinal);
        var components = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int r = 0; r < caps.RowCount; r++)
        {
            string n = caps.Get(r, "name").Trim();
            detection[n] = caps.GetInt(r, "detection");
            holdRange[n] = caps.GetInt(r, "hold_beam_range");
            // rule: m4-battle-new §1 (Traced): two hyperdrive components when hyperdrive_if_damaged > 0
            components[n] = (caps.GetInt(r, "hyperdrive") != 0 ? 1 : 0) + (caps.GetInt(r, "hyperdrive_if_damaged") != 0 ? 1 : 0);
        }
        for (int r = 0; r < fighters.RowCount; r++) detection[fighters.Get(r, "name").Trim()] = fighters.GetInt(r, "detection");
        var foot = new Dictionary<string, Footprint>(StringComparer.Ordinal);
        for (int r = 0; r < feet.RowCount; r++)
            foot[feet.Get(r, "name").Trim()] = feet.Get(r, "footprint").Trim() switch
            {
                "single" => Footprint.Single, "line3" => Footprint.Line3, "block3" => Footprint.Block3,
                var x => throw new DataLoadException($"{feet.Where(r)}: unknown footprint '{x}'."),
            };

        var batteries = new Dictionary<string, List<TBattery>>(StringComparer.Ordinal);
        var torp = new Dictionary<string, (int Count, long Dmg, int Reach)>(StringComparer.Ordinal);
        for (int r = 0; r < wt.RowCount; r++)
        {
            string name = wt.Get(r, "name").Trim();
            var weapon = ParseWeapon(wt.Get(r, "weapon").Trim(), wt.Where(r));
            int guns = wt.GetInt(r, "guns"), range = wt.GetInt(r, "range_dat");
            long dmg = Milli.Parse(wt.Get(r, "shot_damage"), wt.Where(r));
            int reach = Reach(range, p);
            if (weapon == WeaponKind.Torpedo) { torp[name] = (guns, dmg, reach); continue; }
            if (!batteries.TryGetValue(name, out var list)) batteries[name] = list = new List<TBattery>();
            list.Add(new TBattery(ParseArc(wt.Get(r, "arc").Trim(), wt.Where(r)), weapon, guns, dmg, wt.GetInt(r, "reload_s"), reach));
        }

        var rows = new List<(int Id, int Row)>();
        for (int r = 0; r < st.RowCount; r++) rows.Add((st.GetInt(r, "id"), r));
        rows.Sort((a, b) => a.Id.CompareTo(b.Id));
        var byName = new SortedDictionary<string, TClass>(StringComparer.Ordinal);
        int index = 0;
        foreach (var (_, r) in rows)
        {
            string name = st.Get(r, "name").Trim();
            string side = st.Get(r, "side").Trim();
            int det = detection.TryGetValue(name, out var d) ? d : throw new DataLoadException($"{st.Where(r)}: no Classic detection for '{name}'.");
            torp.TryGetValue(name, out var tp);
            int hold = st.GetInt(r, "Hold beam");
            var c = new TClass
            {
                Name = name, Index = index++, Side = side.Equals("Collective", StringComparison.OrdinalIgnoreCase) ? 1 : 0, Cost = st.GetInt(r, "cost"),
                HullMilli = Milli.Parse(st.Get(r, "hull"), st.Where(r)), ShieldPoolMilli = Milli.Parse(st.Get(r, "shield_pool"), st.Where(r)),
                RegenMilli = Milli.Parse(st.Get(r, "shield_regen_per_s"), st.Where(r)), DeflectionMilli = Milli.Parse(st.Get(r, "shield_deflection"), st.Where(r)),
                Size = ParseSize(st.Get(r, "size_class").Trim(), st.Where(r)), Sublight = st.GetInt(r, "sublight"), Maneuver = st.GetInt(r, "maneuver"),
                Hyperdrive = st.GetInt(r, "hyperdrive"), HyperdriveComponents = components.TryGetValue(name, out var hc) ? hc : (st.GetInt(r, "hyperdrive") > 0 ? 1 : 0),
                FighterSquadrons = st.GetInt(r, "fighter_squadrons"), GravityWell = st.GetInt(r, "gravity_well"), HoldBeamPower = hold,
                HoldBeamReach = holdRange.TryGetValue(name, out var hr) && hr > 0 ? Reach(hr, p) : 0,
                Detection = det, Sight = p.SightBase + det / p.SightPerTile, // rule: m7-battle-tactical §3 (sight)
                Footprint = foot.TryGetValue(name, out var f) ? f : Footprint.Single,
                Batteries = batteries.TryGetValue(name, out var bl) ? bl : new List<TBattery>(),
                Torpedoes = tp.Count, TorpedoMilli = tp.Dmg, TorpedoReach = tp.Reach,
            };
            if (!byName.TryAdd(name, c)) throw new DataLoadException($"{st.Where(r)}: duplicate class '{name}'.");
        }
        foreach (var n in foot.Keys.OrderBy(x => x, StringComparer.Ordinal))
            if (!byName.ContainsKey(n)) throw new DataLoadException($"{FootprintsFile}: '{n}' is not a class.");
        return new TacticalData(byName, w);
    }

    /// <summary>reach tiles = max(1, floor(range x RangeNum / RangeDen)). rule: m7-battle-tactical §3 (7.5 range units per tile)</summary>
    public static int Reach(int rangeDat, TacticalParams p) => Math.Max(1, rangeDat * p.RangeNum / p.RangeDen);

    private static TWeapon[] ParseTables(CsvTable t)
    {
        t.Require("weapon", "vs_capital_shield", "vs_capital_hull", "vs_fighter", "fighter_uses_maneuver_ratio",
            "hit_huge", "hit_large", "hit_medium", "hit_small", "hit_fighter");
        var result = new TWeapon?[4];
        for (int r = 0; r < t.RowCount; r++)
        {
            var kind = ParseWeapon(t.Get(r, "weapon").Trim(), t.Where(r));
            string W = t.Where(r);
            var hit = new[] { "hit_fighter", "hit_small", "hit_medium", "hit_large", "hit_huge" }.Select(c => (int)Milli.Parse(t.Get(r, c), W)).ToArray();
            var thr = new uint[5];
            for (int i = 0; i < 5; i++)
            {
                if (hit[i] < 0 || hit[i] > 1000) throw new DataLoadException($"{W}: hit chance outside 0..1.");
                // rule: m4-battle-new §Random draws (threshold = floor(hitChance x 2^32); 1.0 always hits)
                thr[i] = hit[i] >= 1000 ? uint.MaxValue : (uint)((ulong)hit[i] * 4294967296UL / 1000UL);
            }
            result[(int)kind] = new TWeapon
            {
                Kind = kind, VsShield = Milli.Parse(t.Get(r, "vs_capital_shield"), W), VsHull = Milli.Parse(t.Get(r, "vs_capital_hull"), W),
                VsFighter = Milli.Parse(t.Get(r, "vs_fighter"), W), FighterUsesManeuverRatio = t.GetInt(r, "fighter_uses_maneuver_ratio") != 0,
                HitMilli = hit, Threshold = thr,
            };
        }
        for (int i = 0; i < 4; i++) if (result[i] == null) throw new DataLoadException($"{NewBattleData.TablesFile}: no row for weapon '{(WeaponKind)i}'.");
        return result!;
    }

    private static WeaponKind ParseWeapon(string s, string where) => s switch
    {
        "heavy_cannon" => WeaponKind.HeavyCannon, "ion_cannon" => WeaponKind.IonCannon, "laser_cannon" => WeaponKind.LaserCannon,
        "torpedo" => WeaponKind.Torpedo, _ => throw new DataLoadException($"{where}: unknown weapon '{s}'."),
    };

    private static Arc ParseArc(string s, string where) => s switch
    {
        "fore" => Arc.Fore, "aft" => Arc.Aft, "port" => Arc.Port, "starboard" => Arc.Starboard,
        _ => throw new DataLoadException($"{where}: unknown arc '{s}'."),
    };

    private static SizeClass ParseSize(string s, string where) => s switch
    {
        "fighter" => SizeClass.Fighter, "small" => SizeClass.Small, "medium" => SizeClass.Medium, "large" => SizeClass.Large, "huge" => SizeClass.Huge,
        _ => throw new DataLoadException($"{where}: unknown size_class '{s}'."),
    };
}

/// <summary>Decimal text to thousandths without floating point ("0.167" = 167, "40" = 40000; digits past the third are dropped). rule: m7-battle-tactical §10 (milli).</summary>
public static class Milli
{
    public const long One = 1000;

    public static long Parse(string text, string where)
    {
        var s = text.Trim();
        if (s.Length == 0) throw new DataLoadException($"{where}: empty number.");
        bool neg = s[0] == '-';
        if (neg || s[0] == '+') s = s[1..];
        int dot = s.IndexOf('.');
        string whole = dot < 0 ? s : s[..dot], frac = dot < 0 ? "" : s[(dot + 1)..];
        if (whole.Length == 0) whole = "0";
        if (!whole.All(char.IsAsciiDigit) || !frac.All(char.IsAsciiDigit)) throw new DataLoadException($"{where}: '{text}' is not a number.");
        frac = (frac + "000")[..3];
        long v = long.Parse(whole, System.Globalization.CultureInfo.InvariantCulture) * 1000 + long.Parse(frac, System.Globalization.CultureInfo.InvariantCulture);
        return neg ? -v : v;
    }
}
