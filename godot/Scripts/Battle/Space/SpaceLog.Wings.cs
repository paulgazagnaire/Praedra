using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The squadrons of a battle log (rule sheet m7-space-battle §14; one squadron is one fighter, 62-work-order-one-fighter). A squadron is a unit like a ship: its number in the picture is its place behind the ships, so
/// that a shot can go from anybody to anybody. What they fire and what is fired at them stands in a list of its own.
/// </summary>
public sealed partial class SpaceLog
{
    public Ship[] Crafts { get; private set; } = [];
    /// <summary>All units: the ships, then the squadrons.</summary>
    public Ship[] Units => _units ??= [.. Ships, .. Crafts]; Ship[] _units;
    public enum Berth { Aboard, Rearming, Launching, Flying, Docking }
    /// <summary>Every change of what a squadron does; every shot by or at one, in the order they were fired; the squadrons that were shot down. Unit: its number as above. Moments in seconds.</summary>
    public readonly List<(float At, int Unit, Berth State)> Berths = new(); public readonly List<Shot> WingShots = new(); public readonly List<(float At, int Unit)> Downs = new();
    /// <summary>One turn of a close-in gun at a pair of torpedoes on its way (rule: m7-space-battle §14.19). N: the number of the turn that dropped them; Ship: whose gun, -1: nobody sees it; Down: both are gone.</summary>
    public readonly record struct PairShot(float At, int N, int Ship, string Mount, Vector3 Place, bool Down); public readonly List<PairShot> PairShots = new();
    public bool IsCraft(int unit) => unit >= Ships.Length;
    /// <summary>It tells of a squadron, not of a ship: the lines of news about ships leave it alone.</summary>
    public bool AboutCraft(Rules.SpaceEvent what) => IsCraft(what switch { Rules.ShieldChanged e => e.Ship, Rules.SightChanged e => e.Ship, Rules.ShipDestroyed e => e.Ship, Rules.SystemHit e => e.Ship, Rules.OrderTaken e => e.Order.Ship, Rules.ShipGotAway e => e.Ship, Rules.ShipLeft e => e.Ship /* aboard a carrier that jumps: QA-195 */, _ => -1 });
}
