namespace Praedra.Core.SpaceBattle;

/// <summary>An enemy as a small ship weighs it.</summary>
internal readonly record struct Foe(int Id, SpaceClass Class, Motion M, long Shield, bool Drifts);

/// <summary>
/// What a small ship at the side of a big friend does by itself: it joins in on an enemy whose shield is down and goes back when that is up again. The simple enemy leads its small
/// ships this way, and a small ship that has fought does it of its own will. rule: m7-space-battle §9, §18.3
/// </summary>
internal static class SmallShips
{
    private const long JoinMm = 4_000_000;        // it joins in when an enemy without a shield is this near
    private const int StayPercent = 50;           // it goes on with its attack until the enemy's shield is back to this share

    // the places round the big one, degrees from the direction to its nearest enemy: behind it, where that enemy's bow does not reach, and for several on different sides.
    // 60 degrees is the least that keeps two of them apart
    public static readonly int[][] Places = { new[] { 180 }, new[] { 140, -140 }, new[] { 120, -120, 180 }, new[] { 150, -150, 90, -90 }, new[] { 120, -120, 180, 60, -60 } };
    public const int ApartDegrees = 60;

    /// <summary>
    /// The enemy to attack: a thin hull first, then the engines of an armoured one, then the rest, the nearest first. The one it attacks already is only left for a better kind or
    /// when its shield is back, and by a ship without a big friend not even then. -1 = none. The enemies are those that its side sees.
    /// </summary>
    public static int Goes(in Motion at, int attacks, bool alone, IReadOnlyList<Foe> enemies)
    {
        var from = at;
        long Far(Foe e) => SpaceMath.Length(e.M.Xmm - from.Xmm, e.M.Ymm - from.Ymm);
        var prey = enemies.Where(e => e.Shield == 0 && Far(e) < JoinMm).OrderBy(Worth).ThenBy(Far).ThenBy(e => e.Id).Select(e => (Foe?)e).FirstOrDefault();
        foreach (var now in enemies)
            if (now.Id == attacks && (alone || Stays(now.Class, now.Shield)) && (prey is not { } p || Worth(p) >= Worth(now))) return attacks;
        return prey?.Id ?? -1;
    }

    /// <summary>A ship under attack whose shield is not back yet: the attack goes on.</summary>
    public static bool Stays(SpaceClass target, long shield) => shield * 100 < target.ShieldMilli * StayPercent;

    /// <summary>What CIWS can do to a ship whose shield is down, best first: shoot a thin hull to pieces, shoot out the engines, only keep the shield down. rule: m7-space-battle §12.10</summary>
    private static int Worth(Foe e) => !e.Class.Armoured ? 0 : !e.Drifts ? 1 : 2;
}
