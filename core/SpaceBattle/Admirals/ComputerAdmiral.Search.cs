namespace Praedra.Core.SpaceBattle;

/// <summary>This part: nobody is in sight. Its ships spread out over what nobody has looked at, where the enemy could have got to; after a while the big ones go to the middle. rule: m7-space-battle §30.8</summary>
public sealed partial class ComputerAdmiral
{
    private const long GridMm = 1_800_000;         // the field in squares of this size
    private const int SightPercent = 80;           // a place this near, of what the ship sees at the most, has been looked at
    private const int MiddleS = 60, SweepS = 100;  // so long after nobody was seen: to the middle; and on from there
    private const long MiddleMm = 1_800_000;       // the middle is reached
    private const long ApartMm = 3_500_000;        // two that search keep so far apart
    private const int StaleS = 200;                // longer ago than this makes no difference
    private const long LookRockMm = 150_000;       // behind a rock of this size a ship is not seen
    private const long HideMm = 400_000;           // a head of a cloud of this size hides a ship
    private const int RestPercent = 5;             // of its top speed: slower than that it stands
    private const int PerKm = 9, NotThere = 60;    // points: what a kilometre of way costs, and a place where nobody can be yet

    private int _quietSince;
    private (long X, long Y)[] _squares = Array.Empty<(long, long)>();
    private int[] _lookedAt = Array.Empty<int>();
    private ulong[] _clouds = Array.Empty<ulong>();   // which clouds a square lies in
    private readonly SortedDictionary<int, int> _square = new(); // by ship: the square it goes to

    private void Search()
    {
        if (_p.Tick % StepTicks != 1) return;
        if (_p.Seen.Count > 0 && Quiet == 0) { if (Beginner) OneByOne(); else Chase(); return; }
        if (Goal != null) { _stage = Stage.Approach; Change(Defends ? AdmiralPlan.StandOff : AdmiralPlan.Press); return; } // they come to the place, or it is theirs already: nobody looks for them elsewhere. rule: m7-space-battle §30.10
        if (_squares.Length == 0) Squares();
        LookAround();
        var sent = new List<(long X, long Y)>();
        bool middle = Quiet >= MiddleS && _p.Big.Count > 0;
        if (middle && Quiet >= SweepS && _p.Big.Exists(s => Picture.Far(s.Motion, (0, 0)) < MiddleMm)) _middleDone = true;
        int nth = 0;
        foreach (var s in middle ? _p.Big.Concat(_p.Small) : _p.Small.Concat(_p.Big))
        {
            if (Picture.Drifts(s) || Later(s)) continue;
            if (middle && !_middleDone && !s.Class.Small)
            {
                int h = SpaceMath.Wrap(_axis + (long)SpaceMath.Turn / Math.Max(1, _p.Big.Count) * nth++);
                long r = _p.Big.Count == 1 ? 0 : BesideMm;
                var to = Spot(s, (SpaceMath.Scale(r, SpaceMath.Sin(h)), SpaceMath.Scale(r, SpaceMath.Cos(h))));
                Send(s, to, null); sent.Add(to);
                continue;
            }
            int q = Square(s, sent);
            if (_square.TryGetValue(s.Id, out int before) && before != q) _sentTo.Remove(s.Id); // two places to look at may lie near each other: it goes there all the same
            _square[s.Id] = q; sent.Add(_squares[q]);
            Send(s, Spot(s, _squares[q]), null);
        }
    }

    private bool _middleDone;

    /// <summary>For so many seconds nobody has been in sight.</summary>
    private int Quiet => (_p.Tick - Math.Max(_seenAt, 0)) / 10;

    /// <summary>Somebody is in sight but not in reach: everybody who has nothing better to do goes there.</summary>
    private void Chase()
    {
        _square.Clear(); _middleDone = false;
        foreach (var s in _p.Own)
        {
            if (Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Attack && _p.Foe(s.Order.Target) is { Seen: true }) continue;
            if (Nearest(s) is { } f) { _sentTo.Remove(s.Id); Give(SpaceOrder.Attack(s.Id, f.Id)); }
        }
    }

    private void Squares()
    {
        long most = _p.View.Scene.RadiusMm - 2 * EdgeSpareMm;
        var all = new List<(long, long)>();
        for (long x = -most / GridMm * GridMm; x <= most; x += GridMm)
            for (long y = -most / GridMm * GridMm; y <= most; y += GridMm)
                if (SpaceMath.Length(x, y) <= most && _p.View.Scene.RockCircles.All(r => SpaceMath.Length(r.X - x, r.Y - y) > r.R)) all.Add((x, y));
        // a cloud hides whoever lies in it, and no square need fall into one: the biggest heads of each are places to look at too, not two near each other
        foreach (var c in _p.View.Scene.Gas.SelectMany(g => g.Circles).OrderByDescending(c => c.R).ThenBy(c => c.X).ThenBy(c => c.Y))
            if (c.R >= HideMm && SpaceMath.Length(c.X, c.Y) <= most && all.TrueForAll(q => GasAt(q) == 0 || SpaceMath.Length(q.Item1 - c.X, q.Item2 - c.Y) > c.R) && _p.View.Scene.RockCircles.All(r => SpaceMath.Length(r.X - c.X, r.Y - c.Y) > r.R)) all.Add((c.X, c.Y));
        _squares = all.ToArray();
        _clouds = _squares.Select(GasAt).ToArray();
        _lookedAt = new int[_squares.Length];
        Array.Fill(_lookedAt, -StaleS * 10);
    }

    /// <summary>The clouds this place lies in, one bit each.</summary>
    private ulong GasAt((long X, long Y) p)
    {
        ulong clouds = 0; int i = 0;
        foreach (var g in _p.View.Scene.Gas) { if (g.Circles.Any(c => SpaceMath.Length(c.X - p.X, c.Y - p.Y) < c.R)) clouds |= 1UL << i; i++; }
        return clouds;
    }

    private void LookAround()
    {
        for (int i = 0; i < _squares.Length; i++) if (Looked(_squares[i], _clouds[i])) _lookedAt[i] = _p.Tick;
    }

    /// <summary>One of its ships looks at this place now, which lies in these clouds.</summary>
    private bool Looked((long X, long Y) q, ulong clouds)
    {
        foreach (var s in _p.Own)
        {
            long sight = s.Class.SightMm;
            if (clouds != 0) sight = (clouds & GasAt((s.Motion.Xmm, s.Motion.Ymm))) == 0 ? 0 : sight * _p.View.Data.Params.GasSightPercent / 100; // from outside nobody sees into a cloud. rule: m7-space-battle §13.1
            if (Picture.Far(s.Motion, q) * 100 <= sight * SightPercent && !Behind(s.Motion, q)) return true;
        }
        return false;
    }

    /// <summary>A rock lies between the two.</summary>
    private bool Behind(in Motion m, (long X, long Y) p)
    {
        long dx = p.X - m.Xmm, dy = p.Y - m.Ymm, d = Math.Max(1000, SpaceMath.Length(dx, dy));
        foreach (var r in _p.View.Scene.RockCircles)
        {
            if (r.R < LookRockMm) continue;
            long rx = r.X - m.Xmm, ry = r.Y - m.Ymm, along = (rx * (dx / 1000) + ry * (dy / 1000)) / (d / 1000);
            if (along <= 0 || along >= d) continue;
            if (Math.Abs(rx * (dy / 1000) - ry * (dx / 1000)) / (d / 1000) < r.R) return true;
        }
        return false;
    }

    /// <summary>The square this ship looks at next: long not seen, near, where an enemy could be by now, and not where a friend goes. rule: m7-space-battle §30.8</summary>
    private int Square(ShipView s, List<(long X, long Y)> sent)
    {
        // it has come as near as it can, for a rock: that has to do, else it stands there for the rest of the battle
        if (_square.TryGetValue(s.Id, out int had) && _sentTo.TryGetValue(s.Id, out var place) && Picture.Far(s.Motion, place) < DoneMm && s.Motion.Speed * 100 < s.Class.TopSpeed * RestPercent) _lookedAt[had] = _p.Tick;
        if (_square.TryGetValue(s.Id, out had) && _p.Tick - _lookedAt[had] > StepTicks * 2 && s.Order?.Kind == SpaceOrderKind.Move) return had;
        int best = 0; long most = long.MinValue;
        for (int i = 0; i < _squares.Length; i++)
        {
            var q = _squares[i];
            long points = Math.Min(StaleS, (_p.Tick - _lookedAt[i]) / 10) - Picture.Far(s.Motion, q) / 1_000_000 * PerKm;
            bool there = _p.Foes.Count == 0;
            foreach (var f in _p.Foes) there |= Picture.Far(f.M, q) < GridMm + (_p.Tick - f.SeenAt) * f.Class.TopSpeed / 1000;
            if (!there) points -= NotThere;
            foreach (var o in sent) if (SpaceMath.Length(o.X - q.X, o.Y - q.Y) < ApartMm) points -= StaleS;
            if (points > most) (best, most) = (i, points);
        }
        return best;
    }
}
