using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using Praedra.Core.Data;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>What the page before the battle says about a place or a class: data/design/space-page.csv. rule: 78-before-and-after-the-battle B</summary>
public sealed class SpacePage
{
    /// <summary>A place: one line for the player, and its colours on the chart: the ground's, the one against it, the clouds' and the stones'.</summary>
    public sealed record Place(string Id, string Words, Color Ground, Color Against, Color Gas, Color Solid)
    {
        /// <summary>Its chart over a system whose world gives the place its colours (<see cref="SpaceDye"/>): the chart shows what the battle will show.</summary>
        public Place Over(string system)
        {
            if (PlanetLook.Of(system) is not { } world || SpaceMap.Of(Id).Dye(world) is var dye && dye == Basis.Identity) return this;
            return this with { Ground = Ground.Dyed(dye), Against = Against.Dyed(dye), Gas = Gas.Dyed(dye), Solid = Solid.Dyed(dye) };
        }
    }
    readonly Dictionary<string, Place> _places = new(StringComparer.Ordinal); readonly Dictionary<string, string> _classes = new(StringComparer.Ordinal), _narrow = new(StringComparer.Ordinal);
    public static SpacePage Load(string design)
    {
        var page = new SpacePage(); var t = CsvTable.Load(System.IO.Path.Combine(design, "space-page.csv")); t.Require("kind", "id", "words", "ground", "against", "gas", "solid", "source");
        for (int r = 0; r < t.RowCount; r++)
        {
            string id = t.Get(r, "id").Trim(), words = t.Get(r, "words").Trim();
            if (t.Get(r, "kind").Trim() == "class") page._classes[id] = words; else if (t.Get(r, "kind").Trim() == "narrow") page._narrow[id] = words; else page._places[id] = new Place(id, words, Ink("ground"), Ink("against"), Ink("gas"), Ink("solid")); Color Ink(string of) => new(t.Get(r, of).Trim());
        }
        return page;
    }
    /// <summary>A place nobody has written down here yet has its own words and quiet colours.</summary>
    public Place Of(string id) => _places.GetValueOrDefault(id) ?? new Place(id, "", new("4d6a8a"), new("b8c2e0"), new("8fa6c8"), new("9aa6c4"));
    public string Class(string name) => _classes.GetValueOrDefault(name) ?? "";
    /// <summary>This class is too long to get about in this place. Measured with every class on every map (69-the-big-night/edict-cannot-get-about); the row goes when the streets are wide enough.</summary>
    public bool Narrow(string place, string name) => (_narrow.GetValueOrDefault(place) ?? "").Split('+').Contains(name);
}

/// <summary>
/// A battle as the player has put it together on the page before it: the place, both fleets, which side he leads, who attacks and how good the enemy is. It stays as it is, also when the game was closed. rule: 78-before-and-after-the-battle B
/// </summary>
public sealed record SpaceChoice
{
    /// <summary>The battle he put together himself; any other name is a fight of space-fights.csv as it stands there.</summary>
    public const string Own = "own";
    /// <summary>The number of the kept battle this is, as it was kept; 0: none. And its start, so that the ships stand where they stood; null: another one each time. rule: 69-the-big-night board, order 138</summary>
    public int Kept { get; init; } public ulong? Start { get; init; }
    public string Fight { get; init; } = Own; public string Place { get; init; } = SpaceMap.First;
    /// <summary>The system one fights at: its planet hangs behind the field. "": the place's own world.</summary>
    public string Over { get; init; } = "";
    /// <summary>The side the player leads: 0 the Hand, 1 the Collective.</summary>
    public int Side { get; init; }
    /// <summary>He leads nobody: two computer Admirals of this grade fight, and he watches. Side then only says who stands at the near end.</summary>
    public bool Watch { get; init; }
    public Role Comes { get; init; } = Role.Defend; public Rules.AdmiralGrade Grade { get; init; } = Rules.AdmiralGrade.Normal;
    /// <summary>The Hand's fleet and the Collective's.</summary>
    public ImmutableArray<Rules.SpaceFleet> Fleets { get; init; } = [Rules.SpaceFleet.Of(), Rules.SpaceFleet.Of()];
    /// <summary>Who leads the Hand's fleet and the Collective's, an empty name = nobody; null = whoever leads this fight usually. rule: 79-the-admiral-has-a-face 1</summary>
    public (string Hand, string Collective)? Admirals { get; init; } static readonly (string, string) Usually = ("Junia Arca", "Old Debt");
    public (string Hand, string Collective) Pair(Rules.SpaceLeaders all) => Admirals ?? (Fight == Own ? Usually : all.Pair(Fight));
    /// <summary>The same, when both are still who can be that: the file of an older or a newer game may name somebody else.</summary>
    public (string, string)? Known(Rules.SpaceLeaders all) => Admirals is var (h, c) && (h == "" || all[h]?.Side == 0) && (c == "" || all[c]?.Side == 1) ? (h, c) : null;
    /// <summary>The player defends the place, or he attacks, or both fleets arrive.</summary>
    public enum Role { Defend, Attack, Both }
    public Rules.SpaceFleet Mine => Fleets[Side]; public Rules.SpaceFleet Theirs => Fleets[1 - Side];
    public int Attacker => Comes switch { Role.Defend => 1 - Side, Role.Attack => Side, _ => -1 };
    /// <summary>The named fight this battle comes from, whatever he has changed since: its place, empty once he has chosen a place himself, and the side it was made for. Null: it comes from none.</summary>
    public (string Place, int Side)? Given { get; init; }
    /// <summary>He has said himself who attacks: that stays when he changes sides.</summary>
    public bool Said { get; init; }
    internal string GivenWords => Given is var (place, side) ? $"{place} {(side == 0 ? "hand" : "collective")}" : "";
    internal static (string, int)? GivenIn(string words) => words.Split(' ') is [var place, "hand" or "collective"] and [_, var side] ? (place, side == "hand" ? 0 : 1) : null;
    /// <summary>The same battle led from this side. Where a named fight says which side attacks, that side still does: "Defend" becomes "Attack". What the player has said himself stays as he has said it.</summary>
    public SpaceChoice From(int side) => side == Side ? this with { Watch = false } : this with { Side = side, Watch = false, Comes = Given == null || Said ? Comes : Comes switch { Role.Defend => Role.Attack, Role.Attack => Role.Defend, _ => Role.Both } };
    public bool Ready => Fleets.All(f => f.Ships.Length > 0);

    /// <summary>How the place is turned for the player at this battle's system: as the list says for who defends there, and from the other side when he attacks. A place's own world and a fight of the list stay as they were made; whoever takes the other side of such a fight sees its place from there, at whatever system: both fleets stand where they stood. rule: 78-the-campaign-fights §The rules 10 and 11</summary>
    public int Lies(ImmutableSortedDictionary<string, Rules.SystemPlace> of) => Given is var (place, side) && place == Place ? side == Side ? 0 : 180 : Fight == Own && Over != "" && of.TryGetValue(Over, out var at) && at.Place == Place ? (Comes == Role.Attack ? at.FromTheOtherSide() : at).Turned : 0;
    /// <summary>The place as this battle finds it.</summary>
    public Rules.SpaceGround Ground(string design) => Rules.SpaceGround.Load(design, Place).Turned(Lies(Rules.SystemPlaces.Load(design)), false);

    /// <summary>For a check: squadrons of the player's that belong to no ship, as if they had come up from the world below.</summary>
    public ImmutableArray<string> Based { get; init; } = [];
    /// <summary>The ships at their places; the player's fleet always stands at the near end.</summary>
    public Rules.SpaceScene Scene(string design, Rules.SpaceData data, ulong start) => Fleets1(design, data, start).WithBased(Side, Based, data, false);
    Rules.SpaceScene Fleets1(string design, Rules.SpaceData data, ulong start) => Fight != Own && Rules.SpaceFight.All(design).FirstOrDefault(f => f.Id == Fight) is { } fight ? fight.On(Grade).Scene(design, data, start, Admirals)
        : Rules.SpaceScene.Of(Ground(design), Led(design, data, Side), Led(design, data, 1 - Side), Attacker, start, data);
    /// <summary>A fleet with its Admiral aboard. rule: m7-space-battle §28.5</summary>
    Rules.SpaceFleet Led(string design, Rules.SpaceData data, int side) { if (!data.Params.FightAdmirals) return Fleets[side]; var all = Rules.SpaceLeaders.Load(System.IO.Path.GetDirectoryName(design)); var (hand, collective) = Pair(all); return all.Lead(Fleets[side], side == 0 ? hand : collective, data.Params); }
    /// <summary>The place as this battle finds it: the wide field with an Edict, and the starts as far apart as both fleets ask for. rule: m7-space-battle §20.2, §20.3</summary>
    public Rules.SpaceGround On(Rules.SpaceGround place, Rules.SpaceData data) => place.Between(Mine, Theirs, Attacker, data);
    /// <summary>Who has nothing that could hurt an enemy as they stand there, whatever it is worth: alone it has lost within seconds, without a shot. rule: m7-space-battle §15.3</summary>
    public (bool Mine, bool Theirs) Helpless(string design, Rules.SpaceData data) { if (Fight != Own || !Ready) return default; var b = Rules.SpaceBattle.Create(Scene(design, data, 0), data, 1); return (b.IsHelpless(Side), b.IsHelpless(1 - Side)); }
    public Rules.ISpaceCommander Enemy(Rules.SpaceScene scene, ulong seed) => Rules.SpaceFight.Enemy(scene, 1 - Side, Grade, seed);
    /// <summary>What the battle's record is called.</summary>
    public string Name => Fight == Own ? Place : Fight;

    // ---------------------------------------------------------------- the squadrons a carrier takes

    /// <summary>The kinds of squadrons of a side, the hunters first.</summary>
    public static readonly string[][] Craft = [["Sickle", "Winnower", "Gleaner", "Thresher"], ["Fang", "Swift", "Breaker", "Ox"]];
    static readonly (string Hunter, string Bomber)[] Usual = [("Sickle", "Thresher"), ("Fang", "Ox")];
    /// <summary>A ship as it comes when nobody has said more: every hangar full, half of it hunters and half bombers, and the drone carrier with its drones.</summary>
    public static Rules.FleetShip Ship(string name, Rules.SpaceData data)
    {
        var c = data[name]; var (hunter, bomber) = Usual[c.Side]; return new Rules.FleetShip(name) { Squadrons = Enumerable.Range(0, c.Hangar).Select(i => name == "Tender" ? "Gleaner" : i < (c.Hangar + 1) / 2 ? hunter : bomber).ToImmutableArray() };
    }
    public static Rules.SpaceFleet Full(Rules.SpaceFleet fleet, Rules.SpaceData data) => new(fleet.Ships.Select(s => s.Squadrons.IsEmpty ? Ship(s.Class, data) : s).ToImmutableArray());

    /// <summary>A fair enemy for the player's fleet; another one for another number. It is never one ship against many when there is a choice.</summary>
    public static Rules.SpaceFleet Fair(Rules.SpaceFleet mine, int side, ulong number, Rules.SpaceData data, int least = 1)
    {
        Rules.SpaceFleet best = null; for (ulong k = 0; k < 12; k++) { var f = Rules.SpaceFleet.Against(mine, side, number * 16 + k, data); if (best == null || f.Ships.Length > best.Ships.Length) best = f; if (f.Ships.Length >= least) return Full(f, data); } return Full(best, data);
    }

    /// <summary>Three to eight ships as somebody might send them: one to three big ones, no more than one of the biggest, and small ones round them.</summary>
    public static Rules.SpaceFleet Drawn(int side, Random dice, Rules.SpaceData data)
    {
        var fights = data.Classes.Where(c => c.Side == side && c.Size != Praedra.Core.Battle.SizeClass.Fighter && c.Worth > 0 && !c.Batteries.IsEmpty && !(c.Small && (c.Troops > 0 || c.Hangar > 0))).ToArray(); var small = fights.Where(c => c.Small).ToArray(); var big = fights.Where(c => !c.Small).ToArray();
        int all = dice.Next(3, 9), heavy = Math.Min(all - 1, dice.Next(1, 4) + (all > 5 ? 1 : 0)); var had = new List<Rules.SpaceClass>();
        while (had.Count < heavy) { var c = big[dice.Next(big.Length)]; if (had.Contains(c) || c.Size == Praedra.Core.Battle.SizeClass.Huge && (all < 6 || had.Exists(h => h.Size == c.Size))) continue; had.Add(c); }
        while (had.Count < all) had.Add(small[dice.Next(small.Length)]);
        return new Rules.SpaceFleet(had.OrderBy(c => c.Small).ThenByDescending(c => c.Worth).ThenBy(c => c.Name, StringComparer.Ordinal).Select(c => Ship(c.Name, data)).ToImmutableArray());
    }

    // ---------------------------------------------------------------- how it is kept

    const string File = "user://space-page.cfg"; public const int Remembered = 6;
    /// <summary>What was on the page the last time, his own battle beside it, and the places of the last battles, the newest first. A file that says something impossible counts as none.</summary>
    public static (SpaceChoice Shown, SpaceChoice Mine, string[] Places) Read(Rules.SpaceData data, ISet<string> places, ISet<string> fights)
    {
        var c = new ConfigFile(); var first = First(data); if (c.Load(File) != Error.Ok) return (null, first, []);
        SpaceChoice One(string part)
        {
            try
            {
                string S(string key, string none) => c.GetValue(part, key, none).AsString(); Rules.SpaceFleet Fleet(int side)
                {
                    string line = S(side == 0 ? "hand" : "collective", ""); if (line == "") return new Rules.SpaceFleet([]); var f = Rules.SpaceFleet.Parse(line);
                    if (f.Ships.Length > Rules.SpaceFleet.MostShips || f.Ships.Any(s => !data.Names.Contains(s.Class) || data[s.Class].Side != side || s.Squadrons.Length > data[s.Class].Hangar || s.Squadrons.Any(q => !Craft[side].Contains(q)))) throw new DataLoadException("not a fleet"); return f;
                }
                var read = new SpaceChoice { Kept = S("kept", "0").ToInt(), Fight = S("fight", Own), Place = S("place", SpaceMap.First), Over = S("over", "") is { } over && PlanetLook.Of(over) != null ? over : "", Side = S("side", "hand") == "hand" ? 0 : 1, Comes = Enum.Parse<Role>(S("comes", nameof(Role.Defend))), Given = GivenIn(S("given", "")), Said = S("said", "no") == "yes", Grade = Enum.Parse<Rules.AdmiralGrade>(S("enemy", nameof(Rules.AdmiralGrade.Normal))), Fleets = [Fleet(0), Fleet(1)], Admirals = c.HasSectionKey(part, "hand-admiral") ? (S("hand-admiral", ""), S("collective-admiral", "")) : null };
                if (read.Fight != Own && !fights.Contains(read.Fight)) return first; return places.Contains(read.Place) ? read : read with { Place = SpaceMap.First, Over = "" }; // the place is gone since: his two fleets stay
            }
            catch (Exception e) when (e is DataLoadException or ArgumentException or FormatException or OverflowException) { return first; }
        }
        return (One("shown"), One("own"), c.GetValue("places", "last", "").AsString().Split(',', StringSplitOptions.RemoveEmptyEntries));
    }
    public static void Write(SpaceChoice shown, SpaceChoice own, IEnumerable<string> places)
    {
        var c = new ConfigFile(); foreach (var (part, q) in new[] { ("shown", shown), ("own", own) }) { c.SetValue(part, "fight", q.Fight); if (q.Kept > 0) c.SetValue(part, "kept", q.Kept.ToString()); c.SetValue(part, "place", q.Place); c.SetValue(part, "over", q.Over); c.SetValue(part, "side", q.Side == 0 ? "hand" : "collective"); c.SetValue(part, "comes", q.Comes.ToString()); c.SetValue(part, "given", q.GivenWords); c.SetValue(part, "said", q.Said ? "yes" : "no"); c.SetValue(part, "enemy", q.Grade.ToString()); c.SetValue(part, "hand", q.Fleets[0].Line); c.SetValue(part, "collective", q.Fleets[1].Line); if (q.Admirals is var (h, k)) { c.SetValue(part, "hand-admiral", h); c.SetValue(part, "collective-admiral", k); } }
        c.SetValue("places", "last", string.Join(",", places.Take(Remembered))); if (c.Save(File) is var err and not Error.Ok) GD.PushWarning($"The battle page could not be kept: {err}");
    }
    /// <summary>What a player finds who has never been here: the first place, a Mandate with an escort against a fair fleet.</summary>
    public static SpaceChoice First(Rules.SpaceData data) { var mine = Full(Rules.SpaceFleet.Of("Mandate", "Injunction", "Writ", "Writ"), data); return new SpaceChoice { Fleets = [mine, Fair(mine, 1, 1, data, 4)] }; }
}
