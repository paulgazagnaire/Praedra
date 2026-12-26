namespace Praedra.Core.SpaceBattle;

/// <summary>This part: what single classes can do beside their guns. rule: m7-space-battle §30.6</summary>
public sealed partial class ComputerAdmiral
{
    private const int WinningPercent = 140;        // its side is worth so much more than what is left of the other: nobody is to get away
    private const int Broken = 4;                  // hits: that system is dead
    private const long HuntedMm = 3_500_000;       // a ship with a field that has an enemy so near and no friend at hand is hunted

    private const long GripSpareMm = 1_000_000;    // somebody who leaves so far beyond the reach of a beam is still worth flying after

    /// <summary>
    /// The field: it is on while anybody is on the way out, also when the ship is alone and an enemy near it: that is the moment it is there for. Else it is left to itself; the admiral switches it on as soon as it
    /// is winning and has lost sight of them, and off when the ship is alone and hunted. rule: m7-space-battle §21, §30.6
    /// </summary>
    private void Fields()
    {
        if (!_d.Specials || !_d.Field) return;
        foreach (var s in _p.Own.Concat(_p.Spent))
        {
            if (s.Field is not { } field) continue;
            long own = _p.Own.Sum(x => Left(x.Class, x.Hull)), foes = _p.Foes.Sum(f => Left(f.Class, f.Hull));
            bool hunted = _p.Seen.Exists(f => Picture.Far(s.Motion, f.M) < HuntedMm) && !_p.Big.Exists(x => x.Id != s.Id && Picture.Far(s.Motion, x.Motion) < HuntedMm);
            bool stops = Cause is { Kind: SpaceTaskKind.Escort } task && !Guards(task); // the task is that nobody leaves
            bool runs = _p.Foes.Exists(f => f.Leaving);
            var want = stops || runs ? FieldSwitch.On : hunted ? FieldSwitch.Off : _stage != Stage.Approach && _p.Seen.Count == 0 && foes > 0 && own * 100 > foes * WinningPercent ? FieldSwitch.On : FieldSwitch.Self;
            if (field.Switch != want) _orders.Add(SpaceOrder.Field(s.Id, want));
        }
    }

    private const long SpringSpareMm = 200_000;

    /// <summary>Who waits for them lies still and quiet in its place.</summary>
    private void LieQuiet()
    {
        if (!_d.Spring || !_d.Quiet) return;
        foreach (var s in _p.Big) if (s.Order == null && s.Behaviour != SpaceBehaviour.Passive && _p.Seen.Count == 0) _orders.Add(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
    }

    /// <summary>Those that lie quiet open fire together: when half of them have a big enemy well in reach, or one is about to be seen. null = nobody lies quiet.</summary>
    private bool? Springs()
    {
        var quiet = _d.Spring ? _p.Big.Where(s => s.Behaviour == SpaceBehaviour.Passive).ToList() : new();
        if (quiet.Count == 0) return null;
        var big = _p.Seen.Where(f => !f.Class.Small).ToList();
        return quiet.Count(s => big.Exists(f => Picture.Far(s.Motion, f.M) < s.Class.LongReachMm - SpringSpareMm)) * 2 >= quiet.Count || quiet.Exists(s => s.Showing is { } from && _p.Seen.Exists(f => Picture.Far(s.Motion, f.M) < from.SeenM * 1000L + SpringSpareMm));
    }

    private bool Beams(ShipView s) => _d.Specials && s.Class.HasBeam && s.Systems[(int)SpaceSystem.HoldBeam] < Broken;
    private bool Fits(ShipView s, Known f) => f.Class.LengthMm * 100L < (long)s.Class.LengthMm * _p.View.Data.Params.BeamSizePercent;

    /// <summary>A ship with a hold beam takes hold of what it attacks, if that is a big one and not too big. rule: m7-space-battle §22, §30.6</summary>
    private SpaceOrder WithBeam(ShipView s, SpaceOrder o) =>
        o.Kind == SpaceOrderKind.Attack && o.Manner == AttackManner.Close && _d.Beam && !_p.View.Data.Params.BeamSecond && Beams(s) && _p.Foe(o.Target) is { } f && (_d.BeamSmall || !f.Class.Small) && Fits(s, f) && (!_d.BeamArm || Outreaches(s, f)) ? o with { Manner = AttackManner.Hold } : o;

    /// <summary>Trial: 1 = only a big ship that fights alone, 2 = only against a lone big enemy, 3 = either.</summary>
    private bool Suits(ShipView s, Known f, List<ShipView> own, List<Known> foes)
    {
        bool alone = !own.Exists(x => x.Id != s.Id && !x.Class.Small), lone = !foes.Exists(x => x.Id != f.Id && !x.Class.Small);
        return _d.MannersWhen switch { 1 => alone, 2 => lone, 3 => alone || lone, _ => true };
    }

    /// <summary>
    /// Whoever turns away to leave the battle is held: a ship whose beam nearly reaches one drops what it does and takes hold of it, the dearest first, and each of them only once. rule: m7-space-battle §30.6
    /// </summary>
    private void HoldBack()
    {
        if (!_d.Grip) return;
        var kept = _p.Own.Concat(_p.Spent).Where(Grips).Select(s => s.Order!.Target).ToHashSet();
        foreach (var s in _p.Own.Concat(_p.Spent))
        {
            if (!Beams(s) || Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Retreat || Grips(s)) continue;
            var f = _p.Seen.Where(f => f.Leaving && !kept.Contains(f.Id) && Fits(s, f) && Reaches(s, f, GripSpareMm)).OrderByDescending(f => f.Class.Cost).ThenBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault();
            if (f == null) continue;
            kept.Add(f.Id);
            Give(SpaceOrder.Hold(s.Id, f.Id));
        }
    }

    /// <summary>It holds, or flies to hold, somebody who wants to leave: nothing else counts for it until that one is gone, stays after all or is too far off.</summary>
    private bool Outreaches(ShipView s, Known f) => SpaceBattle.Arm(s.Class, f.Class, _p.View.Data.Params) > 0;

    private bool Grips(ShipView s) => _d.BeamKeep && s.Beam is { Holds: true } b && _p.Foe(b.Target) is { } held && Outreaches(s, held) || s.Order is { Kind: SpaceOrderKind.Attack, Manner: AttackManner.Hold } o && Beams(s) && _p.Foe(o.Target) is { Seen: true, Leaving: true } f && Reaches(s, f, 2 * GripSpareMm);

    private bool Reaches(ShipView s, Known f, long spareMm) => Picture.Far(s.Motion, f.M) < _p.View.Data.Params.BeamReachM * 1000L + (s.Class.LengthMm + f.Class.LengthMm) / 2 + spareMm;

    /// <summary>
    /// Ships that cannot hurt anybody, and those that only carry squadrons, keep behind the biggest friend; when the enemy is at them all the same they leave. rule: m7-space-battle §30.5
    /// </summary>
    private void Rear()
    {
        var guard = _p.Big.Where(s => !Rears(s.Class)).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault();
        foreach (var s in _p.Spent)
        {
            if (Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Retreat || Grips(s) || Cause is { Kind: SpaceTaskKind.Raid } dock && dock.Ships.Contains(s.Id)) continue; // that one lies in its dock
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
        if (_p.Seen.Count > 0 || !_d.Listens) return;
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
