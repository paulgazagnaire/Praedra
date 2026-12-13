using Praedra.Core.Battle;
using Praedra.Core.Clock;

namespace Praedra.Core.TacticalBattle;

/// <summary>What a unit does with no order. rule: m7-battle-tactical §12</summary>
public enum Behaviour { Aggressive = 0, Defensive = 1, Passive = 2 }

/// <summary>Who gives a side's orders. rule: m7-battle-tactical §18.1</summary>
/// <summary>Scripted = the crude version-1 opponent (§16.2); Computer = the computer admiral (§16.4).</summary>
public enum Commander { None = 0, Player = 1, Scripted = 2, Computer = 3, ComputerV1 = 4 }

public enum Phase { Deployment = 0, Running = 1, Ended = 2 }

/// <summary>End state of one unit. rule: m7-battle-tactical §17.4</summary>
public enum UnitEnd { OnField = 0, Destroyed = 1, Retreated = 2, ForcedOut = 3, LostNoBerth = 4, LostWithCarrier = 5 }

public enum OrderKind { None = 0, Move = 1, Attack = 2, Retreat = 3, Defend = 4, HoldBeam = 5, Recall = 6 }

// ============================================================== setup. rule: m7-battle-tactical §18.1

/// <summary>One ship of a fleet: class name, hull as a share of full in thousandths, and the squadrons docked aboard (class names, hangar order).
/// A squadron class named as a ship of its own starts launched in its side's zone (a side of squadrons only, or squadrons with no carrier).
/// rule: m7-battle-tactical §13, §18.1</summary>
public sealed record ShipSetup(string ClassName, int HullPermille = 1000, IReadOnlyList<string>? Squadrons = null);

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
/// <summary>Retreat; Edges (optional, one per unit in the same order) names the edge tile each unit leaves by (Admiral, spec draft 2). rule: m7-battle-tactical §14.3</summary>
public sealed record RetreatOrder(IReadOnlyList<int> Units, IReadOnlyList<Tile>? Edges = null) : TacticalOrder(Units);
/// <summary>An admiral announces that its fleet is breaking off: event BreakingOff to both sides, once (Steam: the player is told). Reason, and
/// Hit: the enemy capital ship it destroyed or crippled (-1 none; any other id is ignored). rule: m7-battle-tactical §16.5.8</summary>
public sealed record BreakOffOrder(BreakOffReason Reason = BreakOffReason.None, int Hit = -1) : TacticalOrder(Array.Empty<int>());
/// <summary>A ship that cannot get out turns to fight while the rest of its fleet leaves: it is set Aggressive (its retreat, if any, is
/// cancelled) and both sides are told, the enemy when it sees the ship. rule: m7-battle-tactical §16.4.11 (Admiral, Step 6 B2)</summary>
public sealed record CoverWithdrawalOrder(IReadOnlyList<int> Units) : TacticalOrder(Units);
public sealed record StopOrder(IReadOnlyList<int> Units) : TacticalOrder(Units);
public sealed record PlaceOrder(int Unit, Tile Anchor, int Facing) : TacticalOrder(new[] { Unit });
// Fighters (Step 3): Defend, Recall, Launch, SetWing. Specials (Step 4): Interdiction (on/off) and HoldBeam (Target -1 = let go). rule: m7-battle-tactical §11, §15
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
        NoUnits = "NoUnits", BadFacing = "BadFacing", NotSquadron = "NotSquadron", NotFriendlyCapital = "NotFriendlyCapital",
        NotCarrier = "NotCarrier", NoneOut = "NoneOut", NoneDocked = "NoneDocked",
        NoGravityWell = "NoGravityWell", PowerTooLow = "PowerTooLow", BeamDamaged = "BeamDamaged", TargetSquadron = "TargetSquadron",
        TargetNotSmaller = "TargetNotSmaller", NotEdge = "NotEdge";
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
/// <summary>A jump countdown was reset to full and stopped: an enemy interdiction field is on, or the ship is held by a Hold beam. rule: m7-battle-tactical §14.4</summary>
public sealed record CountdownBlocked(int Tick, int Unit, BlockCause Cause) : TacticalEvent(Tick);
/// <summary>An interdiction field came on (or its direction hint was refreshed). Unit -1 = an interdictor this side cannot see. rule: m7-battle-tactical §15.1</summary>
public sealed record InterdictionOn(int Tick, int Unit, Side By, Compass Hint) : TacticalEvent(Tick);
public sealed record InterdictionOff(int Tick, int Unit, Side By) : TacticalEvent(Tick);
/// <summary>A Hold beam took a ship (Holder -1 = a holder the held side cannot see). rule: m7-battle-tactical §15.2</summary>
public sealed record HoldBeamOn(int Tick, int Holder, int Target) : TacticalEvent(Tick);
public sealed record HoldBeamOff(int Tick, int Holder, int Target) : TacticalEvent(Tick);
public sealed record ForcedOut(int Tick, int Unit) : TacticalEvent(Tick);
/// <summary>A ship boxed in (no way out by forward steps and turns) backs one hex astern at half speed (the notice "backing out"). rule: m7-battle-tactical §7.8</summary>
public sealed record BackingOut(int Tick, int Unit) : TacticalEvent(Tick);
/// <summary>"&lt;ship&gt; is covering the withdrawal": to its own side at once, to the enemy the first time it sees the ship covering. rule: §16.4.11</summary>
public sealed record CoveringWithdrawal(int Tick, int Unit) : TacticalEvent(Tick);
/// <summary>No unit on the field can hurt any enemy unit for NoFightTicks: the battle ends indecisive (told to both sides). rule: m7-battle-tactical §17.3</summary>
public sealed record NoFightLeft(int Tick) : TacticalEvent(Tick);
/// <summary>Every remaining unit of this side is a hulk (no working weapon, no working engines) and the other side can hurt it: after HulkTicks
/// the side loses and its hulks count as destroyed (told to both sides). rule: m7-battle-tactical §17.3 (QA-155)</summary>
public sealed record HulksLost(int Tick, Side Side) : TacticalEvent(Tick);
/// <summary>A computer admiral ordered its whole fleet out (said once, to both sides). Reason and Hit come from its order: after a hit the notice
/// names the enemy capital ship it destroyed or crippled (Hit, HitClass: "after destroying the Warrant, the Collective breaks off"); Refused
/// is told as "the Collective refuses battle" (Admiral on #609). rule: m7-battle-tactical §16.4, §16.5.8</summary>
public sealed record BreakingOff(int Tick, Side Side, BreakOffReason Reason = BreakOffReason.None, int Hit = -1, string? HitClass = null, bool HitDestroyed = false) : TacticalEvent(Tick);
/// <summary>Why a side broke off. Refused = it never hit anything; FiredAndLeft = it had hit something (a ship of the other side took damage from
/// it, squadrons included) and then left on a refusal (Admiral 2026-12-13: a side that shot first did not refuse battle); a leave before the
/// first shot is Refused whatever the read, Beaten only after it. rule: m7-battle-tactical §16.5.8</summary>
public enum BreakOffReason { None = 0, AfterHit = 1, Refused = 2, Beaten = 3, Late = 4, FiredAndLeft = 5 }
public enum BlockCause { Interdiction = 0, Held = 1 }
/// <summary>The sector of the field around the centre hex: on hexes only the 6 hex directions N, NE, SE, S, SW, NW are used (E and W never), or the centre hex itself. rule: m7-battle-tactical §15.1</summary>
public enum Compass { N = 0, NE = 1, E = 2, SE = 3, S = 4, SW = 5, W = 6, NW = 7, Centre = 8 }
/// <summary>An enemy interdiction field on against this side: the interdictor (-1 if unseen) and the sector it stood in at the last refresh. rule: m7-battle-tactical §15.1</summary>
public sealed record InterdictionHint(int Unit, Compass Hint, int HintTick);
public sealed record ClosingWarning(int Tick, Side Side, int TicksLeft) : TacticalEvent(Tick);
/// <summary>
/// One more hex row of the side's half is closed. Row counts whole hex rows from the centre row (0) in southing (2r + q, half rows): the north
/// side's row k closes the tiles of southing 2k and 2k + 1 and every tile north of them, the south side's row k southing 2k - 1 and 2k and
/// every tile south; so the first row closed is -R (north) or R (south). The view also gives ClosedRows (rows closed per side).
/// rule: m7-battle-tactical §17.2 (hexes)
/// </summary>
public sealed record RowClosed(int Tick, Side Side, int Row) : TacticalEvent(Tick);
public sealed record ClosingStopped(int Tick, Side Side) : TacticalEvent(Tick);
/// <summary>Hiding is over: every unit on the field is seen by both sides until the end. rule: m7-battle-tactical §17.2a</summary>
public sealed record HidingEnded(int Tick) : TacticalEvent(Tick);
/// <summary>A squadron left its carrier's hangar onto the field. rule: m7-battle-tactical §13.1</summary>
public sealed record SquadronLaunched(int Tick, int Squadron, int Carrier) : TacticalEvent(Tick);
/// <summary>A squadron docked on a carrier. rule: m7-battle-tactical §13.4</summary>
public sealed record SquadronDocked(int Tick, int Squadron, int Carrier) : TacticalEvent(Tick);
/// <summary>A squadron lost without being shot down: with its carrier (docked), no berth at the end, or on a closed row. rule: m7-battle-tactical §13.5, §13.6, §17.2</summary>
public sealed record SquadronLost(int Tick, int Squadron, UnitEnd Reason) : TacticalEvent(Tick);
public sealed record FlagshipChanged(int Tick, Side Side, int Fleet, int From, int To) : TacticalEvent(Tick);
public sealed record PhaseChanged(int Tick, Phase Phase) : TacticalEvent(Tick);
/// <summary>The end, told to both sides (and the observer) at the end tick with the whole result: why it ended, each side's break-off reason
/// and the ship it named, whatever the side saw during play (Admiral on #610). rule: m7-battle-tactical §17.4</summary>
public sealed record BattleEnded(int Tick, TacticalResult Result) : TacticalEvent(Tick);
/// <summary>Why a battle ended. rule: m7-battle-tactical §17.3</summary>
public enum EndCause { SideOut, Cap, NoFight, Hulks }

/// <summary>
/// What the battle was for one side, by cost (Admiral 2026-12-13: the screen's end report and every "win" count mean the same thing). Cost lost
/// counts destroyed units (squadrons lost with no berth or with their carrier included) and hulks left on the field. The side holding the field
/// is the one still on it when the other is out (not after the cap or "nobody can hurt anybody"). A WIN is Victory, CostlyVictory or
/// EnemyDrivenOff; everything else is not. rule: m7-battle-tactical §17.4
/// </summary>
public enum TacticalOutcome
{
    /// <summary>Holds the field; the enemy lost half or more of its starting cost; we lost no more than it did (within the even band, ExchangeEvenPercent).</summary>
    Victory = 0,
    /// <summary>Holds the field; the enemy lost half or more of its starting cost; we lost more than it did, beyond the even band.</summary>
    CostlyVictory = 1,
    /// <summary>Holds the field; the enemy left having lost under half, but more than we did, beyond the even band.</summary>
    EnemyDrivenOff = 2,
    /// <summary>Holds the field; the enemy left after contact having lost under half, the exchange even (within the band).</summary>
    EnemyWithdrew = 3,
    /// <summary>Holds the field; the enemy left after contact having lost under half and less than we did beyond the band (it won the exchange).</summary>
    EnemyWithdrewWinningExchange = 4,
    /// <summary>Holds the field; the enemy left before contact (refused battle).</summary>
    EnemyRefused = 5,
    /// <summary>The other side's Victory.</summary>
    Defeat = 6,
    /// <summary>The other side's CostlyVictory (we lost the field but won the exchange).</summary>
    DefeatWinningExchange = 7,
    /// <summary>The other side's EnemyDrivenOff.</summary>
    DrivenOff = 8,
    /// <summary>The other side's EnemyWithdrew.</summary>
    Withdrew = 9,
    /// <summary>The other side's EnemyWithdrewWinningExchange.</summary>
    WithdrewWinningExchange = 10,
    /// <summary>The other side's EnemyRefused.</summary>
    RefusedBattle = 11,
    /// <summary>Nobody holds the field alone: the cap, "nobody can hurt anybody", or both out.</summary>
    Indecisive = 12,
}

/// <summary>The outcome classes, computed once (the result carries them; the screen reads them). rule: m7-battle-tactical §17.4</summary>
public static class TacticalOutcomes
{
    public static bool IsWin(this TacticalOutcome o) => o is TacticalOutcome.Victory or TacticalOutcome.CostlyVictory or TacticalOutcome.EnemyDrivenOff;

    /// <summary>a lost more than b beyond the even band: by more than evenPercent of the larger of the two (both zero is even).</summary>
    public static bool MoreThan(long a, long b, int evenPercent) => a > b && (a - b) * 100 > (long)evenPercent * Math.Max(a, b);

    /// <summary>The outcome for the side holding the field (the other side's is <see cref="Mirror"/>). enemyLeft: some enemy unit jumped out or
    /// was pushed out; enemyRefused: the enemy broke off before contact (no shot fired, or its break-off reason is Refused). Losses within
    /// evenPercent of the larger are an even exchange (Admiral: Victory, not Costly; Withdrew, not driven off or winning the exchange).</summary>
    public static TacticalOutcome ForHolder(long ownLost, long enemyStart, long enemyLost, bool enemyLeft, bool enemyRefused, int evenPercent = 10)
    {
        if (enemyLost * 2 >= enemyStart) return MoreThan(ownLost, enemyLost, evenPercent) ? TacticalOutcome.CostlyVictory : TacticalOutcome.Victory;
        if (enemyLeft && MoreThan(enemyLost, ownLost, evenPercent)) return TacticalOutcome.EnemyDrivenOff;
        if (enemyRefused) return TacticalOutcome.EnemyRefused;
        return MoreThan(ownLost, enemyLost, evenPercent) ? TacticalOutcome.EnemyWithdrewWinningExchange : TacticalOutcome.EnemyWithdrew;
    }

    /// <summary>The losing side's class for a holder's class.</summary>
    public static TacticalOutcome Mirror(TacticalOutcome o) => o switch
    {
        TacticalOutcome.Victory => TacticalOutcome.Defeat,
        TacticalOutcome.CostlyVictory => TacticalOutcome.DefeatWinningExchange,
        TacticalOutcome.EnemyDrivenOff => TacticalOutcome.DrivenOff,
        TacticalOutcome.EnemyWithdrew => TacticalOutcome.Withdrew,
        TacticalOutcome.EnemyWithdrewWinningExchange => TacticalOutcome.WithdrewWinningExchange,
        TacticalOutcome.EnemyRefused => TacticalOutcome.RefusedBattle,
        _ => TacticalOutcome.Indecisive,
    };
}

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
    /// <summary>The ship's interdiction field is on (seen by both sides). rule: m7-battle-tactical §15.1, §18.2</summary>
    public bool Interdicting { get; init; }
    /// <summary>Ticks left on the jump countdown, -1 when none runs (a jump spooling up is seen by the enemy too). rule: m7-battle-tactical §14.3, §18.2</summary>
    public int CountdownTicksLeft { get; init; } = -1;
    /// <summary>The countdown is over and the carrier waits for its recalled squadrons (at most JumpWaitTicks); a second Retreat order jumps now. rule: m7-battle-tactical §14.3 (QA-152)</summary>
    public bool WaitingForWing { get; init; }
    /// <summary>Held by an enemy Hold beam (the holder's id, -1 none; an unseen holder shows as -2 to the enemy). rule: m7-battle-tactical §15.2, §18.2</summary>
    public int HeldBy { get; init; } = -1;
    /// <summary>The enemy ship this ship's Hold beam holds now (-1 none). rule: m7-battle-tactical §15.2, §18.2</summary>
    public int Holding { get; init; } = -1;
    // own units only
    public bool Own { get; init; }
    public IReadOnlyList<int>? Hits { get; init; }
    public Behaviour Behaviour { get; init; }
    public OrderKind Order { get; init; }
    public int OrderTarget { get; init; } = -1;
    /// <summary>Own (and observer) view: out on self-defence (§12): closing on the ship hitting it, waiting for quiet, or going back to its post.</summary>
    public bool SelfDefence { get; init; }
    /// <summary>Own (and observer) view: its current order is one the ship took itself (self-defence, the way back to its post, an automatic
    /// attack of its behaviour), not one the player gave. For the screen's tone and dashed path.</summary>
    public bool OrderAuto { get; init; }
    public IReadOnlyList<Tile>? Waypoints { get; init; }
    public IReadOnlyList<Tile>? Path { get; init; }
    /// <summary>Reach in tiles per side (fore, aft, port, starboard), longest battery of that side.</summary>
    public IReadOnlyList<int>? Reach { get; init; }
    public int Sight { get; init; }
    /// <summary>
    /// Raw firepower per side (fore, aft, port, starboard): damage per second in thousandths of the guns that still work (shot damage x guns / reload
    /// x TacticalDamagePercent / 100), before hit chance, shields, target size and the aft lever. For the screen's facing help only. rule: m7-battle-tactical §18.2 (own units)
    /// </summary>
    public IReadOnlyList<long>? FirepowerMilli { get; init; }
    public int StrandedIfLeaves { get; init; }
    // fighters (own units). rule: m7-battle-tactical §13, §18.2
    /// <summary>The wing a squadron flies in (the screen selects a wing by any of its squadrons); -1 for capital ships.</summary>
    public int Wing { get; init; } = -1;
    /// <summary>A squadron in its carrier's hangar (not on the field, cannot be seen or shot).</summary>
    public bool Docked { get; init; }
    /// <summary>The squadron's carrier (-1: none, stranded or based).</summary>
    public int Carrier { get; init; } = -1;
    /// <summary>Living craft of a squadron (hull / craft hull, rounded up); seen enemy squadrons too.</summary>
    public int Craft { get; init; }
    public int TorpedoesLeft { get; init; }
    /// <summary>A carrier's docked squadrons (ids).</summary>
    public IReadOnlyList<int>? DockedSquadrons { get; init; }
    /// <summary>Ticks until a carrier's launch completes (-1: none under way).</summary>
    public int LaunchTicksLeft { get; init; } = -1;
    /// <summary>Ticks until a squadron on its carrier docks (-1: not docking).</summary>
    public int DockTicksLeft { get; init; } = -1;
}

/// <summary>A last-seen marker: where and how an enemy unit was when last seen (hull and shield as last seen). rule: m7-battle-tactical §6.5</summary>
/// <summary>A last-seen marker: what the side saw, including the shield maximum the ship had (scaled like its hull), so an unseen damaged ship never reads stronger. rule: m7-battle-tactical §6.4</summary>
public sealed record MarkerView(int Id, string ClassName, Side Side, Tile Anchor, int Facing, IReadOnlyList<Tile> Tiles, int LastSeenTick, long Hull, long HullMax, long Shield, long ShieldMax);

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
    /// <summary>The enemy owns this system and defends it (public: whose system it is). rule: m7-battle-tactical §16.5.2</summary>
    public bool EnemyDefends { get; init; }
    /// <summary>True when this side deploys at 12 o'clock.</summary>
    public required bool North { get; init; }
    public required IReadOnlyList<Tile> Zone { get; init; }
    public required IReadOnlyList<Tile> KnownDebris { get; init; }
    public required IReadOnlyList<UnitView> Own { get; init; }
    public required IReadOnlyList<UnitView> Enemies { get; init; }
    public required IReadOnlyList<MarkerView> Markers { get; init; }
    /// <summary>Rows closed on each side's half (index by (int)Side); the closed rows are the k rows nearest that side's edge.</summary>
    public required IReadOnlyList<int> ClosedRows { get; init; }
    /// <summary>Ticks until the next row of each attacker side closes (-1 = not an attacker; in a side's view only its own entry is filled, the other is -1).</summary>
    public required IReadOnlyList<int> TicksToClose { get; init; }
    /// <summary>True once hiding has ended (§17.2a): everyone on the field is seen by both sides.</summary>
    public bool HidingEnded { get; init; }
    public int StrandedNow { get; init; }
    /// <summary>Enemy interdiction fields on against this side now, with their direction hints (observer: every field). rule: m7-battle-tactical §15.1, §18.2</summary>
    public IReadOnlyList<InterdictionHint> Interdicted { get; init; } = Array.Empty<InterdictionHint>();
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
    /// <summary>Of the damage dealt, what went into squadrons (shield and hull, before overkill is cut; balance tables). rule: m7-battle-tactical §17.4</summary>
    public long DealtToSquadrons { get; init; }
    /// <summary>For a squadron: damage taken from capital ships' guns (the rest came from squadrons; balance tables). rule: m7-battle-tactical §17.4</summary>
    public long TakenFromShips { get; init; }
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
    /// <summary>Ended because nobody could hurt anybody for NoFightTicks (indecisive). rule: m7-battle-tactical §17.3</summary>
    public bool EndedNoFight { get; init; }
    /// <summary>Ended because one side had only hulks left for HulkTicks while the other could hurt them (that side lost). rule: m7-battle-tactical §17.3</summary>
    public bool EndedHulks { get; init; }
    public required int ForcedOutCount { get; init; }
    /// <summary>Per side (index by (int)Side): one of its jump countdowns was blocked by an enemy interdiction field. rule: m7-battle-tactical §17.4</summary>
    public IReadOnlyList<bool> BlockedByInterdiction { get; init; } = new[] { false, false };
    /// <summary>Per side (index by (int)Side): why it broke off (None: it never did). A side whose enemy broke off with Refused reports
    /// "Enemy withdrew", never a victory (Admiral on #609). rule: m7-battle-tactical §16.5.8, §17.4</summary>
    public IReadOnlyList<BreakOffReason> BreakOff { get; init; } = new[] { BreakOffReason.None, BreakOffReason.None };
    /// <summary>Per side (index by (int)Side): the enemy capital ship its break-off named (-1 none), and its class (null none). Told to both
    /// sides at the end, whatever they saw (Admiral on #610: a battle never ends silently). rule: m7-battle-tactical §16.5.8, §17.4</summary>
    public IReadOnlyList<int> BreakOffHit { get; init; } = new[] { -1, -1 };
    public IReadOnlyList<string?> BreakOffHitClass { get; init; } = new string?[] { null, null };
    /// <summary>Why the battle ended: a side was out (destroyed, left or pushed out: see Summary and the units' ends), the cap, nobody could hurt
    /// anybody, or hulks. rule: m7-battle-tactical §17.3, §17.4</summary>
    public EndCause Cause { get; init; }
    /// <summary>Per side (index by (int)Side): what the battle was for it, by cost (Victory ... Indecisive). The one place a "win" is decided:
    /// <c>Outcome[s].IsWin()</c>. rule: m7-battle-tactical §17.4</summary>
    public IReadOnlyList<TacticalOutcome> Outcome { get; init; } = new[] { TacticalOutcome.Indecisive, TacticalOutcome.Indecisive };
    /// <summary>Per side: the class cost of every unit it brought, and of those destroyed or left as hulks (the outcome's numbers).
    /// rule: m7-battle-tactical §17.4</summary>
    public IReadOnlyList<long> CostStart { get; init; } = new long[] { 0, 0 };
    public IReadOnlyList<long> CostLost { get; init; } = new long[] { 0, 0 };
    /// <summary>The enemy refused battle, or fired and left on a refusal: the side's report says "Enemy withdrew" (its Summary outcome is unchanged for the
    /// strategic game). rule: m7-battle-tactical §16.5.8</summary>
    public bool EnemyWithdrew(Side s) => BreakOff[1 - (int)s] is BreakOffReason.Refused or BreakOffReason.FiredAndLeft;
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
    /// <summary>Called once when the battle is built, before deployment. rule: m7-battle-tactical §16.1</summary>
    void Attach(IAdmiralContext context) { }
    /// <summary>Called once for the defender's admiral when the battle begins, while Place orders are still accepted. rule: m7-battle-tactical §9.5, §16.1</summary>
    void Deploy(SideView view, IOrderSink orders) { }
}

/// <summary>
/// What an admiral may ask besides its view: its own generator and read-only queries on its side's knowledge (the same the player's screen
/// has). Never the other side's view, the battle's generator or hidden state. rule: m7-battle-tactical §16.1 (Admiral, spec draft 2 items 3, 4, 9)
/// </summary>
public interface IAdmiralContext
{
    Side Side { get; }
    /// <summary>This admiral's own generator: seeded from the battle seed and the side, never the battle's.</summary>
    Praedra.Core.Clock.GameRng Rng { get; }
    /// <summary>Ticks a straight run along the unit's planned path to the tile would take (known debris, seen ships), turns not counted; -1 when no path.</summary>
    int PathTicks(int unit, Tile tile);
    /// <summary>The edge tile the unit reaches soonest among those allowed (known debris, seen ships); null when none.</summary>
    Tile? NearestEdge(int unit, Func<Tile, bool> allowed);
    IReadOnlyList<(int Unit, Tile Tile)> PreviewMove(IReadOnlyList<int> unitIds, Tile dest);
    ReachPreview PreviewReach(int unitId, Tile anchor, int facing);
    /// <summary>Whether the attacker knows this tile's debris at deployment (the home-ground rule, public).</summary>
    bool AttackerKnowsAtDeployment(Tile t);
    /// <summary>The side knows its own losses: true when its own unit was destroyed (not when it jumped out or was pushed off the field by the
    /// closing field). Ponytail on #609. rule: m7-battle-tactical §16.5.8</summary>
    bool OwnDestroyed(int unit);
    /// <summary>The field's shape only (never its debris): on the field, and an edge tile. rule: m7-battle-tactical §2.5</summary>
    bool In(Tile t);
    bool IsEdge(Tile t);
    /// <summary>Ticks until the tile's row closes as far as this side is told (its own half's countdown always; the other half's only as the
    /// view shows it, §18.2), if nobody fires meanwhile: 0 = closed now, -1 = not due or not told. rule: m7-battle-tactical §16.4.10 (QA-154)</summary>
    int TicksUntilClosed(Tile t) => -1;
    /// <summary>The line between two hex centres is clear of the debris this side knows (§6.2). rule: m7-battle-tactical §16.4.6 (QA-154)</summary>
    bool KnownClear(Tile a, Tile b) => true;
}
