using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Data;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The door to the new battle (order 38, part 3; 65-first-fight-without-fighters, C5): the fights of space-fights.csv in the order of the file, each with who fights whom, how many rocks lie there and one line about it. One click starts one.
/// Only set-ups that have passed the Admiral's marks stand in that file; the others of space-scenes.csv are for tests and films and start from the command line.
/// </summary>
public partial class SpaceDoor : Control
{
    public event Action<string> Fight; public event Action Back;
    float Tall => Math.Max(0.5f, GetViewportRect().Size.Y / 810);

    /// <summary>Who stands on a side, the biggest first: "Rake and 3 Wasps".</summary>
    static string Who(IEnumerable<string> classes)
    {
        var all = classes.GroupBy(c => c).Select(g => g.Count() == 1 ? g.Key : $"{g.Count()} {g.Key}s").ToArray(); return all.Length < 2 ? string.Concat(all) : string.Join(", ", all[..^1]) + " and " + all[^1];
    }

    const string File = "space-fights.csv";
    public static (string Name, string You, string Foe, int Rocks, string Words)[] Fights(string data)
    {
        string design = System.IO.Path.Combine(data, "design"); var rules = Rules.SpaceData.Load(data); var t = CsvTable.Load(System.IO.Path.Combine(design, File));
        return Enumerable.Range(0, t.RowCount).Select(r => { string n = t.Get(r, "scene").Trim(); var s = Rules.SpaceScene.Load(design, n); string Of(int side) => Who(s.Ships.Where(q => rules[q.Class].Side == side).OrderByDescending(q => rules[q.Class].LengthMm).Select(q => q.Class)); return (n, Of(0), Of(1), s.Rocks.Length, t.Get(r, "words").Trim()); }).ToArray();
    }

    /// <summary>One fight: yours in blue against theirs in orange, and below it what the player should know.</summary>
    public sealed partial class Row : Control
    {
        public (string Name, string You, string Foe, int Rocks, string Words) S; public Action Press; bool _over;
        public override void _Ready() { CustomMinimumSize = new Vector2(900, 92); MouseDefaultCursorShape = CursorShape.PointingHand; MouseEntered += () => { _over = true; QueueRedraw(); }; MouseExited += () => { _over = false; QueueRedraw(); }; }
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }) { AcceptEvent(); Press(); } }
        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), _over ? Look.CellHover : Look.Bg); DrawRect(new Rect2(0, 0, Size.X, 1), Look.Line); float x = 24; void Put(string text, Color ink) { DrawString(Ui.WinFace, new Vector2(x, 38), text, HorizontalAlignment.Left, -1, 24, ink); x += Ui.WinFace.GetStringSize(text, HorizontalAlignment.Left, -1, 24).X; }
            Put(S.You, Ui.You); Put("  against  ", Look.Muted); Put(S.Foe, Ui.Enemy); string rocks = $"{S.Rocks} rocks"; x = Size.X - 24 - Ui.WinFace.GetStringSize(rocks, HorizontalAlignment.Left, -1, 24).X; Put(rocks, Look.Muted); DrawString(Ui.WinFace, new Vector2(24, 70), S.Words, HorizontalAlignment.Left, -1, 24, _over ? Look.Text : Look.Muted);
        }
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); var dark = new ColorRect { Color = Look.Band }; AddChild(dark); dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 0); var head = new MarginContainer(); foreach (string side in new[] { "left", "right", "top", "bottom" }) head.AddThemeConstantOverride("margin_" + side, side[0] is 'l' or 'r' ? 24 : 14); var words = new VBoxContainer(); words.AddChild(Look.Words("The new battle", 32, Look.Text)); words.AddChild(Look.Words("You lead the blue ships. Click a fight to start it.", 24, Look.Muted)); head.AddChild(words); box.AddChild(head);
        foreach (var s in Fights(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"))) box.AddChild(new Row { S = s, Press = () => Fight?.Invoke(s.Name) });
        var keys = new HBoxContainer(); keys.AddThemeConstantOverride("separation", 0); box.AddChild(keys); foreach (var (text, does) in new (string, Action)[] { ("?  Controls", Controls), ("Back", () => Back?.Invoke()) }) { var b = SpaceHelp.Square(text, does); b.SizeFlagsHorizontal = SizeFlags.ExpandFill; keys.AddChild(b); }
        AddChild(SpaceHelp.Middle(box, () => Tall));
    }

    Control _page;
    void Controls() => AddChild(_page = SpaceHelp.Middle(SpaceHelp.Controls(SpaceHelp.Square("Close", Close)), () => Tall));
    void Close() { _page.QueueFree(); _page = null; }
    public override void _UnhandledKeyInput(InputEvent e) { if (e is not InputEventKey { PhysicalKeycode: Key.Escape, Pressed: true, Echo: false }) return; GetViewport().SetInputAsHandled(); if (_page != null) Close(); else Back?.Invoke(); }
}
