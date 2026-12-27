namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: one friend with CIWS stays beside the ships that squadrons fly in at under their shield. The other way round does not work: a troop ship makes 56 m/s, a Warrant in the line 112. rule: m7-space-battle §14.16, §30.5
/// </summary>
public sealed partial class ComputerAdmiral
{
    private bool _squadrons;  // one of the enemy's was seen in flight
    private int _cover = -1;  // the ship that does it

    private void Cover()
    {
        if (Beginner) return; // nobody guards anybody. rule: m7-space-battle §30.12
        _squadrons |= _p.View.Fighters.Any(f => f.Side != _side);
        int number = _p.View.Data.Params.CoverGuns;
        var ward = !_squadrons ? null : _p.Own.Concat(_p.Spent).Where(s => s.Class.Small && Ciws(s) < number).OrderByDescending(s => s.Class.Cost).ThenBy(s => s.Id).FirstOrDefault();
        // a small one if there is one, and never the only big one
        bool Can(ShipView s) => s.Id != ward!.Id && s.Order?.Kind != SpaceOrderKind.Retreat && !Picture.Drifts(s) && Ciws(s) + Ciws(ward) >= number && (s.Class.Small || _p.Big.Count > 1) && !(Cause is { } task && Kept(task, s));
        var guard = ward == null ? null : _p.Own.Find(s => s.Id == _cover && Can(s)) ?? _p.Own.Where(Can).OrderBy(s => !s.Class.Small).ThenBy(s => Picture.Far(s.Motion, ward.Motion)).ThenBy(s => s.Id).FirstOrDefault();
        _cover = guard?.Id ?? -1;
        if (guard == null) return;
        _hunters.Add(guard.Id); _orders.RemoveAll(o => o.Ship == guard.Id && o.Kind != SpaceOrderKind.Behaviour);
        if (guard.Order is not { Kind: SpaceOrderKind.Escort } o || o.Target != ward!.Id) Give(SpaceOrder.Escort(guard.Id, ward!.Id, SpaceMath.HalfTurn));
        // a Writ is hardly faster than a troop ship: until the ring is round it, that one stops and waits for its guard. Coming to meet it they flew past each other (in the ring for 54 of 100 seconds), as its
        // escort they flew side by side for ever (71, some never); waiting 87 (24 starts, 2026-12-25)
        if (!ward!.Uncovered || ward.Order?.Kind == SpaceOrderKind.Retreat || _orders.Exists(q => q.Ship == ward.Id && q.Kind == SpaceOrderKind.Retreat)) return;
        _hunters.Add(ward.Id); _orders.RemoveAll(q => q.Ship == ward.Id);
        if (ward.Order != null) Give(SpaceOrder.Stop(ward.Id));
    }

    private static int Ciws(ShipView s) { int n = 0; foreach (var g in s.Guns) if (g.Gun == GunKind.Ciws) n += g.ShellsLeft; return n; }
}
