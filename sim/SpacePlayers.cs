using Praedra.Core.SpaceBattle;

// Players of the Hand for measuring battles. Each gets only what the Hand sees and gives orders a person could give; none of this is in the game.
// rule: 27-work-order-rules-first-scene §Step 3 (the three Hand players)

/// <summary>Every ship attacks the enemy nearest to it and stays on it; with nobody in sight they go and look.</summary>
internal sealed class NearestPlayer : ISpaceCommander
{
    private const int ThinkTicks = 10;
    private int _leg;

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = new List<SpaceOrder>();
        if (v.Tick % ThinkTicks != 0) return orders;
        foreach (var s in v.Ships.Where(s => s.Side == 0 && s.Guns.Any(g => g.ShellsLeft > 0)))
        {
            bool attacks = s.Order?.Kind == SpaceOrderKind.Attack;
            if (attacks && v.Ship(s.Order!.Target) != null) continue;
            if (Nearest(v, s) is { } t) orders.Add(SpaceOrder.Attack(s.Id, t.Id));
            else if (!attacks && s.Order?.Kind != SpaceOrderKind.Move && (s.State & 4) == 0) orders.Add(SpaceOrder.Move(s.Id, Look(v, ref _leg)));
        }
        return orders;
    }

    internal static ShipView? Nearest(SpaceView v, ShipView s) => v.Ships.Where(e => e.Side != 0).OrderBy(e => Far(s, e.Motion)).ThenBy(e => e.Id).FirstOrDefault();
    internal static long Far(ShipView s, in Motion to) => SpaceMath.Length(to.Xmm - s.Motion.Xmm, to.Ymm - s.Motion.Ymm);

    /// <summary>Where an enemy was last seen, else the middle and then four places round it.</summary>
    internal static (long X, long Y) Look(SpaceView v, ref int leg)
    {
        if (v.Marks.Length > 0) { var m = v.Marks.OrderByDescending(m => m.Tick).ThenBy(m => m.Id).First().Motion; return (m.Xmm, m.Ymm); }
        long far = v.Scene.RadiusMm * 6 / 10;
        return (leg++ % 5) switch { 0 => (0, 0), 1 => (0, far), 2 => (far, 0), 3 => (-far, -far / 2), _ => (0, -far) };
    }
}

/// <summary>Every ship gets one order, to attack the nearest enemy it sees first, and nothing after it. rule: 63-attack-orders §4</summary>
internal sealed class OncePlayer : ISpaceCommander
{
    private readonly HashSet<int> _told = new();

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = new List<SpaceOrder>();
        foreach (var s in v.Ships.Where(s => s.Side == 0)) if (NearestPlayer.Nearest(v, s) is { } t && _told.Add(s.Id)) orders.Add(SpaceOrder.Attack(s.Id, t.Id));
        return orders;
    }
}

/// <summary>
/// Goes for the big one: every ship that can break a shield attacks the longest enemy ship its side knows of, as soon as that one is in sight, and stays on it; a shorter one that
/// is in sight before it is left alone. The other ships go on with what they do: an escort escorts. Late: it gives the order this many ticks after it could have, as a person does.
/// rule: 65-first-fight-without-fighters §B2
/// </summary>
internal sealed class BigPlayer(int late = 0) : ISpaceCommander
{
    private const int ThinkTicks = 10, LookTicks = 600; // it goes and looks for them after a minute only: until then they come by themselves
    private readonly SortedDictionary<int, int> _seen = new(); // by enemy ship: the tick in which it came into sight first
    private int _leg;

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = new List<SpaceOrder>();
        foreach (var e in v.Ships.Where(e => e.Side != 0)) _seen.TryAdd(e.Id, v.Tick);
        if (v.Tick % ThinkTicks != 0) return orders;
        int longest = v.Ships.Where(e => e.Side != 0).Select(e => e.Class.LengthMm).Concat(v.Marks.Select(m => m.Class.LengthMm)).DefaultIfEmpty(0).Max();
        foreach (var s in v.Ships.Where(s => s.Side == 0 && s.Guns.Any(g => g.ShellsLeft > 0) && s.Class.Batteries.Any(b => b.Gun != GunKind.Ciws)))
        {
            bool Big(int ship) => v.Data[v.Scene.Ships[ship].Class].LengthMm == longest;
            if (s.Order is { Kind: SpaceOrderKind.Attack } now && Big(now.Target)) continue;
            var t = v.Ships.Where(e => e.Side != 0 && Big(e.Id)).OrderBy(e => NearestPlayer.Far(s, e.Motion)).ThenBy(e => e.Id).FirstOrDefault();
            if (t != null) { if (v.Tick >= _seen[t.Id] + late) orders.Add(SpaceOrder.Attack(s.Id, t.Id)); }
            else if (s.Order == null && (s.State & 4) == 0 && v.Tick >= LookTicks) orders.Add(SpaceOrder.Move(s.Id, NearestPlayer.Look(v, ref _leg)));
        }
        return orders;
    }
}

/// <summary>
/// As the one that goes for the big one, and every small ship attacks the enemy nearest to it of those that are behind a friend that can break a shield; back to that friend when there is
/// none. rule: 67-the-raid §C5
/// </summary>
internal sealed class HuntPlayer : ISpaceCommander
{
    private const int ThinkTicks = 10, BehindDegrees = 45;
    private const long BehindMm = 2_500_000;
    private readonly BigPlayer _big = new();

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        var orders = _big.Think(v).ToList();
        if (v.Tick % ThinkTicks != 0 || v.Ships.FirstOrDefault(s => s.Side == 0 && !s.Class.Small) is not { } friend) return orders;
        var behind = v.Ships.Where(e => e.Side != 0 && e.Class.Small && NearestPlayer.Far(friend, e.Motion) < BehindMm && Math.Abs(SpaceMath.Delta(SpaceMath.Wrap((long)friend.Motion.H + SpaceMath.HalfTurn),
            SpaceMath.Direction(e.Motion.Xmm - friend.Motion.Xmm, e.Motion.Ymm - friend.Motion.Ymm))) < BehindDegrees * SpaceMath.Degree).ToList();
        foreach (var s in v.Ships.Where(s => s.Side == 0 && s.Class.Small))
        {
            if (s.Order is { Kind: SpaceOrderKind.Attack } now && v.Ship(now.Target) != null) continue;
            if (behind.OrderBy(e => NearestPlayer.Far(s, e.Motion)).ThenBy(e => e.Id).FirstOrDefault() is { } t) orders.Add(SpaceOrder.Attack(s.Id, t.Id));
            else if (s.Order?.Kind != SpaceOrderKind.Escort) orders.Add(SpaceOrder.Escort(s.Id, friend.Id));
        }
        return orders;
    }
}
