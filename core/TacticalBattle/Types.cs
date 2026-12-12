using Praedra.Core.Battle;
using Praedra.Core.Clock;

namespace Praedra.Core.TacticalBattle;

/// <summary>What a unit does with no order. rule: m7-battle-tactical §12</summary>
public enum Behaviour { Aggressive = 0, Defensive = 1, Passive = 2 }

/// <summary>Who gives a side's orders. rule: m7-battle-tactical §18.1</summary>
public enum Commander { None = 0, Player = 1, Scripted = 2 }

public enum Phase { Deployment = 0, Running = 1, Ended = 2 }

/// <summary>End state of one unit. rule: m7-battle-tactical §17.4</summary>
public enum UnitEnd { OnField = 0, Destroyed = 1, Retreated = 2, ForcedOut = 3, LostNoBerth = 4, LostWithCarrier = 5 }

public enum OrderKind { None = 0, Move = 1, Attack = 2, Retreat = 3, Defend = 4, HoldBeam = 5 }

// ============================================================== setup. rule: m7-battle-tactical §18.1

/// <summary>One ship of a fleet: class name and hull as a share of full in thousandths.</summary>
public sealed record ShipSetup(string ClassName, int HullPermille = 1000);

/// <summary>A fleet: its Admiral's leadership (-1 none) and ships in setup order.</summary>
public sealed record FleetSetup(IReadOnlyList<ShipSetup> Ships, int AdmiralLeadership = -1);

public sealed record SideSetup(IReadOnlyList<FleetSetup> Fleets, Commander Commander = Commander.Scripted, bool ArrivesRetreating = false);

/// <summary>Everything a battle needs. Owner null = neutral system. rule: m7-battle-tactical §9, §18.1</summary>
public sealed record TacticalSetup
{
    public required SideSetup Hand { get; init; }
    public required SideSetup Collective { get; init; }
    public Side? Owner { get; init; }
    /// <summary>The attacker (neutral: the Collective) arrives at 12 o'clock; false = 6 o'clock. rule: m7-battle-tactical §9.2</summary>
    public bool AttackerNorth { get; init; } = true;
    public ulong FieldSeed { get; init; } = 1;
    public ulong BattleSeed { get; init; } = 1;
    /// <summary>Debris share in percent; -1 = the parameter's value.</summary>
    public int DebrisPercent { get; init; } = -1;
    /// <summary>Field diameter override (even, 20 to 48); 0 = from the fleets.</summary>
    public int Diameter { get; init; }
    /// <summary>Keep the event stream (the screen needs it; a headless batch may switch it off for speed).</summary>
    public bool KeepEvents { get; init; } = true;

    public SideSetup Of(Side s) => s == Side.Hand ? Hand : Collective;
}

// ============================================================== orders. rule: m7-battle-tactical §11

public abstract record TacticalOrder(IReadOnlyList<int> Units);
/// <summary>Move through waypoints; optional arrival facing (0..7); Append adds after the current waypoints (Shift).</summary>
public sealed record MoveOrder(IReadOnlyList<int> Units, IReadOnlyList<Tile> Waypoints, int Facing = -1, bool Append = false) : TacticalOrder(Units);
public sealed record AttackOrder(IReadOnlyList<int> Units, int Target) : TacticalOrder(Units);
public sealed record SetBehaviourOrder(IReadOnlyList<int> Units, Behaviour Behaviour) : TacticalOrder(Units);
public sealed record RetreatOrder(IReadOnlyList<int> Units) : TacticalOrder(Units);
public sealed record StopOrder(IReadOnlyList<int> Units) : TacticalOrder(Units);
public sealed record PlaceOrder(int Unit, Tile Anchor, int Facing) : TacticalOrder(new[] { Unit });
// Later steps (fighters, specials): accepted by Submit, rejected with NotInThisSlice until built.
public sealed record DefendOrder(IReadOnlyList<int> Units, int Ship) : TacticalOrder(Units);
public sealed record InterdictionOrder(int Ship, bool On) : TacticalOrder(new[] { Ship });
public sealed record HoldBeamOrder(int Ship, int Target) : TacticalOrder(new[] { Ship });
public sealed record RecallOrder(int Carrier) : TacticalOrder(new[] { Carrier });
public sealed record LaunchOrder(int Carrier) : TacticalOrder(new[] { Carrier });
public sealed record SetWingOrder(IReadOnlyList<int> Units) : TacticalOrder(Units);

/// <summary>Reject reasons. rule: m7-battle-tactical §11</summary>
public static class Reject
{
    public const string NotYours = "NotYours", Gone = "Gone", Docked = "Docked", OffField = "OffField", KnownDebris = "KnownDebris",
        CannotMove = "CannotMove", Held = "Held", TargetFriendly = "TargetFriendly", TargetUnknown = "TargetUnknown", NoWeapon = "NoWeapon",
        NoHyperdrive = "NoHyperdrive", Squadron = "Squadron", NotDeployment = "NotDeployment", NotDefender = "NotDefender",
        OutsideZone = "OutsideZone", Overlaps = "Overlaps", Ended = "Ended", Deploying = "Deploying", NotInThisSlice = "NotInThisSlice",
        NoUnits = "NoUnits", BadFacing = "BadFacing";
}

// ============================================================== events. rule: m7-battle-tactical §18.4

public abstract record TacticalEvent(int Tick);
public sealed record OrderRejected(int Tick, long Seq, string Reason) : TacticalEvent(Tick);
public sealed record PathBlocked(int Tick, int Unit) : TacticalEvent(Tick);
/// <summary>A ship found debris its side did not know on its planned way (by sight or by meeting it) and re-planned. rule: m7-battle-tactical §7.5</summary>
public sealed record DebrisFound(int Tick, int Unit) : TacticalEvent(Tick);
public sealed record TargetLost(int Tick, int Unit) : TacticalEvent(Tick);
/// <summary>Notice: the attack stands but no gun can hurt the target yet. rule: m7-battle-tactical §11 (Admiral change 3)</summary>
public sealed record CannotHurtYet(int Tick, int Unit, int Target) : TacticalEvent(Tick);
/// <summary>Notice: the arrival facing was dropped, the ship cannot turn. rule: m7-battle-tactical §11 (Admiral change 4)</summary>
public sealed record CannotTurn(int Tick, int Unit) : TacticalEvent(Tick);
/// <summary>One battery fired on a beat. Shooter -1 = a shooter this side cannot see.</summary>
public sealed record Salvo(int Tick, int Shooter, Arc Arc, WeaponKind Weapon, int Target, int Guns, int Hits) : TacticalEvent(Tick);
/// <summary>What one target lost on a beat, in thousandths.</summary>
public sealed record Damage(int Tick, int Target, long ShieldLost, long HullLost, int Deflected, int CraftLost) : TacticalEvent(Tick);
public sealed record SubsystemHit(int Tick, int Unit, int Counter) : TacticalEvent(Tick);
public sealed record UnitDestroyed(int Tick, int Unit, int By) : TacticalEvent(Tick);
public sealed record EnemySighted(int Tick, int Unit) : TacticalEvent(Tick);
public sealed record EnemyLost(int Tick, int Unit) : TacticalEvent(Tick);
public sealed record RetreatStarted(int Tick, int Unit) : TacticalEvent(Tick);
public sealed record CountdownStarted(int Tick, int Unit) : TacticalEvent(Tick);
public sealed record UnitRetreated(int Tick, int Unit) : TacticalEvent(Tick);
public sealed record ForcedOut(int Tick, int Unit) : TacticalEvent(Tick);
public sealed record ClosingWarning(int Tick, Side Side, int TicksLeft) : TacticalEvent(Tick);
public sealed record RowClosed(int Tick, Side Side, int Row) : TacticalEvent(Tick);
public sealed record ClosingStopped(int Tick, Side Side) : TacticalEvent(Tick);
/// <summary>Hiding is over: every unit on the field is seen by both sides until the end. rule: m7-battle-tactical §17.2a</summary>
public sealed record HidingEnded(int Tick) : TacticalEvent(Tick);
public sealed record FlagshipChanged(int Tick, Side Side, int Fleet, int From, int To) : TacticalEvent(Tick);
public sealed record PhaseChanged(int Tick, Phase Phase) : TacticalEvent(Tick);
public sealed record BattleEnded(int Tick, TacticalResult Result) : TacticalEvent(Tick);

// ============================================================== views. rule: m7-battle-tactical §18.2, §18.3

/// <summary>A unit as a side may see it. Enemy units carry only what can be seen (no order, path, behaviour).</summary>
public sealed record UnitView
{
    public required int Id { get; init; }
    public required string ClassName { get; init; }
    public required Side Side { get; init; }
    public required bool IsSquadron { get; init; }
    public required Tile Anchor { get; init; }
    public required int Facing { get; init; }
    public required IReadOnlyList<Tile> Tiles { get; init; }
    public required long Hull { get; init; }
    public required long HullMax { get; init; }
    public required long Shield { get; init; }
    public required long ShieldMax { get; init; }
    public Tile StepFrom { get; init; }
    public Tile StepTo { get; init; }
    public int StepPermille { get; init; }
    public int TurnFrom { get; init; }
    public int TurnTo { get; init; }
    public int TurnPermille { get; init; }
    public bool IsFlagship { get; init; }
    // own units only
    public bool Own { get; init; }
    public IReadOnlyList<int>? Hits { get; init; }
    public Behaviour Behaviour { get; init; }
    public OrderKind Order { get; init; }
    public int OrderTarget { get; init; } = -1;
    public IReadOnlyList<Tile>? Waypoints { get; init; }
    public IReadOnlyList<Tile>? Path { get; init; }
    public int CountdownTicksLeft { get; init; } = -1;
    /// <summary>Reach in tiles per side (fore, aft, port, starboard), longest battery of that side.</summary>
    public IReadOnlyList<int>? Reach { get; init; }
    public int Sight { get; init; }
    /// <summary>
    /// Raw firepower per side (fore, aft, port, starboard): damage per second in thousandths of the guns that still work (shot damage x guns / reload
    /// x TacticalDamagePercent / 100), before hit chance, shields, target size and the aft lever. For the screen's facing help only. rule: m7-battle-tactical §18.2 (own units)
    /// </summary>
    public IReadOnlyList<long>? FirepowerMilli { get; init; }
    public int StrandedIfLeaves { get; init; }
}

/// <summary>A last-seen marker: where and how an enemy unit was when last seen (hull and shield as last seen). rule: m7-battle-tactical §6.5</summary>
public sealed record MarkerView(int Id, string ClassName, Side Side, Tile Anchor, int Facing, IReadOnlyList<Tile> Tiles, int LastSeenTick, long Hull, long HullMax, long Shield);

/// <summary>What a ship would reach and see from a tile, on its side's knowledge. rule: m7-battle-tactical §18.2 (PreviewReach)</summary>
public sealed record ReachPreview(IReadOnlyList<IReadOnlyList<Tile>> ArcTiles, IReadOnlyList<int> EnemiesInSight);

/// <summary>A snapshot of what one side may know (or everything, for the observer). rule: m7-battle-tactical §18.2</summary>
public sealed record SideView
{
    public required Side? Side { get; init; }
    public required int Tick { get; init; }
    public required Phase Phase { get; init; }
    public required int D { get; init; }
    public required bool IsDefender { get; init; }
    public required bool IsAttacker { get; init; }
    /// <summary>True when this side deploys at 12 o'clock.</summary>
    public required bool North { get; init; }
    public required IReadOnlyList<Tile> Zone { get; init; }
    public required IReadOnlyList<Tile> KnownDebris { get; init; }
    public required IReadOnlyList<UnitView> Own { get; init; }
    public required IReadOnlyList<UnitView> Enemies { get; init; }
    public required IReadOnlyList<MarkerView> Markers { get; init; }
    /// <summary>Rows closed on each side's half (index by (int)Side); the closed rows are the k rows nearest that side's edge.</summary>
    public required IReadOnlyList<int> ClosedRows { get; init; }
    /// <summary>Ticks until the next row of each attacker side closes (-1 = not an attacker).</summary>
    public required IReadOnlyList<int> TicksToClose { get; init; }
    /// <summary>True once hiding has ended (§17.2a): everyone on the field is seen by both sides.</summary>
    public bool HidingEnded { get; init; }
    public int StrandedNow { get; init; }
}

// ============================================================== result. rule: m7-battle-tactical §17.4

public sealed record UnitRecord
{
    public required int Id { get; init; }
    public required Side Side { get; init; }
    public required string ClassName { get; init; }
    public required UnitEnd End { get; init; }
    public required long Hull { get; init; }
    public required IReadOnlyList<int> Hits { get; init; }
    public required long DealtShield { get; init; }
    public required long DealtHull { get; init; }
    public required long TakenShield { get; init; }
    public required long TakenHull { get; init; }
    public required int Shots { get; init; }
    public required int ShotsHit { get; init; }
    public required int Deflected { get; init; }
    public required int Kills { get; init; }
    public required int SecondsOnField { get; init; }
}

public sealed record TacticalResult
{
    public required ClassicBattleResult Summary { get; init; }
    public required IReadOnlyList<UnitRecord> Units { get; init; }
    public required int Ticks { get; init; }
    public required int D { get; init; }
    public required ulong FieldSeed { get; init; }
    public required ulong BattleSeed { get; init; }
    public required ulong Hash { get; init; }
    public required int FirstSightTick { get; init; }
    public required int FirstShotTick { get; init; }
    public required int ClosedRowsMax { get; init; }
    public required bool EndedByCap { get; init; }
    public required int ForcedOutCount { get; init; }
}

/// <summary>Where an admiral sends its orders. rule: m7-battle-tactical §16.1</summary>
public interface IOrderSink
{
    void Submit(TacticalOrder order);
}

/// <summary>A computer admiral: sees only its side's view, gives the same orders a player gives. rule: m7-battle-tactical §16.1</summary>
public interface ITacticalAdmiral
{
    void Think(SideView view, IOrderSink orders);
}
