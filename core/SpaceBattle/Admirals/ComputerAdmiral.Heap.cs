namespace Praedra.Core.SpaceBattle;

/// <summary>This part: most of their guns lie on one of its ships, and what the others make of it. rule: m7-space-battle §30.14</summary>
public sealed partial class ComputerAdmiral
{
    private const int HeapPercent = 70, HeapOverPercent = 50; // of all that its big ships have lost in the last quarter of a minute: with so much on one of them they all shoot at her, with less than the second it is over. DEFAULT
    private const int HeapLeastPercent = 4;       // of her hull and shield she has lost by then: a scratch is no heap. DEFAULT
    private const int HeapFades = 30;             // looks: what was lost before counts less and less, half a second a look. DEFAULT
    private const int HeapForTicks = 80;          // it is over when it has not looked like one for so long. DEFAULT
    private const int BesideDegrees = 60;         // so far off the bow of one of them a ship is at its side: it turns in. DEFAULT
    private const int BesideAtPercent = 85;       // of its own good range: so far off it takes its place there. DEFAULT

    private int _heaped = -1, _heapSeen;          // the one they all shoot at, and when it looked so last
    private readonly SortedDictionary<int, (long Lost, long Left)> _loses = new(); // by big ship: what it has lost of late, and hull and shield at the last look
    private readonly SortedDictionary<int, (int At, (long X, long Y) To)> _toSide = new(); // by own ship: at whose side it takes a place, and where

    /// <summary>
    /// The one of its big ships that nearly all of their shells strike: she alone loses shield and hull, and two of their big ones or more have her in reach. Anybody sees that who looks at the field. -1 = nobody. rule: m7-space-battle §30.14
    /// </summary>
    private int Heaped()
    {
        long all = 0; ShipView? she = null; long most = 0;
        foreach (var s in _p.Big)
        {
            long left = s.Hull + s.Shield, lost = _loses.TryGetValue(s.Id, out var had) ? had.Lost * (HeapFades - 1) / HeapFades + Math.Max(0, had.Left - left) : 0;
            _loses[s.Id] = (lost, left); all += lost;
            if (lost > most) (she, most) = (s, lost);
        }
        if (she == null || most * 100 < all * (she.Id == _heaped ? HeapOverPercent : HeapPercent) || most * 100 < (she.Class.HullMilli + she.Class.ShieldMilli) * (long)HeapLeastPercent) return -1;
        return _p.Seen.Count(f => Reaches(f, she)) > 1 ? she.Id : -1;
    }

    private static bool Reaches(Known f, ShipView s) => !f.Class.Small && Picture.Far(s.Motion, f.M) < f.Class.LongReachMm;

    /// <summary>
    /// They all shoot at one ship: she gives way, bow on them, and draws them along; the others are shot at by nobody and go to the side of whoever is nearest among those that shoot at her. rule: m7-space-battle §30.14
    /// </summary>
    private void Heap()
    {
        int now = _d.Heap == 0 || Beginner ? -1 : Heaped();
        if (_d.Heap == 0 || Beginner || _stage != Stage.Fight || Dry) { _heaped = -1; _toSide.Clear(); return; }
        if (now >= 0 && now != _heaped) { _heaped = now; _toSide.Clear(); _story.Add($"{_p.Tick / 10} heap {now}"); }
        if (now >= 0) _heapSeen = _p.Tick;
        else if (_heaped >= 0 && _p.Tick - _heapSeen > HeapForTicks) { _heaped = -1; _toSide.Clear(); }
        if (_heaped < 0 || _p.Mine(_heaped) is not { } she || !Free(she)) return;
        var they = _p.Seen.Where(f => Reaches(f, she)).OrderBy(f => Picture.Far(she.Motion, f.M)).ThenBy(f => f.Id).ToList();
        if (they.Count == 0) return;
        if (_d.Heap is 6 or 7 && she.Shield * 100 < she.Class.ShieldMilli * (long)RunsBelowPercent) { _hunters.Add(she.Id); Off(she, they); }
        else if (_d.Heap is 1 or 2 or 3 or 5 or 6 && !she.Class.SideOn)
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
            if (_d.Heap is 5 or 7) { if (s.Order is not { Kind: SpaceOrderKind.Attack, Manner: AttackManner.Close } a || !they.Exists(f => f.Id == a.Target)) Give(SpaceOrder.Attack(s.Id, at.Id)); continue; }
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

    private const int RunsBelowPercent = 40;
    private const long RunsMm = 3_500_000;

    /// <summary>Away from those that shoot at her and towards her friends, as fast as she can, and there her bow turns to them again.</summary>
    private void Off(ShipView she, List<Known> they)
    {
        if (she.Order is { Kind: SpaceOrderKind.Move } o && _toSide.TryGetValue(she.Id, out var had) && had.To == o.Points[^1] && Picture.Far(she.Motion, had.To) > DoneMm) return; // on her way
        var from = Picture.Middle(they.Select(f => f.M)); var friends = _p.Big.Where(s => s.Id != she.Id).Select(s => s.Motion).ToList();
        int away = SpaceMath.Direction(she.Motion.Xmm - from.X, she.Motion.Ymm - from.Y);
        if (friends.Count > 0) { var f = Picture.Middle(friends); int turn = SpaceMath.Delta(away, SpaceMath.Direction(f.X - she.Motion.Xmm, f.Y - she.Motion.Ymm)); away = SpaceMath.Wrap((long)away + Math.Clamp(turn / 2, -45 * SpaceMath.Degree, 45 * SpaceMath.Degree)); }
        foreach (int off in new[] { 0, 30, -30, 60, -60 })
        {
            int h = SpaceMath.Wrap((long)away + off * SpaceMath.Degree);
            (long X, long Y) p = (she.Motion.Xmm + SpaceMath.Scale(RunsMm, SpaceMath.Sin(h)), she.Motion.Ymm + SpaceMath.Scale(RunsMm, SpaceMath.Cos(h)));
            if (!Free(she.Class, p)) continue;
            _toSide[she.Id] = (-1, p);
            Give(SpaceOrder.Move(she.Id, p) with { Facing = SpaceMath.Direction(from.X - p.X, from.Y - p.Y) });
            return;
        }
        Give(SpaceOrder.Attack(she.Id, they[0].Id, AttackManner.KeepAway));
    }
}
