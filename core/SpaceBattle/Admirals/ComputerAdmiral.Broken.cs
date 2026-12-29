namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: the battle is decided, and nobody is made to look for the last ship. Next to nothing is left of its fleet, so each ship does one of two things at once: it goes for the nearest enemy that it can
/// hurt, or, when there is none, it leaves. Where a field lets nobody go they do not run along the edge for minutes: all go for the nearest enemy, guns or not. rule: m7-space-battle §30.6 (board order 154)
/// </summary>
public sealed partial class ComputerAdmiral
{
    private void LastOnes(SpaceView v)
    {
        _p.Look(v);
        if (_p.Seen.Count > 0) _seenAt = v.Tick;
        _stage = Stage.Fight; _thought = null; // should it be more than next to nothing again, it goes on from here
        bool held = _p.View.Trapped != null;
        if (!held && !Stays && (LosesAlone() || Drawn() || NoEnd())) { _enough = true; return; } // from its next thought on it goes home. rule: m7-space-battle §30.6
        foreach (var s in _p.Own.Concat(_p.Spent).OrderBy(s => s.Id).ToList())
        {
            if (Picture.Drifts(s) || s.Docked) continue; // that one lies in its dock. rule: m7-space-battle §31.8
            if (held) _stands.Add(s.Id);
            if (s.Order?.Kind == SpaceOrderKind.Retreat) { if (held) Give(SpaceOrder.Stop(s.Id)); continue; } // whoever goes home goes home, unless it can not
            var prey = _p.Foes.Where(f => Hurts(s, f)).ToList();
            if (prey.Count == 0 && !_stands.Contains(s.Id)) { if (s.CannotLeave == null || s.Order == null) Away(s); continue; }
            if (prey.Count == 0) prey = _p.Foes;
            if (s.Order is { Kind: SpaceOrderKind.Attack } o && prey.Exists(f => f.Id == o.Target && f.Seen)) continue;
            if (prey.OrderBy(f => !f.Seen).ThenBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault() is not { } at) continue;
            if (at.Seen) Give(SpaceOrder.Attack(s.Id, at.Id));
            else if (s.Order is not { Kind: SpaceOrderKind.Move } m || Picture.Far(s.Motion, m.Points[^1]) < DoneMm) Give(SpaceOrder.Move(s.Id, Picture.Far(s.Motion, at.M) < 2 * DoneMm ? (0, 0) : (at.M.Xmm, at.M.Ymm)));
        }
    }
    private readonly SortedSet<int> _stands = new(); // a field has held them: they fight on, also when it goes off again

    /// <summary>Its guns do something to the hull of this enemy, or can bring its shield down first. CIWS alone is nothing to a big ship that has its shield. rule: m7-space-battle §10.7, §12.13</summary>
    private bool Hurts(ShipView s, Known f)
    {
        if (f.Shield > 0 && !f.Class.Small && s.Class.Batteries.All(b => b.Gun == GunKind.Ciws)) return false;
        foreach (var arc in Enum.GetValues<GunArc>()) if (SpaceDamage.PerSecond(_p.View.Data, s.Fighting, arc, f.Fighting) > 0) return true;
        return false;
    }
}
