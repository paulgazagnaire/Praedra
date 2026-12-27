namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: a beginner in command, the grade Easy. It has the guns, the hulls and the eyes of anybody and makes mistakes that one can see and punish: its ships come one after another, each goes for whoever is nearest,
/// and no small one guards a big one. rule: m7-space-battle §30.12 (board order 177)
/// </summary>
public sealed partial class ComputerAdmiral
{
    private readonly SortedDictionary<int, int> _turn = new(); // by ship: how many go before it

    private bool Beginner => _d.OneByOneS > 0;

    /// <summary>It is not this ship's turn yet. Whoever has an enemy nearly in reach waits for nothing.</summary>
    private bool Later(ShipView s)
    {
        if (!Beginner || !_turn.TryGetValue(s.Id, out int turn) || _p.Tick >= turn * _d.OneByOneS * 10) return false;
        foreach (var f in _p.Seen) if (Picture.Far(s.Motion, f.M) < Math.Max(s.Class.LongReachMm, f.Class.LongReachMm) + ContactSpareMm) return false;
        return true;
    }

    /// <summary>One after another, the least one first and the best one last, with each big ship its share of the small ones: everybody straight to where they stood, or at the nearest one in sight.</summary>
    private void OneByOne()
    {
        if (_turn.Count == 0)
        {
            var big = _p.Big.OrderBy(s => s.Class.Worth).ThenBy(s => s.Id).ToList();
            for (int i = 0; i < big.Count; i++) _turn[big[i].Id] = i;
            for (int i = 0; i < _p.Small.Count; i++) _turn[_p.Small[i].Id] = big.Count > 0 ? i % big.Count : i / 2; // without big ones they come in pairs
        }
        long first = 0;
        foreach (var s in _p.Own)
        {
            if (Picture.Drifts(s)) continue;
            first = Math.Max(first, Along(s));
            if (Later(s)) continue;
            if (Nearest(s) is not { } f) Send(s, Spot(s, _theirs), null);
            else if (s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != f.Id) Give(SpaceOrder.Attack(s.Id, f.Id));
        }
        if (first > _way - ThereMm) { _stage = Stage.Search; _quietSince = Math.Max(1, _seenAt); } // it stands where they stood
    }

    private const long BlindMm = 6_000_000;       // an enemy so near to their ship: the bombers start

    /// <summary>
    /// Its bombers do not wait for a shield to fall: they fly at the ship that is nearest to their own, and most of their torpedoes strike the shield. A player can send them like that, too: the same order twice.
    /// rule: m7-space-battle §14.7, §14.17, §30.12
    /// </summary>
    private void BlindWings(SpaceView v)
    {
        if (v.Tick % LookTicks != 1) return;
        foreach (var f in v.Fighters)
        {
            if (f.Side != _side || !f.Class.Fighter!.Bomber || f.State != FighterState.Aboard || f.Torpedoes == 0 || f.Leaves || f.Order != null || v.Ship(f.Carrier) is not { } home) continue;
            var at = v.Ships.Where(s => s.Side != _side && SpaceMath.Length(s.Motion.Xmm - home.Motion.Xmm, s.Motion.Ymm - home.Motion.Ymm) < BlindMm)
                .OrderBy(s => SpaceMath.Length(s.Motion.Xmm - home.Motion.Xmm, s.Motion.Ymm - home.Motion.Ymm)).ThenBy(s => s.Id).FirstOrDefault();
            if (at != null) { _orders.Add(SpaceOrder.Attack(f.Id, at.Id)); _orders.Add(SpaceOrder.Attack(f.Id, at.Id)); }
        }
    }
}
