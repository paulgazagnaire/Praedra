using System.Collections.Immutable;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

public enum SpaceOrderKind { Move, Back, Stop, Attack, Escort, Behaviour }

/// <summary>What a ship does by itself. rule: m7-space-battle §9</summary>
public enum SpaceBehaviour { Defensive, Aggressive, Passive }

/// <summary>An order to one ship. Places in millimetres, facing in millionths of a degree. rule: m7-space-battle §8</summary>
public sealed record SpaceOrder(int Ship, SpaceOrderKind Kind)
{
    public ImmutableArray<(long X, long Y)> Points { get; init; } = ImmutableArray<(long X, long Y)>.Empty;
    public int? Facing { get; init; }
    /// <summary>The enemy to attack, or the friend to escort.</summary>
    public int Target { get; init; } = -1;
    /// <summary>
    /// Escort: the ship's place, clockwise from the direction in which the friend has its nearest seen enemy, or from the friend's bow when none is seen. 0 = in
    /// front of it. rule: m7-space-battle §8 (Escort)
    /// </summary>
    public int Bearing { get; init; }
    public SpaceBehaviour Behaviour { get; init; }

    public static SpaceOrder Move(int ship, params (long X, long Y)[] points) => new(ship, SpaceOrderKind.Move) { Points = points.ToImmutableArray() };
    public static SpaceOrder Back(int ship, long x, long y) => new(ship, SpaceOrderKind.Back) { Points = ImmutableArray.Create((x, y)) };
    public static SpaceOrder Attack(int ship, int target) => new(ship, SpaceOrderKind.Attack) { Target = target };
    public static SpaceOrder Stop(int ship) => new(ship, SpaceOrderKind.Stop);
    public static SpaceOrder Escort(int ship, int friend, int bearing = 0) => new(ship, SpaceOrderKind.Escort) { Target = friend, Bearing = bearing };
    public static SpaceOrder Behave(int ship, SpaceBehaviour how) => new(ship, SpaceOrderKind.Behaviour) { Behaviour = how };
}

/// <summary>Why a ship got a new plan; Onward: the next stretch of a long list of waypoints. rule: m7-space-battle §7.6, §16.5</summary>
public enum PlanReason { Order, Target, Blocked, Engines, Onward }

/// <summary>What a ship remembers of its attack from one plan to the next. A new order starts with an empty one. rule: m7-space-battle §10.3</summary>
internal struct AttackState
{
    public bool Approaching, BackingOff, Holding; // still far off; backs off; no way round is free, it goes to a place instead
    public bool Pressing;         // bow on and in range: presses on, or backs away, with the nose on the target
    public int PassSide;          // has the target to starboard (+1) or to port (-1)
    public int Flow;              // the way round that a friend at the same target already flies, 0 = none
    public Mover? Expected;       // where the plan takes the target to be, from tick ExpectedFrom on
    public int ExpectedFrom;
    public Mover? Threat;         // escort: the enemy that decides on which side of the friend the place is
    public Post Post;             // escort: the place the plan flies to
    public bool Lost;             // the target is out of sight: the ship goes to (LastX, LastY). rule: m7-space-battle §10.5
    public long LastX, LastY;
    public int UnseenSince;       // out of sight since this tick, 0 = in sight
    public int GiveUpAt;          // it has arrived there and gives up in this tick; 0 = not there yet
}

/// <summary>One ship in the battle, for reading.</summary>
public sealed class SpaceShip
{
    internal Motion M;
    internal Burners B = Burners.Dark;
    internal Plan? Plan;
    internal Plan? Waits;           // the slow flight it is on while it finds no way. rule: m7-space-battle §10.6
    internal SpaceOrder? Order;
    internal int Leg, PlannedTo;    // of the order's waypoints: the next one to pass, and the one its plan flies to. rule: m7-space-battle §7.7
    internal int? WaitsFor;         // it cannot move at all: the ship in its way, -1 = a rock or the edge. rule: m7-space-battle §7.9
    internal int RetryAt = -1;
    internal int Threat = -1, ThreatSince = -1_000; // escort: the enemy it looks to, and since when. rule: m7-space-battle §8 (Escort)
    internal int NoWaySince = -1;   // since when it has found no way under way. rule: m7-space-battle §10.6
    internal int YieldsTo = -1, YieldsUntil; // a small ship clears the way of this bigger friend, until then at most. rule: m7-space-battle §10.7
    internal int DodgeAt;           // the next tick its plan is held against where the enemies fly
    internal int LookAt;            // attack: the next tick it thinks about its flight
    internal AttackState Attack;
    internal Search? Search;        // the work on its next flight, when it is not done yet

    internal bool OwnWill;          // the order is the ship's own: an aggressive ship picks its targets. rule: m7-space-battle §9
    internal bool Told;             // it was told to stop: an aggressive ship then waits for a new order
    internal int Struck = -1;       // engine hits from the next tick on, -1 = no change
    internal int ShownUntil = -1, FiredUntil = -1; // both sides see it until then: held back by an unseen ship; fired. rule: m7-space-battle §6.5, §13.5
    internal int LastHit = int.MinValue / 2;
    internal long HullSinceRoll;    // hull lost since the last roll for a system. rule: m7-space-battle §12.8
    internal GunState[] Guns = Array.Empty<GunState>();
    internal TurretState[] Turrets = Array.Empty<TurretState>();
    internal readonly int[] Systems = new int[Enum.GetValues<SpaceSystem>().Length];
    // of the tick that is running
    internal long ShieldLost, HullLost;
    internal int LastBy = -1;

    public required int Id { get; init; }
    public required SpaceClass Class { get; init; }
    public int Side => Class.Side;
    public Motion Motion => M;
    public Thrust Thrust { get; internal set; }
    public Plan? CurrentPlan => Plan;
    public SpaceOrder? CurrentOrder => Order;
    /// <summary>It is no longer in the battle.</summary>
    public bool Gone { get; internal set; }
    public SpaceBehaviour Behaviour { get; internal set; }
    /// <summary>Thousandths of a point.</summary>
    public long Hull { get; internal set; }
    public long Shield { get; internal set; }
    /// <summary>1 = the Hand sees it, 2 = the Collective sees it, 3 = both. rule: m7-space-battle §16.4</summary>
    public int SeenBy { get; internal set; }
    /// <summary>Its middle is in a cloud.</summary>
    public bool InGas { get; internal set; }
    /// <summary>Seen only because it fired from gas, or because the safe stop gave it away.</summary>
    public bool ShownByFire { get; internal set; }
    public bool ShownByStop { get; internal set; }
    /// <summary>The state column of the log. rule: m7-space-battle §16.4</summary>
    public int State => (InGas ? 1 : 0) + (ShownByFire ? 2 : 0) + (EnginesOut ? 4 : 0) + (ShownByStop ? 8 : 0);
    public int Hits(SpaceSystem what) => Systems[(int)what];
    public SpaceTally Tally { get; } = new();
    internal Fighting Fighting => new(Class, Hull, Shield, Hits(SpaceSystem.Weapons));

    public int EngineHits { get => Systems[(int)SpaceSystem.Engines]; internal set => Systems[(int)SpaceSystem.Engines] = value; }
    public bool EnginesOut => EngineHits >= Flight.EnginesOut;
    /// <summary>At least one shell a reload is left to it.</summary>
    public bool Armed => Class.Batteries.Any(b => SpaceDamage.ShellsLeft(b.Shells, Hits(SpaceSystem.Weapons)) > 0);
    /// <summary>The safe stop held it back in this tick, because of this ship (-1: nobody). rule: m7-space-battle §6.3</summary>
    public int HeldBy { get; internal set; } = -1;
    public long TimesHeld { get; internal set; }
}

/// <summary>
/// The space battle in free flight: ships fly by orders, round rocks and round each other, see what rocks and gas leave free, and fire at what they see.
/// Only <see cref="Step"/> changes the state. This part: the tick, the orders, the plans and the movement. rule: m7-space-battle
/// </summary>
public sealed partial class SpaceBattle
{
    private const int HoldThinkTicks = 20; // a side-on ship that found no way round looks for one this often
    private const int RoundOnTicks = 300;  // a flight round the target is laid out anew when no more than this is left of it
    private const int PressOnTicks = 150;  // a press is laid out anew when no more than this is left of it
    private const int WaitsOnTicks = 100;  // a slow flight without a goal is laid out anew when no more than this is left of it
    private const long LeavesMm = 500_000; // a friend this much further off than it must be, that is about to fly off, is not in the way
    private const int ShortOn = 3;         // a short one, because something is in the way, when a third is left: it swings to and fro in the room there is
    private const int LostAheadTicks = 100; // 10 seconds of its last speed. rule: m7-space-battle §10.5
    private const int LookTicks = 10, DodgeTicks = 50; // how often a plan is held against where the seen enemies fly now; the least time between two dodges
    private const long NearMm = 200_000;  // nearer than this a dodge comes too late
    private const long BetterPlaceMm = 100_000; // a place beside the ordered one is given up for one at least this much nearer to it
    private const int ThinkTicks = 10; // an attack looks at its flight once a second. rule: m7-space-battle §7.6
    /// <summary>How far ahead a ship without engines is looked at. rule: m7-space-battle §6.3</summary>
    private const int DriftLookTicks = 600;
    private const int EscortOnTicks = 150;      // an escort's flight is laid out on when no more than this is left of it
    private const long EscortOffMm = 500_000;   // or when its place is this far from where it was expected. rule: m7-space-battle §8 (Escort)
    private const int ThreatTicks = 250, ThreatNearerPercent = 70; // an escort looks to another enemy after so long at the earliest, and when it is this much nearer. rule: m7-space-battle §8 (Escort)
    private const int LiesTicks = 20;        // a ship that turns on the spot looks again this often
    private const int FriendTicks = 5;       // an escort waits so long at most for the new way of its friend
    private const int AnswerTicks = 1; // an order that has found no way after this many ticks more brakes the ship: the first answer comes within 0.2 s. rule: m7-space-battle §7.9

    private readonly SpaceShip[] _ships;
    private readonly List<SpaceOrder> _inbox = new();
    private readonly Planner _planner;
    private readonly AttackFlights _attacks;
    private readonly GameRng _rng; // only shells and damage draw from it. rule: m7-space-battle §Random draws
    private readonly long _apart;

    public SpaceScene Scene { get; }
    public SpaceData Data { get; }
    public int Tick { get; private set; }
    private int _done; // the last tick whose step is over: the ships stand where it left them
    public ulong Seed { get; }
    public IReadOnlyList<SpaceShip> Ships => _ships;
    public long PlanTrials => _planner.Trials;
    public long PlanSteps => _planner.Steps;
    /// <summary>Plans made, by how far down the list the planner had to go. rule: m7-space-battle §7.4</summary>
    public IReadOnlyList<int> PlansByKind => _plansByKind;
    private readonly int[] _plansByKind = new int[Enum.GetValues<PlanKind>().Length];
    /// <summary>The log of the battle, when one is kept. rule: m7-space-battle §16</summary>
    public SpaceLog? Log { get; init; }

    private SpaceBattle(SpaceScene scene, SpaceData data, ulong seed)
    {
        Scene = scene; Data = data; Seed = seed;
        _planner = new Planner(scene, data.Params);
        _attacks = new AttackFlights(_planner, scene, data.Params);
        _rng = new GameRng(seed);
        _apart = data.Params.ClearSpaceM * 1000L;
        Sight = new Sight(scene, data.Params);
        _ships = scene.Ships.Select((s, i) => new SpaceShip
        {
            Id = i, Class = data[s.Class], M = new Motion { X = s.X * 1000, Y = s.Y * 1000, H = s.Heading }, Hull = data[s.Class].HullMilli, Shield = data[s.Class].ShieldMilli,
            Guns = data[s.Class].Batteries.Select(_ => new GunState()).ToArray(), Turrets = data[s.Class].Turrets.Select(_ => TurretState.Idle).ToArray(),
        }).ToArray();
        for (int i = 0; i < _ships.Length; i++)
        {
            if (scene.Ships[i].FullSpeed) Flight.Start(_ships[i].Class, ref _ships[i].M);
            if (!Clear(_ships[i].Class, _ships[i].M)) throw new ArgumentException($"Ship {i} starts in a rock's room or off the field.");
            for (int j = 0; j < i; j++) if (Apart(_ships[i].M, _ships[j].M) < _apart) throw new ArgumentException($"Ships {j} and {i} start inside each other's clear space.");
        }
        for (int i = 0; i < _ships.Length; i++) if (scene.Ships[i].Escorts >= 0) _inbox.Add(SpaceOrder.Escort(i, scene.Ships[i].Escorts));
    }

    /// <param name="log">keeps the log of the whole battle</param>
    /// <param name="events">keeps the events for <see cref="DrainEvents"/></param>
    public static SpaceBattle Create(SpaceScene scene, SpaceData data, ulong seed, bool log = false, bool events = false)
    {
        var b = new SpaceBattle(scene, data, seed) { Log = log ? new SpaceLog() : null, _keepEvents = events };
        b.Log?.Header(b);
        b.Look();
        b.CloseTick();
        return b;
    }

    /// <summary>Gives an order; it counts from the next tick. rule: m7-space-battle §8</summary>
    public void Submit(SpaceOrder order) => _inbox.Add(order);

    /// <summary>Damages a ship's engines (up to 4 hits in all) from the next tick on, for tests. Nothing is ever repaired: fewer hits than it has change nothing. rule: m7-space-battle §4.8</summary>
    public void SetEngineHits(int ship, int hits) => _ships[ship].Struck = Math.Clamp(hits, _ships[ship].EngineHits, Flight.EnginesOut);

    /// <summary>
    /// The plan an order would give if it were submitted now, or null when the ship cannot take it: the first answer, which a long search may still better
    /// in the ticks after the order. Changes nothing. It uses the battle's own planner and
    /// reads the ships as they are: call it between two steps, on the thread that calls <see cref="Step"/>. rule: m7-space-battle §17.3
    /// </summary>
    public Plan? Preview(SpaceOrder order)
    {
        if (Refusal(order) != null || order.Kind is SpaceOrderKind.Stop or SpaceOrderKind.Behaviour || _ships[order.Ship].EnginesOut) return null;
        var w = Begin(_ships[order.Ship], order, 0, PlanReason.Order);
        while (!_planner.Run(w, Data.Params.PlanStepsPerTick) && w.Best == null) { } // the work of one tick; more only when that finds no way at all
        return w.Best?.Plan;
    }

    /// <summary>One tick. rule: m7-space-battle §Tick order</summary>
    public void Step()
    {
        if (Result != null) return;
        Tick++;
        TakeOrders();
        foreach (var s in _ships)
        {
            if (s.Gone) continue;
            MindTarget(s);
            if (s.EnginesOut) continue;
            if (s.YieldsTo >= 0 && HasYielded(s)) { s.YieldsTo = -1; MakePlan(s, PlanReason.Blocked); }
            else if (s.RetryAt >= 0 && Tick >= s.RetryAt) MakePlan(s, PlanReason.Blocked);
            else if (s.Search != null) continue;
            else if (s.Plan != null && Tick >= s.DodgeAt && WillMeet(s)) Dodge(s);
            else if (s.Plan != null && Tick % LookTicks == 0 && PlaceIsFree(s)) MakePlan(s, PlanReason.Blocked);
            else if (s.Plan != null && s.Order is { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back } o && s.PlannedTo < o.Points.Length - 1 && s.Plan.Arrive - Tick < Data.Params.OnwardTicks) MakePlan(s, PlanReason.Onward);
            else if (s.YieldsTo >= 0) continue;
            else if (s.Order?.Kind == SpaceOrderKind.Attack && Tick >= s.LookAt && s.RetryAt < 0) ThinkAttack(s);
            else if (s.Order?.Kind == SpaceOrderKind.Escort && Tick >= s.LookAt && s.RetryAt < 0) ThinkEscort(s);
        }
        PlanAhead();
        KeepMoving();
        MoveAll();
        foreach (var s in _ships) PassWaypoints(s);
        foreach (var s in _ships)
            if (s.Plan != null && Tick >= s.Plan.Arrive) { s.Plan = null; Landfall(s); }
        Look();
        if (Data.Params.Guns) { FireAll(); LandAll(); CountDamage(); RaiseShields(); }
        CheckEnd();
        _done = Tick;
        CloseTick();
    }

    /// <summary>Nothing left to fly.</summary>
    private void Landfall(SpaceShip s) => Tell(new PlanDone(Tick, s.Id, s.M), Own(s));

    // ---- orders. rule: m7-space-battle §8

    private void TakeOrders()
    {
        foreach (var s in _ships)
        {
            if (s.Struck < 0) continue;
            bool changed = s.EngineHits != s.Struck;
            s.EngineHits = s.Struck; s.Struck = -1;
            if (!changed || s.Gone) continue;
            if (s.EnginesOut)
            {
                // it flies nowhere any more, but goes on turning to and firing at the target it was ordered to attack. rule: m7-space-battle §4.8, §8
                if (s.Order?.Kind == SpaceOrderKind.Attack) { s.Plan = null; s.Search = null; s.RetryAt = -1; } else DropOrder(s);
                s.B = Burners.Dark; Landfall(s);
            }
            else if (s.Plan != null || s.Search != null) MakePlan(s, PlanReason.Engines);
        }
        foreach (var told in _inbox)
        {
            var order = OnField(told);
            if (Refusal(order) is string why) { Tell(new OrderRefused(Tick, order, why), order.Ship < 0 || order.Ship >= _ships.Length ? AllSides : Own(_ships[order.Ship])); continue; }
            Take(_ships[order.Ship], order, false);
        }
        _inbox.Clear();
        // an aggressive ship without an order goes for the nearest enemy it can hurt. rule: m7-space-battle §9
        foreach (var s in _ships)
            if (!s.Gone && s.Behaviour == SpaceBehaviour.Aggressive && s.Order == null && !s.Told && !s.EnginesOut && Tick % ThinkTicks == 0 && Prey(s) is { } t) Take(s, SpaceOrder.Attack(s.Id, t.Id), true);
    }

    private void Take(SpaceShip s, SpaceOrder order, bool ownWill)
    {
        Tell(new OrderTaken(Tick, order, order.Kind == SpaceOrderKind.Attack && !CanHurt(s, _ships[order.Target])), Own(s));
        if (order.Kind == SpaceOrderKind.Behaviour)
        {
            s.Behaviour = order.Behaviour;
            if (s.OwnWill && s.Behaviour != SpaceBehaviour.Aggressive) { DropOrder(s); Landfall(s); }
            return;
        }
        if (order.Kind == SpaceOrderKind.Stop) { DropOrder(s); s.Told = true; Landfall(s); return; }
        // the old plan is flown until the new one is there
        s.Order = order; s.Leg = 0; s.WaitsFor = null; s.Waits = null; s.OwnWill = ownWill; s.Told = false; s.Attack = default; s.NoWaySince = s.Threat = s.YieldsTo = -1;
        MakePlan(s, PlanReason.Order);
    }

    /// <summary>No order and nothing to fly: the ship brakes.</summary>
    private static void DropOrder(SpaceShip s) { s.WaitsFor = null; s.Plan = null; s.Search = null; s.Order = null; s.OwnWill = false; s.Told = false; s.RetryAt = s.NoWaySince = s.Threat = s.YieldsTo = -1; }

    /// <summary>The order is over by itself. rule: m7-space-battle §8, §10.5</summary>
    private void EndOrder(SpaceShip s, string why)
    {
        var order = s.Order!;
        DropOrder(s);
        Tell(new OrderEnded(Tick, order, why), Own(s));
        Landfall(s);
    }

    /// <summary>The nearest seen enemy it can hurt now.</summary>
    private SpaceShip? Prey(SpaceShip s)
    {
        SpaceShip? best = null;
        long least = long.MaxValue;
        foreach (var x in _ships) if (Seen(s.Side, x) && x.Side != s.Side && CanHurt(s, x) && Apart(s.M, x.M) is var d && d < least) { least = d; best = x; }
        return best;
    }

    /// <summary>
    /// Every place of an order becomes the nearest one on the field and clear of the rocks, however far off it was asked for, before anything is worked out with it.
    /// Other ships move, so they do not count here. rule: m7-space-battle §8 (Move)
    /// </summary>
    private SpaceOrder OnField(SpaceOrder o)
    {
        if (o.Kind is not (SpaceOrderKind.Move or SpaceOrderKind.Back) || o.Points.IsDefaultOrEmpty || o.Ship < 0 || o.Ship >= _ships.Length) return o;
        var s = _ships[o.Ship];
        return o with { Points = o.Points.Select(p => _planner.FreePlace(s.Class, _planner.OnField(p), Array.Empty<Mover>(), s.M)).ToImmutableArray() };
    }

    /// <summary>Why an order is not taken, or null. rule: m7-space-battle §8</summary>
    private string? Refusal(SpaceOrder o)
    {
        if (o.Ship < 0 || o.Ship >= _ships.Length || _ships[o.Ship].Gone) return "gone";
        if (o.Kind is SpaceOrderKind.Stop or SpaceOrderKind.Behaviour) return null;
        var s = _ships[o.Ship];
        if (s.EnginesOut && o.Kind != SpaceOrderKind.Attack) return "engines";
        if (o.Kind is SpaceOrderKind.Move or SpaceOrderKind.Back) return o.Points.IsDefaultOrEmpty ? "nowhere" : !_planner.HasWay(s.Class, s.M, o.Points) ? "noway" : null;
        if (o.Target < 0 || o.Target >= _ships.Length) return "gone";
        var t = _ships[o.Target];
        if (o.Kind == SpaceOrderKind.Escort) return t.Gone ? "gone" : t.Side != s.Side ? "enemy" : t == s ? "self" : null;
        if (o.Kind == SpaceOrderKind.Attack && !s.Armed) return "guns"; // rule: m7-space-battle §8
        // a ship that is gone without this side having seen it end is just not seen
        return t.Side == s.Side ? "friend" : !Seen(s.Side, t) ? "unseen" : null;
    }

    /// <summary>
    /// The waypoints of the next stretch: from the first that is not passed yet up to the first that is further off than <see cref="SpaceParams.StretchTicks"/>
    /// at top speed. rule: m7-space-battle §7.7
    /// </summary>
    private (IReadOnlyList<(long X, long Y)> Points, int To) Stretch(SpaceShip s, SpaceOrder o)
    {
        if (o.Points.IsDefaultOrEmpty) return (Array.Empty<(long, long)>(), 0);
        int from = o == s.Order ? s.Leg : 0, to = from;
        long x = s.M.Xmm, y = s.M.Ymm, way = 0, far = Flight.TopSpeed(s.Class, s.EngineHits) * Data.Params.StretchTicks / 1000;
        for (; ; to++)
        {
            way += SpaceMath.Length(o.Points[to].X - x, o.Points[to].Y - y);
            if (way > far || to == o.Points.Length - 1) break;
            (x, y) = o.Points[to];
        }
        return (o.Points.AsSpan()[from..(to + 1)].ToArray(), to);
    }

    /// <summary>The next waypoint is passed when the ship comes this near. rule: m7-space-battle §7.7</summary>
    private void PassWaypoints(SpaceShip s)
    {
        if (s.Order is not { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back } o) return;
        while (s.Leg < o.Points.Length - 1 && SpaceMath.Length(o.Points[s.Leg].X - s.M.Xmm, o.Points[s.Leg].Y - s.M.Ymm) <= Data.Params.WaypointM * 1000L) s.Leg++;
    }

    private PlanRequest Request(SpaceShip s, SpaceOrder o)
    {
        var movers = new List<Mover>();
        foreach (var x in _ships)
            if (x != s && Seen(s.Side, x) && !(x.Id != o.Target && MakesWay(x, s))) movers.Add(AsSeenBy(s, x)); // no plan knows of a ship its side does not see. rule: m7-space-battle §7.5
        bool waited = Data.Params.WayPercent == 0 || s.NoWaySince >= 0 && _done - s.NoWaySince >= Data.Params.LieStillTicks;
        var (points, to) = o == s.Order && s.Attack.Lost ? (new[] { (s.Attack.LastX, s.Attack.LastY) }, 0) : Stretch(s, o);
        return new PlanRequest(s.Class, s.EngineHits, s.M, s.B, _done, points)
        {
            PlansTo = to,
            Facing = o.Facing, Astern = SternFirst(s, o), Movers = movers,
            MaySpin = waited, Attacks = o.Kind == SpaceOrderKind.Attack, WayPercent = WayOf(s, o),
            Threat = o.Kind == SpaceOrderKind.Escort ? ThreatTo(s) : null,
        };
    }

    /// <summary>A Back order goes stern first; a big ship that attacks bow on what it sees goes bow first; every other flight as is best. rule: m7-space-battle §7.1, §10.3</summary>
    private bool? SternFirst(SpaceShip s, SpaceOrder o) => o.Kind == SpaceOrderKind.Back ? true
        : o.Kind == SpaceOrderKind.Attack && !s.Class.SideOn && !s.Class.Small && Seen(s.Side, _ships[o.Target]) ? false : null;

    /// <summary>
    /// A friend that is not in the way as long as it is not near: its own escort, which flies round it, and one that lies still and is just working out its flight.
    /// rule: m7-space-battle §7.5
    /// </summary>
    private bool MakesWay(SpaceShip x, SpaceShip s) => x.Side == s.Side && !x.EnginesOut
        && (x.YieldsTo == s.Id || (x.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == s.Id) ? Apart(s.M, x.M) > _apart + NearMm : x.M.Speed == 0 && x.Plan == null && x.Search != null && Apart(s.M, x.M) > _apart + LeavesMm);

    private Mover AsSeenBy(SpaceShip s, SpaceShip x) => x.Side == s.Side ? Mover.Known(x.Id, x.Class, x.M, x.EnginesOut ? null : x.Plan, _done)
        : Mover.Seen(x.Id, x.Class, x.M, x.Plan == null && !x.EnginesOut, Data.Params.PredictTicks);

    /// <summary>
    /// A seen enemy that moves has left the way it was taken to fly, or the friend an escort flies with has a new plan, and the escort's plan now leads into its
    /// space: better a new plan now than the safe stop later.
    /// rule: m7-space-battle §7.6
    /// </summary>
    private bool WillMeet(SpaceShip s)
    {
        s.DodgeAt = Tick + LookTicks;
        var p = s.Plan!;
        int k = _done - p.Start;
        foreach (var x in _ships)
        {
            if (x.Side == s.Side && !(s.Order is { Kind: SpaceOrderKind.Escort } e && e.Target == x.Id) || !Seen(s.Side, x) || x.M.Speed == 0 || Apart(s.M, x.M) < _apart + NearMm) continue;
            var o = AsSeenBy(s, x);
            for (int n = 0; n < Data.Params.PredictTicks && k + n < p.Frames.Length; n += 5)
                if (Apart(n == 0 ? s.M : p.Frames[k + n - 1].M, o.At(n)) < _apart) return true;
        }
        return false;
    }

    /// <summary>The plan ends beside the ordered place because somebody lay there, and that ship is leaving. rule: m7-space-battle §7.5</summary>
    private bool PlaceIsFree(SpaceShip s)
    {
        if (s.Order is not { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back } o || s.PlannedTo < o.Points.Length - 1) return false;
        var want = o.Points[^1];
        long off = SpaceMath.Length(s.Plan!.GoalX - want.X, s.Plan.GoalY - want.Y);
        if (off <= BetterPlaceMm) return false;
        var place = _planner.FreePlace(s.Class, want, Request(s, o).Movers, s.M);
        return SpaceMath.Length(place.X - want.X, place.Y - want.Y) < off - BetterPlaceMm;
    }

    /// <summary>A new plan, taken only when it leads clear of everybody.</summary>
    private void Dodge(SpaceShip s)
    {
        s.DodgeAt = Tick + DodgeTicks;
        if (s.Order!.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Escort) MakePlan(s, PlanReason.Blocked);
        else s.Search = _planner.Begin(Request(s, s.Order), PlanReason.Blocked, onlyClear: true);
    }

    // ---- attack. rule: m7-space-battle §10.3

    /// <summary>
    /// The target went out of sight: the ship goes to where it was last seen, plus 10 seconds of its speed, and gives up when it is not found in time. When it
    /// is seen again the attack goes on. rule: m7-space-battle §10.5
    /// </summary>
    private void MindTarget(SpaceShip s)
    {
        if (s.Order is not { Kind: SpaceOrderKind.Attack } o) return;
        if (Seen(s.Side, _ships[o.Target]))
        {
            s.Attack.UnseenSince = 0;
            if (!s.Attack.Lost) return;
            s.Attack = new AttackState { PassSide = s.Attack.PassSide };
            MakePlan(s, PlanReason.Target);
        }
        else if (!s.Attack.Lost)
        {
            // behind a rock for a moment: the flight that was laid out goes on as long as it lasts
            if (s.Attack.UnseenSince == 0) s.Attack.UnseenSince = Tick;
            if (s.Plan != null && s.Search == null && !s.Attack.Pressing && Tick - s.Attack.UnseenSince < LostAheadTicks) return;
            MakePlan(s, PlanReason.Target);
        }
        else if ((s.Plan == null || s.Plan == s.Waits) && s.Search == null)
        {
            if (s.Attack.GiveUpAt == 0) s.Attack.GiveUpAt = Tick + Data.Params.LostTargetTicks;
            else if (Tick >= s.Attack.GiveUpAt) EndOrder(s, "lost");
        }
    }

    /// <summary>
    /// A ship that attacks or escorts and has nothing to fly in this tick keeps some way along its nose: it never lies still. A ship that has come to the place
    /// it was sent to does. rule: m7-space-battle §10.6
    /// </summary>
    private void KeepWay(SpaceShip s, Search w)
    {
        AskForWay(s, InTheWay(s));
        s.Plan = s.Waits = _planner.KeepWay(w);
        if (s.Plan != null) { s.WaitsFor = null; Tell(new PlanMade(Tick, s.Id, PlanReason.Blocked, s.Plan), Own(s)); return; }
        // no room even for that: it says what it waits for, once for each. rule: m7-space-battle §7.9
        int inWay = InTheWay(s);
        if (s.WaitsFor != inWay) Tell(new ShipWaits(Tick, s.Id, (s.WaitsFor = inWay).Value), Own(s));
    }

    /// <summary>A big ship that a smaller friend holds up: the friend clears its way. rule: m7-space-battle §10.7</summary>
    private void AskForWay(SpaceShip s, int inWay)
    {
        if (inWay < 0 || s.Class.Small || Data.Params.YieldTicks == 0) return;
        var f = _ships[inWay];
        if (f.Side != s.Side || !f.Class.Small || f.EnginesOut || f.YieldsTo >= 0 || f.Order is not { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort }) return;
        f.YieldsTo = s.Id; f.YieldsUntil = Tick + Data.Params.YieldTicks;
        if (HasYielded(f)) f.YieldsTo = -1; else MakePlan(f, PlanReason.Blocked);
    }

    /// <summary>Where the ship lies as seen from the big one on its way: how far ahead of it, how far to the right, and which way that is.</summary>
    private (long Ahead, long Aside, int Way) BesideTheWay(SpaceShip s, SpaceShip big)
    {
        var to = big.Order is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort } o && Seen(big.Side, _ships[o.Target]) ? _ships[o.Target].M : big.M;
        int way = to.Equals(big.M) ? big.M.H : SpaceMath.Direction(to.Xmm - big.M.Xmm, to.Ymm - big.M.Ymm);
        long dx = s.M.Xmm - big.M.Xmm, dy = s.M.Ymm - big.M.Ymm, sin = SpaceMath.Sin(way), cos = SpaceMath.Cos(way);
        return (SpaceMath.Scale(dx, sin) + SpaceMath.Scale(dy, cos), SpaceMath.Scale(dx, cos) - SpaceMath.Scale(dy, sin), way);
    }

    private bool HasYielded(SpaceShip s)
    {
        var big = _ships[s.YieldsTo];
        if (Tick >= s.YieldsUntil || big.Gone || big.EnginesOut) return true;
        var (ahead, aside, _) = BesideTheWay(s, big);
        return Math.Abs(aside) > _apart + NearMm || ahead < 0 && Apart(s.M, big.M) > _apart + NearMm;
    }

    /// <summary>Off to the side on which it already is, far enough for the big one to pass.</summary>
    private Search BeginYield(SpaceShip s, SpaceOrder order, PlanReason why)
    {
        var big = _ships[s.YieldsTo];
        var (ahead, aside, way) = BesideTheWay(s, big);
        long off = (aside >= 0 ? 1 : -1) * (_apart + LeavesMm), sin = SpaceMath.Sin(way), cos = SpaceMath.Cos(way);
        return _planner.Begin(Request(s, order) with { Points = new[] { (big.M.Xmm + SpaceMath.Scale(ahead, sin) + SpaceMath.Scale(off, cos), big.M.Ymm + SpaceMath.Scale(ahead, cos) - SpaceMath.Scale(off, sin)) } }, why);
    }

    /// <summary>The nearest ship its side sees, when it is near enough to hold it up; -1 = a rock or the edge does.</summary>
    private int InTheWay(SpaceShip s)
    {
        SpaceShip? best = null;
        long least = _apart + Flight.Slide(s.Class, s.M.Speed) + LeavesMm;
        foreach (var x in _ships) if (x != s && Seen(s.Side, x) && Apart(s.M, x.M) is var d && d < least) { least = d; best = x; }
        return best?.Id ?? -1;
    }

    private void KeepMoving()
    {
        foreach (var s in _ships)
        {
            if (s.Gone || s.EnginesOut || s.Search != null || s.RetryAt >= 0 || s.Order is not { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort }) continue;
            if (s.Plan == null || s.Plan == s.Waits && (RunsOut(s.Plan, WaitsOnTicks) || Lies(s))) KeepWay(s, _planner.Begin(Request(s, s.Order)));
        }
    }

    /// <summary>A slow flight is laid out on when so many ticks of it are left; a short one, with something in its way, when a third is left.</summary>
    private bool RunsOut(Plan p, int ticks) => p.Arrive - Tick < Math.Min(ticks, p.Frames.Length / ShortOn);

    /// <summary>It turns on the spot, and will for a while: every two seconds it looks whether a way has come free since. rule: m7-space-battle §10.6</summary>
    private bool Lies(SpaceShip s)
    {
        if (Data.Params.WayPercent == 0) return false;
        int k = Tick - s.Plan!.Start, on = Math.Min(k + LiesTicks, s.Plan.Frames.Length - 1);
        return k >= LiesTicks && s.M.Speed * 10 < s.Class.TopSpeed && s.Plan.Frames[on].M.Speed * 10 < s.Class.TopSpeed;
    }

    private void ThinkAttack(SpaceShip s)
    {
        if (s.Attack.Lost || s.Attack.UnseenSince > 0) return;
        s.LookAt = Tick + (s.Attack.Holding ? HoldThinkTicks : ThinkTicks);
        var t = _ships[s.Order!.Target];
        long d = Apart(s.M, t.M);
        if (!s.Class.SideOn && Data.Params.PressPercent > 0) { ThinkPress(s, t, d); return; }
        if (s.Plan == null || s.Plan == s.Waits)
        {
            // at rest: a bow-on ship is content anywhere between too near and too far; too far is half way from good range to its longest reach
            if (s.Class.SideOn || d > (s.Class.GoodRangeMm + (long)s.Class.LongReachMm) / 2 || d < _attacks.BackOffMm(s.Class)) MakePlan(s, PlanReason.Target);
            return;
        }
        if (!s.Class.SideOn && d < _attacks.BackOffMm(s.Class)) { if (!s.Attack.BackingOff) MakePlan(s, PlanReason.Target); return; }
        if (s.Attack.Approaching)
        {
            if (_attacks.Near(s.Class, d)) { MakePlan(s, PlanReason.Target); return; }
        }
        // the way round is laid out two minutes ahead, and laid out on in good time
        else if (s.Class.SideOn && (s.Attack.Holding || s.Plan.Arrive - Tick < RoundOnTicks))
        {
            if (s.Attack.Pressing && s.Plan.Frames.Length < PressOnTicks && !RunsOut(s.Plan, PressOnTicks) && !Lies(s)) return;
            s.LookAt = Tick + HoldThinkTicks;
            MakePlan(s, PlanReason.Target);
            return;
        }
        if (!Strayed(s, t, d)) return;
        // a bow-on ship that has come within its range brakes here, nose on the target, and does not run after a better place
        if (!s.Class.SideOn && d <= s.Class.GoodRangeMm)
        {
            if (!s.B.Main || s.B.MainTicks >= Data.Params.MinBurnTicks) { s.Plan = null; Landfall(s); }
        }
        else MakePlan(s, PlanReason.Target);
    }

    /// <summary>The target is not where the plan took it to be; far away a small shift does not matter yet. rule: m7-space-battle §7.6</summary>
    private bool Strayed(SpaceShip s, SpaceShip t, long d) => Apart(s.Attack.Expected!.At(_done - s.Attack.ExpectedFrom), t.M) > Math.Max(Data.Params.ReplanTargetM * 1000L, d / 10);

    /// <summary>A bow-on ship in range is never done: it looks again where it should be. rule: m7-space-battle §10.3</summary>
    private void ThinkPress(SpaceShip s, SpaceShip t, long d)
    {
        if (s.Plan == null || s.Plan == s.Waits) s.LookAt = Tick + HoldThinkTicks;
        else if (_planner.GoesAway(s.Class, s.M, t.M) && Tick - s.Plan.Start > ThinkTicks) { } // the target went another way than expected: no longer away from it
        else if (s.Attack.Pressing ? !Strayed(s, t, d) && (s.Plan.Rest.Speed == 0 && Data.Params.WayPercent == 0 || !RunsOut(s.Plan, PressOnTicks) && !Lies(s)) : !Strayed(s, t, d) && !_attacks.CanPress(s.Class, s.M, t.M)) return;
        else if (!s.Attack.Pressing)
        {
            // it flies round something: it goes on with that until the straight way is free for a while
            s.LookAt = Tick + HoldThinkTicks;
            if (!Strayed(s, t, d)) { s.Search = _attacks.Begin(Request(s, s.Order!), t.Id, 0, 0, PlanReason.Target, onlyClear: true); return; }
        }
        MakePlan(s, PlanReason.Target);
    }

    // ---- escort. rule: m7-space-battle §8 (Escort)

    /// <summary>
    /// The enemy that decides on which side of its friend an escort flies: the nearest to the friend that its side sees or saw a short while ago. Sight blinks
    /// behind the rocks and two enemies may be about as near: the escort does not change its mind for that. rule: m7-space-battle §8 (Escort)
    /// </summary>
    private void ChooseThreat(SpaceShip s, SpaceOrder o)
    {
        var f = _ships[o.Target];
        int best = -1;
        long least = long.MaxValue, now = long.MaxValue;
        foreach (var x in _ships)
        {
            if (x.Side == s.Side || !Remembered(s.Side, x)) continue;
            long d = Apart(f.M, WhereNow(s.Side, x));
            if (x.Id == s.Threat) now = d;
            if (d < least) { least = d; best = x.Id; }
        }
        if (best == s.Threat || now < long.MaxValue && (_done - s.ThreatSince < ThreatTicks || least * 100 > now * ThreatNearerPercent)) return;
        s.Threat = best; s.ThreatSince = _done;
    }

    /// <summary>Its side sees this enemy, or saw it a short while ago.</summary>
    private bool Remembered(int side, SpaceShip x) => Seen(side, x) || _marks[side].Length > 0 && _marks[side][x.Id] is { Known: true } m && _done - m.Tick <= Data.Params.EscortKeepTicks;

    /// <summary>Where a side takes an enemy to be: where it sees it, else straight on from where it was seen last.</summary>
    private Motion WhereNow(int side, SpaceShip x)
    {
        if (Seen(side, x)) return x.M;
        var (m, ticks) = (_marks[side][x.Id].M, Math.Min(_done - _marks[side][x.Id].Tick, Data.Params.PredictTicks));
        m.X += m.VX * ticks; m.Y += m.VY * ticks;
        if (ticks == Data.Params.PredictTicks) m.VX = m.VY = 0;
        return m;
    }

    private Mover? ThreatTo(SpaceShip s)
    {
        if (s.Threat < 0) return null;
        var x = _ships[s.Threat];
        return Seen(s.Side, x) ? AsSeenBy(s, x) : Mover.Seen(x.Id, x.Class, WhereNow(s.Side, x), false, Data.Params.PredictTicks - Math.Min(_done - _marks[s.Side][x.Id].Tick, Data.Params.PredictTicks));
    }

    /// <summary>The least share of its top speed that a ship keeps on an attack or an escort: a small one flies fast once an enemy has been seen. rule: m7-space-battle §10.7</summary>
    private int WayOf(SpaceShip s, SpaceOrder o) => Data.Params.WayPercent > 0 && s.Class.Small && FirstSight[s.Side] >= 0 && o.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Escort
        ? Math.Max(Data.Params.WayPercent, Data.Params.DartPercent) : Data.Params.WayPercent;

    private void ThinkEscort(SpaceShip s)
    {
        s.LookAt = Tick + ThinkTicks;
        var f = _ships[s.Order!.Target];
        ChooseThreat(s, s.Order);
        var threat = ThreatTo(s);
        if (s.Plan == null || s.Plan == s.Waits || s.Plan.Arrive - Tick < EscortOnTicks) { MakePlan(s, PlanReason.Target); return; }
        var place = PostOf(s.Id, s.Order, threat != null).At(AsSeenBy(s, f), threat, 0);
        var was = s.Attack.Expected == null ? place : s.Attack.Post.At(s.Attack.Expected, s.Attack.Threat, _done - s.Attack.ExpectedFrom);
        if (SpaceMath.Length(place.X - was.X, place.Y - was.Y) > EscortOffMm) MakePlan(s, PlanReason.Target);
    }

    /// <summary>The place that an escort takes to be its own right now; null for any other ship, and while it has not made up its mind. rule: m7-space-battle §8 (Escort)</summary>
    public (long X, long Y)? EscortPlace(int ship) => _ships[ship] is { Gone: false, Order.Kind: SpaceOrderKind.Escort, Attack: { Expected: { } friend } a } ? a.Post.At(friend, a.Threat, _done - a.ExpectedFrom) : null;

    /// <summary>
    /// Where an escort flies. With an enemy in sight beside its friend, on the side that was ordered. With none it scouts ahead of the friend's bow, and several
    /// spread out to both sides, by id. rule: m7-space-battle §8 (Escort)
    /// </summary>
    private Post PostOf(int ship, SpaceOrder order, bool threat)
    {
        if (threat) return new Post(order.Bearing, Data.Params.EscortM * 1000L);
        int nth = 0;
        for (int i = 0; i < ship; i++) if (!_ships[i].Gone && _ships[i].Order is { Kind: SpaceOrderKind.Escort } o && o.Target == order.Target) nth++;
        return new Post((nth % 2 == 1 ? 1 : -1) * ((nth + 1) / 2) * Data.Params.EscortSpreadDegrees * SpaceMath.Degree, Data.Params.EscortAheadM * 1000L);
    }

    /// <summary>
    /// Where a free nose points: the strong side to the attack target, else to the nearest enemy, within 125% of its longest reach; the nearer flank for a
    /// side-on ship. Null when there is no threat. rule: m7-space-battle §10.4
    /// </summary>
    private int? ThreatNose(SpaceShip s)
    {
        long best = s.Class.LongReachMm * (long)Data.Params.ThreatPercent / 100 + 1;
        var t = s.Order?.Kind == SpaceOrderKind.Attack ? _ships[s.Order.Target] : null;
        if (t != null && (!Seen(s.Side, t) || Apart(s.M, t.M) >= best)) t = null;
        if (t == null)
        {
            foreach (var x in _ships)
                if (x.Side != s.Side && Seen(s.Side, x) && Apart(s.M, x.M) is var d && d < best) { best = d; t = x; }
        }
        if (t == null) return null;
        int to = SpaceMath.Direction(t.M.Xmm - s.M.Xmm, t.M.Ymm - s.M.Ymm);
        if (!s.Class.SideOn) return to;
        int port = SpaceMath.Wrap((long)to + SpaceMath.QuarterTurn), starboard = SpaceMath.Wrap((long)to - SpaceMath.QuarterTurn); // the nose with the target on that side
        return Math.Abs(SpaceMath.Delta(s.M.H, port)) <= Math.Abs(SpaceMath.Delta(s.M.H, starboard)) ? port : starboard;
    }

    // ---- the work on the plans, shared out over the ticks. rule: m7-space-battle §7.4

    private Search Begin(SpaceShip s, SpaceOrder order, int side, PlanReason why) => s.YieldsTo >= 0 && order == s.Order ? BeginYield(s, order, why) : order.Kind switch
    {
        SpaceOrderKind.Attack when order != s.Order || !s.Attack.Lost => _attacks.Begin(Request(s, order), order.Target, side, Flow(s, order.Target), why),
        SpaceOrderKind.Escort => BeginEscort(s, order, why),
        _ => _planner.Begin(Request(s, order), why),
    };

    private Search BeginEscort(SpaceShip s, SpaceOrder order, PlanReason why)
    {
        ChooseThreat(s, order);
        return _attacks.Escort(Request(s, order), order, PostOf(s.Id, order, s.Threat >= 0), why);
    }

    /// <summary>All side-on ships of a side go round the same target the same way round, so that they do not meet head on: the first of them decides. rule: m7-space-battle §10.3</summary>
    private int Flow(SpaceShip s, int target)
    {
        foreach (var f in _ships)
        {
            if (f == s) return 0;
            if (!f.Gone && f.Side == s.Side && f.Class.SideOn && !f.EnginesOut && f.Attack.PassSide != 0 && f.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == target) return f.Attack.PassSide;
        }
        return 0;
    }

    private void MakePlan(SpaceShip s, PlanReason why)
    {
        if (s.Order is { Kind: SpaceOrderKind.Attack } o && !s.Attack.Lost && !Seen(s.Side, _ships[o.Target]))
        {
            var last = _marks[s.Side][o.Target].M;
            s.Attack = new AttackState { PassSide = s.Attack.PassSide, Lost = true, LastX = (last.X + LostAheadTicks * last.VX) / 1000, LastY = (last.Y + LostAheadTicks * last.VY) / 1000 };
        }
        s.RetryAt = -1;
        s.Search = s.Order == null || s.EnginesOut ? null : Begin(s, s.Order, s.Attack.PassSide, why);
    }

    /// <summary>
    /// The trial flights of this tick, as many for each side, so that nobody's plans come later because of what an enemy out of sight works out: orders given
    /// just now come first, then all other searches in equal shares, each at least one trial. Counted in ticks flown ahead, never timed, so that the battle is
    /// the same on every machine. rule: m7-space-battle §7.4 (The work is shared out)
    /// </summary>
    private void PlanAhead()
    {
        for (int side = 0; side < 2; side++)
        {
            long left = Data.Params.PlanStepsPerTick;
            foreach (bool fresh in new[] { true, false })
            {
                var mine = _ships.Where(s => s.Side == side && s.Search is { } w && (w.Since == _done && w.Why == PlanReason.Order) == fresh && !WaitsForFriend(s, w)).ToList();
                int open = mine.Count;
                foreach (var s in mine)
                {
                    long before = _planner.Steps;
                    Work(s, s.Search!, left / open--);
                    left = Math.Max(0, left - (_planner.Steps - before));
                }
            }
        }
    }

    /// <summary>An escort lays its way out beside its friend's: when both get their orders together, the friend's way is worked out first. rule: m7-space-battle §8 (Escort)</summary>
    private bool WaitsForFriend(SpaceShip s, Search w) => _done - w.Since < FriendTicks && s.Order is { Kind: SpaceOrderKind.Escort } o && _ships[o.Target].Search is { Why: PlanReason.Order };

    private void Work(SpaceShip s, Search w, long steps)
    {
        _planner.Renew(w, Request(s, s.Order!)); // friends may have got their orders and plans since
        bool over = _planner.Run(w, steps);
        if (w.Fresh)
        {
            s.Plan = w.Best!.Plan; s.PlannedTo = w.Q.PlansTo; s.WaitsFor = null;
            if (w.Target != null) s.Attack = w.Attack with { PassSide = w.Best.Side, Expected = w.Target, ExpectedFrom = _done };
            // a way round that is blocked further on: half of it is flown before the next look. Looking every 2 s it would turn to and fro and never burn. rule: m7-space-battle §10.3
            if (s.Class.SideOn && s.Order!.Kind == SpaceOrderKind.Attack && !s.Attack.Holding && !s.Attack.Approaching && !s.Attack.Lost && s.Plan.Arrive - Tick < 2 * RoundOnTicks)
                s.LookAt = Tick + Math.Max(HoldThinkTicks, (s.Plan.Arrive - Tick) / 2);
            Tell(new PlanMade(Tick, s.Id, w.Why, s.Plan), Own(s));
        }
        else if (w.Best == null && !w.OnlyClear && (w.Why != PlanReason.Onward || s.Plan == null) && (over || _done - w.Since >= AnswerTicks))
            // no way yet: it keeps some way along its nose; without room for that it brakes, but a burn that has just begun still runs out its two seconds.
            // rule: m7-space-battle §4.9, §7.9, §10.6
            if (s.Waits == null || s.Plan != s.Waits || RunsOut(s.Plan, WaitsOnTicks))
            {
                KeepWay(s, w);
                if (s.Plan == null && s.B.Main && s.B.MainTicks < Data.Params.MinBurnTicks) s.Plan = _planner.Stop(w);
            }
        if (!over) return;
        s.Search = null;
        if (w.Best != null) { _plansByKind[(int)w.Best.Plan.Kind]++; s.NoWaySince = -1; }
        else if (w.Attack.Pressing) s.Attack = w.Attack; // it lies well where it is; it thinks again in 2 s
        else if (!w.OnlyClear)
        {
            s.RetryAt = Tick + Data.Params.RetryTicks; // rule: m7-space-battle §7.6
            if (s.NoWaySince < 0) s.NoWaySince = Tick;
        }
    }

    // ---- movement with the safe stop. rule: m7-space-battle §6.3

    private void MoveAll()
    {
        int n = _ships.Length;
        var next = new Motion[n];
        var thrust = new Thrust[n];
        var burn = new Burners[n];
        // the safe picture: everybody brakes
        for (int i = 0; i < n; i++)
        {
            var s = _ships[i];
            s.HeldBy = -1;
            next[i] = s.M;
            if (s.Gone) continue;
            burn[i] = Braked(s);
            thrust[i] = s.EnginesOut ? Thrust.None : Flight.Brake(s.Class, s.M);
            Flight.Move(ref next[i], thrust[i], s.Class.TopSpeed);
            Nose(s, ref next[i]);
        }
        // one by one, the brake is swapped for the plan's own step when the picture stays safe
        for (int i = 0; i < n; i++)
        {
            var s = _ships[i];
            if (s.Plan is not { } p) continue;
            int k = Tick - p.Start - 1;
            var step = p.Frames[k].M;
            if (k == p.TurnBack) s.Attack.PassSide = -s.Attack.PassSide; // rule: m7-space-battle §10.3
            int by = Blocker(i, step, next);
            if (by == -1) { FreeNose(s, p, k, ref step); next[i] = step; thrust[i] = p.Frames[k].T; burn[i] = p.Burners[k]; continue; }
            s.HeldBy = by == i ? -1 : by; s.TimesHeld++;
            AskForWay(s, s.HeldBy);
            // no brake without a reason: a ship it does not see is shown, and so is this one. rule: m7-space-battle §6.5
            if (s.HeldBy >= 0 && !Seen(s.Side, _ships[by])) s.ShownUntil = _ships[by].ShownUntil = Tick + Data.Params.RevealTicks;
            s.Plan = null; s.Search = null;
            s.RetryAt = Tick + Data.Params.RetryTicks; // rule: m7-space-battle §6.4, §7.6
        }
        StopDead(next, thrust);
        for (int i = 0; i < n; i++) if (!_ships[i].Gone) { var s = _ships[i]; s.M = next[i]; s.Thrust = thrust[i]; s.B = burn[i]; }
    }

    private static Burners Braked(SpaceShip s)
    {
        var b = s.B;
        b.MainTicks = b.Main ? 0 : b.MainTicks + 1;
        b.Main = false;
        bool jets = !s.EnginesOut && (s.M.VX != 0 || s.M.VY != 0);
        b.JetTicks = b.Jets == jets ? b.JetTicks + 1 : 0;
        b.Jets = jets;
        return b;
    }

    /// <summary>The nose of a ship that has no plan: its arrival facing, else its strong side to the threat, else it stays. rule: m7-space-battle §5.3</summary>
    private void Nose(SpaceShip s, ref Motion m)
    {
        if ((s.Order?.Facing ?? ThreatNose(s)) is int f) Flight.Swing(s.Class, ref m, f); else Flight.StopSwing(s.Class, ref m);
    }

    /// <summary>
    /// After the last burn of a plan without an arrival facing the threat owns the nose. The way stays as planned, turning never changes it.
    /// rule: m7-space-battle §5.3, §10.4
    /// </summary>
    private void FreeNose(SpaceShip s, Plan p, int k, ref Motion step)
    {
        if (k <= p.LastBurn || s.Order?.Facing != null) return;
        int? threat = ThreatNose(s);
        bool asPlanned = k == 0 || s.M.H == p.Frames[k - 1].M.H && s.M.W == p.Frames[k - 1].M.W;
        if (threat == null && asPlanned) return;
        int want = threat ?? step.H;
        step.H = s.M.H; step.W = s.M.W;
        Flight.Swing(s.Class, ref step, want);
    }

    /// <summary>The ship that makes this step unsafe; the ship itself for a rock or the edge; -1 when the step is safe.</summary>
    private int Blocker(int i, in Motion step, Motion[] next)
    {
        var c = _ships[i].Class;
        if (!Clear(c, step)) return i;
        long slide = Flight.Slide(c, step.Speed);
        for (int j = 0; j < next.Length; j++)
        {
            if (j == i || _ships[j].Gone) continue;
            var o = _ships[j];
            long other = o.EnginesOut ? next[j].Speed * DriftLookTicks / 1000 : Flight.Slide(o.Class, next[j].Speed);
            if (Apart(step, next[j]) - slide - other > _apart) continue; // too far apart to meet
            if (!Together(c, step, o, next[j])) return j;
        }
        return -1;
    }

    private bool Together(SpaceClass c, in Motion m, SpaceShip o, in Motion n)
    {
        if (!o.EnginesOut) return Lookout.Together(c, m, o.Class, n, _apart);
        Motion a = m, b = n;
        for (int k = 0; k < DriftLookTicks; k++)
        {
            if (Apart(a, b) < _apart) return false;
            Flight.Move(ref a, Flight.Brake(c, a), c.TopSpeed);
            b.X += b.VX; b.Y += b.VY;
        }
        return true;
    }

    /// <summary>
    /// Only a ship without engines cannot brake. When one would come into another ship's space, both stop dead; at a rock or the edge it stops alone.
    /// No damage. rule: m7-space-battle §4.8, §6.3
    /// </summary>
    private void StopDead(Motion[] next, Thrust[] thrust)
    {
        void Dead(int i) { var h = next[i]; next[i] = _ships[i].M; next[i].VX = next[i].VY = 0; next[i].H = h.H; next[i].W = h.W; thrust[i] = Thrust.None; if (_ships[i].Plan != null) { _ships[i].Plan = null; _ships[i].RetryAt = Tick + Data.Params.RetryTicks; } }
        for (int i = 0; i < next.Length; i++)
            if (_ships[i].EnginesOut && !_ships[i].Gone && next[i].Speed > 0 && !Inside(_ships[i].Class, next[i])) Dead(i);
        for (bool again = true; again;)
        {
            again = false;
            for (int i = 0; i < next.Length; i++)
                for (int j = i + 1; j < next.Length; j++)
                    if (!_ships[i].Gone && !_ships[j].Gone && Apart(next[i], next[j]) < _apart && (next[i].Speed > 0 || next[j].Speed > 0)) { Dead(i); Dead(j); again = true; }
        }
    }

    private static long Apart(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);

    /// <summary>Clear of every rock and on the field, now and to the end of its slide.</summary>
    private bool Clear(SpaceClass c, in Motion m)
    {
        long v = m.Speed, slide = v == 0 ? 0 : Flight.Slide(c, v), x = m.Xmm, y = m.Ymm;
        long ex = v == 0 ? x : x + m.VX * slide / v, ey = v == 0 ? y : y + m.VY * slide / v;
        if (SpaceMath.Length(x, y) > Scene.RadiusMm || SpaceMath.Length(ex, ey) > Scene.RadiusMm) return false;
        foreach (var r in Scene.RockCircles) if (Routes.Near(x, y, ex, ey, r.X, r.Y) < r.R + c.RockRoomMm) return false;
        return true;
    }

    private bool Inside(SpaceClass c, in Motion m)
    {
        if (SpaceMath.Length(m.Xmm, m.Ymm) > Scene.RadiusMm) return false;
        foreach (var r in Scene.RockCircles) if (SpaceMath.Length(m.Xmm - r.X, m.Ymm - r.Y) < r.R + c.RockRoomMm) return false;
        return true;
    }

    /// <summary>
    /// A number for everything that decides the future of a battle in this scene with this data: the ships, their orders and plans, what they remember of an
    /// attack, orders not yet taken, the seed and the draws. Two battles that will go on differently have different numbers. rule: m7-space-battle §17.1
    /// </summary>
    public ulong StateHash()
    {
        var h = new StateMark();
        h.Add(Tick); h.Add((long)Seed); h.Add(_rng.Draws);
        foreach (var s in _ships)
        {
            h.Add(s.M); h.Add(s.B); h.Add(s.EngineHits); h.Add(s.RetryAt); h.Add(s.NoWaySince); h.Add(s.YieldsTo); h.Add(s.YieldsUntil); h.Add(s.Leg); h.Add(s.PlannedTo); h.Add(s.WaitsFor ?? -2); h.Add(s.Plan != null && s.Plan == s.Waits ? 1 : 0); h.Add(s.LookAt); h.Add(s.DodgeAt);
            h.Add(s.Order); h.Add(s.Plan?.Mark ?? 0);
            var a = s.Attack;
            h.Add(a.PassSide); h.Add((a.BackingOff ? 1 : 0) + (a.Holding ? 2 : 0) + (a.Approaching ? 4 : 0) + (a.Pressing ? 8 : 0));
            h.Add(a.ExpectedFrom); h.Add(a.UnseenSince); a.Expected?.AddTo(ref h);
            if (s.Search is { } w) { h.Add(w.Since); h.Add(w.Trials); h.Add((int)w.Why); h.Add(w.Best?.Plan.Mark ?? 0); }
            if (Data.Params.Fog || Data.Params.Guns) AddFight(ref h, s);
        }
        foreach (var order in _inbox) { h.Add(order); h.Add(order.Ship); h.Add(0); }
        return h.Value;
    }
}
