namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Leads a hunted side. The hunters are right behind it when the battle begins, and its drives are hot. Who can get away runs at once; who cannot turns round and fights: all of them when none
/// is faster or when they are the stronger ones, else the slowest alone, to hold the door for the others. Who fights does so as its own head tells it, and leaves when the drives are cold, unless
/// those who are left are the stronger ones by then. rule: m7-pursuit §C4
/// </summary>
public sealed class HuntedEnemy(int side, ISpaceCommander fights) : ISpaceCommander
{
    private const int ThinkTicks = 10;     // rule: m7-space-battle §18
    private const int SlowPercent = 90;    // of the fastest hunter's speed: who is slower than this does not get away. DEFAULT. rule: m7-pursuit §C4
    private const int StrongPercent = 100; // of what the hunters are worth: from here on nobody runs. DEFAULT. rule: m7-pursuit §C4
    private readonly SortedSet<int> _runs = new();
    private bool _chosen;
    /// <summary>The ships that turned round at the start instead of running, by id; null as long as it has not made up its mind. The player is told: he sees them turn. rule: m7-pursuit §C4</summary>
    public IReadOnlyList<int>? Stands { get; private set; }

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = new List<SpaceOrder>();
        if (v.Helpless != side && v.Tick % ThinkTicks == 0)
        {
            var own = v.Ships.Where(s => s.Side == side && s.CannotLeave == null && !_runs.Contains(s.Id)).ToList();
            if (!_chosen && v.Ships.Any(s => s.Side != side)) { _chosen = true; Part(Runners(v, own).ToList()); Stands = own.Where(s => !_runs.Contains(s.Id)).Select(s => s.Id).ToArray(); }
            var stand = own.Where(s => !_runs.Contains(s.Id)).ToList();
            if (v.Tick >= v.Scene.HotUntil(side, v.Data.Params) && !Stronger(stand, v)) Part(stand);
        }
        orders.AddRange(fights.Think(v).Where(o => !_runs.Contains(o.Ship)));
        return orders;

        void Part(IReadOnlyList<ShipView> who) { foreach (var o in Parties(v, who)) { _runs.Add(o.Ship); orders.Add(o); } }
    }

    /// <summary>
    /// The orders to leave, in two parties when the field has two places at its edge that lie far enough apart: the two dearest ships take the pair of ways that is shortest together, and every
    /// other one goes with the party whose place is nearer to it. rule: m7-pursuit §C4b
    /// </summary>
    private static IEnumerable<SpaceOrder> Parties(SpaceView v, IReadOnlyList<ShipView> who)
    {
        long apart = v.Data.Params.DoorsApartM * 1000L;
        var all = who.OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).ToList();
        var pairs = apart == 0 || all.Count < 2 ? [] : (from a in SimpleEnemy.Ways(v, all[0]) from b in SimpleEnemy.Ways(v, all[1]) where Between(a.End, b.End) >= apart select (A: a, B: b)).ToList();
        if (pairs.Count == 0) return all.Select(s => SimpleEnemy.Away(v, s));
        var (one, two) = pairs.MinBy(p => p.A.Far + p.B.Far);
        return all.Skip(2).Select(s =>
        {
            var here = (s.Motion.Xmm, s.Motion.Ymm); var to = Between(here, one.End) <= Between(here, two.End) ? one.End : two.End;
            return SimpleEnemy.Ways(v, s).MinBy(w => Between(w.End, to)).Order;
        }).Prepend(two.Order).Prepend(one.Order);

        static long Between((long X, long Y) a, (long X, long Y) b) => SpaceMath.Length(a.X - b.X, a.Y - b.Y);
    }

    /// <summary>Those who run at once, by id.</summary>
    private static IEnumerable<ShipView> Runners(SpaceView v, List<ShipView> own)
    {
        if (own.Count == 0 || Stronger(own, v)) return Array.Empty<ShipView>();
        long fast = v.Ships.Where(s => s.Side != own[0].Side).Max(Speed);
        var slow = own.Where(s => Speed(s) * 100 < fast * SlowPercent).OrderBy(Speed).ThenBy(s => s.Id).ToList();
        if (slow.Count == own.Count) return Array.Empty<ShipView>();
        int door = slow.Find(s => s.Class.LongReachMm > 0)?.Id ?? -1;
        return own.Where(s => s.Id != door);
    }

    private static long Speed(ShipView s) => Flight.TopSpeed(s.Class, s.Systems[(int)SpaceSystem.Engines]);
    /// <summary>Stronger than the hunters in sight. With nobody in sight there is nobody to fight: whoever can go, goes.</summary>
    private static bool Stronger(List<ShipView> own, SpaceView v) => own.Count > 0 && Worth(v.Ships.Where(s => s.Side != own[0].Side)) is > 0 and var theirs && Worth(own) * 100 >= theirs * StrongPercent;
    /// <summary>What these ships are worth, as hurt as they are, in hundredths.</summary>
    private static long Worth(IEnumerable<ShipView> ships) => ships.Sum(s => s.Class.Worth * 100L * s.Hull / Math.Max(1, s.Class.HullMilli));
}
