using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A battle as the page before it hands it over (70-the-battle-screen, D1): where, who against whom, whom the player leads, who came to fight, how good the enemy's admiral is, and what testers may change. It makes the scene, the numbers and
/// the enemy the battle asks for; the battle itself knows nothing of the page.
/// </summary>
public sealed record SpaceChosen
{
    /// <summary>The fight of the list, or empty: the player's own battle.</summary>
    public string Fight { get; init; } = "";
    /// <summary>A set-up of space-scenes.csv it is fought from exactly as it stands there; null: it is put together from its place and its fleets.</summary>
    public string Setup { get; init; }
    public string Place { get; init; } = "shallows";
    /// <summary>The player's fleet stands at the place's start 0, at the lower edge of the picture, whichever side he leads.</summary>
    public ImmutableArray<Rules.FleetShip> You { get; init; } = [];
    public ImmutableArray<Rules.FleetShip> Foe { get; init; } = [];
    /// <summary>Whom the player leads: 0 the Hand, 1 the Collective. Attacker: the same numbers, -1 nobody.</summary>
    public int Side { get; init; } public int Attacker { get; init; } = -1;
    public AdmiralGrade Grade { get; init; } = AdmiralGrade.Normal;
    /// <summary>The same number gives the same battle: places and dice. 0: every ship stands exactly in line.</summary>
    public ulong Number { get; init; } = 1;
    // for testers
    public bool FogOff { get; init; } public float Pace { get; init; } = 1; public int LeadsYou { get; init; } public int LeadsFoe { get; init; }

    /// <summary>What its file is called.</summary>
    public string Name => Fight != "" ? Fight : Place;

    public Rules.SpaceData Data(string data) => FogOff ? Rules.SpaceData.Load(data, Rules.SpaceParams.Load(Path.Combine(data, "design")) with { Fog = false }) : Rules.SpaceData.Load(data);
    /// <summary>Throws ArgumentException when there is no room for these ships here, or one side has none.</summary>
    public Rules.SpaceScene Scene(string design, Rules.SpaceData data, ulong number) => Setup != null ? Rules.SpaceScene.Load(design, Setup).Start(number, data) : Rules.SpaceScene.Of(Rules.SpaceGround.Load(design, Place), new(You), new(Foe), Attacker, number, data);
    /// <summary>The side that has nothing that could ever hurt the other, asked of the rules: the battle stands for two steps. Such a battle is over after 15 seconds. rule: m7-space-battle §15.3</summary>
    public static int? Helpless(Rules.SpaceScene scene, Rules.SpaceData data) { var b = Rules.SpaceBattle.Create(scene, data, 1); b.Step(); b.Step(); return b.Helpless; }
    public Rules.ISpaceCommander Enemy(Rules.SpaceScene scene, ulong number) => scene.Name == Rules.RaidEnemy.Scene ? Rules.RaidEnemy.Leads(scene) : DoorStandIns.Admiral(1 - Side, Grade, number);

    // ---------------------------------------------------------------- a fleet in one line: "Mandate(Sickle*2 Thresher)+Writ*2", as in space-fights.csv

    public static ImmutableArray<Rules.FleetShip> Fleet(string text)
    {
        var all = ImmutableArray.CreateBuilder<Rules.FleetShip>(); foreach (string part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int open = part.IndexOf('('), close = part.IndexOf(')'); string aboard = open < 0 || close < open ? "" : part[(open + 1)..close], rest = open < 0 ? part : part[..open] + (close < 0 ? "" : part[(close + 1)..]); var (name, many) = Times(rest);
            var squadrons = aboard.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(q => { var (n, k) = Times(q); return Enumerable.Repeat(n, k); }).ToImmutableArray(); for (int i = 0; i < many; i++) all.Add(new Rules.FleetShip(name) { Squadrons = squadrons });
        }
        return all.ToImmutable(); static (string, int) Times(string s) { int at = s.LastIndexOf('*'); return at > 0 && int.TryParse(s[(at + 1)..].Trim(), out int n) ? (s[..at].Trim(), Math.Clamp(n, 1, 24)) : (s.Trim(), 1); }
    }
    public static string Text(IEnumerable<Rules.FleetShip> fleet) => string.Join("+", fleet.Select(s => s.Class + (s.Squadrons.IsDefaultOrEmpty ? "" : $"({string.Join(" ", s.Squadrons.GroupBy(q => q).Select(g => g.Count() > 1 ? $"{g.Key}*{g.Count()}" : g.Key))})")));
}

/// <summary>What the player left on the page before the battle (user://space-page.cfg), kept as the game keeps its other settings (<see cref="UiSettings"/>). Screens only.</summary>
public sealed class SpaceChoices
{
    public static string Path = "user://space-page.cfg";
    /// <summary>The fight chosen last, the place it was moved to (empty: its own), and whether the player's own battle was in front.</summary>
    public string Fight = "", Elsewhere = ""; public bool Mine;
    /// <summary>The player's own battle; null: he has not made one yet.</summary>
    public SpaceChosen Own; public AdmiralGrade Grade = AdmiralGrade.Normal;
    /// <summary>For testers: the battle's number, null for a new one every time.</summary>
    public ulong? Number; public bool FogOff; public float Pace = 1; public int LeadsYou, LeadsFoe;

    public static SpaceChoices Load()
    {
        var s = new SpaceChoices(); var c = new ConfigFile(); if (c.Load(Path) != Error.Ok) return s; string Of(string part, string key) => (string)c.GetValue(part, key, "");
        s.Fight = Of("page", "fight"); s.Elsewhere = Of("page", "elsewhere"); s.Mine = (bool)c.GetValue("page", "mine", false); s.Grade = Enum.TryParse<AdmiralGrade>(Of("page", "grade"), out var g) ? g : AdmiralGrade.Normal;
        if (c.HasSection("own")) s.Own = new SpaceChosen { Place = Of("own", "place"), You = SpaceChosen.Fleet(Of("own", "you")), Foe = SpaceChosen.Fleet(Of("own", "foe")), Side = Math.Clamp((int)c.GetValue("own", "side", 0), 0, 1), Attacker = Math.Clamp((int)c.GetValue("own", "attacker", 0), -1, 1) };
        s.Number = ulong.TryParse(Of("test", "number"), out ulong n) ? n : null; s.FogOff = (bool)c.GetValue("test", "fog_off", false); s.Pace = Math.Clamp((float)c.GetValue("test", "pace", 1f), 0.25f, 8); s.LeadsYou = (int)c.GetValue("test", "leads_you", 0); s.LeadsFoe = (int)c.GetValue("test", "leads_foe", 0); return s;
    }

    public void Save()
    {
        var c = new ConfigFile(); c.SetValue("page", "fight", Fight); c.SetValue("page", "elsewhere", Elsewhere); c.SetValue("page", "mine", Mine); c.SetValue("page", "grade", Grade.ToString());
        if (Own != null) { c.SetValue("own", "place", Own.Place); c.SetValue("own", "you", SpaceChosen.Text(Own.You)); c.SetValue("own", "foe", SpaceChosen.Text(Own.Foe)); c.SetValue("own", "side", Own.Side); c.SetValue("own", "attacker", Own.Attacker); }
        c.SetValue("test", "number", Number?.ToString() ?? ""); c.SetValue("test", "fog_off", FogOff); c.SetValue("test", "pace", Pace); c.SetValue("test", "leads_you", LeadsYou); c.SetValue("test", "leads_foe", LeadsFoe); var err = c.Save(Path); if (err != Error.Ok) GD.PrintErr($"Could not save the page before the battle: {err}");
    }
}
