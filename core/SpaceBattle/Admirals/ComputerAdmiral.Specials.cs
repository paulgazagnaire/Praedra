namespace Praedra.Core.SpaceBattle;

/// <summary>This part: what single classes can do beside their guns. rule: m7-space-battle §30.6</summary>
public sealed partial class ComputerAdmiral
{
    private const int WinningPercent = 140;        // its side is worth so much more than what is left of the other: nobody is to get away
    private const int Broken = 4;                  // hits: that system is dead
    private const long HuntedMm = 3_500_000;       // a ship with a field that has an enemy so near and no friend at hand is hunted

    private const long SpringSpareMm = 200_000;    // whoever lies quiet lets them come so much nearer than its guns reach, and fires so long before it would be seen
    private const long GripSpareMm = 1_000_000;    // somebody who leaves so far beyond the reach of a beam is still worth flying after

    /// <summary>
    /// The field: it is on while anybody is on the way out, also when the ship is alone and an enemy near it: that is the moment it is there for. Else it is left to itself; the admiral switches it on as soon as it
    /// is winning and has lost sight of them, and off when the ship is alone and hunted. It also shuts the way out of the Deep: on from the first enemy lost on when more than eight have come, and not on while ships of
    /// its own wait there, unless all enemies run. rule: m7-space-battle §21, §21.6, §30.6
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
            bool waits = !_p.View.Reserve.IsEmpty, runs = waits ? _p.Foes.Count > 0 && _p.Foes.TrueForAll(f => f.Leaving) : _p.Foes.Exists(f => f.Leaving);
            bool shuts = _d.Shuts && !waits && _p.MoreCome;
            var want = stops || runs || shuts ? FieldSwitch.On : hunted || waits ? FieldSwitch.Off : _stage != Stage.Approach && _p.Seen.Count == 0 && foes > 0 && own * 100 > foes * WinningPercent ? FieldSwitch.On : FieldSwitch.Self;
            if (field.Switch != want) _orders.Add(SpaceOrder.Field(s.Id, want));
        }
    }

    /// <summary>Whoever waits for them in a line lies quiet in it, as long as nobody is in sight. rule: m7-space-battle §24.5, §30.11</summary>
    private void LieQuiet()
    {
        if (!_d.Quiet || _p.Seen.Count > 0) return;
        foreach (var s in _p.Big) if (s.Order == null && s.Behaviour != SpaceBehaviour.Passive) _orders.Add(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
    }

    /// <summary>
    /// Those that lie quiet open fire together, and nobody before: as soon as half of them have a big enemy well in the reach of their guns, or one of them is about to be seen. Whoever is hit is quiet no more, and
    /// does not count. null = nobody lies quiet. rule: m7-space-battle §30.11
    /// </summary>
    private bool? Springs()
    {
        var quiet = _p.Big.Where(s => s.Behaviour == SpaceBehaviour.Passive).ToList();
        if (!_d.Quiet || quiet.Count == 0) return null;
        bool Near(ShipView s, bool big, long mm) => _p.Seen.Exists(f => (!big || !f.Class.Small) && Picture.Far(s.Motion, f.M) < mm);
        return quiet.Count(s => Near(s, true, s.Class.LongReachMm - SpringSpareMm)) * 2 >= quiet.Count || quiet.Exists(s => s.Showing is { } from && Near(s, false, from.SeenM * 1000L + SpringSpareMm));
    }

    private bool Beams(ShipView s) => _d.Specials && s.Class.HasBeam && s.Systems[(int)SpaceSystem.HoldBeam] < Broken;
    private bool Fits(ShipView s, Known f) => f.Class.LengthMm * 100L < (long)s.Class.LengthMm * _p.View.Data.Params.BeamSizePercent;

    /// <summary>
    /// A ship with a hold beam takes hold of what it attacks when that is a big one that it can hold just out of the reach of its guns. Whoever reaches as far as it does is not held in a fight: that only brings both nearer, and
    /// the one that holds loses more often than without its beam. rule: m7-space-battle §22.3, §30.11
    /// </summary>
    private SpaceOrder WithBeam(ShipView s, SpaceOrder o) =>
        o.Kind == SpaceOrderKind.Attack && o.Manner == AttackManner.Close && _d.Beam && Beams(s) && _p.Foe(o.Target) is { } f && !f.Class.Small && Fits(s, f) && SpaceBattle.Arm(s.Class, f.Class, _p.View.Data.Params) > 0
            ? o with { Manner = AttackManner.Hold } : o;

    /// <summary>
    /// From afar and from behind are for a big ship that fights alone. Beside big friends whoever keeps away leaves them alone with the enemy, and whoever goes round comes too late: counted, the side that does so loses more often.
    /// rule: m7-space-battle §23, §30.11
    /// </summary>
    private bool Lonely(ShipView s, List<ShipView> own) => !_d.MannersAlone || !own.Exists(x => x.Id != s.Id && !x.Class.Small);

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
    private bool Grips(ShipView s) => s.Order is { Kind: SpaceOrderKind.Attack, Manner: AttackManner.Hold } o && Beams(s) && _p.Foe(o.Target) is { Seen: true, Leaving: true } f && Reaches(s, f, 2 * GripSpareMm);

    private bool Reaches(ShipView s, Known f, long spareMm) => Picture.Far(s.Motion, f.M) < _p.View.Data.Params.BeamReachM * 1000L + (s.Class.LengthMm + f.Class.LengthMm) / 2 + spareMm;

    /// <summary>
    /// Ships that cannot hurt anybody, and those that only carry squadrons, keep behind the biggest friend; when the enemy is at them all the same they leave. rule: m7-space-battle §30.5
    /// </summary>
    private void Rear()
    {
        var guard = _p.Big.Where(s => !Rears(s.Class) && s.Id != _cover).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault();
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

    /// <summary>Engines far off that nobody goes after yet: the nearest small ship looks who it is, else the nearest big one; never one that is guarded or has its own errand in a task. rule: m7-space-battle §24, §30.8</summary>
    private void Listen()
    {
        if (_p.Seen.Count > 0 || !_d.Listens) return;
        var sent = new HashSet<int>(); // one ship looks at one thing
        foreach (var c in _p.View.Contacts)
        {
            if (_p.Own.Exists(s => s.Order?.Contact == c.Number)) continue;
            var s = (_stage == Stage.Search ? _p.Own : _p.Small).Where(s => !sent.Contains(s.Id) && !_hunters.Contains(s.Id) && !Later(s) && !Picture.Drifts(s) && s.Order?.Kind != SpaceOrderKind.Retreat && (s.Order?.Contact ?? 0) <= 0)
                .OrderBy(s => !s.Class.Small).ThenBy(s => Picture.Far(s.Motion, (c.X, c.Y))).ThenBy(s => s.Id).FirstOrDefault();
            if (s == null) return;
            _sentTo.Remove(s.Id); _square.Remove(s.Id); sent.Add(s.Id);
            Give(SpaceOrder.Towards(s.Id, c.Number, s.Class.Small ? AttackManner.KeepAway : AttackManner.Close));
        }
    }
}
