using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>The systems that take damage, in the order of today's roll. rule: m7-space-battle §12.8</summary>
public enum SpaceSystem { ShieldGen, Weapons, HoldBeam, Engines, Jump }

/// <summary>How a turn of shells ended. Armour: CIWS on armour, or a turn whose every shell glanced off an Edict; Engines: CIWS from behind that struck bare engines; Own: a ship of the shooter's side stopped it, and nothing else happened. rule: m7-space-battle §12.5, §12.10, §12.17, §16.5</summary>
public enum ShellEnd { Hull, Shield, Bounced, Missed, Rock, Gone, Armour, Engines, Own }

/// <summary>Helpless: one side had nothing left that could hurt an enemy, and what was left of it got away. Left: the last ship of a side has left the field. rule: m7-space-battle §15, §19.5</summary>
public enum SpaceEndReason { Destroyed, Cap, Losses, Helpless, Left, Task }

/// <summary>
/// Something that happened in a tick. The log writes these, and a live battle hands them to the screen (<see cref="SpaceBattle.DrainEvents"/>), each side only
/// what it may know. Places in millimetres. rule: m7-space-battle §16.5, §16.7, §17.2
/// </summary>
public abstract record SpaceEvent(int Tick);

/// <summary>The unit took this order. CannotHurt: an attack on a target its guns do nothing to as long as the shield is up. rule: m7-space-battle §8</summary>
public sealed record OrderTaken(int Tick, SpaceOrder Order, bool CannotHurt) : SpaceEvent(Tick)
{
    /// <summary>Nobody gave it: the ship goes on fighting by itself. rule: m7-space-battle §9</summary>
    public bool OwnWill { get; init; }
    /// <summary>It goes past a nearer enemy, because this one hurts its side the most. rule: m7-space-battle §9 (order 121)</summary>
    public bool HurtsMost { get; init; }
    /// <summary>The enemy that it leaves for this one, although that one lives: nobody sees it any more, or it is small and this one is big, or it is out of reach. -1: none. rule: m7-space-battle §9 (orders 147, 231)</summary>
    public int Leaves { get; init; } = -1;
    /// <summary>It leaves that one because it did not get it into its reach. rule: m7-space-battle §9 (order 231)</summary>
    public bool OutOfReach { get; init; }
    /// <summary>It goes for this one because the battle is about it. rule: m7-space-battle §9 (order 158)</summary>
    public bool Cause { get; init; }
}
public sealed record OrderRefused(int Tick, SpaceOrder Order, string Why) : SpaceEvent(Tick);
/// <summary>An order that ended by itself: "gone" (the target or the friend is no more), "lost" (the target was not found again), "left" (it has left the field), of a retreat "engines" and "jump" (broken), and of an attack "guns" (none is left). rule: m7-space-battle §8, §10.5</summary>
public sealed record OrderEnded(int Tick, SpaceOrder Order, string Why) : SpaceEvent(Tick);
public sealed record PlanMade(int Tick, int Ship, PlanReason Why, Plan Plan) : SpaceEvent(Tick);
/// <summary>The ship has an order and no room to move at all: For is the ship in its way, -1 = a rock or the edge. -2: it waits out of reach until its target's shield has fallen. rule: m7-space-battle §7.9, §19.6</summary>
public sealed record ShipWaits(int Tick, int Ship, int For) : SpaceEvent(Tick);
/// <summary>Nothing left to fly.</summary>
public sealed record PlanDone(int Tick, int Ship, Motion At) : SpaceEvent(Tick);
/// <summary>A turret begins to swing to this target. rule: m7-space-battle §11.5</summary>
public sealed record TurretAims(int Tick, int Ship, string Mount, int Target) : SpaceEvent(Tick);

/// <summary>
/// One shell: it will strike the hull so many thousandths of the length ahead of the middle, or pass so many metres off the bow (plus) or the stern. Glances: the plates of an Edict
/// turn it away, when it meets the bare hull and not from behind. rule: m7-space-battle §12.11
/// </summary>
public readonly record struct SpaceShot(bool Hit, int Along, int MissM, bool Glances = false);

/// <summary>
/// One turn of one turret. The shells leave (FromX, FromY) in FromTick and land in Land; (ToX, ToY) is where the gunner expects the target then. A side that
/// does not see the shooter gets Ship -1, no mount, and the place and tick in which the shells come into its sight. rule: m7-space-battle §12.3, §16.5, §16.7
/// </summary>
public sealed record TurnFired(int Tick, int N, int Ship, GunKind Gun, GunArc Arc, string Mount, int Target, int FromTick, long FromX, long FromY, int Land, long ToX, long ToY,
    ImmutableArray<SpaceShot> Shots) : SpaceEvent(Tick)
{
    /// <summary>Shells that fly straight on and belong to nobody: the way of each. Then the <see cref="Shots"/> say nothing, for nobody knows yet what they will strike. Empty for CIWS, torpedoes and the guns of squadrons,
    /// and with <see cref="SpaceParams.RealShells"/> off. rule: m7-space-battle §12.15</summary>
    public ImmutableArray<ShellWay> Ways { get; init; } = ImmutableArray<ShellWay>.Empty;
}

/// <summary>
/// The way of one shell: it is at (X, Y), millimetres on the field, in <see cref="TurnFired.FromTick"/>, flies on by (VX, VY) micrometres a tick, always the same, and is gone after tick Last when nothing has stopped it.
/// A pulse shell does its whole way within the tick in which it is fired: (VX, VY) is all of it, and Last is that tick. rule: m7-space-battle §12.15
/// </summary>
public readonly record struct ShellWay(long X, long Y, long VX, long VY, int Last);

/// <summary>
/// Where one shell came to its end: which one of its turn, at (X, Y) on the field, so many thousandths of this tick after the tick before; and where on the hull it struck, thousandths of the length ahead of the middle and
/// of the width to starboard. rule: m7-space-battle §12.15
/// </summary>
public readonly record struct ShellStrike(int Shell, long X, long Y, int Part, int Along, int Across);

/// <summary>What that turn did. Rock: the shells a rock took, at (AtX, AtY). Shells that belong to nobody may strike several hulls in several ticks: then there is one for each hull and tick, Target is who was
/// really struck (with End Rock: whom they were meant for), and a turn that meets nobody has none. rule: m7-space-battle §12.5, §12.15</summary>
public sealed record TurnLanded(int Tick, int N, int Target, ShellEnd End, int Hits, long Shield, long Hull, int Bounced, int Rock, long AtX, long AtY, int Glanced = 0) : SpaceEvent(Tick)
{
    public ImmutableArray<ShellStrike> Strikes { get; init; } = ImmutableArray<ShellStrike>.Empty;
}
public sealed record ShieldChanged(int Tick, int Ship, bool Up) : SpaceEvent(Tick);
/// <summary>
/// One turn of CIWS at the pair of torpedoes N (the number of its <see cref="TurnFired"/>), which was at (X, Y) then. Down: it is gone and lands nowhere. A side that does not see who fired gets Ship -1, no mount, and
/// the place of the pair as the place it was fired from. rule: m7-space-battle §14.19
/// </summary>
public sealed record TorpedoesShotAt(int Tick, int N, int Ship, string Mount, long FromX, long FromY, long X, long Y, bool Down) : SpaceEvent(Tick);
/// <summary>By is the ship that did it, the last one that hurt it in this tick; -1 for a side that does not see that one. rule: m7-space-battle §12.8, §12.10</summary>
public sealed record SystemHit(int Tick, int Ship, SpaceSystem What, int Hits, int By) : SpaceEvent(Tick);
public sealed record SightChanged(int Tick, int Side, int Ship, bool Seen) : SpaceEvent(Tick);
public sealed record GasChanged(int Tick, int Ship, bool In) : SpaceEvent(Tick);
/// <summary>
/// A squadron came aboard, began to rearm, left its carrier, was clear of it, or came in to dock. ReadyAt: the tick in which it has its torpedoes again, -1 = it is ready.
/// rule: m7-space-battle §14.3, §14.12
/// </summary>
public sealed record WingChanged(int Tick, int Unit, FighterState State, int ReadyAt, int Torpedoes) : SpaceEvent(Tick);
/// <summary>By: the ship whose shell did it, -1 when this side did not see it.</summary>
public sealed record ShipDestroyed(int Tick, int Ship, int By) : SpaceEvent(Tick)
{
    /// <summary>Where it breaks in two, see <see cref="OldWreck.BreakM"/>. rule: m7-space-battle §33.5</summary>
    public int BreakM { get; init; }
}
/// <summary>From now on this side has nothing left that could hurt an enemy, wherever they stand, and the other side has: when it stays so, it has lost in <see cref="SpaceParams.HelplessTicks"/>.
/// On false: that is over, it can hurt somebody again. Both sides are told. rule: m7-space-battle §15.3</summary>
public sealed record SideHelpless(int Tick, int Side, bool On) : SpaceEvent(Tick);
/// <summary>A ship in its dock is all that is left of its side, and an enemy that can hurt it has it in reach (By): the time after which it gives up begins to run. Done: it has given up and was destroyed, told after <see cref="ShipDestroyed"/>. Both sides are told. rule: m7-space-battle §31.8</summary>
public sealed record DockGivesUp(int Tick, int Ship, int By, bool Done) : SpaceEvent(Tick);
/// <summary>It has the order to leave the field, or has it no more. Told to its own side and to an enemy that sees it. rule: m7-space-battle §19.4</summary>
public sealed record ShipLeaving(int Tick, int Ship, bool On) : SpaceEvent(Tick);
/// <summary>It has come to the edge and its jump drive counts down: at At it is gone. rule: m7-space-battle §19.2</summary>
public sealed record ShipJumps(int Tick, int Ship, int At) : SpaceEvent(Tick);
/// <summary>Its field generator runs from now on, or is off again. Told to its own side and to an enemy that sees it. rule: m7-space-battle §21.2</summary>
public sealed record FieldChanged(int Tick, int Ship, bool On) : SpaceEvent(Tick);
/// <summary>An enemy field keeps this side in the battle from now on, or does so no more. Eighth: where from, as <see cref="Trap"/> has it. rule: m7-space-battle §21.3</summary>
public sealed record SideTrapped(int Tick, int Side, bool On, int Eighth, bool Outrun = false) : SpaceEvent(Tick); // Outrun: the field is still there, but nobody has caught them. rule: m7-space-battle §21.8
/// <summary>Its count at the edge stands still because of this; None: nothing holds it any more, it goes on. rule: m7-space-battle §21.1</summary>
public sealed record JumpStopped(int Tick, int Ship, JumpHold Why) : SpaceEvent(Tick);
/// <summary>Its hold beam reaches this ship and begins to take hold; holds it; or has lost it, and why. Told to both sides. rule: m7-space-battle §22.2, §22.5</summary>
public sealed record BeamChanged(int Tick, int Ship, int Target, BeamStep What, BeamBlock Why) : SpaceEvent(Tick);
/// <summary>This side sees engines burn beyond its sight, or does so no more. Ship: what it is seen to be now, -1 when it was only lost. rule: m7-space-battle §24</summary>
public sealed record ContactChanged(int Tick, int Side, int Number, bool On, int Ship) : SpaceEvent(Tick);
/// <summary>The attackers' edge has begun to move in (Metres 0), or has come so far by now; told every 500 m. Side: the attackers. rule: m7-space-battle §27.5</summary>
public sealed record FrontMoves(int Tick, int Side, int Metres) : SpaceEvent(Tick)
{
    /// <summary>Not because nobody has met anybody: the attackers have come no nearer and fought no bigger ship for a long time.</summary>
    public bool Idle { get; init; }
}
/// <summary>The front is in the middle of the field: from now on everybody is seen. rule: m7-space-battle §27.4</summary>
public sealed record HidingEnded(int Tick) : SpaceEvent(Tick);
/// <summary>The front is no more, the whole field is open again. rule: m7-space-battle §27.5</summary>
public sealed record FrontGone(int Tick) : SpaceEvent(Tick)
{
    /// <summary>The first shot of the battle took it away; else it was a blow between an attacker and a bigger enemy.</summary>
    public bool First { get; init; }
}
/// <summary>The flagship is gone, and the Admiral of this side is on another ship; To -1: no ship of the side is left. Told to the enemy when it sees the new one, with From -1 when it did not see the old
/// one go. rule: m7-space-battle §28.3, §28.4</summary>
public sealed record FlagshipMoved(int Tick, int Side, int From, int To) : SpaceEvent(Tick);
/// <summary>A ship has come out of the Deep here, bow this way, in the place of that one; -1: of nobody, or an enemy's, whose place is not told. Both sides see the light of it. rule: m7-space-battle §32.2</summary>
public sealed record ShipArrived(int Tick, int Ship, int For, long X, long Y, int Heading) : SpaceEvent(Tick);
/// <summary>It has left the field by its order. It is not destroyed and not lost. rule: m7-space-battle §19.2</summary>
public sealed record ShipLeft(int Tick, int Ship) : SpaceEvent(Tick);
/// <summary>Its side has lost, and it left the field. rule: m7-space-battle §15.3</summary>
public sealed record ShipGotAway(int Tick, int Ship) : SpaceEvent(Tick);
/// <summary>Winner 0 the Hand, 1 the Collective, -1 nobody.</summary>
public sealed record BattleEnded(int Tick, int Winner, SpaceEndReason Reason) : SpaceEvent(Tick);
