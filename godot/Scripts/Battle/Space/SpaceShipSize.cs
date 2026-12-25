using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// How big the ships are drawn, of their models: a dial to try out with one's own hands (order 125). For the eye only: the rules know nothing of it, who wins stays the same, and it can be turned in the middle of a battle. Everything about a ship shrinks round its middle:
/// hull, shadow, turrets and the mouths of their guns, doors, flames, the spots where hits land, its ring and how high it rises over a friend. Squadrons, rocks and what the circles of the guns reach stay as they are. It is kept with what the field shows (SpaceCommand.Shows.cs).
/// </summary>
public static class SpaceShipSize
{
    public static readonly int[] Choices = [100, 80, 65]; public const string File = "user://space-shows.cfg", Label = "Ship size";
    /// <summary>In a hundred, and as a share of one.</summary>
    public static int Percent { get; private set; } = 100; public static float Share => Percent / 100f;

    /// <summary>What was chosen the last time; a file that says something else counts as none.</summary>
    public static void AsKept() { var c = new ConfigFile(); Percent = c.Load(File) == Error.Ok && c.GetValue("ships", "size", 100).AsInt32() is var p && Choices.Contains(p) ? p : 100; }
    /// <summary>keeps: also for the next start of the game.</summary>
    public static void Set(int percent, bool keeps) { if (!Choices.Contains(percent)) return; Percent = percent; if (!keeps) return; var c = new ConfigFile(); c.Load(File); c.SetValue("ships", "size", percent); if (c.Save(File) is var err and not Error.Ok) GD.PushWarning($"The ships' size could not be kept: {err}"); }
}
