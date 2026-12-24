namespace Praedra.Core.SpaceBattle;

/// <summary>Trial dials.</summary>
public sealed record AdmiralDials
{
    public int ThinkTicks { get; init; } = 10;
    public int Focus { get; init; } = 1;          // all big ships at one target
    public int March { get; init; } = 1;          // together to the enemy
    public int Rest { get; init; } = 1;           // a ship without a shield goes out of the line
    public int RestBackPercent { get; init; } = 75;
    public int StickPercent { get; init; } = 150;
    public int BoundM { get; init; } = 2500;
    public int SpaceM { get; init; } = 1300;
    public int ContactM { get; init; } = 600;
    public int Wait { get; init; } = 0;           // seconds it waits at home
    public int RestShare { get; init; } = 3;
    public int JoinPercent { get; init; } = 60;
    public int LookTicks { get; init; } = 50;
    public int Table { get; init; } = 0;          // chooses on the sand table
    public int Ahead { get; init; } = 45;         // seconds it plays ahead
    public int Budget { get; init; } = 1500;      // steps of single ships it may play in a tick
    public int Margin { get; init; } = 600;       // so much better (cost/1000) an order must be to be changed
    public int Moves { get; init; } = 0;          // free places it may go to, in so many directions
    public int Stick { get; init; } = 50;
    public int Keep { get; init; } = 100;          // ticks an order stands before a better one may take its place
    public int KeepMoves { get; init; } = 100;
    public int Passes { get; init; } = 1;
    public int RestHull { get; init; } = 100;
}

public sealed class ComputerAdmiral : ISpaceCommander, IPlansAloud
{
    private readonly int _side;
    private readonly AdmiralDials _d;
    private readonly Picture _p;
    private readonly Dictionary<int, int> _toldAt = new();     // by ship: the tick of its last order
    private readonly Dictionary<int, (long X, long Y)> _rests = new();
    private int _focus = -1;
    private bool _contact;
    private (long X, long Y)? _from; private int _axis; private long _line = -1;
    private readonly List<SpaceOrder> _orders = new();

    public ComputerAdmiral(int side, ulong seed, AdmiralDials? dials = null) { _side = side; _d = dials ?? new(); _p = new Picture(side); }
    public string Story { get; private set; } = "";

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        _orders.Clear();
        if (_d.Table == 1 && _contact && v.Helpless != _side) { Ponder(v); return _orders.ToArray(); }
        if (v.Tick % _d.ThinkTicks != 0 && v.Tick != 1) return Array.Empty<SpaceOrder>();
        _p.Look(v);
        if (v.Helpless == _side) { foreach (var s in _p.Own) if (!Picture.Drifts(s) && s.Order?.Kind != SpaceOrderKind.Retreat) _orders.Add(SimpleEnemy.Away(v, s)); return _orders.ToArray(); }
        if (_p.Big.Count == 0) { foreach (var s in _p.Small) Lone(s); return _orders.ToArray(); }
        Contact();
        if (_d.Table == 1 && _contact) return _orders.ToArray();
        if (!_contact && _d.March == 1) March(); else Fight();
        for (int i = 0; i < _p.Small.Count; i++) Little(_p.Small[i], i);
        return _orders.ToArray();
    }

    private SandTable? _table; private IEnumerator<bool>? _ponder; private long _spent;

    private void Ponder(SpaceView v)
    {
        _table ??= new SandTable(v.Data, v.Scene) { Stick = _d.Stick };
        if (_ponder == null)
        {
            _p.Look(v);
            Contact();
            if (!_contact || _p.Big.Count == 0 && _p.Small.Count == 0) return;
            if (_p.Foes.Count == 0) return;
            _ponder = Choose().GetEnumerator();
        }
        _spent += _d.Budget;
        while (_table.Work < _spent) if (!_ponder.MoveNext()) { _ponder = null; break; }
        _spent = Math.Max(_spent, _table.Work);
        if (_table.Work < _spent - _d.Budget) _spent = _table.Work;
    }

    private IEnumerable<bool> Choose()
    {
        int started = _p.Tick;
        var own = _p.Big.Concat(_p.Small).ToList();
        var foes = _p.Foes;
        _table!.Set(own, foes);
        int n = own.Count, big = _p.Big.Count;
        int Index(int id) { for (int k = 0; k < foes.Count; k++) if (foes[k].Id == id) return n + k; for (int k = 0; k < n; k++) if (own[k].Id == id) return k; return -1; }
        var now = new Task_[n];
        var orders = new SpaceOrder?[n];
        for (int i = 0; i < n; i++)
        {
            var o = own[i].Order;
            now[i] = o switch
            {
                { Kind: SpaceOrderKind.Attack } when Index(o.Target) >= n => new Task_(Errand.Attack, Index(o.Target)),
                { Kind: SpaceOrderKind.Escort } when Index(o.Target) >= 0 => new Task_(Errand.Follow, Index(o.Target)),
                { Kind: SpaceOrderKind.Move } => new Task_(Errand.Go, -1, (int)(o.Points[^1].X / 100), (int)(o.Points[^1].Y / 100), o.Facing is int nose ? SandTable.Part(nose) : -1),
                _ => new Task_(Errand.Hold),
            };
        }
        long best = _table.Play(now, _d.Ahead);
        yield return true;
        var trial = new Task_[n];
        // all together
        (int K, long V) group = (-1, best + _d.Margin * 2);
        for (int k = 0; k < foes.Count; k++)
        {
            now.CopyTo(trial, 0);
            for (int i = 0; i < big; i++) if (!Bound(own[i])) trial[i] = new Task_(Errand.Attack, n + k);
            long v = _table.Play(trial, _d.Ahead);
            if (v > group.V) group = (k, v);
            yield return true;
        }
        if (group.K >= 0) { best = group.V; for (int i = 0; i < big; i++) if (!Bound(own[i])) { now[i] = new Task_(Errand.Attack, n + group.K); orders[i] = SpaceOrder.Attack(own[i].Id, foes[group.K].Id); } }
        for (int pass = 0; pass < _d.Passes; pass++)
        for (int i = 0; i < n; i++)
        {
            if (Bound(own[i])) continue;
            if (Picture.Drifts(own[i]) && own[i].Order?.Kind != SpaceOrderKind.Attack && foes.Count == 0) continue;
            var had = now[i];
            (Task_ T, SpaceOrder? O, long V) pick = (had, null, best + (orders[i] == null ? _d.Margin : 0));
            foreach (var (t, o) in Options(own[i], i, n, foes, own))
            {
                if (t == had) continue;
                now[i] = t;
                long v = _table.Play(now, _d.Ahead);
                if (v > pick.V) pick = (t, o, v);
                yield return true;
            }
            now[i] = pick.T;
            if (pick.O != null) { orders[i] = pick.O; best = pick.V; }
        }
        for (int i = 0; i < n; i++)
        {
            if (orders[i] is not { } o) continue;
            if (o.Kind == SpaceOrderKind.Attack && !foes.Any(f => f.Id == o.Target && f.Seen)) continue;
            Give(o);
        }
        while (_p.View.Tick < started) yield return true;
    }

    /// <summary>It flies an order that is still too young to be changed.</summary>
    private bool Bound(ShipView s) => s.Order is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Move or SpaceOrderKind.Escort } o && _toldAt.TryGetValue(s.Id, out int at) && _p.Tick - at < (o.Kind == SpaceOrderKind.Move ? _d.KeepMoves : _d.Keep)
        && (o.Kind == SpaceOrderKind.Move ? SpaceMath.Length(o.Points[^1].X - s.Motion.Xmm, o.Points[^1].Y - s.Motion.Ymm) > 500_000 : o.Kind != SpaceOrderKind.Attack || _p.Foe(o.Target) != null);

    private static readonly int[] Fars = { 1_500_000, 3_500_000 };
    private IEnumerable<(Task_, SpaceOrder)> Options(ShipView s, int i, int n, List<Foe_> foes, List<ShipView> own)
    {
        for (int k = 0; k < foes.Count; k++) if (foes[k].Seen) yield return (new Task_(Errand.Attack, n + k), SpaceOrder.Attack(s.Id, foes[k].Id));
        if (Picture.Drifts(s)) yield break;
        if (s.Class.Small) { for (int j = 0; j < _p.Big.Count; j++) yield return (new Task_(Errand.Follow, j), SpaceOrder.Escort(s.Id, own[j].Id, 180 * SpaceMath.Degree)); yield break; }
        if (_d.Moves > 0)
        {
            foreach (int far in Fars)
                for (int w = 0; w < _d.Moves; w++)
                {
                    int a = (int)((long)w * SpaceMath.Turn / _d.Moves);
                    long x = s.Motion.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(a)), y = s.Motion.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(a));
                    if (SpaceMath.Length(x, y) > _p.View.Scene.RadiusMm - 300_000 || _p.View.Scene.RockCircles.Any(c => SpaceMath.Length(c.X - x, c.Y - y) < c.R + s.Class.RockRoomMm)) continue;
                    int nose = Nose(s, x, y);
                    yield return (new Task_(Errand.Go, -1, (int)(x / 100), (int)(y / 100), SandTable.Part(nose)), SpaceOrder.Move(s.Id, (x, y)) with { Facing = nose });
                }
            yield break;
        }
        var place = Shelter(s);
        yield return (new Task_(Errand.Go, -1, (int)(place.X / 100), (int)(place.Y / 100)), SpaceOrder.Move(s.Id, place));
    }

    /// <summary>The heading that has its strong side on the enemies from there, the near ones most.</summary>
    private int Nose(ShipView s, long x, long y)
    {
        long sx = 0, sy = 0;
        foreach (var f in _p.Foes)
        {
            if (f.Class.Small) continue;
            long dx = f.M.Xmm - x, dy = f.M.Ymm - y, d = Math.Max(500_000, SpaceMath.Length(dx, dy)), w = 4_000_000L * 1000 / d;
            sx += dx * 1000 / d * w / 1000 * w / 1000; sy += dy * 1000 / d * w / 1000 * w / 1000;
        }
        if (sx == 0 && sy == 0) return s.Motion.H;
        int way = SpaceMath.Direction(sx, sy);
        if (!s.Class.SideOn) return way;
        return SpaceMath.Wrap((long)way + (SpaceMath.Delta(s.Motion.H, way) >= 0 ? -SpaceMath.QuarterTurn : SpaceMath.QuarterTurn));
    }

    private void Give(SpaceOrder o) { _orders.Add(o); _toldAt[o.Ship] = _p.Tick; }

    private void Contact()
    {
        var foes = _p.Seen.Where(f => !f.Class.Small).ToList();
        if (_contact) { if (_p.Foes.All(f => f.Class.Small || _p.Tick - f.SeenAt > 200)) { _contact = false; _from = null; _line = -1; } return; }
        foreach (var s in _p.Big) foreach (var f in foes)
            if (Picture.Far(s.Motion, f.M) < Math.Max(s.Class.LongReachMm, f.Class.LongReachMm) + _d.ContactM * 1000L) { _contact = true; return; }
    }

    // ---- together to the enemy

    private void March()
    {
        var goalOf = _p.Foes.Where(f => !f.Class.Small).ToList();
        if (goalOf.Count == 0) goalOf = _p.Foes;
        long cx = (long)_p.Big.Average(s => (double)s.Motion.Xmm), cy = (long)_p.Big.Average(s => (double)s.Motion.Ymm);
        (long X, long Y) goal = goalOf.Count == 0 ? Sweep() : ((long)goalOf.Average(f => (double)f.M.Xmm), (long)goalOf.Average(f => (double)f.M.Ymm));
        if (_p.Tick < _d.Wait * 10) return;
        if (_from == null || goalOf.Count == 0 && SpaceMath.Length(cx - goal.X, cy - goal.Y) < 1_500_000) { _from = (cx, cy); _axis = SpaceMath.Direction(goal.X - cx, goal.Y - cy); _line = -1; if (goalOf.Count == 0) _leg++; }
        var (fx, fy) = _from.Value;
        long sin = SpaceMath.Sin(_axis), cos = SpaceMath.Cos(_axis);
        long Along(in Motion m) => SpaceMath.Scale(m.Xmm - fx, sin) + SpaceMath.Scale(m.Ymm - fy, cos);
        long Across(in Motion m) => SpaceMath.Scale(m.Xmm - fx, cos) - SpaceMath.Scale(m.Ymm - fy, sin);
        long least = _p.Big.Where(s => !Picture.Drifts(s)).Select(s => Along(s.Motion)).DefaultIfEmpty(0).Min();
        long line = least + _d.BoundM * 1000L;
        if (_line >= 0 && line < _line + 400_000) return;
        _line = line;
        var row = _p.Big.Where(s => !Picture.Drifts(s)).OrderBy(s => Across(s.Motion)).ThenBy(s => s.Id).ToList();
        for (int i = 0; i < row.Count; i++)
        {
            long across = (2 * i - row.Count + 1) * (_d.SpaceM * 500L);
            Give(SpaceOrder.Move(row[i].Id, (fx + SpaceMath.Scale(line, sin) + SpaceMath.Scale(across, cos), fy + SpaceMath.Scale(line, cos) - SpaceMath.Scale(across, sin))) with { Facing = _axis });
        }
    }

    private int _leg;
    private (long, long) Sweep()
    {
        long far = _p.View.Scene.RadiusMm * 6 / 10;
        return (_leg % 5) switch { 0 => (0, 0), 1 => (0, _side == 0 ? far : -far), 2 => (far, 0), 3 => (-far, 0), _ => (0, _side == 0 ? -far : far) };
    }

    // ---- the fight

    /// <summary>In so many ticks it can fire at it from good range.</summary>
    private static long Arrives(ShipView s, Foe_ f)
    {
        long far = Picture.Far(s.Motion, f.M) - s.Class.GoodRangeMm;
        int off = Math.Abs(SpaceMath.Delta(s.Motion.H, Picture.Way(s.Motion, f.M)));
        long top = Math.Max(1, Flight.TopSpeed(s.Class, s.Systems[(int)SpaceSystem.Engines]));
        return Math.Max(0, far) * 1000 / top + (s.Class.SideOn ? 0 : s.Class.QuarterTicks * (long)Math.Max(0, off - 45 * SpaceMath.Degree) / SpaceMath.QuarterTurn);
    }

    /// <summary>The ticks until these have destroyed it, each from when it gets there.</summary>
    private long Kills(Foe_ f, IReadOnlyList<ShipView> by)
    {
        var there = by.Select(s => (At: Arrives(s, f), S: _p.Dps(s.Fighting, f.Class, true), H: _p.Dps(s.Fighting, f.Class, false))).OrderBy(x => x.At).ToList();
        long shield = f.Shield, hull = f.Hull, t = 0, ds = 0, dh = 0;
        for (int i = 0; i <= there.Count; i++)
        {
            long until = i < there.Count ? there[i].At : long.MaxValue / 4;
            if (shield > 0 && ds > 0) { long n = Math.Min(until - t, shield * 10 / ds + 1); shield -= ds * n / 10; t += n; if (shield < 0) shield = 0; }
            if (shield <= 0 && dh > 0 && t < until) { long n = hull * 10 / dh + 1; if (t + n <= until) return t + n; hull -= dh * (until - t) / 10; }
            t = Math.Max(t, until);
            if (i < there.Count) { ds += there[i].S; dh += there[i].H; }
        }
        return long.MaxValue / 8;
    }

    private void Fight2(List<ShipView> line)
    {
        if (line.Count == 0) return;
        var foes = _p.Seen;
        // what everybody would do to everybody over the next while; a little for one that is only near to being in reach
        var does = new long[line.Count, foes.Count];
        var best = new long[line.Count];
        long Weight(Foe_ f) { long d = 0; foreach (var s in _p.Big) d += _p.Dps(f.Fighting, s.Class, s.Shield > 0); return d / _p.Big.Count; }
        for (int i = 0; i < line.Count; i++)
            for (int k = 0; k < foes.Count; k++)
            {
                var f = foes[k];
                long e = _p.Expects(line[i], f, f.Shield > 0, 4, _d.LookTicks);
                long off = Arrives(line[i], f);
                does[i, k] = e + _p.Dps(line[i].Fighting, f.Class, f.Shield > 0) * Math.Max(0, 300 - off) / 300 / 4;
                if (does[i, k] > best[i]) best[i] = does[i, k];
            }
        var open = Enumerable.Range(0, line.Count).ToList();
        var free = Enumerable.Range(0, foes.Count).ToList();
        bool first = true;
        while (open.Count > 0 && free.Count > 0)
        {
            int at = -1; long score = -1;
            foreach (int k in free)
            {
                long sum = 0; foreach (int i in open) if (does[i, k] * 100 >= best[i] * _d.JoinPercent) sum += does[i, k];
                if (sum == 0) continue;
                long worth = (Weight(foes[k]) + 1000) * 1000 / ((foes[k].Hull + foes[k].Shield) / (sum / 10 + 1) + 30);
                if (first && foes[k].Id == _focus) worth = worth * _d.StickPercent / 100;
                if (worth > score) (at, score) = (k, worth);
            }
            if (at < 0) break;
            if (first) { _focus = foes[at].Id; first = false; }
            var go = open.Where(i => does[i, at] * 100 >= best[i] * _d.JoinPercent).ToList();
            foreach (int i in go) Aim(line[i], foes[at]);
            open = open.Except(go).ToList(); free.Remove(at);
        }
        foreach (int i in open) Aim(line[i], foes.OrderBy(f => Picture.Far(line[i].Motion, f.M)).First());
    }

    private void Fight()
    {
        var line = _p.Big.Where(s => !Rests(s)).ToList();
        if (_d.Focus == 2 && _p.Seen.Count > 0) { Fight2(line); return; }
        if (_d.Focus == 0 || _p.Seen.Count == 0)
        {
            foreach (var s in line) if (s.Order?.Kind != SpaceOrderKind.Attack || _p.Foe(s.Order.Target) == null) if (_p.Seen.OrderBy(f => Picture.Far(s.Motion, f.M)).FirstOrDefault() is { } n) Give(SpaceOrder.Attack(s.Id, n.Id));
            return;
        }
        long Worth(Foe_ f) { long d = 0; foreach (var s in _p.Big) d += _p.Dps(f.Fighting, s.Class, s.Shield > 0); return d / _p.Big.Count + 1000; }
        var left = line;
        bool first = true;
        var foes = _p.Seen.ToList();
        while (left.Count > 0 && foes.Count > 0)
        {
            Foe_? best = null; long score = -1, ticks = 0;
            foreach (var f in foes)
            {
                long k = Kills(f, left), w = Worth(f) * 100_000 / (k + 30);
                if (first && f.Id == _focus) w = w * _d.StickPercent / 100;
                if (w > score) (best, score, ticks) = (f, w, k);
            }
            if (best == null) break;
            if (first) { _focus = best.Id; first = false; }
            var go = left.Where(s => Arrives(s, best) < Math.Max(ticks, 100)).ToList();
            if (go.Count == 0) go = left;
            foreach (var s in go) Aim(s, best);
            left = left.Except(go).ToList(); foes.Remove(best);
        }
        foreach (var s in left) if (_p.Foe(_focus) is { Seen: true } f) Aim(s, f);
    }

    private void Aim(ShipView s, Foe_ f)
    {
        if (s.Order is { Kind: SpaceOrderKind.Attack } o && (o.Target == f.Id || _p.Foe(o.Target) is { Seen: true } && _p.Tick - _toldAt.GetValueOrDefault(s.Id, -100) < 30)) return;
        Give(SpaceOrder.Attack(s.Id, f.Id));
    }

    // ---- out of the line while the shield is down

    private bool Rests(ShipView s)
    {
        if (_d.Rest == 0 || Picture.Drifts(s) || s.Class.ShieldMilli == 0) return false;
        long cap = SpaceDamage.ShieldCap(s.Class, s.Hull);
        if (_rests.ContainsKey(s.Id))
        {
            if (s.Shield * 100 >= cap * _d.RestBackPercent || _p.Big.All(x => _rests.ContainsKey(x.Id))) { _rests.Remove(s.Id); return false; }
        }
        else
        {
            if (s.Shield > 0 || s.Hull * 100 > s.Class.HullMilli * _d.RestHull || (_rests.Count + 1) * _d.RestShare > _p.Big.Count) return false;
            if (s.Systems[(int)SpaceSystem.ShieldGen] >= 3) return false;
            _rests[s.Id] = (0, 0);
        }
        if (s.Order?.Kind == SpaceOrderKind.Move && _p.Tick - _toldAt.GetValueOrDefault(s.Id, -100) < 80) return true;
        var place = Shelter(s);
        if (place != _rests[s.Id]) { _rests[s.Id] = place; Give(SpaceOrder.Move(s.Id, place)); }
        return true;
    }

    /// <summary>The place that it reaches soonest and where nobody can hit it: behind a rock, or out of reach.</summary>
    private (long X, long Y) Shelter(ShipView s)
    {
        var guns = _p.Foes.Where(f => !f.Class.Small && _p.Tick - f.SeenAt < 300).ToList();
        (long X, long Y) best = (s.Motion.Xmm, s.Motion.Ymm); long least = long.MaxValue;
        long top = Math.Max(1, Flight.TopSpeed(s.Class, s.EngineHitsOf()));
        for (int way = 0; way < 16; way++)
            for (long far = 1_000_000; far <= 5_000_000; far += 1_000_000)
            {
                int h = way * (SpaceMath.Turn / 16);
                long x = s.Motion.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(h)), y = s.Motion.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(h));
                if (SpaceMath.Length(x, y) > _p.View.Scene.RadiusMm - 600_000) continue;
                if (_p.View.Scene.RockCircles.Any(c => SpaceMath.Length(c.X - x, c.Y - y) < c.R + s.Class.RockRoomMm)) continue;
                long cost = far * 1000 / top + s.Class.QuarterTicks * (long)Math.Abs(SpaceMath.Delta(s.Motion.H, h)) / SpaceMath.QuarterTurn;
                foreach (var f in guns)
                    if (SpaceMath.Length(f.M.Xmm - x, f.M.Ymm - y) < f.Class.LongReachMm + 300_000 && _p.Clear(f.M.Xmm, f.M.Ymm, x, y)) cost += 400;
                if (cost < least) (least, best) = (cost, (x, y));
            }
        return best;
    }

    // ---- the small ones

    private void Lone(ShipView s)
    {
        if (s.Order?.Kind == SpaceOrderKind.Attack) return;
        if (_p.Seen.OrderBy(f => Picture.Far(s.Motion, f.M)).FirstOrDefault() is { } f) Give(SpaceOrder.Attack(s.Id, f.Id));
        else if (_p.Foes.FirstOrDefault() is { } m && s.Order == null && !Picture.Drifts(s)) Give(SpaceOrder.Move(s.Id, (m.M.Xmm, m.M.Ymm)));
    }

    private void Little(ShipView s, int nth)
    {
        int now = s.Order is { Kind: SpaceOrderKind.Attack } a ? a.Target : -1;
        int prey = SmallShips.Goes(s.Motion, now, false, _p.Seen.Select(e => new Foe(e.Id, e.Class, e.M, e.Shield, e.Drifts)).ToList());
        if (prey >= 0) { if (prey != now) Give(SpaceOrder.Attack(s.Id, prey)); return; }
        if (Picture.Drifts(s)) return;
        int of = _p.Small.Count;
        var big = _p.Big;
        var lead = big[nth % big.Count];
        int round = nth / big.Count, all = (of - nth % big.Count + big.Count - 1) / big.Count;
        var places = SmallShips.Places[Math.Min(all, SmallShips.Places.Length) - 1];
        int place = places[round % places.Length] * SpaceMath.Degree;
        if (s.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == lead.Id && o.Bearing == place) return;
        Give(SpaceOrder.Escort(s.Id, lead.Id, place));
    }
}

internal static class ShipViewMore
{
    public static int EngineHitsOf(this ShipView s) => s.Systems[(int)SpaceSystem.Engines];
}
