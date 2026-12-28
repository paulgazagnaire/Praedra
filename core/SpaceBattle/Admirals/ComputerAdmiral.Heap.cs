namespace Praedra.Core.SpaceBattle;

/// <summary>This part: most of their guns lie on one of its ships, and what the others make of it. rule: m7-space-battle §30.14</summary>
public sealed partial class ComputerAdmiral
{
    private const int HeapPercent = 70;           // of their big ships that go for somebody, by what they cost: so many on one ship are a heap. DEFAULT
    private const int HeapFromTicks = 30, HeapForTicks = 80; // it looks like one for so long before it believes it, and it is over when it has not looked like one for so long. DEFAULT
    private const int BesideDegrees = 60;         // so far off the bow of one of them a ship is at its side: it turns in. DEFAULT
    private const int BesideAtPercent = 85;       // of its own good range: so far off it takes its place there. DEFAULT

    private int _heaped = -1, _heapSince, _heapSeen; // the one they all shoot at, since when it looks so, and when it did last
    private readonly SortedDictionary<int, (int At, (long X, long Y) To)> _toSide = new(); // by own ship: at whose side it takes a place, and where

    /// <summary>
    /// The one of its big ships that most of their big ones go for, by how they fly and lie, and that is being hit: what anybody sees who looks at the field. -1 = nobody, or there is only one of them. rule: m7-space-battle §30.14
    /// </summary>
    private int Heaped()
    {
        long all = 0; var on = new SortedDictionary<int, (long Cost, int Ships)>();
        foreach (var f in _p.Seen)
        {
            if (f.Class.Small || f.Drifts || f.Leaving || f.After < 0) continue;
            all += f.Class.Cost;
            if (_p.Mine(f.After) is not { Class.Small: false } s || Picture.Far(s.Motion, f.M) > f.Class.LongReachMm) continue;
            var had = on.GetValueOrDefault(s.Id);
            on[s.Id] = (had.Cost + f.Class.Cost, had.Ships + 1);
        }
        foreach (var (id, (cost, ships)) in on)
            if (ships > 1 && cost * 100 >= all * HeapPercent && _felt.TryGetValue(id, out var felt) && _p.Tick - felt.HitAt <= LiesTicks) return id;
        return -1;
    }

    /// <summary>
    /// They all shoot at one ship: she gives way, bow on them, and draws them along; the others are shot at by nobody and go to the side of whoever is nearest among those that shoot at her. rule: m7-space-battle §30.14
    /// </summary>
    private void Heap()
    {
        if (_d.Heap == 0 || Beginner || _stage != Stage.Fight || Dry) { _heaped = -1; _toSide.Clear(); return; }
        int now = Heaped();
        if (now >= 0 && now == _heaped) _heapSeen = _p.Tick;
        else if (now >= 0 && (_heaped < 0 || _p.Tick - _heapSeen > HeapFromTicks)) { _heaped = now; _heapSince = _heapSeen = _p.Tick; _toSide.Clear(); }
        else if (_heaped >= 0 && _p.Tick - _heapSeen > HeapForTicks) { _heaped = -1; _toSide.Clear(); }
        if (_heaped < 0 || _p.Tick - _heapSince < HeapFromTicks || _p.Mine(_heaped) is not { } she) return;
        if (!Free(she)) return;
        if (_p.Tick - _heapSince - HeapFromTicks < LookTicks) _story.Add($"{_p.Tick / 10} heap");
        var they = _p.Seen.Where(f => !f.Class.Small && f.After == _heaped).OrderBy(f => Picture.Far(she.Motion, f.M)).ThenBy(f => f.Id).ToList();
        if (they.Count == 0) return;
        if (_d.Heap is 1 or 2 or 3 or 5 && !she.Class.SideOn)
        {
            _hunters.Add(she.Id);
            if (she.Order is not { Kind: SpaceOrderKind.Attack, Manner: AttackManner.KeepAway } o || o.Target != they[0].Id && !they.Exists(f => f.Id == o.Target)) Give(SpaceOrder.Attack(she.Id, they[0].Id, AttackManner.KeepAway));
        }
        if (_d.Heap == 1) return;
        foreach (var s in _p.Big)
        {
            if (s.Id == she.Id || !Free(s)) continue;
            var at = they.OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).First();
            _hunters.Add(s.Id);
            if (_d.Heap == 5) { if (s.Order is not { Kind: SpaceOrderKind.Attack, Manner: AttackManner.Close } a || !they.Exists(f => f.Id == a.Target)) Give(SpaceOrder.Attack(s.Id, at.Id)); continue; }
            if (_d.Heap == 3)
            {
                if (s.Order is not { Kind: SpaceOrderKind.Attack, Manner: AttackManner.FromBehind } b || !they.Exists(f => f.Id == b.Target)) Give(SpaceOrder.Attack(s.Id, at.Id, AttackManner.FromBehind));
                continue;
            }
            Beside(s, at);
        }

        bool Free(ShipView s) => !Picture.Drifts(s) && !Grips(s) && !_hunters.Contains(s.Id) && s.Order?.Kind != SpaceOrderKind.Retreat && _orders.TrueForAll(o => o.Ship != s.Id || o.Kind != SpaceOrderKind.Retreat);
    }

    /// <summary>To the side of that one, the side on which it is already; once it is there it turns in and attacks. rule: m7-space-battle §30.14</summary>
    private void Beside(ShipView s, Known at)
    {
        if (_toSide.TryGetValue(s.Id, out var had) && _p.Foe(had.At) is { Seen: true } same) at = same;
        int off = SpaceMath.Delta(at.M.H, Picture.Way(at.M, s.Motion));
        long far = s.Class.GoodRangeMm * (long)BesideAtPercent / 100;
        int h = SpaceMath.Wrap(at.M.H + (off >= 0 ? 1L : -1L) * SpaceMath.QuarterTurn);
        (long X, long Y) to = (at.M.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(h)), at.M.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(h)));
        bool there = Math.Abs(off) >= BesideDegrees * SpaceMath.Degree || had.At == at.Id && had.To == default;
        if (there || !Free(s.Class, to))
        {
            _toSide[s.Id] = (at.Id, default);
            if (s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != at.Id) Give(SpaceOrder.Attack(s.Id, at.Id));
            return;
        }
        if (had.At == at.Id && s.Order?.Kind == SpaceOrderKind.Move && SpaceMath.Length(had.To.X - to.X, had.To.Y - to.Y) < NewPlaceMm) return;
        _toSide[s.Id] = (at.Id, to);
        Give(SpaceOrder.Move(s.Id, to) with { Facing = SpaceMath.Direction(at.M.Xmm - to.X, at.M.Ymm - to.Y) });
    }
}
