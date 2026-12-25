using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>This part: a battle that is about certain ships. The other side came for them and goes for them. rule: m7-space-battle §31.7, §30.9</summary>
public sealed partial class ComputerAdmiral
{
    private const long BehindMm = 2_500_000;      // nobody has seen them yet: they are looked for so far behind the enemy's big ship that is nearest. DEFAULT. rule: m7-space-battle §30.9
    private readonly SortedSet<int> _hunters = new(); // the small ships that go for them now

    /// <summary>
    /// The ships the battle is about count together as much as all that it fights with, whatever they cost: else nobody would turn his guns from a Mandate to a troop ship.
    /// </summary>
    private (ImmutableArray<int>, int)? About() => _p.View.Scene.Task is not { } task ? null
        : (task.Ships, _p.Own.Concat(_p.Spent).Sum(s => s.Class.Cost) * _d!.TaskPercent / 100 / Math.Max(1, task.Ships.Length));

    /// <summary>The small ships leave the big guns to the big ones and go for what the enemy guards, round his line if they have to.</summary>
    private void Hunt()
    {
        _hunters.Clear();
        if (_d!.TaskPercent == 0 || _p.View.Scene.Task is not { } task || task.Side == _side) return;
        var prey = _p.Foes.Where(f => task.Ships.Contains(f.Id)).ToList();
        if (prey.Count == 0 && _stage != Stage.Fight) return; // on the way in they are the eyes of the others
        foreach (var s in _p.Small)
        {
            if (Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Retreat) continue;
            var at = prey.OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault();
            if ((at is { } known ? (known.M.Xmm, known.M.Ymm) : BehindTheLine(s)) is not { } there) continue;
            _hunters.Add(s.Id); _orders.RemoveAll(o => o.Ship == s.Id);
            if (at is { Seen: true }) { if (s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != at.Id) Give(SpaceOrder.Attack(s.Id, at.Id)); }
            else if (s.Order is not { Kind: SpaceOrderKind.Move } m || SpaceMath.Length(m.Points[^1].X - there.Item1, m.Points[^1].Y - there.Item2) > 2 * DoneMm) Give(SpaceOrder.Move(s.Id, there));
        }
    }

    private (long, long)? BehindTheLine(ShipView s)
    {
        if (_p.Seen.Where(f => !f.Class.Small).OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault() is not { } gun) return null;
        long dx = gun.M.Xmm - s.Motion.Xmm, dy = gun.M.Ymm - s.Motion.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
        for (long off = BehindMm; off >= BehindMm / 5; off -= BehindMm / 5) // not off the field and not into a rock
            if ((gun.M.Xmm + dx * off / d, gun.M.Ymm + dy * off / d) is var p && Free(s.Class, p)) return p;
        return null;
    }
}
