using Praedra.Core.TacticalBattle;

namespace Praedra.Core.SpaceBattle;

/// <summary>A ship as the damage arithmetic sees it: thousandths of a point.</summary>
public readonly record struct Fighting(SpaceClass Class, long Hull, long Shield, int WeaponHits)
{
    public bool ShieldUp => Shield > 0;
}

/// <summary>
/// The damage arithmetic of the older battle (m7-battle-tactical §10), copied: thousandths, no floating point. T40 holds it against the original.
/// rule: m7-space-battle §12
/// </summary>
public static class SpaceDamage
{
    /// <summary>A system is gone after this many hits.</summary>
    public const int Broken = 4;

    /// <summary>Shells that are left after weapon hits. rule: m7-space-battle §11.6</summary>
    public static int ShellsLeft(int shells, int weaponHits) => weaponHits >= Broken ? 0 : shells * (Broken - weaponHits) / Broken;

    /// <summary>The plates of the biggest ship turn some of these shells away: heavy and pulse, never a torpedo. rule: m7-space-battle §12.11</summary>
    public static bool CanGlance(SpaceWeapon w, SpaceClass target) => target.GlancePercent > 0 && w.Gun is (GunKind.Heavy or GunKind.Pulse);

    /// <summary>Hull in thousandths of the full hull.</summary>
    public static long HullRatio(long hull, SpaceClass c) => c.HullMilli <= 0 ? 0 : Math.Max(0, hull) * Milli.One / c.HullMilli;

    /// <summary>What a ship with so much of its hull still does with a shell, both in thousandths: less with every loss, but never less than its last share. rule: m7-space-battle §12.3</summary>
    public static long Fire(SpaceParams p, long hullRatio) => Math.Max(1000 - (1000 - hullRatio) * p.HullWeakensFirePercent / 100, p.LeastFirePercent * 10L);

    /// <summary>
    /// What one shell does to the layer it meets first, before the hull ratio; 0 when it cannot hurt: CIWS on a shield or on armour, or no more than the deflection.
    /// At the bare engines of an armoured ship CIWS does its damage to them. What glances off an Edict is counted in, unless it comes from behind. rule: m7-space-battle §12.6, §12.10, §12.11
    /// </summary>
    public static long Worth(SpaceWeapon w, long shotMilli, SpaceClass target, bool shieldUp, bool atEngines = false)
    {
        if (target.Fighter != null) return shotMilli * w.VsFighter / Milli.One;
        if (!shieldUp) return w.Light && target.Armoured && !atEngines ? 0 : shotMilli * w.Vs(target) / Milli.One * (CanGlance(w, target) && !atEngines ? 100 - target.GlancePercent : 100) / 100;
        if (w.Light) return 0;
        long x = shotMilli * w.VsShield / Milli.One;
        return x <= target.DeflectionMilli ? 0 : x;
    }

    /// <summary>What one shell does to a squadron, shield or hull alike; one that turns better than the shooter takes less of it. Today. rule: m7-space-battle §14.8, §14.9</summary>
    public static long AtFighter(SpaceWeapon w, long shotMilli, int maneuver, SpaceClass target) =>
        shotMilli * w.VsFighter / Milli.One * (w.ManeuverCounts && target.Maneuver > maneuver ? maneuver : Math.Max(1, target.Maneuver)) / Math.Max(1, target.Maneuver);

    /// <summary>One shell lands on a squadron: its shield soaks first, and what it no longer holds goes on into the hull. Today. rule: m7-space-battle §14.8</summary>
    public static (long Shield, long Hull, bool Bounced) StrikeFighter(SpaceWeapon w, long damage, int percent, int maneuver, SpaceClass target, long shield)
    {
        long x = AtFighter(w, damage, maneuver, target) * percent / 100, soaked = Math.Min(shield, x);
        return (soaked, x - soaked, false);
    }

    /// <summary>One shell lands: what the shield loses, what the hull loses, or it bounces. What CIWS does to an armoured hull is for its engines, if anything. rule: m7-space-battle §12.6, §12.10</summary>
    public static (long Shield, long Hull, bool Bounced) Strike(SpaceWeapon w, long damage, int percent, SpaceClass target, long shield)
    {
        long hull = damage * w.Vs(target) / Milli.One * percent / 100;
        if (shield <= 0) return (0, hull, false);
        long x = damage * w.VsShield / Milli.One;
        if (w.Light || x <= target.DeflectionMilli) return (0, 0, true);
        x = x * percent / 100;
        // the share of the shell that the shield no longer holds goes on into the hull
        return x <= shield ? (x, 0, false) : (shield, hull * (x - shield) / x, false);
    }

    /// <summary>The most the shield can hold at this hull.</summary>
    public static long ShieldCap(SpaceClass c, long hull) => c.ShieldMilli * HullRatio(hull, c) / Milli.One;

    /// <summary>What comes back in a second. rule: m7-space-battle §12.7</summary>
    public static long Regain(SpaceClass c, long hull, int generatorHits) => c.RegenMilli * HullRatio(hull, c) / Milli.One * (Broken - Math.Min(generatorHits, Broken)) / Broken;

    /// <summary>What the dial for all damage leaves of it: whoever reckons how long a ship lasts reckons with this. With shells that hurt nobody (0, tests) everybody reckons as if they did. rule: m7-space-battle §12.6</summary>
    public static long Dialled(SpaceData data, long milli, GunKind gun = GunKind.Heavy, bool atSquadron = false) => Percent(data.Params, gun, atSquadron) is > 0 and var percent ? milli * percent / 100 : milli;

    /// <summary>The dial for what this kind of gun does: a squadron strikes once and flies home, so its torpedoes have one of their own, and so have its guns at another squadron, for a dogfight is over in half a minute. Shells that fly straight strike more often than the dice did, and do so much less each. Where nobody hurts anybody (0, tests) they do not either. rule: m7-space-battle §12.6</summary>
    public static int Percent(SpaceParams p, GunKind gun, bool atSquadron = false) =>
        p.DamagePercent == 0 ? 0 : gun == GunKind.Torpedo ? p.TorpedoPercent : gun == GunKind.Cannon && atSquadron ? p.DogfightPercent
        : gun == GunKind.Ciws && atSquadron ? Math.Max(p.DamagePercent, p.CiwsAtSquadronPercent)
        : p.RealShells && gun is GunKind.Heavy or GunKind.Pulse ? p.ShellDamagePercent : p.DamagePercent;

    /// <summary>How many of a thousand of its shells strike this target: heavy and pulse shells of a ship fly straight on, so by how it lies; else what the dice say for its size. rule: m7-space-battle §12.3, §12.16</summary>
    private static int Chance(SpaceData data, SpaceWeapon w, SpaceClass by, SpaceClass target, ShotLine? line) =>
        data.Params.RealShells && by.Fighter == null && w.Gun is GunKind.Heavy or GunKind.Pulse ? ShellOdds.Milli(data.Params, w.Gun, target, line ?? ShotLine.Common(target)) : w.HitMilli[(int)target.Size];

    /// <summary>Damage a second of one side against a target, hit chance and the dial counted; only guns that reach at least <paramref name="reachMm"/>. Line: how the target lies, when that is known.</summary>
    public static long PerSecond(SpaceData data, in Fighting by, GunArc arc, in Fighting target, long reachMm = 0, bool atEngines = false, ShotLine? line = null)
    {
        long sum = 0, shells = 0;
        foreach (var b in by.Class.Batteries)
        {
            if (b.Arc != arc || b.ReachMm < reachMm) continue;
            var w = data.Weapon(b.Gun);
            long v = Worth(w, b.ShotMilli, target.Class, target.ShieldUp, atEngines);
            if (v <= 0) continue;
            long second = ShellsLeft(b.Shells, by.WeaponHits) * Math.Max(1, v * Chance(data, w, by.Class, target.Class, line) / Milli.One * 10 / b.ReloadTicks);
            if (data.Params.RealShells && b.Gun is GunKind.Heavy or GunKind.Pulse) shells += second; else sum += second;
        }
        return Dialled(data, sum, GunKind.Ciws) + Dialled(data, shells);
    }

    /// <summary>How dangerous a ship is to these: the mean, by cost, of what its best side does to each, its engines counted. rule: m7-space-battle §11.7 (Today)</summary>
    public static long Threat(SpaceData data, in Fighting ship, IEnumerable<Fighting> to)
    {
        long sum = 0, cost = 0;
        foreach (var t in to)
        {
            long best = 0;
            foreach (var arc in new[] { GunArc.Bow, GunArc.Port, GunArc.Starboard }) best = Math.Max(best, PerSecond(data, ship, arc, t, atEngines: true));
            sum += t.Class.Cost * best; cost += t.Class.Cost;
        }
        return cost == 0 ? 0 : sum / cost;
    }

    /// <summary>The target score: threat x the share of the target that <paramref name="perSecond"/> takes away in the time looked at. rule: m7-space-battle §11.7 (Today)</summary>
    public static long Score(SpaceData data, long threat, long perSecond, in Fighting target) =>
        threat * Math.Min(1000, perSecond * data.Params.TargetHorizonS * 1000 / Math.Max(1, target.Hull + target.Shield));
}
