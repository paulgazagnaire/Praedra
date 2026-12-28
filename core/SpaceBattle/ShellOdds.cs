namespace Praedra.Core.SpaceBattle;

/// <summary>
/// How a target lies to whoever looks at it, for everybody who has to reckon how many shells will strike: how far off it is, hull to hull; the angle between that line and its nose; and how fast it goes across the line,
/// millimetres a second. rule: m7-space-battle §12.16
/// </summary>
public readonly record struct ShotLine(long GapMm, int Off, long AcrossMmS)
{
    /// <summary>When nobody says how it lies: at the distance at which most turns are fired, turned half away, at half its speed. DEFAULT. rule: m7-space-battle §12.16</summary>
    public const long CommonGapMm = 2_250_000;

    public static ShotLine Common(SpaceClass target) => new(CommonGapMm, SpaceMath.QuarterTurn / 2, target.TopSpeed / 200);

    public static ShotLine Of(in Motion from, in Motion target, long gapMm)
    {
        long dx = target.Xmm - from.Xmm, dy = target.Ymm - from.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
        return new(gapMm, SpaceMath.Delta(target.H, SpaceMath.Direction(dx, dy)), Math.Abs((long)(((Int128)target.VX * dy - (Int128)target.VY * dx) / d)) / 100);
    }
}

/// <summary>
/// A shell that flies straight on has no chance to hit: it strikes what lies on its way. Whoever has to reckon ahead (a turret that chooses, an admiral, the sand table) needs one all the same, and works it out from the same
/// dials as the shot itself: the gunner's error in the angle and in the speed of the target, the spot he picks on the hull, and how much of the hull, as it is drawn, shows across the line. No draw in it.
/// rule: m7-space-battle §12.16
/// </summary>
public static class ShellOdds
{
    // what the reckoning cannot know: another ship lies in the way, or the target turns or brakes while the shell flies. In hundredths for every kilometre, and so much is left at least. Measured: 56 battles, all fourteen named fights,
    // 46,000 shells. rule: m7-space-battle §12.16
    private const int LostPerKmPercent = 5, SquadronLostPerKmPercent = 35, LeastPercent = 10;
    private const int Parts = 5; // so many spots on the hull and so many errors in the speed are looked at, evenly spread
    private const long RadPerMilliDegree = 17_453; // thousand millionths of a radian

    /// <summary>How much of what a gunner may err holds for this target: as much as is drawn of its length. rule: m7-space-battle §12.15 (order 217)</summary>
    internal static (long Seen, long Of) Drawn(SpaceParams p, SpaceClass target) => p.ErrorByDrawnSize ? (target.BoxLengthMm, target.LengthMm) : (1, 1);

    /// <summary>How many of a thousand shells strike the hull they were meant for.</summary>
    public static int Milli(SpaceParams p, GunKind gun, SpaceClass target, in ShotLine line)
    {
        long sin = Math.Abs(SpaceMath.Sin(line.Off)), cos = Math.Abs(SpaceMath.Cos(line.Off));
        long half = (SpaceMath.Scale(target.BoxLengthMm, sin) + SpaceMath.Scale(target.BoxWidthMm, cos)) / 2, spots = SpaceMath.Scale(target.BoxLengthMm * (long)SpaceBattle.AimsWithin / 1000, sin);
        long far = Math.Max(0, line.GapMm) + (SpaceMath.Scale(target.LengthMm, cos) + SpaceMath.Scale(target.WidthMm, sin)) / 2; // to its middle: distances between hulls are reckoned with the hull of the class (§6.1), only what is struck is the drawn one
        var (seen, of) = Drawn(p, target);
        long angle = Math.Max(1, far * (gun == GunKind.Pulse ? p.PulseAimErrorMilliDegrees : p.AimErrorMilliDegrees) / 1000 * RadPerMilliDegree / 1_000_000 * seen / of);
        long lead = (gun == GunKind.Pulse ? line.AcrossMmS * p.PulseSwingTicks / 10 : p.ShellSpeedMps > 0 ? line.AcrossMmS * (far / p.ShellSpeedMps) / 1000 : 0) * p.LeadErrorPercent / 100 * seen / of;
        long sum = 0;
        for (int i = 0; i < Parts; i++)
            for (int j = 0; j < Parts; j++)
            {
                long at = spots * (2 * i + 1 - Parts) / Parts + lead * (2 * j + 1 - Parts) / Parts;
                long from = Math.Max(-angle, -half - at), to = Math.Min(angle, half - at); // the errors of the angle that still strike
                sum += Math.Max(0, to - from) * 1000 / (2 * angle);
            }
        long left = Math.Max(LeastPercent * 1_000_000L, 100_000_000L - far * (target.Fighter != null ? SquadronLostPerKmPercent : LostPerKmPercent)); // millionths of a hundredth
        return (int)(sum / (Parts * Parts) * left / 100_000_000);
    }
}
