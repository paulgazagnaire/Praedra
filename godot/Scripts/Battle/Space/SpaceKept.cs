using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// One battle the player has kept: its name, and in plain words what it is made of, as the file has them. They are read anew each time it is opened, so that a list of an older game still opens when ships or places have changed. rule: 69-the-big-night board, order 138
/// </summary>
public sealed class SpaceKept
{
    public required int Id { get; init; } public required string Name { get; set; }
    /// <summary>What the file says of it: "place", "hand", "collective", "start" and so on; also what this game does not know, so that a newer one finds it again.</summary>
    public required SortedDictionary<string, string> Says { get; init; }
    /// <summary>When it was taken away, in milliseconds of this sitting; 0: it is there.</summary>
    public ulong Gone { get; set; }
    /// <summary>The number of its start: the ships stand where they stood.</summary>
    public ulong Start => ulong.TryParse(Of("start"), NumberStyles.None, CultureInfo.InvariantCulture, out ulong n) ? n : 1;
    string Of(string what) => Says.GetValueOrDefault(what, "");

    /// <summary>The battle as this game can fight it, and in one line what is missing: "Without the Lantern: this game has no such ship." Empty: nothing is.</summary>
    public (SpaceChoice Battle, string Lacks) Open(Rules.SpaceData data, ICollection<string> places, Rules.SpaceLeaders leaders)
    {
        var none = new List<string>(); string place = Of("place"), over = Of("over"); bool known = places.Contains(place); int side = Of("side") == "collective" ? 1 : 0; var fleets = ImmutableArray.Create(Fleet(0), Fleet(1));
        string Leads(int of, string key, string usual) { string who = Of(key); return who == "" || leaders[who]?.Side == of ? who : usual; } var (hand, collective) = new SpaceChoice().Pair(leaders);
        var battle = new SpaceChoice { Kept = Id, Start = Start, Place = known ? place : SpaceMap.First, Over = known && over != "" && PlanetLook.Of(over) != null ? over : "", Side = side, Watch = Of("watch") == "yes", Comes = Enum.TryParse(Of("comes"), out SpaceChoice.Role role) && Enum.IsDefined(role) ? role : SpaceChoice.Role.Defend, Given = SpaceChoice.GivenIn(Of("given")), Said = Of("said") == "yes", Grade = Enum.TryParse(Of("enemy"), out Rules.AdmiralGrade grade) && Enum.IsDefined(grade) ? grade : Rules.AdmiralGrade.Normal, Fleets = fleets, Admirals = (Leads(0, "hand-admiral", hand), Leads(1, "collective-admiral", collective)) };
        string ships = none.Count == 0 ? "" : $"Without {string.Join(" and ", none.Distinct())}: this game has no such ship."; return (battle, known ? ships : ships == "" ? $"Its place is gone. Now at {SpaceMap.Of(SpaceMap.First).Title}." : "Its place and some ships are gone.");
        Rules.SpaceFleet Fleet(int of)
        {
            var all = new List<Rules.FleetShip>(); foreach (string part in Of(of == 0 ? "hand" : "collective").Split('+', StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    foreach (var s in Rules.SpaceFleet.Parse(part).Ships)
                    {
                        if (!data.Names.Contains(s.Class) || data[s.Class] is var c && (c.Side != of || c.Size == Praedra.Core.Battle.SizeClass.Fighter)) { none.Add($"the {s.Class}"); continue; }
                        if (all.Count < Rules.SpaceFleet.MostShips) all.Add(s with { Squadrons = s.Squadrons.Where(SpaceChoice.Craft[of].Contains).Take(c.Hangar).ToImmutableArray() }); // a squadron nobody knows any more leaves its place in the hangar empty
                    }
                }
                catch (Exception e) when (e is Praedra.Core.Data.DataLoadException or FormatException or OverflowException) { none.Add($"\"{part.Trim()}\""); }
            }
            return new Rules.SpaceFleet(all.ToImmutableArray());
        }
    }

    /// <summary>The words for a battle that is kept now.</summary>
    public static SortedDictionary<string, string> Words(SpaceChoice of, ulong start, Rules.SpaceLeaders leaders)
    {
        var (hand, collective) = of.Pair(leaders); return new(StringComparer.Ordinal) { ["place"] = of.Place, ["over"] = of.Over, ["side"] = of.Side == 0 ? "hand" : "collective", ["watch"] = of.Watch ? "yes" : "no", ["comes"] = of.Comes.ToString(), ["given"] = of.GivenWords, ["said"] = of.Said ? "yes" : "no", ["enemy"] = of.Grade.ToString(), ["hand"] = of.Fleets[0].Line, ["collective"] = of.Fleets[1].Line, ["hand-admiral"] = hand, ["collective-admiral"] = collective, ["start"] = start.ToString(CultureInfo.InvariantCulture) };
    }
    /// <summary>The name the game gives it: the biggest ship of each side, his own first, and the place. "Edict against Barricade, The Rings".</summary>
    public static string Called(SpaceChoice of, Rules.SpaceData data)
    {
        string Big(Rules.SpaceFleet f) => f.Ships.IsEmpty ? "Nobody" : f.Ships.Select(s => data[s.Class]).MaxBy(c => (c.Size, c.LengthMm, c.Worth)).Name; return $"{Big(of.Mine)} against {Big(of.Theirs)}, {SpaceMap.Of(of.Place).Title}";
    }
}

/// <summary>All battles the player has kept, the newest first, in a file of their own beside the saved games. rule: 69-the-big-night board, order 138</summary>
public sealed class SpaceKeptList
{
    const string File = "user://kept-battles.cfg"; public const int Longest = 44; readonly List<SpaceKept> _all = new();
    public IReadOnlyList<SpaceKept> All => _all; public SpaceKept Of(int id) => _all.Find(k => k.Id == id); int Free => _all.Count == 0 ? 1 : _all.Max(k => k.Id) + 1;

    public static SpaceKeptList Read()
    {
        var list = new SpaceKeptList(); if (!FileAccess.FileExists(File)) return list; var c = new ConfigFile();
        if (c.Load(File) is var err and not Error.Ok) { DirAccess.RenameAbsolute(File, $"{File}.broken"); GD.PushWarning($"The list of kept battles cannot be read ({err}); it lies beside the new one as {File}.broken"); return list; } // never written over
        foreach (string part in c.GetSections())
        {
            var says = new SortedDictionary<string, string>(StringComparer.Ordinal); foreach (string key in c.GetSectionKeys(part)) if (key is not ("name" or "id")) says[key] = c.GetValue(part, key).AsString();
            list._all.Add(new SpaceKept { Id = int.TryParse(c.GetValue(part, "id", "").AsString(), NumberStyles.None, CultureInfo.InvariantCulture, out int id) && id is > 0 and < int.MaxValue && list.Of(id) == null ? id : list.Free, Name = Clean(c.GetValue(part, "name", "").AsString()), Says = says });
        }
        return list;
    }
    /// <summary>First beside the old file and then in its place: a game that ends in the middle of it loses nothing.</summary>
    void Write()
    {
        var c = new ConfigFile(); int n = 0; foreach (var k in _all.Where(k => k.Gone == 0)) { string part = $"battle {++n}"; c.SetValue(part, "name", k.Name); c.SetValue(part, "id", k.Id.ToString(CultureInfo.InvariantCulture)); foreach (var (key, value) in k.Says) c.SetValue(part, key, value); }
        var err = c.Save(File + ".new"); if (err == Error.Ok) err = DirAccess.RenameAbsolute(File + ".new", File); if (err != Error.Ok) GD.PushWarning($"The kept battles could not be written: {err}");
    }

    /// <summary>The same battle in this list: fleets, place, leaders and all; and the same start, if one is asked for.</summary>
    public SpaceKept Same(SpaceChoice of, ulong? start, Rules.SpaceLeaders leaders)
    {
        var words = SpaceKept.Words(of, start ?? 0, leaders); if (start == null) words.Remove("start"); return _all.Find(k => k.Gone == 0 && words.All(w => k.Says.GetValueOrDefault(w.Key, "") == w.Value));
    }
    /// <summary>Keeps it, at the top of the list; one that is there already is not kept twice.</summary>
    public SpaceKept Keep(SpaceChoice of, ulong? start, Rules.SpaceData data, Rules.SpaceLeaders leaders)
    {
        if (Same(of, start, leaders) is { } had) return had; string name = SpaceKept.Called(of, data), free = name; for (int n = 2; _all.Exists(k => k.Gone == 0 && k.Name == free); n++) free = $"{name} {n}";
        var kept = new SpaceKept { Id = Free, Name = free, Says = SpaceKept.Words(of, start ?? GD.Randi() % 999_999 + 1, leaders) }; _all.Insert(0, kept); Write(); return kept;
    }
    public void Call(SpaceKept k, string name) { if (Clean(name) is { Length: > 0 } good && good != k.Name) { k.Name = good; Write(); } }
    /// <summary>It is out of the file at once; in the list it stays until <see cref="Forget"/>, so that it can come back to where it was.</summary>
    public void Take(SpaceKept k) { k.Gone = Math.Max(1, Time.GetTicksMsec()); Write(); }
    public void Back(SpaceKept k) { k.Gone = 0; Write(); }
    public void Forget(SpaceKept k) => _all.Remove(k);
    /// <summary>Only letters the font has, and no more than fit.</summary>
    public static string Clean(string typed) { string s = new((typed ?? "").Where(q => q >= ' ' && Ui.WinFace.HasChar(q)).Take(Longest).ToArray()); return s.Trim(); }
}
