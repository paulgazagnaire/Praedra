using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// For our own check (`-- --space-door PICTURE.png`): from the main menu over the page before the battle to a battle, to its end and back with nothing but real clicks and keys, and every button on the way pressed once. The battle itself runs
/// faster than a player's. `-- --space-page PICTURE.png` plays only the page, every part of it, in under a minute (`only=NAME` for one part, `wings=1` with squadrons as they will be). Pictures PICTURE-N-what.png.
/// Leaves with 1 when something is not where it should be. The player's own choices are not touched.
/// </summary>
public partial class SpaceDoorCheck : Node
{
    public Control Main; public string Path; public bool Quick; IEnumerator<bool> _steps; int _good, _bad, _shot; double _until; readonly string _from = $"{DateTime.Now:yyyy-MM-dd HH-mm-ss}";
    static string Opt(string key) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(key + "=", StringComparison.Ordinal))?[(key.Length + 1)..] ?? "";
    /// <summary>Made before the page is: the check begins as somebody does who has never been there.</summary>
    public static SpaceDoorCheck For(Control main, string path, bool quick = false)
    {
        SpaceChoices.Path = "user://space-page-check.cfg"; if (Opt("keep") == "" && FileAccess.FileExists(SpaceChoices.Path)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SpaceChoices.Path)); DoorStandIns.Pretend = Opt("wings") == "1"; return new SpaceDoorCheck { Main = main, Path = path, Quick = quick };
    }

    public override void _Process(double delta)
    {
        _steps ??= (Quick ? Page() : Steps()).GetEnumerator(); _until -= delta; if (_until > 0) return; try { if (_steps.MoveNext()) return; } catch (Exception e) { Check("the check goes on", false, $"{e.GetType().Name} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); } GD.Print($"{(_bad == 0 ? "ok  " : "no  ")} {(Quick ? "the page" : "the door")}: {_good} of {_good + _bad}"); SetProcess(false); GetTree().Quit(_bad == 0 && _good > 0 ? 0 : 1);
    }

    T Find<T>(Func<T, bool> which) where T : Control { var all = new List<Node> { Main }; for (int i = 0; i < all.Count; i++) all.AddRange(all[i].GetChildren()); return all.OfType<T>().LastOrDefault(b => b.IsVisibleInTree() && which(b)); }
    void Check(string what, bool good, string more = "") { if (good) _good++; else _bad++; GD.Print($"{(good ? "ok  " : "no  ")} {what}{(more == "" ? "" : ": " + more)}"); }
    /// <summary>The pointer goes there and, with press, the left button goes down and up.</summary>
    void Point(Vector2 at, bool press = true)
    {
        at = Main.GetViewport().GetScreenTransform() * at; Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); if (press) foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at });
    }
    void Press(Control on) => Point(on.GetGlobalTransform() * (on.Size / 2));
    /// <summary>A click on the button with this text.</summary>
    IEnumerable<bool> Click(string text) { var b = Find<Button>(q => q.Text == text); Check($"the button \"{text}\" is there", b != null); if (b != null) Press(b); _until = 0.4; yield return true; }
    /// <summary>The question mark in the corner of the battle.</summary>
    IEnumerable<bool> Question() { _until = 0.5; yield return true; var at = Battle?.Question ?? new Vector2(-1, -1); Check("the question mark is there", at.X >= 0); if (at.X >= 0) Point(Battle.GetGlobalTransform() * at); _until = 0.4; yield return true; if (Battle is { Reading: false }) { GD.Print($"     at {at}, tick {Battle.View.Tick}, over {Battle.View.Result != null}, ended {Battle.Ended}"); foreach (bool b in Shot("no controls")) yield return b; } Check("it opens the controls", Battle is { Reading: true }); }
    IEnumerable<bool> Shot(string page) { _until = 0.3; yield return true; GetViewport().GetTexture().GetImage().SavePng(Path.Replace(".png", "") + $"-{++_shot:00}-{page.Replace(' ', '-').Replace("'", "")}.png"); GD.Print($"     picture {_shot}: {page}"); yield return true; }
    IEnumerable<bool> Until(Func<bool> there, double most) { double from = Time.GetTicksMsec(); while (!there() && Time.GetTicksMsec() - from < most * 1000) yield return true; }
    SpaceDoor Door => Find<SpaceDoor>(_ => true); SpaceCommand Battle => Find<SpaceCommand>(_ => true);
    static void Key(Key key, char says = '\0') { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Unicode = says, Pressed = down }); }
    static IEnumerable<bool> All(params IEnumerable<bool>[] parts) { foreach (var p in parts) foreach (bool b in p) yield return b; }

    /// <summary>A click on something of the page, by its name there.</summary>
    IEnumerable<bool> On(string name, int of = 0, bool press = true)
    {
        var at = Door?.At(name, of); if (at is not { } p) { Check($"\"{name}\" {of} can be clicked", false); yield break; } Point(p, press); yield return true; yield return true; _until = 0.05; yield return true;
    }
    IEnumerable<bool> Drawn() { foreach (bool b in Until(() => Door?.Drawn == true, 20)) yield return b; Check("the page is drawn", Door?.Drawn == true); _until = 0.1; yield return true; }

    // ---------------------------------------------------------------- the battle

    /// <summary>The battle is there, and Escape has ended the way in.</summary>
    IEnumerable<bool> There()
    {
        foreach (bool b in Until(() => Battle?.Raised == true, 200)) yield return b; yield return true; Check("the battle is there", Battle?.Raised == true); if (Battle?.Raised != true) yield break; Key(Godot.Key.Escape); foreach (bool b in Until(() => !Battle.Opening, 20)) yield return b; Check("Escape ends the way in", !Battle.Opening); yield return true;
    }
    /// <summary>The battle is there; it is started with the space bar and runs forty times as fast, to its end.</summary>
    IEnumerable<bool> ToTheEnd()
    {
        foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; GetViewport().Disable3D = true; Engine.MaxFps = 10; /* the battle gets the computer, not the picture */ Key(Godot.Key.Space); Battle.Host.Speed = 40; double from = Time.GetTicksMsec(), until = from + 240000; while (!Battle.Ended && Time.GetTicksMsec() < until) { _until = 0.5; yield return true; if (Battle.Paused && !Battle.Ended) Key(Godot.Key.Space); } /* it stops when the first enemy comes in sight, and again for the first that can break a shield */ Check("it ends with the card", Battle.Ended); Engine.MaxFps = 0; GetViewport().Disable3D = false; GD.Print($"     {Battle.View.Tick} ticks in {(Time.GetTicksMsec() - from) / 1000:0} s");
    }
    /// <summary>What has arrived in the battle is what was on the page.</summary>
    void Same(string what, SpaceChosen c)
    {
        if (Battle?.Raised != true) { Check($"{what}: the battle is there", false); return; } var v = Battle.View; var s = v.Scene; string Of(int side) => string.Join("+", s.Ships.Where(q => v.Data[q.Class].Side == side).Select(q => q.Class).Order(StringComparer.Ordinal)); string Want(IEnumerable<Rules.FleetShip> f) => string.Join("+", f.Select(q => q.Class).Order(StringComparer.Ordinal));
        Check($"{what}: the player leads {(c.Side == 0 ? "the Hand" : "the Collective")}", v.Side == c.Side); Check($"{what}: his ships", Of(c.Side) == Want(c.You), $"{Of(c.Side)}"); Check($"{what}: the enemy's ships", Of(1 - c.Side) == Want(c.Foe), $"{Of(1 - c.Side)}"); Check($"{what}: the number", s.Number == Battle.Start && (c.Number == 0 || s.Number == c.Number), $"{s.Number}"); Check($"{what}: the fog", v.Data.Params.Fog != c.FogOff); Check($"{what}: the speed", Battle.Host.Speed == c.Pace, $"{Battle.Host.Speed}");
        if (c.Setup != null) Check($"{what}: the set-up", s.Name == c.Setup, s.Name); else { Check($"{what}: the place", s.Ground?.Id == c.Place, s.Ground?.Id); Check($"{what}: who attacks", s.Attacker == c.Attacker, $"{s.Attacker}"); Check($"{what}: the player's fleet stands at start 0", s.FirstSide == c.Side); var own = v.Ships.Where(q => q.Side == c.Side).ToArray(); Check($"{what}: his ships are his to lead", own.Length == c.You.Length && own.All(q => Battle.RowAt(q.Id).X > 0), $"{own.Length} in the list"); }
    }

    IEnumerable<bool> Steps()
    {
        string only = Opt("only"); var drawn = new List<(ulong Start, ulong Dice)>(); void Draws() { if (Battle != null) drawn.Add((Battle.Start, Battle.Seed)); }
        _until = 1; yield return true; foreach (bool b in All(Click("Battle test mode"), Shot("Battle test mode"), Click("The new battle"), Drawn(), Shot("the page"))) yield return b; if (Door == null) { Check("the page is there", false); yield break; }
        Check("the first fight is chosen and the button can be pressed", Door.Fights.Length > 0 && Door.Now.Fight == Door.Fights[0].Id && Door.Why == "" && Door.At("go") != null); Check("every fight of the file is on the page", Door.HowMany("fight") == Door.Fights.Length, $"{Door.Fights.Length}");
        if (only is "" or "first")
        {
        foreach (bool b in All(On("help"), Shot("its controls"), Click("Close"), On("help"))) yield return b; Key(Godot.Key.Escape); _until = 0.5; yield return true; Check("Escape closes the controls", Door is { Reading: false }); foreach (bool b in On("back")) yield return b; _until = 0.3; yield return true; Check("Back leads to Battle test mode", Door == null && Find<Button>(b => b.Text == "The new battle") != null); foreach (bool b in All(Click("The new battle"), Drawn())) yield return b;
        var first = Door.Now; foreach (bool b in On("go")) yield return b; _until = 2; yield return true; foreach (bool b in Shot("the loading picture")) yield return b;
        foreach (bool b in There()) yield return b; Draws(); Same("the first fight", first); foreach (bool b in All(Question(), Shot("the question mark in the battle"), Click("Back to the battle"), Question(), Click("Leave the battle"))) yield return b; Check("Leave the battle leads to Battle test mode", Battle == null && Find<Button>(b => b.Text == "The new battle") != null);
        foreach (bool b in All(Click("The new battle"), Drawn())) yield return b; Key(Godot.Key.Enter); _until = 0.5; yield return true; foreach (bool b in ToTheEnd()) yield return b; Draws(); foreach (bool b in Shot("the end")) yield return b; ulong seed = Battle?.Seed ?? 0, start = Battle?.Start ?? 0; string setup = Battle?.Setup;
        foreach (bool b in Click("Again")) yield return b; Check("Again starts the same fight with other dice", Battle is { } again && again.Setup == setup && again.Seed == seed + 1 && again.Start == start); foreach (bool b in ToTheEnd()) yield return b;
        foreach (bool b in Click("Another start")) yield return b; Check("Another start puts the ships elsewhere", Battle is { } other && other.Setup == setup && other.Start == start + 1); foreach (bool b in ToTheEnd()) yield return b; foreach (bool b in Click("Leave")) yield return b; Check("Leave leads to Battle test mode", Battle == null && Find<Button>(b => b.Text == "The new battle") != null);
        foreach (bool b in All(Click("The new battle"), Drawn())) yield return b; foreach (bool b in On("go")) yield return b; foreach (bool b in There()) yield return b; Draws(); Check($"three fights from the page have three starts and three dice: {string.Join(", ", drawn)}", drawn.Count == 3 && drawn.Select(d => d.Start).Distinct().Count() == 3 && drawn.Select(d => d.Dice).Distinct().Count() == 3 && drawn.All(d => d.Start > 0)); foreach (bool b in All(Question(), Click("Leave the battle"))) yield return b;
        }
        else { foreach (bool b in On("back")) yield return b; _until = 0.3; yield return true; }
        if (only == "first") yield break; // two of the player's own: as the Collective who defends, with a number; and somewhere else, with everything a tester can change
        foreach (bool b in Chosen("as the Collective", 1, false, "4711", false, 1)) yield return b; foreach (bool b in Chosen("as the Hand", 0, true, "99", true, 2)) yield return b;
        var files = System.IO.Directory.Exists(SpaceRecords.Folder) ? System.IO.Directory.GetFiles(SpaceRecords.Folder).OrderDescending(StringComparer.Ordinal).ToArray() : []; Check($"the battles are written down, {files.Length} files", files.Length is >= 2 and <= 20); foreach (string file in files.Where(f => string.CompareOrdinal(System.IO.Path.GetFileName(f), _from) >= 0 && Rules.SpaceRecord.Read(f).Start != 99).Take(4)) { var (same, what) = SpaceFilm.Again(file); Check($"fought again: {what}", same); yield return true; }
    }

    /// <summary>A battle of the player's own, put together with clicks, started, compared with what was chosen, and left again after a few seconds.</summary>
    IEnumerable<bool> Chosen(string what, int side, bool attacks, string number, bool fogOff, float pace)
    {
        foreach (bool b in All(Click("The new battle"), Drawn(), On("own"))) yield return b; if (Door == null) { Check($"{what}: the page is there", false); yield break; } if (Door.Now.Side != side) foreach (bool b in On("side", side)) yield return b; while (Door.Now.You.Length > 1) foreach (bool b in On("you", 0)) yield return b; while (Door.Now.Foe.Length > 1) foreach (bool b in On("foe", 0)) yield return b;
        for (int i = 0; i < 3; i++) { var mine = Enumerable.Range(0, Door.Classes.Length).Where(c => Door.At("add", c) != null).ToArray(); foreach (bool b in On("add", mine[(i * 5 + side) % mine.Length])) yield return b; } foreach (bool b in On("attack", attacks ? 1 : 0)) yield return b;
        int places = DoorStandIns.Places.Length; for (int i = 0; i < places; i++) { int p = (i * 7 + 3 + side * 4) % places; if (Door.At("place", p) == null) continue; string was = Door.Now.Place; foreach (bool b in On("place", p)) yield return b; if (Door.Now.Place != was) break; }
        foreach (bool b in All(On("grade", 2 * (1 - side)), On("number"))) yield return b; foreach (char c in number) { Key(Godot.Key.Key0 + (c - '0'), c); yield return true; } Key(Godot.Key.Enter); _until = 0.1; yield return true; if (Door.Now.FogOff != fogOff) foreach (bool b in On("fog")) yield return b; for (int i = 0; i < 4 && Door.Now.Pace != pace; i++) foreach (bool b in On("pace")) yield return b;
        foreach (bool b in All(Drawn(), Shot("my own battle " + what))) yield return b; var c1 = Door.Now; Check($"{what}: chosen as told", c1.Side == side && (c1.Attacker == side) == attacks && c1.Number.ToString() == number && c1.FogOff == fogOff && c1.Pace == pace && c1.Fight == "" && Door.Why == "", $"{c1.Place}, {SpaceChosen.Text(c1.You)} against {SpaceChosen.Text(c1.Foe)}, {c1.Grade}"); foreach (bool b in On("go")) yield return b; foreach (bool b in There()) yield return b; Same(what, c1); foreach (bool b in Shot("fought " + what)) yield return b;
        if (Battle?.Raised != true) yield break; Key(Godot.Key.Space); foreach (bool b in Until(() => Battle.View.Tick > 5, 20)) yield return b; Check($"{what}: it goes on", Battle.View.Tick > 5, $"{Battle.View.Tick} ticks"); foreach (bool b in All(Question(), Click("Leave the battle"))) yield return b;
    }

    // ---------------------------------------------------------------- only the page

    IEnumerable<bool> Page()
    {
        string only = Opt("only"); bool Do(string part) => only == "" || only.Split(',').Contains(part); double from = Time.GetTicksMsec(); foreach (bool b in Drawn()) yield return b; GD.Print($"     drawn after {(Time.GetTicksMsec() - from) / 1000:0.0} s; {Door.Classes.Length} classes, {Door.Fights.Length} fights"); GD.Print($"     found: {Said(Door.Now)}"); foreach (bool b in Shot("first")) yield return b;
        if (Opt("keep") == "") Check("the first fight is chosen and the button can be pressed", Door.Fights.Length > 0 && Door.Now.Fight == Door.Fights[0].Id && Door.Why == "" && Door.At("go") != null);
        if (Do("places")) for (int i = 0; i < DoorStandIns.Places.Length; i++)
            {
                string id = DoorStandIns.Places[i].Id, was = Door.Now.Place; foreach (bool b in On("place", i)) yield return b; bool there = System.IO.File.Exists(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data", "design", "space-maps", id + ".csv")); Check($"{id}: a click goes there", there ? Door.Now.Place == id : Door.Now.Place == was, there ? "" : "not there yet"); if (!there) continue; double t = Time.GetTicksMsec(); foreach (bool b in Drawn()) yield return b; GD.Print($"     {id} after {(Time.GetTicksMsec() - t) / 1000:0.0} s; {(Door.Why == "" ? "room for all" : Door.Why)}"); _until = 0.4; yield return true; foreach (bool b in Shot(id)) yield return b;
            }
        if (Do("fights")) for (int i = 0; i < Door.Fights.Length; i++) { foreach (bool b in On("fight", i)) yield return b; Check($"the fight {Door.Fights[i].Name}", Door.Now.Fight == Door.Fights[i].Id && Door.Why == "", Door.Why); if (i == Door.Fights.Length / 2) foreach (bool b in All(Drawn(), Shot("a fight"))) yield return b; }
        if (Do("own"))
        {
            foreach (bool b in On("change")) yield return b; Check("a fight can be changed", Door.Now.Fight == "" && Door.Now.You.Length > 0); foreach (bool b in All(On("you", 0, false), Shot("own"))) yield return b; int n = Door.Now.You.Length; foreach (bool b in On("you", 0)) yield return b; Check("a click takes a ship out", Door.Now.You.Length == n - 1); while (Door.Now.You.Length > 0) foreach (bool b in On("you", 0)) yield return b; foreach (bool b in Shot("no ship")) yield return b; Check("without a ship there is no battle", Door.At("go") == null && Door.Why != "", Door.Why);
            var mine = Enumerable.Range(0, Door.Classes.Length).Where(c => !Door.Now.Foe.Any(f => f.Class == Door.Classes[c])).ToArray(); int side = Door.Now.Side; for (int i = 0, k = 0; i < 80 && Door.Now.You.Length < 8; i++, k = (k + 3) % mine.Length) { int was = Door.Now.Foe.Length; foreach (bool b in On("add", mine[k])) yield return b; if (Door.Now.Foe.Length > was) foreach (bool b in On("foe", Door.Now.Foe.Length - 1)) yield return b; }
            Check("eight ships", Door.Now.You.Length == 8, SpaceChosen.Text(Door.Now.You)); var full = Door.Now; foreach (bool b in On("add", Enumerable.Range(0, Door.Classes.Length).First(c => Door.Classes[c] == full.You[0].Class))) yield return b; Check("and no ninth", Door.Now.You.Length == 8); foreach (bool b in Shot("eight")) yield return b;
            for (int i = 0; i < 3; i++) { foreach (bool b in On("fair")) yield return b; var now = Door.Now; int a = Worth(now.You), z = Worth(now.Foe); Check("a fair enemy", now.Foe.Length is > 0 and <= 8 && Math.Abs(a - z) * 100 <= a * 6 || Door.Classes.Length < 8, $"{a} against {z}: {SpaceChosen.Text(now.Foe)}, {Door.FairTook} ms"); } foreach (bool b in All(Drawn(), Shot("a fair enemy"))) yield return b; var before = Door.Now; foreach (bool b in On("side", 1 - before.Side)) yield return b; Check("the other side", Door.Now.Side == 1 - before.Side && Door.Now.You.SequenceEqual(before.Foe)); foreach (bool b in On("attack", 1)) yield return b; Check("attack", Door.Now.Attacker == Door.Now.Side); foreach (bool b in On("attack", 0)) yield return b; Check("defend", Door.Now.Attacker == 1 - Door.Now.Side); foreach (bool b in All(On("add", 0, false), Drawn(), Shot("the other side"))) yield return b;
        }
        if (Do("small"))
        {
            for (int g = 0; g < 3; g++) { foreach (bool b in On("grade", g)) yield return b; Check($"grade {(AdmiralGrade)g}", Door.Now.Grade == (AdmiralGrade)g); } foreach (bool b in On("number")) yield return b; foreach (char c in "4821") { Key(Godot.Key.Key0 + (c - '0'), c); yield return true; } foreach (bool b in Shot("a number")) yield return b; Key(Godot.Key.Enter); _until = 0.1; yield return true; Check("a number is typed", Door is { } d && d.Now.Number == 4821); foreach (bool b in All(On("fog"), On("pace"))) yield return b; Check("fog and speed", Door.Now is { FogOff: true, Pace: 2 });
            Key(Godot.Key.Tab); _until = 0.1; yield return true; bool mine = Door.Now.Fight == ""; Key(Godot.Key.Tab); _until = 0.1; yield return true; Check("Tab goes between the fights and the player's own", mine != (Door.Now.Fight == "")); string place = Door.Now.Place; Key(Godot.Key.Right); _until = 0.1; yield return true; Check("right: the next place", Door.Now.Place != place || Door.HowMany("place") < 2 || System.IO.Directory.GetFiles(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data", "design", "space-maps")).Length < 2, Door.Now.Place); Key(Godot.Key.Question, '?'); _until = 0.3; yield return true; Check("? opens the controls", Door.Reading); foreach (bool b in Shot("controls")) yield return b; Key(Godot.Key.Escape); _until = 0.3; yield return true; Check("Escape closes them", Door is { Reading: false });
        }
        if (Do("kept"))
        {
            var now = Door.Now; string said = Said(now); var old = Door; var again = new SpaceDoor(); old.GetParent().AddChild(again); old.QueueFree(); foreach (bool b in Drawn()) yield return b; Check("everything is as it was left", Said(Door.Now) == said, said); foreach (bool b in Shot("again")) yield return b;
        }
        GD.Print($"     left: {Said(Door.Now)}");
        int Worth(IEnumerable<Rules.FleetShip> f) { var data = Rules.SpaceData.Load(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data")); return f.Sum(s => data[s.Class].Cost); }
        static string Said(SpaceChosen c) => $"{c.Fight}|{c.Place}|{SpaceChosen.Text(c.You)}|{SpaceChosen.Text(c.Foe)}|{c.Side}|{c.Attacker}|{c.Grade}|{c.Number}|{c.FogOff}|{c.Pace}";
    }
}
