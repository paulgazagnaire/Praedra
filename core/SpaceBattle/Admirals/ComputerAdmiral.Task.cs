using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>This part: a battle that is about certain ships. Whoever came for them goes for them, whoever guards them gets them out. rule: m7-space-battle §31.7, §31.8, §30.9</summary>
public sealed partial class ComputerAdmiral
{
    private const long BehindMm = 2_500_000;      // nobody has seen them yet: they are looked for so far behind the enemy's big ship that is nearest. DEFAULT. rule: m7-space-battle §30.9
    private const long OutMm = 4_500_000;        // a guarded big ship lies so far behind the biggest of its guards, seen from the nearest big enemy. DEFAULT. rule: m7-space-battle §30.9
    private const int ClearWays = 16;            // so many ways it looks at when it has been got round. DEFAULT
    private const long SafeMm = 7_000_000;       // so far from every big enemy it is safe, farther is no better. DEFAULT
    private const int WaySteps = 8;               // at so many places on a way it looks how near they are. DEFAULT
    private const long AnewMm = 1_500_000;       // and goes to another place when that one has moved so far. DEFAULT
    private const long TrapMm = 6_000_000;        // and a ship whose field holds them so far in the direction that they are told
    private const int AnewTicks = 300;            // so often they take a new bearing on it while they see nobody
    private const int EarlyTicks = 200;           // the guarded ships set out so long before their drives are ready
    private readonly SortedSet<int> _hunters = new(); // the ships that this part leads now: the small ones that go for them

    /// <summary>What it knows of the task; null = nothing, or there is none.</summary>
    private SpaceTask? Cause => _d!.TaskPercent > 0 ? _p.View.Scene.Task : null;
    private bool Guards(SpaceTask task) => task.Side == _side;

    /// <summary>It came for certain ships, and they must not get away. It waits for nobody then, neither at home nor on the way. rule: m7-space-battle §30.9</summary>
    private bool Hunts => Cause is { Kind: SpaceTaskKind.Escort or SpaceTaskKind.Raid } task && !Guards(task);

    /// <summary>The one of them on which all big guns are turned as soon as it is in sight: the nearest to the biggest ship. rule: m7-space-battle §30.9</summary>
    private Known? Quarry => !Hunts || _p.Big.Count == 0 ? null : _p.Foes.Where(f => f.Seen && Cause!.Ships.Contains(f.Id)).OrderBy(f => Picture.Far(_p.Big[0].Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault();

    /// <summary>The enemy ships that decide the task: those that it came for; for the guard of an escort the ones whose field keeps his ships here, for the guard of a place whoever stands there.</summary>
    private bool Decides(SpaceTask task, Known f) => !Guards(task) ? task.Ships.Contains(f.Id) : task.Kind == SpaceTaskKind.Escort && f.Class.HasField || AtGoal(f.Class, f.M);

    /// <summary>
    /// The ships the battle is about count together as much as all that it fights with, whatever they cost: else nobody would turn his guns from a Mandate to a troop ship.
    /// </summary>
    private (ImmutableArray<int>, int)? About()
    {
        if (Cause is not { } task) return null;
        var ships = task.Ships.Concat(_p.Foes.Where(f => Guards(task) && Decides(task, f)).Select(f => f.Id)).Concat(_p.Own.Where(s => Keeps(task, s) || !Guards(task) && AtGoal(s.Class, s.Motion)).Select(s => s.Id)).ToImmutableArray();
        return (ships, _p.Own.Concat(_p.Spent).Sum(s => s.Class.Worth) * _d!.TaskPercent / 100 / Math.Max(1, ships.Length));
    }

    /// <summary>One's own ship whose field keeps them here: when it is lost they are gone.</summary>
    private bool Keeps(SpaceTask task, ShipView s) => !Guards(task) && task.Kind == SpaceTaskKind.Escort && s.Class.HasField;

    /// <summary>What must not be lost: that one, and the ships that it brings out of here.</summary>
    private bool Kept(SpaceTask task, ShipView s) => Keeps(task, s) || Guards(task) && task.Kind == SpaceTaskKind.Escort && task.Ships.Contains(s.Id);

    /// <summary>That ship, when it is a small one, keeps behind the biggest friend, on the side away from the enemy, and fires from there; so does a guarded one that cannot leave yet.</summary>
    private void Shelter()
    {
        if (Cause is not { } task || _p.Big.Concat(_p.Small).Where(s => !Kept(task, s) && !Picture.Drifts(s) && s.Id != _cover).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault() is not { } guard) return;
        foreach (var s in _p.Own.Where(s => Kept(task, s) && (s.Class.Small || !Hunts) && s.Id != _rushes && !Picture.Drifts(s) && s.Order?.Kind != SpaceOrderKind.Retreat))
        {
            _hunters.Add(s.Id); _orders.RemoveAll(o => o.Ship == s.Id);
            if (!s.Class.Small && Guards(task) && !Beginner) // it is what they came for: it does not come along to the guns, it lies out of their reach until the way is free. rule: m7-space-battle §30.9
            {
                if (OutOfReach(s, guard) is { } p && (s.Order is not { Kind: SpaceOrderKind.Move } m || SpaceMath.Length(m.Points[^1].X - p.Item1, m.Points[^1].Y - p.Item2) > AnewMm)) Give(SpaceOrder.Move(s.Id, p));
                continue;
            }
            if (s.Order is not { Kind: SpaceOrderKind.Escort } o || o.Target != guard.Id) Give(SpaceOrder.Escort(s.Id, guard.Id, SpaceMath.HalfTurn));
        }
    }

    /// <summary>The raid is done: what it came for is destroyed, and now it wants to get home. rule: m7-space-battle §31.8</summary>
    private bool Done() => Cause is { Kind: SpaceTaskKind.Raid } task && !Guards(task) && _p.View.TaskLeft == 0;

    /// <summary>The guarded ships leave as soon as their drives are ready and nothing holds them; while a field does they fight like the others.</summary>
    private void Slip()
    {
        if (Cause is not { Kind: SpaceTaskKind.Escort } task || !Guards(task)) return;
        foreach (var s in _p.Own.Concat(_p.Spent).Where(s => task.Ships.Contains(s.Id)))
        {
            bool goes = s.Order?.Kind == SpaceOrderKind.Retreat;
            if (_p.View.Trapped != null) { if (goes) Give(SpaceOrder.Stop(s.Id)); }
            else if (!goes && _p.Tick + EarlyTicks >= _p.View.Scene.HotUntil(s, _p.View.Data.Params)) { _orders.RemoveAll(o => o.Ship == s.Id); Away(s); }
        }
    }

    /// <summary>
    /// A field holds the guarded ships: all go together to where it must be, for only its end brings them out. They know the direction and no more, and take a new bearing on the way.
    /// </summary>
    private void Seek()
    {
        if (_stage == Stage.Fight || _p.View.Trapped is not { } trap || Cause is not { Kind: SpaceTaskKind.Escort } task || !Guards(task) || _p.Tick - _bearingAt < AnewTicks) return;
        _bearingAt = _p.Tick;
        var known = _p.Foes.Where(f => Decides(task, f)).OrderBy(f => f.Id).FirstOrDefault();
        int way = trap.Eighth * (SpaceMath.Turn / 8);
        Aim(Picture.Middle((_p.Big.Count > 0 ? _p.Big : _p.Own).Select(s => s.Motion)), known != null ? (known.M.Xmm, known.M.Ymm) : (trap.X + SpaceMath.Scale(TrapMm, SpaceMath.Sin(way)), trap.Y + SpaceMath.Scale(TrapMm, SpaceMath.Cos(way))));
        _stage = Stage.Approach;
        if (Plan != AdmiralPlan.Press) Change(AdmiralPlan.Press); else _sentTo.Clear();
    }
    private int _bearingAt;

    /// <summary>The small ships leave the big guns to the big ones and go for what decides the task, round the enemy's line if they have to.</summary>
    private void Hunt()
    {
        _hunters.Clear();
        if (Cause is not { Kind: not SpaceTaskKind.Hold } task || Guards(task) && _p.View.Trapped == null) return;
        bool near = InTouch();
        var prey = _p.Foes.Where(f => Decides(task, f)).ToList();
        if (!Guards(task) && task.Kind == SpaceTaskKind.Escort)
        {
            Traces(task);
            Look(task, prey);
        }
        if (Beginner || !near) return; // on Easy each of them takes whoever is nearest. rule: m7-space-battle §30.12
        if (prey.Count == 0 && _stage != Stage.Fight) return; // on the way in they are the eyes of the others
        foreach (var s in _p.Small)
        {
            if (Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Retreat || task.Ships.Contains(s.Id) || _hunters.Contains(s.Id)) continue;
            var at = prey.OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault();
            if ((at is { } known ? (known.M.Xmm, known.M.Ymm) : _p.View.Trapped is { } trap ? Along(s, trap) : BehindTheLine(s)) is not { } there) continue;
            _hunters.Add(s.Id); _orders.RemoveAll(o => o.Ship == s.Id);
            if (at is { Seen: true }) { if (s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != at.Id) Give(SpaceOrder.Attack(s.Id, at.Id)); }
            else if (s.Order is not { Kind: SpaceOrderKind.Move } m || SpaceMath.Length(m.Points[^1].X - there.Item1, m.Points[^1].Y - there.Item2) > 2 * DoneMm) Give(SpaceOrder.Move(s.Id, there));
        }
    }

    /// <summary>One of the big ones has an enemy nearly in reach: small ships that come before them come alone and die alone.</summary>
    private bool InTouch() => _p.Big.Count == 0 || _p.Big.Exists(s => !Picture.Drifts(s) && _p.Seen.Exists(f => Picture.Far(s.Motion, f.M) < s.Class.LongReachMm + ContactSpareMm));

    /// <summary>So far behind the guard, on the line from the nearest big enemy that is known; before one is known it stays where it is.</summary>
    private (long, long)? OutOfReach(ShipView s, ShipView guard)
    {
        if (_p.Foes.Where(f => !f.Class.Small).OrderBy(f => Picture.Far(guard.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault() is not { } gun) return null;
        long dx = guard.Motion.Xmm - gun.M.Xmm, dy = guard.Motion.Ymm - gun.M.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
        var behind = Reach(s, guard.Motion.Xmm, guard.Motion.Ymm, dx, dy, d, OutMm);
        return behind is { } p && Unhurt(s, p, SpaceMath.Length(p.Item1 - Goes(s).X, p.Item2 - Goes(s).Y) <= AnewMm ? 9 : 10) ? p : Clear(s, guard) ?? behind; // the way there may lead past those guns: then it goes where it can
    }

    /// <summary>Where it flies to, or lies.</summary>
    private static (long X, long Y) Goes(ShipView s) => s.Order is { Kind: SpaceOrderKind.Move } m ? (m.Points[^1].X, m.Points[^1].Y) : (s.Motion.Xmm, s.Motion.Ymm);

    /// <summary>Whether no big enemy that is known comes nearer to it on the straight way there than it is now, so many tenths of that, or has it in reach at all. rule: m7-space-battle §30.9 (T782)</summary>
    private bool Unhurt(ShipView s, (long X, long Y) p, int tenths) => !_p.Foes.Exists(f => !f.Class.Small && LeastOn(s, p, f) < Math.Min(Picture.Far(s.Motion, f.M) / 10 * tenths, f.Class.LongReachMm + ContactSpareMm));

    private static long LeastOn(ShipView s, (long X, long Y) p, Known f) => Enumerable.Range(1, WaySteps).Min(k => Picture.Far(f.M, (s.Motion.Xmm + (p.X - s.Motion.Xmm) * k / WaySteps, s.Motion.Ymm + (p.Y - s.Motion.Ymm) * k / WaySteps)));

    /// <summary>
    /// Of the ways around it that bring it nearer to nobody the one that ends farthest from every big enemy, up to `SafeMm`, and as near to a guard as that allows: it flees towards help, not to the edge; a guard farther away than that is no help, and no reason to cross their bows. When every way brings it nearer, the
    /// one that keeps it farthest from them all the way. It keeps to the way it is on until another is clearly better: a ship that changes its mind turns on the spot and gets nowhere. rule: m7-space-battle §30.9 (T782)
    /// </summary>
    private (long, long)? Clear(ShipView s, ShipView guard)
    {
        (bool, long) Worth((long X, long Y) p) => Unhurt(s, p, 9) ? (true, 2 * Math.Min(SafeMm, _p.Foes.Where(f => !f.Class.Small).Min(f => Picture.Far(f.M, p))) - Math.Min(SafeMm, Picture.Far(guard.Motion, p))) : (false, _p.Foes.Where(f => !f.Class.Small).Min(f => LeastOn(s, p, f)));
        (long, long)? best = null; (bool, long) most = (false, -1);
        for (int w = 0; w < ClearWays; w++)
        {
            int h = w * (SpaceMath.Turn / ClearWays);
            if (Reach(s, s.Motion.Xmm, s.Motion.Ymm, SpaceMath.Scale(OutMm, SpaceMath.Sin(h)), SpaceMath.Scale(OutMm, SpaceMath.Cos(h)), OutMm, OutMm) is not { } p) continue;
            if (Worth(p) is var worth && worth.CompareTo(most) > 0) (most, best) = (worth, p);
        }
        bool shot = Picture.Far(s.Motion, Goes(s)) <= DoneMm && _p.Foes.Exists(f => !f.Class.Small && Picture.Far(s.Motion, f.M) < f.Class.LongReachMm + ContactSpareMm); // it lies there and they have it in reach: it does not wait for the end
        return !shot && s.Order is { Kind: SpaceOrderKind.Move } && Worth(Goes(s)) is var old && old.Item1 == most.Item1 && old.Item2 + AnewMm > most.Item2 ? Goes(s) : best;
    }

    private (long, long)? BehindTheLine(ShipView s)
    {
        if (_p.Seen.Where(f => !f.Class.Small).OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault() is not { } gun) return null;
        long dx = gun.M.Xmm - s.Motion.Xmm, dy = gun.M.Ymm - s.Motion.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
        return Reach(s, gun.M.Xmm, gun.M.Ymm, dx, dy, d, BehindMm);
    }

    private (long, long)? Along(ShipView s, Trap trap)
    {
        int way = trap.Eighth * (SpaceMath.Turn / 8);
        return Reach(s, trap.X, trap.Y, SpaceMath.Scale(TrapMm, SpaceMath.Sin(way)), SpaceMath.Scale(TrapMm, SpaceMath.Cos(way)), TrapMm, TrapMm);
    }

    /// <summary>The place so far from here in this direction, nearer when that one is off the field or in a rock.</summary>
    private (long, long)? Reach(ShipView s, long x, long y, long dx, long dy, long d, long most)
    {
        for (long off = most; off >= most / 5; off -= most / 5)
            if ((x + dx * off / d, y + dy * off / d) is var p && Free(s.Class, p)) return p;
        return null;
    }
}
