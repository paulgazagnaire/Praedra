namespace Praedra.Core.SpaceBattle;

/// <summary>This part: the fight, ship by ship on the sand table. rule: m7-space-battle §30.4</summary>
public sealed partial class ComputerAdmiral
{
    private const int TogetherTicks = 40;         // so often it calls whoever is at something else back to the one enemy that all of them are at
    private const int GoOnPercent = 60;           // of the enemy's big ships: with so much the others go on without one that leaves. DEFAULT. rule: m7-space-battle §30.6
    private const int StayPercent = 200;          // of the time its way out takes: a badly hurt ship that would not live so long if it stayed goes. With 100 it saw no danger until it was too late: an enemy needs longer than one way out since the shells are weaker. DEFAULT. rule: m7-space-battle §30.6
    private static readonly long[] FarMm = { 1_500_000, 3_500_000 }; // the places it weighs lie so far off
    private const int StrongPercent = 150, StillStrongPercent = 120; // of what it knows of the enemy: with so much it goes straight in. rule: m7-space-battle §30.4 (board order 130)
    private const long EdgeSpareMm = 300_000;     // and so far from the edge of the field
    private const long DoneMm = 500_000;          // a ship this near to its place may get another order
    private const int AsideTicks = 400;           // so long at the most a big ship is on its way to a place beside the fight, for some places it never reaches. DEFAULT
    private const int BearsPercent = 25;          // with so much of its shield a big ship steps aside only to where its guns still reach the enemy that all are at
    private const int SayPercent = 40;            // a side with so much less left than the other takes another plan

    private SandTable? _table;
    private IEnumerator<bool>? _thought;
    private long _allowed, _before; // the work it may have done by the end of this tick, and what it had done before this thought
    private int _togetherAt;
    private readonly SortedDictionary<int, int> _weighedAt = new(); // by ship: when it was thought about last

    /// <summary>What it has thought so far: steps of single ships on the sand table.</summary>
    internal long Worked => _table?.Work ?? 0;

    /// <summary>Goes on thinking until the work of this tick is done. rule: m7-space-battle §30.2</summary>
    private void Ponder()
    {
        _table ??= new SandTable(_p.View.Data, _p.View.Scene) { Onward = _d.Onward };
        _table.About = About();
        _allowed = Math.Max(_allowed, _table.Work) + _d.WorkPerTick;
        while (_table.Work < _allowed)
        {
            if (_thought != null && _thought.MoveNext()) continue;
            // a thought that has cost nothing would be thought again and again, without end: that is enough for this tick
            if (_thought != null && _table.Work == _before) { _thought = null; _allowed = _table.Work; return; }
            _before = _table.Work;
            _thought = Next()?.GetEnumerator();
            if (_thought == null) { _allowed = _table.Work; return; }
        }
    }

    /// <summary>What to think about next: all together now and then, else the ship that has waited longest.</summary>
    private IEnumerable<bool>? Next()
    {
        int tick = _p.Tick;
        if (_p.Foes.Count == 0 || Beginner) return null; // a beginner reckons nothing ahead. rule: m7-space-battle §30.12
        if (Quarry is { } quarry)
        {
            _strong = true; _at = quarry.Id; // nobody turns aside for another one
            if (tick - _togetherAt >= TogetherTicks) { _togetherAt = tick; Join(); }
        }
        else if (Strong() || OneTarget)
        {
            if (_p.Foe(_at) is not { } at || !at.Seen && tick - at.SeenAt > LostTicks || at.Class.Small && _p.Foes.Exists(f => f.Seen && !f.Class.Small)) _at = -1; // a small one is only for as long as no big one is there
            if (!_strong && _at >= 0 && tick - _choseAt >= KeepTicks && _p.Foes.Exists(f => f.Seen && !f.Class.Small && !_judged.Contains(f.Id))) return Choose(); // a big one that was not there when they chose: look again, but once when several come in one after the other
            if (_at < 0 && _p.Foes.Exists(f => f.Seen)) return Choose();
            if (tick - _togetherAt >= TogetherTicks) { _togetherAt = tick; Join(); }
        }
        ShipView? next = null; int since = int.MaxValue;
        foreach (var s in _p.Own)
        {
            if (Bound(s) || _hunters.Contains(s.Id)) continue;
            int at = _weighedAt.TryGetValue(s.Id, out int t) ? t : -1_000;
            if (tick - at >= _d.ThinkTicks && at < since) (next, since) = (s, at);
        }
        if (next == null) return null;
        _weighedAt[next.Id] = tick;
        return Weigh(next.Id);
    }

    // ---- all at one, until it is dead

    private int _at = -1, _choseAt = -1; private bool _strong;
    private readonly SortedSet<int> _judged = new(); // the big enemies that were in sight at one of the choices

    /// <summary>What it has left is worth clearly more than what it knows of the enemy: then nobody flies about. rule: m7-space-battle §30.4 (board order 130)</summary>
    private bool Strong()
    {
        if (Beginner) return false; // he does not see that he is the stronger one
        long own = _p.Own.Sum(x => Left(x.Class, x.Hull)) * 100, foes = _p.Foes.Sum(f => Left(f.Class, f.Hull));
        return _strong = _p.Big.Count > 0 && foes > 0 && own >= foes * (_strong ? StillStrongPercent : StrongPercent);
    }

    /// <summary>
    /// Every big ship at the same enemy: two that shoot at two targets in turn let both shields come back. But each is still weighed by itself, and may step aside for a moment when the table finds that better; then it goes back to the enemy that
    /// the others are at. One of the two without the other is worth nothing. rule: m7-space-battle §30.4 (All at one, board order 219)
    /// </summary>
    private bool OneTarget => _d.OneTarget && !Beginner && _p.Big.Count > 1;

    /// <summary>It is on its way to a place beside the fight that the table chose for it. It is called back when it is there and not half way, for big ships that are told something new all the time only turn; but after `AsideTicks` at the latest. rule: m7-space-battle §30.4 (All at one)</summary>
    private bool StepsAside(ShipView s) => !_strong && !Dry && _p.Tick - _asideSince.GetValueOrDefault(s.Id, _p.Tick) < AsideTicks && s.Order is { Kind: SpaceOrderKind.Move } o && Picture.Far(s.Motion, o.Points[^1]) > DoneMm && (Bound(s) || _besideAt.TryGetValue(s.Id, out var to) && to == o.Points[^1]);
    private readonly SortedDictionary<int, (long X, long Y)> _besideAt = new(); // by big ship: where the table sent it last. Its way into the line, from before the fight, is no stepping aside

    private bool Beside(ShipView s) => s.Order is { Kind: SpaceOrderKind.Move } o && _besideAt.TryGetValue(s.Id, out var to) && to == o.Points[^1];
    private readonly SortedDictionary<int, int> _asideSince = new(); // by big ship: when it last turned from the fight to a place

    /// <summary>The one enemy that is the best for all big ships together.</summary>
    private IEnumerable<bool> Choose()
    {
        var (own, foes, jobs) = Lay();
        long best = long.MinValue; int on = -1;
        foreach (var f in foes) if (f.Seen && !f.Class.Small) _judged.Add(f.Id);
        var free = own.Select(s => !s.Class.Small && !_hunters.Contains(s.Id)).ToArray();
        bool any = foes.Exists(f => f.Seen && !f.Class.Small);
        foreach (var f in Near(_p.Big[0], any ? foes.FindAll(f => !f.Class.Small) : foes)) // the small ones are left out first: else on Easy the three nearest were all small, and nobody was chosen
        {
            var trial = (Job[])jobs.Clone();
            for (int i = 0; i < own.Count; i++) if (free[i]) trial[i] = new Job(Errand.Attack, own.Count + foes.IndexOf(f));
            long v = _table!.Play(trial, _d.AheadS);
            if (v > best) (best, on) = (v, f.Id);
            yield return true;
        }
        _at = on; _choseAt = _p.Tick; Join();
    }

    private readonly SortedDictionary<int, (int Leaver, int At)> _covering = new(); // by big ship: the friend who leaves, and the enemy it was turned on for that one

    /// <summary>It was turned on the enemy that is nearest to a friend who leaves, and that friend is still on its way out: until then it is not called back to the common enemy. rule: m7-space-battle §30.6 (board order 87)</summary>
    private bool Covers(ShipView s) => _covering.TryGetValue(s.Id, out var c) && s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == c.At && _p.Foe(c.At) is { Seen: true } && _p.Mine(c.Leaver)?.Order?.Kind == SpaceOrderKind.Retreat;

    /// <summary>The enemy that this big ship is meant to shoot at: the one that all are at, or the one that it keeps off a friend.</summary>
    private int At(ShipView s) => Covers(s) ? _covering[s.Id].At : _at;

    private void Join()
    {
        if (_p.Foe(_at) is not { Seen: true }) return;
        foreach (var s in _p.Big)
            if (!_hunters.Contains(s.Id) && !StepsAside(s) && !Covers(s) && s.Order?.Kind != SpaceOrderKind.Retreat && !Grips(s) && !(s.Order is { } way && StillComes(s, way)) && !(s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == _at)) Give(SpaceOrder.Attack(s.Id, _at));
    }

    /// <summary>It flies an order that is too young to be changed, or it leaves.</summary>
    private bool Bound(ShipView s)
    {
        if (s.Order is not { } o) return false;
        if (o.Kind == SpaceOrderKind.Retreat || Grips(s) || StillComes(s, o)) return true;
        if (!_toldAt.TryGetValue(s.Id, out int at) || _p.Tick - at >= KeepTicks) return false;
        return o.Kind switch
        {
            SpaceOrderKind.Move => !Dry && (!s.Class.Small || Looks(s)) && Picture.Far(s.Motion, o.Points[^1]) > DoneMm,
            SpaceOrderKind.Attack => _p.Foe(o.Target) != null,
            SpaceOrderKind.Escort => _p.Mine(o.Target) != null,
            _ => false,
        };
    }

    private readonly SortedDictionary<int, (long X, long Y)> _comes = new(); // by big ship that is not there yet: where it flies to

    /// <summary>The first of them has them in reach: nobody saves speed any more, all others go in as fast as they can. rule: m7-space-battle §30.3 (All at once)</summary>
    private void Onward()
    {
        foreach (var s in _p.Big)
            if (s.Order is { Kind: SpaceOrderKind.Move, Pace: > 0 } o && _pace.ContainsKey(s.Id) && !InReach(s))
            {
                _comes[s.Id] = o.Points[^1];
                Give(SpaceOrder.Move(s.Id, _bend.TryGetValue(s.Id, out var by) && Along(s) < Where(by).Along - ThereMm ? new[] { by, o.Points[^1] } : new[] { o.Points[^1] }) with { Facing = o.Facing });
            }
    }

    private bool InReach(ShipView s) => _p.Seen.Exists(f => !f.Class.Small && Picture.Far(s.Motion, f.M) < s.Class.LongReachMm);

    /// <summary>It is not there yet: it flies on until its own guns reach a big one, or it is hit. Whoever was weighed short of it lay about there for half a minute. rule: m7-space-battle §30.3 (All at once)</summary>
    private bool StillComes(ShipView s, SpaceOrder o)
    {
        if (!_comes.TryGetValue(s.Id, out var to)) return false;
        if (o.Kind == SpaceOrderKind.Move && o.Points[^1] == to && s.Hull >= _whole[s.Id] && !InReach(s)) return true;
        _comes.Remove(s.Id);
        return false;
    }

    // ---- the orders as jobs on the table

    private (List<ShipView> Own, List<Known> Foes, Job[] Jobs) Lay()
    {
        var own = _p.Own.ToList(); var foes = _p.Foes.ToList();
        _table!.Set(own, foes, _p.Waits); _table.Bombers(_p.View);
        return (own, foes, own.Select(s => JobOf(s, own, foes)).ToArray());
    }

    internal static Job JobOf(ShipView s, List<ShipView> own, List<Known> foes)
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

    internal static Job Goes((long X, long Y) p, int? facing) => new(Errand.Go, -1, (int)(p.X / 100), (int)(p.Y / 100), facing is int f ? SandTable.Part(f) : -1);

    private const int LiesTicks = 50;             // so long after a hit it counts as being hit. DEFAULT. rule: m7-space-battle §30.5 (board order 182)
    private readonly SortedDictionary<int, (long Left, int HitAt)> _felt = new(); // by own ship: hull and shield at the last look, and when they fell last

    private const int LainTicks = 70;             // it lies there and is hit for so long: whatever it hoped for there does not come. DEFAULT. rule: m7-space-battle §30.5 (T645)
    private readonly SortedDictionary<int, (int Since, long Left)> _lain = new(); // by own ship: since when it lies where it was sent in vain, and hull and shield at the last look
    private const int VainTicks = 600;            // whoever lay down in vain once does not lie down again for so long: the one that kept its shield down comes along. DEFAULT. rule: m7-space-battle §30.5 (T645)
    private readonly SortedDictionary<int, int> _vain = new(); // by own ship: when it was last found lying there in vain

    /// <summary>Which of its ships were hit since the last look.</summary>
    private void Feel()
    {
        foreach (var s in _p.Own)
        {
            long left = s.Hull + s.Shield;
            _felt[s.Id] = (left, !_felt.TryGetValue(s.Id, out var had) ? -LiesTicks - 1 : left < had.Left ? _p.Tick : had.HitAt);
            if (!Scratched(s)) _lain.Remove(s.Id);
            else _lain[s.Id] = _lain.TryGetValue(s.Id, out var lay) && left <= lay.Left ? (lay.Since, left) : (_p.Tick, left); // it has risen: the time counts anew
        }
    }

    /// <summary>It is where it was sent, and is being hit there: that order is no longer worth more than another one. rule: m7-space-battle §30.5 (board order 182)</summary>
    private bool Lies(ShipView s) => s.Order is { Kind: SpaceOrderKind.Move } o && Picture.Far(s.Motion, o.Points[^1]) <= DoneMm && _felt.TryGetValue(s.Id, out var had) && _p.Tick - had.HitAt <= LiesTicks;

    /// <summary>
    /// It lies where it was sent, its shield is not whole or is being hit, and an enemy reaches it: small guns may do no harm at all to the shield of a big ship, but every shell stops its mending. rule: m7-space-battle §30.5 (T645), §12.7
    /// </summary>
    private bool Scratched(ShipView s) => s.Order is { Kind: SpaceOrderKind.Move } o && Picture.Far(s.Motion, o.Points[^1]) <= DoneMm && (s.Shield < SpaceDamage.ShieldCap(s.Class, s.Hull) || Lies(s))
        && _p.Seen.Exists(f => Picture.Far(s.Motion, f.M) < f.Class.LongReachMm);

    /// <summary>For seven seconds nothing has come back: whoever lay down there to mend turns on somebody. rule: m7-space-battle §30.5 (T645)</summary>
    private bool InVain(ShipView s) => _lain.TryGetValue(s.Id, out var lay) && _p.Tick - lay.Since >= LainTicks;

    /// <summary>It lay down in vain not long ago, and an enemy still reaches it: that one would come along to the next place as well. rule: m7-space-battle §30.5 (T645)</summary>
    private bool NoRest(ShipView s) => _vain.TryGetValue(s.Id, out int at) && _p.Tick - at < VainTicks && _p.Seen.Exists(f => Picture.Far(s.Motion, f.M) < f.Class.LongReachMm);

    private long Margin => _d.Margin * 10L;       // the table counts in thousandths of a point of cost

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
        bool vain = InVain(ship), idle = vain || ship.Order?.Kind == SpaceOrderKind.Move && (Dry || ship.Class.Small && !Looks(ship)); // a small one was sent there to look, before the fight: that errand is over. rule: m7-space-battle §30.5 (board order 182)
        long now = _table!.Play(jobs, _d.AheadS), best = idle ? long.MinValue : now + (ship.Order == null || Lies(ship) ? 0 : Margin);
        SpaceOrder? pick = null;
        if (vain) _vain[id] = _p.Tick;
        bool noRest = NoRest(ship) || OneTarget && Beside(ship); // from a place beside the fight it goes back to the fight, not on to the next place: one was away for 201 s like that
        yield return true;
        if (Hurt(ship))
        {
            _table.Play(jobs, WayOut.Of(_p.View, ship).Seconds * StayPercent / 100);
            bool lost = _table.After[i].Gone;
            yield return true;
            if (lost && WayOut.Lives(_table, _p.View, jobs, i, ship, _p.Foes))
            {
                if (_p.Mine(id) is { } hurt && !Bound(hurt)) { Away(hurt); Cover(hurt); }
                yield break;
            }
            yield return true;
        }
        if (_strong && !ship.Class.Small) yield break; // they are all at one
        foreach (var (job, order) in Options(ship, own, foes))
        {
            if (job == had || (vain || noRest) && order.Kind == SpaceOrderKind.Move) continue; // not to the same place again, nor to the next one
            jobs[i] = job;
            long v = _table.Play(jobs, _d.AheadS);
            if (v > best) (best, pick) = (v, order);
            yield return true;
        }
        if (_p.Mine(id) is not { } s || Bound(s)) yield break;
        if (pick == null || pick.Kind == SpaceOrderKind.Attack && _p.Foe(pick.Target) is not { Seen: true } || pick.Kind == SpaceOrderKind.Escort && _p.Mine(pick.Target) == null) yield break;
        if (pick.Kind == SpaceOrderKind.Move)
        {
            if (!Beside(s)) _asideSince[id] = _p.Tick; // from one place on to the next: the time runs on
            _besideAt[id] = pick.Points[^1];
        }
        Give(pick);
    }

    private IEnumerable<(Job, SpaceOrder)> Options(ShipView s, List<ShipView> own, List<Known> foes)
    {
        foreach (var f in Near(s, foes)) if (s.Class.Small || !OneTarget || At(s) < 0 || f.Id == At(s)) yield return (new Job(Errand.Attack, own.Count + foes.IndexOf(f)), SpaceOrder.Attack(s.Id, f.Id)); // a big one only at the enemy that all are at
        if (Picture.Drifts(s) || Dry) yield break;
        // the other manners only at the one it is at already, or at the nearest: they are ways to go about it, not other targets. rule: m7-space-battle §23
        if (_d.Manners && !s.Class.Small && Lonely(s, own))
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
                if (Hunts && s.Shield > 0 && w * 4 > _d.Ways && w * 4 < _d.Ways * 3) continue; // they must not get away: with a shield up it does not go back, that would be waiting for them. rule: m7-space-battle §30.9
                int h = SpaceMath.Wrap(_axis + (long)w * SpaceMath.Turn / _d.Ways); // from its own way in, so that both sides look at the same places
                (long X, long Y) p = (s.Motion.Xmm + SpaceMath.Scale(FarMm[far], SpaceMath.Sin(h)), s.Motion.Ymm + SpaceMath.Scale(FarMm[far], SpaceMath.Cos(h)));
                if (OneTarget && s.Shield * 100 >= SpaceDamage.ShieldCap(s.Class, s.Hull) * BearsPercent && _p.Foe(At(s)) is { Seen: true } common && Picture.Far(common.M, p) > s.Class.LongReachMm) continue; // from there it could not shoot at the one that all are at. rule: m7-space-battle §30.4 (All at one)
                if (Free(s.Class, p) && !_p.Big.Exists(x => x.Id != s.Id && x.Order is { Kind: SpaceOrderKind.Move } m && SpaceMath.Length(m.Points[^1].X - p.X, m.Points[^1].Y - p.Y) < _p.View.Data.Params.ClearMm(s.Class, x.Class) + ApartSpareMm)) yield return Go(s, p);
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

    /// <summary>
    /// One badly hurt big ship may go while the others fight on: they are enough without it, and nothing holds it here. It goes when it would not live twice as long as its way out takes if it stayed, and does
    /// when it goes now; when that is too late it stays and fires. rule: m7-space-battle §30.6 (board order 87)
    /// </summary>
    private bool Hurt(ShipView s)
    {
        int percent = Hand ? _d.HandLeavePercent : _d.CollectiveLeavePercent;
        if (s.CannotLeave != null || _p.View.Trapped != null || Picture.Drifts(s) || s.Class.Small || s.Hull * 100 >= s.Class.HullMilli * percent) return false;
        long others = 0, foes = 0;
        foreach (var x in _p.Big) if (x.Id != s.Id && x.Order?.Kind != SpaceOrderKind.Retreat) others += Left(x.Class, x.Hull);
        foreach (var f in _p.Foes) if (!f.Class.Small) foes += Left(f.Class, f.Hull);
        return others > 0 && others * 100 >= foes * GoOnPercent;
    }

    /// <summary>The nearest big friend turns to the enemy that is nearest to a ship that leaves. rule: m7-space-battle §30.6 (board order 87)</summary>
    private void Cover(ShipView leaver)
    {
        if (_p.Seen.Where(f => !f.Class.Small).OrderBy(f => Picture.Far(leaver.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault() is not { } at) return;
        if (_p.Big.Where(x => x.Id != leaver.Id && !Picture.Drifts(x) && x.Order?.Kind != SpaceOrderKind.Retreat).OrderBy(x => Picture.Far(x.Motion, (leaver.Motion.Xmm, leaver.Motion.Ymm))).ThenBy(x => x.Id).FirstOrDefault() is not { } friend) return;
        _covering[friend.Id] = (leaver.Id, at.Id);
        if (friend.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != at.Id) Give(SpaceOrder.Attack(friend.Id, at.Id));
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
