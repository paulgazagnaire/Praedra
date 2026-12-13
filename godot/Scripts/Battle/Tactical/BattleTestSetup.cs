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
    /// <summary>The other side: "Computer" (the computer admiral, m7-battle-tactical §16.4; DEFAULT, Admiral 2026-12-12), "Scripted" (the
    /// crude version-1 opponent, §16.2) or "Still" (stands still, for tests). Watching: both sides get it (Still = computer admirals).</summary>
    public string Enemy { get; set; } = "Computer";
    /// <summary>Whose system: "Hand", "Collective" or "Neutral". The owner defends and deploys second (m7-battle-tactical §9).</summary>
    public string Owner { get; set; } = "Collective";
    public bool AttackerNorth { get; set; } = true;
    /// <summary>The system whose planet is drawn far below the field (drawing only); empty = one picked by the field number.</summary>
    public string System { get; set; } = "";
    /// <summary>What is drawn behind the battle: "planet" (stars and the system's planet, DEFAULT), "stars" or "off" (plain black).</summary>
    public string Backdrop { get; set; } = "planet";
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

    /// <summary>Where the squadrons start: "Aboard" their side's carriers (filled in fleet order, each up to its room; what does not fit starts
    /// launched), or "Launched" in the side's zone (m7-battle-tactical §13.1: a squadron named as a ship of its own starts launched).</summary>
    public string SquadronsStart { get; set; } = "Aboard";

    public List<ShipCount> Of(Side s) => s == Side.Hand ? Hand : Collective;
    public Side? YouSide => You switch { "Hand" => Side.Hand, "Collective" => Side.Collective, _ => null };
    public Side? OwnerSide => Owner switch { "Hand" => Side.Hand, "Collective" => Side.Collective, _ => null };
    /// <summary>Ships of a side, squadrons not counted (the fleets' lists hold both).</summary>
    public int ShipTotal(Side s) => Of(s).Where(x => !IsSquadron(x.Class)).Sum(x => x.Count);
    public int SquadronTotal(Side s) => Of(s).Where(x => IsSquadron(x.Class)).Sum(x => x.Count);
    static bool IsSquadron(string cls) => TacticalBoot.Data.TryClass(cls, out var c) && c.IsSquadron;

    /// <summary>One carrier of a side and the squadrons the setup puts aboard it.</summary>
    public sealed record Berth(string Carrier, int Number, int Room, List<string> Squadrons);

    /// <summary>
    /// Which squadron goes aboard which carrier: the side's ships in fleet order, each carrier filled up to its room (combat-ship-stats
    /// fighter_squadrons) with the squadrons in the order the setup lists them; the rest start launched. With "Launched" every squadron
    /// starts launched. Test data, not a rule: the engine only checks the room (m7-battle-tactical §13.1).
    /// </summary>
    public (List<Berth> Berths, List<string> Launched) Loadout(Side s)
    {
        var d = TacticalBoot.Data;
        var berths = new List<Berth>();
        var number = new Dictionary<string, int>();
        foreach (var x in Of(s))
            if (d.TryClass(x.Class, out var c) && !c.IsSquadron)
                for (int i = 0; i < x.Count; i++)
                {
                    number[x.Class] = number.GetValueOrDefault(x.Class) + 1;
                    if (c.FighterSquadrons > 0) berths.Add(new Berth(x.Class, number[x.Class], c.FighterSquadrons, new List<string>()));
                }
        var launched = new List<string>();
        int b = 0;
        foreach (var x in Of(s))
            if (IsSquadron(x.Class))
                for (int i = 0; i < x.Count; i++)
                {
                    while (b < berths.Count && berths[b].Squadrons.Count >= berths[b].Room) b++;
                    if (SquadronsStart == "Aboard" && b < berths.Count) berths[b].Squadrons.Add(x.Class);
                    else launched.Add(x.Class);
                }
        return (berths, launched);
    }

    public int Count(Side s, string cls) => Of(s).FirstOrDefault(x => x.Class == cls)?.Count ?? 0;
    public void SetCount(Side s, string cls, int n)
    {
        var list = Of(s);
        var e = list.FirstOrDefault(x => x.Class == cls);
        if (e == null) { if (n <= 0) return; list.Add(e = new ShipCount { Class = cls }); }
        e.Count = Math.Clamp(n, 0, 40);
        list.RemoveAll(x => x.Count <= 0);
    }

    /// <summary>The engine's setup. The side you command is Player; the other is the computer admiral, the scripted one, or stands still.</summary>
    public TacticalSetup ToCore()
    {
        Commander Admiral() => Enemy == "Scripted" ? Commander.Scripted : Commander.Computer;
        Commander Cmd(Side s) => YouSide == s ? Commander.Player : YouSide == null || Enemy != "Still" ? Admiral() : Commander.None;
        SideSetup SideOf(Side s)
        {
            // the ships in fleet order, each carrier with its squadrons aboard; squadrons that start launched are ships of their own (§13.1)
            var (berths, launched) = Loadout(s);
            var ships = new List<ShipSetup>();
            int b = 0;
            foreach (var x in Of(s).Where(x => x.Count > 0 && !IsSquadron(x.Class)))
                for (int i = 0; i < x.Count; i++)
                {
                    bool carrier = b < berths.Count && berths[b].Carrier == x.Class && berths[b].Number == i + 1;
                    ships.Add(carrier && berths[b].Squadrons.Count > 0 ? new ShipSetup(x.Class, Squadrons: berths[b].Squadrons.ToList()) : new ShipSetup(x.Class));
                    if (carrier) b++;
                }
            ships.AddRange(launched.Select(q => new ShipSetup(q)));
            return new(new[] { new FleetSetup(ships, s == Side.Hand ? HandLeadership : CollectiveLeadership) }, Cmd(s), s == Side.Hand ? HandRetreating : CollectiveRetreating);
        }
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

    // the Collective fleet of the measured battles: the old "Normal" list (cost 630)
    const string CollectiveTen = "Barricade,Rake:2,Shiv,Homeward,Wasp,Dodger,Fang:3,Swift:3,Breaker:2";

    /// <summary>
    /// The four measured battles of the setup screen, measured by the rules lead on the computer admiral v2 with self-defence (#609 cb5d248;
    /// First battle re-cut on #609 29d430d with CollectiveStaysOnceFired on): the Hand seat against the computer Collective, 8% debris,
    /// pooled over three field sizes; wins per 100 counted as the end report names them (Victory, Costly victory, Enemy driven off:
    /// TacticalOutcomes.IsWin). First battle (Mandate:2,Injunction,Statute against Rake:2,Grudge,Wasp, Admiral 2026-12-13): no orders 58,
    /// one move at 90 s 65, one ship at 1:15 (the first-five film's play) 58, attack-nearest 64, good admiral (the computer) 79; something
    /// destroyed in 98+ of 100, the Collective leaving unhurt in 9 or fewer. Fair: attack-nearest 6, good admiral
    /// 54. Attack their home ground: 6 and 35. Hard: 8 and 20. The first is the test mode's default (Admiral). "Hopeless" is the old "Normal".
    /// </summary>
    public static readonly BattleTestSetup[] Presets =
    {
        // squadrons ride their side's carriers in fleet order (Mandate 6, Decree 2, Injunction and Statute 1; Barricade 10, Homeward 4)
        Make(FirstName, "Mandate:2,Injunction,Statute", "Rake:2,Grudge,Wasp", owner: "Neutral"),
        Make(FairName, "Mandate:3,Decree:2,Injunction:2,Statute:2,Warrant:2,Sickle:6,Gleaner:4,Thresher:2", CollectiveTen, owner: "Neutral"),
        Make(HomeGroundName, "Mandate:3,Decree:2,Injunction:2,Statute:2,Warrant:3,Sickle:6,Gleaner:3,Thresher:2", CollectiveTen),
        Make(HardName, "Mandate:2,Decree:3,Injunction:2,Statute:2,Warrant:2,Sickle:6,Gleaner:4,Thresher:2", CollectiveTen),
        Make(Hopeless, "Mandate:2,Decree:2,Warrant:2,Writ:2,Injunction,Statute,Sickle:4,Gleaner:3,Thresher:1", CollectiveTen),
        Make("Skirmish, 3 against 3", "Mandate,Writ,Warrant", "Rake,Shiv,Wasp"),
        Make("You defend, 7 against 10", "Mandate:2,Decree:2,Warrant:2,Writ:2,Injunction,Statute,Sickle:4,Gleaner:3,Thresher:1", CollectiveTen, owner: "Collective", you: "Collective"),
        Make(Carriers, "Mandate:2,Decree:2,Sickle:6,Gleaner:4,Thresher:2", "Barricade,Homeward,Rake:2,Fang:5,Swift:4,Ox:2,Breaker:2"),
        Make("Big, 20 against 20", "Edict,Mandate:3,Mandate II:2,Decree:3,Decree II:2,Warrant:3,Writ:3,Statute,Injunction,Subpoena,Sickle:10,Gleaner:8,Thresher:4,Winnower:2",
            "Barricade:2,Homeward:2,Rake:4,Shiv:3,Wasp:3,Dodger:2,Grudge,Snare,Ark,Jubilee,Fang:8,Swift:6,Ox:4,Breaker:4"),
        Make("Watch two computer admirals", "Mandate:2,Decree:2,Warrant:2,Writ:2,Sickle:4,Gleaner:2", "Barricade,Rake:2,Shiv:2,Homeward,Wasp,Fang:4,Swift:2", you: "Watch"),
    };

    public const string FirstName = "First battle, 4 against 4";
    public const string FairName = "Fair fight, open ground";
    public const string HomeGroundName = "Attack their home ground";
    public const string HardName = "Hard: their ground, a weaker fleet";
    public const string Hopeless = "Hopeless: 10 against 7 on their ground";
    public const string Carriers = "Carriers and fighters, 4 against 4";
    public static BattleTestSetup Preset(string name) => Presets.First(p => p.Name == name);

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
        get { var s = Load("_last") ?? Presets[0].Copy(); if (s.Name == "_last") s.Name = ""; return s; }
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
