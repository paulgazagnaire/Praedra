namespace Praedra.Core.SpaceBattle;

/// <summary>
/// What a side whose ships must get away can see for itself, for the news of the battle: a small enemy that flies along the edge, far from all the others, looks for them, for nothing else is out there. Only from the view of that side: it tells nothing that the
/// player could not find out. rule: m7-space-battle §30.9 (order 228, T784)
/// </summary>
public static class RimWatch
{
    private const long EdgeMm = 2_000_000;  // so near the edge it flies. DEFAULT
    private const long AloneMm = 3_000_000; // so far from every other enemy ship in sight. DEFAULT
    private const long NearMm = 4_000_000;  // one that a big ship of its own has so near is guarded: everybody sees that they see it. DEFAULT
    private const int AlongTurn = SpaceMath.QuarterTurn / 2; // its bow at most so far off the line of the edge

    /// <summary>The enemy ship that looks for one of ours that it does not see yet; -1 when there is none.</summary>
    public static int LooksFor(SpaceView v, int side)
    {
        if (v.Scene.Task is not { Kind: SpaceTaskKind.Escort } task || task.Side != side || !v.Ships.Any(s => task.Ships.Contains(s.Id) && (s.SeenBy >> 1 - side & 1) == 0)) return -1;
        var foes = v.Ships.Where(s => s.Side != side).OrderBy(s => s.Id).ToList();
        return foes.Find(s => s.Class.Small && !s.Leaving && AlongTheEdge(s.Motion, v.Scene.RadiusMm) && s.Motion.Speed > s.Class.TopSpeed / 2 && foes.TrueForAll(f => f == s || Far(f, s) > AloneMm))?.Id ?? -1;
    }

    /// <summary>
    /// The ship of ours that must get away and that they see now, while no big one of ours is near it; -1 when there is none. Not one that is told to leave: its drive shines, the order itself has said that they see it from then on (§31.7), and nobody has found it.
    /// </summary>
    public static int Found(SpaceView v, int side)
    {
        if (v.Scene.Task is not { Kind: SpaceTaskKind.Escort } task || task.Side != side) return -1;
        return v.Ships.Where(s => task.Ships.Contains(s.Id) && !(v.Data.Params.GuardedShine && s.Order?.Kind == SpaceOrderKind.Retreat) && (s.SeenBy >> 1 - side & 1) != 0 && !v.Ships.Any(f => f.Side == side && f.Id != s.Id && !f.Class.Small && !task.Ships.Contains(f.Id) && Far(f, s) <= NearMm)).Select(s => s.Id).OrderBy(i => i).DefaultIfEmpty(-1).First();
    }

    private static long Far(ShipView a, ShipView b) => SpaceMath.Length(a.Motion.Xmm - b.Motion.Xmm, a.Motion.Ymm - b.Motion.Ymm);
    private static bool AlongTheEdge(Motion m, long radius) =>
        SpaceMath.Length(m.Xmm, m.Ymm) > radius - EdgeMm && Math.Abs(Math.Abs((long)SpaceMath.Delta(SpaceMath.Direction(m.Xmm, m.Ymm), m.H)) - SpaceMath.QuarterTurn) <= AlongTurn;
}
