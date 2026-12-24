using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>What a piece on the sand table is told to do.</summary>
internal enum Errand { Attack, Go, Follow, Hold }

/// <summary>An errand and whom or where it is about; the place in decimetres.</summary>
internal readonly record struct Task_(Errand Do, int Who = -1, int X = 0, int Y = 0);

/// <summary>
/// The table on which an admiral plays a battle ahead before it gives an order: the ships it knows of as plain pieces that fly, turn and fire once a second, by the same guns, shields and speeds as
/// in the battle but with none of its fine work: no planned ways, no dice, every shell counted at its chance to hit. Whole numbers only, and nothing here changes the battle. rule: m7-space-battle §20
/// </summary>
internal sealed class SandTable
{
    /// <summary>A ship on the table: decimetres, decimetres a second, 4096 parts of a turn, thousandths of a point.</summary>
    internal struct Piece
    {
        public int Id, Kind, Side, X, Y, VX, VY, H, Hull, Shield, Quiet, Bite, EngineHits, WeaponHits, GeneratorHits, Threat, Worth;
        public bool Gone;
        public Task_ Task;
    }

    /// <summary>A class as the table needs it.</summary>
    private sealed class Kind
    {
        public required SpaceClass Class;
        public int Top, Gain, Turn, Good, Long, Room, Hull, Shield, Regen, HalfLength;
        public int CiwsReach;
        public bool Small, SideOn;
    }

    public const int Parts = 4096;                 // of a turn
    private const int Quarter = Parts / 4, Eighth = Parts / 8;
    private const int BandDm = 2000, Bands = 27;   // the guns by distance, in steps of 200 m
    private const int SinShift = 14;
    private static readonly int[] Sine = Enumerable.Range(0, Parts).Select(i => (int)(SpaceMath.Sin((int)((long)i * SpaceMath.Turn / Parts)) >> (SpaceMath.UnitShift - SinShift))).ToArray();

    private readonly SpaceData _data;
    private readonly List<Kind> _kinds = new();
    private int[] _fire = Array.Empty<int>();      // damage a second: by class, side of the ship, class of the target, its shield, distance
    private readonly List<(int X, int Y, int R)> _rocks = new();
    private readonly int _radius;
    private Piece[] _start = Array.Empty<Piece>(), _now = Array.Empty<Piece>();
    private bool[] _clear = Array.Empty<bool>();
    private int[] _loss = Array.Empty<int>();
    private int _n;
    public int Stick = 50;
    public bool Fixed;                             // the other side keeps the errands it has
    public bool Plain;                             // both sides do what is plain (for trials)

    /// <summary>Steps of single ships since the table was made: what its thinking costs.</summary>
    public long Work { get; private set; }

    public SandTable(SpaceData data, SpaceScene scene)
    {
        _data = data;
        _radius = (int)(scene.RadiusMm / 100);
        foreach (var c in scene.RockCircles) if (c.R >= 100_000) _rocks.Add(((int)(c.X / 100), (int)(c.Y / 100), (int)(c.R / 100)));
    }

    public Span<Piece> Pieces => _start.AsSpan(0, _n);

    private int KindOf(SpaceClass c)
    {
        for (int i = 0; i < _kinds.Count; i++) if (_kinds[i].Class == c) return i;
        _kinds.Add(new Kind
        {
            Class = c, Top = (int)(c.TopSpeed / 10_000), Gain = (int)(c.Push / 1000), Turn = Math.Max(1, Quarter * 10 / c.QuarterTicks), Good = c.GoodRangeMm / 100, Long = c.LongReachMm / 100, Room = c.RockRoomMm / 100,
            Hull = (int)c.HullMilli, Shield = (int)c.ShieldMilli, Regen = (int)c.RegenMilli, HalfLength = c.LengthMm / 400, Small = c.Small, SideOn = c.SideOn,
            CiwsReach = c.Batteries.Where(b => b.Gun == GunKind.Ciws).Select(b => b.ReachMm / 100).DefaultIfEmpty(0).Max(),
        });
        int n = _kinds.Count;
        _fire = new int[n * 4 * n * 2 * Bands];
        for (int a = 0; a < n; a++) for (int arc = 0; arc < 4; arc++) for (int t = 0; t < n; t++) for (int up = 0; up < 2; up++) for (int d = 0; d < Bands; d++)
            _fire[At(a, arc, t, up, d)] = (int)SpaceDamage.PerSecond(_data, new Fighting(_kinds[a].Class, _kinds[a].Hull, 0, 0), (GunArc)arc, new Fighting(_kinds[t].Class, _kinds[t].Hull, up == 1 ? _kinds[t].Shield : 0, 0), (d * 2L + 1) * BandDm * 50);
        return n - 1;
    }

    private int At(int by, int arc, int target, int up, int band) => (((by * 4 + arc) * _kinds.Count + target) * 2 + up) * Bands + band;

    /// <summary>Puts the pieces down as they are now.</summary>
    public void Set(IReadOnlyList<ShipView> own, IReadOnlyList<Foe_> foes)
    {
        foreach (var s in own) KindOf(s.Class);
        foreach (var f in foes) KindOf(f.Class);
        _n = own.Count + foes.Count;
        if (_start.Length < _n) { _start = new Piece[_n]; _now = new Piece[_n]; _loss = new int[_n]; _clear = new bool[_n * _n]; }
        int i = 0;
        foreach (var s in own) _start[i++] = Of(s.Id, 0, s.Class, s.Motion, s.Hull, s.Shield, s.Systems[(int)SpaceSystem.Engines], s.Systems[(int)SpaceSystem.Weapons], s.Systems[(int)SpaceSystem.ShieldGen]);
        foreach (var f in foes) _start[i++] = Of(f.Id, 1, f.Class, f.M, f.Hull, f.Shield, f.EngineHits, f.WeaponHits, 0);
        for (int f = 0; f < foes.Count; f++) // whom an enemy goes for it goes on with
            for (int j = 0; j < own.Count; j++) if (own[j].Id == foes[f].After) _start[own.Count + f].Task = new(Errand.Attack, j);
        // how much each hurts the other side when it has its best side on them
        for (int a = 0; a < _n; a++)
        {
            ref var p = ref _start[a];
            long sum = 0; int count = 0;
            for (int b = 0; b < _n; b++)
            {
                if (_start[b].Side == p.Side) continue;
                int k = _start[b].Kind, best = 0;
                for (int arc = 0; arc < 2; arc++) best = Math.Max(best, _fire[At(p.Kind, arc, k, 1, 0)] + _fire[At(p.Kind, arc, k, 0, 0)]);
                sum += best; count++;
            }
            p.Threat = count == 0 ? 1 : (int)(sum / count / 2) + 1;
        }
    }

    private Piece Of(int id, int side, SpaceClass c, in Motion m, long hull, long shield, int engines, int weapons, int generator)
    {
        int k = KindOf(c);
        return new Piece
        {
            Id = id, Kind = k, Side = side, X = (int)(m.Xmm / 100), Y = (int)(m.Ymm / 100), VX = (int)(m.VX / 10_000), VY = (int)(m.VY / 10_000), H = (int)((long)m.H * Parts / SpaceMath.Turn),
            Hull = (int)hull, Shield = (int)shield, Quiet = shield > 0 ? 9 : 0, EngineHits = Math.Min(4, engines), WeaponHits = Math.Min(4, weapons), GeneratorHits = Math.Min(4, generator), Worth = c.Cost, Task = new(Errand.Hold),
        };
    }

    /// <summary>
    /// Plays so many seconds with these errands for the own ships and returns what they are worth against each other then: what the enemy has lost less what its own side has lost, in cost.
    /// The enemy does what is plain: its big ships go for the best target near them, its small ones for a ship without a shield.
    /// </summary>
    public long Play(ReadOnlySpan<Task_> own, int seconds)
    {
        Array.Copy(_start, _now, _n);
        for (int i = 0; i < own.Length; i++) _now[i].Task = own[i];
        long before = Value();
        for (int t = 0; t < seconds; t++)
        {
            if (t % 5 == 0) Look(t == 0);
            for (int i = 0; i < _n; i++) if (!_now[i].Gone) Fly(ref _now[i]);
            Apart();
            FireAll();
            Work += _n;
        }
        return Value() - before;
    }

    /// <summary>Keeps what the last play came to as the new beginning.</summary>
    public void Keep() => Array.Copy(_now, _start, _n);

    public ReadOnlySpan<Piece> After => _now.AsSpan(0, _n);

    private long Value()
    {
        long v = 0;
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Gone) continue;
            var k = _kinds[p.Kind];
            long w = p.Worth * (300L + 550L * p.Hull / Math.Max(1, k.Hull) + 150L * p.Shield / Math.Max(1, k.Shield) - 25 * p.EngineHits);
            v += p.Side == 0 ? w : -w;
        }
        return v;
    }

    /// <summary>Who can see whom past the rocks, and whom the enemy goes for.</summary>
    private void Look(bool first)
    {
        for (int a = 0; a < _n; a++)
            for (int b = a + 1; b < _n; b++)
                if (_now[a].Side != _now[b].Side) _clear[a * _n + b] = _clear[b * _n + a] = Clear(_now[a].X, _now[a].Y, _now[b].X, _now[b].Y);
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Gone) continue;
            var k = _kinds[p.Kind];
            bool lost = p.Task.Do == Errand.Attack && _now[p.Task.Who].Gone;
            if ((p.Side == 0 || Fixed) && !lost && !Plain) continue;
            // an enemy, or one of ours whose target is gone: the best of those near it
            int best = -1; long score = long.MinValue;
            for (int j = 0; j < _n; j++)
            {
                ref var q = ref _now[j];
                if (q.Gone || q.Side == p.Side) continue;
                long d = Far(p.X - q.X, p.Y - q.Y), late = Math.Max(0, d - k.Good) / Math.Max(1, k.Top) + 10;
                long v = k.Small ? (q.Shield == 0 ? 1_000_000 : 0) - d : (long)q.Threat * _fire[At(p.Kind, k.SideOn ? 1 : 0, q.Kind, q.Shield > 0 ? 1 : 0, 0)] / Math.Max(1, (q.Hull + q.Shield) / 1000) / late;
                if (p.Task.Do == Errand.Attack && p.Task.Who == j) v += Math.Abs(v) * Stick / 100;
                if (v > score) (best, score) = (j, v);
            }
            if (best < 0) p.Task = new(Errand.Hold);
            else if (k.Small && _now[best].Shield > 0 && Friend(i) is >= 0 and var f) p.Task = new(Errand.Follow, f);
            else p.Task = new(Errand.Attack, best);
        }
    }

    private int Friend(int i)
    {
        int best = -1; long near = long.MaxValue;
        for (int j = 0; j < _n; j++)
        {
            if (_now[j].Gone || _now[j].Side != _now[i].Side || _kinds[_now[j].Kind].Small) continue;
            long d = Far(_now[j].X - _now[i].X, _now[j].Y - _now[i].Y);
            if (d < near) (best, near) = (j, d);
        }
        return best;
    }

    private static int Far(long dx, long dy) => (int)SpaceMath.Root(dx * dx + dy * dy);
    private static int Way(long dx, long dy) => (int)((long)SpaceMath.Direction(dx, dy) * Parts / SpaceMath.Turn) & (Parts - 1);
    private static int Turn(int from, int to) { int d = (to - from) & (Parts - 1); return d > Parts / 2 ? d - Parts : d; }

    private bool Clear(long x1, long y1, long x2, long y2)
    {
        long dx = x2 - x1, dy = y2 - y1, len2 = dx * dx + dy * dy;
        foreach (var (cx, cy, r) in _rocks)
        {
            long ex = cx - x1, ey = cy - y1, dot = ex * dx + ey * dy;
            if (dot <= 0 || dot >= len2) continue;
            long cross = ex * dy - ey * dx;              // distance x length
            if (Math.Abs(cross) < r * SpaceMath.Root(len2)) return false;
        }
        return true;
    }

    private void Fly(ref Piece p)
    {
        var k = _kinds[p.Kind];
        int nose = p.H, speed = 0, top = k.Top * (4 - p.EngineHits) / 4;
        switch (p.Task.Do)
        {
            case Errand.Attack:
            {
                ref var t = ref _now[p.Task.Who];
                long dx = t.X - p.X, dy = t.Y - p.Y; int d = Far(dx, dy);
                if (k.Small)
                {
                    bool armoured = _kinds[t.Kind].Class.Armoured;
                    if (t.Shield > 0 && armoured) // it waits out of its reach
                    {
                        int keep = _kinds[t.Kind].Long + 2000;
                        nose = Way(dx, dy); speed = d > keep ? top : 0;
                        if (d < keep - 3000) { nose = (nose + Parts / 2) & (Parts - 1); speed = top; }
                        break;
                    }
                    // behind it, where the engines are
                    long bx = t.X - (12000L * Sine[t.H] >> SinShift), by = t.Y - (12000L * Sine[(t.H + Quarter) & (Parts - 1)] >> SinShift);
                    if (!armoured) (bx, by) = (t.X, t.Y);
                    int left = Far(bx - p.X, by - p.Y);
                    if (left > 4000) { nose = Way(bx - p.X, by - p.Y); speed = top; }
                    else { nose = Way(dx, dy); speed = Math.Min(top, Far(t.VX, t.VY)); }
                    break;
                }
                int way = Way(dx, dy);
                if (!k.SideOn)
                {
                    nose = way;
                    speed = d > k.Good ? top : d * 100L > k.Good * 75L ? top * 40 / 100 : d * 100L > k.Good * 55L ? top * 20 / 100 : -top * 40 / 100;
                    if (Math.Abs(Turn(p.H, nose)) > Eighth) speed = Math.Min(speed, top * 20 / 100);
                }
                else if (d * 100L > k.Good * 135L) { nose = way; speed = top; }
                else
                {
                    // round it at four fifths of good range, on the side on which it already goes
                    int side = Turn(p.H, way) >= 0 ? 1 : -1, pass = k.Good * 80 / 100;
                    int lean = Math.Clamp((int)((d - (long)pass) * (Eighth * 3 / 2) / Math.Max(1, pass)), -Eighth * 3 / 4, Eighth * 3 / 4);
                    nose = (way - side * (Quarter - lean)) & (Parts - 1);
                    speed = top * 80 / 100;
                }
                break;
            }
            case Errand.Go:
            {
                long dx = p.Task.X - p.X, dy = p.Task.Y - p.Y; int d = Far(dx, dy), stop = (int)((long)top * top / (2 * Math.Max(1, k.Gain)));
                if (d > stop + 1000) { nose = Way(dx, dy); speed = Math.Abs(Turn(p.H, nose)) > Quarter ? top * 20 / 100 : top; }
                else nose = Facing(p, k);
                break;
            }
            case Errand.Follow:
            {
                ref var f = ref _now[p.Task.Who];
                long dx = f.X - p.X, dy = f.Y - p.Y; int d = Far(dx, dy);
                if (d > 16000) { nose = Way(dx, dy); speed = top; } else { nose = f.H; speed = Math.Min(top, Far(f.VX, f.VY)); }
                break;
            }
            default: nose = Facing(p, k); break;
        }
        p.H = (p.H + Math.Clamp(Turn(p.H, nose), -k.Turn, k.Turn)) & (Parts - 1);
        if (p.EngineHits < 4)
        {
            int sin = Sine[p.H], cos = Sine[(p.H + Quarter) & (Parts - 1)], wx = speed * sin >> SinShift, wy = speed * cos >> SinShift;
            int ax = wx - p.VX, ay = wy - p.VY, a = Far(ax, ay), most = Math.Max(1, k.Gain);
            if (a > most) { ax = ax * most / a; ay = ay * most / a; }
            p.VX += ax; p.VY += ay;
        }
        p.X += p.VX; p.Y += p.VY;
        // rocks: it slides along them
        foreach (var (cx, cy, r) in _rocks)
        {
            long ex = p.X - cx, ey = p.Y - cy, room = r + k.Room;
            if (Math.Abs(ex) >= room || Math.Abs(ey) >= room) continue;
            int d = Far(ex, ey);
            if (d >= room || d == 0) continue;
            p.X = (int)(cx + ex * room / d); p.Y = (int)(cy + ey * room / d);
        }
        long c2 = (long)p.X * p.X + (long)p.Y * p.Y;
        if (c2 > (long)_radius * _radius) { int d = Far(p.X, p.Y); p.X = (int)((long)p.X * _radius / d); p.Y = (int)((long)p.Y * _radius / d); }
    }

    /// <summary>Two ships never come nearer to each other than the clear space: both give way, a small one all of it.</summary>
    private void Apart()
    {
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Gone) continue;
            for (int j = i + 1; j < _n; j++)
            {
                ref var q = ref _now[j];
                int dx = q.X - p.X, dy = q.Y - p.Y;
                if (q.Gone || Math.Abs(dx) >= ClearDm || Math.Abs(dy) >= ClearDm) continue;
                int d = Far(dx, dy);
                if (d >= ClearDm) continue;
                if (d == 0) { dx = 1; d = 1; }
                int over = ClearDm - d, first = _kinds[p.Kind].Small == _kinds[q.Kind].Small ? over / 2 : _kinds[p.Kind].Small ? over : 0;
                p.X -= dx * first / d; p.Y -= dy * first / d;
                q.X += dx * (over - first) / d; q.Y += dy * (over - first) / d;
            }
        }
    }

    private const int ClearDm = 10_000;

    /// <summary>Its strong side to the nearest enemy.</summary>
    private int Facing(in Piece p, Kind k)
    {
        int best = -1; long near = long.MaxValue;
        for (int j = 0; j < _n; j++)
        {
            if (_now[j].Gone || _now[j].Side == p.Side) continue;
            long dx = _now[j].X - p.X, dy = _now[j].Y - p.Y, d = dx * dx + dy * dy;
            if (d < near) (best, near) = (j, d);
        }
        if (best < 0) return p.H;
        int way = Way(_now[best].X - p.X, _now[best].Y - p.Y);
        if (!k.SideOn) return way;
        return Turn(p.H, way) >= 0 ? (way - Quarter) & (Parts - 1) : (way + Quarter) & (Parts - 1);
    }

    private void FireAll()
    {
        Array.Clear(_loss, 0, _n);
        Span<int> best = stackalloc int[4]; Span<long> score = stackalloc long[4]; Span<int> dps = stackalloc int[4];
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Gone || p.WeaponHits >= 4) continue;
            var k = _kinds[p.Kind];
            best.Fill(-1); score.Clear(); dps.Clear();
            int sin = Sine[p.H], cos = Sine[(p.H + Quarter) & (Parts - 1)];
            for (int j = 0; j < _n; j++)
            {
                ref var q = ref _now[j];
                if (q.Gone || q.Side == p.Side || !_clear[i * _n + j]) continue;
                var t = _kinds[q.Kind];
                long dx = q.X - p.X, dy = q.Y - p.Y, reach = k.Long + k.HalfLength + t.HalfLength;
                if (Math.Abs(dx) > reach || Math.Abs(dy) > reach || dx * dx + dy * dy > reach * reach) continue;
                int gap = Math.Max(0, Far(dx, dy) - k.HalfLength - t.HalfLength), band = gap / BandDm;
                if (band >= Bands) continue;
                long fwd = dx * sin + dy * cos, right = dx * cos - dy * sin;
                int arc = Math.Abs(right) <= fwd ? 0 : Math.Abs(right) <= -fwd ? 3 : right < 0 ? 1 : 2;
                if (q.Shield == 0 && gap <= k.CiwsReach)
                {
                    q.Quiet = 0; // CIWS keeps it down
                    if (t.Class.Armoured && q.EngineHits < 4)
                    {
                        int qs = Sine[q.H], qc = Sine[(q.H + Quarter) & (Parts - 1)];
                        long back = dx * qs + dy * qc, side = dx * qc - dy * qs; // from it to us is -d: we are astern when d points along its nose
                        if (Math.Abs(side) <= back)
                        {
                            q.Bite += Ciws(p.Kind, arc) * (4 - p.WeaponHits) / 4;
                            while (q.Bite >= 100_000 && q.EngineHits < 4) { q.Bite -= 100_000; q.EngineHits++; }
                        }
                    }
                }
                int v = _fire[At(p.Kind, arc, q.Kind, q.Shield > 0 ? 1 : 0, band)];
                if (v == 0) continue;
                long s = (long)q.Threat * v / Math.Max(1, (q.Hull + q.Shield) / 1000);
                if (p.Task.Do == Errand.Attack && p.Task.Who == j) s = long.MaxValue;
                if (best[arc] < 0 || s > score[arc]) { best[arc] = j; score[arc] = s; dps[arc] = v; }
            }
            for (int arc = 0; arc < 4; arc++)
                if (best[arc] >= 0) _loss[best[arc]] += (int)((long)dps[arc] * p.Hull / k.Hull * (4 - p.WeaponHits) / 4);
        }
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Gone) continue;
            var k = _kinds[p.Kind];
            int loss = _loss[i];
            if (loss > 0)
            {
                p.Quiet = 0;
                if (p.Shield > 0) { int a = Math.Min(p.Shield, loss); p.Shield -= a; loss = (int)((long)(loss - a) * 3 / 4); }
                p.Hull -= loss;
                if (p.Hull <= 0) p.Gone = true;
            }
            else if (++p.Quiet > 5 && k.Shield > 0)
            {
                int cap = (int)((long)k.Shield * p.Hull / k.Hull);
                p.Shield = Math.Max(p.Shield, Math.Min(cap, p.Shield + (int)((long)k.Regen * p.Hull / k.Hull * (4 - p.GeneratorHits) / 4)));
            }
        }
    }

    private int Ciws(int kind, int arc)
    {
        long sum = 0;
        foreach (var b in _kinds[kind].Class.Batteries) if (b.Gun == GunKind.Ciws && (int)b.Arc == arc) sum += b.Shells * b.ShotMilli * 10 / b.ReloadTicks / 3; // about a third of them hit engines
        return (int)sum;
    }
}
