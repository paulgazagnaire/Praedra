using Praedra.Core.SpaceBattle;

// Players of the Hand for measuring battles. Each gets only what the Hand sees and gives orders a person could give; none of this is in the game.
// rule: 27-work-order-rules-first-scene §Step 3 (the three Hand players)

/// <summary>Every ship attacks the enemy nearest to it and stays on it; with nobody in sight they go and look.</summary>
internal sealed class NearestPlayer : ISpaceCommander
{
    private const int ThinkTicks = 10;
    private int _leg;

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = new List<SpaceOrder>();
        if (v.Tick % ThinkTicks != 0) return orders;
        foreach (var s in v.Ships.Where(s => s.Side == 0 && s.Guns.Any(g => g.ShellsLeft > 0)))
        {
            bool attacks = s.Order?.Kind == SpaceOrderKind.Attack;
            if (attacks && v.Ship(s.Order!.Target) != null) continue;
            if (Nearest(v, s) is { } t) orders.Add(SpaceOrder.Attack(s.Id, t.Id));
            else if (!attacks && s.Order?.Kind != SpaceOrderKind.Move && (s.State & 4) == 0) orders.Add(SpaceOrder.Move(s.Id, Look(v)));
        }
        return orders;
    }

    internal static ShipView? Nearest(SpaceView v, ShipView s) => v.Ships.Where(e => e.Side != 0).OrderBy(e => Far(s, e.Motion)).ThenBy(e => e.Id).FirstOrDefault();
    internal static long Far(ShipView s, in Motion to) => SpaceMath.Length(to.Xmm - s.Motion.Xmm, to.Ymm - s.Motion.Ymm);

    /// <summary>Where an enemy was last seen, else the middle and then four places round it.</summary>
    private (long X, long Y) Look(SpaceView v)
    {
        if (v.Marks.Length > 0) { var m = v.Marks.OrderByDescending(m => m.Tick).ThenBy(m => m.Id).First().Motion; return (m.Xmm, m.Ymm); }
        long far = v.Scene.RadiusMm * 6 / 10;
        return (_leg++ % 5) switch { 0 => (0, 0), 1 => (0, far), 2 => (far, 0), 3 => (-far, -far / 2), _ => (0, -far) };
    }
}
