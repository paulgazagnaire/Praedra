using System.Collections.Immutable;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

/// <summary>Launch and Recall are for a carrier (all of its squadrons) or for one squadron. rule: m7-space-battle §8, §14.5</summary>
public enum SpaceOrderKind { Move, Back, Stop, Attack, Escort, Behaviour, Retreat, Field, Launch, Recall, LetGo }

/// <summary>What a ship does by itself. rule: m7-space-battle §9</summary>
public enum SpaceBehaviour { Defensive, Aggressive, Passive }

/// <summary>An order to one ship or squadron. Places in millimetres, facing in millionths of a degree. rule: m7-space-battle §8</summary>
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
    /// <summary>Escort: only until the shield of this enemy is down, then the ship attacks it; -1 = for good. rule: m7-space-battle §19.6 (order 121)</summary>
    public int Until { get; init; } = -1;
    /// <summary>Attack: while the target's shield is up a ship that can do nothing to it covers the biggest friend that attacks it too. rule: m7-space-battle §19.6 (order 121)</summary>
    public bool Covers { get; init; }
    public SpaceBehaviour Behaviour { get; init; }
    /// <summary>Field: how the generator is to be set. rule: m7-space-battle §21.2</summary>
    public FieldSwitch Switch { get; init; }
    /// <summary>Attack: how it goes about it. rule: m7-space-battle §22, §23</summary>
    public AttackManner Manner { get; init; }
    /// <summary>Move: to this contact of its side, wherever that goes; 0 = none. Its places are where the contact was when the way was laid out last. rule: m7-space-battle §24.4</summary>
    public int Contact { get; init; }
    /// <summary>Attack: also on an enemy that is out of sight, as long as its side has a mark of where it was seen last. <see cref="SpaceBattle.Hunt"/> makes these orders. rule: m7-space-battle §35</summary>
    public bool Hunts { get; init; }
    /// <summary>A hunt that has found nobody at the mark and goes on to a "?" near it, which may be the hunted one, its <see cref="Target"/>. The core makes these orders by itself. rule: m7-space-battle §35.5</summary>
    public bool HuntsOn => Kind == SpaceOrderKind.Move && Contact > 0 && Target >= 0;
    /// <summary>Move, and an attack that hunts: no faster than this, millimetres a tick (100 = 1 m/s); 0 = as fast as it can. JoinPace: the same on the way to the first of its places. rule: m7-space-battle §25.3</summary>
    public int Pace { get; init; }
    public int JoinPace { get; init; }
    /// <summary>Move: it flies in a formation, and this ship leads it (its own number: it is the leader); -1 = it does not. <see cref="Formation"/> makes these orders. rule: m7-space-battle §25</summary>
    public int Leader { get; init; } = -1;
    /// <summary>In a formation: who sets out first, 1, 2, 3 ...; whoever comes later lays its way out clear of the ones before it, whatever their size. 0 = no turn. rule: m7-space-battle §25.3</summary>
    public int Turn { get; init; }
    /// <summary>It leads to places: Move, Back and Retreat.</summary>
    internal bool Goes => Kind is SpaceOrderKind.Move or SpaceOrderKind.Back or SpaceOrderKind.Retreat;
    /// <summary>The preview of this order that was on the screen: the ship flies what it shows. rule: m7-space-battle §17.3</summary>
    public SpacePreview? Shown { get; init; }
    /// <summary>Move: its last place is outside this berth beside a rock, and from there the ship goes in. The core works it out. rule: m7-space-battle §6.2 (order 216)</summary>
    public Berth? Berth { get; internal init; }

    public static SpaceOrder Move(int ship, params (long X, long Y)[] points) => new(ship, SpaceOrderKind.Move) { Points = points.ToImmutableArray() };
    /// <summary>To this contact, and at it as soon as it is seen what it is. rule: m7-space-battle §24.4</summary>
    public static SpaceOrder Towards(int ship, int contact, AttackManner manner = AttackManner.Close) => new(ship, SpaceOrderKind.Move) { Contact = contact, Manner = manner };
    public static SpaceOrder Back(int ship, long x, long y) => new(ship, SpaceOrderKind.Back) { Points = ImmutableArray.Create((x, y)) };
    public static SpaceOrder Attack(int ship, int target, AttackManner manner = AttackManner.Close) => new(ship, SpaceOrderKind.Attack) { Target = target, Manner = manner };
    /// <summary>An attack that takes hold of its target. rule: m7-space-battle §22</summary>
    public static SpaceOrder Hold(int ship, int target) => Attack(ship, target, AttackManner.Hold);
    public static SpaceOrder Stop(int ship) => new(ship, SpaceOrderKind.Stop);
    public static SpaceOrder Escort(int ship, int friend, int bearing = 0) => new(ship, SpaceOrderKind.Escort) { Target = friend, Bearing = bearing };
    /// <summary>Beside this friend until that enemy's shield is down, and then at that enemy. rule: m7-space-battle §19.6 (order 121)</summary>
    public static SpaceOrder Cover(int ship, int friend, int until, int bearing = 0) => Escort(ship, friend, bearing) with { Until = until };
    /// <summary>Through these places, or straight on, to the edge of the field, and off it 15 s later. rule: m7-space-battle §19.1</summary>
    public static SpaceOrder Retreat(int ship, params (long X, long Y)[] points) => new(ship, SpaceOrderKind.Retreat) { Points = points.ToImmutableArray() };
    /// <summary>Sets the field generator; the ship keeps the order it has. rule: m7-space-battle §21.2</summary>
    public static SpaceOrder Field(int ship, FieldSwitch to) => new(ship, SpaceOrderKind.Field) { Switch = to };
    public static SpaceOrder Behave(int ship, SpaceBehaviour how) => new(ship, SpaceOrderKind.Behaviour) { Behaviour = how };
    /// <summary>Out with the squadrons of this carrier, or with this one. rule: m7-space-battle §14.3, §14.5</summary>
    public static SpaceOrder Launch(int unit) => new(unit, SpaceOrderKind.Launch);
    /// <summary>Home with the squadrons of this carrier, or with this one. rule: m7-space-battle §14.3, §14.5</summary>
    public static SpaceOrder Recall(int unit) => new(unit, SpaceOrderKind.Recall);
    /// <summary>The side of this ship lets the others go, who all run: the battle is over. rule: m7-space-battle §19.11</summary>
    public static SpaceOrder LetGo(int ship) => new(ship, SpaceOrderKind.LetGo);
}

/// <summary>Why a ship got a new plan; Onward: the next stretch of a long list of waypoints. rule: m7-space-battle §7.6, §16.5</summary>
public enum PlanReason { Order, Target, Blocked, Engines, Onward }

/// <summary>What a ship remembers of its attack from one plan to the next. A new order starts with an empty one. rule: m7-space-battle §10.3</summary>
internal struct AttackState
{
    public bool Approaching, BackingOff, Holding; // still far off; backs off; no way round is free, it goes to a place instead
    public bool Leaves;           // it was in a cloud that its target is not in, and flies to a place outside. rule: m7-space-battle §10.9
    public bool Pressing;         // bow on and in range: presses on, or backs away, with the nose on the target
    public int PassSide;          // has the target to starboard (+1) or to port (-1)
    public int Flow;              // the way round that a friend at the same target already flies, 0 = none
    public Mover? Expected;       // where the plan takes the target to be, from tick ExpectedFrom on
    public int ExpectedFrom;
    public Mover? Threat;         // escort: the enemy that decides on which side of the friend the place is
    public Post Post;             // escort, and a small ship behind its target: the place the plan flies to
    public readonly bool Fights => Threat != null || Post.Kind is PostKind.Astern or PostKind.Waiting; // the flight is laid out for a fight: not so far ahead
    public bool Lost;             // the target is out of sight: the ship goes to (LastX, LastY). rule: m7-space-battle §10.5
    public long LastX, LastY;
    public int UnseenSince;       // out of sight since this tick, 0 = in sight
    public int GiveUpAt;          // it has arrived there and gives up in this tick; 0 = not there yet
}

/// <summary>One ship in the battle, for reading.</summary>
public sealed partial class SpaceShip
{
    internal Motion M;
    internal long WasVX, WasVY;     // its speed in the tick before: a squadron sees that it brakes, and so does a big ship that attacks it. rule: m7-space-battle §7.5, §14.2
    internal Burners B = Burners.Dark;
    internal Plan? Waits;           // the slow flight it is on while it finds no way. rule: m7-space-battle §10.6
    internal SpaceOrder? Order;
    internal bool Waiting;          // it is after an armoured ship whose shield is up, and waits out of reach until that has fallen. rule: m7-space-battle §19.6
    internal int Leg, PlannedTo;    // of the order's waypoints: the next one to pass, and the one its plan flies to, -1 = its plan is not of this order yet. rule: m7-space-battle §7.7
    internal int? WaitsFor;         // it cannot move at all: the ship in its way, -1 = a rock or the edge. rule: m7-space-battle §7.9
    internal int RetryAt = -1;
    internal int OnwardAt;          // it looks for the way on from its plan's end in this tick at the earliest. rule: m7-space-battle §7.7
    internal int Threat = -1, ThreatSince = -1_000; // escort: the enemy it looks to, and since when. rule: m7-space-battle §8 (Escort)
    internal int NoWaySince = -1;   // since when it has found no way under way. rule: m7-space-battle §10.6
    internal int YieldsTo = -1, YieldsUntil; // it clears the way of this friend, until then at most. rule: m7-space-battle §10.8
    internal bool FoeMet;           // since its order an enemy has made it lay out its way anew. rule: m7-space-battle §7.5
    internal int MetBy = -1, MetAt; // the ship that held it up last, and when. rule: m7-space-battle §10.8
    internal bool OtherStops;       // it found no room to clear the way beside the other one's flight: that one has to brake for it. rule: m7-space-battle §10.8
    internal int? LiesAs;           // the nose it will have at its place, once its hull and a friend's came to lie over one another there: it looks for a place for that nose. rule: m7-space-battle §7.5
    internal int LieAt;             // and not before this it looks again
    internal int ShownTill;         // the way that was on the screen when its order was given is flown until then, whatever it finds. rule: m7-space-battle §7.8
    internal int ShutBy = -1;       // a ship that lies still shuts off its way: it goes up to it and waits there. rule: m7-space-battle §7.5
    internal int WatchNose = -1, WatchSince = -1; // at rest: the heading to which it turns for an enemy far off, -1 = none; since when its strong side has been well off that enemy. rule: m7-space-battle §10.4
    internal int StuckSince = -1, BoxedUntil; // it wants to go somewhere and has hardly moved since then; until then nobody asks it to make way, it found no room. rule: m7-space-battle §10.8
    internal int DodgeAt;           // the next tick its plan is held against where the enemies fly
    internal int LookAt;            // attack: the next tick it thinks about its flight
    internal int ShownAt = -1_000;  // since when it flies a way that was shown under the pointer. rule: m7-space-battle §10.11
    internal int TurnedAt = -1_000; // when it last took a way that turns it about. rule: m7-space-battle §10.12
    internal int MeetsAt;           // its way leads into somebody at this tick, and it looks for another one; 0 = nothing of the kind. rule: m7-space-battle §10.12
    internal int WarnedAt = -1_000; // when it last saw somebody in its way. rule: m7-space-battle §10.12
    internal SpaceOrder? PlanFor;   // the order for which its way was laid out. rule: m7-space-battle §10.12
    internal int SideAt = -1_000;   // since when it has had its target on this side. rule: m7-space-battle §10.11
    internal AttackState Attack;
    internal Search? Search;        // the work on its next flight, when it is not done yet
    internal int ToldAt = -1;       // the tick after which it got its order, and
    internal SpaceBattle.Mate? Errand; // what several big ships that got it together have in common; null: nothing of the kind. rule: m7-space-battle §7.11
    internal List<(long X, long Y)>? Track; // where it has flown since: from where it set out, a place every five seconds. rule: m7-space-battle §7.11
    internal int LastTurn = -1;     // the tick in which it was last its turn with that. rule: m7-space-battle §7.4 (The work is shared out)

    internal Plan? Cleared;         // the way it has last asked its smaller friends to clear. rule: m7-space-battle §7.10
    internal ImmutableArray<int> NotAsked = ImmutableArray<int>.Empty; // big friends in that way that it asks when it has done looking for a better one. rule: m7-space-battle §7.10
    internal bool OwnWill;          // the order is the ship's own: an aggressive ship picks its targets. rule: m7-space-battle §9
    internal int GhostAt, BiggerAt; // not before this tick does it leave a target of its own again, for one it sees, and for a big one. rule: m7-space-battle §9 (order 147)
    internal int Meant = -1;        // the enemy that the player's contact turned out to be: his order, although the ship took it. rule: m7-space-battle §24.4
    internal int Hunted = -1, HuntedTill; // the enemy that it was sent to hunt and that was not at its mark, and until when it goes at that one first. rule: m7-space-battle §35.5
    internal int Covered = -1, CoveredTill; // the enemy that it was to cover its big friend against, whom the hunt did not find, and until when it does so again at his mere sight. rule: m7-space-battle §35.5 (QA-267)
    public bool FightsOn { get; internal set; } // it had an attack or escort order that ended by itself: it goes on fighting until it is told something else. rule: m7-space-battle §9
    internal bool Returned;         // it has fought, found nobody it could hurt and went back to a big friend: it escorts that one, and strikes from there. rule: m7-space-battle §9
    internal int? Guarded;          // it escorted a friend that is gone, on this bearing: the next big friend gets the escort. rule: m7-space-battle §9
    /// <summary>So many ticks without a break it has stood at the place that the battle is about. rule: m7-space-battle §31.9</summary>
    public int Holds { get; private set; }
    /// <summary>The longest it has stood there: for the card at the end, no rule reads it.</summary>
    public int Stood { get; private set; }
    internal void Holding(int ticks) { Holds = ticks; Stood = Math.Max(Stood, ticks); }
    internal bool Told;             // it was told to stop: an aggressive ship then waits for a new order
    internal int Struck = -1;       // engine hits from the next tick on, -1 = no change
    /// <summary>A ship an escort is about: since when its drive shines, by the order to leave (-1: it does not), and for how many ticks the others saw it by that light alone. For the card of a lost battle: no rule reads it. rule: m7-space-battle §31.7</summary>
    public int LitAt { get; internal set; } = -1; public int LitSeen { get; internal set; }
    internal int ShownUntil = -1, FiredUntil = -1; // both sides see it until then: held back by an unseen ship; fired. rule: m7-space-battle §6.5, §13.5
    internal int LastHit = int.MinValue / 2, LostHullAt = int.MinValue / 2;
    internal int Soon, SoonAt = int.MinValue / 2; // it was held back by an enemy then, and looked for a way again so many ticks later. rule: m7-space-battle §7.6 (order 174)
    /// <summary>Passive, and told so under fire: no hit ends that. rule: m7-space-battle §24.7</summary>
    internal bool StaysQuiet;
    internal int LastWound, Wound;  // where a shell went into its hull, in thousandths of its length ahead of the middle: the last one, and the one that took it below two thirds. rule: m7-space-battle §33.5
    internal bool Torn;             // that one has come
    internal Motion Rest;           // where it comes to rest when it is destroyed. rule: m7-space-battle §33.5
    internal Motion Hulk;           // where its hulk glides now, and the tick in which it breaks in two: until then it stops shells. rule: m7-space-battle §12.15
    internal int HulkTill = -1;
    internal bool Burns(int tick) => tick < HulkTill;
    internal long EngineBite;       // CIWS damage at its engines since the last engine hit from it. rule: m7-space-battle §12.10
    internal long HullSinceRoll;    // hull lost since the last roll for a system. rule: m7-space-battle §12.8
    internal GunState[] Guns = Array.Empty<GunState>();
    internal TurretState[] Turrets = Array.Empty<TurretState>();
    internal readonly int[] Systems = new int[Enum.GetValues<SpaceSystem>().Length];
    // of the tick that is running
    internal long ShieldLost, HullLost;
    internal int HurtBy = -1;       // who did the last damage to it
    internal int LastBy = -1;
    /// <summary>Alone in its dock it gave up: it is destroyed, and no shell did it. rule: m7-space-battle §31.8</summary>
    public bool GaveUp { get; internal set; }
    internal int AloneTicks; internal bool Pressed; // in its dock, the last of its side: so long an armed enemy has had it in reach, and whether one has now. rule: m7-space-battle §31.8
    internal int[] OverIt = Array.Empty<int>(); internal int OverAt = -1; // who lies over or under it, and when that was asked. rule: m7-space-battle §12.15
    internal int FriendAhead = -1, HeldAt = -1_000, SilentSince = -1; // the friend that stands before half of its turrets, the last tick in which one of them had to wait, and since when half of them do. rule: m7-space-battle §11.9
    internal SquadronState? Squadron; // only a squadron has it. rule: m7-space-battle §14
    /// <summary>A squadron: the ship it belongs to, or -1; a ship: -1. rule: m7-space-battle §14.3</summary>
    public int Carrier => Squadron?.Carrier ?? -1;
    internal int BayFreeAt;         // a carrier: the next squadron comes out in this tick at the earliest. rule: m7-space-battle §14.3

    public required int Id { get; init; }
    public required SpaceClass Class { get; init; }
    public int Side => Class.Side;
    public Motion Motion => M;
    public Thrust Thrust { get; internal set; }
    public Plan? CurrentPlan => Plan;
    public SpaceOrder? CurrentOrder => Order;
    /// <summary>It is no longer in the battle.</summary>
    /// <summary>It is not on the field any more: destroyed, or left.</summary>
    public bool Gone { get; internal set; }
    /// <summary>It is not on the field yet: it waits in the Deep until there is room for it, and so do the squadrons aboard. rule: m7-space-battle §32</summary>
    public bool InDeep { get; internal set; }
    /// <summary>The sides that saw it go, as bits. rule: m7-space-battle §28.4</summary>
    internal int GoneFor;
    public bool Left { get; internal set; }
    internal bool GotAway;          // its side had lost, and it was still there
    /// <summary>rule: m7-space-battle §19.5</summary>
    public ShipFate Fate => InDeep ? ShipFate.Waiting : Left ? ShipFate.Left : Gone ? ShipFate.Destroyed : GotAway ? ShipFate.GotAway : ShipFate.OnField;
    /// <summary>The ship or squadron whose shell destroyed it, or -1. It says so whoever saw it: for the account of a battle that is over.</summary>
    public int DestroyedBy => Fate == ShipFate.Destroyed ? LastBy : -1;
    internal bool Leaving;          // both sides may know that it wants to leave. rule: m7-space-battle §19.4
    internal int MovedAt;           // when it last moved faster than a crawl
    internal int WarmAt;            // the tick in which its shield is warm; 0 = it is; -1 = it is cold until the ship fights. rule: m7-space-battle §12.12
    internal bool ShieldUp = true;  // what has been told of its shield. rule: m7-space-battle §12.12
    internal int JumpAt = -1;       // its jump drive counts down: the tick in which it is gone. rule: m7-space-battle §19.2
    internal bool HotRun;           // it has come to the edge while its jump drive was hot, and flies on along it until it is gone. rule: m7-pursuit §C12
    internal int TurnsIn = -1;       // on its way to the edge it turns in since this tick, to come to it along the edge and not head-on (a small one: since it last flew along the edge); -1: it does not. rule: m7-pursuit §C12
    /// <summary>It is on the field: not a squadron aboard its carrier. rule: m7-space-battle §14.3</summary>
    public bool Out => !Gone && Squadron is not { Home: true };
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

    /// <summary>The way shown last, in a preview for another place. rule: m7-space-battle §7.10</summary>
    internal Hint? Hint { get; set; }

    /// <summary>The ship of a preview: it is not in the battle, and nobody hears of it. rule: m7-space-battle §17.3</summary>
    internal bool OnlyShown { get; private set; }
    /// <summary>The ways it has found lately among many rocks. rule: m7-space-battle §7.4 (The work is shared out)</summary>
    internal WaysLately? Lately;
    internal SpaceShip Copy() { var s = (SpaceShip)MemberwiseClone(); s.OnlyShown = true; s.CaughtBy = -1; if (s.Berth is { } b) { s.M = b.Out; s.Berth = null; s.BerthFor = null; s.Plan = null; } s.Lately = Lately?.Copy(); return s; } // a held ship shows the way it takes when it is free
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
    private const int LieTicks = 50;       // so long a ship keeps to a place that it chose because its hull lay over a friend's
    private const int LookTicks = 10, DodgeTicks = 50; // how often a plan is held against where the seen enemies fly now; the least time between two dodges
    private const long NearMm = 200_000;  // nearer than this a dodge comes too late
    private const long BetterPlaceMm = 100_000; // a place beside the ordered one is given up for one at least this much nearer to it
    private const int ThinkTicks = 10; // an attack looks at its flight once a second. rule: m7-space-battle §7.6
    private const int ClosedInPercent = 85, FarOffPercent = 115; // of the reach of its guns: so near a small ship stops flying straight at a target that is faster, and so far off one that is slower begins it. rule: m7-space-battle §10.7
    private const int RunsPercent = 60;    // of the small ship's top speed: an armoured target that flies faster cannot be held at its stern. rule: m7-space-battle §10.7
    private const int SmallRetryTicks = 2; // a small ship that an enemy held back looks for a way again so soon. rule: m7-space-battle §7.6 (order 174)
    /// <summary>How far ahead a ship without engines is looked at. rule: m7-space-battle §6.3</summary>
    private const int DriftLookTicks = 600;
    private const int PressedTicks = 150;  // an attacker that a rock beside it holds back waits only so long until it turns on the spot. rule: m7-space-battle §10.6
    private const int ForShield = -2;           // what a small ship waits for that waits out of reach. rule: m7-space-battle §19.6
    private const int EscortOnTicks = 150;      // an escort's flight is laid out on when no more than this is left of it
    private const int WaitOffShare = 4;          // from far away one that waits need not know its place to the metre: a quarter of the way there. rule: m7-space-battle §10.12
    private const long EscortOffMm = 500_000;   // or when its place is this far from where it was expected. rule: m7-space-battle §8 (Escort)
    private const int ThreatTicks = 250, ThreatNearerPercent = 70; // an escort looks to another enemy after so long at the earliest, and when it is this much nearer. rule: m7-space-battle §8 (Escort)
    private const int StuckTicks = 30, CrawlPart = 20; // two friends hold each other up when both have flown slower than a twentieth of top speed for so long. rule: m7-space-battle §10.8
    private const int YieldSlant = 60 * SpaceMath.Degree; // it clears the way at most so far from straight aside
    private const int OffStep = 15 * SpaceMath.Degree, MostOff = 5; // it looks for a place beside a friend's flight in so many directions, and tries the soonest
    private const int LiesTicks = 20;        // a ship that turns on the spot looks again this often
    private const int LingerTicks = 50, SoonerTicks = 50; // how often a ship that waits or stops at every corner looks for a way that is so much sooner. rule: m7-space-battle §7.5
    private const int AllAtOnce = 8;         // up to so many ships on the field all searches go on in every tick. rule: m7-space-battle §7.4
    private const int BigShare = 2;          // with more of them a side has so much less than its share. rule: m7-space-battle §7.4
    private const int FriendTicks = 5;       // an escort waits so long at most for the new way of its friend
    private const int AnswerTicks = 1; // an order that has found no way after this many ticks more brakes the ship: the first answer comes within 0.2 s. rule: m7-space-battle §7.9

    private readonly SpaceShip[] _ships;
    private readonly SpaceShip[] _units;    // the ships, then the squadrons: a unit's number is its place here. rule: m7-space-battle §14.1
    private readonly SpaceShip[] _fighters;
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
    /// <summary>The squadrons, aboard or outside; the first has the number that comes after the last ship's. rule: m7-space-battle §14.1</summary>
    public IReadOnlyList<SpaceShip> Fighters => _fighters;
    public long PlanTrials => _planner.Trials;
    public long PlanSteps => _planner.Steps;
    /// <summary>Plans made, by how far down the list the planner had to go. rule: m7-space-battle §7.4</summary>
    public IReadOnlyList<int> PlansByKind => _plansByKind;
    private readonly int[] _plansByKind = new int[Enum.GetValues<PlanKind>().Length];
    /// <summary>The log of the battle, when one is kept. rule: m7-space-battle §16</summary>
    public SpaceLog? Log { get; init; }
    /// <summary>What it takes to fight this battle again; to be read and written between two steps, on the thread that calls <see cref="Step"/>. rule: m7-space-battle §16.12</summary>
    public SpaceRecord Record { get; }

    private SpaceBattle(SpaceScene scene, SpaceData data, ulong seed)
    {
        Scene = scene; Data = data; Seed = seed;
        _planner = new Planner(scene, data.Params);
        _attacks = new AttackFlights(_planner, scene, data.Params);
        _helm = new FighterHelm(scene, data.Params);
        _rng = new GameRng(seed);
        _apart = data.Params.ClearSpaceM * 1000L;
        Sight = new Sight(scene, data.Params);
        _ships = scene.Ships.Select((s, i) => Whole(i, data[s.Class], new Motion { X = s.X * 1000, Y = s.Y * 1000, H = s.Heading })).ToArray();
        _bigPairs = data.Params.InsideTicks >= 0 && _ships.GroupBy(s => s.Side).Any(side => side.Count(s => !s.Class.Small) > 1);
        _overSince = new int[_bigPairs ? _ships.Length * _ships.Length : 0];
        _insideAt = new int[_ships.Length];
        _instead = new SpaceShip?[_ships.Length];
        for (int i = 0; i < _ships.Length; i++)
        {
            if (scene.Ships[i].FullSpeed) Flight.Start(_ships[i].Class, ref _ships[i].M);
            Hurt(_ships[i], scene.Ships[i]);
            _ships[i].InDeep = _ships[i].Gone = scene.Ships[i].Waits;
            if (scene.ComesCold(_ships[i].Side, data.Params)) { _ships[i].WarmAt = -1; _ships[i].Shield = _ships[i].Shield * data.Params.ColdShieldPercent / 100; }
            _ships[i].ShieldUp = _ships[i].Shield > (Cold(_ships[i]) ? _ships[i].Class.ShieldMilli * ColdUpPercent / 100 : 0);
            if (!scene.Ships[i].Waits && data.Params.BerthGapM >= 0 && _ships[i].Side == scene.Places && !Clear(scene, _ships[i].Class, _ships[i].M)) _ships[i].Berth = scene.BerthAt(_ships[i].Class, scene.Ships[i].X, scene.Ships[i].Y, scene.Ships[i].Heading, data.Params.BerthGapM * 1000L);
        }
        if (NoStart(scene, data) is { } why) throw new ArgumentException(why);
        _fighters = Muster(scene, data);
        _units = _ships.Concat(_fighters).ToArray();
        Record = SpaceRecord.Of(this);
        for (int i = 0; i < _ships.Length; i++) if (scene.Ships[i].Escorts >= 0) _inbox.Add(SpaceOrder.Escort(i, scene.Ships[i].Escorts, scene.Ships[i].Bearing));
    }

    /// <summary>Why the ships of a scene cannot start where they stand; null when they can. rule: m7-space-battle §2.3</summary>
    internal static string? NoStart(SpaceScene scene, SpaceData data)
    {
        var at = new Motion[scene.Ships.Length];
        for (int i = 0; i < at.Length; i++)
        {
            var c = data[scene.Ships[i].Class];
            at[i] = new Motion { X = scene.Ships[i].X * 1000, Y = scene.Ships[i].Y * 1000, H = scene.Ships[i].Heading };
            if (scene.Ships[i].FullSpeed) Flight.Start(c, ref at[i]);
            if (scene.Ships[i].Waits) continue;
            if (!Clear(scene, c, at[i]) && (data.Params.BerthGapM < 0 || c.Side != scene.Places || at[i].Speed > 0 || scene.BerthAt(c, scene.Ships[i].X, scene.Ships[i].Y, at[i].H, data.Params.BerthGapM * 1000L) == null)) return $"Ship {i} starts in a rock's room or off the field.";
            for (int j = 0; j < i; j++) if (!scene.Ships[j].Waits && Apart(at[i], at[j]) < data.Params.ClearMm(c, data[scene.Ships[j].Class]) && !SideBySide(i, j)) return $"Ships {j} and {i} start inside each other's clear space.";
        }
        return null;

        // where a person put them: hull beside hull. rule: m7-space-battle §26.2 (order 216)
        bool SideBySide(int i, int j) => data.Params is { BerthGapM: >= 0, HullGapM: >= 0 } p && data[scene.Ships[i].Class] is var a && data[scene.Ships[j].Class] is var b && a.Side == b.Side && a.Side == scene.Places && at[i].Speed == 0 && at[j].Speed == 0
            && new Hulls(a, at[i].H, b, at[j].H).Air(at[i].Xmm - at[j].Xmm, at[i].Ymm - at[j].Ymm) >= p.HullGapM * 1000L;
    }

    /// <summary>A ship as it goes into the battle.</summary>
    private static SpaceShip Whole(int id, SpaceClass c, in Motion m) => new()
    {
        Id = id, Class = c, M = m, Hull = c.HullMilli, Shield = c.ShieldMilli,
        Guns = c.Batteries.Select(_ => new GunState()).ToArray(), Turrets = c.Turrets.Select(_ => TurretState.Idle).ToArray(),
    };

    /// <param name="log">keeps the log of the whole battle</param>
    /// <param name="events">keeps the events for <see cref="DrainEvents"/></param>
    public static SpaceBattle Create(SpaceScene scene, SpaceData data, ulong seed, bool log = false, bool events = false)
    {
        var b = new SpaceBattle(scene, data, seed) { Log = log ? new SpaceLog() : null, _keepEvents = events };
        b.Embark();
        // whoever came to stop these ships keeps everybody here from the first tick on. rule: m7-space-battle §31.7
        if (scene.Task is { Kind: SpaceTaskKind.Escort } task) foreach (var s in b._ships) if (s.Class.HasField && s.Side != task.Side) s.FieldSwitch = FieldSwitch.On;
        b.Log?.Header(b);
        b.Look();
        b.CloseTick();
        return b;
    }

    /// <summary>Gives an order; it counts from the next tick. After the end there is none, and the order is not written down either. rule: m7-space-battle §8, §16.12</summary>
    public void Submit(SpaceOrder order)
    {
        if (Result != null) return;
        _inbox.Add(order); Record.Tell(Tick, order);
    }

    /// <summary>One order for several units, ships and squadrons mixed: each gets it as its own. An order to some squadrons of a wing splits it. rule: m7-space-battle §14.4, §14.5</summary>
    public void Submit(IEnumerable<int> units, SpaceOrder order) { foreach (int unit in units) Submit(order with { Ship = unit }); }

    /// <summary>Damages a ship's engines (up to 4 hits in all) from the next tick on, for tests. Nothing is ever repaired: fewer hits than it has change nothing. rule: m7-space-battle §4.8</summary>
    public void SetEngineHits(int ship, int hits) => _ships[ship].Struck = Math.Clamp(hits, _ships[ship].EngineHits, Flight.EnginesOut);

    /// <summary>One tick. rule: m7-space-battle §Tick order</summary>
    public void Step()
    {
        if (Result != null) return;
        Tick++;
        TakeOrders();
        foreach (var s in _ships)
            if (s.Plan != s.Cleared) { s.Cleared = s.Plan; s.NotAsked = ClearTheWay(s, _ships); }
            else if (!s.NotAsked.IsEmpty) s.NotAsked = ClearTheWay(s, s.NotAsked.Select(i => _ships[i]));
        foreach (var s in _ships)
        {
            if (s.Gone) continue;
            MindTarget(s);
            if (s.Berth == null && s.Order is { Berth: not null }) GoesAlongside(s);
            if (s.Berth != null) { MindBerth(s); if (s.Berth != null) continue; }
            if (s.Adrift) continue;
            if (s.M.Speed * CrawlOf >= s.Class.TopSpeed) s.MovedAt = Tick;
            if (s.YieldsTo >= 0 && HasYielded(s))
            {
                // beside the way of one that is still coming it goes on only when it finds a way clear of that one's flight, and one that only goes back to where it lay waits until the other is past; a burn that has just begun is not cut short. rule: m7-space-battle §4.9
                if (GoesHome(s) && s.Plan != null && s.B.Main && s.B.MainTicks < Data.Params.MinBurnTicks) { }
                else if (!StillComes(s) && !(GoesHome(s) && PassesItsPlace(s))) { s.YieldsTo = -1; if (!IsHome(s)) MakePlan(s, PlanReason.Blocked); }
                else if (s.Search is not { OnlyClear: true } && Tick % LookTicks == 0 && !GoesHome(s)) { s.OtherStops = false; s.Search = _planner.Begin(Request(s, s.Order!), PlanReason.Blocked, onlyClear: true); }
            }
            else if (s.RetryAt >= 0 && Tick >= s.RetryAt) { int at = s.MeetsAt > Tick ? s.MeetsAt : 0; MakePlan(s, PlanReason.Blocked); s.MeetsAt = at; }
            else if (s.Search is { On: null }) continue;
            else if (Tick < s.ShownTill) continue;
            else if (s.Plan != null && Tick >= s.DodgeAt && WillMeet(s)) Dodge(s);
            else if (s.Plan != null && Tick >= _insideAt[s.Id] && WillLieInside(s)) Dodge(s, true);
            else if (s.Search != null) continue;
            else if (Tick % LookTicks == 0 && Tick >= s.LieAt && LiesOver(s) is { } nose)
            {
                (s.LiesAs, s.LieAt) = (nose, Tick + LieTicks);
                if (HasWay(s) && !s.Plan!.Bold) LookForPlace(s); else MakePlan(s, PlanReason.Blocked);
            }
            else if ((s.Plan != null || s.ShutBy >= 0) && Tick % LookTicks == 0 && PlaceIsFree(s))
            {
                // a clear way to the place beside it is not given up for one that counts on others to brake
                if (HasWay(s) && !s.Plan!.Bold) LookForPlace(s);
                else MakePlan(s, PlanReason.Blocked);
            }
            else if (s.ShutBy >= 0 && s.Plan == null && s.RetryAt < 0) { if (Tick % LookTicks == 0) AskForWay(s, s.ShutBy); }
            else if (Tick % LingerTicks == 0 && Lingers(s) && Tick - s.ShownAt >= LingerTicks && !AsShown(s)) LookForSooner(s); // the way that was shown is flown first. rule: m7-space-battle §10.11
            else if (Tick % LingerTicks == 0 && LingersAside(s))
            {
                s.Search = BeginYield(s, s.Order!, PlanReason.Blocked, onlyClear: true);
                s.Search.NotAfter = s.Plan!.Arrive - SoonerTicks;
            }
            else if (GoesOn(s)) LookOnward(s, false);
            else if (s.YieldsTo >= 0)
            {
                // it lies where it wanted to clear the way, but the other one has another way since
                if (s.Plan == null && s.Search == null && Tick % LookTicks == 0) MakePlan(s, PlanReason.Blocked);
            }
            else if (s.Order?.Kind == SpaceOrderKind.Attack && Tick >= s.LookAt && s.RetryAt < 0) ThinkAttack(s);
            else if (s.Order?.Kind == SpaceOrderKind.Escort && Tick >= s.LookAt && s.RetryAt < 0) ThinkEscort(s);
        }
        PlanAhead();
        KeepMoving();
        FlyAsOne();
        foreach (var s in _ships) KeepWatch(s);
        MoveAll();
        NoteHulls();
        FlyFighters();
        foreach (var s in _ships)
        {
            PassWaypoints(s); NoteTheWay(s);
            bool crawls = !s.Gone && !s.Adrift && (s.Plan != null || s.Search != null || s.RetryAt >= 0 || s.ShutBy >= 0) && s.M.Speed * CrawlPart < s.Class.TopSpeed;
            s.StuckSince = !crawls ? -1 : s.StuckSince < 0 ? Tick : s.StuckSince;
        }
        foreach (var s in _ships)
            if (s.Plan is { } p && Tick >= p.Arrive)
            {
                if (s.Berth != null) { s.Plan = null; continue; }
                s.Plan = null; IsHome(s); Landfall(s);
                if (!p.OnlyStops && p != s.Waits && Unfinished(s)) MakePlan(s, PlanReason.Onward); // it rests on a waypoint and has no way on yet
                else if (s.ShutBy < 0) s.WaitsFor = null; // it let somebody pass on the way and is there now: nobody holds it up any more. rule: m7-space-battle §7.9 (QA-196)
            }
        Relieve();
        Look();
        if (Data.Params.Guns) { FireAll(); LandAll(); CountDamage(); RaiseShields(); CountWeakSides(); FindWorst(); }
        Beams();
        Fields();
        Jumps();
        CloseIn();
        MoveFlags();
        CountHold();
        DocksGiveUp();
        CheckEnd();
        _done = Tick;
        CloseTick();
        Record.Stepped(this);
    }

    /// <summary>Nothing left to fly.</summary>
    private void Landfall(SpaceShip s)
    {
        Tell(new PlanDone(Tick, s.Id, s.M), Own(s));
        foreach (var x in _ships) if (Clears(s, x)) x.Cleared = null; // it may have come to rest on the way of a bigger friend. rule: m7-space-battle §7.10
    }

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
                if (s.Order?.Kind == SpaceOrderKind.Attack) { s.Plan = null; s.Search = null; s.RetryAt = -1; } else if (Retreats(s)) EndOrder(s, "engines"); else DropOrder(s);
                s.B = Burners.Dark; Landfall(s);
            }
            else if (s.Plan != null || s.Search != null) MakePlan(s, PlanReason.Engines);
        }
        foreach (var told in _inbox) if (told.Shown is { } p) { _told.Add(told.Ship); Record.Keep(p); } // as in their preview. rule: m7-space-battle §17.3
        foreach (var told in _inbox)
        {
            if (FighterOrder(told)) continue;
            var order = OnField(told, told.Shown);
            if (Refusal(order) is string why) { Tell(new OrderRefused(Tick, order, why), order.Ship < 0 || order.Ship >= _ships.Length ? AllSides : Own(_ships[order.Ship])); continue; }
            if (order.Kind == SpaceOrderKind.LetGo) { _letsGo = _ships[order.Ship].Side; continue; } // the ship keeps the order it has. rule: m7-space-battle §19.11
            Take(_ships[order.Ship], order, false, told.Shown is { } shown && shown.Shows(told) ? shown : null);
            NoteSent(_ships[order.Ship], order);
            // it leaves: its squadrons come home, or they stay behind. rule: m7-space-battle §14.3
            if (order.Kind == SpaceOrderKind.Retreat) foreach (var f in Of(_ships[order.Ship])) if (f.Out || f.Squadron!.Leaves) TakeFighter(f, SpaceOrder.Recall(f.Id));
        }
        _inbox.Clear(); _told.Clear();
        foreach (var s in _ships) CoverOrGoIn(s);
        // an aggressive ship without an order goes for the nearest enemy it can hurt, and so does one that has fought. rule: m7-space-battle §9
        if (Tick % ThinkTicks != 0) return;
        foreach (var s in _ships)
        {
            if (s.Gone || s.EnginesOut || s.Told || Docked(s)) continue;
            if (s.Order is { Contact: > 0 }) Follow(s);
            else if (GoesBackToIt(s)) continue;
            else if (Turns(s)) continue;
            else if (s.FightsOn) FightOn(s);
            else if (Free(s) && s.Behaviour == SpaceBehaviour.Aggressive && Prey(s) is { } t) Take(s, AsBefore(s, t.Id), true);
        }
    }

    private static bool Free(SpaceShip s) => s.Order == null || GoesHome(s);

    /// <summary>
    /// The one it was sent to hunt was not at its mark, and now it is in sight: the ship leaves whom it took by itself meanwhile and goes at it. For as long as a ship looks for a lost target, not for the
    /// rest of the battle: by then it is in another fight. rule: m7-space-battle §35.5
    /// </summary>
    private bool GoesBackToIt(SpaceShip s)
    {
        if (s.Hunted < 0) return false;
        var t = _ships[s.Hunted];
        if (t.Gone || !s.FightsOn || Tick > s.HuntedTill) { s.Hunted = -1; return false; }
        if (!Seen(s.Side, t) || !CanHurt(s, t)) return false;
        int at = s.OwnWill && s.Order is { Kind: SpaceOrderKind.Attack } now ? now.Target : -1;
        s.Meant = t.Id; s.Hunted = -1; // the order it had: it does not turn away from this one by itself
        if (at == t.Id) return false;
        Take(s, AsBefore(s, t.Id), true, leaves: at);
        return true;
    }

    /// <summary>
    /// A ship that has fought gives itself the next order. In a battle about certain ships one that a person leads takes those first, when they are in sight (<see cref="Cause"/>). A big one takes the enemy that hurts its side the most, of those its guns reach or soon will; else, and a small ship always, it is the
    /// nearest enemy that it can hurt. When there is none, a small ship goes back to the nearest big friend as an escort and
    /// stays with it, but for attacks on enemies near by whose shield is down; every other ship takes the nearest enemy all the same. rule: m7-space-battle §9
    /// </summary>
    private void FightOn(SpaceShip s)
    {
        if (Free(s) && s.Guarded is int bearing && NextFriend(s) is { } next) { Take(s, SpaceOrder.Escort(s.Id, next.Id, bearing), true); return; }
        if (HasDoneIt(s)) { if (Free(s) && s.Class.Small && NextFriend(s) is { } big) Take(s, SpaceOrder.Escort(s.Id, big.Id, PlaceBeside(s, big)), true); return; }
        int now = s.OwnWill && s.Order is { Kind: SpaceOrderKind.Attack } a ? a.Target : -1;
        if (!Free(s) && now < 0 && !(s.Returned && s.OwnWill)) return;
        if (now >= 0 && !Seen(s.Side, _ships[now])) return; // the attack itself looks for one that is lost
        var friend = s.Class.Small ? NextFriend(s) : null;
        if (friend == null || !s.Returned || s.Behaviour == SpaceBehaviour.Aggressive)
        {
            if (now >= 0 && (CanHurt(s, _ships[now]) || SmallShips.Stays(_ships[now].Class, _ships[now].Shield))) return;
            var one = OneForAll(s); // rule: m7-space-battle §9 (order 226)
            var cause = one == null ? Cause(s) : CameFor(s, one) ? one : null;
            var prey = one ?? cause ?? Worst(s) ?? NextPrey(s) ?? (friend == null && now < 0 && s.Armed ? Nearest(s, _ => true) : null);
            if (prey != null) { Take(s, AsBefore(s, prey.Id), true, passesBy: cause == null && !s.Class.Small && Prey(s) is { } near && near != prey && (one == null || Worst(s) == one), cause: cause != null); return; }
            if (friend == null) return;
            s.Returned = true;
        }
        int goes = Joins(s, now, SmallShips.Goes(s.M, now, false, _ships.Where(x => x.Side != s.Side && Seen(s.Side, x) && !Shuns(s, x)).Select(x => new Foe(x.Id, x.Class, x.M, x.Shield, x.EnginesOut)).ToList()));
        if (goes >= 0 && s.Armed) { if (goes != now) Take(s, AsBefore(s, goes), true); }
        else if (s.Order?.Kind != SpaceOrderKind.Escort) Take(s, SpaceOrder.Escort(s.Id, friend.Id, PlaceBeside(s, friend)), true);
    }

    /// <summary>
    /// Nobody runs after a ghost: a ship leaves an enemy that it took by itself when that one has been out of sight for a second and another one, which it can hurt, is in reach or soon will be. And a
    /// big ship leaves a small enemy for a big one in reach whose guns do its side more harm. Each once in ten seconds at most, so that nobody dithers. What the player has ordered stays his order.
    /// rule: m7-space-battle §9 (order 147)
    /// </summary>
    private bool Turns(SpaceShip s)
    {
        if (LetsGo(s) is { } other) { LetGoOf(s, other); return true; }
        if (Data.Params.TurnsTicks == 0 || HasDoneIt(s) || Better(s, out bool ghost) is not { } to || Tick < (ghost ? s.GhostAt : s.BiggerAt)) return false;
        if (ghost) s.GhostAt = Tick + Data.Params.TurnsTicks; else s.BiggerAt = Tick + Data.Params.TurnsTicks;
        Take(s, AsBefore(s, to.Id), true, leaves: s.Order!.Target);
        return true;
    }

    /// <summary>The enemy that it had better attack than the one it took by itself, or null. Ghost: because it does not see that one. rule: m7-space-battle §9 (order 147)</summary>
    public SpaceShip? Better(SpaceShip s, out bool ghost)
    {
        ghost = false;
        if (!s.OwnWill || s.Order is not { Kind: SpaceOrderKind.Attack, Target: var at } || at == s.Meant) return null;
        var now = _ships[at];
        if (Seen(s.Side, now)) return !s.Class.Small && now.Class.Small && !CameFor(s, now) ? TurnsWithThem(s) ?? Worst(s, 0, x => !x.Class.Small, now) : null;
        ghost = true;
        return Tick - _marks[s.Side][at].Tick < ThinkTicks ? null : OneForAll(s) is { } one && InReach(s, one, SoonTicks) ? one : s.Class.Small ? Nearest(s, x => InReach(s, x, SoonTicks)) : Worst(s);
    }

    /// <summary>Behind its big friend, or where nobody else escorts that one yet. rule: m7-space-battle §9, §18.3</summary>
    private int PlaceBeside(SpaceShip s, SpaceShip friend)
        => FreePlace(_ships.Where(x => x != s && !x.Gone && x.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == friend.Id).Select(x => x.Order!.Bearing).ToList());

    private static int FreePlace(List<int> taken)
        => SmallShips.Places[^1].Select(p => p * SpaceMath.Degree).Prepend(SpaceMath.HalfTurn)
            .FirstOrDefault(p => taken.All(t => Math.Abs(SpaceMath.Delta(p, t)) >= SmallShips.ApartDegrees * SpaceMath.Degree), SpaceMath.HalfTurn);

    /// <summary>The nearest big ship of its side, for an escort whose friend is gone.</summary>
    private SpaceShip? NextFriend(SpaceShip s) => _ships.Where(f => f.Id != s.Id && f.Side == s.Side && !f.Gone && !f.Class.Small).MinBy(f => Apart(s.M, f.M));

    private void Take(SpaceShip s, SpaceOrder order, bool ownWill, SpacePreview? shown = null, bool passesBy = false, int leaves = -1, bool cause = false, bool outOfReach = false)
    {
        if (!ownWill) { s.Meant = s.Hunted = s.Covered = -1; NoteLetGo(s, order); NoteTold(s, order); }
        Tell(new OrderTaken(Tick, order, order.Kind == SpaceOrderKind.Attack && !order.Hunts && !CanHurt(s, _ships[order.Target])) { OwnWill = ownWill, HurtsMost = passesBy, Leaves = leaves, Cause = cause, OutOfReach = outOfReach }, Own(s));
        if (order.Kind == SpaceOrderKind.Behaviour)
        {
            s.Behaviour = order.Behaviour;
            bool passive = s.Behaviour == SpaceBehaviour.Passive;
            s.StaysQuiet = passive && Tick - s.LastHit < Data.Params.QuietMeantTicks; // told while it is being hit. rule: m7-space-battle §24.7
            if (passive) { s.FightsOn = false; s.Guarded = null; foreach (var g in s.Guns) Release(s, g, 0); } // no turret that is on its target already fires after all. rule: m7-space-battle §9
            if (s.OwnWill && (passive && s.Returned || s.Order?.Kind == SpaceOrderKind.Attack && s.Behaviour != SpaceBehaviour.Aggressive && !s.FightsOn)) { DropOrder(s); Landfall(s); }
            if (passive) s.Returned = false;
            return;
        }
        if (order.Kind == SpaceOrderKind.Field) { s.FieldSwitch = order.Switch; return; }
        if (order.Kind == SpaceOrderKind.Attack && Data.Params.QuietEnds && s.Behaviour == SpaceBehaviour.Passive) { s.Behaviour = SpaceBehaviour.Defensive; s.StaysQuiet = false; } // rule: m7-space-battle §24.7
        // or it has no way for this moment, and looks again within two seconds by itself
        if (Again(s, order) || shown?.Plan == null && s.RetryAt >= 0 && Same(s, order)) { s.Order = s.PlanFor = order with { Shown = null }; s.OwnWill = ownWill; if (!ownWill) { s.Told = true; s.FightsOn = s.Returned = false; s.Guarded = null; } return; }
        s.Guarded = null;
        if (!ownWill) { s.FightsOn = s.Returned = false; s.Habit = order.Manner; }
        if (order.Kind == SpaceOrderKind.Stop) { DropOrder(s); s.Told = true; Landfall(s); return; }
        s.OwnWill = ownWill;
        Begins(s, order);
        if (shown != null && !s.Caught && s.Berth == null && TakesOver(s, shown)) { s.ShownAt = Tick; return; }
        MakePlan(s, PlanReason.Order); // the old plan is flown until the new one is there
    }

    /// <summary>The same enemy to be attacked in the same way, while it is on its way there: the flight goes on, nothing begins anew. rule: m7-space-battle §10.12</summary>
    private static bool Again(SpaceShip s, SpaceOrder order) => Same(s, order) && HasWay(s);
    private static bool Same(SpaceShip s, SpaceOrder order) => order.Kind == SpaceOrderKind.Attack && s.Order is { Kind: SpaceOrderKind.Attack } now && now.Target == order.Target && now.Manner == order.Manner && now.Pace == order.Pace && s.PlanFor == now;

    private void Begins(SpaceShip s, SpaceOrder order)
    {
        s.ToldAt = _done; s.Errand = ErrandOf(s, order); s.Track = s.Errand == null ? null : new() { (s.M.Xmm, s.M.Ymm) };
        s.Beside = null; s.Together = false; s.Catches = s.Leg = 0; s.Helm = HelmOf(s, order); s.RoundSince = _done; s.RoundOff = 180; s.Order = order with { Shown = null }; s.Leg = 0; s.PlannedTo = -1; s.WaitsFor = null; s.Waits = null; s.Waiting = s.Told = s.FoeMet = false; s.Attack = default; s.OnwardAt = s.BoxedUntil = s.LieAt = s.ShownTill = s.MeetsAt = 0; s.LiesAs = null; s.HotRun = false; s.TurnsIn = -1; s.JumpAt = s.RetryAt = s.NoWaySince = s.Threat = s.YieldsTo = s.ShutBy = -1;
    }

    /// <summary>No order and nothing to fly: the ship brakes.</summary>
    private static void DropOrder(SpaceShip s) { s.Helm = null; s.WaitsFor = null; s.Waiting = false; s.Plan = null; s.Search = null; s.Order = null; s.OwnWill = false; s.Told = s.HotRun = false; s.TurnsIn = -1; s.JumpAt = s.RetryAt = s.NoWaySince = s.Threat = s.YieldsTo = s.ShutBy = -1; }

    /// <summary>It had no order, lay in a bigger friend's way, and goes back to its place on its own. rule: m7-space-battle §7.10</summary>
    private static bool GoesHome(SpaceShip s) => s.OwnWill && s.Order?.Kind == SpaceOrderKind.Move;

    /// <summary>A ship that is back at its place has no order again.</summary>
    private bool IsHome(SpaceShip s)
    {
        if (!GoesHome(s) || s.YieldsTo >= 0 || SpaceMath.Length(s.M.Xmm - s.Order!.Points[0].X, s.M.Ymm - s.Order.Points[0].Y) > 2 * Data.Params.ArriveM * 1000L) return false;
        bool told = s.Told;
        DropOrder(s); s.Told = told;
        return true;
    }

    /// <summary>The order is over by itself. rule: m7-space-battle §8, §10.5</summary>
    private void EndOrder(SpaceShip s, string why)
    {
        var order = s.Order!;
        if (order.Until >= 0 && !_ships[order.Until].Gone) { Take(s, GoesIn(order), s.OwnWill); return; } // whom it covered is gone: the attack goes on, or it covers the next one
        _freeAt[s.Id] = Tick; // for the card (§15.7)
        DropOrder(s);
        if (Data.Params.FightsOn && (order.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Escort || order.HuntsOn) && s.Behaviour != SpaceBehaviour.Passive)
        {
            s.FightsOn = true;
            if (why == "lost" && (order.Hunts || order.HuntsOn)) (s.Hunted, s.HuntedTill) = (order.Target, Tick + Data.Params.LostTargetTicks); // rule: m7-space-battle §35.5
            if (why == "lost" && order.Covers) Remembers(s, _ships[order.Target]);
            s.Guarded = order.Kind == SpaceOrderKind.Escort ? order.Bearing : null;
        }
        Tell(new OrderEnded(Tick, order, why), Own(s));
        Landfall(s);
    }

    /// <summary>It is led by a person, and that one is what his side came to destroy. The computer has its own head for that. rule: m7-space-battle §9 (order 158), §31.7, §31.8</summary>
    private bool CameFor(SpaceShip s, SpaceShip x) => s.Side == Scene.Person && Scene.Task is { } task && task.Side != s.Side && task.Ships.Contains(x.Id);

    /// <summary>
    /// A raid that a person leads has destroyed what it came for, and enough of it is left to go home: from now on nobody of it looks for another enemy by itself. It stays and shoots at whoever is in reach,
    /// a small ship goes back beside its big friend, and what comes next is for the person to say. With too few left only beating them all wins, and it fights on. rule: m7-space-battle §9 (order 223), §31.8
    /// </summary>
    private bool HasDoneIt(SpaceShip s) => s.Side == Scene.Person && Scene.Task is { Kind: SpaceTaskKind.Raid } task && task.Side != s.Side
        && task.Ships.All(i => _ships[i].Fate == ShipFate.Destroyed) && task.RaidersLeft(_ships) >= task.Home;

    /// <summary>What it came for, when that is in sight and it can hurt it now; of several the nearest. rule: m7-space-battle §9 (order 158)</summary>
    private SpaceShip? Cause(SpaceShip s) => Nearest(s, x => CameFor(s, x) && CanHurt(s, x));

    /// <summary>The nearest seen enemy it can hurt now.</summary>
    private SpaceShip? Prey(SpaceShip s) => Nearest(s, x => CanHurt(s, x));

    private const int SoonTicks = 200; // rule: m7-space-battle §9 (order 121)

    /// <summary>
    /// For a big ship that has fought: of the seen enemies that it can hurt, and has in reach or could have there in twenty seconds, the one whose guns do the most to its side; of two that do the
    /// same the nearer one. Than: only one that does more than this one. rule: m7-space-battle §9 (order 121), §11.7
    /// </summary>
    private SpaceShip? Worst(SpaceShip s, int soon = SoonTicks, Func<SpaceShip, bool>? fits = null, SpaceShip? than = null)
    {
        if (s.Class.Small) return null;
        var own = _ships.Where(x => x.Side == s.Side && !x.Gone).Select(x => x.Fighting).ToList();
        long most = than == null ? -1 : SpaceDamage.Threat(Data, than.Fighting, own), least = 0;
        SpaceShip? worst = null;
        foreach (var x in _ships) // by id
        {
            if (x.Side == s.Side || !Seen(s.Side, x) || !InReach(s, x, soon) || Shuns(s, x) || fits?.Invoke(x) == false) continue;
            long threat = SpaceDamage.Threat(Data, x.Fighting, own), d = Gap(s.Class, s.M, x.Class, x.M);
            if (threat > most || worst != null && threat == most && d < least) (worst, most, least) = (x, threat, d);
        }
        return worst;
    }

    /// <summary>It can hurt that one now, and has it in reach or could have it there in so many ticks at its top speed.</summary>
    private bool InReach(SpaceShip s, SpaceShip x, int soon) => HurtsFrom(s, x) is > 0 and var reach && Gap(s.Class, s.M, x.Class, x.M) <= reach + Flight.TopSpeed(s.Class, s.EngineHits) / 1000 * soon;

    private SpaceShip? Nearest(SpaceShip s, Func<SpaceShip, bool> fits)
    {
        SpaceShip? best = null;
        long least = long.MaxValue;
        foreach (var x in _ships) if (Seen(s.Side, x) && x.Side != s.Side && fits(x) && !Shuns(s, x) && Apart(s.M, x.M) is var d && d < least) { least = d; best = x; }
        return best ?? (s.LetGoOf >= 0 && _ships[s.LetGoOf] is var left && Shuns(s, left) && Seen(s.Side, left) && fits(left) ? left : null); // nobody else is there
    }

    /// <summary>
    /// Every place of an order becomes the nearest one on the field and clear of the rocks, however far off it was asked for, before anything is worked out with it.
    /// Other ships move, so they do not count here. rule: m7-space-battle §8 (Move)
    /// </summary>
    private SpaceOrder OnField(SpaceOrder o, SpacePreview? shown = null)
    {
        if (o.Kind == SpaceOrderKind.Retreat && o.Ship >= 0 && o.Ship < _ships.Length && !_ships[o.Ship].Gone) return ToEdge(o, shown);
        if (o.Hunts) return Sighted(o);
        if (o.Kind is not (SpaceOrderKind.Move or SpaceOrderKind.Back) || o.Ship < 0 || o.Ship >= _units.Length) return o;
        o = ToContact(o);
        if (o.Ship >= _ships.Length) return o; // a squadron flies there and looks
        if (o.Points.IsDefaultOrEmpty) return o;
        var s = _ships[o.Ship];
        var to = o with { Points = o.Points.Select(p => _planner.Reachable(s.Class, p, Starts(s))).ToImmutableArray() };
        return Alongside(s, o, to, shown) ?? to;
    }

    /// <summary>Why an order is not taken, or null. rule: m7-space-battle §8</summary>
    private string? Refusal(SpaceOrder o)
    {
        if (Fighter(o.Ship) != null || o.Kind is SpaceOrderKind.Launch or SpaceOrderKind.Recall) return FighterRefusal(o);
        if (o.Ship < 0 || o.Ship >= _ships.Length || _ships[o.Ship].Gone) return "gone";
        if (o.Kind is SpaceOrderKind.Stop or SpaceOrderKind.Behaviour) return null;
        if (o.Kind == SpaceOrderKind.LetGo) return MayLetGo(_ships[o.Ship].Side) ? null : "stay"; // rule: m7-space-battle §19.11
        var s = _ships[o.Ship];
        if (o.Kind == SpaceOrderKind.Field) return !s.Class.HasField ? "nofield" : !FieldWorks(s) ? "broken" : null; // rule: m7-space-battle §21.2
        if (o.Kind == SpaceOrderKind.Retreat && CannotLeave(s) is { } why) return why;
        if (s.EnginesOut && o.Kind != SpaceOrderKind.Attack) return "engines";
        if (o is { Contact: > 0, Manner: AttackManner.Hold } && !BeamWorks(s)) return s.Class.HasBeam ? "broken" : "nobeam"; // rule: m7-space-battle §24.4
        if (o.Goes) return o.Points.IsDefaultOrEmpty ? o.Contact > 0 ? "nocontact" : "nowhere" : !_planner.HasWay(s.Class, Starts(s), o.Points) ? "noway" : null;
        if (o.Target >= _ships.Length && o.Target < _units.Length) return "squadron"; // CIWS takes squadrons by itself; no ship can hunt or guard one. rule: m7-space-battle §14.5
        if (o.Target < 0 || o.Target >= _ships.Length) return "gone";
        var t = _ships[o.Target];
        if (o.Until >= _ships.Length || o.Until >= 0 && _ships[o.Until].Side == s.Side) return "friend"; // rule: m7-space-battle §19.6
        if (o.Kind == SpaceOrderKind.Escort) return t.Gone ? "gone" : t.Side != s.Side ? "enemy" : t.Id == s.Id ? "self" : o.Until >= 0 && !Seen(s.Side, _ships[o.Until]) && !Marked(s.Side, o.Until) ? "unseen" : null;
        if (o is { Kind: SpaceOrderKind.Attack, Manner: AttackManner.Hold }) { if (CannotHold(s, t) is { } no) return no; } // rule: m7-space-battle §22.1
        else if (o.Kind == SpaceOrderKind.Attack && !s.Armed) return "guns"; // rule: m7-space-battle §8
        // a ship that is gone without this side having seen it end is just not seen
        return t.Side == s.Side ? "friend" : !Seen(s.Side, t) && !(o.Hunts && Marked(s.Side, t.Id)) ? "unseen" : null;
    }

    // ---- orders with several points. rule: m7-space-battle §7.7

    /// <summary>The next waypoint is passed when the ship comes this near, or when its plan passes the free place beside it that it flies to instead.</summary>
    private void PassWaypoints(SpaceShip s)
    {
        if (s.Order is not { Goes: true } o) return;
        int leg = s.Leg;
        while (s.Leg < o.Points.Length - 1 && Passes(s, s.Leg, s.M, Tick)) s.Leg++;
        if (s.Leg != leg && o.JoinPace > 0) { s.Helm = HelmOf(s, o); if (s.YieldsTo < 0) MakePlan(s, PlanReason.Onward); return; } // from here on at the pace of all. rule: m7-space-battle §25.3
        // a search for the way to the waypoint that is behind it now begins anew
        if (s.Leg != leg && s.YieldsTo < 0 && s.Search is { On: null } w) s.Search = _planner.Begin(Request(s, o), w.Why, w.OnlyClear, w.ForFriend);
    }

    private bool Passes(SpaceShip s, int leg, in Motion m, int tick) => SpaceMath.Length(s.Order!.Points[leg].X - m.Xmm, s.Order.Points[leg].Y - m.Ymm) <= Data.Params.WaypointM * 1000L
        || HasWay(s) && leg <= s.PlannedTo && s.Plan!.PassedAt(leg) <= tick;

    /// <summary>It flies a way of its order: not the slow flight of a ship that looks for one, nor its braking.</summary>
    internal static bool HasWay(SpaceShip s) => s.Plan is { OnlyStops: false } p && p != s.Waits;

    /// <summary>A way that leads where it was ordered, not only up to a ship that shuts it off. rule: m7-space-battle §10.8</summary>
    private static bool HasOpenWay(SpaceShip s) => HasWay(s) && s.ShutBy < 0;

    /// <summary>Its plan does not reach the last waypoint yet.</summary>
    private static bool Unfinished(SpaceShip s) => s.Order is { Goes: true } o && s.PlannedTo >= 0 && s.PlannedTo < o.Points.Length - 1;

    /// <summary>
    /// It has a makeshift way, because there was nothing better when it asked: it waits for another ship, stops first or at every corner, or flies slower. Or it
    /// laid its way out anew because an enemy was there; for a friend it does not, because two friends that both look for a sooner way all the time hold each other up.
    /// The others may have left since. The same on the way to the place where it looks for its target. rule: m7-space-battle §7.5, §10.5 (T749)
    /// </summary>
    private bool Lingers(SpaceShip s) => s.YieldsTo < 0 && (s.Order is { Goes: true } && s.PlannedTo == s.Leg || LooksForTarget(s) && HasWay(s))
        && s.Plan is { } p && (p.Kind != PlanKind.Normal && !p.Bold || p.Anew && s.FoeMet) && p.Arrive - Tick > 2 * SoonerTicks;

    /// <summary>It attacks somebody it does not see, and flies to the place where it looks for him. rule: m7-space-battle §10.5, §35</summary>
    private static bool LooksForTarget(SpaceShip s) => s.Order is { Kind: SpaceOrderKind.Attack } && s.Attack.Lost;

    /// <summary>
    /// It flies the way that was shown when it got this order, and nobody that its side knows of is on the move but its own escorts: nothing has left its way, and whatever is sooner was looked for before it was shown. It is flown as it was
    /// shown, not some seconds sooner another way. One that stops at every corner still looks. rule: m7-space-battle §7.5, §17.3
    /// </summary>
    private bool AsShown(SpaceShip s) => s.ShownAt >= s.ToldAt && s.Plan is { Anew: false, Kind: not PlanKind.LastWay } && _ships.All(x => x == s || x.Gone || x.M.Speed == 0 && x.Plan == null || x.Side != s.Side && !Seen(s.Side, x) || x.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == s.Id);

    /// <summary>
    /// The same for the last stretch of a list, while the ship is not there yet: when it passes the waypoint before it, it would look for a sooner way than a makeshift one. A preview does that now.
    /// rule: m7-space-battle §7.5, §17.3
    /// </summary>
    private bool WillLinger(SpaceShip s) => s.YieldsTo < 0 && s.Order is { Goes: true } o && s.PlannedTo > s.Leg && s.PlannedTo == o.Points.Length - 1 && HasWay(s)
        && s.Plan is { } p && p.Kind != PlanKind.Normal && !p.Bold && p.Arrive - LooksAt(s, s.PlannedTo) > 2 * SoonerTicks;

    /// <summary>The tick in which a ship that flies this plan looks for a sooner way to the last waypoint.</summary>
    private int LooksAt(SpaceShip s, int to)
    {
        var p = s.Plan!;
        int at = Math.Max(_done, p.PassedAt(to - 1));
        for (int k = Math.Max(0, Math.Max(_done, p.PassedAt(to - 2)) - p.Start); p.Start + k + 1 < at && k < p.Frames.Length; k++) if (Passes(s, to - 1, p.Frames[k].M, p.Start + k + 1)) at = p.Start + k + 1;
        return (at / LingerTicks + 1) * LingerTicks;
    }

    /// <summary>It backs up to the last place of its list. The look for a sooner way ends with the first one that is good enough, and one stern first may be found before one that goes straight on: a Mandate that already pointed at the place
    /// went right round and backed up to it, though straight on it is there 35 s sooner. So the preview looks once more, bow first, and takes that only if it is sooner. Never bow first alone: of 1,200 lists 229 took 20 s longer then.
    /// rule: m7-space-battle §7.10, §17.3 (T736)</summary>
    private bool BacksUp(SpaceShip s) => s.YieldsTo < 0 && s.Order is { Goes: true, Kind: not SpaceOrderKind.Back } o && s.PlannedTo > s.Leg && s.PlannedTo == o.Points.Length - 1 && HasWay(s)
        && s.Plan is { Bold: false, Pieces: { IsEmpty: false } way } p && way[^1].Style.Astern && p.Arrive - LooksAt(s, s.PlannedTo) > 2 * SoonerTicks;

    private void LookLater(SpaceShip s, bool bowFirst = false) { s.Search = _planner.Sooner(Later(s, s.PlannedTo), s.Plan!, s.Plan!.Arrive - SoonerTicks); s.Search.BowFirst = bowFirst; }

    /// <summary>
    /// It clears the way for a friend, but lies there or turns, because a third one was in its own way: that one may have flown on since, and the friend stands behind the two of them.
    /// rule: m7-space-battle §10.8
    /// </summary>
    private bool LingersAside(SpaceShip s) => s.YieldsTo >= 0 && s.Order != null && s.Plan is { } p && s.M.Speed == 0 && p.Arrive - Tick > 2 * SoonerTicks && p.Frames[Tick - p.Start + LiesTicks].M.Speed == 0;

    /// <summary>Another way is only taken when it is clear of everybody and clearly sooner. In a preview it must be a plain one as well: not stern first. rule: m7-space-battle §7.10</summary>
    private void LookForSooner(SpaceShip s, bool plain = false)
    {
        var q = Request(s, s.Order!, sooner: true);
        s.Search = LooksForTarget(s) ? _planner.Look(q, PlanReason.Blocked, onlyClear: true) : _planner.Begin(q, PlanReason.Blocked, onlyClear: true);
        s.Search.Sooner = true; s.Search.NotAfter = s.Plan!.Arrive - SoonerTicks; s.Search.BowFirst = plain; s.Search.NoLonger = plain && s.Plan.Kind != PlanKind.LastWay;
    }

    /// <summary>The way to the first waypoint comes first and ends at rest there. While the ship flies it, it looks for the way on, waypoint by waypoint, up to three minutes ahead.</summary>
    private bool GoesOn(SpaceShip s) => Unfinished(s) && HasWay(s) && Tick >= s.OnwardAt && s.Plan!.Arrive - Tick < Data.Params.StretchTicks;

    private void LookOnward(SpaceShip s, bool rests) => s.Search = _planner.Onward(Onward(s, s.PlannedTo + 1, rests), s.Plan!, rests);

    /// <summary>
    /// The way on to a waypoint: past the one before it in full flight, from where the plan passes the one before that; or from where the plan comes to rest.
    /// </summary>
    private PlanRequest Onward(SpaceShip s, int to, bool rests)
    {
        var o = s.Order!;
        var p = s.Plan!;
        int ahead = Math.Max(p.PassedAt(rests ? to - 1 : to - 2), _done) - _done, k = _done + ahead - p.Start - 1;
        var q = Request(s, o);
        return q with
        {
            From = ahead == 0 ? s.M : p.Frames[k].M, Burners = ahead == 0 ? s.B : p.Burners[k], Tick = _done + ahead, Movers = q.Movers.Select(m => m.Later(ahead)).ToList(), Friends = q.Friends.Select(m => m.Later(ahead)).ToList(),
            Points = o.Points.AsSpan()[(rests ? to : to - 1)..(to + 1)].ToArray(), PlansTo = to, Facing = FacingAt(o, to), MaySpin = rests,
        };
    }

    /// <summary>To the last waypoint of a list, from where the plan is when the ship looks for a sooner way there.</summary>
    private PlanRequest Later(SpaceShip s, int to)
    {
        var o = s.Order!;
        var p = s.Plan!;
        int ahead = Math.Max(LooksAt(s, to), _done) - _done, k = _done + ahead - p.Start - 1;
        var q = Request(s, o);
        return q with
        {
            From = ahead == 0 ? s.M : p.Frames[k].M, Burners = ahead == 0 ? s.B : p.Burners[k], Tick = _done + ahead, Movers = q.Movers.Select(m => m.Later(ahead)).ToList(), Friends = q.Friends.Select(m => m.Later(ahead)).ToList(),
            Points = new[] { o.Points[to] }, PlansTo = to, Facing = FacingAt(o, to),
        };
    }

    /// <summary>At a waypoint where it might have to stop the nose already points to the next one.</summary>
    private static int? FacingAt(SpaceOrder o, int point) => point >= o.Points.Length - 1 ? o.Facing : SpaceMath.Direction(o.Points[point + 1].X - o.Points[point].X, o.Points[point + 1].Y - o.Points[point].Y);

    /// <summary>A search for the way on: what it finds is joined to the plan. When there is none past the waypoint in full flight, it begins anew from rest there.</summary>
    private void WorkOnward(SpaceShip s, Search w, long steps)
    {
        if (s.Plan != w.On) { s.Search = null; return; }
        _planner.Renew(w, w.Later ? Later(s, w.To) : Onward(s, w.To, w.Rests));
        bool over = _planner.Run(w, steps);
        if (w.Fresh)
        {
            s.Plan = w.On = w.On!.And(w.Best!.Plan, _done, w.Rests);
            s.PlannedTo = w.To;
            if (!s.OnlyShown) Tell(new PlanMade(Tick, s.Id, w.Why, s.Plan), Own(s));
        }
        if (!over) return;
        s.Search = null;
        if (w.Best != null) { if (!s.OnlyShown) _plansByKind[(int)w.Best.Plan.Kind]++; }
        else if (w.Later) return;
        else if (!w.Rests) LookOnward(s, true);
        else s.OnwardAt = Tick + Data.Params.RetryTicks;
    }

    /// <summary>
    /// Two small ships of one side after the same enemy. Friends pass each other hull beside hull; these two would lie side by side behind one stern then, so they plan their flights the clear
    /// space apart. No wall: nobody stands for it. rule: m7-space-battle §6.1
    /// </summary>
    private static bool Hunt(SpaceShip s, SpaceOrder o, SpaceShip x) => s.Class.Small && x.Class.Small && x.Side == s.Side
        && o.Kind == SpaceOrderKind.Attack && x.Order is { Kind: SpaceOrderKind.Attack } a && a.Target == o.Target;

    /// <summary>
    /// A big bow-on ship goes after a target that runs away only while no other big enemy fights within the reach of the longer guns of the two: nobody runs past a ship that shoots at it.
    /// rule: m7-space-battle §10.3
    /// </summary>
    private bool Follows(SpaceShip s, SpaceOrder o) => o.Kind == SpaceOrderKind.Attack && !s.Class.SideOn && !s.Class.Small && !_ships.Any(x => x.Side != s.Side && x.Id != o.Target && !x.Class.Small && !x.Gone
        && Seen(s.Side, x) && Gap(s.Class, s.M, x.Class, x.M) <= Math.Max(s.Class.LongReachMm, x.Class.LongReachMm) && Presser.Runs(s.Class, s.M, x.M) == 0);

    private PlanRequest Request(SpaceShip s, SpaceOrder o, bool sooner = false)
    {
        var movers = new List<Mover>();
        foreach (var other in _ships)
        {
            var x = _instead[other.Id] ?? other;
            if (x.Id != s.Id && Seen(s.Side, x) && !(x.Id != o.Target && (MakesWay(x, s, o, sooner) || Slips(x, s, o)))) movers.Add(InFormation(x, o) ? AsSeenBy(s, x).Underway() : Hunt(s, o, x) ? AsSeenBy(s, x).Hunting(s.Waiting ? Hounder.WaitApartPercent : Hounder.ApartPercent) : AsSeenBy(s, x, o)); // no plan knows of a ship its side does not see. rule: m7-space-battle §7.5
        }
        int noWayFor = s.NoWaySince < 0 ? 0 : _done - s.NoWaySince;
        bool waited = Data.Params.WayPercent == 0 || s.NoWaySince >= 0 && noWayFor >= (s.Attack.Pressing ? PressedTicks : Data.Params.LieStillTicks);
        int to = o == s.Order ? s.Leg : 0;
        var points = o == s.Order && s.Attack.Lost ? new[] { (s.Attack.LastX, s.Attack.LastY) } : o.Points.IsDefaultOrEmpty ? Array.Empty<(long, long)>() : new[] { o.Points[to] };
        var behind = o.Hunts ? null : PostBehind(s, o);
        bool chases = o.Kind == SpaceOrderKind.Attack && !o.Hunts && behind == null && Closes(s, _ships[o.Target]);
        return new PlanRequest(o == s.Order ? s.Flies : HelmOf(s, o) ?? s.Class, s.EngineHits, s.M, s.B, _done, points)
        {
            PlansTo = to, Plain = o.Goes, Hint = s.Hint, Side = o == s.Order ? SideFor(s) : null, NoWayFor = noWayFor, Lately = Scene.RockCircles.Length > Routes.Crowd ? s.Lately ??= new WaysLately() : null,
            Facing = FacingAt(o, to) ?? (o == s.Order && to == o.Points.Length - 1 ? s.LiesAs : null), Astern = SternFirst(s, o), Movers = movers, Friends = FriendsOf(s), TurnsMeanwhile = o.Turn > 0, KeepsSide = o == s.Order && _done - s.SideAt < KeepsSideTicks,
            Fights = HasJustFired(s), UnderFire = IsUnderFire(s), Stands = StandsUnderFire(s), TurnsAtMost = !HasJustFired(s) ? 0 : _done - s.MovedAt >= RestsTicks ? 2 * LongTurnTicks : LongTurnTicks,
            MaySpin = waited || chases && s.M.Speed * 50 < s.Class.TopSpeed || o.Goes || o.Hunts, Attacks = o.Kind == SpaceOrderKind.Attack, Follows = !o.Hunts && Follows(s, o), KeepsWay = o.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Escort && !o.Hunts, WayPercent = WayOf(s, o),
            Threat = o.Kind == SpaceOrderKind.Escort ? ThreatTo(s) : null,
            ToPost = behind != null,
            TargetBrakes = o.Kind == SpaceOrderKind.Attack && behind == null && !chases && SeesItBrake(s, _ships[o.Target]),
            Stern = o.Kind != SpaceOrderKind.Attack || o.Hunts ? default : WaitsForShield(s, _ships[o.Target], o == s.Order && s.Waiting) ? WaitOf(s, _ships[o.Target]) : behind ?? (chases ? new Post(0, s.Class.LongReachMm, PostKind.Closing) : SternOf(s, _ships[o.Target])),
        };
    }

    /// <summary>
    /// A Back order goes stern first; who attacks goes bow first, but one that waits out of reach and a small one that is shut in; every other flight as is best.
    /// rule: m7-space-battle §7.1, §10.3, §10.12
    /// </summary>
    private bool? SternFirst(SpaceShip s, SpaceOrder o) => o.Kind == SpaceOrderKind.Back ? true
        : o.Kind == SpaceOrderKind.Attack && !s.Waiting && !(s.Class.Small && (s.NoWaySince >= 0 || s.WaitsFor != null) && s.M.Speed * ShutInOf < s.Class.TopSpeed) ? false : null;
    private const int ShutInOf = 10; // slower than a tenth of its top speed: it is shut in

    /// <summary>
    /// A friend that is not in the way: for a ship on its way to a place every smaller one, which clears it (§10.8); and as long as it is not near, its own escort,
    /// which flies round it, and one that lies still and is just working out its flight. A ship that has a flight and only looks for one some seconds sooner leaves a big friend, however much smaller, the flight that one has.
    /// rule: m7-space-battle §7.5, §7.10
    /// </summary>
    private bool MakesWay(SpaceShip x, SpaceShip s, SpaceOrder told, bool sooner)
    {
        if (x.Side != s.Side || x.Adrift) return false;
        if (Turns(x.Order, told) is int later) return later > 0 && Apart(s.M, x.M) > Clear(s, x) + NearMm;
        if (sooner && BigFriends(x, s) && HasWay(x)) return false;
        if ((told.Goes || told.Kind == SpaceOrderKind.Attack) && Clears(x, s)) return true;
        long d = Apart(s.M, x.M);
        if (x.YieldsTo == s.Id || x.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == s.Id) return d > Clear(s, x) + NearMm;
        return x.M.Speed == 0 && x.Plan == null && (x.Search != null || _told.Contains(x.Id)) && d > Clear(s, x) + LeavesMm;
    }

    /// <summary>A smaller friend, unless it has just found no room to clear the way.</summary>
    private bool Clears(SpaceShip x, SpaceShip s) => x.Side == s.Side && !x.Gone && x.JumpAt < 0 && !x.Adrift && !Docked(x) && (Turns(x.Order, s.Order) is int later ? later > 0 : x.Class.LengthMm < s.Class.LengthMm) && x.BoxedUntil <= Tick;

    /// <summary>Two of one formation that set out one after the other: more than 0 = the first of these comes later. rule: m7-space-battle §25.3</summary>
    private static int? Turns(SpaceOrder? x, SpaceOrder? s) => x is { Turn: > 0 } && s is { Turn: > 0 } && x.Leader == s.Leader && x.Turn != s.Turn ? x.Turn - s.Turn : null;

    /// <summary>
    /// A small enemy that attacks or guards somebody turns all the time: nobody can tell where it will be in ten seconds, and it is the one that can get out of the way. So a big ship
    /// that flies to a place flies on and leaves the rest to the safe stop, instead of laying out another way each time the small one turns. rule: m7-space-battle §7.5
    /// </summary>
    private static bool Slips(SpaceShip x, SpaceShip s, SpaceOrder told) => x.Side != s.Side && x.Class.Small && !s.Class.Small && !x.Adrift && (x.M.Speed > 0 || x.Plan != null)
        && x.Order is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort } && told.Goes;

    /// <summary>
    /// A big enemy that loses speed as when it brakes with a quarter of its strength or more: a big ship that attacks it takes it to brake to rest from here, not to fly straight on for half a minute.
    /// Else its way would end where that one would have been by then, and it would lie there short of its own reach. With <see cref="SpaceParams.RealShells"/> off the battle stays the one of before to the last draw. rule: m7-space-battle §7.5
    /// </summary>
    private bool SeesItBrake(SpaceShip s, SpaceShip t) => Data.Params.RealShells && !s.Class.Small && !t.Class.Small && !t.Caught && !t.EnginesOut && t.Plan != null
        && (SpaceMath.Length(t.WasVX, t.WasVY) - t.M.Speed) * 100 >= t.Class.Push * SeenBrakePercent;
    private const int SeenBrakePercent = 25; // rule: m7-space-battle §Numbers (in the code)

    /// <summary>
    /// A big enemy who comes towards a big ship comes to fight, not to fly past: it is taken to fly on until it has this ship within its good range, and to stand there. Straight on for half a minute it would be
    /// behind this ship, and whoever attacks it would brake and wait for it where he is. Within that range already, or never on its way there, it is taken to fly on as before. rule: m7-space-battle §7.5 (order 183)
    /// </summary>
    private Mover AsSeenBy(SpaceShip s, SpaceShip x, SpaceOrder o)
    {
        if (!Data.Params.RealShells || x.Side == s.Side || s.Class.Small || x.Class.Small || x.Caught || x.EnginesOut || x.M.Speed == 0 || !(o.Goes || o.Kind == SpaceOrderKind.Attack && o.Target == x.Id)) return AsSeenBy(s, x);
        long dx = x.M.X - s.M.X, dy = x.M.Y - s.M.Y, vx = x.M.VX - s.M.VX, vy = x.M.VY - s.M.VY;
        int k = 0;
        while (k < Data.Params.PredictTicks && SpaceMath.Length((dx + vx * k) / 1000, (dy + vy * k) / 1000) > x.Class.GoodRangeMm) k += ComesStep;
        return k == 0 || k >= Data.Params.PredictTicks ? AsSeenBy(s, x) : Mover.Seen(x.Id, x.Class, x.M, false, k);
    }
    private const int ComesStep = 5; // looked at every half second. rule: m7-space-battle §Numbers (in the code)

    private Mover AsSeenBy(SpaceShip s, SpaceShip x) => x.Caught ? Mover.Drifting(x.Id, x.Class, x.M with { VX = 0, VY = 0 }) : x.EnginesOut ? Mover.Drifting(x.Id, x.Class, x.M)
        : x.Side == s.Side ? Mover.Known(x.Id, x.Class, x.M, s.YieldsTo == x.Id && s.OtherStops ? null : x.Plan, _done, LeavesFor(s, x))
        : Mover.Seen(x.Id, x.Class, x.M, x.Plan == null, Data.Params.PredictTicks);

    /// <summary>This shorter friend lies still only until it finds its way: it has a place of its own to go to, further off than it is long itself. rule: m7-space-battle §7.5</summary>
    private static bool LeavesFor(SpaceShip s, SpaceShip x) => x is { Plan: null, Adrift: false, Order: { Goes: true } o } && x.Class.LengthMm < s.Class.LengthMm
        && SpaceMath.Length(o.Points[^1].X - x.M.Xmm, o.Points[^1].Y - x.M.Ymm) > x.Class.LengthMm;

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
            if (x.Side == s.Side && !(s.Order is { Kind: SpaceOrderKind.Escort } e && e.Target == x.Id) || !Seen(s.Side, x) || x.M.Speed == 0 || Apart(s.M, x.M) < Clear(s, x) + NearMm || Slips(x, s, s.Order!)) continue;
            var o = AsSeenBy(s, x, s.Order!);
            for (int n = 0; n < Data.Params.PredictTicks && k + n < p.Frames.Length; n += 5)
                if (Apart(n == 0 ? s.M : p.Frames[k + n - 1].M, o.At(n)) < Clear(s, x)) 
                {
                    // somebody stands in the way for a moment: half a second later it looks again before it throws its way away; a small ship is there too soon for that. rule: m7-space-battle §10.12
                    if (!s.Class.Small && s.Order!.Kind == SpaceOrderKind.Attack && n > OnTicks && _done - s.WarnedAt > 2 * AgainTicks) { s.WarnedAt = _done; s.DodgeAt = Tick + AgainTicks; return false; }
                    s.MeetsAt = _done + n;
                    return true;
                }
        }
        return false;
    }

    /// <summary>
    /// Two friends worked out their ways at the same moment, or one came with another nose than was thought, or swung it since: their hulls lie over one another at rest, or will. The one that
    /// still flies looks for another place, of two that fly or lie the smaller one; this is the nose it has there. Null: its place is its own. rule: m7-space-battle §6.1, §7.5
    /// </summary>
    private int? LiesOver(SpaceShip s)
    {
        if (Data.Params.HullGapM < 0 || s.Order is not { Goes: true } o || s.PlannedTo < o.Points.Length - 1 || s.YieldsTo >= 0 || s.ShutBy >= 0 || RestOf(s) is not { } m) return null;
        foreach (var f in _ships)
        {
            if (f.Id == s.Id || f.Side != s.Side || f.Gone || f.Adrift && f.Berth == null || f.YieldsTo >= 0 || f.Order is { Goes: false } || RestOf(f) is not { } n || Apart(m, n) >= (s.Class.LengthMm + s.Class.WidthMm + f.Class.LengthMm + f.Class.WidthMm) / 2) continue;
            bool mine = f.Berth != null /* that one cannot turn there (order 216) */ || (s.Plan == null == (f.Plan == null) ? (s.Class.LengthMm, -s.Id).CompareTo((f.Class.LengthMm, -f.Id)) < 0 : s.Plan != null);
            if (mine && new Hulls(s.Class, m.H, f.Class, n.H).Air(m.Xmm - n.Xmm, m.Ymm - n.Ymm) < 0) return m.H;
        }
        return null;
    }

    /// <summary>Where it lies, or will when its plan is flown; null while that is open.</summary>
    private static Motion? RestOf(SpaceShip s) => s.Plan is { } p ? p.Rest.Speed == 0 && !p.OnlyStops ? p.Rest : null : s.M.Speed == 0 && s.Search == null ? s.M : null;

    /// <summary>The plan ends beside the ordered place because somebody lay there, and that ship is leaving. rule: m7-space-battle §7.5</summary>
    private bool PlaceIsFree(SpaceShip s)
    {
        if (s.Order is not { Goes: true } o || s.PlannedTo < o.Points.Length - 1) return false;
        var want = o.Points[^1];
        long off = s.Plan is { } p ? SpaceMath.Length(p.GoalX - want.X, p.GoalY - want.Y) : SpaceMath.Length(s.M.Xmm - want.X, s.M.Ymm - want.Y);
        if (off <= BetterPlaceMm) return false;
        var movers = Request(s, o).Movers;
        int? nose = o.Facing ?? s.LiesAs ?? (o.Points.Length > 1 ? SpaceMath.Direction(want.X - o.Points[^2].X, want.Y - o.Points[^2].Y) : null); // as the plan to it looked
        var place = _planner.FreePlace(s.Class, want, movers, s.M, null, true, nose);
        return SpaceMath.Length(place.X - want.X, place.Y - want.Y) < off - BetterPlaceMm && (s.ShutBy < 0 || _planner.HasWay(s.Class, s.M, new[] { place }, movers));
    }

    /// <summary>
    /// To a better place than the one its way leads to. A few metres are not worth a stop half way: the new way of a ship under way may be no more than five seconds later. One that still lies there,
    /// or has hardly begun, has nothing to stop. rule: m7-space-battle §7.5
    /// </summary>
    private void LookForPlace(SpaceShip s)
    {
        s.Search = _planner.Begin(Request(s, s.Order!), PlanReason.Blocked, onlyClear: true);
        if (s.M.Speed * 10 >= s.Class.TopSpeed) s.Search.NotAfter = s.Plan!.Arrive + SoonerTicks;
    }

    /// <summary>A new plan, taken only when it leads clear of everybody.</summary>
    private void Dodge(SpaceShip s, bool forFriend = false)
    {
        s.DodgeAt = Tick + DodgeTicks;
        if (forFriend && s.Order!.Kind == SpaceOrderKind.Attack && s.Attack.Lost) s.Search = _planner.Look(Request(s, s.Order), PlanReason.Blocked, true); // it hunts, and flies on as it does when there is no better flight. rule: m7-space-battle §6.1 (order 184)
        else if (s.Order!.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Escort) { int at = s.MeetsAt; MakePlan(s, PlanReason.Blocked); s.MeetsAt = at; }
        else { s.FoeMet = !forFriend; s.Search = _planner.Begin(Request(s, s.Order), PlanReason.Blocked, onlyClear: true, forFriend); }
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
            if (o.Hunts) GoesAtIt(s, o);
            s.Attack.UnseenSince = 0;
            if (!s.Attack.Lost) return;
            s.Attack = new AttackState { PassSide = s.Attack.PassSide };
            MakePlan(s, PlanReason.Target);
        }
        else if (o.Hunts && !Marked(s.Side, o.Target)) { if (s.InGas && HasWay(s) && Data.Params.RoundGasPercent > 0) return; /* it comes out of the cloud first. rule: m7-space-battle §10.9 */ if (!GoOn(s, o)) EndOrder(s, "lost"); } // rule: m7-space-battle §35.5
        else if (!s.Attack.Lost)
        {
            // behind a rock for a moment: the flight that was laid out goes on as long as it lasts
            if (s.Attack.UnseenSince == 0) s.Attack.UnseenSince = Tick;
            if (s.Plan != null && s.Search == null && !s.Attack.Pressing && Tick - s.Attack.UnseenSince < LostAheadTicks) return;
            MakePlan(s, PlanReason.Target);
        }
        else if (HasWay(s)) s.Attack.GiveUpAt = 0;
        // it has come there; or it has no way there, but somebody has seen that the place is empty. Without a way it goes on asking for one
        else if (s.Search == null && (s.RetryAt < 0 && s.ShutBy < 0 || !Marked(s.Side, o.Target)))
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
        WaitFor(s, InTheWay(s));
    }

    /// <summary>It says once who holds it up. rule: m7-space-battle §7.9</summary>
    private void WaitFor(SpaceShip s, int who)
    {
        if (s.WaitsFor != who) Tell(new ShipWaits(Tick, s.Id, (s.WaitsFor = who).Value), Own(s));
    }

    /// <summary>
    /// Two friends never hold each other up for long: the shorter one clears the way, of two of the same length the one with the higher number. A small ship does so
    /// as soon as a big one asks, others when neither has got on for three seconds. When it has no room for that itself, the other one backs off.
    /// rule: m7-space-battle §10.8
    /// </summary>
    private void AskForWay(SpaceShip s, int inWay, bool again = false)
    {
        if (inWay < 0 || Data.Params.YieldTicks == 0 || s.Berth != null) return;
        var f = _ships[inWay];
        if (f.Side != s.Side || f.Adrift || f.Order == null || s.YieldsTo >= 0 || f.YieldsTo >= 0 || s.JumpAt >= 0 || f.JumpAt >= 0) return;
        bool jam = again && ToPlaces(s, f) || Stuck(s) && Stuck(f) || s.ShutBy == f.Id && f.ShutBy == s.Id;
        if (!jam && s.ShutBy == inWay && Stuck(s) && f.Plan == null && f.Search == null && f.RetryAt < 0 && f.ShutBy < 0 && f.M.Speed == 0) { if (f.BoxedUntil <= Tick) Yield(f, s); return; } // it has nothing to do there but lie in the way
        if (!jam && (!(f.Class.Small && !s.Class.Small) || Chases(f) && !Stuck(s))) return;
        var (one, other) = (Turns(s.Order, f.Order) is int later ? later > 0 : s.Class.LengthMm != f.Class.LengthMm ? s.Class.LengthMm < f.Class.LengthMm : s.Id > f.Id) ? (s, f) : (f, s);
        if (one.BoxedUntil <= Tick) Yield(one, other);
        else if (jam && other.BoxedUntil <= Tick) Yield(other, one);
    }

    /// <summary>
    /// The way of a ship under way to a place is laid out: every smaller friend that it leads through clears it at once, not when the ship arrives. One under way
    /// itself lays its own way out anew, clear of this one, a big one on the way that it has as long as the other is more than 5 s off; one that lies there goes aside, and back when the ship has passed.
    /// Two big ones that got their orders in the same tick, each to a place: while the bigger one still looks for its first way the other keeps the one that it has, as long as they are more than 5 s apart. Those are given back, and asked
    /// again in the next tick; all others are asked once.
    /// rule: m7-space-battle §7.10
    /// </summary>
    private ImmutableArray<int> ClearTheWay(SpaceShip s, IEnumerable<SpaceShip> friends)
    {
        var later = ImmutableArray<int>.Empty;
        if (!HasWay(s) || s.YieldsTo >= 0 || s.Order is not { Kind: not (SpaceOrderKind.Escort or SpaceOrderKind.Stop or SpaceOrderKind.Behaviour) } || Data.Params.YieldTicks == 0) return later;
        foreach (var f in friends)
        {
            if (f.Id == s.Id || f.YieldsTo >= 0 || !Clears(f, s) || !Meets(s, s.Plan!, f)) continue;
            if (HasWay(f))
            {
                if (f.Plan!.Start >= _done) continue; // it has laid it out just now and reckons with this one
                bool far = BigFriends(s, f) && ToPlaces(s, f) && f.PlanFor == f.Order && MeetsIn(s, s.Plan!, f) > OnTicks;
                if (far && s.Search is { Why: PlanReason.Order } && f.ToldAt == s.ToldAt && Data.Params.WaitsForItsChoice) { later = later.Add(f.Id); continue; } // it may find a better one yet, and nobody gives up a good flight for one that is not flown
                MakePlan(f, PlanReason.Blocked);
                if (far && f.Search != null) f.Search.FliesOn = true;
                continue;
            }
            if (f.Search != null) continue; // it is laying out its way: it reckons with this one
            if (f.Order == null)
            {
                bool told = f.Told;
                f.OwnWill = true; Begins(f, SpaceOrder.Move(f.Id, (f.M.Xmm, f.M.Ymm)) with { Facing = f.M.H }); f.Told = told;
            }
            Yield(f, s);
        }
        return later;
    }

    private bool Meets(SpaceShip s, Plan p, SpaceShip f) => MeetsIn(s, p, f) >= 0;

    /// <summary>In how many ticks the flight comes into the friend's clear space, where that one flies then or lies; -1: never. One that is under way itself counts until it comes to rest.</summary>
    private int MeetsIn(SpaceShip s, Plan p, SpaceShip f)
    {
        for (int k = Math.Max(0, Tick - p.Start); k < p.Frames.Length && (!HasWay(f) || p.Start + k < f.Plan!.Arrive); k += LookTicks)
            if (Apart(p.Frames[k].M, f.Plan is { } g ? g.Frames[Math.Clamp(p.Start + k - g.Start, 0, g.Frames.Length - 1)].M : f.M) < Clear(s, f) + Planner.KeepOffMm) return Math.Max(0, p.Start + k - _done);
        return -1;
    }

    /// <summary>How near the rest of the flight comes to a place, and whether that is still ahead.</summary>
    private (long Least, bool Ahead) Passes(Plan p, long x, long y)
    {
        int from = Math.Clamp(Tick - p.Start, 0, p.Frames.Length - 1), at = from;
        long least = long.MaxValue;
        for (int k = from; k < p.Frames.Length; k += LookTicks)
            if (SpaceMath.Length(p.Frames[k].M.Xmm - x, p.Frames[k].M.Ymm - y) is var d && d < least) { least = d; at = k; }
        return (Math.Min(least, SpaceMath.Length(p.Rest.Xmm - x, p.Rest.Ymm - y)), at > from);
    }

    /// <summary>It flies at an enemy: it goes on with that, unless a friend is stuck behind it. rule: m7-space-battle §10.8</summary>
    private static bool Chases(SpaceShip s) => s.Attack.Post.Kind == PostKind.Closing && HasWay(s);

    private bool Stuck(SpaceShip s) => s.StuckSince >= 0 && Tick - s.StuckSince >= StuckTicks;

    private void Yield(SpaceShip s, SpaceShip to)
    {
        s.YieldsTo = to.Id; s.YieldsUntil = Tick + Data.Params.YieldTicks; s.OtherStops = false;
        if (HasYielded(s)) { s.YieldsTo = -1; return; }
        WaitFor(s, to.Id);
        MakePlan(s, PlanReason.Blocked);
    }

    /// <summary>
    /// It found no room to clear the way: it tries once more as if the other one braked, and the safe stop makes that one do so. Then it goes on with its own
    /// order, and when the other one is stuck as well that one backs off.
    /// </summary>
    private void BoxedIn(SpaceShip s)
    {
        var other = _ships[s.YieldsTo];
        if (!s.OtherStops && other.Plan != null && ToPlaces(s, other)) { s.OtherStops = true; MakePlan(s, PlanReason.Blocked); return; }
        s.YieldsTo = -1; s.BoxedUntil = Tick + Data.Params.YieldTicks;
        if (Stuck(other) && other.Order != null && other.YieldsTo < 0 && other.BoxedUntil <= Tick) Yield(other, s);
        MakePlan(s, PlanReason.Blocked);
    }

    /// <summary>Where the ship lies as seen from the other one on its way: how far ahead of it, how far to the right, and which way that is.</summary>
    private (long Ahead, long Aside, int Way) BesideTheWay(SpaceShip s, SpaceShip other)
    {
        var to = Bound(other);
        int way = to == (other.M.Xmm, other.M.Ymm) ? other.M.H : SpaceMath.Direction(to.X - other.M.Xmm, to.Y - other.M.Ymm);
        long dx = s.M.Xmm - other.M.Xmm, dy = s.M.Ymm - other.M.Ymm, sin = SpaceMath.Sin(way), cos = SpaceMath.Cos(way);
        return (SpaceMath.Scale(dx, sin) + SpaceMath.Scale(dy, cos), SpaceMath.Scale(dx, cos) - SpaceMath.Scale(dy, sin), way);
    }

    /// <summary>The place a ship is bound for: its target, else where its plan has taken it a clear space further on, else its next waypoint.</summary>
    private (long X, long Y) Bound(SpaceShip s)
    {
        if (s.Order is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort } a) return Seen(s.Side, _ships[a.Target]) ? (_ships[a.Target].M.Xmm, _ships[a.Target].M.Ymm) : (s.M.Xmm, s.M.Ymm);
        if (s.YieldsTo < 0 && HasOpenWay(s))
            for (int k = Math.Max(0, _done - s.Plan!.Start); k < s.Plan.Frames.Length; k += LookTicks)
                if (Apart(s.M, s.Plan.Frames[k].M) > _apart) return (s.Plan.Frames[k].M.Xmm, s.Plan.Frames[k].M.Ymm);
        return s.Order is { Points.IsDefaultOrEmpty: false } o ? o.Points[s.Leg] : (s.M.Xmm, s.M.Ymm);
    }

    private bool HasYielded(SpaceShip s)
    {
        var other = _ships[s.YieldsTo];
        if (Tick >= s.YieldsUntil && !(ToPlaces(s, other) && s.Plan != null) || other.Gone || other.Adrift) return true;
        if (ToPlaces(s, other) && HasOpenWay(other)) return Passes(other.Plan!, s.M.Xmm, s.M.Ymm).Least > Clear(s, other) + NearMm;
        var (ahead, aside, _) = BesideTheWay(s, other);
        return Math.Abs(aside) > Clear(s, other) + NearMm || ahead < 0 && Apart(s.M, other.M) > Clear(s, other) + NearMm;
    }

    /// <summary>Both are under way to places: such a way has an end, a fight has none.</summary>
    private static bool ToPlaces(SpaceShip s, SpaceShip other) => s.Order is { Goes: true } && other.Order is { Goes: true };

    /// <summary>The ship lies beside the way of a friend that is under way to a place and has not passed yet, and it is under way to a place itself.</summary>
    private bool StillComes(SpaceShip s)
    {
        var other = _ships[s.YieldsTo];
        return ToPlaces(s, other) && HasOpenWay(other) && !Stuck(other) && Passes(other.Plan!, s.M.Xmm, s.M.Ymm).Ahead;
    }

    /// <summary>The rest of that friend's flight leads through the place it wants to go back to: there it would lie in its way again, and the big one would stop for it. rule: m7-space-battle §10.8 (order 217)</summary>
    private bool PassesItsPlace(SpaceShip s)
    {
        var other = _ships[s.YieldsTo];
        if (s.Order is not { Goes: true } o || other.Plan is not { } flight) return false;
        var (least, ahead) = Passes(flight, o.Points[^1].X, o.Points[^1].Y);
        return ahead && least < Clear(s, other) + Planner.KeepOffMm;
    }

    /// <summary>
    /// Off to the side on which it already is, far enough for the other one to pass, on the slant that takes the least time to turn to and to fly, bow or stern
    /// first; when there is no way to that, straight aside, then straight away from the other one.
    /// </summary>
    private Search BeginYield(SpaceShip s, SpaceOrder order, PlanReason why, bool onlyClear = false)
    {
        var o = _ships[s.YieldsTo].M;
        var (_, aside, way) = BesideTheWay(s, _ships[s.YieldsTo]);
        int abeam = SpaceMath.Wrap((long)way + (aside >= 0 ? SpaceMath.QuarterTurn : -SpaceMath.QuarterTurn)), away = SpaceMath.Direction(s.M.Xmm - o.Xmm, s.M.Ymm - o.Ymm);
        long off = Math.Max(NearMm, Clear(s, _ships[s.YieldsTo]) + LeavesMm - Math.Abs(aside)), top = Math.Max(1, Flight.TopSpeed(s.Class, s.EngineHits)), least = long.MaxValue;
        (long X, long Y) At(int to, long d) => (s.M.Xmm + SpaceMath.Scale(d, SpaceMath.Sin(to)), s.M.Ymm + SpaceMath.Scale(d, SpaceMath.Cos(to)));
        var aslant = At(abeam, off);
        for (int slant = -YieldSlant; slant <= YieldSlant; slant += YieldSlant / 3)
        {
            int to = SpaceMath.Wrap((long)abeam + slant), turn = Math.Abs(SpaceMath.Delta(s.M.H, to));
            if (Math.Abs(SpaceMath.Delta(away, to)) > SpaceMath.QuarterTurn) continue; // never nearer to the other one
            long d = off * 1000 / Math.Max(1, SpaceMath.Scale(1000, SpaceMath.Cos(SpaceMath.Wrap(slant)))), quarter = s.Class.QuarterTicks;
            long bow = turn * quarter / SpaceMath.QuarterTurn + d * 1000 / top, stern = (SpaceMath.HalfTurn - turn) * quarter / SpaceMath.QuarterTurn + d * 100_000 / (top * Data.Params.BackSpeedPercent);
            if (Math.Min(bow, stern) < least) { least = Math.Min(bow, stern); aslant = At(to, d); }
        }
        var places = new List<(long X, long Y)>();
        if (ToPlaces(s, _ships[s.YieldsTo]) && HasOpenWay(_ships[s.YieldsTo])) places.AddRange(OffTheWay(s, _ships[s.YieldsTo].Plan!, Clear(s, _ships[s.YieldsTo])));
        places.Add(aslant); places.Add(At(abeam, off)); places.Add(At(away, Clear(s, _ships[s.YieldsTo]) + LeavesMm));
        return _planner.Yield(Yielding(Request(s, order)), why, onlyClear, places.ToArray());
    }

    /// <summary>The nearest places beside the whole of a friend's flight, those first that the ship reaches soonest, bow or stern first.</summary>
    private IEnumerable<(long X, long Y)> OffTheWay(SpaceShip s, Plan p, long clear)
    {
        long top = Math.Max(1, Flight.TopSpeed(s.Class, s.EngineHits)), quarter = s.Class.QuarterTicks;
        var found = new List<(long Ticks, long X, long Y)>();
        for (int to = 0; to < 2 * SpaceMath.HalfTurn; to += OffStep)
        {
            int turn = Math.Abs(SpaceMath.Delta(s.M.H, to));
            for (long d = NearMm; d <= 3 * clear; d += NearMm)
            {
                long x = s.M.Xmm + SpaceMath.Scale(d, SpaceMath.Sin(to)), y = s.M.Ymm + SpaceMath.Scale(d, SpaceMath.Cos(to));
                if (Passes(p, x, y).Least <= clear + 2 * NearMm) continue;
                long bow = turn * quarter / SpaceMath.QuarterTurn + d * 1000 / top, stern = (SpaceMath.HalfTurn - turn) * quarter / SpaceMath.QuarterTurn + d * 100_000 / (top * Data.Params.BackSpeedPercent);
                found.Add((Math.Min(bow, stern), x, y));
                break;
            }
        }
        return found.OrderBy(f => f.Ticks).Take(MostOff).Select(f => (f.X, f.Y));
    }

    private static PlanRequest Yielding(PlanRequest q) => q with { MaySpin = true, Astern = null, Facing = null };

    /// <summary>The nearest ship its side sees, when it is near enough to hold it up; -1 = a rock or the edge does.</summary>
    private int InTheWay(SpaceShip s)
    {
        SpaceShip? best = null;
        long least = long.MaxValue, more = Flight.Slide(s.Class, s.M.Speed) + LeavesMm;
        foreach (var x in _ships) if (x.Id != s.Id && Seen(s.Side, x) && Apart(s.M, x.M) is var d && d < Math.Min(least, Clear(s, x) + more)) { least = d; best = x; }
        return best?.Id ?? -1;
    }

    /// <summary>The ship that a way out was laid round, by the place where the two would have met: the seen one that is nearest to it.</summary>
    private SpaceShip? MetAt(SpaceShip s, long x, long y) => _ships.Where(o => o.Id != s.Id && Seen(s.Side, o)).MinBy(o => SpaceMath.Length(o.M.Xmm - x, o.M.Ymm - y));

    private void KeepMoving()
    {
        foreach (var s in _ships)
        {
            if (s.Gone || s.Adrift || s.Search != null || s.RetryAt >= 0 || s.Order is not { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort }) continue;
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
        bool waits = WaitsForShield(s, t, s.Waiting);
        if (waits != s.Waiting) { s.Waiting = waits; if (waits) Tell(new ShipWaits(Tick, s.Id, ForShield), Own(s)); MakePlan(s, PlanReason.Target); return; }
        if (waits) { s.LookAt = Tick + ThinkTicks; KeepPost(s, t, WaitOf(s, t), null); return; }
        if (ThinkBehind(s, t)) return;
        KeepRange(s);
        if (s.Search == null && StandsUnderFire(s)) { s.LookAt = Tick + ThinkTicks; MakePlan(s, PlanReason.Target); return; } // rule: m7-space-battle §10.7
        bool closes = Closes(s, t);
        if (closes || AttackFlights.Hounds(s.Class, t.Class))
        {
            s.LookAt = Tick + ThinkTicks;
            if (closes == (s.Attack.Post.Kind == PostKind.Closing)) KeepPost(s, t, closes ? s.Attack.Post : SternOf(s, t), null); else MakePlan(s, PlanReason.Target);
            return;
        }
        if (s.Attack.Post.Kind == PostKind.Closing) { MakePlan(s, PlanReason.Target); return; } // it has come near enough
        long d = Apart(s.M, t.M);
        if (_attacks.Clouded(s.M, t.M))
        {
            // it goes on out of the cloud, and does not stay in there because its target has come into reach. rule: m7-space-battle §10.9
            s.LookAt = Tick + ThinkTicks;
            if (s.Search == null && !(s.Attack.Leaves && HasWay(s))) MakePlan(s, PlanReason.Target);
            return;
        }
        if (!s.Class.SideOn && Data.Params.PressPercent > 0) { ThinkPress(s, t, d); return; }
        if (s.Plan == null || s.Plan == s.Waits)
        {
            // at rest: a bow-on ship is content anywhere between too near and too far; too far is half way from good range to its longest reach
            if (s.Class.SideOn || d > (s.Flies.GoodRangeMm + (long)s.Flies.LongReachMm) / 2 || d < _attacks.BackOffMm(s.Flies)) MakePlan(s, PlanReason.Target);
            return;
        }
        if (!s.Class.SideOn && d < _attacks.BackOffMm(s.Flies)) { if (!s.Attack.BackingOff) MakePlan(s, PlanReason.Target); return; }
        if (s.Attack.Approaching)
        {
            if (_attacks.Near(s.Flies, d)) { MakePlan(s, PlanReason.Target); return; }
        }
        // the way round is laid out two minutes ahead, and laid out on in good time
        else if (s.Class.SideOn && (s.Attack.Holding || s.Plan.Arrive - Tick < RoundOnTicks))
        {
            if (s.Attack.Pressing && s.Plan.Frames.Length < PressOnTicks && !RunsOut(s.Plan, PressOnTicks) && !Lies(s)) return;
            s.LookAt = Tick + HoldThinkTicks;
            // slow, but on a way out, or it turns on the spot and will go then: it goes on with that, unless it can fly round the target at once. rule: m7-space-battle §10.6
            if (s.Attack.Holding && Planner.Crawls(s.Class, s.EngineHits, s.M) && !Strayed(s, t, d) && (s.Attack.Pressing ? !RunsOut(s.Plan, PressOnTicks) && s.Plan.Frames[^1].M.Speed * 10 >= s.Class.TopSpeed : s.Plan.Arrive - Tick > PressOnTicks))
                s.Search = _attacks.Begin(Request(s, s.Order!), t.Id, s.Attack.PassSide, 0, PlanReason.Target, onlyClear: true);
            else if (s.Attack.Holding && !s.Attack.Pressing && KeepsSpot(s, t)) s.Search = _attacks.Begin(Request(s, s.Order!), t.Id, s.Attack.PassSide, 0, PlanReason.Target, onlyClear: true);
            else MakePlan(s, PlanReason.Target);
            return;
        }
        if (!Strayed(s, t, d) || s.Class.SideOn && s.Attack.Approaching && KeepsSpot(s, t))
        {
            if (s.Attack.Approaching && Tick % LingerTicks < ThinkTicks && CreepsUp(s)) { s.Search = _attacks.Begin(Request(s, s.Order!), t.Id, s.Attack.PassSide, 0, PlanReason.Target, onlyClear: true); s.Search.NotAfter = s.Plan.Arrive - SoonerTicks; }
            return;
        }
        // a bow-on ship that has come within its range brakes here, nose on the target, and does not run after a better place
        if (!s.Class.SideOn && d <= s.Flies.GoodRangeMm)
        {
            if (!s.B.Main || s.B.MainTicks >= Data.Params.MinBurnTicks) { s.Plan = null; Landfall(s); }
        }
        else MakePlan(s, PlanReason.Target);
    }

    /// <summary>It kept its way when the target flew elsewhere than expected, and by now that way leads away from it: it looks for a new one. rule: m7-space-battle §10.12</summary>
    private bool HoldsOnTooLong(SpaceShip s, SpaceShip t) => HasWay(s) && s.Attack.ExpectedFrom > s.Plan!.Start && _planner.Leaves(s.Flies, s.Plan, _done - s.Plan.Start, AsSeenBy(s, t));

    private const long SpotSlackMm = 300_000; // the hulls reach out from their middles: so much further than its longest gun a place may lie. rule: m7-space-battle §10.11

    /// <summary>
    /// It is on its way to a place from which it will be able to fire, also at where the target goes now: it does not change its mind on the way. rule: m7-space-battle §10.11
    /// </summary>
    private bool KeepsSpot(SpaceShip s, SpaceShip t)
    {
        if (!HasWay(s) || s.Plan!.Arrive - Tick < RoundOnTicks / 10) return false;
        var seen = AsSeenBy(s, t);
        var then = seen.At(s.Plan.Arrive - Tick);
        if (SpaceMath.Length(then.Xmm - s.Plan.GoalX, then.Ymm - s.Plan.GoalY) > s.Class.LongReachMm + SpotSlackMm || !Scene.Open(s.Plan.GoalX, s.Plan.GoalY, s.Class.OverStoneMm, then.Xmm, then.Ymm, t.Class.OverStoneMm)) return false;
        s.Attack.Expected = seen; s.Attack.ExpectedFrom = _done;
        return true;
    }

    /// <summary>
    /// The way to its target takes much longer than the straight one would with a turn: stern first for two minutes, for example, because friends stood in front when it was ordered.
    /// It looks again whether there is a sooner one by now. rule: m7-space-battle §10.11
    /// </summary>
    private bool CreepsUp(SpaceShip s)
    {
        if (!HasWay(s)) return false;
        long dx = s.Plan!.GoalX - s.M.Xmm, dy = s.Plan.GoalY - s.M.Ymm, turn = Math.Abs(SpaceMath.Delta(s.M.H, SpaceMath.Direction(dx, dy)));
        long straight = SpaceMath.Length(dx, dy) * 1000 / Flight.TopSpeed(s.Class, s.EngineHits) + s.Class.QuarterTicks * turn / SpaceMath.QuarterTurn + s.Class.BurnTicks;
        return s.Plan.Arrive - Tick > straight * CreepsPercent / 100 + SoonerTicks;
    }

    private const int CreepsPercent = 130; // of the straight way with the turn to it, the burn and the stop. rule: m7-space-battle §10.11

    /// <summary>The target is not where the plan took it to be; far away a small shift does not matter yet. rule: m7-space-battle §7.6</summary>
    private bool Strayed(SpaceShip s, SpaceShip t, long d) => Apart(s.Attack.Expected!.At(_done - s.Attack.ExpectedFrom), t.M) > Math.Max(Data.Params.ReplanTargetM * 1000L, d / 10);

    /// <summary>A bow-on ship in range is never done: it looks again where it should be. rule: m7-space-battle §10.3</summary>
    private void ThinkPress(SpaceShip s, SpaceShip t, long d)
    {
        if (s.Plan == null || s.Plan == s.Waits) s.LookAt = Tick + HoldThinkTicks;
        else if (!s.Attack.Pressing && !_attacks.CanPress(s.Flies, s.M, t.Class, t.M) && KeepsSpot(s, t)) return; // it goes round something, for a while also away from its target: where that leads it will be able to fire. rule: m7-space-battle §10.12
        else if (_planner.GoesAway(s.Flies, s.M, t.M) && Tick - s.Plan.Start > ThinkTicks) { } // the target went another way than expected: no longer away from it
        else if (s.Attack.Pressing ? !Strayed(s, t, d) && (s.Plan.Rest.Speed == 0 && Data.Params.WayPercent == 0 || !RunsOut(s.Plan, PressOnTicks) && !Lies(s)) : !Strayed(s, t, d) && !_attacks.CanPress(s.Flies, s.M, t.Class, t.M)) return;
        else if (!s.Attack.Pressing)
        {
            // it flies round something: it goes on with that until the straight way is free for a while
            s.LookAt = Tick + HoldThinkTicks;
            if (!Strayed(s, t, d)) { s.Search = _attacks.Begin(Request(s, s.Order!), t.Id, 0, 0, PlanReason.Target, onlyClear: true); return; }
        }
        else if (!Strayed(s, t, d) && !RunsOut(s.Plan, PressOnTicks) && s.Plan.Frames[^1].M.Speed * 10 >= s.Class.TopSpeed)
        {
            // it turns on the spot and will go then: it turns on, unless there is a way that it can take at once
            s.Search = _attacks.Begin(Request(s, s.Order!), t.Id, 0, 0, PlanReason.Target, onlyClear: true);
            return;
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
        bool guards = Fights(s) && Nth(s, o) == 0 && _ships.Any(x => Hounded(s, x, f) && Remembered(s.Side, x)); // the first of the escorts that can shoot looks to the small enemies only
        foreach (var x in _ships)
        {
            if (x.Side == s.Side || !Remembered(s.Side, x) || guards && !Hounded(s, x, f)) continue;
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
        KeepPost(s, f, PostOf(s, s.Order), ThreatTo(s));
    }

    /// <summary>A flight beside another ship is laid out on in good time, and anew when the place is not where it was expected. rule: m7-space-battle §8 (Escort), §10.10</summary>
    private void KeepPost(SpaceShip s, SpaceShip f, Post post, Mover? threat)
    {
        if (post.Kind != PostKind.Guard && s.Search == null && StandsUnderFire(s)) { MakePlan(s, PlanReason.Target); return; }
        if (s.Plan == null || s.Plan == s.Waits || s.Plan.Arrive - Tick < EscortOnTicks) { MakePlan(s, PlanReason.Target); return; }
        var place = post.At(AsSeenBy(s, f), threat, 0);
        var was = s.Attack.Expected == null ? place : s.Attack.Post.At(s.Attack.Expected, s.Attack.Threat, _done - s.Attack.ExpectedFrom);
        // from far away one that waits need not know its place to the metre: a way that is laid out from end to end is not thrown away for that
        long off = post.Kind == PostKind.Waiting ? Math.Max(EscortOffMm, SpaceMath.Length(place.X - s.M.Xmm, place.Y - s.M.Ymm) / WaitOffShare) : EscortOffMm;
        if (SpaceMath.Length(place.X - was.X, place.Y - was.Y) > off || post.Kind == PostKind.Closing && HoldsOnTooLong(s, f)) MakePlan(s, PlanReason.Target);
    }

    /// <summary>It has been struck in the last few seconds: a small ship does not lie still then. rule: m7-space-battle §10.7</summary>
    private bool IsUnderFire(SpaceShip s) => Tick - s.LastHit <= UnderFireTicks;
    private const int UnderFireTicks = 50; // rule: m7-space-battle §10.7 (order 174)

    /// <summary>A small ship that is being struck, hardly moves and will not for a while. rule: m7-space-battle §10.7</summary>
    private bool StandsUnderFire(SpaceShip s) => _planner.NeverStands(s.Class) && IsUnderFire(s) && s.M.Speed * 10 < s.Class.TopSpeed
        && (s.Plan is not { } p || p.Frames[Math.Min(Math.Max(0, Tick - p.Start) + Data.Params.SmallStandTicks, p.Frames.Length - 1)].M.Speed * 10 < s.Class.TopSpeed);

    /// <summary>The place that an escort takes to be its own right now; null for any other ship, and while it has not made up its mind. rule: m7-space-battle §8 (Escort)</summary>
    public (long X, long Y)? EscortPlace(int ship) => _ships[ship] is { Gone: false, Order.Kind: SpaceOrderKind.Escort, Attack: { Expected: { } friend } a } ? a.Post.At(friend, a.Threat, _done - a.ExpectedFrom) : null;

    /// <summary>
    /// Where an escort flies. With an enemy in sight beside its friend, on the side that was ordered; when that enemy is after the friend's engines, at its stern.
    /// With none it scouts ahead of the friend's bow, but no further than its CIWS covers a friend that has too little of its own. Several spread out to both sides, by id. One without a gun, or one that has to come home, does neither: it keeps its side, counted from the
    /// friend's bow then. rule: m7-space-battle §8 (Escort), §14.16, §19.6 (order 230)
    /// </summary>
    private Post PostOf(SpaceShip s, SpaceOrder order)
    {
        int nth = Nth(s, order);
        if (s.Threat >= 0 && nth == 0 && Fights(s) && Hounded(s, _ships[s.Threat], _ships[order.Target])) return Hounder.Guard(s.Class, s.EngineHits, _ships[order.Target].Class, Data.Params);
        bool covers = s.Class.CiwsReachMm > 0 && Lacks(_ships[order.Target]);
        if (s.Threat >= 0 || !Fights(s)) return new Post(order.Bearing, Math.Max((covers ? Data.Params.EscortCoverM : Data.Params.EscortM) * 1000L, Data.Params.ClearMm(s.Class, _ships[order.Target].Class) + Hounder.GuardSpareMm));
        return new Post((nth % 2 == 1 ? 1 : -1) * ((nth + 1) / 2) * Data.Params.EscortSpreadDegrees * SpaceMath.Degree, (covers ? Data.Params.EscortCoverM : Data.Params.EscortAheadM) * 1000L);
    }

    /// <summary>How many escorts of the same friend that can shoot come before it, by id: the first one guards the stern.</summary>
    private int Nth(SpaceShip s, SpaceOrder order) => _ships.Count(f => f.Id < s.Id && !f.Gone && Fights(f) && f.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == order.Target);

    /// <summary>The fight is about getting this ship home. rule: m7-space-battle §31.7</summary>
    private bool ComesHome(SpaceShip s) => Scene.Task?.BringsHome(s.Id) == true;

    /// <summary>It can shoot, and nobody has to bring it home: only such a one scouts, guards a stern, and goes when all are sent. rule: m7-space-battle §19.6 (order 230)</summary>
    private bool Fights(SpaceShip s) => s.Armed && !ComesHome(s);

    /// <summary>This enemy goes for the engines of the friend, and they still run. rule: m7-space-battle §8 (Escort)</summary>
    private static bool Hounded(SpaceShip s, SpaceShip enemy, SpaceShip friend) => enemy.Side != s.Side && !friend.EnginesOut && AttackFlights.Hounds(enemy.Class, friend.Class);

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
        return t == null ? s.WatchNose >= 0 ? s.WatchNose : null : StrongSide(s, t.M);
    }

    /// <summary>The heading with its strong side to somebody there, the nearer one of the two.</summary>
    private static int StrongSide(SpaceShip s, in Motion t)
    {
        int to = SpaceMath.Direction(t.Xmm - s.M.Xmm, t.Ymm - s.M.Ymm);
        if (!s.Class.SideOn) return to;
        int port = SpaceMath.Wrap((long)to + SpaceMath.QuarterTurn), starboard = SpaceMath.Wrap((long)to - SpaceMath.QuarterTurn); // the nose with the target on that side
        return Math.Abs(SpaceMath.Delta(s.M.H, port)) <= Math.Abs(SpaceMath.Delta(s.M.H, starboard)) ? port : starboard;
    }

    /// <summary>
    /// A ship that has come to its place does not lie there with its back to the enemy: when its strong side has been well off the nearest enemy ship that it sees or remembers for five seconds,
    /// it turns there once, and then lies still again. Not one that was told which way to look, nor one that keeps quiet. rule: m7-space-battle §10.4
    /// </summary>
    private void KeepWatch(SpaceShip s)
    {
        bool rests = !s.Gone && !s.Adrift && s.Plan == null && s.Search == null && s.RetryAt < 0 && s.ShutBy < 0 && s.YieldsTo < 0 && s.Order is { Goes: true, Facing: null } && s.Behaviour != SpaceBehaviour.Passive;
        long best = Data.Params.WatchM * 1000L + 1;
        Motion? at = null;
        if (rests)
            foreach (var x in _ships)
            {
                if (x.Side == s.Side || !Seen(s.Side, x) && !(_marks[s.Side].Length > 0 && _marks[s.Side][x.Id].Shown)) continue;
                var m = Seen(s.Side, x) ? x.M : _marks[s.Side][x.Id].M;
                if (Apart(s.M, m) is var d && d < best) { best = d; at = m; }
            }
        if (at is not { } t) { s.WatchNose = s.WatchSince = -1; return; }
        if (s.WatchNose >= 0) { if (s.M.H == s.WatchNose && s.M.W == 0) s.WatchNose = s.WatchSince = -1; return; }
        int nose = StrongSide(s, t);
        if (Math.Abs(SpaceMath.Delta(s.M.H, nose)) <= WatchDegrees * SpaceMath.Degree) s.WatchSince = -1;
        else if (s.WatchSince < 0) s.WatchSince = Tick;
        else if (Tick - s.WatchSince >= WatchTicks) s.WatchNose = nose;
    }

    private const int WatchDegrees = 45, WatchTicks = 50; // rule: m7-space-battle §10.4

    // ---- the work on the plans, shared out over the ticks. rule: m7-space-battle §7.4

    private Search Begin(SpaceShip s, SpaceOrder order, int side, PlanReason why) => s.YieldsTo >= 0 && order == s.Order ? BeginYield(s, order, why) : order.Kind switch
    {
        SpaceOrderKind.Attack when order != s.Order || !s.Attack.Lost => _attacks.Begin(Request(s, order), order.Target, side, Flow(s, order.Target), why),
        SpaceOrderKind.Attack => _planner.Look(Request(s, order), why),
        SpaceOrderKind.Escort => BeginEscort(s, order, why),
        _ => _planner.Begin(Request(s, order), why),
    };

    private Search BeginEscort(SpaceShip s, SpaceOrder order, PlanReason why)
    {
        ChooseThreat(s, order);
        return _attacks.Escort(Request(s, order), order, PostOf(s, order), why);
    }

    /// <summary>
    /// A small ship flies straight at a target that its guns do not reach. When the target is armoured and no faster than itself, it goes for its stern at once.
    /// rule: m7-space-battle §10.7, §10.10
    /// </summary>
    private bool Closes(SpaceShip s, SpaceShip t)
    {
        if (!s.Class.Small || AttackFlights.Hounds(s.Class, t.Class) && !Faster(s, t)) return false;
        bool closes = s.Attack.Post.Kind == PostKind.Closing && s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == t.Id, faster = Faster(s, t);
        if (faster && (!t.Class.Armoured || t.M.Speed * 100 > Flight.TopSpeed(s.Class, s.EngineHits) * RunsPercent)) return true;
        // a target that is slower: this ship is fast, and needs room to turn off
        return Apart(s.M, t.M) * 100 > s.Class.LongReachMm * (closes ? faster ? ClosedInPercent : 100L : faster ? 100L : FarOffPercent);
    }

    /// <summary>
    /// A ship that has only CIWS can do nothing to an armoured one whose shield is up: until that has fallen it waits out of reach of its guns, and goes back there when the shield is
    /// back. rule: m7-space-battle §19.6
    /// </summary>
    private bool WaitsForShield(SpaceShip s, SpaceShip t, bool waits) => Data.Params.GoInShieldPercent < 100 && AttackFlights.Hounds(s.Class, t.Class)
        && (waits ? t.Shield * 100 > t.Class.ShieldMilli * Data.Params.GoInShieldPercent : t.Shield * 100 >= t.Class.ShieldMilli * Data.Params.WaitShieldPercent);

    /// <summary>
    /// Where it waits: on the far side of the target from the biggest friend that attacks it, for its bow will point there; with no such friend straight astern of it. Several beside each
    /// other, by id. rule: m7-space-battle §19.6
    /// </summary>
    private Post WaitOf(SpaceShip s, SpaceShip t)
    {
        var friend = _ships.Where(f => f.Side == s.Side && !f.Gone && !f.Class.Small && f.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == t.Id).OrderByDescending(f => f.Class.LengthMm).ThenBy(f => f.Id).FirstOrDefault();
        int side = friend == null ? SpaceMath.Wrap((long)t.M.H + SpaceMath.HalfTurn) : SpaceMath.Direction(t.M.Xmm - friend.M.Xmm, t.M.Ymm - friend.M.Ymm);
        return Hounder.Wait(s.Class, Data.Params, t.Class, side, Hounds(s, t).Nth);
    }

    /// <summary>The place behind an armoured target; several small ships of a side that are after the same one spread out, by id. rule: m7-space-battle §10.10</summary>
    private Post SternOf(SpaceShip s, SpaceShip t)
    {
        var (nth, of) = Hounds(s, t);
        return _attacks.Stern(s.Class, t.Class, nth, of);
    }

    /// <summary>The how manieth of how many small ships of its side it is that are after the same target.</summary>
    private (int Nth, int Of) Hounds(SpaceShip s, SpaceShip t)
    {
        int nth = 0, of = 1;
        foreach (var f in _ships)
        {
            if (f.Id == s.Id || f.Side != s.Side || f.Gone || f.EnginesOut || f.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != t.Id || !AttackFlights.Hounds(f.Class, t.Class)) continue;
            of++;
            if (f.Id < s.Id) nth++;
        }
        return (nth, of);
    }

    /// <summary>All side-on ships of a side go round the same target the same way round, so that they do not meet head on: the first of them decides. rule: m7-space-battle §10.3</summary>
    private int Flow(SpaceShip s, int target)
    {
        foreach (var f in _ships)
        {
            if (f.Id == s.Id) return 0;
            if (!f.Gone && f.Side == s.Side && f.Class.SideOn && !f.EnginesOut && f.Attack.PassSide != 0 && f.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == target) return f.Attack.PassSide;
        }
        return 0;
    }

    private void MakePlan(SpaceShip s, PlanReason why)
    {
        if (s.Order is { Kind: SpaceOrderKind.Attack } o && !s.Attack.Lost && !Seen(s.Side, _ships[o.Target]))
        {
            var last = _marks[s.Side][o.Target].M;
            var (x, y) = ((last.X + LostAheadTicks * last.VX) / 1000, (last.Y + LostAheadTicks * last.VY) / 1000);
            // it does not wait in the gas, where it sees nothing: it stops outside, where it saw the target last. rule: m7-space-battle §10.9
            if (Data.Params.Fog && Sight.CloudsAt(x, y) != 0) (x, y) = _planner.OutOfGas(s.Class, last.Xmm, last.Ymm);
            else if (o.Hunts) (x, y) = Abreast(s, o, x, y);
            (x, y) = _planner.Reachable(s.Class, (x, y), Starts(s)); // ten seconds on it may be inside a rock or off the field: no way leads there
            s.Attack = new AttackState { PassSide = s.Attack.PassSide, Lost = true, LastX = x, LastY = y };
        }
        s.RetryAt = -1; s.MeetsAt = 0;
        s.Search = s.Order == null || s.Adrift ? null : Begin(s, s.Order, s.Attack.PassSide, why);
    }

    /// <summary>
    /// The trial flights of this tick, as many for each side, so that nobody's plans come later because of what an enemy out of sight works out: orders given
    /// just now come first, then all other searches in equal shares, each at least one trial. Counted in ticks flown ahead, never timed, so that the battle is
    /// the same on every machine. In a big battle a side's share is smaller, and when it is used up the others wait for the next tick: the ship
    /// whose last turn is longest ago comes first. rule: m7-space-battle §7.4 (The work is shared out)
    /// </summary>
    private void PlanAhead()
    {
        bool turns = _planner.Haste = Many;
        for (int side = 0; side < 2; side++)
        {
            long left = StepsPerTick;
            foreach (bool fresh in new[] { true, false })
            {
                bool any = false; // one of each kind gets its turn in every tick
                var mine = _ships.Where(s => s.Side == side && s.Search is { } w && (w.Best == null && w.On == null && !w.HasFlight) == fresh && !WaitsForFriend(s, w)).OrderBy(s => s.Order?.Turn ?? 0).ToList(); // in a formation one after the other. rule: m7-space-battle §25.3
                int open = mine.Count;
                foreach (var s in turns ? mine.OrderBy(s => s.LastTurn).ToList() : mine)
                {
                    if (turns && any && left == 0) break;
                    long before = _planner.Steps;
                    any = true; s.LastTurn = Tick;
                    Work(s, s.Search!, left / open--);
                    left = Math.Max(0, left - (_planner.Steps - before));
                }
            }
        }
    }

    private bool Many => _ships.Count(s => !s.Gone) > AllAtOnce;

    /// <summary>The ticks one side may fly ahead in a tick of the battle. rule: m7-space-battle §7.4 (The work is shared out)</summary>
    private long StepsPerTick => _ships.Count(s => !s.Gone) is var n && n > AllAtOnce ? (long)Data.Params.PlanStepsPerTick * AllAtOnce / (n * BigShare) : Data.Params.PlanStepsPerTick;

    /// <summary>An escort lays its way out beside its friend's: when both get their orders together, the friend's way is worked out first. rule: m7-space-battle §8 (Escort)</summary>
    private bool WaitsForFriend(SpaceShip s, Search w) => _done - w.Since < FriendTicks && (s.Order is { Kind: SpaceOrderKind.Escort } o && _ships[o.Target].Search is { Why: PlanReason.Order }
        || s.Order is { Turn: > 0 } && _ships.Any(f => !f.Gone && Turns(f.Order, s.Order) < 0 && f.Search is { Why: PlanReason.Order, Best: null })
        || w.Why == PlanReason.Order && FirstOf(s) is { Ship.Search: { Why: PlanReason.Order, Best: null } });

    private void Work(SpaceShip s, Search w, long steps)
    {
        if (w.On != null) { WorkOnward(s, w, steps); return; }
        var q = Request(s, s.Order!, w.Sooner) with { Begun = IsOn(s, w) };
        _planner.Renew(w, w.Yields ? Yielding(q) : q); // friends may have got their orders and plans since
        bool over = _planner.Run(w, steps);
        Take(s, w, over);
        if (w.Fresh && s.ShutBy >= 0 && !s.OnlyShown) AskForWay(s, s.ShutBy);
    }

    /// <summary>What the trials of this tick have found, or that there was nothing to find.</summary>
    private void Take(SpaceShip s, Search w, bool over)
    {
        bool hop = w.Fresh && OnlyAHop(s, w);
        if (w.Fresh && (hop || KeepsItsWay(s, w) || OnlyLeftOver(s, w))) { s.Attack.Expected = w.Target; s.Attack.ExpectedFrom = _done; }
        else if (w.Fresh)
        {
            if (HasWay(s) && Planner.TurnsAbout(s.Plan!, _done - s.Plan!.Start, w.Best!.Plan)) s.TurnedAt = _done;
            bool news = !HasWay(s) || s.PlanFor != s.Order || s.Plan!.Mark != w.Best!.Plan.Mark; // the very same way again is not told twice
            s.Plan = w.Best!.Plan; s.PlanFor = s.Order; s.PlannedTo = w.Yields ? -1 : w.Q.PlansTo; s.ShutBy = w.ShutBy;
            if (!w.Yields) s.YieldsTo = -1;
            if (s.ShutBy >= 0) { if (!s.OnlyShown) WaitFor(s, s.ShutBy); }
            else if (s.Plan.Kind == PlanKind.GiveWay && !s.OnlyShown && w.InTheWay is var (x, y) && MetAt(s, x, y) is { } met) WaitFor(s, met.Id); // it lets another ship pass first: the player is told which. rule: m7-space-battle §7.9
            else if (!w.Yields) s.WaitsFor = null;
            if (s.Plan.Bold && s.Order!.Kind == SpaceOrderKind.Attack) s.DodgeAt = Tick + BoldTicks; // it counts on the others to brake: that somebody is in its way is no news. rule: m7-space-battle §10.12
            if (w.Target != null && w.Best.Side != s.Attack.PassSide) s.SideAt = _done;
            if (w.Target != null) s.Attack = w.Attack with { PassSide = w.Best.Side, Expected = w.Target, ExpectedFrom = _done };
            // a way round that is blocked further on: half of it is flown before the next look. Looking every 2 s it would turn to and fro and never burn. rule: m7-space-battle §10.3
            if (s.Class.SideOn && s.Order!.Kind == SpaceOrderKind.Attack && !s.Attack.Holding && !s.Attack.Approaching && !s.Attack.Lost && !s.Attack.Fights && s.Attack.Post.Kind == PostKind.Beside && s.Plan.Arrive - Tick < 2 * RoundOnTicks)
                s.LookAt = Tick + Math.Max(HoldThinkTicks, (s.Plan.Arrive - Tick) / 2);
            if (news && !s.OnlyShown) Tell(new PlanMade(Tick, s.Id, w.Why, s.Plan), Own(s));
        }
        else if (w.Best == null && !w.HasFlight && !s.OnlyShown && (over || _done - w.Since >= AnswerTicks))
            // no way yet: it keeps some way along its nose; without room for that it brakes, but a burn that has just begun still runs out its two seconds.
            // rule: m7-space-battle §4.9, §7.9, §10.6
            // an attack that only looks where to fly next flies on as it does until it knows
            // one whose way leads into somebody later flies on until it knows, as long as there is time to turn; so does one with another enemy to attack. rule: m7-space-battle §10.12
            // and a big ship whose way a bigger friend will cross. rule: m7-space-battle §7.10 (order 216)
            if (s.Plan == null || s.Plan != s.Waits && w.Why != PlanReason.Target && !FliesOn(s, w, over) && !(w.FliesOn && !over && HasWay(s) && _done - w.Since < OnTicks) || RunsOut(s.Plan, WaitsOnTicks))
            {
                KeepWay(s, w);
                if (s.Plan == null && s.B.Main && s.B.MainTicks < Data.Params.MinBurnTicks) s.Plan = _planner.Stop(w);
            }
        if (!over) return;
        s.Search = null;
        if (hop && s.MeetsAt == 0 && w.Why == PlanReason.Blocked) s.RetryAt = Tick + Data.Params.RetryTicks;
        else if (w.Best != null)
        {
            if (!s.OnlyShown) _plansByKind[(int)w.Best.Plan.Kind]++;
            // it presses on, but a rock beside it holds it back: that is no way either. rule: m7-space-battle §10.6
            if (w.Attack.Pressing && w.Target != null && !_attacks.CanPress(s.Flies, s.M, w.Target.Class, w.Target.At(0))) { if (s.NoWaySince < 0) s.NoWaySince = Tick; }
            else s.NoWaySince = -1;
        }
        else if (w.Kept && HasWay(s)) { s.Attack.Expected = w.Target; s.Attack.ExpectedFrom = _done; s.NoWaySince = -1; } // it goes on as it is. rule: m7-space-battle §10.12
        else if (w.Yields && !w.OnlyClear) BoxedIn(s);
        else if (w.Attack.Pressing) s.Attack = w.Attack; // it lies well where it is; it thinks again in 2 s
        else if (!w.HasFlight)
        {
            s.RetryAt = Tick + Data.Params.RetryTicks; // rule: m7-space-battle §7.6
            if (s.NoWaySince < 0) s.NoWaySince = Tick;
        }
    }

    /// <summary>
    /// A side-on ship that attacks does not change its mind for little: a new way that nothing forces on it has to bring clearly more fire in the next two minutes, the sooner the more, than
    /// the one it is on, with the target where it goes now. rule: m7-space-battle §10.11
    /// </summary>
    private bool KeepsItsWay(SpaceShip s, Search w)
    {
        if (w.Why != PlanReason.Target || w.Target == null || !s.Class.SideOn || s.Attack.Lost || w.Yields || s.Waiting || w.Q.ToPost || w.Attack.Post.Kind != PostKind.Beside || w.Attack.Fights || !HasWay(s) || s.Plan!.Arrive - Tick < RoundOnTicks || AttackFlights.Hounds(s.Class, w.Target.Class)) return false;
        long now = _planner.Shells(s.Class, s.Plan, _done - s.Plan.Start, w.Target);
        return now > 0 && _planner.Shells(s.Class, w.Best!.Plan, 0, w.Target) * 100 < now * WorthAChange;
    }

    /// <summary>
    /// It may not turn about again so soon, and the best of what is left leads away from its target: then it stays on the way it is on. rule: m7-space-battle §10.12
    /// </summary>
    private bool OnlyLeftOver(SpaceShip s, Search w) => w.Kept && w.Target != null && HasWay(s) && w.Attack.Post.Kind != PostKind.Waiting && _planner.Leaves(s.Flies, w.Best!.Plan, 0, w.Target);

    /// <summary>
    /// No way found is no reason to hop: a ship that is on a real way to its target keeps it when all that the search has found is half a minute along its nose without a shot, unless it is about
    /// to run into somebody. rule: m7-space-battle §10.12
    /// </summary>
    private bool OnlyAHop(SpaceShip s, Search w)
    {
        if (w.Target == null || w.Yields || w.Best!.Plan.Frames.Length > HopTicks || !OnARealWay(s)) return false;
        var (now, then) = (s.Plan!.Frames[^1].M, w.Best.Plan.Frames[^1].M);
        return SpaceMath.Length(then.Xmm - s.M.Xmm, then.Ymm - s.M.Ymm) * 2 < SpaceMath.Length(now.Xmm - s.M.Xmm, now.Ymm - s.M.Ymm) && _planner.Shells(s.Flies, w.Best.Plan, 0, w.Target) == 0;
    }

    /// <summary>More than half a minute of the way to its target is left, and it does not lead into anybody in the next 5 s.</summary>
    private bool OnARealWay(SpaceShip s) => s.Order is { Kind: SpaceOrderKind.Attack } && s.PlanFor == s.Order && HasWay(s) && s.Plan != s.Waits && s.Plan!.Arrive - _done > HopTicks && (s.MeetsAt == 0 || s.MeetsAt - _done > OnTicks);

    private const int HopTicks = 300; // a flight that is no longer than this and leads to no shot is a hop

    /// <summary>
    /// The flight that an attacking ship is on and does not give up for little. None when it was laid out for another order, when little of it is left, when it leads into somebody, or when the
    /// target can no longer be reached from it. rule: m7-space-battle §10.12
    /// </summary>
    private Begun? IsOn(SpaceShip s, Search w)
    {
        if (s.Order is not { Kind: SpaceOrderKind.Attack } || s.PlanFor != s.Order || w.Yields || !HasWay(s) || s.Plan!.Arrive - _done < Planner.MindTicks) return null;
        bool laid = s.Plan.Start >= w.Since; // in this very search: it still makes up its mind
        if (w.Why != PlanReason.Target && !laid) return null;
        return new Begun(s.Plan, _done - s.Plan.Start, s.Attack.Post.Kind, _done - s.TurnedAt < TurnedTicks && !(laid && _done - w.Since < MakesUpTicks), !HasJustFired(s));
    }

    /// <summary>The way it is on is good for a while yet: it does not swing its nose to and fro while it looks for another one. rule: m7-space-battle §10.12</summary>
    private bool FliesOn(SpaceShip s, Search w, bool over) => OnARealWay(s) || !over && s.Order!.Kind == SpaceOrderKind.Attack && HasWay(s) && (w.Why == PlanReason.Order ? _done - w.Since < OnTicks : s.MeetsAt - _done > OnTicks);

    private const int OnTicks = 50;
    private bool HasJustFired(SpaceShip s) => s.Guns.Any(g => g.LastFired >= 0 && _done - g.LastFired < OnItsWayTicks);
    private const int OnItsWayTicks = 300; // it has not fired for so long: it is on its way to its target
    // in the thick of a fight a ship takes no way to its target, or out of a friend's way, that keeps it turning for longer in all; twice that when it has lain still (slower than a twentieth of its top speed) for ten seconds. rule: m7-space-battle §10.12
    private const int LongTurnTicks = 600, CrawlOf = 20, RestsTicks = 100;
    private const int AgainTicks = 5;
    private const int BoldTicks = 100;
    private const int TurnedTicks = 150; // no ship turns about twice in 15 s, but to get out of somebody's way. rule: m7-space-battle §10.12
    private const int MakesUpTicks = 10;  // a new order: for a second it may still find a better way than the first one
    private const int KeepsSideTicks = 600; // for a minute it keeps its target on the side on which it has it now, when that goes at all. rule: m7-space-battle §10.11
    private const int WorthAChange = 115; // per cent of the fire of the way it is on. rule: m7-space-battle §10.11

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
            thrust[i] = Drifts(s) ? Thrust.None : Flight.Brake(s.Class, s.M);
            Flight.Move(ref next[i], thrust[i], s.Class.TopSpeed);
            NoseOf(s).Turn(s.Class, ref next[i]);
        }
        // one by one, the brake is swapped for the plan's own step when the picture stays safe
        for (int i = 0; i < n; i++)
        {
            var s = _ships[i];
            if (s.Caught) { thrust[i] = Thrust.None; if (Dragged(s) is var held && Blocker(i, held, next) == -1) next[i] = held; continue; } // rule: m7-space-battle §22.3
            if (s.Plan is not { } p) continue;
            int k = Tick - p.Start - 1;
            var step = p.Frames[k].M;
            if (k == p.TurnBack) { s.Attack.PassSide = -s.Attack.PassSide; s.SideAt = _done; } // rule: m7-space-battle §10.3
            int by = Blocker(i, step, next);
            if (by == -1) { NoseOf(s).Turn(s.Class, p, k, s.M, ref step); next[i] = step; thrust[i] = p.Frames[k].T; burn[i] = p.Burners[k]; continue; }
            s.HeldBy = by == i ? -1 : by; s.TimesHeld++;
            // no brake without a reason: a ship it does not see is shown, and so is this one. rule: m7-space-battle §6.5
            if (s.HeldBy >= 0 && !Seen(s.Side, _ships[by])) s.ShownUntil = _ships[by].ShownUntil = Tick + Data.Params.RevealTicks;
            s.Plan = null; s.Search = null; s.EaseAt = Tick + Data.Params.RetryTicks;
            bool nimble = s.HeldBy >= 0 && _ships[by].Side != s.Side && s.Class.Small && Data.Params.SmallStandTicks > 0; // rule: m7-space-battle §7.6 (order 174)
            // the first look comes at once; when what it finds is taken away again too, the next one waits twice as long, up to the usual wait
            if (nimble) (s.Soon, s.SoonAt) = (Tick - s.SoonAt <= Data.Params.RetryTicks + SmallRetryTicks ? Math.Min(2 * s.Soon, Data.Params.RetryTicks) : SmallRetryTicks, Tick);
            s.RetryAt = Tick + (nimble ? s.Soon : Data.Params.RetryTicks); // rule: m7-space-battle §6.4, §7.6
            if (s.HeldBy >= 0) WaitFor(s, s.HeldBy);
            bool again = s.HeldBy >= 0 && s.HeldBy == s.MetBy && Tick - s.MetAt < Data.Params.YieldTicks;
            if (s.HeldBy >= 0) { (s.MetBy, s.MetAt) = (s.HeldBy, Tick); s.FoeMet |= _ships[by].Side != s.Side; }
            AskForWay(s, s.HeldBy, again);
        }
        StopDead(next, thrust);
        for (int i = 0; i < n; i++) if (!_ships[i].Gone) { var s = _ships[i]; (s.WasVX, s.WasVY) = (s.M.VX, s.M.VY); s.M = next[i]; s.Thrust = thrust[i]; s.B = burn[i]; }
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

    /// <summary>
    /// Where the nose of a ship turns when nothing burns that needs it: its arrival facing, else its strong side to the threat, else nowhere. As planned: as long as the plan
    /// itself turns it there, or a waypoint is still to come, the plan keeps it. rule: m7-space-battle §5.3, §10.4
    /// </summary>
    private FreeNose NoseOf(SpaceShip s) => s.Berth != null ? new(null, true) : s.Plan != null && Unfinished(s) ? new(null, true) : s.Order?.Facing is int f ? new(f, true) : new(ThreatNose(s), false);

    /// <summary>The ship that makes this step unsafe; the ship itself for a rock or the edge; -1 when the step is safe.</summary>
    private int Blocker(int i, in Motion step, Motion[] next)
    {
        var c = _ships[i].Class;
        if (!Clear(Scene, c, step) && (_ships[i].Berth == null || SpaceScene.RockAir(c, step.Xmm, step.Ymm, step.H, Scene.RocksAt(c, step.Xmm, step.Ymm, 0)) < 0 || SpaceMath.Length(step.Xmm, step.Ymm) > Scene.RadiusMm)) return i;
        long slide = Flight.Slide(c, step.Speed);
        for (int j = 0; j < next.Length; j++)
        {
            if (j == i || _ships[j].Gone) continue;
            var o = _ships[j];
            long other = Drifts(o) ? next[j].Speed * DriftLookTicks / 1000 : Flight.Slide(o.Class, next[j].Speed);
            if (Apart(step, next[j]) - slide - other > Data.Params.PassMm(c, o.Class)) continue; // too far apart to meet
            if (!Together(c, step, o, next[j]) && !(Drifts(o) && FliesClear(_ships[i], o, next[j]))) return j;
        }
        return -1;
    }

    private bool Together(SpaceClass c, in Motion m, SpaceShip o, in Motion n)
    {
        if (!Drifts(o)) return Lookout.Together(c, m, o.Class, n, Data.Params.PassMm(c, o.Class));
        Motion a = m, b = n;
        long clear = Data.Params.PassMm(c, o.Class);
        for (int k = 0; k < DriftLookTicks; k++)
        {
            if (Apart(a, b) < clear) return false;
            Flight.Move(ref a, Flight.Brake(c, a), c.TopSpeed);
            b.X += b.VX; b.Y += b.VY;
        }
        return true;
    }

    /// <summary>A ship without engines flies on as it flies now, so nobody has to guess: whoever lies in its way may fly out of it, when its plan keeps clear of it to the end. rule: m7-space-battle §6.3</summary>
    private bool FliesClear(SpaceShip s, SpaceShip o, Motion drifts)
    {
        if (s.Plan is not { } p) return false;
        for (int k = Tick - p.Start - 1; k < p.Frames.Length; k++)
        {
            if (Apart(p.Frames[k].M, drifts) < Clear(s, o)) return false;
            drifts.X += drifts.VX; drifts.Y += drifts.VY;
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
            if (Drifts(_ships[i]) && !_ships[i].Gone && next[i].Speed > 0 && !Inside(_ships[i].Class, next[i])) Dead(i);
        for (bool again = true; again;)
        {
            again = false;
            for (int i = 0; i < next.Length; i++)
                for (int j = i + 1; j < next.Length; j++)
                    if (!_ships[i].Gone && !_ships[j].Gone && Apart(next[i], next[j]) < Clear(_ships[i], _ships[j]) && (next[i].Speed > 0 || next[j].Speed > 0)) { Dead(i); Dead(j); again = true; }
        }
    }

    /// <summary>How far apart these two always stay. rule: m7-space-battle §6.1</summary>
    private long Clear(SpaceShip a, SpaceShip b) => Data.Params.PassMm(a.Class, b.Class);

    private static long Apart(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);

    /// <summary>Clear of every rock and on the field, now and to the end of its slide.</summary>
    private static bool Clear(SpaceScene scene, SpaceClass c, in Motion m)
    {
        long v = m.Speed, slide = v == 0 ? 0 : Flight.Slide(c, v), x = m.Xmm, y = m.Ymm;
        long ex = v == 0 ? x : x + m.VX * slide / v, ey = v == 0 ? y : y + m.VY * slide / v;
        if (SpaceMath.Length(x, y) > scene.RadiusMm || SpaceMath.Length(ex, ey) > scene.RadiusMm) return false;
        foreach (var r in scene.InTheWay(c)) if (Routes.Near(x, y, ex, ey, r.X, r.Y) < r.R + c.RockRoomMm) return false;
        return true;
    }

    private bool Inside(SpaceClass c, in Motion m)
    {
        if (SpaceMath.Length(m.Xmm, m.Ymm) > Scene.RadiusMm) return false;
        foreach (var r in Scene.InTheWay(c)) if (SpaceMath.Length(m.Xmm - r.X, m.Ymm - r.Y) < r.R + c.RockRoomMm) return false;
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
            h.Add(s.M); h.Add(s.B); h.Add(s.EngineHits); h.Add(s.RetryAt); h.Add(s.NoWaySince); h.Add(s.Threat); h.Add(s.ThreatSince); h.Add(s.SideAt); h.Add(s.ShownAt); h.Add(s.TurnedAt); h.Add(s.WatchNose); h.Add(s.WatchSince); h.Add(s.MeetsAt); h.Add(s.WarnedAt); h.Add(s.YieldsTo); h.Add(s.YieldsUntil); h.Add(s.StuckSince); h.Add(s.BoxedUntil); h.Add(s.ShownTill); h.Add((s.OtherStops ? 1 : 0) + (s.Plan == s.Cleared ? 2 : 0) + (s.FoeMet ? 4 : 0) + (s.Plan is { Anew: true } ? 8 : 0) + (s.HotRun ? 16 : 0) + 32 * (s.TurnsIn + 1)); foreach (int i in s.NotAsked) h.Add(i); h.Add(s.MetBy); h.Add(s.MetAt); h.Add(s.ShutBy); h.Add(s.LiesAs ?? -1); h.Add(s.LieAt); h.Add(s.Leg); h.Add(s.PlannedTo); h.Add(s.WaitsFor ?? -2); h.Add(s.Plan != null && s.Plan == s.Waits ? 1 : 0); h.Add(s.LookAt); h.Add(s.DodgeAt);
            h.Add(s.Order); h.Add(s.Plan?.Mark ?? 0); AddBerth(ref h, s);
            var a = s.Attack;
            h.Add(a.PassSide); h.Add((a.BackingOff ? 1 : 0) + (a.Holding ? 2 : 0) + (a.Approaching ? 4 : 0) + (a.Pressing ? 8 : 0) + (a.Leaves ? 16 : 0));
            h.Add(a.ExpectedFrom); h.Add(a.UnseenSince); a.Expected?.AddTo(ref h);
            if (s.Search is { } w) { h.Add(w.Since); h.Add(w.Trials); h.Add((int)w.Why); h.Add(w.Best?.Plan.Mark ?? 0); }
            if (Data.Params.Fog || Data.Params.Guns) AddFight(ref h, s);
        }
        AddFriends(ref h);
        AddFighters(ref h);
        AddSpecials(ref h);
        foreach (var order in _inbox) { h.Add(order); h.Add(order.Ship); h.Add(0); }
        return h.Value;
    }
}
