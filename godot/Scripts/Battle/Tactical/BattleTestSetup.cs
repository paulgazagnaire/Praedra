using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;
using FileAccess = Godot.FileAccess;

namespace PraedraViewer.Battle;

/// <summary>
/// One battle of the test mode as the setup screen fills it in (02-brief-battle-screen-lead step 2): the two fleets, who commands each side,
/// whose system it is, the field and its debris, the seeds, fog and speed. Saved setups are JSON files in user://battle-setups/.
/// It only fills <see cref="TacticalSetup"/>; every rule stays in the engine.
/// </summary>
public sealed class BattleTestSetup
{
    public sealed class ShipCount { public string Class { get; set; } = ""; public int Count { get; set; } }

    public string Name { get; set; } = "";
    public List<ShipCount> Hand { get; set; } = new();
    public List<ShipCount> Collective { get; set; } = new();
    /// <summary>"Hand", "Collective" or "Watch" (two computer admirals).</summary>
    public string You { get; set; } = "Hand";
    /// <summary>The other side: "Computer" (the scripted admiral) or "Still" (stands still, for tests).</summary>
    public string Enemy { get; set; } = "Computer";
    /// <summary>Whose system: "Hand", "Collective" or "Neutral". The owner defends and deploys second (m7-battle-tactical §9).</summary>
    public string Owner { get; set; } = "Collective";
    public bool AttackerNorth { get; set; } = true;
    /// <summary>Field diameter, 0 = from the fleets (m7-battle-tactical §2.6), else 20 to 48.</summary>
    public int Diameter { get; set; }
    public int Debris { get; set; } = 8;
    public int FieldNumber { get; set; } = 1;
    public int Seed { get; set; } = 1;
    public bool Fog { get; set; } = true;
    public int HandLeadership { get; set; } = 40;
    public int CollectiveLeadership { get; set; } = 40;
    public bool HandRetreating { get; set; }
    public bool CollectiveRetreating { get; set; }
    public float Speed { get; set; } = 1f;
    /// <summary>Camera slant in degrees from the ground (Admiral 2026-12-12: DEFAULT 55; 45 and 60 to compare).</summary>
    public float Pitch { get; set; } = 55f;
    /// <summary>Damage in the played battle, percent of the data's weapons (TacticalDamagePercent); 0 = the data's DEFAULT (50 today).</summary>
    public int DamagePercent { get; set; }

    public List<ShipCount> Of(Side s) => s == Side.Hand ? Hand : Collective;
    public Side? YouSide => You switch { "Hand" => Side.Hand, "Collective" => Side.Collective, _ => null };
    public Side? OwnerSide => Owner switch { "Hand" => Side.Hand, "Collective" => Side.Collective, _ => null };
    public int ShipTotal(Side s) => Of(s).Sum(x => x.Count);

    public int Count(Side s, string cls) => Of(s).FirstOrDefault(x => x.Class == cls)?.Count ?? 0;
    public void SetCount(Side s, string cls, int n)
    {
        var list = Of(s);
        var e = list.FirstOrDefault(x => x.Class == cls);
        if (e == null) { if (n <= 0) return; list.Add(e = new ShipCount { Class = cls }); }
        e.Count = Math.Clamp(n, 0, 40);
        list.RemoveAll(x => x.Count <= 0);
    }

    /// <summary>The engine's setup. The side you command is Player; the other is the scripted admiral or stands still; watching = both scripted.</summary>
    public TacticalSetup ToCore()
    {
        Commander Cmd(Side s) => YouSide == s ? Commander.Player : YouSide == null || Enemy == "Computer" ? Commander.Scripted : Commander.None;
        SideSetup SideOf(Side s) => new(new[] { new FleetSetup(Of(s).Where(x => x.Count > 0).SelectMany(x => Enumerable.Repeat(new ShipSetup(x.Class), x.Count)).ToList(),
            s == Side.Hand ? HandLeadership : CollectiveLeadership) }, Cmd(s), s == Side.Hand ? HandRetreating : CollectiveRetreating);
        return new TacticalSetup
        {
            Hand = SideOf(Side.Hand), Collective = SideOf(Side.Collective), Owner = OwnerSide, AttackerNorth = AttackerNorth,
            FieldSeed = (ulong)Math.Max(1, FieldNumber), BattleSeed = (ulong)Math.Max(1, Seed), DebrisPercent = Debris, Diameter = Diameter, KeepEvents = true,
        };
    }

    public BattleTestSetup Copy() => JsonSerializer.Deserialize<BattleTestSetup>(JsonSerializer.Serialize(this));

    // ---------------------------------------------------------------- ready-made setups (test data, not rules)

    static BattleTestSetup Make(string name, string hand, string coll, string owner = "Collective", string you = "Hand", int field = 1)
    {
        var s = new BattleTestSetup { Name = name, Owner = owner, You = you, FieldNumber = field };
        foreach (var (list, text) in new[] { (s.Hand, hand), (s.Collective, coll) })
            foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int c = part.LastIndexOf(':');
                list.Add(new ShipCount { Class = c < 0 ? part : part[..c], Count = c < 0 ? 1 : int.Parse(part[(c + 1)..]) });
            }
        return s;
    }

    /// <summary>The ready-made battles of the setup screen. "Normal" is the brief's normal battle: about 10 ships against 7.</summary>
    public static readonly BattleTestSetup[] Presets =
    {
        Make("Skirmish, 3 against 3", "Mandate,Writ,Warrant", "Rake,Shiv,Wasp"),
        Make("Normal, 10 against 7", "Mandate:2,Decree:2,Warrant:2,Writ:2,Injunction,Statute", "Barricade,Rake:2,Shiv,Homeward,Wasp,Dodger"),
        Make("You defend, 7 against 10", "Mandate:2,Decree:2,Warrant:2,Writ:2,Injunction,Statute", "Barricade,Rake:2,Shiv,Homeward,Wasp,Dodger", owner: "Collective", you: "Collective"),
        Make("Big, 20 against 20", "Edict,Mandate:3,Mandate II:2,Decree:3,Decree II:2,Warrant:3,Writ:3,Statute,Injunction,Subpoena",
            "Barricade:2,Homeward:2,Rake:4,Shiv:3,Wasp:3,Dodger:2,Grudge,Snare,Ark,Jubilee"),
        Make("Watch two computer admirals", "Mandate:2,Decree:2,Warrant:2,Writ:2", "Barricade,Rake:2,Shiv:2,Homeward,Wasp", you: "Watch"),
    };

    // ---------------------------------------------------------------- saved setups

    public const string SaveDir = "user://battle-setups";

    public static IReadOnlyList<string> SavedNames()
    {
        string dir = ProjectSettings.GlobalizePath(SaveDir);
        if (!Directory.Exists(dir)) return Array.Empty<string>();
        return Directory.GetFiles(dir, "*.json").Select(Path.GetFileNameWithoutExtension).Where(n => !n.StartsWith('_')).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public void Save()
    {
        string dir = ProjectSettings.GlobalizePath(SaveDir);
        Directory.CreateDirectory(dir);
        string file = string.Concat((Name.Length == 0 ? "battle" : Name).Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' ? c : '_')).Trim();
        File.WriteAllText(Path.Combine(dir, file + ".json"), JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static BattleTestSetup Load(string name)
    {
        string path = Path.Combine(ProjectSettings.GlobalizePath(SaveDir), name + ".json");
        try { return File.Exists(path) ? JsonSerializer.Deserialize<BattleTestSetup>(File.ReadAllText(path)) : null; }
        catch (JsonException) { return null; }
    }

    /// <summary>The setup last fought, so the test mode opens where you left it.</summary>
    public static BattleTestSetup Last
    {
        get { var s = Load("_last") ?? Presets[1].Copy(); if (s.Name == "_last") s.Name = ""; return s; }
        set { var c = value.Copy(); c.Name = "_last"; c.Save(); }
    }
}

/// <summary>The tactical battle's data and numbers for the screens: the same tables as the game (copied out of the package by GameBoot).</summary>
public static class TacticalBoot
{
    static TacticalData _data;
    static TacticalParams _params;

    public static TacticalParams Params { get { Load(); return _params; } }
    public static TacticalData Data { get { Load(); return _data; } }

    static void Load()
    {
        if (_data != null) return;
        GameBoot.LoadData();
        string root = Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data");
        _params = TacticalParams.Load(Path.Combine(root, "design"));
        _data = TacticalData.Load(root, _params);
    }
}
