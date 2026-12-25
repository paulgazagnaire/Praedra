using System;
using System.Collections.Generic;
using System.Linq;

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
    public bool IsCraft(int unit) => unit >= Ships.Length;
}
