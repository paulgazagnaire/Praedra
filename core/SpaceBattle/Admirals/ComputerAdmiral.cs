using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

/// <summary>What the computer admiral is up to. rule: m7-space-battle §30.3</summary>
public enum AdmiralPlan { Press, Flank, Ambush, StandOff, StripAndStrike, Raid }

/// <summary>
/// A computer admiral: it looks at the place and at both fleets, takes a plan, brings its ships into the fight by it, and once the guns speak it plays each order ahead on its
/// <see cref="SandTable"/> before it gives it. It gets the view of its side and gives orders that a player could give; there is nothing else it could use. The Hand fights as a machine, the
/// Collective as a pack. rule: m7-space-battle §30
/// </summary>
public sealed partial class ComputerAdmiral : ISpaceCommander, IPlansAloud
{
    // the numbers of this file that are not in data/design/space-admirals.csv. rule: m7-space-battle §30, Numbers
    private const int LookTicks = 5;              // it puts its picture in order twice a second
    private const long ContactSpareMm = 600_000;  // the fight begins when an enemy is this near to the reach of either
    private const int LostTicks = 150;            // nobody in sight for so long: the fight is over for now, it searches
    private const int SpentPercent = 50;          // beaten is only who has lost half of what it came with. DEFAULT. rule: m7-space-battle §30.6
    private const int DryTicks = 600;             // it has hurt nobody for so long: no more flying about, everybody attacks. rule: m7-space-battle §30.6
    private const int EnoughTicks = 1200, WeakPercent = 80; // nor for so long, and it has less left than this against them: it goes home

    private enum Stage { Approach, Fight, Search }

    private readonly int _side;
    private readonly AdmiralGrade _grade;
    private readonly GameRng _rng;
    private readonly Picture _p;
    private readonly WingHead _wings;              // the squadrons: they strike where a shield is down, their hunters keep others off them. rule: m7-space-battle §14.10, §30.7
    private readonly List<SpaceOrder> _orders = new();
    private readonly SortedDictionary<int, int> _toldAt = new();   // by ship: the tick of its last order
    private readonly List<string> _story = new();
    private AdmiralDials _d = null!;
    private Stage _stage;
    private bool _left, _planned, _enough;
    private int _seenAt, _hurtAt = -1;             // when it saw somebody last, and when it hurt somebody last; -1 = the fight has not begun
    private long _came;                           // the most it ever had to fight with, squadrons included
    private readonly SortedDictionary<int, long> _hulls = new(); // of the enemies, as it knew them last

    /// <param name="number">The same fleets and another number: often another plan.</param>
    public ComputerAdmiral(int side, AdmiralGrade grade, ulong number)
    {
        _side = side; _grade = grade;
        _rng = new GameRng(number ^ ((ulong)side + 1) * 0x9E3779B97F4A7C15UL);
        _p = new Picture(side); _wings = new WingHead(side);
    }

    public ComputerAdmiral(int side, AdmiralDials dials, ulong number) : this(side, AdmiralGrade.Hard, number) => _d = dials;

    public AdmiralPlan Plan { get; private set; }
    public string Story => string.Join(", ", _story);

    private bool Hand => _side == 0;
    private int KeepTicks => Hand ? _d.HandKeepTicks : _d.CollectiveKeepTicks;

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        _orders.Clear();
        _d ??= v.Data.Admirals[(int)_grade];
        if (v.Helpless == _side || _enough)
        {
            // nothing it has left can hurt anybody, or it has not for minutes and is the weaker one: all of them leave together. rule: m7-space-battle §15.3, §30.6
            if (!_left) { _p.Look(v); foreach (var s in _p.Own.Concat(_p.Spent)) Away(s); }
            _left = true;
            return _orders.ToArray();
        }
        _left = false;
        if (v.Tick % LookTicks == 1 || _p.View == null) See(v);
        if (Plan == AdmiralPlan.Raid) return _orders.Concat((_raid ??= new RaidEnemy(_side)).Think(v)).ToArray(); // rule: m7-space-battle §19.7
        if (_stage == Stage.Fight) Ponder();
        _wings.Think(v, _orders);
        return _orders.ToArray();
    }

    /// <summary>What there is to see, and what it changes: the way in, the fight, the search.</summary>
    private void See(SpaceView v)
    {
        _p.Look(v);
        if (_p.Own.Count == 0) return;
        Rear();
        if (_p.Seen.Count > 0) _seenAt = v.Tick;
        Hurts();
        if (!_planned) { _planned = true; ChoosePlan(); }
        if (_stage != Stage.Fight && Contact()) { _stage = Stage.Fight; Loud(); }
        else if (_stage == Stage.Fight && v.Tick - _seenAt > LostTicks) { _stage = Stage.Search; _quietSince = v.Tick; }
        if (Plan == AdmiralPlan.Raid) return;
        if (_stage == Stage.Approach) Approach();
        else if (_stage == Stage.Search) Search();
        else Told();
        Fields();
        Listen();
    }

    private bool Dry => _hurtAt >= 0 && _p.Tick - _hurtAt > DryTicks;

    /// <summary>Whether its ships still get anything done, and when it is time to go home. rule: m7-space-battle §30.6</summary>
    private void Hurts()
    {
        foreach (var f in _p.Foes)
        {
            if (_hulls.TryGetValue(f.Id, out long was) && f.Hull < was) _hurtAt = _p.Tick;
            _hulls[f.Id] = f.Hull;
        }
        long own = _p.Own.Sum(s => Left(s.Class, s.Hull)), foes = _p.Foes.Sum(f => Left(f.Class, f.Hull)), all = own + Wings(_side);
        _came = Math.Max(_came, all);
        if (_hurtAt < 0) return;
        // the last ship does not fly round the rocks for minutes when all is lost. Whoever came with little fights first. rule: m7-space-battle §30.6
        if (_p.Big.Count <= 1 && all * 100 <= _came * SpentPercent && all * 100 < (foes + Wings(1 - _side)) * _d!.BeatenPercent) { _enough = true; return; }
        if (_p.Tick - _hurtAt <= EnoughTicks) return;
        if (own * 100 < foes * WeakPercent) _enough = true;
        else _hurtAt = _p.Tick - DryTicks;
    }

    /// <summary>What is left of the squadrons of a side, as far as it sees them.</summary>
    private long Wings(int side)
    {
        long all = 0;
        foreach (var f in _p.View.Fighters) if (f.Side == side) all += Left(f.Class, f.Hull);
        return all;
    }

    /// <summary>An enemy that counts is nearly in reach, or one of its own is under fire.</summary>
    private bool Contact()
    {
        bool onlySmall = _p.Seen.All(f => f.Class.Small);
        foreach (var f in _p.Seen)
        {
            if (f.Class.Small && !onlySmall) continue;
            foreach (var s in _p.Own)
                if (Picture.Far(s.Motion, f.M) < Math.Max(s.Class.LongReachMm, f.Class.LongReachMm) + ContactSpareMm) return true;
        }
        return false;
    }

    /// <summary>In a fight nobody is without an order: whoever has none goes for the enemy that is nearest.</summary>
    private void Told()
    {
        foreach (var s in _p.Own)
            if (s.Order == null || s.Order.Kind == SpaceOrderKind.Stop)
                if (Nearest(s) is { Seen: true } f) Give(SpaceOrder.Attack(s.Id, f.Id));
    }

    private Known? Nearest(ShipView s)
    {
        Known? best = null; long near = long.MaxValue;
        foreach (var f in _p.Seen)
        {
            if (f.Class.Small && !s.Class.Small && _p.Seen.Exists(x => !x.Class.Small)) continue;
            long d = Picture.Far(s.Motion, f.M);
            if (d < near) (best, near) = (f, d);
        }
        return best;
    }

    private void Give(SpaceOrder o)
    {
        if (_p.Mine(o.Ship) is { } s) o = WithBeam(s, o);
        _orders.Add(o); _toldAt[o.Ship] = _p.Tick;
    }

    private void Away(ShipView s)
    {
        if (Picture.Drifts(s) || s.CannotLeave != null && s.Order?.Kind == SpaceOrderKind.Move) return;
        Give(SimpleEnemy.Away(_p.View, s));
    }

    private void Take(AdmiralPlan plan)
    {
        if (_story.Count > 0 && Plan == plan) return;
        Plan = plan;
        _story.Add($"{_p.Tick / 10} {plan}");
    }
}
