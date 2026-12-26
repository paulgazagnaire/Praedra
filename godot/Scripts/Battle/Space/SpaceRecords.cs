using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The battles that were fought here, one small file each beside the saved games, so that a battle somebody tells us about can be fought again: `sim space replay FILE` (65-first-fight-without-fighters, C6).
/// What is in a file the battle knows itself (<see cref="Praedra.Core.SpaceBattle.SpaceRecord"/>); only the newest twenty stay. The battles of a campaign have a folder and a number of their own: about fifty come in one game, most of them led by the computer, and they must not push out those he fought in "Space battle".
/// </summary>
public static class SpaceRecords
{
    public static string Folder => ProjectSettings.GlobalizePath("user://space-battles"); public static string Campaign => ProjectSettings.GlobalizePath("user://campaign-battles"); const int Most = 20, MostOfCampaign = 60;
    /// <summary>Which game this is: its version with the commit it was built from.</summary>
    public static string Version { get; } = typeof(SpaceRecords).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

    /// <summary>The file for a battle that begins now. Their names begin with the moment, so that the oldest one is the first by name.</summary>
    public static string New(string setup, bool campaign = false)
    {
        string name = $"{DateTime.Now:yyyy-MM-dd HH-mm-ss} {setup.Replace(':', ' ')}", folder = campaign ? Campaign : Folder, path = Path.Combine(folder, name + ".txt"); for (int n = 2; File.Exists(path); n++) path = Path.Combine(folder, $"{name} {n}.txt"); return path;
    }

    /// <summary>A battle that was left in the middle, and whether this game can fight it again to the same point: not with other rules or another version. Null: there is none.</summary>
    public static (Praedra.Core.SpaceBattle.SpaceRecord Of, bool Ours)? Left(string path, Praedra.Core.SpaceBattle.SpaceData rules)
    {
        if (path == null || !File.Exists(path)) return null;
        try { var r = Praedra.Core.SpaceBattle.SpaceRecord.Read(path); return (r, r.Version == Version && r.Fits(rules)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or ArgumentException) { GD.PushWarning($"The battle in {Path.GetFileName(path)} cannot be read: {e.Message}"); return null; }
    }

    /// <summary>The folder of the battles of a campaign that are not over; and where the files with the rules lie.</summary>
    public static string Going => ProjectSettings.GlobalizePath("user://battles-going-on"); public static string Design => Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data", "design");

    /// <summary>Writes the battle down as far as it has come. Called on the thread that fights it. A full disk must not end a battle: then there is no file.</summary>
    public static void Write(Praedra.Core.SpaceBattle.SpaceBattle battle, Praedra.Core.SpaceBattle.SpaceChase chase, string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)); battle.Record.Version = Version; string half = path + ".half"; if (chase == null) battle.Record.Write(half); else chase.Write(half, battle); File.Move(half, path, true); // a game that ends in the middle of the writing leaves the file of ten seconds ago whole
            foreach (string old in Directory.GetFiles(Path.GetDirectoryName(path), "*.txt").OrderDescending(StringComparer.Ordinal).Skip(Path.GetDirectoryName(path) == Campaign ? MostOfCampaign : Most)) File.Delete(old);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"This battle could not be written down: {e.Message}"); }
    }
}
