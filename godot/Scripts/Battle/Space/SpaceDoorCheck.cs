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
    static void Space() { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Space, Keycode = Key.Space, Pressed = down }); }
    /// <summary>The battle is there; it is started with the space bar and runs forty times as fast, to its end.</summary>
    IEnumerable<bool> ToTheEnd()
    {
        foreach (bool b in Until(() => Battle?.Raised == true, 90)) yield return b; Check("the battle is there", Battle?.Raised == true); if (Battle?.Raised != true) yield break; foreach (bool b in WayIn()) yield return b; GetViewport().Disable3D = true;
        Space(); Battle.Host.Speed = 40; _until = 0.5; yield return true; int starts = 1; foreach (bool b in Until(() => Battle.Ended, 100)) { if (Battle.Paused && starts < 4) { starts++; Space(); _until = 0.5; } yield return b; } Check("it ends with the card", Battle.Ended); // it stops by itself at the first contact
    }

    /// <summary>The way in is left with a key, as a player in a hurry does; until it is over there are no buttons, and a key only ends it.</summary>
    IEnumerable<bool> WayIn()
    {
        _until = 1; yield return true; Space(); foreach (bool b in Until(() => Find<Button>(q => q.Text == "?") != null, 20)) yield return b; Check("the way in ends with a key", Find<Button>(q => q.Text == "?") != null); _until = 1.5; yield return true;
    }

    IEnumerable<bool> Steps()
    {
        IEnumerable<bool> All(params IEnumerable<bool>[] parts) { foreach (var p in parts) foreach (bool b in p) yield return b; } _until = 1; yield return true;
        foreach (bool b in All(Click("Battle test mode"), Shot("Battle test mode"), Click("The new battle"), Shot("the door"))) yield return b; Check("the door lists the set-ups", Find<SpaceDoor>(_ => true) != null && SpaceDoor.SetUps(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data")).Length > 1);
        foreach (bool b in All(Click("?  Controls"), Shot("its controls"), Click("Close"), Click("Back"))) yield return b; Check("Back leads to Battle test mode", Find<SpaceDoor>(_ => true) == null); foreach (bool b in Click("The new battle")) yield return b;
        Check("a fight can be clicked", First != null); if (First == null) yield break; Press(First); _until = 2; yield return true; foreach (bool b in Shot("the loading picture")) yield return b;
        foreach (bool b in Until(() => Battle?.Raised == true, 90)) yield return b; foreach (bool b in All(WayIn(), Click("?"), Shot("the question mark in the battle"), Click("Back to the battle"), Click("?"), Click("Leave the battle"))) yield return b; Check("Leave the battle leads to Battle test mode", Battle == null && Find<Button>(b => b.Text == "The new battle") != null);
        foreach (bool b in Click("The new battle")) yield return b; Press(First); _until = 0.5; yield return true; foreach (bool b in ToTheEnd()) yield return b; foreach (bool b in Shot("the end")) yield return b; ulong seed = Battle?.Seed ?? 0;
        foreach (bool b in Click("Again")) yield return b; Check("Again starts the same fight with other dice", Battle is { Setup: "first" } again && again.Seed == seed + 1); foreach (bool b in ToTheEnd()) yield return b; foreach (bool b in Click("Another fight")) yield return b; Check("Another fight leads to the door", Find<SpaceDoor>(_ => true) != null);
    }
}
