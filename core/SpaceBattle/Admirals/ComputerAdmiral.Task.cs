using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>This part: a battle that is about certain ships. Whoever came for them goes for them, whoever guards them gets them out. rule: m7-space-battle §31.7, §31.8, §30.9</summary>
public sealed partial class ComputerAdmiral
{
    private const long BehindMm = 2_500_000;      // nobody has seen them yet: they are looked for so far behind the enemy's big ship that is nearest. DEFAULT. rule: m7-space-battle §30.9
    private const long TrapMm = 6_000_000;        // and a ship whose field holds them so far in the direction that they are told
    private const int EarlyTicks = 200;           // the guarded ships set out so long before their drives are ready
    private readonly SortedSet<int> _hunters = new(); // the small ships that go for them now

    /// <summary>What it knows of the task; null = nothing, or there is none.</summary>
    private SpaceTask? Cause => _d!.TaskPercent > 0 ? _p.View.Scene.Task : null;
    private bool Guards(SpaceTask task) => task.Side == _side;

    /// <summary>The enemy ships that decide the task: those that it came for; for the guard of an escort the ones whose field keeps his ships here.</summary>
    private bool Decides(SpaceTask task, Known f) => !Guards(task) ? task.Ships.Contains(f.Id) : task.Kind == SpaceTaskKind.Escort && f.Class.HasField;

    /// <summary>
    /// The ships the battle is about count together as much as all that it fights with, whatever they cost: else nobody would turn his guns from a Mandate to a troop ship.
    /// </summary>
    private (ImmutableArray<int>, int)? About()
    {
        if (Cause is not { } task) return null;
        var ships = task.Ships.Concat(_p.Foes.Where(f => Guards(task) && Decides(task, f)).Select(f => f.Id)).ToImmutableArray();
        return (ships, _p.Own.Concat(_p.Spent).Sum(s => s.Class.Cost) * _d!.TaskPercent / 100 / Math.Max(1, ships.Length));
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

    /// <summary>The small ships leave the big guns to the big ones and go for what decides the task, round the enemy's line if they have to.</summary>
    private void Hunt()
    {
        _hunters.Clear();
        if (Cause is not { } task || Guards(task) && _p.View.Trapped == null) return;
        var prey = _p.Foes.Where(f => Decides(task, f)).ToList();
        if (prey.Count == 0 && _stage != Stage.Fight) return; // on the way in they are the eyes of the others
        foreach (var s in _p.Small)
        {
            if (Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Retreat || task.Ships.Contains(s.Id)) continue;
            var at = prey.OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault();
            if ((at is { } known ? (known.M.Xmm, known.M.Ymm) : _p.View.Trapped is { } trap ? Along(s, trap) : BehindTheLine(s)) is not { } there) continue;
            _hunters.Add(s.Id); _orders.RemoveAll(o => o.Ship == s.Id);
            if (at is { Seen: true }) { if (s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != at.Id) Give(SpaceOrder.Attack(s.Id, at.Id)); }
            else if (s.Order is not { Kind: SpaceOrderKind.Move } m || SpaceMath.Length(m.Points[^1].X - there.Item1, m.Points[^1].Y - there.Item2) > 2 * DoneMm) Give(SpaceOrder.Move(s.Id, there));
        }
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
