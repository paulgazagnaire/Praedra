using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace Praedra.Core.SpaceBattle;

/// <summary>What a piece on the sand table is told to do.</summary>
internal enum Errand { Attack, Go, Follow, Hold }

/// <summary>An errand and whom or where it is about; the place in decimetres.</summary>
internal readonly record struct Job(Errand Do, int Who = -1, int X = 0, int Y = 0, int Nose = -1, AttackManner Manner = AttackManner.Close);

/// <summary>
/// The table on which an admiral plays a battle ahead before it gives an order: the ships it knows of as plain pieces that fly, turn and fire once a second, by the same guns, shields and speeds as
/// in the battle but with none of its fine work: no planned ways, no dice, every shell counted at its chance to hit. Whole numbers only, and nothing here changes the battle. rule: m7-space-battle §30.2
/// </summary>
internal sealed partial class SandTable
{
    /// <summary>A ship on the table: decimetres, decimetres a second, 4096 parts of a turn, thousandths of a point.</summary>
    internal struct Piece
    {
        public long Done;
        public int Id, Kind, Side, Luck, Since, BeamHits, JumpHits, AtEdge, GoneAt, RoundX, RoundY, RoundSide, X, Y, VX, VY, H, W, Hull, Shield, Quiet, Bite, EngineHits, WeaponHits, GeneratorHits, Threat, Worth;
        public bool Gone, Leaves, Away, Round, Waits, Deep;             // Waits: an enemy that lies still is taken to stay where it is and to fire. Deep: it has not come out of the Deep yet, and is Gone till then
        public Job Job;
        public int Cold;                           // seconds until its shield is warm; 0: it is; -1: it is cold until it fights. rule: m7-space-battle §12.12
    }

    /// <summary>A class as the table needs it.</summary>
    private sealed class Kind
    {
        public required SpaceClass Class;
        public int Top, Gain, Turn, TurnGain, Good, Long, End, Room, Hull, Shield, Regen, HalfLength; // End: where it stays when it keeps away
        public int CiwsReach;
        public bool Small, SideOn;
    }

    public const int Parts = 4096;                 // of a turn
    private const int Quarter = Parts / 4, Eighth = Parts / 8, Twelfth = Parts / 12;
    private const int ThereDm = 700;               // it is where it was sent
    private const int AsternDm = 30_000;           // a place behind it no further than this it reaches stern first
    private const int BandDm = 2000, Bands = 27;   // the guns by distance, in steps of 200 m
    private const int SinShift = 14;
    private static readonly int[] Sine = Enumerable.Range(0, Parts).Select(i => (int)(SpaceMath.Sin((int)((long)i * SpaceMath.Turn / Parts)) >> (SpaceMath.UnitShift - SinShift))).ToArray();

    private readonly SpaceData _data;
    private Kind[] _kinds = Array.Empty<Kind>();
    private int[] _fire = Array.Empty<int>();      // damage a second: by class, side of the ship, class of the target, its shield, distance
    // with shells that fly straight on _fire is CIWS alone, and these two are what the others would do if every shell struck; the odds: by class of the target, distance, how much of its flank it shows, and how fast it crosses. rule: m7-space-battle §12.16
    private int[] _heavy = Array.Empty<int>(), _pulse = Array.Empty<int>();
    private short[] _heavyOdds = Array.Empty<short>(), _pulseOdds = Array.Empty<short>();
    private const int Flanks = 5, Crossings = 8, CrossingDm = 400; // the sine of the angle in quarters; the speed across the line in steps of 40 m/s
    private static readonly int[] FlankOff = { 0, 14_478, 30_000, 48_590, 90_000 }; // the angles that belong to those sines, thousandths of a degree
    private readonly (int X, int Y, int R)[] _rocks;
    private readonly bool _real;                   // shells fly straight on
    private readonly int _radius, _weakens, _least; // _weakens: percent of its fire that a ship loses with its hull; _least: and what it keeps
    private Piece[] _start = Array.Empty<Piece>(), _now = Array.Empty<Piece>();
    private bool[] _clear = Array.Empty<bool>();
    private int[] _loss = Array.Empty<int>();
    private int _n, _bite = 100_000; // so much CIWS from behind is an engine hit
    private const int Stick = 50;                  // percent: so much better another target must be for an enemy to turn to it
    private const int StrikeAfterS = 10, StrikePercent = 60, OpenPercent = 25; // the bombers are there so long after a shield is down to a quarter, and so much of their load gets through. rule: m7-space-battle §14.10
    private readonly long[] _strike = new long[2], _load = new long[2]; // what the torpedoes of either side would do to a bare hull, thousandths of a point; the first is what is left of it in this play
    private readonly int[] _open = new int[2];     // and how long a big ship of the other side has lain open to them
    public bool Onward = true;                     // who has got to its place goes on by attacking from there

    /// <summary>Steps of single ships since the table was made: what its thinking costs.</summary>
    public long Work { get; private set; }

    public SandTable(SpaceData data, SpaceScene scene)
    {
        _data = data; _real = data.Params.RealShells; _weakens = data.Params.HullWeakensFirePercent; _least = data.Params.LeastFirePercent;
        _passDm = data.Params.PassM is >= 0 and var m ? Math.Min(m * 10, ClearDm) : ClearDm;
        (_coldS, _coldGain) = (Math.Max(1, data.Params.ColdShieldTicks / Second), 100 - data.Params.ColdShieldPercent);
        _radius = (int)(scene.RadiusMm / 100);
        _rocks = scene.RockCircles.Where(c => c.R >= 100_000).Select(c => ((int)(c.X / 100), (int)(c.Y / 100), (int)(c.R / 100))).ToArray();
        _cell = 2 * _radius / Cells + 1;
        MapRocks();
    }

    // a coarse map of the field: where a ship may be near a rock at all
    private const int Cells = 64, WidestRoomDm = 16_000;
    private readonly bool[] _rocky = new bool[Cells * Cells];
    private readonly int _cell;

    private void MapRocks()
    {
        for (int i = 0; i < Cells; i++)
            for (int j = 0; j < Cells; j++)
            {
                int x = i * _cell - _radius + _cell / 2, y = j * _cell - _radius + _cell / 2;
                foreach (var (cx, cy, r) in _rocks) if (Far(x - cx, y - cy) < r + WidestRoomDm + _cell) { _rocky[i * Cells + j] = true; break; }
            }
    }

    private bool Rocky(int x, int y) => _rocky[Math.Clamp((x + _radius) / _cell, 0, Cells - 1) * Cells + Math.Clamp((y + _radius) / _cell, 0, Cells - 1)];

    private int KindOf(SpaceClass c)
    {
        for (int i = 0; i < _kinds.Length; i++) if (_kinds[i].Class == c) return i;
        _kinds = _kinds.Append(new Kind
        {
            Class = c, Top = (int)(c.TopSpeed / 10_000), Gain = (int)(c.Push / 1000), Turn = Math.Max(1, (int)((long)c.SwingRate * 10 * Parts / SpaceMath.Turn)), TurnGain = Math.Max(1, (int)((long)c.SwingGain * 100 * Parts / SpaceMath.Turn)), Good = c.GoodRangeMm / 100, Long = c.LongReachMm / 100, End = (int)Math.Min(c.LongReachMm * 94L, c.SightMm * 92L) / 10_000, Room = c.RockRoomMm / 100,
            Hull = (int)c.HullMilli, Shield = (int)c.ShieldMilli, Regen = (int)c.RegenMilli, HalfLength = c.LengthMm / 400, Small = c.Small, SideOn = c.SideOn,
            CiwsReach = c.Batteries.Where(b => b.Gun == GunKind.Ciws).Select(b => b.ReachMm / 100).DefaultIfEmpty(0).Max(),
        }).ToArray();
        int n = _kinds.Length;
        Widen(ref _fire, n);
        if (_real) { Widen(ref _heavy, n); Widen(ref _pulse, n); }
        // only the pairs that this class is one of: the others stand there already
        for (int a = 0; a < n; a++) for (int arc = 0; arc < 4; arc++) for (int t = a < n - 1 ? n - 1 : 0; t < n; t++) for (int up = 0; up < 2; up++) for (int d = 0; d < Bands; d++)
        {
            int at = At(a, arc, t, up, d); long reach = (d * 2L + 1) * BandDm * 50;
            var by = new Fighting(_kinds[a].Class, _kinds[a].Hull, 0, 0); var target = new Fighting(_kinds[t].Class, _kinds[t].Hull, up == 1 ? _kinds[t].Shield : 0, 0);
            if (!_real) { _fire[at] = (int)SpaceDamage.PerSecond(_data, by, (GunArc)arc, target, reach); continue; }
            foreach (var b in _kinds[a].Class.Batteries)
            {
                if ((int)b.Arc != arc || b.ReachMm < reach) continue;
                var w = _data.Weapon(b.Gun); long v = SpaceDamage.Dialled(_data, b.Shells * SpaceDamage.Worth(w, b.ShotMilli, target.Class, target.ShieldUp) * 10 / b.ReloadTicks, b.Gun is GunKind.Heavy or GunKind.Pulse ? b.Gun : GunKind.Ciws);
                if (b.Gun == GunKind.Heavy) _heavy[at] += (int)v; else if (b.Gun == GunKind.Pulse) _pulse[at] += (int)v; else _fire[at] += (int)(v * w.HitMilli[(int)target.Class.Size] / 1000);
            }
        }
        if (_real) AddOdds(_kinds[n - 1].Class);
        return n - 1;
    }

    /// <summary>Room for one more class in a table that is laid out as <see cref="At"/> says; what is known stays.</summary>
    private static void Widen(ref int[] table, int n)
    {
        var old = table; int had = (n - 1) * 2 * Bands, has = n * 2 * Bands; table = new int[n * 4 * has];
        for (int row = 0; row < (n - 1) * 4; row++) Array.Copy(old, row * had, table, row * has, had);
    }

    private void AddOdds(SpaceClass c)
    {
        var p = _data.Params; var odds = Known.GetOrCreateValue(p).GetValue(c, c => OddsOf(p, c));
        _heavyOdds = [.. _heavyOdds, .. odds.Heavy]; _pulseOdds = [.. _pulseOdds, .. odds.Pulse];
    }

    /// <summary>
    /// The odds at a class are the same in every play under the same rules, and working them out took longer than the play: each is worked out once. Asked by reference, never gone through in a row: other rules or another
    /// class have their own.
    /// </summary>
    private static readonly ConditionalWeakTable<SpaceParams, ConditionalWeakTable<SpaceClass, Odds>> Known = new();
    private sealed record Odds(short[] Heavy, short[] Pulse);

    private static Odds OddsOf(SpaceParams p, SpaceClass c)
    {
        short[] heavy = new short[Bands * Flanks * Crossings], pulse = new short[heavy.Length]; int at = 0;
        for (int d = 0; d < Bands; d++) for (int f = 0; f < Flanks; f++) for (int x = 0; x < Crossings; x++, at++)
        {
            var line = new ShotLine((d * 2L + 1) * BandDm * 50, (int)(FlankOff[f] * (long)SpaceMath.Degree / 1000), x * CrossingDm * 100L);
            heavy[at] = (short)ShellOdds.Milli(p, GunKind.Heavy, c, line); pulse[at] = (short)ShellOdds.Milli(p, GunKind.Pulse, c, line);
        }
        return new(heavy, pulse);
    }

    /// <summary>Damage a second at a target that shows so much of its flank (quarters of the sine) and crosses the line in so many steps of speed. rule: m7-space-battle §12.16</summary>
    private int Fire(int by, int arc, int target, int up, int band, int flank, int crossing)
    {
        int at = At(by, arc, target, up, band), light = _fire[at];
        if (!_real) return light;
        int heavy = _heavy[at], pulse = _pulse[at];
        if (heavy + pulse == 0) return light;
        int odds = ((target * Bands + band) * Flanks + flank) * Crossings + crossing;
        return light + (int)(((long)heavy * _heavyOdds[odds] + (long)pulse * _pulseOdds[odds]) / 1000);
    }

    /// <summary>The same for a target of which nothing is known but that it is near: half turned away, at a common speed.</summary>
    private int Fire(int by, int arc, int target, int up) => Fire(by, arc, target, up, 0, 3, 2);

    private int At(int by, int arc, int target, int up, int band) => (((by * 4 + arc) * _kinds.Length + target) * 2 + up) * Bands + band;

    /// <summary>The bombers that are ready: one's own as they are, of the enemy's those in sight, taken to have all their torpedoes. rule: m7-space-battle §30.2</summary>
    public void Bombers(SpaceView v)
    {
        _load[0] = _load[1] = 0;
        foreach (var f in v.Fighters)
            if (f.Class.Fighter is { Tube: { } tube } kind && f.State != FighterState.Rearming)
                _load[f.Side == v.Side ? 0 : 1] += (long)(f.Side == v.Side ? f.Torpedoes : kind.Torpedoes) * SpaceDamage.Dialled(_data, tube.ShotMilli, GunKind.Torpedo) * StrikePercent / 100;
    }

    /// <summary>A big ship whose shield is nearly gone draws the bombers: once in a play, and the dearest one first.</summary>
    private void Strike()
    {
        for (int side = 0; side < 2; side++)
        {
            if (_strike[side] == 0) continue;
            int best = -1;
            for (int i = 0; i < _n; i++)
            {
                ref var p = ref _now[i];
                if (p.Gone || p.Side == side || _kinds[p.Kind].Small || p.Shield * 100L > _kinds[p.Kind].Shield * (long)OpenPercent) continue;
                if (best < 0 || p.Worth > _now[best].Worth) best = i;
            }
            _open[side] = best < 0 ? 0 : _open[side] + 1;
            if (_open[side] < StrikeAfterS) continue;
            ref var q = ref _now[best];
            q.Hull -= (int)Math.Min(q.Hull, Math.Max(0, _strike[side] - q.Shield)); q.Shield = 0; q.Quiet = 0; _strike[side] = 0;
            if (q.Hull <= 0) q.Gone = true;
        }
    }

    /// <summary>Puts the pieces down as they are now.</summary>
    public void Set(IReadOnlyList<ShipView> own, IReadOnlyList<Known> foes, Func<Known, bool> waits, int tick = 0)
    {
        _tick = tick;
        foreach (var s in own) KindOf(s.Class);
        foreach (var f in foes) KindOf(f.Class);
        _n = own.Count + foes.Count;
        if (_start.Length < _n) { _start = new Piece[_n]; _now = new Piece[_n]; _loss = new int[_n]; _clear = new bool[_n * _n]; }
        int i = 0;
        foreach (var s in own) _start[i++] = Of(s.Id, 0, s.Class, s.Motion, s.Hull, s.Shield, s.Systems[(int)SpaceSystem.Engines], s.Systems[(int)SpaceSystem.Weapons], s.Systems[(int)SpaceSystem.ShieldGen], s.WarmAt);
        foreach (var f in foes) _start[i++] = Of(f.Id, 1, f.Class, f.M, f.Hull, f.Shield, f.EngineHits, f.WeaponHits, 0, f.WarmAt);
        for (int f = 0; f < foes.Count; f++) // whom an enemy goes for it goes on with
            if (waits(foes[f])) _start[own.Count + f].Waits = true;
            else for (int j = 0; j < own.Count; j++) if (own[j].Id == foes[f].After) _start[own.Count + f].Job = new(Errand.Attack, j);
        // how much each hurts the other side when it has its best side on them
        for (int a = 0; a < _n; a++)
        {
            ref var p = ref _start[a];
            long sum = 0; int count = 0;
            for (int b = 0; b < _n; b++)
            {
                if (_start[b].Side == p.Side) continue;
                int k = _start[b].Kind, best = 0;
                for (int arc = 0; arc < 2; arc++) best = Math.Max(best, Fire(p.Kind, arc, k, 1) + Fire(p.Kind, arc, k, 0));
                sum += best; count++;
            }
            p.Threat = count == 0 ? 1 : (int)(sum / count / 2) + 1;
        }
    }

    /// <summary>The ships the battle is about, by id, and what each of them counts here. rule: m7-space-battle §30.9</summary>
    public (ImmutableArray<int> Ships, int Worth)? About { get; set; }

    /// <summary>A ship counts what it does in a fight (`Worth`), not its price: a troop ship is dear and hurts nobody, a Rake is cheap for what it does. rule: m7-space-battle §30.2, §31.3</summary>
    private int WorthOf(int id, SpaceClass c) => About is { } a && a.Ships.Contains(id) ? Math.Max(a.Worth, c.Worth) : c.Worth;

    private const int Second = 10;                // ticks: one step of the table
    private int _tick;
    private readonly int _coldS, _coldGain;       // so long a cold shield needs once its ship fights, and so much of 100 it has to gain. rule: m7-space-battle §12.12

    private Piece Of(int id, int side, SpaceClass c, in Motion m, long hull, long shield, int engines, int weapons, int generator, int warmAt = 0)
    {
        int k = KindOf(c);
        return new Piece
        {
            Id = id, Kind = k, Side = side, X = (int)(m.Xmm / 100), Y = (int)(m.Ymm / 100), VX = (int)(m.VX / 10_000), VY = (int)(m.VY / 10_000), H = Part(m.H), W = (int)((long)m.W * 10 * Parts / SpaceMath.Turn),
            Hull = (int)hull, Shield = (int)shield, Quiet = shield > 0 ? 9 : 0, EngineHits = Math.Min(4, engines), WeaponHits = Math.Min(4, weapons), GeneratorHits = Math.Min(4, generator), Cold = warmAt <= 0 ? warmAt : Math.Max(0, (warmAt - _tick + Second - 1) / Second), Worth = WorthOf(id, c), Job = new(Errand.Hold), Luck = 100, GoneAt = -1,
        };
    }

    /// <summary>
    /// Plays so many seconds with these errands for the own ships and returns what they are worth against each other then: what the enemy has lost less what its own side has lost, in points of worth.
    /// The enemy does what is plain: its big ships go for the best target near them, its small ones for a ship without a shield.
    /// </summary>
    public long Play(ReadOnlySpan<Job> own, int seconds)
    {
        Array.Copy(_start, _now, _n);
        for (int i = 0; i < own.Length; i++) _now[i].Job = own[i];
        long before = Value();
        for (int side = 0; side < 2; side++) { _strike[side] = _load[side]; _open[side] = 0; }
        for (int t = 0; t < seconds; t++)
        {
            if (t % 5 == 0) Look(t == 0);
            for (int i = 0; i < _n; i++) if (!_now[i].Gone) Fly(ref _now[i]);
            Apart();
            FireAll();
            Strike();
            Work += _n;
        }
        return Value() - before;
    }

    /// <summary>The pieces as the last play left them, the own ones first.</summary>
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
                if (_now[a].Side != _now[b].Side && !_now[a].Gone && !_now[b].Gone)
                    _clear[a * _n + b] = _clear[b * _n + a] = Far(_now[a].X - _now[b].X, _now[a].Y - _now[b].Y) < Math.Max(_kinds[_now[a].Kind].Long, _kinds[_now[b].Kind].Long) + LookSpareDm && Clear(_now[a].X, _now[a].Y, _now[b].X, _now[b].Y);
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Gone) continue;
            var k = _kinds[p.Kind];
            bool lost = p.Job.Do == Errand.Attack && _now[p.Job.Who].Gone;
            // it has got to where it was sent, and has stood there for a look or two: from then on it fights
            if (Onward && p.Side == 0 && !first && p.Job.Do == Errand.Go && Far(p.X - p.Job.X, p.Y - p.Job.Y) < ThereDm) lost = true;
            if (p.Side == 0 && !lost && !_whole || p.Waits || p.Leaves) continue;
            // an enemy, or one of ours whose target is gone: the best of those near it
            int best = -1; long score = long.MinValue;
            for (int j = 0; j < _n; j++)
            {
                ref var q = ref _now[j];
                if (q.Gone || q.Side == p.Side) continue;
                long d = Far(p.X - q.X, p.Y - q.Y), late = Math.Max(0, d - k.Good) / Math.Max(1, k.Top) + 10;
                long v = k.Small ? (q.Shield == 0 ? 1_000_000 : 0) - d : (long)q.Threat * Fire(p.Kind, k.SideOn ? 1 : 0, q.Kind, q.Shield > 0 ? 1 : 0) / Math.Max(1, (q.Hull + q.Shield) / 1000) / late;
                if (_whole && !k.Small) v = v * _taste[i * _n + j] / 100;
                if (p.Job.Do == Errand.Attack && p.Job.Who == j) v += Math.Abs(v) * Stick / 100;
                if (v > score) (best, score) = (j, v);
            }
            if (best < 0) p.Job = new(Errand.Hold);
            else if (k.Small && _now[best].Shield > 0 && Friend(i) is >= 0 and var f) p.Job = new(Errand.Follow, f);
            else p.Job = new(Errand.Attack, best);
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

    /// <summary>The length of a vector to within one part in sixty, and its direction to within one part of 4096: enough for a table, and many times as quick as the battle's own.</summary>
    private static int Far(int dx, int dy)
    {
        int a = Math.Abs(dx), b = Math.Abs(dy);
        if (a < b) (a, b) = (b, a);
        return (int)(b * 5L < a * 2L ? a * 1008L + b * 200L : a * 848L + b * 600L) >> 10;
    }

    private const int Slopes = 1024;
    private static readonly short[] Angle = Enumerable.Range(0, Slopes + 1).Select(i => (short)((long)SpaceMath.Direction(i, Slopes) * Parts / SpaceMath.Turn)).ToArray();

    private static int Way(int dx, int dy)
    {
        int ax = Math.Abs(dx), ay = Math.Abs(dy);
        if (ax == 0 && ay == 0) return 0;
        int a = ax <= ay ? Angle[(int)((long)ax * Slopes / ay)] : Quarter - Angle[(int)((long)ay * Slopes / ax)];
        return (dy >= 0 ? dx >= 0 ? a : -a : dx >= 0 ? Parts / 2 - a : Parts / 2 + a) & (Parts - 1);
    }
    public static int Part(int heading) => (int)((long)heading * Parts / SpaceMath.Turn) & (Parts - 1);
    private static int Turn(int from, int to) { int d = (to - from) & (Parts - 1); return d > Parts / 2 ? d - Parts : d; }

    private bool Clear(long x1, long y1, long x2, long y2)
    {
        long dx = x2 - x1, dy = y2 - y1, len2 = dx * dx + dy * dy, len = SpaceMath.Root(len2);
        foreach (var (cx, cy, r) in _rocks)
        {
            long ex = cx - x1, ey = cy - y1, dot = ex * dx + ey * dy;
            if (dot <= 0 || dot >= len2) continue;
            long cross = ex * dy - ey * dx;              // distance x length
            if (Math.Abs(cross) < r * len) return false;
        }
        return true;
    }

    private void Fly(ref Piece p)
    {
        var k = _kinds[p.Kind];
        int top = k.Top * (4 - p.EngineHits) / 4, nose = p.H, wx = 0, wy = 0; // the speed it wants, and where its nose goes
        int rx = p.RoundX - p.X, ry = p.RoundY - p.Y;
        if (p.Round && Far(rx, ry) is >= ThereDm and var rd) Toward(p, k, rx, ry, rd, rd + _radius, top, -1, out nose, out wx, out wy); // a rock lies in its way: past that first
        else switch (p.Job.Do)
        {
            case Errand.Attack:
            {
                ref var t = ref _now[p.Job.Who];
                int dx = t.X - p.X, dy = t.Y - p.Y, d = Math.Max(1, Far(dx, dy));
                if (k.Small) { Stalk(ref p, k, ref t, dx, dy, d, top, out nose, out wx, out wy); break; }
                int way = Way(dx, dy), good = k.Good;
                bool away = p.Job.Manner == AttackManner.KeepAway;
                if (away) good = Math.Max(good, k.End);
                else if (p.Job.Manner == AttackManner.FromBehind)
                {
                    // round it, out of the reach of its guns, until it is near its stern
                    int off = Turn((t.H + Parts / 2) & (Parts - 1), (way + Parts / 2) & (Parts - 1));
                    if (Math.Abs(off) > Eighth * 5 / 4)
                    {
                        int at = way + Parts / 2 - Math.Sign(off) * Math.Min(Math.Abs(off), Eighth), out_ = _kinds[t.Kind].Long * 105 / 100;
                        int gx = t.X + (int)(out_ * (long)Sine[at & (Parts - 1)] >> SinShift) - p.X, gy = t.Y + (int)(out_ * (long)Sine[(at + Quarter) & (Parts - 1)] >> SinShift) - p.Y;
                        Toward(p, k, gx, gy, Math.Max(1, Far(gx, gy)), Math.Max(Far(gx, gy), 2 * out_), top, -1, out nose, out wx, out wy);
                        break;
                    }
                }
                if (!k.SideOn)
                {
                    nose = way;
                    if (d > good) { Toward(p, k, dx, dy, d, d - good * 9 / 10, top, way, out nose, out wx, out wy); break; }
                    int along = away ? d * 94L > good * 86L ? 0 : -top * 50 / 100 : d * 100L > good * 75L ? top * 40 / 100 : d * 100L > good * 55L ? top * 20 / 100 : -top * 50 / 100;
                    if (Math.Abs(Turn(p.H, way)) > Twelfth) along = top * 20 / 100;
                    Ahead(p.H, along, out wx, out wy);
                }
                else if (d * 100L > good * 135L) Toward(p, k, dx, dy, d, d, top, -1, out nose, out wx, out wy);
                else
                {
                    // round it at four fifths of good range, on the side on which it already goes: the way leads past it, the flank stays on it
                    long pass = good * 80 / 100, cross = (long)dx * (p.VY - t.VY) - (long)dy * (p.VX - t.VX);
                    int side = Math.Abs(cross) > (long)d * 100 ? cross > 0 ? 1 : -1 : Turn(p.H, way) >= 0 ? 1 : -1; // plus: it keeps the target to starboard
                    int off = d > pass ? Way((int)pass, (int)SpaceMath.Root(d * (long)d - pass * pass)) : Quarter + (int)Math.Min(Parts * 35 / 360, (pass - d) * (Parts * 115 / 360) / pass);
                    int want = way - side * off, flank = way - side * Quarter, v = Far(p.VX, p.VY);
                    bool fits = v * 100 > top * 60 && Math.Abs(Turn(Way(p.VX, p.VY), want)) < Parts / 24;
                    nose = fits ? flank : flank + Math.Clamp(Turn(flank, want), -Twelfth, Twelfth);
                    Ahead(want, fits ? v : top * 85 / 100, out wx, out wy);
                }
                break;
            }
            case Errand.Go:
            {
                int dx = p.Job.X - p.X, dy = p.Job.Y - p.Y, d = Far(dx, dy);
                if (d < ThereDm) nose = p.Job.Nose >= 0 ? p.Job.Nose : p.H; else Toward(p, k, dx, dy, d, d, top, p.Job.Nose, out nose, out wx, out wy);
                break;
            }
            case Errand.Follow:
            {
                ref var f = ref _now[p.Job.Who];
                int dx = f.X - p.X, dy = f.Y - p.Y, d = Far(dx, dy);
                if (d > 18_000) Toward(p, k, dx, dy, d, d, top, -1, out nose, out wx, out wy);
                else { nose = Far(f.VX, f.VY) > 100 ? Way(f.VX, f.VY) : f.H; Ahead(nose, Math.Min(top, Far(f.VX, f.VY)), out wx, out wy); }
                break;
            }
            default: nose = p.Job.Nose >= 0 ? p.Job.Nose : p.H; break;
        }
        Swing(ref p, k, nose & (Parts - 1));
        if (p.EngineHits < 4) Push(ref p, k, wx, wy);
        p.X += p.VX; p.Y += p.VY;
        // rocks: it slides along them
        if (Rocky(p.X, p.Y)) foreach (var (cx, cy, r) in _rocks)
        {
            int ex = p.X - cx, ey = p.Y - cy, room = r + k.Room;
            if (Math.Abs(ex) >= room || Math.Abs(ey) >= room) continue;
            int d = Far(ex, ey);
            if (d >= room || d == 0) continue;
            p.X = (int)(cx + (long)ex * room / d); p.Y = (int)(cy + (long)ey * room / d);
        }
        long c2 = (long)p.X * p.X + (long)p.Y * p.Y;
        if (c2 > (long)_radius * _radius) { int d = Far(p.X, p.Y); p.X = (int)((long)p.X * _radius / d); p.Y = (int)((long)p.Y * _radius / d); }
    }

    /// <summary>The nose comes round: slowly at first, at the class's own rate, and in time to stop on the mark.</summary>
    private static void Swing(ref Piece p, Kind k, int nose)
    {
        int e = Turn(p.H, nose), rate = Math.Min(k.Turn, (int)SpaceMath.Root(2L * k.TurnGain * Math.Abs(e)));
        if (Math.Abs(e) <= k.TurnGain) rate = Math.Abs(e);
        if (e < 0) rate = -rate;
        p.W += Math.Clamp(rate - p.W, -k.TurnGain, k.TurnGain);
        p.H = (p.H + p.W) & (Parts - 1);
    }

    /// <summary>The main engines push along the nose, the jets brake with the same force and lean only weakly to the side.</summary>
    private static void Push(ref Piece p, Kind k, int wx, int wy)
    {
        int ax = wx - p.VX, ay = wy - p.VY, a = Far(ax, ay);
        if (a == 0) return;
        bool brakes = (long)ax * p.VX + (long)ay * p.VY < 0;
        int off = Math.Abs(Turn(p.H, Way(ax, ay))), most = Math.Max(1, brakes || off < Eighth || off > Parts / 2 - Eighth ? k.Gain : k.Gain / 3);
        if (a > most) { ax = (int)((long)ax * most / a); ay = (int)((long)ay * most / a); }
        p.VX += ax; p.VY += ay;
    }

    private static void Ahead(int way, int speed, out int wx, out int wy)
    {
        way &= Parts - 1;
        wx = (int)((long)speed * Sine[way] >> SinShift); wy = (int)((long)speed * Sine[(way + Quarter) & (Parts - 1)] >> SinShift);
    }

    /// <summary>
    /// A flight straight there, to stand still after <paramref name="left"/>: a near place behind it stern first at half speed; else the nose comes round, then the engines burn, then it glides with the nose
    /// already where it is to be at the end, and brakes.
    /// </summary>
    private static void Toward(in Piece p, Kind k, int dx, int dy, int d, int left, int top, int last, out int nose, out int wx, out int wy)
    {
        int way = Way(dx, dy), turn = Math.Abs(Turn(p.H, way)), v = Far(p.VX, p.VY);
        long stop = (long)v * v / (2 * Math.Max(1, k.Gain));
        if (turn > Parts / 2 - Eighth && d < AsternDm)
        {
            nose = last >= 0 ? last : p.H;
            int back = left <= stop + v / 2 ? 0 : top / 2;
            Ahead(way, back, out wx, out wy);
            return;
        }
        bool onWay = v * 100 >= top * 85 && Math.Abs(Turn(Way(p.VX, p.VY), way)) < Parts / 36;
        nose = onWay && last >= 0 && left * 10L / Math.Max(1, v) < k.Class.QuarterTicks * 5L / 4 + stop * 10 / Math.Max(1, v) ? last : way;
        if (left <= stop + v / 2) Ahead(way, Math.Max(0, Math.Min(v, left) - k.Gain), out wx, out wy);
        else if (onWay) Ahead(way, Math.Max(v, top), out wx, out wy);
        else if (turn < Twelfth) Ahead(way, top, out wx, out wy);
        else Ahead(p.H, Math.Min(v, top / 10), out wx, out wy);
    }

    /// <summary>A small ship at its prey: it waits out of reach while an armoured one has its shield, goes for its stern when it is down, and flies at a thin one.</summary>
    private void Stalk(ref Piece p, Kind k, ref Piece t, int dx, int dy, int d, int top, out int nose, out int wx, out int wy)
    {
        var tk = _kinds[t.Kind];
        if (t.Shield > 0 && tk.Class.Armoured)
        {
            int keep = tk.Long + 2000;
            nose = Way(dx, dy);
            if (d < keep - 3000) { nose = (nose + Parts / 2) & (Parts - 1); Ahead(p.H, top, out wx, out wy); }
            else if (d > keep) Toward(p, k, dx, dy, d, d - keep + 1000, top, -1, out nose, out wx, out wy);
            else { nose = (nose + Quarter) & (Parts - 1); Ahead(p.H, top * 60 / 100, out wx, out wy); }
            return;
        }
        if (tk.Class.Armoured)
        {
            int bx = dx - (12_000 * Sine[t.H] >> SinShift), by = dy - (12_000 * Sine[(t.H + Quarter) & (Parts - 1)] >> SinShift);
            int left = Far(bx, by);
            if (left > 3000) Toward(p, k, bx, by, left, left + 4000, top, -1, out nose, out wx, out wy);
            else { nose = Way(dx, dy); (wx, wy) = (t.VX, t.VY); }
            return;
        }
        nose = Way(dx, dy);
        if (d > k.Good * 9 / 10 || (long)dx * p.VX + (long)dy * p.VY > 0 && d > k.Good / 2) Ahead(p.H, top, out wx, out wy);
        else { nose = (nose + Quarter * 5 / 3) & (Parts - 1); Ahead(p.H, top, out wx, out wy); }
    }

    /// <summary>Two enemies never come nearer to each other than the clear space, two friends only as near as they may pass: both give way, a small one all of it. rule: m7-space-battle §6.1, §30.4</summary>
    private void Apart()
    {
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Gone) continue;
            for (int j = i + 1; j < _n; j++)
            {
                ref var q = ref _now[j];
                int clear = p.Side == q.Side ? _passDm : ClearDm;
                int dx = q.X - p.X, dy = q.Y - p.Y;
                if (q.Gone || Math.Abs(dx) >= clear || Math.Abs(dy) >= clear) continue;
                int d = Far(dx, dy);
                if (d >= clear) continue;
                if (d == 0) { dx = 1; d = 1; }
                int over = clear - d, first = _kinds[p.Kind].Small == _kinds[q.Kind].Small ? over / 2 : _kinds[p.Kind].Small ? over : 0;
                p.X -= dx * first / d; p.Y -= dy * first / d;
                q.X += dx * (over - first) / d; q.Y += dy * (over - first) / d;
            }
        }
    }

    private const int ClearDm = 10_000;
    private readonly int _passDm;                 // between friends
    private const int LookSpareDm = 15_000;        // two ships come so much nearer to each other between two looks, their lengths counted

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
                int gap = Math.Max(0, Far((int)dx, (int)dy) - k.HalfLength - t.HalfLength), band = gap / BandDm;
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
                            while (q.Bite >= _bite && q.EngineHits < 4) { q.Bite -= _bite; q.EngineHits++; }
                        }
                    }
                }
                int v;
                if (_real)
                {
                    int far = Math.Max(1, gap + k.HalfLength + t.HalfLength), flank = (int)Math.Min(Flanks - 1, ((Math.Abs(dx * Sine[(q.H + Quarter) & (Parts - 1)] - dy * Sine[q.H]) >> SinShift) * 8 / far + 1) / 2);
                    v = Fire(p.Kind, arc, q.Kind, q.Shield > 0 ? 1 : 0, band, flank, (int)Math.Min(Crossings - 1, (Math.Abs(q.VX * dy - q.VY * dx) / far + CrossingDm / 2) / CrossingDm));
                }
                else v = _fire[At(p.Kind, arc, q.Kind, q.Shield > 0 ? 1 : 0, band)];
                if (v == 0) continue;
                long s = (long)q.Threat * v / Math.Max(1, (q.Hull + q.Shield) / 1000);
                if (p.Job.Do == Errand.Attack && p.Job.Who == j) s = long.MaxValue;
                if (best[arc] < 0 || s > score[arc]) { best[arc] = j; score[arc] = s; dps[arc] = v; }
            }
            // what a hurt ship still fires with, as in the battle. rule: m7-space-battle §12.3
            // turrets serve more than one side: the best side has all of its own, the others what is left of them
            int most = 0;
            for (int arc = 1; arc < 4; arc++) if (dps[arc] > dps[most]) most = arc;
            if (p.Cold < 0 && !k.Small && (most > 0 || dps[0] > 0)) p.Cold = _coldS; // it fires: from now on it gets warm
            long able = Math.Max((long)p.Hull * _weakens + (long)k.Hull * (100 - _weakens), (long)k.Hull * _least), whole = k.Hull * 100L; // rule: m7-space-battle §12.3
            for (int arc = 0; arc < 4; arc++)
                if (best[arc] >= 0) { int done = (int)(dps[arc] * able / whole * (4 - p.WeaponHits) / (arc == most ? 4 : 8) * p.Luck / 100); _loss[best[arc]] += done; p.Done += done; }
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
                if (p.Cold < 0) p.Cold = _coldS;
            }
            if (p.Cold != 0)
            {
                if (p.Cold < 0) continue;
                // it rises by itself, whatever hits it. rule: m7-space-battle §12.12
                p.Shield = Math.Min((int)((long)k.Shield * p.Hull / k.Hull), p.Shield + (int)((long)k.Shield * _coldGain / 100 / _coldS)); p.Cold--;
            }
            else if (loss <= 0 && ++p.Quiet > 5 && k.Shield > 0)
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
        return (int)SpaceDamage.Dialled(_data, sum, GunKind.Ciws);
    }
}
