using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// only=kept: the battles the player keeps, with nothing but real clicks and keys, from the main menu and back. only=kept-five: five of them for a picture. rule: 69-the-big-night board, order 138
public partial class SpaceDoorCheck
{
    /// <summary>What somebody types: letters go to the line that is being written.</summary>
    static void Type(string text) { foreach (char c in text) foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = c == ' ' ? Godot.Key.Space : OS.FindKeycodeFromString(c.ToString().ToUpperInvariant()), Unicode = down ? c : 0, Pressed = down }); }
    void Wheel(Vector2 where, bool down) { var at = Main.GetViewport().GetScreenTransform() * where; foreach (bool on in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = down ? MouseButton.WheelDown : MouseButton.WheelUp, Pressed = on, Position = at, GlobalPosition = at }); }
    IEnumerable<bool> Rest(double seconds) { _until = seconds; yield return true; }

    /// <summary>Whoever comes on Hard only stands on the page as soon as Hard is chosen, among the first eight or among those on their way, and is gone again with Normal; it stays a fight of the list. And a battle that is begun has exactly the ships that the page shows, for every fight and enemy. m7-space-battle §31.1</summary>
    IEnumerable<bool> OnHardAlso()
    {
        string first = Page.Now.Fight; int grade = (int)Page.Now.Grade, more = 0; var all = Praedra.Core.SpaceBattle.SpaceFight.All(SpaceRecords.Design).Where(f => !f.Fleets.IsEmpty).ToArray();
        string[] Shown(int side) => Page.Now.Fleets[side].Ships.Concat(Page.Later(side)).Select(s => s.Class).Order(StringComparer.Ordinal).ToArray();
        foreach (var f in all)
        {
            foreach (bool b in On("fight " + f.Id)) yield return b; int foe = 1 - f.Side; int[] had = new int[3];
            foreach (int g in new[] { 0, 2, 1 })
            {
                foreach (bool b in On($"enemy {g}")) yield return b; had[g] = Shown(foe).Length; var scene = Page.Now.Scene(SpaceRecords.Design, Page.Data, 1); if (Page.Now.Fight != f.Id) Check($"{f.Id} against enemy {g} is still the fight of the list", false);
                foreach (int side in new[] { 0, 1 }) { var comes = scene.Ships.Where(s => Page.Data[s.Class].Side == side).Select(s => s.Class).Order(StringComparer.Ordinal).ToArray(); if (!comes.SequenceEqual(Shown(side))) Check($"{f.Id} against enemy {g}, side {side}: the page shows {string.Join(" ", Shown(side))}, there come {string.Join(" ", comes)}", false); }
                if (g == 2 && !f.HardAlso.IsEmpty) { more++; if (!Page.Later(foe).IsEmpty) foreach (bool b in Hover($"later {foe}")) yield return b; foreach (bool b in Shot($"{f.Id} on Hard, with a {f.HardAlso[0].Class} more")) yield return b;
                    string there = Page.Now.Theirs.Line; foreach (bool b in On($"lead {foe}")) yield return b; Check($"from the other side it is not his: {Page.Now.Mine.Line}", Page.Now.Side == foe && Page.Now.Mine.Line == f.Fleets[foe].Line); Check("and the page says that it is a plain battle", Page.Plain); int late = f.On(Praedra.Core.SpaceBattle.AdmiralGrade.Hard).Later[foe].Length; foreach (bool b in On($"lead {f.Side}")) yield return b; Check($"one click back and it is there again: {Page.Now.Fight}, {Page.Now.Theirs.Line} and {Page.Later(foe).Length} to come", Page.Now.Fight == f.Id && Page.Now.Theirs.Line == there && Page.Later(foe).Length == late); foreach (bool b in On("fight " + f.Id)) yield return b; }
                if (g == 1 && f.Later.Any(l => !l.IsEmpty)) { foreach (bool b in On($"comes {((int)Page.Now.Comes + 1) % 3}")) yield return b; Check($"{f.Id} changed: nobody comes later, and the page says so", Page.Alone && Page.Later(0).IsEmpty && Page.Later(1).IsEmpty); foreach (bool b in On("fight " + f.Id)) yield return b; Check("the fight of the list again: they do", !Page.Alone && !(Page.Later(0).IsEmpty && Page.Later(1).IsEmpty)); }
            }
            if (had[1] != had[0] + (f.AlsoFrom == Praedra.Core.SpaceBattle.AdmiralGrade.Normal ? f.HardAlso.Length : 0) || had[2] != had[0] + f.HardAlso.Length) Check($"{f.Id}: {had[0]}, {had[1]} and {had[2]} of theirs on Easy, Normal and Hard", false);
        }
        Check($"{more} fights bring one ship more on Hard, the page shows it, and every battle has the ships of its page", more > 0); foreach (bool b in All(On($"enemy {grade}"), On("fight " + first))) yield return b;
    }

    /// <summary>Every fight of the list says in one word how hard it is, and beside "Another fair enemy" stands the same; for every enemy from its own count, and only Five Wasps has one enemy for all; a changed fight compares the ships again, and where nobody is led there is no word. 69-the-big-night board, orders 159 and 177</summary>
    IEnumerable<bool> HowHard()
    {
        string[] scale = ["very easy", "easy", "even", "hard", "very hard"]; string first = Page.Now.Fight; int grade = (int)Page.Now.Grade, side; var normal = new Dictionary<string, int>(); var counted = Praedra.Core.SpaceBattle.SpaceFight.All(SpaceRecords.Design).ToDictionary(f => f.Id); foreach (int g in new[] { 1, 0, 2 })
        {
            foreach (bool b in On("fight no-cover")) yield return b; foreach (bool b in On($"enemy {g}")) yield return b; foreach (string f in Page.Names.Where(n => n.StartsWith("fight ")).ToArray())
            {
                string id = f[6..]; foreach (bool b in On(f)) yield return b; int is1 = Array.IndexOf(scale, Page.HardOf(id)); if (g == 1) normal[id] = is1; int due = id == "five-wasps" ? normal[id] : (int)counted[id].Against((Praedra.Core.SpaceBattle.AdmiralGrade)g); if (is1 < 0 || is1 != due) Check($"{f} against enemy {g}: '{Page.HardOf(id)}'", false); if (Page.Bites(Page.Now) == null && Page.OddsSay.ToLowerInvariant() is var says && says != $"a {Page.HardOf(id)} fight." && says != $"an {Page.HardOf(id)} fight.") Check($"the page of {f} says the same: '{Page.OddsSay}'", false);
            }
            Check($"{normal.Count} fights have their word against enemy {g}", normal.Count >= 14); foreach (bool b in Shot($"how hard they are against enemy {g}")) yield return b;
        }
        foreach (bool b in All(On("fight no-cover"), On("enemy 1"))) yield return b; side = Page.Now.Side; string known = Page.OddsSay; foreach (bool b in On("lead 2")) yield return b; Check("nobody is led: no word", Page.HardOf("no-cover") == null && Page.Now.Fight == "no-cover"); foreach (bool b in On($"lead {side}")) yield return b; Check("and it is back", Page.OddsSay == known && Page.HardOf("no-cover") != null);
        foreach (bool b in On("comes 2")) yield return b; Check($"a changed fight is his own and compares the ships: {Page.OddsSay}", Page.Now.Fight == SpaceChoice.Own && Page.OddsSay == SpaceBefore.Odds(Page.Strength(Page.Now.Side), Page.Strength(1 - Page.Now.Side)).Words); foreach (bool b in All(On($"enemy {grade}"), On("fight " + first))) yield return b;
    }

    /// <summary>One click keeps the battle that is on the page, one click shows it again, and three clicks lead from the main menu into it, to the same start; another name with real keys, away and back, the wheel, and the card at its end.</summary>
    IEnumerable<bool> Keeping()
    {
        foreach (string f in Page.Keeps.All.Select(k => $"away {k.Id}").ToArray()) foreach (bool b in On(f)) yield return b; foreach (bool b in Hover("start")) yield return b; foreach (bool b in Rest(6)) yield return b; Check("the list is empty", Page.Keeps.All.Count == 0 && Page.Where("keep") == null || Page.Now.Fight == SpaceChoice.Own);
        foreach (bool b in On("fight " + Page.Now.Fight)) yield return b; foreach (bool b in On(Page.Names.First(n => n.StartsWith("fight ")))) yield return b; Check("a fight of the list has no such button", Page.Where("keep") == null);
        foreach (bool b in All(On("own"), On("place rings"), On("keep"))) yield return b; var first = Page.Keeps.All.FirstOrDefault(); Check($"one click keeps it: {first?.Name}", Page.Keeps.All.Count == 1 && Page.Now.Kept == first.Id && first.Name == SpaceKept.Called(Page.Now, Page.Data) && first.Name.Contains(" against ") && first.Name.EndsWith(", The Rings")); if (first == null) yield break;
        string mine = Page.Now.Mine.Line, theirs = Page.Now.Theirs.Line; ulong start = first.Start; Check($"it has a start of its own: {start}", start > 0 && Page.Now.Start == start); foreach (bool b in Shot("the first one is kept")) yield return b;
        // whatever is changed is his own battle again, and the kept one stays as it was
        foreach (bool b in On("enemy 2")) yield return b; Check("another enemy: no longer the kept one", Page.Now.Kept == 0 && Page.Now.Start == null && Page.Now.Grade == Praedra.Core.SpaceBattle.AdmiralGrade.Hard && Page.Where("keep") != null); foreach (bool b in On($"kept {first.Id}")) yield return b; Check("one click shows it again as it was", Page.Now.Kept == first.Id && Page.Now.Mine.Line == mine && Page.Now.Theirs.Line == theirs && Page.Now.Place == "rings" && Page.Now.Grade != Praedra.Core.SpaceBattle.AdmiralGrade.Hard);
        // another name
        foreach (bool b in Rest(0.6)) yield return b; foreach (bool b in On($"name {first.Id}")) yield return b; foreach (bool b in Rest(0.8)) yield return b; Check("a click on its name lets him write", Page.Pen != null); Type("the wall"); foreach (bool b in Rest(0.3)) yield return b; foreach (bool b in Shot("a name is written")) yield return b; Key(Godot.Key.Enter); foreach (bool b in Rest(0.4)) yield return b; Check($"Enter keeps the name: {first.Name}", first.Name == "the wall" && Page != null && Page.Pen == null && Battle == null);
        foreach (bool b in On($"name {first.Id}")) yield return b; foreach (bool b in Rest(0.8)) yield return b; Type("no"); foreach (bool b in Rest(0.3)) yield return b; Key(Godot.Key.Escape); foreach (bool b in Rest(0.4)) yield return b; Check($"Escape keeps the old one, and the page stays: {first.Name}", first.Name == "the wall" && Page?.Pen == null && Page != null); if (Page == null) yield break;
        // away, back, and away for good
        foreach (bool b in On($"away {first.Id}")) yield return b; Check("the cross takes it away, and it can come back", Page.Where($"kept {first.Id}") == null && Page.Where($"back {first.Id}") != null && Page.Now.Kept == 0); foreach (bool b in Shot("taken away")) yield return b; foreach (bool b in On($"back {first.Id}")) yield return b; Check("Bring it back does", Page.Now.Kept == first.Id && Page.Where($"kept {first.Id}") != null);
        foreach (bool b in All(On("surprise"), On("keep"))) yield return b; int other = Page.Now.Kept; foreach (bool b in On($"away {other}")) yield return b; var rests = Page.Where($"kept {first.Id}"); foreach (bool b in Rest(6.5)) yield return b; Check($"nothing moves under the pointer: {rests}, {Page.Where($"kept {first.Id}")}", Page.Where($"back {other}") != null && Page.Where($"kept {first.Id}") == rests);
        foreach (bool b in Hover("start")) yield return b; Check("with the pointer elsewhere it goes", Page.Where($"back {other}") == null && Page.Keeps.All.Count == 1); foreach (bool b in On($"kept {first.Id}")) yield return b; var line = Page.Where($"name {first.Id}"); Check($"the whole line can be clicked, not only its letters: {line}", line?.Size.X > 300);
        // more than there is room for
        for (int i = 0; i < 14; i++) foreach (bool b in All(On("surprise"), On("keep"))) yield return b; Check($"as many as he likes: {Page.Keeps.All.Count}", Page.Keeps.All.Count == 15 && Page.Keeps.All.Select(k => k.Name).Distinct().Count() == 15); var top = Page.Keeps.All[0]; Check("the newest stands first", Page.Where($"kept {top.Id}") != null && Page.Where($"kept {first.Id}") == null); foreach (bool b in Shot("fifteen")) yield return b;
        var over = Page.Where($"kept {top.Id}").Value.GetCenter(); for (int i = 0; i < 20; i++) Wheel(over, true); foreach (bool b in Rest(0.4)) yield return b; Check("the wheel leads to the last one", Page.Where($"kept {first.Id}") != null && Page.Where($"kept {top.Id}") == null); foreach (bool b in Shot("the last of them")) yield return b;
        // from the main menu into it: three clicks, and after a new start of the game's page it is all there
        foreach (bool b in On($"kept {first.Id}")) yield return b; foreach (bool b in On("back")) yield return b; Check("the main menu", Page == null); foreach (bool b in Click("Battle test mode")) yield return b; Check("all of them are still there, and the last one that was shown is shown", Page.Keeps.All.Count == 15 && Page.Now.Kept == first.Id && Page.Keeps.Of(first.Id).Name == "the wall"); int id = Page.Keeps.All[0].Id; ulong due = Page.Keeps.All[0].Start; foreach (bool b in On($"kept {id}")) yield return b; string setup = Page.Now.Mine.Line; foreach (bool b in On("start")) yield return b;
        foreach (bool b in There()) yield return b; if (Battle == null) yield break; Check($"the third click fights it, from its own start: {Battle.Start}", Battle.Start == due && Battle.Choice.Mine.Line == setup); foreach (bool b in Rush()) yield return b; Check("its card says that it is kept", Battle.Card.Says.Contains("Under \"Your own battle\"") && Battle.Card.At("keep") == null); foreach (bool b in Rest(3)) yield return b; foreach (bool b in Shot("the card of a kept battle")) yield return b;
        foreach (bool b in Card("another")) yield return b; foreach (bool b in ToTheEnd()) yield return b; if (Battle?.Ended != true) yield break; foreach (bool b in Rest(3)) yield return b; foreach (bool b in Shot("the card of another start")) yield return b; foreach (bool b in Card("keep")) yield return b; foreach (bool b in Rest(0.4)) yield return b; Check("another start of it can be kept too", Battle.Card.Says.Contains("Under \"Your own battle\"") && Battle.Card.At("keep") == null); foreach (bool b in Shot("kept from the card")) yield return b;
        foreach (bool b in Card("new")) yield return b; Check("and stands on the page", Page?.Keeps.All.Count == 16 && Page.Keeps.All[0].Start == due + 1);
    }

    /// <summary>A list from another game: ships, a place and squadrons nobody knows any more, words that mean nothing. It opens, and each line says what is missing.</summary>
    IEnumerable<bool> OldList()
    {
        var rules = Page.Data; foreach (bool b in On("back")) yield return b; string file = ProjectSettings.GlobalizePath("user://kept-battles.cfg"); System.IO.File.WriteAllText(file, """
            [battle 1]
            name="From an older game"
            id="7"
            place="rings"
            side="hand"
            comes="Attack"
            enemy="Hard"
            hand="Mandate(Sickle*2 Lantern)+Lantern*2+Writ"
            collective="Rake+Wasp*2"
            start="77"
            music="loud"

            [battle 2]
            name="Its place is gone"
            place="the-attic"
            comes="Dance"
            enemy="Cruel"
            hand="Writ"
            collective="Wasp+?!"
            """.Replace("            ", ""));
        string last = ProjectSettings.GlobalizePath("user://space-page.cfg"); System.IO.File.WriteAllText(last, System.Text.RegularExpressions.Regex.Replace(System.IO.File.ReadAllText(last), "(?m)^place=.*$", "place=\"the-attic\"")); var was = SpaceChoice.Read(rules, new HashSet<string> { "the-attic" }, new HashSet<string>()).Shown;
        foreach (bool b in Click("Battle test mode")) yield return b; var all = Page.Keeps.All; Check($"what stood on the page has a new place and its own two fleets: {Page.Now.Place}, {Page.Now.Mine.Line} against {Page.Now.Theirs.Line}", Page.Now.Place == SpaceMap.First && Page.Now.Mine.Line == was.Mine.Line && Page.Now.Theirs.Line == was.Theirs.Line); Check($"it opens: {string.Join(", ", all.Select(k => $"{k.Name}, {Page.Says(k)}"))}", all.Count == 2 && Page.Says(all[0]).StartsWith("Without the Lantern") && Page.Says(all[1]).Contains("gone"));
        foreach (bool b in On("kept 7")) yield return b; Check($"what is known of it is there: {Page.Now.Mine.Line} against {Page.Now.Theirs.Line}", Page.Now.Mine.Line == "Mandate(Sickle*2)+Writ" && Page.Now.Theirs.Line == "Rake+Wasp*2" && Page.Now.Start == 77 && Page.Now.Grade == Praedra.Core.SpaceBattle.AdmiralGrade.Hard); foreach (bool b in Shot("a list from an older game")) yield return b;
        foreach (bool b in All(Rest(0.6), On("name 7"), Rest(0.8))) yield return b; Type("still here"); Key(Godot.Key.Enter); foreach (bool b in Rest(0.5)) yield return b; string text = System.IO.File.ReadAllText(file); Check("what this game does not know stays in the file", text.Contains("still here") && text.Contains("Lantern*2") && text.Contains("music") && text.Contains("the-attic"));
    }

    /// <summary>Five that a player might keep, each put together with clicks, for the picture.</summary>
    IEnumerable<bool> Five()
    {
        foreach (var (place, hand, collective) in new[] { ("veil", "Subpoena Writ Writ", "Rake Wasp Wasp"), ("storm", "Mandate Injunction Writ", "Homeward Grudge Wasp"), ("graveyard", "Decree Warrant Warrant", "Hauler Wasp Wasp Wasp"), ("ice", "Mandate Mandate Writ Writ", "Barricade Rake"), ("rings", "Edict Injunction Writ Writ", "Barricade Homeward Rake Wasp") })
        {
            foreach (bool b in All(Hover("start"), On("own"), On("place " + place))) yield return b; foreach (var (side, ships) in new[] { (0, hand), (1, collective) }) { while (Page.Now.Fleets[side].Ships.Length > 0) foreach (bool b in On($"ship {side} 0")) yield return b; foreach (string s in ships.Split(' ')) foreach (bool b in On($"add {side} {s}")) yield return b; }
            foreach (bool b in All(Hover("start"), Rest(0.4), On("keep"))) yield return b; // away from the ship first: its plan lies over the list
        }
        Check($"five: {string.Join(" / ", Page.Keeps.All.Select(k => k.Name))}", Page.Keeps.All.Count >= 5); foreach (bool b in Drawn()) yield return b; foreach (bool b in Hover("start")) yield return b; foreach (bool b in Shot("five kept battles")) yield return b;
    }
}
