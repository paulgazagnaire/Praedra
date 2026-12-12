namespace Praedra.Core.TacticalBattle;

/// <summary>
/// The scripted computer admiral, version 1: a simple opponent so the first slice can be played. It reads only its side's view and gives the same
/// orders a player gives; it draws no random numbers. rule: m7-battle-tactical §16.2
/// </summary>
public sealed class ScriptedAdmiral : ITacticalAdmiral
{
    /// <summary>The focus is dropped after this many ticks unseen (10 s). rule: m7-battle-tactical §16.2 (focus fire)</summary>
    public const int FocusMemoryTicks = 100;

    private readonly TacticalMath _m;
    private bool _started, _aggressive, _retreating;
    private int _focus = -1;
    private Tile? _goal;

    public ScriptedAdmiral(TacticalData data, TacticalParams p) { _m = new TacticalMath(data, p); }

    /// <summary>True once the admiral has ordered its fleet out (its strength fell under the threshold).</summary>
    public bool Retreating => _retreating;

    private TClass C(string name) => _m.Data.Class(name);

    private static long Ratio(long hull, long max) => max <= 0 ? 0 : Math.Clamp(hull * 1000 / max, 0, 1000);

    public void Think(SideView view, IOrderSink orders)
    {
        var own = view.Own.Where(u => !u.IsSquadron).ToList();
        if (own.Count == 0) return;
        if (!_started)
        {
            _started = true;
            // the attacker goes in aggressive; the defender holds its zone (defensive) until it sees an enemy
            _aggressive = !view.IsDefender;
            orders.Submit(new SetBehaviourOrder(own.Select(u => u.Id).ToList(), _aggressive ? Behaviour.Aggressive : Behaviour.Defensive));
        }

        if (_retreating) { OrderOut(own, orders); return; }

        // morale: own x 100 < threshold x enemy, both from what the view shows. rule: m7-battle-tactical §16.2 (retreat)
        var mine = own.Select(u => new Fighting(C(u.ClassName), Ratio(u.Hull, u.HullMax), u.Shield, u.Hits is { Count: > 1 } h ? h[1] : 0)).ToList();
        var theirs = view.Enemies.Where(e => !e.IsSquadron).Select(e => new Fighting(C(e.ClassName), Ratio(e.Hull, e.HullMax), e.Shield, 0))
            .Concat(view.Markers.Select(m => new Fighting(C(m.ClassName), Ratio(m.Hull, m.HullMax), m.Shield, 0))).ToList();
        if (theirs.Count > 0 && _m.ShouldRetreat(_m.Strength(mine, theirs), _m.Strength(theirs, mine)))
        {
            _retreating = true;
            OrderOut(own, orders);
            return;
        }

        // known targets: seen enemy capital ships, and markers (for a focus kept 10 s after it was last seen)
        var seen = view.Enemies.Where(e => !e.IsSquadron).OrderBy(e => e.Id).ToList();
        if (seen.Count > 0 && !_aggressive)
        {
            _aggressive = true;
            orders.Submit(new SetBehaviourOrder(own.Select(u => u.Id).ToList(), Behaviour.Aggressive));
        }
        bool focusOk = _focus >= 0 && (seen.Any(e => e.Id == _focus) || view.Markers.Any(m => m.Id == _focus && view.Tick - m.LastSeenTick < FocusMemoryTicks));
        if (!focusOk) _focus = -1;
        if (_focus < 0 && seen.Count > 0) _focus = Best(seen, mine, theirs).First().Id;

        if (_focus >= 0)
        {
            // focus fire: every ship that can hurt the focus attacks it; the others take the best target they can hurt. rule: m7-battle-tactical §16.2
            var ranked = seen.Count > 0 ? Best(seen, mine, theirs).ToList() : new List<UnitView>();
            var (fc, fup) = TargetInfo(view, _focus);
            foreach (var u in own)
            {
                var uc = C(u.ClassName);
                if (!uc.HasWeapon || u.Order == OrderKind.Retreat) continue;
                int target = _focus;
                if (!CanHurt(uc, fc, fup))
                {
                    var alt = ranked.FirstOrDefault(e => e.Id != _focus && CanHurt(uc, C(e.ClassName), e.Shield > 0));
                    if (alt != null) target = alt.Id;
                }
                if (u.Order == OrderKind.Attack && u.OrderTarget == target) continue;
                orders.Submit(new AttackOrder(new[] { u.Id }, target));
            }
            _goal = null;
            return;
        }

        // nobody known: the attacker keeps together and goes for the centre, then the newest marker; with no marker it searches the enemy's
        // deployment edge (centre, then east and west of it). The defender holds its zone. rule: m7-battle-tactical §16.2 (keep together;
        // the search after the centre is the rules lead's addition, see the Step 2 report: without it a blind attacker parks at the centre)
        if (view.IsDefender) return;
        var movers = own.Where(u => u.Order != OrderKind.Retreat).ToList();
        var newest = view.Markers.OrderByDescending(m => m.LastSeenTick).ThenBy(m => m.Id).FirstOrDefault();
        Tile goal;
        if (newest != null) goal = newest.Anchor;
        else
        {
            bool idle = movers.All(u => u.Order == OrderKind.None);
            if (_goal != null && !idle && _search < Search(view).Length) return; // still on the way
            if (_goal != null && idle) _search++;
            var route = Search(view);
            goal = route[Math.Min(_search, route.Length - 1)];
            if (_search >= route.Length) { _search = 1; goal = route[1]; }
        }
        if (_goal == goal) return;
        _goal = goal;
        orders.Submit(new MoveOrder(movers.Select(u => u.Id).ToList(), new[] { goal }));
    }

    private int _search;

    /// <summary>The blind attacker's search: the field centre, then the enemy's edge zone: middle, east, west.</summary>
    private static Tile[] Search(SideView view)
    {
        int R = view.D / 2, y = (view.North ? 1 : -1) * (R - 3), x = R / 2;
        return new[] { new Tile(0, 0), new Tile(0, y), new Tile(x, y * 3 / 4), new Tile(-x, y * 3 / 4) };
    }

    private void OrderOut(List<UnitView> own, IOrderSink orders)
    {
        var ids = own.Where(u => u.Order != OrderKind.Retreat && C(u.ClassName).Hyperdrive > 0).Select(u => u.Id).ToList();
        if (ids.Count > 0) orders.Submit(new RetreatOrder(ids));
    }

    private (TClass Class, bool ShieldUp) TargetInfo(SideView view, int id)
    {
        var e = view.Enemies.FirstOrDefault(x => x.Id == id);
        if (e != null) return (C(e.ClassName), e.Shield > 0);
        var m = view.Markers.First(x => x.Id == id);
        return (C(m.ClassName), m.Shield > 0);
    }

    private bool CanHurt(TClass shooter, TClass target, bool shieldUp)
    {
        foreach (var v in _m.PerBattery(shooter, target, shieldUp)) if (v > 0) return true;
        return false;
    }

    /// <summary>
    /// Seen enemy capital ships by today's target score against the fleet's summed dps: threat x min(1000, expected x 1000 / (hull + shield)),
    /// threat = cost-weighted mean facing dps of the enemy against our ships, expected = our summed facing dps x ExpectedHorizon. Ties lowest id.
    /// rule: m7-battle-tactical §16.2 (focus fire), §10.5 iii
    /// </summary>
    private IEnumerable<UnitView> Best(List<UnitView> seen, List<Fighting> mine, List<Fighting> theirs)
    {
        long w = mine.Sum(x => (long)x.Class.Cost);
        var scored = new List<(UnitView E, long Score)>();
        foreach (var e in seen)
        {
            var ef = new Fighting(C(e.ClassName), Ratio(e.Hull, e.HullMax), e.Shield, 0);
            long threat = 0, dps = 0;
            foreach (var o in mine)
            {
                threat += o.Class.Cost * _m.FacingDps(ef, o);
                dps += _m.FacingDps(o, ef);
            }
            if (w > 0) threat /= w;
            long remaining = Math.Max(1, e.Hull + e.Shield);
            long score = threat * Math.Min(1000, dps * _m.P.ExpectedHorizon * 1000 / remaining);
            scored.Add((e, score));
        }
        return scored.OrderByDescending(x => x.Score).ThenBy(x => x.E.Id).Select(x => x.E);
    }
}
