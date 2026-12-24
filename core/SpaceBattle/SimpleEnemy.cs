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
    private const long JoinMm = 4_000_000;        // a small ship joins in when an enemy without a shield is this near
    private const long ArrivedMm = 1_500_000;     // a place it searches is done with from here on: it flies on without a stop
    private const int SweepPercent = 70;          // of the way out to where it started
    private const int StayPercent = 50;           // it goes on with its attack until the enemy's shield is back to this share
    // the places of the small ships round the big one, degrees from the direction to its nearest enemy: behind it, where that enemy's bow does not reach, and
    // for several on different sides. 60 degrees is the least that keeps two of them apart. rule: m7-space-battle §18.3
    private static readonly int[][] Places = { new[] { 180 }, new[] { 140, -140 }, new[] { 120, -120, 180 }, new[] { 150, -150, 90, -90 }, new[] { 120, -120, 180, 60, -60 } };

    private readonly int _side;
    private int _seen = -1, _leg;                 // the last tick with an enemy in sight, the leg of the search
    private readonly Dictionary<int, (int Tick, int Id)> _mark = new(); // by ship: the mark it went to
    private (long X, long Y)? _start;
    private readonly Dictionary<int, HashSet<int>> _known = new(); // by big ship: the enemies it has chosen between
    private readonly Dictionary<int, int> _target = new(); // by big ship: the enemy it was sent at

    public SimpleEnemy(int side = 1) => _side = side;

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = new List<SpaceOrder>();
        if (v.Tick % ThinkTicks != 0) return orders;
        var own = v.Ships.Where(s => s.Side == _side && Armed(s)).ToList();
        var enemies = v.Ships.Where(s => s.Side != _side).ToList();
        if (enemies.Count > 0) _seen = v.Tick;
        var big = own.Where(s => Heavy(s.Class)).ToList();
        foreach (var s in big) Lead(v, s, enemies, orders);
        var small = own.Where(s => !Heavy(s.Class)).ToList();
        for (int i = 0; i < small.Count; i++) Follow(v, small[i], i, small.Count, big, enemies, orders);
        return orders;
    }

    /// <summary>A ship without a gun gets no orders; one without engines may still have a target. rule: m7-space-battle §18.5</summary>
    private static bool Armed(ShipView s) => s.Guns.Any(g => g.ShellsLeft > 0);
    private static bool Drifts(ShipView s) => (s.State & 4) != 0;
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
        var now = s.Order?.Kind == SpaceOrderKind.Attack ? enemies.FirstOrDefault(e => e.Id == s.Order.Target) : null;
        var prey = enemies.Where(e => e.Shield == 0 && Far(s, e) < JoinMm).OrderBy(Worth).ThenBy(e => Far(s, e)).ThenBy(e => e.Id).FirstOrDefault();
        if (now != null && (now.Shield * 100 < now.Class.ShieldMilli * StayPercent || big.Count == 0) && (prey == null || Worth(prey) >= Worth(now))) return;
        if (prey != null) { orders.Add(SpaceOrder.Attack(s.Id, prey.Id)); return; }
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
        var places = Places[Math.Min(all, Places.Length) - 1];
        int place = places[round % places.Length] * SpaceMath.Degree;
        if (s.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == lead.Id && o.Bearing == place) return;
        orders.Add(SpaceOrder.Escort(s.Id, lead.Id, place));
    }

    /// <summary>What CIWS can do to a ship whose shield is down, best first: shoot a thin hull to pieces, shoot out the engines, only keep the shield down. rule: m7-space-battle §12.10, §18.3</summary>
    private static int Worth(ShipView e) => !e.Class.Armoured ? 0 : !Drifts(e) ? 1 : 2;

    private static long Far(ShipView a, ShipView b) => SpaceMath.Length(a.Motion.Xmm - b.Motion.Xmm, a.Motion.Ymm - b.Motion.Ymm);
}
