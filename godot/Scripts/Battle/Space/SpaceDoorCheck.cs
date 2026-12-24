using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// For our own check (`-- --space-door PICTURE.png`): from the main menu to a battle, to its end and back with nothing but real clicks, and every button on the way pressed once. The battle itself runs faster than a player's.
/// Pictures PICTURE-N.png of every page. Leaves with 1 when something is not where it should be.
/// </summary>
public partial class SpaceDoorCheck : Node
{
    public Control Main; public string Path; IEnumerator<bool> _steps; int _good, _bad, _shot; double _until;

    public override void _Process(double delta)
    {
        _steps ??= Steps().GetEnumerator(); _until -= delta; if (_until > 0) return; if (_steps.MoveNext()) return; GD.Print($"{(_bad == 0 ? "ok  " : "no  ")} the door: {_good} of {_good + _bad}"); SetProcess(false); GetTree().Quit(_bad == 0 && _good > 0 ? 0 : 1);
    }

    T Find<T>(Func<T, bool> which) where T : Control { var all = new List<Node> { Main }; for (int i = 0; i < all.Count; i++) all.AddRange(all[i].GetChildren()); return all.OfType<T>().LastOrDefault(b => b.IsVisibleInTree() && which(b)); }
    void Check(string what, bool good) { if (good) _good++; else _bad++; GD.Print($"{(good ? "ok  " : "no  ")} {what}"); }
    void Press(Control on)
    {
        var at = Main.GetViewport().GetScreenTransform() * (on.GetGlobalTransform() * (on.Size / 2)); Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at });
    }
    /// <summary>A click on the button with this text.</summary>
    IEnumerable<bool> Click(string text) { var b = Find<Button>(q => q.Text == text); Check($"the button \"{text}\" is there", b != null); if (b != null) Press(b); _until = 0.4; yield return true; }
    IEnumerable<bool> Shot(string page) { _until = 0.3; yield return true; GetViewport().GetTexture().GetImage().SavePng(Path.Replace(".png", "") + $"-{++_shot}.png"); GD.Print($"     picture {_shot}: {page}"); yield return true; }
    IEnumerable<bool> Until(Func<bool> there, double most) { double from = Time.GetTicksMsec(); while (!there() && Time.GetTicksMsec() - from < most * 1000) yield return true; }
    SpaceDoor.Row First => Find<SpaceDoor>(_ => true)?.FindChildren("*", "", true, false).OfType<SpaceDoor.Row>().FirstOrDefault();
    SpaceCommand Battle => Find<SpaceCommand>(_ => true);
    static void Key(Key key) { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down }); }
    /// <summary>The battle is there, and Escape has ended the way in.</summary>
    IEnumerable<bool> There()
    {
        foreach (bool b in Until(() => Battle?.Raised == true, 90)) yield return b; yield return true; Check("the battle is there", Battle?.Raised == true); if (Battle?.Raised != true) yield break; Key(Godot.Key.Escape); foreach (bool b in Until(() => !Battle.Opening, 20)) yield return b; Check("Escape ends the way in", !Battle.Opening); yield return true;
    }
    /// <summary>The battle is there; it is started with the space bar and runs forty times as fast, to its end.</summary>
    IEnumerable<bool> ToTheEnd()
    {
        foreach (bool b in There()) yield return b; if (Battle?.Raised != true) yield break; GetViewport().Disable3D = true; Engine.MaxFps = 10; /* the battle gets the computer, not the picture */ Key(Godot.Key.Space); Battle.Host.Speed = 40; double from = Time.GetTicksMsec(), until = from + 240000; while (!Battle.Ended && Time.GetTicksMsec() < until) { _until = 0.5; yield return true; if (Battle.Paused && !Battle.Ended) Key(Godot.Key.Space); } /* it stops when the first enemy comes in sight, and again for the first that can break a shield */ Check("it ends with the card", Battle.Ended); Engine.MaxFps = 0; GD.Print($"     {Battle.View.Tick} ticks in {(Time.GetTicksMsec() - from) / 1000:0} s");
    }

    IEnumerable<bool> Steps()
    {
        IEnumerable<bool> All(params IEnumerable<bool>[] parts) { foreach (var p in parts) foreach (bool b in p) yield return b; } _until = 1; yield return true;
        foreach (bool b in All(Click("Battle test mode"), Shot("Battle test mode"), Click("The new battle"), Shot("the door"))) yield return b; Check("the door lists the fights", Find<SpaceDoor>(_ => true) is { } door && door.FindChildren("*", "", true, false).OfType<SpaceDoor.Row>().Count() is int rows and > 0 && rows == SpaceDoor.Fights(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data")).Length);
        foreach (bool b in All(Click("?  Controls"), Shot("its controls"), Click("Close"), Click("?  Controls"))) yield return b; Key(Godot.Key.Escape); _until = 0.5; yield return true; Check("Escape closes the controls", Find<Button>(b => b.Text == "Close") == null && Find<SpaceDoor>(_ => true) != null); foreach (bool b in All(Click("Back"))) yield return b; Check("Back leads to Battle test mode", Find<SpaceDoor>(_ => true) == null); foreach (bool b in Click("The new battle")) yield return b;
        Check("a fight can be clicked", First != null); if (First == null) yield break; Press(First); _until = 2; yield return true; foreach (bool b in Shot("the loading picture")) yield return b;
        var drawn = new List<(ulong Start, ulong Dice)>(); void Draws() { if (Battle != null) drawn.Add((Battle.Start, Battle.Seed)); } foreach (bool b in There()) yield return b; Draws(); foreach (bool b in All(Click("?"), Shot("the question mark in the battle"), Click("Back to the battle"), Click("?"), Click("Leave the battle"))) yield return b; Check("Leave the battle leads to Battle test mode", Battle == null && Find<Button>(b => b.Text == "The new battle") != null);
        foreach (bool b in Click("The new battle")) yield return b; Press(First); _until = 0.5; yield return true; foreach (bool b in ToTheEnd()) yield return b; Draws(); foreach (bool b in Shot("the end")) yield return b; ulong seed = Battle?.Seed ?? 0, start = Battle?.Start ?? 0; string setup = Battle?.Setup;
        foreach (bool b in Click("Again")) yield return b; Check("Again starts the same fight with other dice", Battle is { } again && again.Setup == setup && again.Seed == seed + 1 && again.Start == start); foreach (bool b in ToTheEnd()) yield return b;
        foreach (bool b in Click("Another start")) yield return b; Check("Another start puts the ships elsewhere", Battle is { } other && other.Setup == setup && other.Start == start + 1); foreach (bool b in ToTheEnd()) yield return b; foreach (bool b in Click("Leave")) yield return b; Check("Leave leads to Battle test mode", Battle == null && Find<Button>(b => b.Text == "The new battle") != null);
        foreach (bool b in Click("The new battle")) yield return b; Press(First); _until = 0.5; yield return true; foreach (bool b in There()) yield return b; Draws(); Check($"three fights from the door have three starts and three dice: {string.Join(", ", drawn)}", drawn.Count == 3 && drawn.Select(d => d.Start).Distinct().Count() == 3 && drawn.Select(d => d.Dice).Distinct().Count() == 3 && drawn.All(d => d.Start > 0)); foreach (bool b in All(Click("?"), Click("Leave the battle"))) yield return b;
        var files = System.IO.Directory.Exists(SpaceRecords.Folder) ? System.IO.Directory.GetFiles(SpaceRecords.Folder).OrderDescending(StringComparer.Ordinal).ToArray() : []; Check($"three battles are written down, {files.Length} files", files.Length is >= 3 and <= 20); foreach (string file in files.Take(3)) { var (same, what) = SpaceFilm.Again(file); Check($"fought again: {what}", same); yield return true; }
    }
}
