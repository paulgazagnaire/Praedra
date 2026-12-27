using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The controls of the new battle, mouse and trackpad side by side (order 38, part 3), and the frame and buttons this page, the end card and the door share.</summary>
public static class SpaceHelp
{
    const int Letters = 24;

    /// <summary>What a player can do and how, in the names his own keyboard has on its keys.</summary>
    static (string What, string Mouse, string Pad)[] Rows()
    {
        string K(Key k) => TacticalLook.KeyLabel(k); string option = OS.GetName() == "macOS" ? "Option" : "Alt", command = OS.GetName() == "macOS" ? "Cmd" : "Ctrl"; return
        [
            ("Choose a ship", "Click it", "Tap it"),
            ("Choose several", "Drag a box, or Shift + click or number", "Drag a box, or Shift + tap or number"),
            ("Send it there", "Right click", "Tap with two fingers"),
            ("Attack, or escort", "Right click on the ship, or its mark", "Tap on it, or its mark, with two fingers"),
            ("All that can be done there", "Hold the right button still", "Hold two fingers still"),
            ("One more waypoint", "Shift + right click", "Shift + tap with two fingers"),
            ("Where it looks, where it stops", "Drag the arrow, drag the end", "Drag the arrow, drag the end"),
            ("Orders", "The buttons below, or their keys", "The buttons below, or their keys"),
            ("Which side to the enemy", "Click that side on the ship's picture", "Tap that side on the ship's picture"),
            ("The next idle ship, all ships", $"Tab, {command} + A", $"Tab, {command} + A"), // by the letter, not by the place: on a French Mac the key in that place is Q, and Cmd + Q ends the game
            ("Hide behind a rock", "Right click on the rock", "Tap on the rock with two fingers"),
            ("Every way, reach and sight", $"Hold {option}", $"Hold {option}"),
            ("Keep ships under a number", $"{command} + 1 to 9, then the number", $"{command} + 1 to 9, then the number"),
            ("Go to a ship", "Its number twice, or click its icon", "Its number twice, or tap its icon"),
            ("Look elsewhere", TacticalLook.SlideKeys, "Two fingers"),
            ("Nearer and farther", "Wheel", "Pinch"),
            ("Turn the view", "Drag with the middle button", $"{option} + two fingers"),
            ("Start and stop the battle", "Space bar", "Space bar"),
            ("Sound on and off", "M", "M"),
            ("The whole field", "0", "0"),
            ("Back to the ships of a chase", K(Key.F), K(Key.F)),
        ];
    }

    /// <summary>The same, one thing at a time, in the words for a trackpad on a Mac and for a mouse elsewhere.</summary>
    public static (string What, string How)[] Tips() { bool pad = OS.GetName() == "macOS"; return [.. Array.ConvertAll(Rows(), r => (r.What, pad ? r.Pad : r.Mouse)), .. Advice]; }
    /// <summary>What helps in one named fight; What null: there is no line about it.</summary>
    public static (string What, string How) TipOf(string design, string fight) { var t = Praedra.Core.Data.CsvTable.Load(System.IO.Path.Combine(design, "space-fight-tips.csv")); t.Require("fight", "says", "how", "tag", "source"); for (int r = 0; r < t.RowCount; r++) if (t.Get(r, "fight").Trim() == fight) return (t.Get(r, "says").Trim(), t.Get(r, "how").Trim()); return default; }
    /// <summary>What a battle teaches, for the page while one waits. Counted: 46 of 100 get away who leave when the shield breaks, 15 when half of the hull is gone, 1 of 187 past a Hold beam (order 86).</summary>
    static readonly (string, string)[] Advice = [("Leave when the shield breaks.", "The later, the fewer get away."), ("A Snare's field holds you?", "Shoot the Snare and everybody is free."), ("A small skull at an enemy?", "It hurts you most, or has the heaviest guns."), ("Bombers come for a big one?", "A Writ that escorts it shoots their torpedoes down."), ("A big one went out of sight?", "Attack its mark: your ships hunt it."), ("Their shells hit whatever is in the way.", "Hide a hurt ship behind a big one."), ("Your shells fly through your own ships.", "The big one goes in front."), ("A ship that lies still is easy to hit.", "Keep the small ones moving.")]; // the last three: real shells, m7-space-battle §11, §12 and §12.17

    /// <summary>The table with something under it.</summary>
    public static Control Controls(Control under)
    {
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 0); var table = new GridContainer { Columns = 3 }; table.AddThemeConstantOverride("h_separation", 36); table.AddThemeConstantOverride("v_separation", 5);
        void Put(string text, Color ink) => table.AddChild(Look.Words(text, Letters, ink)); Put("", Look.Muted); Put("Mouse", Look.Muted); Put("Trackpad", Look.Muted); foreach (var (what, mouse, pad) in Rows()) { Put(what, Look.Muted); Put(mouse, Look.Text); Put(pad, Look.Text); }
        var room = new MarginContainer(); foreach (string side in new[] { "left", "right" }) room.AddThemeConstantOverride("margin_" + side, 24); room.AddThemeConstantOverride("margin_top", 14); room.AddThemeConstantOverride("margin_bottom", 18); room.AddChild(table); box.AddChild(room); box.AddChild(under); return box;
    }

    /// <summary>A square button in the look of the Fleet window.</summary>
    public static Button Square(string text, Action does)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 52), MouseDefaultCursorShape = Control.CursorShape.PointingHand }; b.AddThemeFontOverride("font", Ui.WinFace); b.AddThemeFontSizeOverride("font_size", Letters);
        foreach (var (state, bg, ink) in new[] { ("normal", Look.Bg, Look.Muted), ("hover", Look.CellHover, Look.Text), ("pressed", Look.Band, Look.Text), ("hover_pressed", Look.Band, Look.Text) }) { b.AddThemeStyleboxOverride(state, Look.Box(bg, Look.Line, 0, 1, 1, 0, 12)); b.AddThemeColorOverride(state == "normal" ? "font_color" : "font_" + state + "_color", ink); } b.Pressed += does; return b;
    }

    /// <summary>A window in the middle of the picture that grows with the picture's height, as everything written does. low: at the lower edge, and the field over it can still be moved.</summary>
    public static Control Middle(Control inside, Func<float> tall, bool low = false)
    {
        var frame = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop }; frame.AddThemeStyleboxOverride("panel", Look.Box(Look.Bg, Look.Line, 1, 1, 1, 1)); frame.AddChild(inside); var all = new Control { MouseFilter = low ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop }; all.AddChild(frame); // it takes every click: nothing behind it can be ordered by mistake
        void Fit() { frame.Size = Vector2.Zero; /* as small as what is in it: by itself it only grows */ frame.Scale = Vector2.One * tall(); var free = all.Size - frame.Size * frame.Scale; frame.Position = new Vector2(free.X / 2, low ? free.Y - 16 : free.Y / 2).Round(); }
        all.Resized += Fit; all.VisibilityChanged += Fit; frame.Resized += Fit; all.TreeEntered += () => all.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); return all;
    }
}
