namespace Praedra.Core.SpaceBattle;

/// <summary>This part: the fight, ship by ship on the sand table. rule: m7-space-battle §30.4</summary>
public sealed partial class ComputerAdmiral
{
    private const int TogetherTicks = 40;         // so often it asks whether all of them should go for one enemy
    private const int UrgeMargin = 2;             // for that it must be so many times the margin better
    private static readonly long[] FarMm = { 1_500_000, 3_500_000 }; // the places it weighs lie so far off
    private const long EdgeSpareMm = 300_000;     // and so far from the edge of the field
    private const long DoneMm = 500_000;          // a ship this near to its place may get another order
    private const int SayPercent = 40;            // a side with so much less left than the other takes another plan

    private SandTable? _table;
    private IEnumerator<bool>? _thought;
    private long _allowed;
    private int _togetherAt;
    private readonly SortedDictionary<int, int> _weighedAt = new(); // by ship: when it was thought about last

    /// <summary>What it has thought so far: steps of single ships on the sand table.</summary>
    internal long Worked => _table?.Work ?? 0;

    /// <summary>Goes on thinking until the work of this tick is done. rule: m7-space-battle §30.2</summary>
    private void Ponder()
    {
        _table ??= new SandTable(_p.View.Data, _p.View.Scene) { Onward = _d.Onward };
        _allowed = Math.Max(_allowed, _table.Work) + _d.WorkPerTick;
        while (_table.Work < _allowed)
        {
            if (_thought != null && _thought.MoveNext()) continue;
            _thought = Next()?.GetEnumerator();
            if (_thought == null) { _allowed = _table.Work; return; }
        }
    }

    /// <summary>What to think about next: all together now and then, else the ship that has waited longest.</summary>
    private IEnumerable<bool>? Next()
    {
        int tick = _p.Tick;
        if (_p.Foes.Count == 0) return null;
        if (_p.Big.Count > 1 && _d.Targets > 0 && tick - _togetherAt >= Math.Max(TogetherTicks, _d.ThinkTicks)) { _togetherAt = tick; return Together(); }
        ShipView? next = null; int since = int.MaxValue;
        foreach (var s in _p.Own)
        {
            if (Bound(s)) continue;
            int at = _weighedAt.TryGetValue(s.Id, out int t) ? t : -1_000;
            if (tick - at >= _d.ThinkTicks && at < since) (next, since) = (s, at);
        }
        if (next == null) return null;
        _weighedAt[next.Id] = tick;
        return Weigh(next.Id);
    }

    /// <summary>It flies an order that is too young to be changed, or it leaves.</summary>
    private bool Bound(ShipView s)
    {
        if (s.Order is not { } o) return false;
        if (o.Kind == SpaceOrderKind.Retreat) return true;
        if (!_toldAt.TryGetValue(s.Id, out int at) || _p.Tick - at >= KeepTicks) return false;
        return o.Kind switch
        {
            SpaceOrderKind.Move => !Dry && Picture.Far(s.Motion, o.Points[^1]) > DoneMm,
            SpaceOrderKind.Attack => _p.Foe(o.Target) != null,
            SpaceOrderKind.Escort => _p.Mine(o.Target) != null,
            _ => false,
        };
    }

    // ---- the orders as jobs on the table

    private (List<ShipView> Own, List<Known> Foes, Job[] Jobs) Lay()
    {
        var own = _p.Own.ToList(); var foes = _p.Foes.ToList();
        _table!.Set(own, foes, _p.Waits); _table.Bombers(_p.View);
        return (own, foes, own.Select(s => JobOf(s, own, foes)).ToArray());
    }

    private static Job JobOf(ShipView s, List<ShipView> own, List<Known> foes)
    {
        switch (s.Order)
        {
            case { Kind: SpaceOrderKind.Attack } o:
                int k = foes.FindIndex(f => f.Id == o.Target);
                return k >= 0 ? new Job(Errand.Attack, own.Count + k, Manner: o.Manner) : new Job(Errand.Hold);
            case { Kind: SpaceOrderKind.Escort } o:
                int j = own.FindIndex(x => x.Id == o.Target);
                return j >= 0 ? new Job(Errand.Follow, j) : new Job(Errand.Hold);
            case { Kind: SpaceOrderKind.Move } o: return Goes(o.Points[^1], o.Facing);
            case { Kind: SpaceOrderKind.Retreat }:
                int h = SpaceMath.Direction(s.Motion.Xmm, s.Motion.Ymm);
                return Goes((s.Motion.Xmm + SpaceMath.Scale(FarMm[1], SpaceMath.Sin(h)), s.Motion.Ymm + SpaceMath.Scale(FarMm[1], SpaceMath.Cos(h))), null);
            default: return new Job(Errand.Hold);
        }
    }

    private static Job Goes((long X, long Y) p, int? facing) => new(Errand.Go, -1, (int)(p.X / 100), (int)(p.Y / 100), facing is int f ? SandTable.Part(f) : -1);

    private long Margin => _d.Margin * 10L;       // the table counts in thousandths of a point of cost

    /// <summary>All big ships at one enemy, or as it is. rule: m7-space-battle §30.4</summary>
    private IEnumerable<bool> Together()
    {
        var (own, foes, jobs) = Lay();
        long best = _table!.Play(jobs, _d.AheadS) + Margin * UrgeMargin;
        Known? on = null;
        yield return true;
        var free = own.Select(s => !s.Class.Small && !Bound(s)).ToArray();
        foreach (var f in Near(_p.Big[0], foes))
        {
            var trial = (Job[])jobs.Clone();
            for (int i = 0; i < own.Count; i++) if (free[i]) trial[i] = new Job(Errand.Attack, own.Count + foes.IndexOf(f));
            long v = _table.Play(trial, _d.AheadS);
            if (v > best) (best, on) = (v, f);
            yield return true;
        }
        // or all of them to another place, side by side as they are: out of a cross fire, back behind their reach, round to one end of the enemy's line
        SpaceOrder?[]? there = null;
        if (!Dry) for (int far = 0; far < (_d.Fronts > 0 ? FarMm.Length : 0); far++)
            for (int w = 0; w < _d.Fronts; w++)
            {
                int h = (int)((long)w * SpaceMath.Turn / _d.Fronts);
                long dx = SpaceMath.Scale(FarMm[far], SpaceMath.Sin(h)), dy = SpaceMath.Scale(FarMm[far], SpaceMath.Cos(h));
                var trial = (Job[])jobs.Clone(); var orders = new SpaceOrder?[own.Count]; int go = 0;
                for (int i = 0; i < own.Count; i++)
                    if (free[i] && !Picture.Drifts(own[i]) && Free(own[i].Class, (own[i].Motion.Xmm + dx, own[i].Motion.Ymm + dy))) { (trial[i], orders[i]) = Go(own[i], (own[i].Motion.Xmm + dx, own[i].Motion.Ymm + dy)); go++; }
                if (go < 2) continue;
                long v = _table.Play(trial, _d.AheadS);
                if (v > best) (best, there) = (v, orders);
                yield return true;
            }
        if (there != null)
        {
            for (int i = 0; i < own.Count; i++) if (there[i] is { } o && _p.Mine(own[i].Id) is { } s && !Bound(s)) Give(o);
            yield break;
        }
        if (on == null || _p.Foe(on.Id) is not { Seen: true }) yield break;
        for (int i = 0; i < own.Count; i++)
            if (free[i] && _p.Mine(own[i].Id) is { } s && !Bound(s) && !(s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == on.Id)) Give(SpaceOrder.Attack(s.Id, on.Id));
    }

    /// <summary>The enemies in sight, the nearest first, as many as the grade weighs.</summary>
    private IEnumerable<Known> Near(ShipView s, List<Known> foes) => foes.Where(f => f.Seen).OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).Take(_d.Targets).ToList();

    /// <summary>Everything one ship could do, each played ahead; the best one becomes its order when it is enough better than what it does now. rule: m7-space-battle §30.4</summary>
    private IEnumerable<bool> Weigh(int id)
    {
        var (own, foes, jobs) = Lay();
        int i = own.FindIndex(s => s.Id == id);
        if (i < 0) yield break;
        var ship = own[i];
        var had = jobs[i];
        long now = _table!.Play(jobs, _d.AheadS), best = Dry && ship.Order?.Kind == SpaceOrderKind.Move ? long.MinValue : now + (ship.Order == null ? 0 : Margin);
        bool dies = _table.After[i].Gone;
        SpaceOrder? pick = null;
        yield return true;
        foreach (var (job, order) in Options(ship, own, foes))
        {
            if (job == had) continue;
            jobs[i] = job;
            long v = _table.Play(jobs, _d.AheadS);
            if (v > best) (best, pick, dies) = (v, order, _table.After[i].Gone);
            yield return true;
        }
        if (_p.Mine(id) is not { } s || Bound(s)) yield break;
        if (dies && Spare(s)) { Away(s); yield break; }
        if (pick == null || pick.Kind == SpaceOrderKind.Attack && _p.Foe(pick.Target) is not { Seen: true } || pick.Kind == SpaceOrderKind.Escort && _p.Mine(pick.Target) == null) yield break;
        Give(pick);
    }

    private IEnumerable<(Job, SpaceOrder)> Options(ShipView s, List<ShipView> own, List<Known> foes)
    {
        foreach (var f in Near(s, foes)) yield return (new Job(Errand.Attack, own.Count + foes.IndexOf(f)), SpaceOrder.Attack(s.Id, f.Id));
        if (Picture.Drifts(s) || Dry) yield break;
        // the other manners only at the one it is at already, or at the nearest: they are ways to go about it, not other targets. rule: m7-space-battle §23
        if (_d.Manners && !s.Class.Small)
        {
            var at = s.Order is { Kind: SpaceOrderKind.Attack } o && foes.Find(f => f.Id == o.Target && f.Seen) is { } had ? had : Near(s, foes).FirstOrDefault();
            if (at != null)
            {
                var job = new Job(Errand.Attack, own.Count + foes.IndexOf(at));
                yield return (job with { Manner = AttackManner.KeepAway }, SpaceOrder.Attack(s.Id, at.Id, AttackManner.KeepAway));
                if (!s.TooSlow && s.Class.TopSpeed > at.Class.TopSpeed) yield return (job with { Manner = AttackManner.FromBehind }, SpaceOrder.Attack(s.Id, at.Id, AttackManner.FromBehind));
            }
        }
        if (s.Class.Small)
        {
            for (int j = 0; j < own.Count; j++) if (!own[j].Class.Small) yield return (new Job(Errand.Follow, j), SpaceOrder.Escort(s.Id, own[j].Id, Place(s, own[j])));
            yield break;
        }
        for (int far = 0; far < (_d.Ways > 0 ? FarMm.Length : 0); far++)
            for (int w = 0; w < _d.Ways; w++)
            {
                int h = (int)((long)w * SpaceMath.Turn / _d.Ways);
                (long X, long Y) p = (s.Motion.Xmm + SpaceMath.Scale(FarMm[far], SpaceMath.Sin(h)), s.Motion.Ymm + SpaceMath.Scale(FarMm[far], SpaceMath.Cos(h)));
                if (Free(s.Class, p)) yield return Go(s, p);
            }
        if (_d.Ways > 0 && s.Shield == 0 && Shelter(s) is { } hides) yield return Go(s, hides);
    }

    private (Job, SpaceOrder) Go(ShipView s, (long X, long Y) p)
    {
        int nose = Nose(s, p);
        return (Goes(p, nose), SpaceOrder.Move(s.Id, p) with { Facing = nose });
    }

    private bool Free(SpaceClass c, (long X, long Y) p)
    {
        if (SpaceMath.Length(p.X, p.Y) > _p.View.Scene.RadiusMm - EdgeSpareMm) return false;
        foreach (var r in _p.View.Scene.RockCircles) if (SpaceMath.Length(r.X - p.X, r.Y - p.Y) < r.R + c.RockRoomMm) return false;
        return true;
    }

    /// <summary>The heading that has its strong side on the enemies from there; the near ones count most. rule: m7-space-battle §30.4</summary>
    private int Nose(ShipView s, (long X, long Y) p)
    {
        const long least = 500_000, one = 4_000_000;
        long sx = 0, sy = 0;
        foreach (var f in _p.Foes)
        {
            if (f.Class.Small) continue;
            long dx = f.M.Xmm - p.X, dy = f.M.Ymm - p.Y, d = Math.Max(least, SpaceMath.Length(dx, dy)), w = one * 1000 / d;
            sx += dx * 1000 / d * w / 1000 * w / 1000; sy += dy * 1000 / d * w / 1000 * w / 1000;
        }
        if (sx == 0 && sy == 0) return s.Motion.H;
        int way = SpaceMath.Direction(sx, sy);
        return s.Class.SideOn ? SpaceMath.Wrap((long)way + (SpaceMath.Delta(s.Motion.H, way) >= 0 ? -SpaceMath.QuarterTurn : SpaceMath.QuarterTurn)) : way;
    }

    /// <summary>Behind the nearest rock, as seen from the enemy that is nearest: there its shield comes back. rule: m7-space-battle §30.4</summary>
    private (long X, long Y)? Shelter(ShipView s)
    {
        const long leastRockMm = 250_000, spareMm = 150_000, farMm = 4_500_000;
        if (Nearest(s) is not { } f) return null;
        (long, long)? best = null; long near = farMm;
        foreach (var r in _p.View.Scene.RockCircles)
        {
            if (r.R < leastRockMm) continue;
            long dx = r.X - f.M.Xmm, dy = r.Y - f.M.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy)), off = r.R + s.Class.RockRoomMm + spareMm;
            (long X, long Y) p = (r.X + dx * off / d, r.Y + dy * off / d);
            long far = Picture.Far(s.Motion, p);
            if (far < near && Free(s.Class, p)) (best, near) = (p, far);
        }
        return best;
    }

    /// <summary>A ship that is lost if it stays, badly hurt, while the others can go on without it. rule: m7-space-battle §30.6</summary>
    private bool Spare(ShipView s)
    {
        int percent = Hand ? _d.HandLeavePercent : _d.CollectiveLeavePercent;
        if (s.CannotLeave != null || Picture.Drifts(s) || s.Class.Small || s.Shield > 0 || s.Hull * 100 >= s.Class.HullMilli * percent) return false;
        long others = 0, foes = 0;
        foreach (var x in _p.Big) if (x.Id != s.Id) others += Left(x.Class, x.Hull);
        foreach (var f in _p.Foes) if (!f.Class.Small) foes += Left(f.Class, f.Hull);
        return others > 0 && others * 100 >= foes * 80;
    }

    /// <summary>What is left of a ship, in thousandths of its cost.</summary>
    private static long Left(SpaceClass c, long hull) => c.Cost * 1000L * hull / Math.Max(1, c.HullMilli);

    /// <summary>The place of this small ship beside that friend, shared out among all small ones. rule: m7-space-battle §18.3</summary>
    private int Place(ShipView s, ShipView friend)
    {
        int nth = Math.Max(0, _p.Small.FindIndex(x => x.Id == s.Id)), big = Math.Max(1, _p.Big.Count), round = nth / big, all = (_p.Small.Count + big - 1) / big;
        var places = SmallShips.Places[Math.Clamp(all, 1, SmallShips.Places.Length) - 1];
        return places[round % places.Length] * SpaceMath.Degree;
    }
}
