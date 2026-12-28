namespace Praedra.Core.SpaceBattle;

/// <summary>This part: nearly all of their shells strike one of its ships. She runs behind her friends and comes back, the others close in. rule: m7-space-battle §30.14</summary>
public sealed partial class ComputerAdmiral
{
    private const int HeapPercent = 70, HeapOverPercent = 50; // of all that its big ships have lost in the last quarter of a minute: with so much on one of them they all shoot at her, with less than the second it is over. DEFAULT
    private const int HeapLeastPercent = 4;       // of her hull and shield she has lost by then: a scratch is no heap. DEFAULT
    private const int HeapFades = 30;             // looks: what was lost before counts less and less. DEFAULT
    private const int HeapForTicks = 80;          // it is over when it has not looked like one for so long. DEFAULT
    private const long RunsMm = 3_500_000;        // so far she runs. DEFAULT
    private const int RunsAsideDegrees = 45;      // and no more than this out of the straight way from them, towards her friends. DEFAULT
    private const int BackPercent = 50;           // of her shield: with so much she comes back (the Admiral, 2026-12-28). DEFAULT
    private const int AwayTicks = 450;            // she comes back after so long whatever her shield says: nobody hides for the rest of the battle. DEFAULT
    private const int RunsAgainTicks = 600;       // nobody runs twice within a minute (the Admiral, 2026-12-28)

    private int _heaped = -1, _heapSeen;          // the one they all shoot at, and when it looked so last
    private readonly SortedDictionary<int, (long Lost, long Left)> _loses = new(); // by big ship: what it has lost of late, and hull and shield at the last look
    private (int Id, int Since, (long X, long Y) To)? _runs; // who runs, since when and whereto: one at a time
    private readonly SortedDictionary<int, int> _ranAt = new(); // by big ship: when it ran last

    /// <summary>
    /// The one of its big ships that nearly all of their shells strike: she alone loses shield and hull, and two of their big ones or more have her in reach. Anybody sees that who looks at the field. -1 = nobody. rule: m7-space-battle §30.14
    /// </summary>
    private int Heaped()
    {
        long all = 0, most = 0; ShipView? she = null;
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
    /// They all shoot at one ship. When her shield is nearly down she runs as fast as she can, behind her friends; whoever chases her shows them his flank. The others go for whoever is nearest to them among those that shoot at her. A single
    /// ship runs nowhere, nor does anybody when the fight has gone dry. rule: m7-space-battle §30.14
    /// </summary>
    private void Heap()
    {
        int below = Hand ? _d.HandRunsPercent : _d.CollectiveRunsPercent;
        if (below == 0) return;
        int now = Heaped();
        if (_stage != Stage.Fight || Dry) { _heaped = -1; _runs = null; return; }
        if (now >= 0) (_heaped, _heapSeen) = (now, _p.Tick);
        else if (_p.Tick - _heapSeen > HeapForTicks) _heaped = -1;
        if (_runs is { } run && !Running(run)) _runs = null;
        if (_heaped < 0 || _p.Mine(_heaped) is not { } she) return;
        var they = _p.Seen.Where(f => Reaches(f, she)).OrderBy(f => Picture.Far(she.Motion, f.M)).ThenBy(f => f.Id).ToList();
        if (they.Count == 0) return;
        if (_runs == null && MayBeSent(she) && she.Shield * 100 < SpaceDamage.ShieldCap(she.Class, she.Hull) * below && (!_ranAt.TryGetValue(she.Id, out int at) || _p.Tick - at >= RunsAgainTicks)) Run(she, they);
        if (Plan == AdmiralPlan.Charge) return; // there everybody is at them already
        foreach (var s in _p.Big)
        {
            if (s.Id == _heaped || !MayBeSent(s)) continue;
            _hunters.Add(s.Id);
            if (s.Order is not { Kind: SpaceOrderKind.Attack } o || !they.Exists(f => f.Id == o.Target)) Give(SpaceOrder.Attack(s.Id, they.OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).First().Id));
        }
    }

    /// <summary>It flies, it holds nobody in its beam, nobody else has sent it, and it does not leave.</summary>
    private bool MayBeSent(ShipView s) => !Picture.Drifts(s) && !Grips(s) && !_hunters.Contains(s.Id) && s.Order?.Kind != SpaceOrderKind.Retreat && _orders.TrueForAll(o => o.Ship != s.Id || o.Kind != SpaceOrderKind.Retreat);

    /// <summary>
    /// She goes on running until half of her shield is back; when she is there and is shot at all the same, or has been away for too long, she comes back as well. She goes for whoever is nearest then. rule: m7-space-battle §30.14
    /// </summary>
    private bool Running((int Id, int Since, (long X, long Y) To) run)
    {
        if (_p.Mine(run.Id) is not { } she || Picture.Drifts(she) || she.Order?.Kind == SpaceOrderKind.Retreat || _orders.Exists(o => o.Ship == she.Id && o.Kind == SpaceOrderKind.Retreat)) return false;
        bool there = Picture.Far(she.Motion, run.To) <= DoneMm, hit = _felt.TryGetValue(she.Id, out var had) && _p.Tick - had.HitAt <= LiesTicks;
        if (she.Shield * 100 < SpaceDamage.ShieldCap(she.Class, she.Hull) * BackPercent && _p.Tick - run.Since < AwayTicks && !(there && hit)) { _hunters.Add(she.Id); _orders.RemoveAll(o => o.Ship == she.Id && o.Kind != SpaceOrderKind.Behaviour); return true; }
        if (Nearest(she) is { Seen: true } f) Give(SpaceOrder.Attack(she.Id, f.Id));
        return false;
    }

    /// <summary>Away from them and towards her friends, and there her strong side turns to them again. Where rocks leave her no place she stays and fights. rule: m7-space-battle §30.14</summary>
    private void Run(ShipView she, List<Known> they)
    {
        var friends = _p.Big.Where(s => s.Id != she.Id && !Picture.Drifts(s) && s.Order?.Kind != SpaceOrderKind.Retreat).Select(s => s.Motion).ToList();
        if (friends.Count == 0) return;
        var (from, to) = (Picture.Middle(they.Select(f => f.M)), Picture.Middle(friends));
        int away = SpaceMath.Direction(she.Motion.Xmm - from.X, she.Motion.Ymm - from.Y), most = RunsAsideDegrees * SpaceMath.Degree;
        away = SpaceMath.Wrap((long)away + Math.Clamp(SpaceMath.Delta(away, SpaceMath.Direction(to.X - she.Motion.Xmm, to.Y - she.Motion.Ymm)) / 2, -most, most));
        foreach (int off in new[] { 0, 30, -30, 60, -60 })
        {
            int h = SpaceMath.Wrap((long)away + off * SpaceMath.Degree);
            (long X, long Y) p = (she.Motion.Xmm + SpaceMath.Scale(RunsMm, SpaceMath.Sin(h)), she.Motion.Ymm + SpaceMath.Scale(RunsMm, SpaceMath.Cos(h)));
            if (!Free(she.Class, p)) continue;
            Give(SpaceOrder.Move(she.Id, p) with { Facing = Nose(she, p) });
            _hunters.Add(she.Id); _runs = (she.Id, _p.Tick, p); _ranAt[she.Id] = _p.Tick;
            return;
        }
    }
}
