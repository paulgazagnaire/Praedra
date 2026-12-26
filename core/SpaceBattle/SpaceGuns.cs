using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Data;
using Praedra.Core.TacticalBattle;

namespace Praedra.Core.SpaceBattle;

/// <summary>Cannon and Torpedo are the weapons of squadrons, who have pulse guns too. rule: m7-space-battle §11.2, §14.7, §14.8</summary>
public enum GunKind { Heavy, Pulse, Ciws, Cannon, Torpedo }

/// <summary>The four sides of a ship, in the order in which they fire. rule: m7-space-battle §11.1, §Tick order</summary>
public enum GunArc { Bow, Port, Starboard, Stern }

/// <summary>One turret of the model: its place from the ship's middle in millimetres, plus = to the bow and to starboard. rule: m7-space-battle §16.3</summary>
public sealed record SpaceTurret(string Id, int AlongMm, int AcrossMm, string On);

/// <summary>
/// The guns of one kind on one side. <see cref="Turns"/> lists the shells of each turn, <see cref="Mounts"/> the turrets that take the turns one after
/// another. rule: m7-space-battle §11.2
/// </summary>
public sealed record SpaceBattery(GunKind Gun, GunArc Arc, int ReachMm, int ReloadTicks, long ShotMilli, ImmutableArray<int> Turns, ImmutableArray<int> Mounts)
{
    public int Shells => Turns.Sum();
}

/// <summary>What a gun does to a shield, to a hull, and how often it hits, by the size of its target; thousandths. Today. rule: m7-space-battle §12.3, §12.6</summary>
public sealed record SpaceWeapon(GunKind Gun, long VsShield, long VsHull, ImmutableArray<int> HitMilli)
{
    /// <summary>What it does to a thin hull: CIWS its full damage. rule: m7-space-battle §12.10</summary>
    public long VsThin { get; init; } = VsHull;
    /// <summary>What CIWS does to the shield of a ship without armour; 0 = it bounces off, as it does off the shield of every ship with armour. rule: m7-space-battle §12.13</summary>
    public long VsThinShield { get; init; }
    /// <summary>What it takes off the shield of this ship. rule: m7-space-battle §12.6, §12.13</summary>
    public long VsShieldOf(SpaceClass target) => !Light ? VsShield : target.Armoured ? 0 : VsThinShield;
    /// <summary>CIWS and the autocannons of a squadron, the same weapon: they bounce off the shield of a ship with armour and glance off its hull. rule: m7-space-battle §12.10, §14.7</summary>
    public bool Light => Gun is GunKind.Ciws or GunKind.Cannon;
    /// <summary>What it does to a squadron, and whether a squadron that turns better than the shooter takes less of it. Today. rule: m7-space-battle §14.8, §14.9</summary>
    public long VsFighter { get; init; }
    public bool ManeuverCounts { get; init; }
    public long Vs(SpaceClass target) => target.Armoured ? VsHull : VsThin;
    /// <summary>A draw below it hits.</summary>
    public uint Threshold(SizeClass size) => HitMilli[(int)size] >= 1000 ? uint.MaxValue : (uint)((ulong)HitMilli[(int)size] * 4294967296UL / 1000UL);
}

/// <summary>Reads turrets, batteries and weapons. rule: m7-space-battle §11.2, §Numbers</summary>
internal static class SpaceGuns
{
    public const string TurretsFile = "space-turrets.csv";
    private static readonly string[] Sizes = { "hit_fighter", "hit_small", "hit_medium", "hit_large", "hit_huge" }; // in the order of SizeClass

    public static ImmutableArray<SpaceWeapon> Weapons(CsvTable t, SpaceParams p)
    {
        t.Require("weapon", "vs_capital_shield", "vs_capital_hull", "vs_fighter", "fighter_uses_maneuver_ratio", "hit_fighter", "hit_small", "hit_medium", "hit_large", "hit_huge");
        var all = new List<SpaceWeapon>();
        for (int r = 0; r < t.RowCount; r++)
        {
            string weapon = t.Get(r, "weapon").Trim();
            if ((weapon == "torpedo" ? GunKind.Torpedo : Gun(weapon)) is not GunKind g) continue;
            var w = new SpaceWeapon(g, Milli.Parse(t.Get(r, "vs_capital_shield"), t.Where(r)), Milli.Parse(t.Get(r, "vs_capital_hull"), t.Where(r)), Sizes.Select(c => (int)Milli.Parse(t.Get(r, c), t.Where(r))).ToImmutableArray())
            {
                VsFighter = Milli.Parse(t.Get(r, "vs_fighter"), t.Where(r)), ManeuverCounts = t.GetInt(r, "fighter_uses_maneuver_ratio") != 0,
            };
            all.Add(w);
            // the autocannons of a squadron are the same weapon as CIWS, but keep today's share on a thin hull. rule: m7-space-battle §14.7
            if (g == GunKind.Ciws) all.Add(w with { Gun = GunKind.Cannon });
        }
        all.Sort((a, b) => a.Gun.CompareTo(b.Gun));
        all = all.Select(w => w.Gun == GunKind.Ciws ? w with { VsThin = p.CiwsThinPercent * Milli.One / 100, VsThinShield = p.CiwsThinPercent * p.CiwsShieldPercent * Milli.One / 10_000 } : w).ToList();
        if (all.Count != 5) throw new DataLoadException($"{NewBattleData.TablesFile}: heavy, ion and laser guns and torpedoes must each have one row.");
        return all.ToImmutableArray();
    }

    /// <summary>The guns by the names of the ship data; null for a torpedo. "Pulse" and "CIWS" are what the game calls the ion and the laser guns.</summary>
    public static GunKind? Gun(string weapon) => weapon switch { "heavy_cannon" => GunKind.Heavy, "ion_cannon" => GunKind.Pulse, "laser_cannon" => GunKind.Ciws, _ => null };

    /// <summary>
    /// The guns of a squadron, all out of its nose: today's damage of the whole squadron in a second goes out as one burst of <see cref="Burst"/> shells. And how many
    /// torpedoes it carries, and what one does. rule: m7-space-battle §14.7, §14.8
    /// </summary>
    public static (ImmutableArray<SpaceBattery> Guns, int Torpedoes, SpaceBattery? Tube) OfFighter(string name, CsvTable guns, SpaceParams p)
    {
        var all = ImmutableArray.CreateBuilder<SpaceBattery>();
        int torpedoes = 0;
        SpaceBattery? tube = null;
        for (int g = 0; g < guns.RowCount; g++)
        {
            if (guns.Get(g, "name").Trim() != name) continue;
            string weapon = guns.Get(g, "weapon").Trim();
            long shot = Milli.Parse(guns.Get(g, "shot_damage"), guns.Where(g));
            if (weapon == "torpedo") { torpedoes = guns.GetInt(g, "guns"); tube = new SpaceBattery(GunKind.Torpedo, GunArc.Bow, 0, p.TorpedoPairTicks, shot, ImmutableArray.Create(TorpedoPair), ImmutableArray.Create(0)); continue; }
            var gun = weapon switch { "laser_cannon" => GunKind.Cannon, "ion_cannon" => GunKind.Pulse, _ => throw new DataLoadException($"{guns.Where(g)}: a squadron has no {weapon}.") };
            all.Add(new SpaceBattery(gun, GunArc.Bow, ReachMm(gun, guns.GetInt(g, "range_dat"), p), guns.GetInt(g, "reload_s") * 10, shot * guns.GetInt(g, "guns") / Burst, ImmutableArray.Create(Burst), ImmutableArray.Create(0)));
        }
        return (all.ToImmutable(), torpedoes, tube);
    }

    /// <summary>The shells of a burst. Admiral (S1: 5 to 7 dots). rule: m7-space-battle §14.8</summary>
    public const int Burst = 6;
    public const int TorpedoPair = 2; // rule: m7-space-battle §14.7

    private static GunArc ArcOf(string arc, string where) => arc switch
    {
        "fore" => GunArc.Bow, "port" => GunArc.Port, "starboard" => GunArc.Starboard, "aft" => GunArc.Stern, _ => throw new DataLoadException($"{where}: unknown arc '{arc}'."),
    };

    /// <summary>Range numbers of the ship data to reach. rule: m7-space-battle §Numbers (ReachPerRange)</summary>
    public static int ReachMm(GunKind gun, int range, SpaceParams p) => gun == GunKind.Ciws ? range * p.ReachCiwsPerPointM * 1000 : range * 1_000_000 / p.ReachPointsPerKm;

    /// <summary>The turrets of a class and its batteries in the order they fire: bow, port, starboard, stern, and as in weapons.csv.</summary>
    public static (ImmutableArray<SpaceTurret> Turrets, ImmutableArray<SpaceBattery> Batteries) Of(string name, CsvTable turrets, CsvTable guns, SpaceParams p)
    {
        var at = new List<SpaceTurret>();
        for (int r = 0; r < turrets.RowCount; r++)
            if (turrets.Get(r, "name").Trim() == name && turrets.Get(r, "kind").Trim() == "turret")
                at.Add(new SpaceTurret(turrets.Get(r, "id").Trim(), turrets.GetInt(r, "along_m") * 1000, turrets.GetInt(r, "across_m") * 1000, turrets.Get(r, "on").Trim()));
        var all = new List<SpaceBattery>();
        for (int g = 0; g < guns.RowCount; g++)
        {
            if (guns.Get(g, "name").Trim() != name || Gun(guns.Get(g, "weapon").Trim()) is not GunKind gun) continue;
            var arc = ArcOf(guns.Get(g, "arc").Trim(), guns.Where(g));
            int row = -1;
            for (int r = 0; r < turrets.RowCount; r++)
                if (turrets.Get(r, "name").Trim() == name && turrets.Get(r, "kind").Trim() == "battery" && turrets.Get(r, "gun").Trim() == gun.ToString().ToLowerInvariant()
                    && turrets.Get(r, "arc").Trim() == arc.ToString().ToLowerInvariant()) row = r;
            if (row < 0) throw new DataLoadException($"{TurretsFile}: no turns for the {gun} guns of '{name}' at the {arc}.");
            var turns = turrets.Get(row, "turns").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToImmutableArray();
            var mounts = turrets.Get(row, "mounts").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(id => at.FindIndex(t => t.Id == id)).ToImmutableArray();
            if (mounts.IsEmpty || mounts.Contains(-1)) throw new DataLoadException($"{turrets.Where(row)}: a turret that is not there.");
            if (turns.Sum() != guns.GetInt(g, "guns") || turns.Any(n => n < 1)) throw new DataLoadException($"{turrets.Where(row)}: the turns must add up to {guns.GetInt(g, "guns")} shells.");
            all.Add(new SpaceBattery(gun, arc, ReachMm(gun, guns.GetInt(g, "range_dat"), p), guns.GetInt(g, "reload_s") * 10, Milli.Parse(guns.Get(g, "shot_damage"), guns.Where(g)), turns, mounts));
        }
        return (at.ToImmutableArray(), all.OrderBy(b => b.Arc).ToImmutableArray()); // a stable sort: the guns of one side stay as in weapons.csv
    }
}
