namespace Praedra.Core.SpaceBattle;

/// <summary>This part: what single classes can do beside their guns. rule: m7-space-battle §30.6</summary>
public sealed partial class ComputerAdmiral
{
    private const int WinningPercent = 140;        // its side is worth so much more than what is left of the other: nobody is to get away
    private const int Broken = 4;                  // hits: that system is dead
    private const long HuntedMm = 3_500_000;       // a ship with a field that has an enemy so near and no friend at hand is hunted

    /// <summary>
    /// The field: by itself it goes on when somebody in sight wants to leave; the admiral switches it on as soon as it is winning and has lost sight of them, and off when the ship is alone and hunted.
    /// rule: m7-space-battle §21, §30.6
    /// </summary>
    private void Fields()
    {
        if (!_d.Specials) return;
        foreach (var s in _p.Own.Concat(_p.Spent))
        {
            if (s.Field is not { } field) continue;
            long own = _p.Own.Sum(x => Left(x.Class, x.Hull)), foes = _p.Foes.Sum(f => Left(f.Class, f.Hull));
            bool hunted = _p.Seen.Exists(f => Picture.Far(s.Motion, f.M) < HuntedMm) && !_p.Big.Exists(x => x.Id != s.Id && Picture.Far(s.Motion, x.Motion) < HuntedMm);
            bool stops = Cause is { Kind: SpaceTaskKind.Escort } task && !Guards(task); // the task is that nobody leaves
            var want = stops ? FieldSwitch.On : hunted ? FieldSwitch.Off : _stage != Stage.Approach && _p.Seen.Count == 0 && foes > 0 && own * 100 > foes * WinningPercent ? FieldSwitch.On : FieldSwitch.Self;
            if (field.Switch != want) _orders.Add(SpaceOrder.Field(s.Id, want));
        }
    }

    /// <summary>A ship with a hold beam takes hold of what it attacks, if that is a big one and not too big. rule: m7-space-battle §22, §30.6</summary>
    private SpaceOrder WithBeam(ShipView s, SpaceOrder o)
    {
        if (!_d.Specials || o.Kind != SpaceOrderKind.Attack || o.Manner != AttackManner.Close || !s.Class.HasBeam || s.Systems[(int)SpaceSystem.HoldBeam] >= Broken) return o;
        return _p.Foe(o.Target) is { } f && !f.Class.Small && f.Class.LengthMm * 100L < (long)s.Class.LengthMm * _p.View.Data.Params.BeamSizePercent ? o with { Manner = AttackManner.Hold } : o;
    }

    /// <summary>
    /// Ships that cannot hurt anybody, and those that only carry squadrons, keep behind the biggest friend; when the enemy is at them all the same they leave. rule: m7-space-battle §30.5
    /// </summary>
    private void Rear()
    {
        var guard = _p.Big.Where(s => !Rears(s.Class)).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault();
        foreach (var s in _p.Spent)
        {
            if (Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Retreat || Cause is { Kind: SpaceTaskKind.Raid } dock && dock.Ships.Contains(s.Id)) continue; // that one lies in its dock
            bool hunted = _p.Seen.Exists(f => !Rears(f.Class) && Picture.Far(s.Motion, f.M) < HuntedMm);
            if (guard == null || hunted && Picture.Far(s.Motion, guard.Motion) > HuntedMm || !Rears(s.Class)) Away(s); // whoever has lost its guns goes home
            else if (s.Order is not { Kind: SpaceOrderKind.Escort } o || o.Target != guard.Id) Give(SpaceOrder.Escort(s.Id, guard.Id, SpaceMath.HalfTurn));
        }
    }

    /// <summary>It has nothing to do in the line: no gun that hurts a big ship, and room for troops or squadrons. rule: m7-space-battle §30.5</summary>
    private static bool Rears(SpaceClass c) => c.Batteries.IsEmpty || c.Small && c.Hangar > 0 || Picture.Carrier(c);

    /// <summary>Engines far off that nobody goes after yet: the nearest small ship looks who it is, else the nearest big one. rule: m7-space-battle §24, §30.8</summary>
    private void Listen()
    {
        if (_p.Seen.Count > 0) return;
        foreach (var c in _p.View.Contacts)
        {
            if (_p.Own.Exists(s => s.Order?.Contact == c.Number)) continue;
            var s = (_stage == Stage.Search ? _p.Own : _p.Small).Where(s => !Picture.Drifts(s) && s.Order?.Kind != SpaceOrderKind.Retreat && (s.Order?.Contact ?? 0) <= 0)
                .OrderBy(s => !s.Class.Small).ThenBy(s => Picture.Far(s.Motion, (c.X, c.Y))).ThenBy(s => s.Id).FirstOrDefault();
            if (s == null) return;
            _sentTo.Remove(s.Id); _square.Remove(s.Id);
            Give(SpaceOrder.Towards(s.Id, c.Number, s.Class.Small ? AttackManner.KeepAway : AttackManner.Close));
        }
    }
}
