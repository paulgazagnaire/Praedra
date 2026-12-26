namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Leads a side of a battle of the campaign that no player leads, and knows when it has lost: it runs with everything, at once when it came far too weak, else from the first hit on a hull on as
/// soon as it is worth too little beside the enemies it knows of. Its squadrons, or without any its fastest armed ship, go at the nearest enemy until the others are through half their count at
/// the edge, and leave then too: whoever hunts them sees them go, and has somebody in his way. Whoever cannot leave fights on. Who runs once never comes back. Admiral, 2026-12-26. rule: m7-campaign-battles §Who runs
/// </summary>
public sealed class Withdrawal(int side, bool atOnce, int losing, ISpaceCommander fights) : ISpaceCommander
{
    private const int ThinkTicks = 10; // rule: m7-space-battle §18
    private const int HomeSpare = 50;  // ticks a squadron has left over when it is back in time. DEFAULT
    private bool _begun, _hit, _chosen, _over;

    /// <summary>It has made up its mind to go. The player is told as soon as he sees one of them.</summary>
    public bool Runs { get; private set; }
    /// <summary>The ship that covers the others, by its number; -1 = none, or the squadrons do it. rule: m7-campaign-battles §Who runs</summary>
    public int Guard { get; private set; } = -1;
    /// <summary>Its squadrons cover the others.</summary>
    public bool WingsGuard { get; private set; }

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        if (!_begun) { _begun = true; Runs = atOnce && v.Tick <= ThinkTicks; } // who takes over a battle that goes on already judges it as it is now
        bool now = v.Tick % ThinkTicks == 1; if (!Runs && now) Runs = Lost(v);
        if (!Runs) return fights.Think(v);
        var goes = v.Ships.Where(s => s.Side == side && s.CannotLeave == null).ToList(); var orders = new List<SpaceOrder>();
        if (now && goes.Count > 0)
        {
            if (!_chosen) { _chosen = true; Choose(v, goes); }
            var others = goes.Where(s => s.Id != Guard).ToList();
            _over |= others.All(s => s.LeavesAt >= 0 && s.LeavesAt - v.Tick <= v.Data.Params.JumpTicks / 2) || Nearest(v, goes[0].Motion) == null && v.Marks.IsEmpty;
            foreach (var s in goes)
            {
                if (s.Id == Guard && !_over) { if (Goes(v, s) is { } at) orders.Add(at); }
                else if (s.Order?.Kind != SpaceOrderKind.Retreat) orders.Add(SimpleEnemy.Away(v, s));
            }
            if (WingsGuard) foreach (var f in v.Fighters.Where(f => f.Side == side)) if (Flies(v, f, goes) is { } order) orders.Add(order);
        }
        orders.AddRange(fights.Think(v).Where(o => goes.All(s => s.Id != o.Ship) && !(WingsGuard && v.Fighters.Any(f => f.Id == o.Ship && goes.Any(s => s.Id == f.Carrier)))));
        return orders;
    }

    /// <summary>A hull has been hit, and what is left of this side is worth too little beside what it knows of the other.</summary>
    private bool Lost(SpaceView v)
    {
        _hit |= v.Ships.Any(s => s.Hull < (s.Side == side && v.Scene.Ships[s.Id].HullMilli is >= 0 and var began ? began : s.Class.HullMilli));
        long own = v.Ships.Where(s => s.Side == side).Sum(Worth) + v.Reserve.Sum(i => v.Data[v.Scene.Ships[i].Class].Worth * 100L), theirs = v.Ships.Where(s => s.Side != side).Sum(Worth) + v.Marks.Sum(m => m.Class.Worth * 100L);
        return _hit && own * 100 < theirs * losing;
        static long Worth(ShipView s) => s.Class.Worth * 100L * s.Hull / s.Class.HullMilli;
    }

    private void Choose(SpaceView v, List<ShipView> goes)
    {
        WingsGuard = v.Fighters.Any(f => f.Side == side && goes.Any(s => s.Id == f.Carrier));
        // without them the fastest ship with guns that hurt a shield, the cheaper one of two; it covers somebody or it goes too
        if (!WingsGuard && goes.Count > 1) Guard = goes.Where(s => s.Class.LongReachMm > 0 && s.Guns.Any(g => g.ShellsLeft > 0)).OrderByDescending(s => Flight.TopSpeed(s.Class, s.Systems[(int)SpaceSystem.Engines])).ThenBy(s => s.Class.Worth).ThenBy(s => s.Id).FirstOrDefault()?.Id ?? -1;
    }

    private ShipView? Nearest(SpaceView v, Motion from) => v.Ships.Where(e => e.Side != side).OrderBy(e => Far(from, e.Motion)).ThenBy(e => e.Id).FirstOrDefault();

    /// <summary>The guard at the nearest enemy: at one it sees, else to where the nearest was last.</summary>
    private SpaceOrder? Goes(SpaceView v, ShipView s)
    {
        if (s.Order is { Kind: SpaceOrderKind.Attack } on && v.Ships.Any(e => e.Id == on.Target)) return null;
        if (Nearest(v, s.Motion) is { } e) return SpaceOrder.Attack(s.Id, e.Id);
        return s.Order?.Kind == SpaceOrderKind.Move ? null : ToMark(v, s.Id, s.Motion);
    }

    private static SpaceOrder? ToMark(SpaceView v, int id, Motion from) => v.Marks.OrderBy(m => Far(from, m.Motion)).ThenBy(m => m.Id).FirstOrDefault() is { } m ? SpaceOrder.Move(id, (m.Motion.Xmm, m.Motion.Ymm)) : null;

    /// <summary>A squadron at the nearest enemy, straight in, and home in time: when its ship jumps it has to be aboard.</summary>
    private SpaceOrder? Flies(SpaceView v, FighterView f, List<ShipView> goes)
    {
        if (goes.Find(s => s.Id == f.Carrier) is not { } home) return null;
        long way = f.Motion is { } m ? Far(m, home.Motion) * 1000 / f.Class.TopSpeed : 0;
        if (_over || home.LeavesAt >= 0 && home.LeavesAt - v.Tick <= Math.Max(v.Data.Params.JumpTicks / 2, way + HomeSpare)) return f.Motion == null || f.Order?.Kind == SpaceOrderKind.Recall ? null : SpaceOrder.Recall(f.Id);
        if (Nearest(v, f.Motion ?? home.Motion) is not { } e) return f.Order?.Kind == SpaceOrderKind.Move ? null : ToMark(v, f.Id, f.Motion ?? home.Motion);
        return f.Order is { Kind: SpaceOrderKind.Attack } on && v.Ships.Any(x => x.Id == on.Target) ? f.Waits && !f.GoesIn ? SpaceOrder.Attack(f.Id, on.Target) : null : SpaceOrder.Attack(f.Id, e.Id);
    }

    private static long Far(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);
}
