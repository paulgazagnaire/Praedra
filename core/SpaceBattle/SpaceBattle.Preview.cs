using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The plan an order would give if it were given now. As long as the order stays the same, ask again with this preview: the search goes on where it was, and
/// with the clock running the same way is flown again from where the ship is by then. Give it with the order (<see cref="SpaceOrder.Shown"/>) and what it shows
/// is what the ship flies. rule: m7-space-battle §17.3
/// </summary>
public sealed class SpacePreview
{
    internal SpacePreview(SpaceOrder told, SpaceShip ship) { Told = told; Ship = ship; }
    /// <summary>The order as it was given, before its places were moved off the rocks.</summary>
    internal SpaceOrder Told { get; }
    /// <summary>A ship that is not in the battle: it stands where the real one does and works the order out.</summary>
    internal SpaceShip Ship { get; }
    /// <summary>The tick after which it was brought up to date.</summary>
    internal int Tick { get; set; } = -1;
    /// <summary>The ways of the ships that get their orders before it, as they were then.</summary>
    internal ImmutableArray<Plan?> Known { get; set; } = ImmutableArray<Plan?>.Empty;
    /// <summary>An order took its search over: it is not worked on here any more.</summary>
    internal bool Given { get; set; }
    /// <summary>The calls that made it what it is, for the record of the battle. rule: m7-space-battle §16.12</summary>
    internal List<SpaceRecord.Asked> Asked { get; } = new();
    /// <summary>When the ship would arrive on the makeshift way that a sooner one was looked for last; -1 before that. rule: m7-space-battle §17.3</summary>
    internal int SoonerThan { get; set; } = -1;
    /// <summary>It has looked for a way bow first to the last place of the list. rule: m7-space-battle §17.3 (T736)</summary>
    internal bool BowTried { get; set; }
    /// <summary>The way of the first of the ships that get this order together, when this one was laid out; 0 = it had none. rule: m7-space-battle §7.11</summary>
    internal long First { get; set; }
    /// <summary>The last call did some work.</summary>
    internal bool Worked { get; set; }

    /// <summary>The way it showed before, while it looks for another one because something stands in that one now.</summary>
    internal Plan? Last { get; set; }

    /// <summary>The best way so far; null when none is found yet. When the clock runs and something new stands in the way, the last one stays until there is another.</summary>
    public Plan? Plan => SpaceBattle.HasWay(Ship) ? Ship.Plan : Searching ? Last : null;
    /// <summary>
    /// While there is no way to show: the ship turns where it is to this heading, and its nose is there after so many ticks. So every order shows something at
    /// once. rule: m7-space-battle §17.3
    /// </summary>
    public (int Heading, int Ticks) Turn { get; internal set; }
    /// <summary>The ship is to get behind one that is faster than it is: it will try. rule: m7-space-battle §10.10</summary>
    public bool TooSlow { get; internal set; }
    /// <summary>The ship will wait out of reach until the target's shield is down, as <see cref="ShipView.Waits"/> says when the order runs. rule: m7-space-battle §19.6</summary>
    public bool Waits { get; internal set; }
    /// <summary>
    /// Attack: the tick in which the target comes within reach of this ship's guns, as far as its side can tell where that one goes; now when it is; -1 while the way there is not laid out, and
    /// for a ship that waits out of reach. For several ships: who comes first, and who last. rule: m7-space-battle §17.3
    /// </summary>
    public int InRangeAt { get; internal set; } = -1;
    /// <summary>Retreat: the tick in which the ship will be gone, its 15 s at the edge counted; -1 while the way there is not laid out yet. rule: m7-space-battle §19.4</summary>
    public int LeavesAt { get; internal set; } = -1;
    /// <summary>The tick in which the front would take the ship out of the battle on this way; -1 = never, as things stand. rule: m7-space-battle §27.3</summary>
    public int FrontAt { get; internal set; } = -1;
    /// <summary>A formation: the enemy under whose guns this ship would come together with the others, as things stand; -1 = nobody's. rule: m7-space-battle §25.7</summary>
    public int FormsUnder { get; internal set; } = -1;
    /// <summary>Retreat: what would hold its count at the edge as things stand. rule: m7-space-battle §21.1</summary>
    public JumpHold JumpHeld { get; internal set; }
    /// <summary>A beam holds the ship: it takes the way shown when it is free again. rule: m7-space-battle §22.3</summary>
    public bool Caught { get; internal set; }
    /// <summary>Hold: from when on it would hold its target. rule: m7-space-battle §22.7</summary>
    public HoldPreview? Holds { get; internal set; }
    /// <summary>Field: what it would do. rule: m7-space-battle §21.4</summary>
    public FieldPreview? Field { get; internal set; }
    /// <summary>Behaviour: from how far off the ship would be seen while its engines are dark, and from how far off they show it when they burn. rule: m7-space-battle §24.5</summary>
    public Showing? Showing { get; internal set; }
    /// <summary>The waypoints the plan does not reach yet.</summary>
    public ImmutableArray<(long X, long Y)> WayAhead => SpaceBattle.Ahead(Ship);
    /// <summary>It is still looking for a way, a better way or the way on: ask again.</summary>
    public bool Searching => Ship.Search != null;

    internal bool Shows(SpaceOrder o) => !Given && o.Ship == Told.Ship && o.Kind == Told.Kind && o.Facing == Told.Facing && o.Target == Told.Target && o.Bearing == Told.Bearing && o.Switch == Told.Switch && o.Manner == Told.Manner && o.Hunts == Told.Hunts && o.Contact == Told.Contact && o.Pace == Told.Pace && o.JoinPace == Told.JoinPace && o.Leader == Told.Leader && o.Turn == Told.Turn
        && o.Points.AsSpan().SequenceEqual(Told.Points.AsSpan());
}

public sealed partial class SpaceBattle
{
    private readonly HashSet<int> _told = new();  // ships that get their orders together with the one that is being worked out; only ever asked "is it in there"
    private IReadOnlyList<SpaceOrder> _asked = Array.Empty<SpaceOrder>(); // in a preview: all orders that are given together
    private readonly Dictionary<int, SpaceShip> _shownLast = new(); // and the ways that were shown for them last; only ever asked for one ship. rule: m7-space-battle §7.11
    private readonly SpaceShip?[] _instead;       // in a preview of several orders: the ships that have their new way already

    /// <summary>
    /// What an order would give now: null when the ship cannot take it, and for Stop. With <paramref name="before"/>, the last preview of the same order, it
    /// goes on from there. One call does the work of one tick at most, plus one flight of the way shown. Changes nothing in the battle, but uses its planner
    /// and reads the ships as they are: call it between two steps, on the thread that calls <see cref="Step"/>. rule: m7-space-battle §17.3
    /// </summary>
    public SpacePreview? Preview(SpaceOrder order, SpacePreview? before = null) => Preview(new[] { order }, new[] { before })[0];

    /// <summary>
    /// The same for several ships that get their orders together, each at most one. Those that set out in turn do so in that order; else the bigger ones lay out their ways first, for the smaller ones clear them; of
    /// the same size each knows the new ways of those before it in the list. Submit them in the same order, each with its preview. They share the work of one
    /// tick. rule: m7-space-battle §17.3
    /// </summary>
    public IReadOnlyList<SpacePreview?> Preview(IReadOnlyList<SpaceOrder> orders, IReadOnlyList<SpacePreview?>? before = null) => Preview(orders, before, null);

    /// <param name="hints">for a battle that is fought again: what each new preview began with then</param>
    internal IReadOnlyList<SpacePreview?> Preview(IReadOnlyList<SpaceOrder> orders, IReadOnlyList<SpacePreview?>? before, IReadOnlyList<Hint?>? hints)
    {
        var began = new Hint?[orders.Count];
        var shown = new SpacePreview?[orders.Count];
        var known = ImmutableArray<Plan?>.Empty;
        foreach (var o in orders) _told.Add(o.Ship);
        _asked = orders;
        for (int i = 0; before != null && i < Math.Min(orders.Count, before.Count); i++) if (before[i] is { } b && b.Shows(orders[i])) _shownLast[orders[i].Ship] = b.Ship;
        try
        {
            foreach (int i in Enumerable.Range(0, shown.Length).OrderBy(i => orders[i].Turn).ThenBy(i => ErrandOf(orders[i]) is { Straight: true } ? 0 : 1).ThenByDescending(i => orders[i].Ship >= 0 && orders[i].Ship < _ships.Length ? _ships[orders[i].Ship].Class.LengthMm : 0))
            {
                shown[i] = Shown(orders[i], before != null && i < before.Count ? before[i] : null, known, StepsPerTick / shown.Length, hints?[i], hints != null);
                began[i] = shown[i]?.Ship.Hint;
                if (shown[i] is { } p) _instead[p.Ship.Id] = p.Ship;
                known = known.Add(shown[i] is { } q && HasWay(q.Ship) ? q.Ship.Plan : null);
            }
        }
        finally { _told.Clear(); _asked = Array.Empty<SpaceOrder>(); _shownLast.Clear(); Array.Clear(_instead); } // the battle itself must never plan with them
        if (shown.Any(p => p is { Worked: true })) Record.Ask(_done, orders, shown, began);
        return shown;
    }

    /// <summary>
    /// What <see cref="SpacePreview.Waits"/> says, without looking for a way: this ship, told to attack that one, would wait out of reach until the shield is down. False when the order would
    /// be refused. rule: m7-space-battle §19.6
    /// </summary>
    public bool WouldWait(int ship, int target) => Refusal(SpaceOrder.Attack(ship, target)) == null && WaitsForShield(_ships[ship], _ships[target], _ships[ship].Waiting && target == _ships[ship].Order?.Target);

    private SpacePreview? Shown(SpaceOrder order, SpacePreview? before, ImmutableArray<Plan?> known, long steps, Hint? hint, bool again)
    {
        var o = OnField(order, before);
        if (o.Kind == SpaceOrderKind.Field) return Refusal(o) != null ? null : new SpacePreview(order, _ships[o.Ship].Copy()) { Tick = _done, Field = FieldShown(_ships[o.Ship], o.Switch) };
        // a squadron is steered, not planned: there is no way to show. rule: m7-space-battle §14.2
        if (Fighter(o.Ship) != null || o.Kind is SpaceOrderKind.Launch or SpaceOrderKind.Recall) return null;
        if (o.Kind == SpaceOrderKind.Behaviour) return Refusal(o) != null ? null : new SpacePreview(order, _ships[o.Ship].Copy()) { Tick = _done, Showing = ShowingOf(_ships[o.Ship], o.Behaviour == SpaceBehaviour.Passive, true) };
        if (Refusal(o) != null || o.Kind is SpaceOrderKind.Stop or SpaceOrderKind.LetGo || _ships[o.Ship].EnginesOut) return null;
        var real = _ships[o.Ship];
        var p = before != null && before.Shows(order) ? before : new SpacePreview(order, real.Copy());
        var s = p.Ship;
        // the pointer has moved: the rocks are passed on the same sides as before. rule: m7-space-battle §7.10
        if (p != before && again) s.Hint = hint;
        else if (p != before) s.Hint = before is not { } b || b.Ship.Id != s.Id ? null : HasWay(b.Ship) && !b.Ship.Plan!.Pieces.IsEmpty ? new Hint(b.Ship.Plan.Pieces[0].Route, real.M.Xmm, real.M.Ymm, b.Ship.Plan.Pieces[0].Style.Corners) : b.Ship.Hint;
        bool strays = p == before && HasWay(s) && Strays(p); // the first of them may come after it in the list
        p.Worked = p.Tick != _done || !p.Known.SequenceEqual(known) || strays || s.Search != null || GoesOn(s);
        if (p.Tick != _done || !p.Known.SequenceEqual(known) || strays)
        {
            s.M = Starts(real); s.B = real.B;
            if (Again(real, o)) { Begins(s, o); (s.Plan, s.Attack, s.Search, s.PlannedTo) = (real.Plan, real.Attack, null, real.PlannedTo); p.Tick = _done; p.Known = known; } // the same order again changes nothing. rule: m7-space-battle §10.12
            // the clock runs, or a ship before it has another way now: the same way from here; when something new stands in it, or there was none, another one
            else if (p != before || !(HasWay(s) ? o.Goes && SameGoal(s.Order, o) && !strays && FliesAgain(s, s.Plan!.Pieces) : s.Search != null))
            {
                p.Last = HasWay(s) && p == before ? s.Plan : p.Last;
                s.Plan = null; p.SoonerThan = -1; p.BowTried = false;
                Begins(s, o);
                MakePlan(s, PlanReason.Order);
                p.First = FirstOf(s)?.Ship.Plan?.Mark ?? 0;
            }
            p.Tick = _done; p.Known = known;
        }
        if (s.Search == null && GoesOn(s)) LookOnward(s, false);
        if (s.Search != null) Work(s, s.Search, steps);
        if (s.Search == null && GoesOn(s)) LookOnward(s, false); // there is more to look for
        // under way the ship would look for a sooner way than a makeshift one: that is done now, so that the way shown is the way flown. In a list the way on comes first, as in flight
        else if (s.Search == null && Lingers(s) && (p.SoonerThan < 0 || s.Plan!.Arrive <= p.SoonerThan - SoonerTicks)) { p.SoonerThan = s.Plan!.Arrive; LookForSooner(s, true); p.Worked = true; }
        else if (s.Search == null && WillLinger(s) && (p.SoonerThan < 0 || s.Plan!.Arrive <= p.SoonerThan - SoonerTicks)) { p.SoonerThan = s.Plan!.Arrive; LookLater(s); p.Worked = true; }
        else if (s.Search == null && !p.BowTried && BacksUp(s)) { p.BowTried = true; LookLater(s, bowFirst: true); p.Worked = true; }
        var (x, y) = o.Hunts ? (s.Attack.LastX, s.Attack.LastY) : o.Points.IsDefaultOrEmpty ? (_ships[o.Target].M.Xmm, _ships[o.Target].M.Ymm) : o.Points[0]; // where a hunted one is nobody knows. rule: m7-space-battle §35
        int to = SpaceMath.Direction(x - s.M.Xmm, y - s.M.Ymm);
        if (o.Kind == SpaceOrderKind.Attack && !o.Hunts && s.Class.SideOn) to = SpaceMath.Wrap((long)to + (SpaceMath.Delta(to, s.M.H) > 0 ? SpaceMath.QuarterTurn : -SpaceMath.QuarterTurn));
        p.Turn = (to, Planner.SwingTicks(s.Class, s.M, to));
        p.TooSlow = TooSlow(s, o);
        p.Waits = o.Kind == SpaceOrderKind.Attack && WouldWait(s.Id, o.Target);
        p.InRangeAt = o.Kind == SpaceOrderKind.Attack && !o.Hunts && !p.Waits ? InRangeAt(s, _ships[o.Target], p.Plan) : -1;
        p.LeavesAt = LeavesAt(s);
        p.FrontAt = FrontAt(s);
        p.FormsUnder = FormsUnder(real, o);
        p.JumpHeld = o.Kind == SpaceOrderKind.Retreat ? Holder(s) : JumpHold.None;
        p.Caught = real.Caught;
        p.Holds = o is { Kind: SpaceOrderKind.Attack, Manner: AttackManner.Hold, Hunts: false } ? HoldShown(s, _ships[o.Target], p.Plan) : null;
        return p;
    }

    /// <summary>Flies the way shown ahead: when is the target within reach of the longest gun that hurts it, or of the longest one when none does. rule: m7-space-battle §17.3</summary>
    private int InRangeAt(SpaceShip s, SpaceShip t, Plan? way)
    {
        var guns = s.Class.Batteries.Where(b => Good(s, b, t) > 1).DefaultIfEmpty(s.Class.Batteries.MaxBy(b => b.ReachMm)).ToList();
        if (guns[0] == null) return -1;
        long reach = guns.Max(b => b!.ReachMm);
        bool Fires(in Motion m, in Motion at) => Gap(s.Class, m, t.Class, at) <= reach && Scene.Open(m, s.Class, at, t.Class); // no shell through a rock. rule: m7-space-battle §10.12
        if (Fires(s.M, t.M)) return _done;
        if (way == null) return -1;
        var goes = AsSeenBy(s, t);
        for (int k = Math.Max(0, _done - way.Start); k < way.Frames.Length; k += HoldLookStep)
            if (Fires(way.Frames[k].M, goes.At(way.Start + k + 1 - _done))) return way.Start + k + 1;
        // the way in ends before that and brakes; in flight the way round is laid on before it does: as if it flew on as fast as it does then
        long most = way.Frames.Max(f => f.M.Speed);
        int last = Array.FindLastIndex(way.Frames, f => f.M.Speed * 10 >= most * 9);
        if (most == 0 || way.Start + last < _done) return -1;
        return way.Start + last + 1 + (int)((Gap(s.Class, way.Frames[last].M, t.Class, goes.At(way.Start + last + 1 - _done)) - reach) * 1000 / way.Frames[last].M.Speed);
    }

    /// <summary>
    /// An attack on a ship that flies faster: on an armoured one from behind, on any other one that does not come into the reach of its guns by itself.
    /// rule: m7-space-battle §10.7, §10.10
    /// </summary>
    private bool TooSlow(SpaceShip s, SpaceOrder? o) => o is { Kind: SpaceOrderKind.Attack } && _ships[o.Target] is var t && Faster(s, t)
        && (o.Manner == AttackManner.FromBehind || AttackFlights.Hounds(s.Class, t.Class) || Seen(s.Side, t) && AttackFlights.Meets(s.M, Flight.TopSpeed(s.Class, s.EngineHits), AsSeenBy(s, t), s.Class.LongReachMm) == null);

    /// <summary>The target flies faster, as far as this side can see.</summary>
    private bool Faster(SpaceShip s, SpaceShip t) => Flight.TopSpeed(t.Class, Seen(s.Side, t) ? t.EngineHits : 0) > Flight.TopSpeed(s.Class, s.EngineHits);

    /// <summary>Why this order would be refused now, or null: "gone", "engines", "nowhere", "noway", "enemy", "self", "guns", "friend", "unseen", "jump", "dock", "nofield", "nobeam", "size" or "broken". Changes nothing; to be called like <see cref="Preview(SpaceOrder, SpacePreview)"/>. rule: m7-space-battle §8, §17.3</summary>
    public string? WhyNot(SpaceOrder order) => Refusal(OnField(order));

    /// <summary>
    /// The way that was on the screen when the order was given is the way flown. When the search for it was not over yet it goes on in the battle; so it does
    /// when nothing was found yet. False: something new stands in the way, or it is an attack or an escort whose preview is older than this tick.
    /// </summary>
    private bool TakesOver(SpaceShip s, SpacePreview shown)
    {
        var p = shown.Ship;
        bool now = shown.Tick == _done;
        if (!HasWay(p) || !(now || p.Order!.Goes)) return false;
        var old = s.Plan;
        s.Search = p.Search;
        if (p.Plan!.Pieces.IsEmpty || p.Order!.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Escort)
        {
            s.Plan = p.Plan; s.PlannedTo = p.PlannedTo; s.Attack = p.Attack; s.Threat = p.Threat; s.ThreatSince = p.ThreatSince; s.LookAt = Math.Max(p.LookAt, Tick + ThinkTicks);
        }
        else if (!FliesAgain(s, p.Plan.Pieces)) { s.Plan = old; s.Search = null; return false; }
        shown.Given = true; s.PlanFor = s.Order;
        if (s.Plan!.Bold && s.Order!.Kind == SpaceOrderKind.Attack) s.DodgeAt = Tick + BoldTicks; // as for one that it finds by itself. rule: m7-space-battle §10.12
        shown.Given = true;
        s.ShownTill = Tick + LookTicks; // for a second at least: a way that is given up in the tick of its order was not shown
        Tell(new PlanMade(Tick, s.Id, PlanReason.Order, s.Plan!), Own(s));
        return true;
    }

    /// <summary>
    /// Flies the pieces of a plan again from where the ship is now. False when the first of them is not free any more; from a later one on the way is looked for
    /// anew. A search that is still running goes on with the new plan.
    /// </summary>
    private bool FliesAgain(SpaceShip s, ImmutableArray<Piece> pieces)
    {
        var o = s.Order!;
        Plan? plan = null;
        Found? last = null;
        int done = 0;
        foreach (var p in pieces)
        {
            if (plan != null) s.Plan = plan;
            var q = plan == null ? Request(s, o) with { Points = o.Points.AsSpan()[p.From..(p.To + 1)].ToArray(), PlansTo = p.To, Facing = FacingAt(o, p.To) } : p.Later ? Later(s, p.To) : Onward(s, p.To, p.Rests);
            if (_planner.Again(q, p) is not { } found) break;
            plan = plan == null ? found.Plan : plan.And(found.Plan, _done, p.Rests);
            last = found;
            s.PlannedTo = p.To;
            done++;
        }
        if (plan == null) return false;
        s.Plan = plan;
        if (s.Search is not { } w) return true;
        if (done < pieces.Length || w.On == null && pieces.Length > 1) { s.Search = null; return true; }
        if (w.On != null) w.On = plan;
        if (w.On == null || w.Best != null) w.Best = last;
        return true;
    }
}
