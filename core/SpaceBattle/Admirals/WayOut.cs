namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Whether a ship lives as long as it needs to get away, played on the sand table with what its side knows: for the computer that wants to save a hurt ship, and for the player whose pointer is
/// over Retreat. A guess with no dice in it. rule: m7-space-battle §30.6 (board order 87)
/// </summary>
public static class WayOut
{
    internal const int LongestS = 150;
    private const int MostS = 9999;             // what the player is told at most
    private const long HeldSpareMm = 1_000_000; // an enemy whose hold beam is so far short of it still comes and takes hold. rule: m7-space-battle §30.6
    private const int SparePercent = 110; // it is played so long at most, and a little longer than the way takes. DEFAULT. rule: m7-space-battle §30.6

    /// <summary>The player's question: true when this ship, told to retreat now, is expected to be destroyed before it has jumped. One whose count at the edge runs already needs only what is left of it.</summary>
    public static bool TooLate(SpaceView v, int ship)
    {
        if (v.Ship(ship) is not { } s || s.CannotLeave != null || s.JumpHeld != JumpHold.None || v.Side != s.Side) return false; // who is held is told so already
        var p = new Picture(s.Side);
        p.Look(v);
        var own = p.Own.Concat(p.Spent).ToList(); var foes = p.Foes.ToList();
        if (foes.Count == 0) return false;
        var table = new SandTable(v.Data, v.Scene);
        table.Set(own, foes, p.Waits, v.Tick); table.Bombers(v);
        return !Lives(table, v, own.Select(x => ComputerAdmiral.JobOf(x, own, foes)).ToArray(), own.FindIndex(x => x.Id == ship), s, foes, s.JumpLeft);
    }

    /// <summary>How many seconds a retreat ordered now takes, with its count at the edge, without the spare time that <see cref="TooLate"/> is played with; -1: it cannot leave. For the player's screen.</summary>
    public static int Takes(SpaceView v, int ship) => v.Ship(ship) is { CannotLeave: null } s ? (int)Math.Min(MostS, Way(v, s).Seconds) : -1;

    /// <summary>It lives to jump when it goes now and everybody else does what he does; whoever will be held does not get away.</summary>
    internal static bool Lives(SandTable table, SpaceView v, Job[] jobs, int i, ShipView s, IEnumerable<Known> foes, int counts = -1)
    {
        if (s.JumpHeld != JumpHold.None || foes.Any(f => Holds(v, f, s))) return false;
        var (to, seconds) = counts >= 0 ? ((s.Motion.Xmm, s.Motion.Ymm), (counts + 9) / 10) : Of(v, s);
        var had = jobs[i];
        jobs[i] = ComputerAdmiral.Goes(to, null);
        table.Play(jobs, seconds);
        jobs[i] = had;
        return !table.After[i].Gone;
    }

    /// <summary>An enemy in sight with a hold beam and a shield to draw on that reaches it, or nearly does. rule: m7-space-battle §22.1, §22.2</summary>
    private static bool Holds(SpaceView v, Known f, ShipView s) => f.Seen && f.Class.HasBeam && f.Shield > 0 && s.Class.LengthMm * 100L < (long)f.Class.LengthMm * v.Data.Params.BeamSizePercent
        && Picture.Far(s.Motion, f.M) < v.Data.Params.BeamReachM * 1000L + (s.Class.LengthMm + f.Class.LengthMm) / 2 + HeldSpareMm;

    /// <summary>Where it would leave the field, and how long that takes with its count at the edge: the turn, then straight there at the speed that its engines still give.</summary>
    internal static ((long X, long Y) To, int Seconds) Of(SpaceView v, ShipView s)
    {
        var (to, seconds) = Way(v, s);
        return (to, (int)Math.Min(LongestS, seconds * SparePercent / 100)); // the sand table is not played for longer; what the player reads has no such end
    }

    private static ((long X, long Y) To, long Seconds) Way(SpaceView v, ShipView s)
    {
        var away = SimpleEnemy.Away(v, s);
        (long X, long Y) to = away.Points.IsEmpty ? (s.Motion.Xmm, s.Motion.Ymm) : away.Points[^1];
        long dx = to.X - s.Motion.Xmm, dy = to.Y - s.Motion.Ymm;
        int turn = Math.Abs(SpaceMath.Delta(s.Motion.H, SpaceMath.Direction(dx, dy))) / SpaceMath.Degree, cold = v.Scene.HotUntil(s, v.Data.Params) - v.Tick;
        long flight = SpaceMath.Length(dx, dy) * 1000 / Math.Max(1, Flight.TopSpeed(s.Class, s.Systems[(int)SpaceSystem.Engines])) + s.Class.QuarterTicks * turn / 90;
        return (to, (Math.Max(cold, flight) + v.Data.Params.JumpTicks) / 10); // long: a ship without engines would take thousands of millions of seconds
    }
}
