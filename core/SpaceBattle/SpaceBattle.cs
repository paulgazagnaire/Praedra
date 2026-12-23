using System.Collections.Immutable;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

public enum SpaceOrderKind { Move, Back, Stop, Attack }

/// <summary>An order to one ship. Places in millimetres, facing in millionths of a degree. rule: m7-space-battle §8</summary>
public sealed record SpaceOrder(int Ship, SpaceOrderKind Kind)
{
    public ImmutableArray<(long X, long Y)> Points { get; init; } = ImmutableArray<(long X, long Y)>.Empty;
    public int? Facing { get; init; }
    public int Target { get; init; } = -1;

    public static SpaceOrder Move(int ship, params (long X, long Y)[] points) => new(ship, SpaceOrderKind.Move) { Points = points.ToImmutableArray() };
    public static SpaceOrder Back(int ship, long x, long y) => new(ship, SpaceOrderKind.Back) { Points = ImmutableArray.Create((x, y)) };
    public static SpaceOrder Attack(int ship, int target) => new(ship, SpaceOrderKind.Attack) { Target = target };
    public static SpaceOrder Stop(int ship) => new(ship, SpaceOrderKind.Stop);
}

/// <summary>Why a ship got a new plan. rule: m7-space-battle §7.6, §16.5</summary>
public enum PlanReason { Order, Target, Blocked, Engines }

/// <summary>One ship in the battle, for reading.</summary>
public sealed class SpaceShip
{
    internal Motion M;
    internal Burners B = Burners.Dark;
    internal Plan? Plan;
    internal SpaceOrder? Order;
    internal int RetryAt = -1;
    internal int DodgeAt;           // the next tick its plan is held against where the enemies fly
    internal int LookAt;            // attack: the next tick it thinks about its flight
    internal bool Approaching, BackingOff, Passing, Holding; // attack: still far off; attack: backs off; the glide past the target has begun; no pass is free, it goes to a place instead
    internal int PassSide;          // attack: passes right (+1) or left (-1) of the target
    internal Mover? Expected;       // attack: where the plan takes the target to be, from tick ExpectedFrom on
    internal int ExpectedFrom;

    public required int Id { get; init; }
    public required SpaceClass Class { get; init; }
    public int Side => Class.Side;
    public Motion Motion => M;
    public Thrust Thrust { get; internal set; }
    public Plan? CurrentPlan => Plan;
    public SpaceOrder? CurrentOrder => Order;
    public int EngineHits { get; internal set; }
    public bool EnginesOut => EngineHits >= Flight.EnginesOut;
    /// <summary>The safe stop held it back in this tick, because of this ship (-1: nobody). rule: m7-space-battle §6.3</summary>
    public int HeldBy { get; internal set; } = -1;
    public long TimesHeld { get; internal set; }
}

/// <summary>
/// The space battle in free flight. Step 2 of the first scene: ships fly by orders, round rocks and round each other; there are no guns yet and everybody
/// sees everybody. Only <see cref="Step"/> changes the state. rule: m7-space-battle
/// </summary>
public sealed class SpaceBattle
{
    private const int TooNearPercent = 65; // of the pass distance: the glide is laid out anew
    private const int HoldThinkTicks = 50; // a side-on ship that found no pass looks for one this often
    private const int LookTicks = 10, DodgeTicks = 50; // how often a plan is held against where the seen enemies fly now; the least time between two dodges
    private const long NearMm = 200_000;  // nearer than this a dodge comes too late
    private const long BetterPlaceMm = 100_000; // a place beside the ordered one is given up for one at least this much nearer to it
    private const int ThinkTicks = 10; // an attack looks at its flight once a second. rule: m7-space-battle §7.6
    /// <summary>How far ahead a ship without engines is looked at. rule: m7-space-battle §6.3</summary>
    private const int DriftLookTicks = 600;

    private readonly SpaceShip[] _ships;
    private readonly List<(SpaceOrder? Order, int Ship, int Hits)> _inbox = new();
    private readonly Planner _planner;
    private readonly AttackFlights _attacks;
    private readonly GameRng _rng; // step 3 draws from it; flight never does. rule: m7-space-battle §Random draws
    private readonly long _apart;

    public SpaceScene Scene { get; }
    public SpaceData Data { get; }
    public int Tick { get; private set; }
    public ulong Seed { get; }
    public IReadOnlyList<SpaceShip> Ships => _ships;
    public long PlanTrials => _planner.Trials;
    /// <summary>Plans made, by how far down the list the planner had to go. rule: m7-space-battle §7.4</summary>
    public int[] PlansByKind { get; } = new int[Enum.GetValues<PlanKind>().Length];
    /// <summary>The log of the battle, when one is kept. rule: m7-space-battle §16</summary>
    public SpaceLog? Log { get; init; }

    private SpaceBattle(SpaceScene scene, SpaceData data, ulong seed)
    {
        Scene = scene; Data = data; Seed = seed;
        _planner = new Planner(scene, data.Params);
        _attacks = new AttackFlights(_planner, scene, data.Params);
        _rng = new GameRng(seed);
        _apart = data.Params.ClearSpaceM * 1000L;
        _ships = scene.Ships.Select((s, i) => new SpaceShip { Id = i, Class = data[s.Class], M = new Motion { X = s.X * 1000, Y = s.Y * 1000, H = s.Heading } }).ToArray();
        for (int i = 0; i < _ships.Length; i++)
        {
            if (scene.Ships[i].FullSpeed) Flight.Start(_ships[i].Class, ref _ships[i].M);
            if (!Clear(_ships[i].Class, _ships[i].M)) throw new ArgumentException($"Ship {i} starts in a rock's room or off the field.");
            for (int j = 0; j < i; j++) if (Apart(_ships[i].M, _ships[j].M) < _apart) throw new ArgumentException($"Ships {j} and {i} start inside each other's clear space.");
        }
    }

    public static SpaceBattle Create(SpaceScene scene, SpaceData data, ulong seed, bool log = false)
    {
        var b = new SpaceBattle(scene, data, seed) { Log = log ? new SpaceLog() : null };
        b.Log?.Header(b);
        b.Log?.StepLine(b);
        return b;
    }

    /// <summary>Gives an order; it counts from the next tick. rule: m7-space-battle §8</summary>
    public void Submit(SpaceOrder order) => _inbox.Add((order, order.Ship, 0));

    /// <summary>Damages a ship's engines (0 to 4 hits in all), for the tests and the film until guns do it. rule: m7-space-battle §4.8</summary>
    public void SetEngineHits(int ship, int hits) => _inbox.Add((null, ship, Math.Clamp(hits, 0, Flight.EnginesOut)));

    /// <summary>The plan an order would give now, or null when the ship cannot take it. rule: m7-space-battle §17.3</summary>
    public Plan? Preview(SpaceOrder order) => Refusal(order) == null && order.Kind != SpaceOrderKind.Stop ? _planner.Make(Request(_ships[order.Ship], order)) : null;

    /// <summary>One tick. rule: m7-space-battle §Tick order</summary>
    public void Step()
    {
        Tick++;
        TakeOrders();
        foreach (var s in _ships)
        {
            if (s.RetryAt >= 0 && Tick >= s.RetryAt) MakePlan(s, PlanReason.Blocked);
            else if (s.Plan != null && Tick >= s.DodgeAt && WillMeet(s)) Dodge(s);
            else if (s.Plan != null && Tick % LookTicks == 0 && PlaceIsFree(s)) MakePlan(s, PlanReason.Blocked);
            else if (s.Order?.Kind == SpaceOrderKind.Attack && Tick >= s.LookAt && s.RetryAt < 0) ThinkAttack(s);
        }
        MoveAll();
        foreach (var s in _ships)
            if (s.Plan != null && Tick >= s.Plan.Arrive) { s.Plan = null; Log?.PlanDone(this, s); }
        Log?.StepLine(this);
    }

    // ---- orders. rule: m7-space-battle §8

    private void TakeOrders()
    {
        foreach (var (order, ship, hits) in _inbox)
        {
            var s = _ships[ship];
            if (order == null)
            {
                bool changed = s.EngineHits != hits;
                s.EngineHits = hits;
                if (!changed) continue;
                if (s.EnginesOut) { s.Plan = null; s.Order = null; s.RetryAt = -1; s.B = Burners.Dark; Log?.PlanDone(this, s); }
                else if (s.Plan != null) MakePlan(s, PlanReason.Engines);
                continue;
            }
            string? why = Refusal(order);
            if (why != null) { Log?.Refused(this, order, why); continue; }
            Log?.Ordered(this, order);
            s.RetryAt = -1;
            if (order.Kind == SpaceOrderKind.Stop) { s.Plan = null; s.Order = null; Log?.PlanDone(this, s); continue; }
            s.Order = order; s.BackingOff = false; s.PassSide = 0; s.Expected = null;
            MakePlan(s, PlanReason.Order);
        }
        _inbox.Clear();
    }

    /// <summary>Why an order is not taken, or null.</summary>
    private string? Refusal(SpaceOrder o)
    {
        if (o.Ship < 0 || o.Ship >= _ships.Length) return "gone";
        if (o.Kind == SpaceOrderKind.Stop) return null;
        if (_ships[o.Ship].EnginesOut) return "engines";
        if (o.Kind != SpaceOrderKind.Attack) return o.Points.IsDefaultOrEmpty ? "nowhere" : null;
        if (o.Target < 0 || o.Target >= _ships.Length) return "gone";
        return _ships[o.Target].Side == _ships[o.Ship].Side ? "friend" : null;
    }

    private PlanRequest Request(SpaceShip s, SpaceOrder o)
    {
        var movers = new List<Mover>();
        foreach (var x in _ships) if (x != s) movers.Add(AsSeenBy(s, x));
        return new PlanRequest(s.Class, s.EngineHits, s.M, s.B, Tick - 1, o.Points.IsDefault ? Array.Empty<(long, long)>() : o.Points)
        {
            Facing = o.Facing, Astern = o.Kind == SpaceOrderKind.Back ? true : null, Movers = movers,
        };
    }

    private Mover AsSeenBy(SpaceShip s, SpaceShip x) => x.Side == s.Side ? Mover.Known(x.Id, x.Class, x.M, x.EnginesOut ? null : x.Plan, Tick - 1)
        : Mover.Seen(x.Id, x.Class, x.M, x.Plan == null && !x.EnginesOut, Data.Params.PredictTicks);

    /// <summary>
    /// A seen enemy that moves has left the way it was taken to fly, and the plan now leads into its space: better a new plan now than the safe stop later.
    /// rule: m7-space-battle §7.6
    /// </summary>
    private bool WillMeet(SpaceShip s)
    {
        s.DodgeAt = Tick + LookTicks;
        var p = s.Plan!;
        int k = Tick - 1 - p.Start;
        foreach (var x in _ships)
        {
            if (x.Side == s.Side || x.M.Speed == 0 || Apart(s.M, x.M) < _apart + NearMm) continue;
            var o = AsSeenBy(s, x);
            for (int n = 0; n < Data.Params.PredictTicks && k + n < p.Frames.Length; n += 5)
                if (Apart(n == 0 ? s.M : p.Frames[k + n - 1].M, o.At(n)) < _apart) return true;
        }
        return false;
    }

    /// <summary>The plan ends beside the ordered place because somebody lay there, and that ship is leaving. rule: m7-space-battle §7.5</summary>
    private bool PlaceIsFree(SpaceShip s)
    {
        if (s.Order is not { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back } o) return false;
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
        if (s.Order!.Kind == SpaceOrderKind.Attack) { MakePlan(s, PlanReason.Blocked); return; }
        var p = _planner.Make(Request(s, s.Order));
        if (p == null || p.Bold) return;
        s.Plan = p; PlansByKind[(int)p.Kind]++;
        Log?.Planned(this, s, p, PlanReason.Blocked);
    }

    // ---- attack. rule: m7-space-battle §10.3

    private void ThinkAttack(SpaceShip s)
    {
        s.LookAt = Tick + (s.Holding ? HoldThinkTicks : ThinkTicks);
        var t = _ships[s.Order!.Target];
        long d = Apart(s.M, t.M);
        if (s.Plan == null)
        {
            // at rest: a bow-on ship is content anywhere between too near and too far; too far is half way from good range to its longest reach
            if (s.Class.SideOn || d > (s.Class.GoodRangeMm + (long)s.Class.LongReachMm) / 2 || d < _attacks.BackOffMm(s.Class)) MakePlan(s, PlanReason.Target);
            return;
        }
        if (!s.Class.SideOn && d < _attacks.BackOffMm(s.Class)) { if (!s.BackingOff) MakePlan(s, PlanReason.Target); return; }
        if (s.Approaching)
        {
            if (_attacks.Near(s.Class, d)) { MakePlan(s, PlanReason.Target); return; }
        }
        else if (s.Class.SideOn && !s.Holding)
        {
            // a glide that has begun is not touched until the target is behind and out of reach
            if (d <= s.Class.LongReachMm && Tick - s.Plan.Start - 1 > s.Plan.LastBurn) s.Passing = true;
            if (s.Passing)
            {
                // unless the target comes so near that the two would meet
                if (AttackFlights.Over(s.Class, s.M, t.M) || AttackFlights.Nearest(s.M, t.M) < _attacks.PassMm(s.Class) * TooNearPercent / 100) MakePlan(s, PlanReason.Target);
                return;
            }
        }
        var e = s.Expected!.At(Tick - 1 - s.ExpectedFrom);
        // far away a small shift of the target does not matter yet
        if (Apart(e, t.M) <= Math.Max(Data.Params.ReplanTargetM * 1000L, d / 10)) return;
        // a bow-on ship that has come within its range brakes here, nose on the target, and does not run after a better place
        if (!s.Class.SideOn && d <= s.Class.GoodRangeMm)
        {
            if (!s.B.Main || s.B.MainTicks >= Data.Params.MinBurnTicks) { s.Plan = null; Log?.PlanDone(this, s); }
        }
        else MakePlan(s, PlanReason.Target);
    }

    private Plan? AttackPlan(SpaceShip s)
    {
        var t = _ships[s.Order!.Target];
        var q = Request(s, s.Order);
        var target = q.Movers.First(m => m.Id == t.Id);
        s.Expected = target; s.ExpectedFrom = Tick - 1; s.Passing = s.Holding = s.BackingOff = s.Approaching = false;
        if (s.Class.SideOn)
        {
            if (!_attacks.Near(s.Class, Apart(s.M, t.M)))
            {
                s.Approaching = true;
                return _attacks.Hold(q, target, s.Class.LongReachMm);
            }
            var pass = _attacks.Pass(q, target, ref s.PassSide);
            if (pass != null) return pass;
            s.Holding = true;
            return _attacks.Hold(q, target, _attacks.PassMm(s.Class));
        }
        if (Apart(s.M, t.M) >= _attacks.BackOffMm(s.Class)) return _attacks.Hold(q, target, _attacks.HoldMm(s.Class));
        s.BackingOff = true;
        return _attacks.BackOff(q, target);
    }

    /// <summary>
    /// Where a free nose points: the strong side to the attack target, else to the nearest enemy, within 125% of its longest reach; the nearer flank for a
    /// side-on ship. Null when there is no threat. rule: m7-space-battle §10.4
    /// </summary>
    private int? ThreatNose(SpaceShip s)
    {
        long best = s.Class.LongReachMm * (long)Data.Params.ThreatPercent / 100 + 1;
        var t = s.Order?.Kind == SpaceOrderKind.Attack ? _ships[s.Order.Target] : null;
        if (t != null && Apart(s.M, t.M) >= best) t = null;
        if (t == null)
        {
            foreach (var x in _ships)
                if (x.Side != s.Side && Apart(s.M, x.M) is var d && d < best) { best = d; t = x; }
        }
        if (t == null) return null;
        int to = SpaceMath.Direction(t.M.Xmm - s.M.Xmm, t.M.Ymm - s.M.Ymm);
        if (!s.Class.SideOn) return to;
        int port = SpaceMath.Wrap((long)to + SpaceMath.QuarterTurn), starboard = SpaceMath.Wrap((long)to - SpaceMath.QuarterTurn); // the nose with the target on that side
        return Math.Abs(SpaceMath.Delta(s.M.H, port)) <= Math.Abs(SpaceMath.Delta(s.M.H, starboard)) ? port : starboard;
    }

    private void MakePlan(SpaceShip s, PlanReason why)
    {
        var p = s.Order == null ? null : s.Order.Kind == SpaceOrderKind.Attack ? AttackPlan(s) : _planner.Make(Request(s, s.Order));
        s.Plan = p;
        s.RetryAt = p == null && s.Order != null ? Tick + Data.Params.RetryTicks : -1; // rule: m7-space-battle §7.6
        if (p != null) { PlansByKind[(int)p.Kind]++; Log?.Planned(this, s, p, why); }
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
            int by = Blocker(i, step, next);
            if (by == -1) { FreeNose(s, p, k, ref step); next[i] = step; thrust[i] = p.Frames[k].T; burn[i] = p.Burners[k]; continue; }
            s.HeldBy = by == i ? -1 : by; s.TimesHeld++;
            s.Plan = null;
            s.RetryAt = Tick + Data.Params.RetryTicks; // rule: m7-space-battle §6.4, §7.6
        }
        StopDead(next, thrust);
        for (int i = 0; i < n; i++) { var s = _ships[i]; s.M = next[i]; s.Thrust = thrust[i]; s.B = burn[i]; }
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
            if (j == i) continue;
            var o = _ships[j];
            long other = o.EnginesOut ? next[j].Speed * DriftLookTicks / 1000 : Flight.Slide(o.Class, next[j].Speed);
            if (Apart(step, next[j]) - slide - other > _apart) continue; // too far apart to meet
            if (!Together(c, step, o, next[j])) return j;
        }
        return -1;
    }

    private bool Together(SpaceClass c, in Motion m, SpaceShip o, in Motion n)
    {
        if (!o.EnginesOut) return Planner.Together(c, m, o.Class, n, _apart);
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
            if (_ships[i].EnginesOut && next[i].Speed > 0 && !Inside(_ships[i].Class, next[i])) Dead(i);
        for (bool again = true; again;)
        {
            again = false;
            for (int i = 0; i < next.Length; i++)
                for (int j = i + 1; j < next.Length; j++)
                    if (Apart(next[i], next[j]) < _apart && (next[i].Speed > 0 || next[j].Speed > 0)) { Dead(i); Dead(j); again = true; }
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

    /// <summary>A number that is the same exactly when everything that decides the future is the same (FNV-1a). rule: m7-space-battle §17.1</summary>
    public ulong StateHash()
    {
        ulong h = 14695981039346656037UL;
        void Add(long v) { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (8 * i)); h = unchecked(h * 1099511628211UL); } }
        Add(Tick);
        foreach (var s in _ships)
        {
            Add(s.M.X); Add(s.M.Y); Add(s.M.VX); Add(s.M.VY); Add(s.M.H); Add(s.M.W);
            Add(s.EngineHits); Add(s.RetryAt); Add(s.Plan?.Arrive ?? -1); Add(s.LookAt); Add(s.DodgeAt); Add((s.BackingOff ? 1 : 0) + (s.Passing ? 2 : 0) + (s.Holding ? 4 : 0) + (s.Approaching ? 8 : 0));
            Add(s.B.Main ? s.B.Back ? 2 : 1 : 0); Add(s.B.Jets ? 1 : 0); Add(Math.Min(s.B.MainTicks, 1000)); Add(Math.Min(s.B.JetTicks, 1000));
        }
        Add(_rng.Draws);
        return h;
    }
}
