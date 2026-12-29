namespace Praedra.Core.SpaceBattle;

/// <summary>Whoever leads a side: gets what that side knows and gives the orders a player could give. Once a tick, after the step.</summary>
public interface ISpaceCommander
{
    IReadOnlyList<SpaceOrder> Think(SpaceView view);
}

/// <summary>
/// The script for the enemy of the first scene. Its big ships attack; its small ones stay near a big one, out of the enemy's bow, and join in when a shield
/// is down. It knows only what its side sees. rule: m7-space-battle §18
/// </summary>
public sealed class SimpleEnemy : ISpaceCommander
{
    private const int ThinkTicks = 10;            // no order more often than once a second. rule: m7-space-battle §18
    private const int QuietTicks = 200;           // nothing seen for this long: to the last mark, then to the middle
    private const long ArrivedMm = 1_500_000;     // a place it searches is done with from here on: it flies on without a stop
    private const int SweepPercent = 70;          // of the way out to where it started
    private const long ShortOfEdgeMm = 800_000;   // so far short of the edge is the place by which it leaves
    private const int LeaveStep = 15, LeaveWithin = 90; // degrees: the ways out it looks at, and how far off straight away from the nearest enemy they may be

    private readonly int _side;
    private int _seen = -1, _leg;                 // the last tick with an enemy in sight, the leg of the search
    private readonly Dictionary<int, (int Tick, int Id)> _mark = new(); // by ship: the mark it went to
    private (long X, long Y)? _start;
    private bool _leaves;                         // its side is helpless and has been sent off
    private readonly Dictionary<int, HashSet<int>> _known = new(); // by big ship: the enemies it has chosen between
    private readonly Dictionary<int, int> _target = new(); // by big ship: the enemy it was sent at

    private readonly WingHead _wings;

    public SimpleEnemy(int side = 1) { _side = side; _wings = new WingHead(side); }

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = new List<SpaceOrder>();
        if (v.Helpless == _side) { if (!_leaves) Leave(v, orders); _leaves = true; return orders; }
        if (GetsNowhere(v)) { if (!_gaveUp) Leave(v, orders, true); _gaveUp = true; }
        _leaves = false;
        if (v.Tick % ThinkTicks != 0) return orders;
        var own = v.Ships.Where(s => s.Side == _side && Armed(s) && !s.Docked && (!_gaveUp || s.CannotLeave != null)).ToList(); // that one lies in its dock; and once the others go home, whoever cannot fights on. rule: m7-space-battle §31.8, §18.8
        var enemies = v.Ships.Where(s => s.Side != _side).ToList();
        if (enemies.Count > 0) _seen = v.Tick;
        var big = own.Where(s => Heavy(s.Class)).ToList();
        foreach (var s in big) Lead(v, s, enemies, orders);
        var small = own.Where(s => !Heavy(s.Class)).ToList();
        if (_side == 0 || v.Tick >= v.Scene.SmallWaitTicks) // rule: m7-space-battle §18.7
            for (int i = 0; i < small.Count; i++) Follow(v, small[i], i, small.Count, big, enemies, orders);
        if (!_gaveUp) _wings.Think(v, orders);
        return orders;
    }

    /// <summary>
    /// Nothing it has left can hurt an enemy: every ship that can still fly leaves, at once and all together, so that everybody sees what they are doing. rule: m7-space-battle §15.3, §18.6, §19.5
    /// </summary>
    private void Leave(SpaceView v, List<SpaceOrder> orders, bool canOnly = false)
    {
        foreach (var s in v.Ships.Where(s => s.Side == _side && !Drifts(s) && !s.Docked && (!canOnly || s.CannotLeave == null))) orders.Add(Away(v, s));
    }

    /// <summary>
    /// It came to burn ships in their dock and has lost more than it may: now it wins only when nobody of the guard is left. When there is just time enough to get home it asks whether that comes before the end at the pace since
    /// four minutes before; if not, it goes. A Snare alone, one shell every 20 s, fired at a Tender in its dock until the time was over. rule: m7-space-battle §18.8, §31.8
    /// </summary>
    private bool GetsNowhere(SpaceView v)
    {
        if (_gaveUp) return true;
        if (v.Scene.Task is not { Kind: SpaceTaskKind.Raid } task || task.Side == _side) return false;
        foreach (var s in v.Ships) if (s.Side != _side) _left[s.Id] = (long)s.Hull + s.Shield;
        int end = v.Data.Params.TickCap;
        if (v.Tick < end - HomeTicks - PaceTicks) return false;
        long foes = v.Ships.Where(s => s.Side != _side).Select(s => (s.Id, s.Class)).Union(v.Marks.Select(m => (m.Id, m.Class))).Sum(e => _left.GetValueOrDefault(e.Id, (long)e.Class.HullMilli + e.Class.ShieldMilli));
        if (_paceAt < 0) (_paceAt, _foes) = (v.Tick, foes);
        return v.Tick >= end - HomeTicks && RaidLost(v, task) && foes * (v.Tick - _paceAt) > (_foes - foes) * (end - v.Tick);
    }
    private const int HomeTicks = 3000, PaceTicks = 2400; // the way home took 3:14 (Night Shift, start 406), whoever sets out later is still on it when the time is over; and a shield alone takes two minutes. DEFAULT
    private readonly Dictionary<int, long> _left = new(); // hull and shield of each enemy it has seen, as it saw them last
    private int _paceAt = -1;                     // from when on the pace counts
    private long _foes;                           // and what the enemies had left then
    private bool _gaveUp;

    /// <summary>Less of what came is alive than the task asks for. rule: m7-space-battle §31.8</summary>
    private bool RaidLost(SpaceView v, SpaceTask task) =>
        v.Ships.Where(s => s.Side == _side).Sum(s => (long)s.Class.Cost) * 100 < v.Scene.Ships.Select(s => v.Data[s.Class]).Where(c => c.Side == _side).Sum(c => (long)c.Cost) * task.Home;

    /// <summary>The order to leave by the edge of the field that the ship reaches first, its turn counted, and that does not lie past its nearest enemy. rule: m7-space-battle §18.6, §19.5</summary>
    internal static SpaceOrder Away(SpaceView v, ShipView s) => Ways(v, s).MinBy(w => w.Far).Order;

    /// <summary>All its ways to the edge that do not lie past its nearest enemy: the order for each, where it comes to the edge, and how far it is, its turn counted. rule: m7-space-battle §18.6, §19.5</summary>
    internal static IReadOnlyList<(SpaceOrder Order, (long X, long Y) End, long Far)> Ways(SpaceView v, ShipView s)
    {
        var from = v.Ships.Where(e => e.Side != s.Side).Select(e => (e.Id, e.Motion.Xmm, e.Motion.Ymm)).Concat(v.Marks.Select(m => (m.Id, m.Motion.Xmm, m.Motion.Ymm)))
            .OrderBy(e => SpaceMath.Length(s.Motion.Xmm - e.Xmm, s.Motion.Ymm - e.Ymm)).ThenBy(e => e.Id).Select(e => ((long, long)?)(e.Xmm, e.Ymm)).FirstOrDefault();
        // away from the nearest enemy; from nobody: outward
        int away = from is var (x, y) ? SpaceMath.Direction(s.Motion.Xmm - x, s.Motion.Ymm - y) : SpaceMath.Direction(s.Motion.Xmm, s.Motion.Ymm);
        return Enumerable.Range(-LeaveWithin / LeaveStep, 2 * LeaveWithin / LeaveStep + 1).Select(n =>
        {
            int h = SpaceMath.Wrap((long)away + n * LeaveStep * SpaceMath.Degree); long far = ToEdge(v.Scene.RadiusMm, s, h);
            (long X, long Y) At(long d) => (s.Motion.Xmm + SpaceMath.Scale(d, SpaceMath.Sin(h)), s.Motion.Ymm + SpaceMath.Scale(d, SpaceMath.Cos(h)));
            // by a place short of the edge on that side, so that it does not leave past the enemy; one that may not leave goes there all the same
            var order = s.CannotLeave != null ? SpaceOrder.Move(s.Id, At(far)) : far > ShortOfEdgeMm ? SpaceOrder.Retreat(s.Id, At(far - ShortOfEdgeMm)) : SpaceOrder.Retreat(s.Id);
            return (order, At(far), far + s.Class.TopSpeed * s.Class.QuarterTicks / 1000 * (Math.Abs(SpaceMath.Delta(s.Motion.H, h)) / SpaceMath.Degree) / 90);
        }).ToArray();
    }

    /// <summary>So far it is in this direction to the edge of the field.</summary>
    private static long ToEdge(long radius, ShipView s, int way)
    {
        long x = s.Motion.Xmm, y = s.Motion.Ymm, along = SpaceMath.Scale(x, SpaceMath.Sin(way)) + SpaceMath.Scale(y, SpaceMath.Cos(way));
        return Math.Max(0, SpaceMath.Root(Math.Max(0, along * along + radius * radius - x * x - y * y)) - along);
    }

    /// <summary>A ship without a gun gets no orders; one without engines may still have a target. rule: m7-space-battle §18.5</summary>
    private static bool Armed(ShipView s) => s.Guns.Any(g => g.ShellsLeft > 0);
    internal static bool Drifts(ShipView s) => (s.State & 4) != 0;
    /// <summary>It has guns that hurt a shield.</summary>
    private static bool Heavy(SpaceClass c) => c.Batteries.Any(b => b.Gun != GunKind.Ciws);

    /// <summary>
    /// A big ship attacks the seen enemy with the best score. It chooses again when that one is gone, and when an enemy comes into sight that it has not chosen
    /// between yet. rule: m7-space-battle §18.2, §18.4
    /// </summary>
    private void Lead(SpaceView v, ShipView s, List<ShipView> enemies, List<SpaceOrder> orders)
    {
        if (!_known.TryGetValue(s.Id, out var known)) _known[s.Id] = known = new HashSet<int>();
        bool attacks = s.Order?.Kind == SpaceOrderKind.Attack;
        if (attacks && _target.GetValueOrDefault(s.Id, -1) == s.Order!.Target && enemies.All(e => known.Contains(e.Id))) return; // a lost target is looked for by the attack itself
        if (enemies.Count > 0)
        {
            known.UnionWith(enemies.Select(e => e.Id));
            var own = v.Ships.Where(x => x.Side == _side).Select(x => x.Fighting).ToList();
            var arc = s.Class.SideOn ? GunArc.Port : GunArc.Bow;
            var t = enemies.OrderByDescending(e => SpaceDamage.Score(v.Data, SpaceDamage.Threat(v.Data, e.Fighting, own), SpaceDamage.PerSecond(v.Data, s.Fighting, arc, e.Fighting), e.Fighting)).ThenBy(e => e.Id).First();
            _target[s.Id] = t.Id;
            if (!attacks || s.Order!.Target != t.Id) orders.Add(SpaceOrder.Attack(s.Id, t.Id));
        }
        else if (!attacks && !Drifts(s)) Search(v, s, orders);
    }

    /// <summary>
    /// To the last place an enemy was seen, which at the start is where it came out of the Deep; then to the middle, to the side of the field across from its own start, and round the field. rule: m7-space-battle §18.1, §18.4
    /// </summary>
    private void Search(SpaceView v, ShipView s, List<SpaceOrder> orders)
    {
        if (_start is not { } start) _start = start = (s.Motion.Xmm, s.Motion.Ymm);
        if (_seen >= 0 && v.Tick - _seen < QuietTicks) return;
        if (v.Marks.Length > 0)
        {
            var m = v.Marks.OrderByDescending(m => m.Tick).ThenBy(m => m.Id).First();
            var place = (m.Motion.Xmm, m.Motion.Ymm);
            bool went = _mark.TryGetValue(s.Id, out var last) && last == (m.Tick, m.Id);
            if (went && s.Order?.Kind == SpaceOrderKind.Move) return;
            // it lies there and still cannot look into the place: then it searches as if there were no mark
            if (!went || !Near(s, place)) { _mark[s.Id] = (m.Tick, m.Id); Go(place.Xmm, place.Ymm); return; }
        }
        if (s.Order?.Kind == SpaceOrderKind.Move && !Near(s, s.Order.Points[^1])) return;
        // the middle, across, then to the left and to the right of that line, and again
        var (x, y) = (_leg++ % 4) switch { 0 => (0L, 0L), 1 => (-start.X, -start.Y), 2 => (-start.Y, start.X), _ => (start.Y, -start.X) };
        Go(x * SweepPercent / 100, y * SweepPercent / 100);

        void Go(long x, long y) => orders.Add(SpaceOrder.Move(s.Id, (x, y)));
    }

    private static bool Near(ShipView s, (long X, long Y) p) => SpaceMath.Length(s.Motion.Xmm - p.X, s.Motion.Ymm - p.Y) < ArrivedMm;

    /// <summary>A small ship: joins in on an enemy without a shield, a thin one first, then the engines of an armoured one; else it stays by a big one; alone it attacks what it can. rule: m7-space-battle §18.3</summary>
    private void Follow(SpaceView v, ShipView s, int nth, int of, List<ShipView> big, List<ShipView> enemies, List<SpaceOrder> orders)
    {
        int now = s.Order is { Kind: SpaceOrderKind.Attack } a ? a.Target : -1;
        int prey = SmallShips.Goes(s.Motion, now, big.Count == 0, enemies.Select(e => new Foe(e.Id, e.Class, e.Motion, e.Shield, Drifts(e))).ToList());
        if (prey >= 0) { if (prey != now) orders.Add(SpaceOrder.Attack(s.Id, prey)); return; }
        if (Drifts(s)) return;
        if (big.Count == 0)
        {
            if (s.Order?.Kind == SpaceOrderKind.Attack) return;
            var any = enemies.OrderBy(e => Far(s, e)).ThenBy(e => e.Id).FirstOrDefault();
            if (any != null) orders.Add(SpaceOrder.Attack(s.Id, any.Id)); else if (!Drifts(s)) Search(v, s, orders);
            return;
        }
        var lead = big[nth % big.Count];
        int round = nth / big.Count, all = (of - nth % big.Count + big.Count - 1) / big.Count; // the how manieth of how many beside this big one
        var places = SmallShips.Places[Math.Min(all, SmallShips.Places.Length) - 1];
        int place = places[round % places.Length] * SpaceMath.Degree;
        if (s.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == lead.Id && o.Bearing == place) return;
        orders.Add(SpaceOrder.Escort(s.Id, lead.Id, place));
    }

    private static long Far(ShipView a, ShipView b) => SpaceMath.Length(a.Motion.Xmm - b.Motion.Xmm, a.Motion.Ymm - b.Motion.Ymm);
}
