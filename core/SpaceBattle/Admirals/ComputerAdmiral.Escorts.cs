namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: its small ships shoot torpedoes down. They do that only for the ship they were told to escort, so one or two of them are told to, and stay while there are bombers about. rule: m7-space-battle §14.19, §30.15 (board order 201)
/// </summary>
public sealed partial class ComputerAdmiral
{
    private const int EscortTicks = 200;     // so long after the last bomber in the air was seen they stay beside it. DEFAULT
    private const int BarePercent = 25;      // a shield with less than this is as good as down: that is when bombers strike (§14.17)
    private const int NewSideTicks = 50;     // and so often at most they go to another side of it. DEFAULT
    private int _bombersAt = -1;             // when one of the enemy's bombers was last seen in the air
    private int _ward = -1, _sideAt;         // the big ship they stay beside, and when they were last told on which side
    private const int BareTicks = 600;       // a shield that is down counts so long after the last bomber was seen, no longer. DEFAULT
    private const int WardTicks = 250;       // once they are on the way to a ship whose shield is down they stay with it so long: round a big ship they fly a minute. DEFAULT
    private int _wardAt; private bool _wardBare; // when they went to this one, and that they did because its shield was down
    private readonly SortedSet<int> _escorts = new();
    /// <summary>Those that stay beside a big one now, for the checks.</summary>
    internal IReadOnlyCollection<int> Escorting => _escorts;

    /// <summary>
    /// Bombers strike the big ship whose shield is nearly down, and it has no gun against them. From the first bomber that it sees on a small ship with CIWS stays beside its dearest big ship, on the side the bombers come from, as
    /// long as bombers are out, and up to a minute longer while a shield of its big ships is down: the player sees it there and can strike another one. On Hard two of them, and they go over to the one that is struck next. Those that hunt for the task go on
    /// hunting. A beginner sends nobody.
    /// </summary>
    private void Escort()
    {
        var ward = _d.Escorts == 0 || !_p.View.Data.Params.CiwsAtTorpedoes ? null : Ward(); // without rule 14.19 an escort shoots at no torpedo
        if (ward == null || ward.Order?.Kind == SpaceOrderKind.Retreat) { _escorts.Clear(); _ward = -1; return; }
        bool bare = _d.EscortsGo && Bare(ward);
        if (ward.Id != _ward) { _ward = ward.Id; _escorts.Clear(); _sideAt = -NewSideTicks; _wardAt = _p.Tick; _wardBare = bare; } else if (bare && !_wardBare) { _wardBare = true; _wardAt = _p.Tick; }
        _escorts.RemoveWhere(i => _p.Mine(i) is not { } s || !Fit(s));
        foreach (var s in _p.Small.Where(s => Fit(s) && !_escorts.Contains(s.Id)).OrderBy(s => s.Class.LongReachMm > 0).ThenBy(s => Picture.Far(s.Motion, ward.Motion)).ThenBy(s => s.Id).Take(Math.Max(0, _d.Escorts - _escorts.Count)).ToList()) _escorts.Add(s.Id); // whoever has nothing but CIWS first: it is missed least at the enemy
        int? side = Bomber(ward); bool anew = side != null && _p.Tick - _sideAt >= NewSideTicks; int nth = 0;
        foreach (int i in _escorts)
        {
            _hunters.Add(i); _orders.RemoveAll(o => o.Ship == i && o.Kind != SpaceOrderKind.Behaviour);
            var s = _p.Mine(i)!; int place = SpaceMath.Wrap((side ?? 0) + (nth++ == 0 ? 0 : SpaceMath.QuarterTurn / 2));
            bool there = s.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == ward.Id;
            if (there && !(anew && Math.Abs(SpaceMath.Delta(s.Order!.Bearing, place)) > SpaceMath.QuarterTurn / 2)) continue;
            Give(SpaceOrder.Escort(i, ward.Id, side == null ? Place(s, ward) : place)); _sideAt = _p.Tick;
        }

        bool Fit(ShipView s) => s.Id != ward.Id && s.Class.Small && Ciws(s) > 0 && !Picture.Drifts(s) && !s.Docked && s.Order?.Kind != SpaceOrderKind.Retreat && !_hunters.Contains(s.Id) && !(Cause is { } task && Kept(task, s));
    }

    /// <summary>The dearest big ship; on Hard the one that the next torpedoes are for: one without a shield first, and the same one until another one needs them more.</summary>
    private ShipView? Ward()
    {
        if (_p.View.Fighters.Any(f => f.Side != _side && f.Motion != null && f.Class.Fighter!.Bomber)) _bombersAt = _p.Tick;
        int ago = _p.Tick - _bombersAt; if (_bombersAt < 0 || _p.Big.Count == 0 || ago > EscortTicks && (ago > BareTicks || !_p.Big.Exists(Bare))) return null;
        if (_wardBare && _p.Tick - _wardAt < WardTicks && _p.Big.Find(s => s.Id == _ward && s.Order?.Kind != SpaceOrderKind.Retreat) is { } same) return same; // five ships in 26 s, and beside none of them
        return _p.Big.Where(s => s.Order?.Kind != SpaceOrderKind.Retreat).OrderBy(s => !(_d.EscortsGo && Bare(s))).ThenBy(s => s.Id != _ward).ThenByDescending(s => s.Class.Worth).ThenBy(s => s.Id).FirstOrDefault();
    }

    private static bool Bare(ShipView s) => s.Shield * 100 < SpaceDamage.ShieldCap(s.Class, s.Hull) * BarePercent;

    /// <summary>Where the nearest bomber is that it sees, as the place of an escort is counted: from the enemy nearest to the ward, or from its bow while there is none (§8, Escort). Null = it sees no bomber.</summary>
    private int? Bomber(ShipView ward)
    {
        if (_p.View.Fighters.Where(f => f.Side != _side && f.Motion != null && f.Class.Fighter!.Bomber).OrderBy(f => Picture.Far(f.Motion!.Value, ward.Motion)).ThenBy(f => f.Id).FirstOrDefault() is not { Motion: { } m }) return null;
        int from = _p.Seen.OrderBy(f => Picture.Far(f.M, ward.Motion)).ThenBy(f => f.Id).FirstOrDefault() is { } foe ? Toward(foe.M) : ward.Motion.H;
        return SpaceMath.Delta(from, Toward(m));

        int Toward(Motion to) => SpaceMath.Direction(to.Xmm - ward.Motion.Xmm, to.Ymm - ward.Motion.Ymm);
    }
}
