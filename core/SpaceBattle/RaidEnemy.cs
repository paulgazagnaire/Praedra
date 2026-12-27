namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The raid: a second head for the enemy, beside <see cref="SimpleEnemy"/>. It is not after the battle but after the engines of the biggest armoured ship: its big ships shoot the shield
/// down, the small ones are on their way to the engines before it falls, the big ones get out of the fire meanwhile, and when the engines are dead, or it goes badly, everybody leaves, the big ones last. It knows
/// only what its side sees and gives no order that a player could not give. Until it sees such a ship it does what the simple enemy does. rule: m7-space-battle §19.7
/// </summary>
public sealed class RaidEnemy(int side = 1) : ISpaceCommander
{
    public const string Scene = "raid";
    /// <summary>Who leads the enemy in this fight. rule: m7-space-battle §19.8</summary>
    public static ISpaceCommander Leads(SpaceScene scene) => scene.Name == Scene ? new RaidEnemy() : new SimpleEnemy(1);

    private const int ThinkTicks = 10;            // no order more often than once a second. rule: m7-space-battle §18
    private const int CrippledHits = 4, NearlyHits = 3; // engine hits: dead; and so many that it is not given up any more
    private const int BehindDegrees = 45;         // off straight astern, and
    private const long BehindMm = 2_500_000;      // so near: a small ship is behind it
    private const int BehindShips = 2;            // so many of them keep the shield down without the big ones
    private const long PlaceOffMm = 500_000;      // the target has moved so far: another place to run out to
    private const long SternMm = 2_300_000;       // so far behind the target the small ships fly to while its shield still falls,
    private const int SternDegrees = 18;          // and so far apart

    private readonly SimpleEnemy _first = new(side);
    private readonly WingHead _wings = new(side);
    private readonly HashSet<int> _alone = new();  // small ships that go home by themselves
    private readonly HashSet<int> _leaves = new(); // big ones that have been told to leave: they do not turn round again. rule: m7-space-battle §19.7 (e)
    private int _target = -1, _engines; // and the hits its engines had when it was seen last
    private bool _seen, _hadBig, _out, _over, _works;

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        if (v.Helpless == side) return _first.Think(v);
        var orders = new List<SpaceOrder>();
        if (v.Tick % ThinkTicks != 0) return orders;
        var own = v.Ships.Where(s => s.Side == side && !s.Docked).ToList(); // that one lies in its dock. rule: m7-space-battle §31.8
        if (!_over) _over = Over(v, own);
        if (!_over && _target < 0) return _first.Think(v);
        // given up: the big one leaves last, it holds the target until its small ones are away, also while a cloud or a rock hides that one for a moment. When the engines are dead nobody
        // has to be held. rule: m7-space-battle §19.7 (e)
        var held = v.Ship(_target);
        if (held != null) _engines = held.Systems[(int)SpaceSystem.Engines];
        bool holds = _over && !_works && _engines < CrippledHits && (held != null || v.Marks.Any(m => m.Id == _target)) && own.Any(s => s.Class.Small && !SimpleEnemy.Drifts(s));
        foreach (var s in own)
        {
            var p = v.Data.Params;
            if (holds && !s.Class.Small && !_leaves.Contains(s.Id) && s.Hull * 100 >= s.Class.HullMilli * p.RaidHoldPercent)
            {
                if (!SimpleEnemy.Drifts(s) && s.Order is not { Kind: SpaceOrderKind.Attack }) orders.Add(SpaceOrder.Attack(s.Id, _target) with { Hunts = held == null });
                continue;
            }
            if (s.Class.Small && s.Shield == 0 && s.Hull * 100 < s.Class.HullMilli * p.RaidLoneHullPercent) _alone.Add(s.Id);
            if (_over && !s.Class.Small) _leaves.Add(s.Id);
            if (_over || _alone.Contains(s.Id)) { if (!SimpleEnemy.Drifts(s) && s.Order?.Kind != SpaceOrderKind.Retreat && (s.CannotLeave == null || s.Order?.Kind != SpaceOrderKind.Move)) orders.Add(SimpleEnemy.Away(v, s)); }
            else if (v.Ship(_target) is { } t) Raid(p, own, s, t, orders);
            else if (s.Order?.Kind != SpaceOrderKind.Attack && s.Order?.Kind != SpaceOrderKind.Move && v.Marks.FirstOrDefault(m => m.Id == _target) is { } mark && !SimpleEnemy.Drifts(s)) orders.Add(SpaceOrder.Move(s.Id, (mark.Motion.Xmm, mark.Motion.Ymm)));
        }
        _wings.Think(v, orders);
        return orders;
    }

    /// <summary>Chooses its target; the engines are dead, the target is gone, or it goes badly: that was the raid. rule: m7-space-battle §19.7 (c, d)</summary>
    private bool Over(SpaceView v, List<ShipView> own)
    {
        var biggest = v.Ships.Where(e => e.Side != side && e.Class.Armoured).Select(e => (e.Id, e.Class.LengthMm)).Concat(v.Marks.Where(m => m.Class.Armoured).Select(m => (m.Id, m.Class.LengthMm)))
            .OrderByDescending(e => e.LengthMm).ThenBy(e => e.Id).Select(e => (int?)e.Id).FirstOrDefault();
        bool gone = _seen && v.Ship(_target) == null && v.Marks.All(m => m.Id != _target); // it was in sight and is not any more, and nobody knows where it is: it is destroyed or has left
        if (gone) return _works = true;
        if (_target < 0 || biggest is int b && v.Data[v.Scene.Ships[b].Class].LengthMm > v.Data[v.Scene.Ships[_target].Class].LengthMm) _target = biggest ?? -1;
        var t = v.Ship(_target);
        _seen = t != null;
        if (_target < 0) return false;
        int hits = t?.Systems[(int)SpaceSystem.Engines] ?? 0;
        int escorts = v.Ships.Where(e => e.Side != side && e.Class.Small).Select(e => e.Id).Union(v.Marks.Where(m => m.Class.Small).Select(m => m.Id)).Count();
        var big = own.Where(s => !s.Class.Small).ToList();
        bool hadBig = _hadBig |= big.Count > 0;
        return (_works = hits >= CrippledHits) || hadBig && big.Count == 0 || own.Count(s => s.Class.Small && !_alone.Contains(s.Id)) <= 1 && big.All(s => s.Hull * 100 < s.Class.HullMilli * v.Data.Params.RaidStayPercent)
            || t != null && hits < NearlyHits && big.Any(s => s.Hull * 100 < s.Class.HullMilli * GiveUpPercent(v.Data.Params, escorts));
    }

    /// <summary>Below so much of its hull the big raider goes home: the sooner, the more small ships it knows on the other side, for each of them costs it Wasps. rule: m7-space-battle §19.7 (d)</summary>
    public static int GiveUpPercent(SpaceParams p, int escorts) => Math.Min(MostGiveUpPercent, p.RaidGiveUpPercent + Math.Clamp(escorts - 1, 0, EscortsThatCount) * p.RaidEscortPercent);
    private const int EscortsThatCount = 2, MostGiveUpPercent = 70; // beyond the first one, and of its hull: a raid is never over before it has begun

    /// <summary>Break the shield, and out of the fire while the small ones are at the engines. rule: m7-space-battle §19.7 (a, b)</summary>
    private void Raid(SpaceParams p, List<ShipView> own, ShipView s, ShipView t, List<SpaceOrder> orders)
    {
        if (!s.Class.Small)
        {
            int behind = own.Count(x => x.Class.Small && Far(x, t) < BehindMm
                && Math.Abs(SpaceMath.Delta(SpaceMath.Wrap((long)t.Motion.H + SpaceMath.HalfTurn), Way(t, x))) < BehindDegrees * SpaceMath.Degree);
            _out = _out ? t.Shield * 100 < t.Class.ShieldMilli * p.RaidBackPercent : behind >= BehindShips && t.Shield == 0;
            if (_out && !SimpleEnemy.Drifts(s))
            {
                int way = Way(t, s);
                long away = p.RaidOutM * 1000L;
                (long X, long Y) place = (t.Motion.Xmm + SpaceMath.Scale(away, SpaceMath.Sin(way)), t.Motion.Ymm + SpaceMath.Scale(away, SpaceMath.Cos(way)));
                // on in the direction in which it goes already, until the target has moved
                if (s.Order is { Kind: SpaceOrderKind.Move } o && Math.Abs(SpaceMath.Length(o.Points[^1].X - t.Motion.Xmm, o.Points[^1].Y - t.Motion.Ymm) - away) < PlaceOffMm) return;
                orders.Add(SpaceOrder.Move(s.Id, place));
                return;
            }
        }
        else if (t.Shield > 0 && t.Shield * 100 < t.Class.ShieldMilli * p.RaidGoPercent && !SimpleEnemy.Drifts(s) && (s.Waits || s.Order?.Kind == SpaceOrderKind.Move))
        {
            var place = Stern(own, s, t);
            if (s.Order is not { Kind: SpaceOrderKind.Move } o || SpaceMath.Length(o.Points[^1].X - place.X, o.Points[^1].Y - place.Y) >= PlaceOffMm) orders.Add(SpaceOrder.Move(s.Id, place));
            return;
        }
        if (s.Order is not { Kind: SpaceOrderKind.Attack } a || a.Target != t.Id) orders.Add(SpaceOrder.Attack(s.Id, t.Id));
    }

    /// <summary>Behind the target, each small ship at a place of its own: the first straight astern, the others to both sides of it. rule: m7-space-battle §19.7 (a)</summary>
    private static (long X, long Y) Stern(List<ShipView> own, ShipView s, ShipView t)
    {
        int nth = own.Count(x => x.Class.Small && x.Id < s.Id), off = (nth % 2 == 1 ? 1 : -1) * ((nth + 1) / 2) * SternDegrees * SpaceMath.Degree, way = SpaceMath.Wrap((long)t.Motion.H + SpaceMath.HalfTurn + off);
        return (t.Motion.Xmm + SpaceMath.Scale(SternMm, SpaceMath.Sin(way)), t.Motion.Ymm + SpaceMath.Scale(SternMm, SpaceMath.Cos(way)));
    }

    private static long Far(ShipView a, ShipView b) => SpaceMath.Length(a.Motion.Xmm - b.Motion.Xmm, a.Motion.Ymm - b.Motion.Ymm);
    private static int Way(ShipView from, ShipView to) => SpaceMath.Direction(to.Motion.Xmm - from.Motion.Xmm, to.Motion.Ymm - from.Motion.Ymm);
}
