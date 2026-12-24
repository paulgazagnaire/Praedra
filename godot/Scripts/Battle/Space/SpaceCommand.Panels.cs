using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The few things that are written: the list of the player's ships at the lower left, the chosen ship at the lower right, one line of help, and the words over the field (names of circles, seconds, numbers).
// In the look of the Fleet window: its fonts, its colours, square buttons.
public partial class SpaceCommand
{
    const int Row = 44, ListWide = 268, PanelWide = 268;
    Control _list, _panel; Label _help; readonly List<ShipRow> _rows = new(); Label _name, _state; readonly Dictionary<string, Button> _buttons = new(); SystemMarks _marks;

    /// <summary>One ship in the list: its number, its name, hull and shield, what it is doing.</summary>
    sealed partial class ShipRow : Control
    {
        public int Ship; public string Number, Title, Doing; public float Hull, Shield; public bool Chosen, Over; public Action<bool> Pressed; public Action Twice;
        public override void _Ready() { CustomMinimumSize = new Vector2(ListWide, Row); MouseEntered += () => { Over = true; QueueRedraw(); }; MouseExited += () => { Over = false; QueueRedraw(); }; MouseDefaultCursorShape = CursorShape.PointingHand; }
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } b) { if (b.DoubleClick) Twice?.Invoke(); else Pressed?.Invoke(b.ShiftPressed); AcceptEvent(); } }
        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Chosen ? Look.Band : Over ? Look.CellHover : Look.Bg); DrawRect(new Rect2(0, Size.Y - 1, Size.X, 1), Look.Line); if (Chosen) DrawRect(new Rect2(0, 0, 2, Size.Y - 1), Ui.You);
            DrawString(Ui.WinFace, new Vector2(12, 18), Number, HorizontalAlignment.Left, -1, 16, Look.Soft); DrawString(Ui.WinFace, new Vector2(28, 18), Title, HorizontalAlignment.Left, -1, 16, Chosen ? Look.Text : Look.Muted); DrawString(Ui.WinFace, new Vector2(28, 36), Doing, HorizontalAlignment.Left, Size.X - 36, 16, Look.Soft);
            float x = Size.X - 92; DrawRect(new Rect2(x, 9, 80, 4), Look.AccentDeep); DrawRect(new Rect2(x, 9, 80 * Hull, 4), Hull < 1 / 3f ? Ui.Danger : Hull < 2 / 3f ? Ui.Warn : Look.Accent); DrawRect(new Rect2(x, 16, 80, 2), Look.Line); DrawRect(new Rect2(x, 16, 80 * Shield, 2), Ui.You);
        }
    }

    /// <summary>One mark for each part of the ship that the rules can break, amber when it is damaged (check O6).</summary>
    sealed partial class SystemMarks : Control
    {
        public (string Name, int State)[] Parts = []; // 0 whole, 1 damaged, 2 gone
        public override void _Draw() { float x = 12; foreach (var (name, state) in Parts) { float w = Look.Width(name, 16) + 12; DrawRect(new Rect2(x, 0, w, 22), Look.Band); DrawRect(new Rect2(x + 0.5f, 0.5f, w - 1, 21), state == 0 ? Look.Line : state == 1 ? Ui.Warn : Ui.Danger, false, 1); DrawString(Ui.WinFace, new Vector2(x + 6, 16), name, HorizontalAlignment.Left, -1, 16, state == 0 ? Look.Muted : state == 1 ? Ui.Warn : Ui.Danger); x += w + 6; } }
    }

    void Panels()
    {
        var list = new VBoxContainer { MouseFilter = MouseFilterEnum.Stop }; list.AddThemeConstantOverride("separation", 0); _list = Framed(list); AddChild(_list); int n = 0;
        foreach (var s in Own())
        {
            int id = s.Id; var row = new ShipRow { Ship = id, Number = (++n).ToString(), Title = s.Class.Name, Pressed = shift => Choose([id], shift), Twice = () => { Choose([id]); Follow(); } }; _rows.Add(row); list.AddChild(row);
        }
        _list.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft); _list.OffsetLeft = 16; _list.OffsetRight = 16 + ListWide + 2; _list.OffsetTop = -16 - n * Row - 2; _list.OffsetBottom = -16;

        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(PanelWide, 0) }; box.AddThemeConstantOverride("separation", 6); _panel = Framed(box); AddChild(_panel);
        var head = new MarginContainer(); head.AddThemeConstantOverride("margin_left", 12); head.AddThemeConstantOverride("margin_top", 6); var words = new VBoxContainer(); words.AddThemeConstantOverride("separation", 0); words.AddChild(_name = Look.Words("", 24, Look.Text)); words.AddChild(_state = Look.Words("", 16, Look.Muted)); head.AddChild(words); box.AddChild(head);
        box.AddChild(_marks = new SystemMarks { CustomMinimumSize = new Vector2(PanelWide, 24), MouseFilter = MouseFilterEnum.Ignore });
        var keys = new HBoxContainer(); keys.AddThemeConstantOverride("separation", 0); box.AddChild(keys);
        Order("Stop", Key.X, () => Give(_chosen.Select(Rules.SpaceOrder.Stop).ToArray())); Order("Back up", Key.B, () => _backing = !_backing); Order("Defensive", Key.V, Behave);
        _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); _panel.OffsetRight = -16; _panel.OffsetLeft = -16 - PanelWide - 2; _panel.OffsetBottom = -16; _panel.OffsetTop = -16 - 144;

        AddChild(_help = Look.Words("", 16, Look.Text)); _help.HorizontalAlignment = HorizontalAlignment.Center; _help.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); _help.OffsetTop = 20; _help.OffsetBottom = 44;

        void Order(string text, Key key, Action press)
        {
            var b = new Button { Text = text + "\n" + TacticalLook.KeyLabel(key), FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(PanelWide / 3f, 46), MouseDefaultCursorShape = CursorShape.PointingHand, ToggleMode = false }; b.AddThemeFontOverride("font", Ui.WinFace); b.AddThemeFontSizeOverride("font_size", 16);
            foreach (var (state, bg, ink) in new[] { ("normal", Look.Bg, Look.Soft), ("hover", Look.CellHover, Look.Text), ("pressed", Look.Band, Look.Text), ("hover_pressed", Look.Band, Look.Text) }) { b.AddThemeStyleboxOverride(state, Look.Box(bg, Look.Line, 0, 1, 1, 0)); b.AddThemeColorOverride(state == "normal" ? "font_color" : "font_" + state + "_color", ink); } b.Pressed += press; keys.AddChild(b); _buttons[text] = b;
        }
        Control Framed(Control inside) { var p = new PanelContainer { MouseFilter = MouseFilterEnum.Stop }; p.AddThemeStyleboxOverride("panel", Look.Box(Look.Bg, Look.Line, 1, 1, 1, 1)); p.AddChild(inside); return p; }
    }

    void Lists()
    {
        foreach (var r in _rows)
        {
            var s = _view.Ship(r.Ship); float hull = s == null ? 0 : s.Hull / (float)s.Class.HullMilli, shield = s == null || s.Class.ShieldMilli == 0 ? 0 : s.Shield / (float)s.Class.ShieldMilli; string doing = s == null ? "Lost" : Doing(s); bool chosen = _chosen.Contains(r.Ship);
            if (r.Hull != hull || r.Shield != shield || r.Doing != doing || r.Chosen != chosen) { r.Hull = hull; r.Shield = shield; r.Doing = doing; r.Chosen = chosen; r.QueueRedraw(); }
        }
        var one = _chosen.Count > 0 ? _view.Ship(_chosen[0]) : null; _panel.Visible = one != null; if (one != null)
        {
            Set(_name, _chosen.Count == 1 ? one.Class.Name : $"{_chosen.Count} ships"); Set(_state, _chosen.Count == 1 ? $"Hull {one.Hull / 1000}/{one.Class.HullMilli / 1000}  Shield {one.Shield / 1000}/{one.Class.ShieldMilli / 1000}" : Doing(one)); var parts = Systems(one); if (!parts.SequenceEqual(_marks.Parts)) { _marks.Parts = parts; _marks.QueueRedraw(); }
            string how = $"{one.Behaviour}\n{TacticalLook.KeyLabel(Key.V)}"; if (_buttons["Defensive"].Text != how) _buttons["Defensive"].Text = how; if (_backs != _backing) { _backs = _backing; _buttons["Back up"].AddThemeColorOverride("font_color", _backing ? Ui.You : Look.Soft); }
        }
        string help = _backing ? "Click where it should back up to. Its bow stays where it looks." : !_begun ? $"Right click where the {Named()} should go. The space bar starts the battle." : ""; if (_help.Text != help) _help.Text = help;
        static void Set(Label l, string t) { if (l.Text != t) l.Text = t; }
    }
    bool _backs;
    string Named() => _chosen.Count == 1 ? _log.Ships[_chosen[0]].Class : "ships";

    static (string, int)[] Systems(Rules.ShipView s)
    {
        int Of(Rules.SpaceSystem w) => s.Systems[(int)w]; int State(int hits, bool gone) => gone ? 2 : hits > 0 ? 1 : 0; int left = s.Guns.Sum(g => g.ShellsLeft);
        return [("Shield", State(Of(Rules.SpaceSystem.ShieldGen), s.Shield == 0)), ("Guns", State(Of(Rules.SpaceSystem.Weapons), left == 0)), ("Engines", State(Of(Rules.SpaceSystem.Engines), (s.State & 4) != 0)), ("Jump", State(Of(Rules.SpaceSystem.Jump), false))];
    }

    /// <summary>What a ship is doing, in one line.</summary>
    string Doing(Rules.ShipView s)
    {
        if ((s.State & 4) != 0) return "Engines shot out"; var o = OrderOf(s.Id); var plan = PlanOf(s.Id); if (s.WaitsFor != null && !_newest.ContainsKey(s.Id)) return "Waiting for room"; string left = plan == null ? "" : $", {Math.Max(0, (plan.Arrive - _view.Tick) / 10)} s"; if (s.WayAhead.Length > 0) left = "";
        return o?.Kind switch
        {
            Rules.SpaceOrderKind.Move => "Moving" + left, Rules.SpaceOrderKind.Back => "Backing up" + left, Rules.SpaceOrderKind.Attack => "Attacking the " + _log.Ships[o.Target].Class, Rules.SpaceOrderKind.Escort => "Escorting the " + _log.Ships[o.Target].Class,
            _ => s.Motion.Speed == 0 ? "Holding its place" : "Stopping",
        };
    }

    // ---------------------------------------------------------------- words over the field

    void Write(Overlay on)
    {
        foreach (var (at, text, ink, middle) in _texts) Words(at, text, ink, middle);
        if (_left && _drawn && _grip == Grip.Box) { var r = new Rect2(_pressed, _mouse - _pressed).Abs(); on.DrawRect(r, new Color(Ui.You, 0.10f)); on.DrawRect(r, new Color(Ui.You, 0.9f), false, 1); }
        if (_no.Text != null && _real < _no.Until) Words(_no.At + new Vector2(18, -8), _no.Text, Orange, false);
        void Words(Vector2 at, string text, Color ink, bool middle)
        {
            var f = Ui.WinFace; if (middle) at.X -= f.GetStringSize(text, HorizontalAlignment.Left, -1, 16).X / 2; at = at.Round(); on.DrawStringOutline(f, at, text, HorizontalAlignment.Left, -1, 16, 4, new Color(0, 0.01f, 0.02f, 0.75f * ink.A)); on.DrawString(f, at, text, HorizontalAlignment.Left, -1, 16, ink);
        }
    }
}
