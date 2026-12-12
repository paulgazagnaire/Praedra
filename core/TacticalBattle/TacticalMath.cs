using Praedra.Core.Battle;

namespace Praedra.Core.TacticalBattle;

/// <summary>A unit as the damage arithmetic sees it: class, hull ratio (milli), shield (milli), weapons hits. Squadrons later (craft, torpedoes).</summary>
public readonly record struct Fighting(TClass Class, long HullRatio, long Shield, int WeaponHits)
{
    public bool ShieldUp => Shield > 0;
}

/// <summary>
/// Today's gun arithmetic (m4-battle-new §2, §8, §12) in integers, thousandths throughout, for the tactical engine and for the scripted admiral's
/// strength check (no floating point anywhere: Admiral change 2). rule: m7-battle-tactical §10, §16.2.
/// </summary>
public sealed class TacticalMath
{
    public TacticalData Data { get; }
    public TacticalParams P { get; }
    private readonly long[]?[] _per;

    public TacticalMath(TacticalData data, TacticalParams p)
    {
        Data = data; P = p;
        _per = new long[data.Classes.Count * data.Classes.Count * 2][];
    }

    /// <summary>guns_active = guns x (4 - hits[weapons]) / 4, four hits = none. rule: m4-battle-new §1 (today)</summary>
    public static int GunsActive(TBattery b, int weaponHits) => weaponHits >= 4 ? 0 : b.Guns * (4 - weaponHits) / 4;

    /// <summary>min(1000, 1000 x shooter maneuver / target maneuver), maneuver floor 1. rule: m4-battle-new §2</summary>
    public static long ManeuverRatio(TClass shooter, TClass target) => Math.Min(1000L, 1000L * shooter.ManeuverOrOne / target.ManeuverOrOne);

    /// <summary>
    /// Value of one shot (milli, before hull ratio) after the multiplier of the layer it meets first; 0 when it cannot hurt (laser or torpedo on a
    /// shield with the switches off, at or below deflection, ion or torpedo on a squadron). rule: m4-battle-new §2, §8, Lead updates 3 and 4 (today)
    /// </summary>
    public long ShotValue(WeaponKind w, long shotMilli, TClass shooter, TClass target, bool shieldUp)
    {
        var row = Data.Weapon(w);
        if (target.IsSquadron)
        {
            long m = row.VsFighter;
            if (m <= 0) return 0;
            if (row.FighterUsesManeuverRatio) m = m * ManeuverRatio(shooter, target) / Milli.One;
            return shotMilli * m / Milli.One;
        }
        if (shieldUp)
        {
            if (w == WeaponKind.LaserCannon && !P.LaserPenetratesShield) return 0;
            if (w == WeaponKind.Torpedo && !P.TorpedoesVsShields) return 0;
            long x = shotMilli * row.VsShield / Milli.One;
            return x <= target.DeflectionMilli ? 0 : x;
        }
        return shotMilli * row.VsHull / Milli.One;
    }

    /// <summary>Per battery: shot value x hit chance / reload (milli dps per gun) against a class in a shield state. Cached.</summary>
    public long[] PerBattery(TClass shooter, TClass target, bool shieldUp)
    {
        int key = (shooter.Index * Data.Classes.Count + target.Index) * 2 + (shieldUp ? 1 : 0);
        var c = _per[key];
        if (c != null) return c;
        var arr = new long[shooter.Batteries.Count];
        for (int i = 0; i < arr.Length; i++)
        {
            var b = shooter.Batteries[i];
            long v = ShotValue(b.Weapon, b.ShotMilli, shooter, target, shieldUp);
            arr[i] = v <= 0 ? 0 : v * Data.Weapon(b.Weapon).HitMilli[(int)target.Size] / Milli.One / Math.Max(1, b.Reload);
            if (v > 0 && arr[i] == 0) arr[i] = 1; // a weapon that can hurt never rates 0
        }
        _per[key] = arr;
        return arr;
    }

    /// <summary>dps (milli) of one side's batteries against a target; reach &lt; 0 ignores range, else only batteries reaching that far count. rule: m4-battle-new §8 (dps)</summary>
    public long ArcDps(TClass shooter, int weaponHits, Arc arc, TClass target, bool shieldUp, int needReach = -1)
    {
        var per = PerBattery(shooter, target, shieldUp);
        long sum = 0;
        for (int i = 0; i < per.Length; i++)
        {
            var b = shooter.Batteries[i];
            if (b.Arc != arc || per[i] <= 0) continue;
            if (needReach >= 0 && b.Reach < needReach) continue;
            sum += GunsActive(b, weaponHits) * per[i];
        }
        return sum;
    }

    /// <summary>facingDps: the best of fore, port, starboard, ignoring range. rule: m4-battle-new §12 (today)</summary>
    public long FacingDps(in Fighting a, in Fighting t)
    {
        long f = ArcDps(a.Class, a.WeaponHits, Arc.Fore, t.Class, t.ShieldUp);
        long p = ArcDps(a.Class, a.WeaponHits, Arc.Port, t.Class, t.ShieldUp);
        long s = ArcDps(a.Class, a.WeaponHits, Arc.Starboard, t.Class, t.ShieldUp);
        return Math.Max(f, Math.Max(p, s));
    }

    /// <summary>shieldFactor = 500 + 500 x shield / pool (milli); 1000 when the pool is 0. rule: m4-battle-new §1 (today)</summary>
    public static long ShieldFactor(TClass c, long shield) => c.ShieldPoolMilli <= 0 ? 1000 : 500 + 500 * Math.Min(shield, c.ShieldPoolMilli) / c.ShieldPoolMilli;

    /// <summary>
    /// CombatStrength(own, versus) in milli: sum over own of d(u) x hullRatio x shieldFactor, d(u) = sum over targets of cost x facingDps / W.
    /// The same formula as today's m4-battle-new §12, in integers. rule: m7-battle-tactical §16.2 (Admiral change 2)
    /// </summary>
    public long Strength(IReadOnlyList<Fighting> own, IReadOnlyList<Fighting> versus)
    {
        if (versus.Count == 0) return 0;
        long w = 0;
        foreach (var t in versus) w += t.Class.Cost;
        if (w <= 0) return 0;
        long total = 0;
        foreach (var u in own)
        {
            long d = 0;
            foreach (var t in versus) d += t.Class.Cost * FacingDps(u, t);
            d /= w;
            total += d * u.HullRatio / Milli.One * ShieldFactor(u.Class, u.Shield) / Milli.One;
        }
        return total;
    }

    /// <summary>The scripted admiral's morale test: own x 100 &lt; threshold x enemy. rule: m7-battle-tactical §16.2</summary>
    public bool ShouldRetreat(long own, long enemy) => enemy > 0 && own * 100 < (long)P.RetreatThresholdPercent * enemy;
}
