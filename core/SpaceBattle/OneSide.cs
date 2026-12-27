namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The way of the first of several ships that got one order together, from where it set out to where it goes, and the way that the ship which asks has flown since. The others
/// pass the rocks on the same side as the first. rule: m7-space-battle §7.11
/// </summary>
internal sealed class OneSide
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §Numbers (in the code)
    private const long GreatMm = 500_000;   // no rock of this half size or more may lie between the two ways,
    private const long SpareMm = 1_000_000; // and no smaller one, when they are somewhere so much further apart than at their ends:
    private const long StepMm = 500_000;    // looked at so far apart
    private const int Tries = 3;            // a way with the first ship is looked for so often: round one rock it may come to the wrong side of the next

    private readonly List<(long X, long Y)> _first, _flown;

    public OneSide(List<(long X, long Y)> first, List<(long X, long Y)> flown) { _first = first; _flown = flown; }

    /// <summary>This way passes the rocks with the first ship: no rock lies between the two, or they are one road all the same.</summary>
    public bool Along(long x, long y, Route r, SpaceScene scene) => Along(Whole(x, y, r), _flown.Count, scene);

    /// <summary>No great rock lies between this way and that of the first ship: enough for one whose straight way is free.</summary>
    public bool Together(long x, long y, Route r, SpaceScene scene) => Whole(x, y, r) is var way && !scene.Rocks.Any(rock => Great(rock) && Winds(way, rock.Circles[0]));

    private List<(long X, long Y)> Whole(long x, long y, Route r)
    {
        var way = new List<(long X, long Y)>(_flown) { (x, y) };
        for (int i = 0; i <= r.Last; i++) way.Add((r.X[i], r.Y[i]));
        return way;
    }

    /// <summary>
    /// The shortest way that passes the rocks with the first ship: each rock that lies between the two gets a wall on its far side, and the way is looked for again. Null when there is none, or it is longer
    /// than <paramref name="most"/>.
    /// </summary>
    public Route? With(long x, long y, long gx, long gy, Route shortest, long most, IReadOnlyList<Circle> rooms, SpaceScene scene, int ringPercent, bool haste, ref long lines)
    {
        var walls = new List<(long X1, long Y1, long X2, long Y2)>();
        var at = new HashSet<(long X, long Y)>();
        for (int n = 0; n < Tries; n++)
        {
            var way = Whole(x, y, shortest);
            bool apart = Apart(way, _flown.Count);
            foreach (var rock in scene.Rocks)
                if (rock.Circles[0] is var c && (apart || Great(rock)) && Winds(way, c))
                {
                    if (at.Contains((c.X, c.Y))) continue;
                    foreach (var o in rock.Circles) at.Add((o.X, o.Y));
                    var (nx, ny) = Nearest(c.X, c.Y);
                    long dx = c.X - nx, dy = c.Y - ny, d = Math.Max(1, SpaceMath.Length(dx, dy));
                    walls.Add((c.X, c.Y, c.X + dx * 4 * (scene.RadiusMm / 1000) / d * 1000, c.Y + dy * 4 * (scene.RadiusMm / 1000) / d * 1000));
                }
            if (Routes.Beside(x, y, gx, gy, rooms, scene.RadiusMm - 1000, ringPercent, walls.ToArray(), at, ref lines, haste) is not { } r || Routes.Length(x, y, r) > most) return null;
            if (Along(x, y, r, scene)) return r;
            shortest = r;
        }
        return null;
    }

    /// <summary>The place on the way of the first ship that is nearest to this one.</summary>
    private (long X, long Y) Nearest(long x, long y)
    {
        var best = _first[0];
        long least = SpaceMath.Length(x - best.X, y - best.Y);
        for (int i = 1; i < _first.Count; i++)
        {
            var (a, b) = (_first[i - 1], _first[i]);
            long dx = b.X - a.X, dy = b.Y - a.Y, len = SpaceMath.Length(dx, dy);
            if (len == 0) continue;
            long along = Math.Clamp((dx * (x - a.X) + dy * (y - a.Y)) / len, 0, len);
            var p = (X: a.X + dx * along / len, Y: a.Y + dy * along / len);
            if (SpaceMath.Length(x - p.X, y - p.Y) is var d && d < least) (least, best) = (d, p);
        }
        return best;
    }

    /// <summary>The same for a plan, flown on from this tick.</summary>
    public bool Along(Plan p, int tick, SpaceScene scene)
    {
        var way = new List<(long X, long Y)>(_flown);
        Add(way, p, tick);
        return way.Count <= _flown.Count || Along(way, _flown.Count, scene);
    }

    /// <summary>What is left of a plan, a place every three seconds.</summary>
    public static void Add(List<(long X, long Y)> way, Plan p, int tick)
    {
        for (int k = Math.Max(0, tick - p.Start); k < p.Frames.Length; k += 30) way.Add((p.Frames[k].M.Xmm, p.Frames[k].M.Ymm));
        if (p.Frames.Length > 0) way.Add((p.Frames[^1].M.Xmm, p.Frames[^1].M.Ymm));
    }

    private bool Along(List<(long X, long Y)> way, int from, SpaceScene scene)
    {
        bool? apart = null;
        foreach (var rock in scene.Rocks) if (Winds(way, rock.Circles[0]) && (Great(rock) || (apart ??= Apart(way, from)))) return false;
        return true;
    }

    /// <summary>The two ways are somewhere much further apart than at their ends.</summary>
    private bool Apart(List<(long X, long Y)> way, int from)
    {
        long most = SpareMm + Math.Max(Off(way[from], _first), Off(way[^1], _first));
        for (int i = from + 1; i < way.Count; i++)
        {
            var (a, b) = (way[i - 1], way[i]);
            long d = SpaceMath.Length(b.X - a.X, b.Y - a.Y);
            for (long at = 0; at < d; at += StepMm) if (Off((a.X + (b.X - a.X) * at / d, a.Y + (b.Y - a.Y) * at / d), _first) > most) return true;
        }
        return false;
    }

    internal static bool Great(SpaceShape rock)
    {
        long x = (rock.Circles.Min(c => c.X - c.R) + rock.Circles.Max(c => c.X + c.R)) / 2, y = (rock.Circles.Min(c => c.Y - c.R) + rock.Circles.Max(c => c.Y + c.R)) / 2;
        return rock.Circles.Any(c => SpaceMath.Length(c.X - x, c.Y - y) + c.R >= GreatMm);
    }

    /// <summary>A great rock lies between the straight ways from here to these two places: whoever takes the one instead of the other may pass it on the other side.</summary>
    internal static bool Parts((long X, long Y) from, (long X, long Y) a, (long X, long Y) b, SpaceScene scene) => scene.Rocks.Any(r => Great(r) && r.Circles[0] is var c && new OneSide(new() { from, a }, new()).Winds(new() { from, b }, c));

    /// <summary>How far a place lies from a way.</summary>
    private static long Off((long X, long Y) p, List<(long X, long Y)> way)
    {
        long least = SpaceMath.Length(p.X - way[0].X, p.Y - way[0].Y);
        for (int i = 1; i < way.Count; i++) least = Math.Min(least, Routes.Near(way[i - 1].X, way[i - 1].Y, way[i].X, way[i].Y, p.X, p.Y));
        return least;
    }

    /// <summary>The ring of the one way there and the other one back goes round this rock.</summary>
    private bool Winds(List<(long X, long Y)> way, in Circle c)
    {
        int winds = 0, n = way.Count + _first.Count;
        (long X, long Y) At(int i) => i < way.Count ? way[i] : _first[n - 1 - i];
        var (ax, ay) = At(n - 1);
        for (int i = 0; i < n; i++)
        {
            var (bx, by) = At(i);
            if (ay <= c.Y != by <= c.Y)
            {
                long side = (bx - ax) * (c.Y - ay) - (by - ay) * (c.X - ax);
                if (by > ay ? side > 0 : side < 0) winds += by > ay ? 1 : -1;
            }
            (ax, ay) = (bx, by);
        }
        return winds != 0;
    }
}

public sealed partial class SpaceBattle
{
    private const long OneGoalMm = 4_000_000; // moves to places no further apart than this, told in the same tick, are one order. rule: m7-space-battle §7.11
    private const int TrackTicks = 50;        // so often a ship notes where it has flown since that order

    /// <summary>One of several ships that got the same order in the same tick: where it set out, and where the order sent it.</summary>
    internal readonly record struct Mate(SpaceShip Ship, SpaceOrder Order, (long X, long Y) From, (long X, long Y) To, bool Straight);

    /// <summary>
    /// Of the big ships that got the same order in the same tick, a move to places near each other or an attack on one enemy, the first: it chooses the side of the rocks for all. One whose straight way is
    /// free has no choice, so it comes first; then whose turn it is first, then the longest. Null when this ship is the first itself, or alone. rule: m7-space-battle §7.11
    /// </summary>
    private Mate? FirstOf(SpaceShip s)
    {
        if (s.Errand is not { } mine) return null;
        Mate? first = null;
        foreach (var m in s.OnlyShown ? _asked.Where(o => o.Ship != s.Id).Select(ErrandOf) : _ships.Where(x => x.Id != s.Id && !x.Gone && !x.EnginesOut && x.ToldAt == s.ToldAt).Select(x => x.Errand))
            if (m is { } x && x.Ship.Side == s.Side && OneOrder(mine.Order, x.Order) && Before(x, first ?? mine)) first = x;
        return first;
    }

    /// <summary>In a preview: a ship that gets its order together with this one, whether its way is laid out already or not.</summary>
    private Mate? ErrandOf(SpaceOrder o) => o.Ship < 0 || o.Ship >= _ships.Length || _ships[o.Ship].Gone || _ships[o.Ship].EnginesOut ? null : (_instead[o.Ship] ?? _shownLast.GetValueOrDefault(o.Ship)) is { } p ? p.Errand : ErrandOf(_ships[o.Ship], o);

    private Mate? ErrandOf(SpaceShip s, SpaceOrder o)
    {
        if (Data.Params.OneSideOfRocks == 0 || Data.Params.OneSideOfRocks == 2 && s.Side != Scene.Person || s.Class.Small || o is not ({ Kind: SpaceOrderKind.Attack } or { Kind: SpaceOrderKind.Move, Points.Length: 1, Leader: < 0 }) || Scene.Rocks.IsEmpty) return null;
        var to = o.Kind == SpaceOrderKind.Move ? o.Points[0] : o.Hunts || !Seen(s.Side, _ships[o.Target]) ? (_marks[s.Side][o.Target].M.Xmm, _marks[s.Side][o.Target].M.Ymm) : (_ships[o.Target].M.Xmm, _ships[o.Target].M.Ymm);
        return new Mate(s, o, (s.M.Xmm, s.M.Ymm), to, !Scene.InTheWay(s.Class).Any(r => Routes.Near(s.M.Xmm, s.M.Ymm, to.Item1, to.Item2, r.X, r.Y) < r.R + s.Class.RockRoomMm));
    }

    private static bool OneOrder(SpaceOrder a, SpaceOrder b) => a.Kind == b.Kind && a.Target == b.Target && a.Manner == b.Manner
        && (a.Kind == SpaceOrderKind.Attack || SpaceMath.Length(a.Points[0].X - b.Points[0].X, a.Points[0].Y - b.Points[0].Y) <= OneGoalMm);
    private static bool Before(Mate a, Mate b) => a.Straight != b.Straight ? a.Straight : a.Order.Turn != b.Order.Turn ? a.Order.Turn < b.Order.Turn
        : a.Ship.Class.LengthMm != b.Ship.Class.LengthMm ? a.Ship.Class.LengthMm > b.Ship.Class.LengthMm : a.Ship.Id < b.Ship.Id;

    /// <summary>The way of the first of them, for one that lays out its own; null when there is none, or the first has no way yet. rule: m7-space-battle §7.11</summary>
    private OneSide? SideFor(SpaceShip s)
    {
        if (FirstOf(s) is not { } f) return null;
        var way = new List<(long X, long Y)>();
        if (f.Ship.Track is { } flown && (HasWay(f.Ship) || flown.Count > 1))
        {
            way.AddRange(flown); way.Add((f.Ship.M.Xmm, f.Ship.M.Ymm));
            if (HasWay(f.Ship)) OneSide.Add(way, f.Ship.Plan!, _done);
        }
        else if (f.Straight) { way.Add(f.From); way.Add(f.To); }
        else return null;
        return new OneSide(way, s.Track ?? new());
    }

    /// <summary>In a preview the first of them has another way than when this one was laid out, and this one passes a rock on the other side of it. rule: m7-space-battle §7.11</summary>
    private bool Strays(SpacePreview p) => FirstOf(p.Ship) is { } f && (f.Ship.Plan?.Mark ?? 0) != p.First && SideFor(p.Ship) is { } side && !side.Along(p.Ship.Plan!, _done, Scene);

    /// <summary>Every five seconds a ship that is under way with such an order notes where it is.</summary>
    private void NoteTheWay(SpaceShip s)
    {
        if (s.Track is { } t && !s.Gone && (Tick - s.ToldAt) % TrackTicks == 0) t.Add((s.M.Xmm, s.M.Ymm));
    }
}
