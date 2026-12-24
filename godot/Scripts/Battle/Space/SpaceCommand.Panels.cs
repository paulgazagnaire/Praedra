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

    /// <summary>The ship from above with its bow up, and one mark for each thing the rules can break, amber when it is damaged (check O6): the guns of each side, with how far they have reloaded, and beside it shield, engines and jump drive.</summary>
    sealed partial class SystemMarks : Control
    {
        public (string Name, int State)[] Parts = []; // 0 whole, 1 damaged, 2 gone
        public Vector2[] Hull = []; public (Rules.GunArc Arc, Rules.GunKind Gun, float Left, float Ready, bool Aims)[] Guns = [];
        const float Long = 58, Bar = 44; static readonly Vector2 Mid = new(66, 52);
        public override void _Draw()
        {
            if (Hull.Length > 2) { DrawColoredPolygon(Hull.Select(p => Mid + p * Long).ToArray(), Look.Band); DrawPolyline(Hull.Append(Hull[0]).Select(p => Mid + p * Long).ToArray(), Look.Accent, 1, true); }
            var side = Hull.Length > 2 ? Hull.Max(p => p.X) * Long : 10; var used = new int[4]; foreach (var (arc, gun, left, ready, aims) in Guns)
            {
                int n = used[(int)arc]++; float wide = gun == Rules.GunKind.Heavy ? 4 : gun == Rules.GunKind.Pulse ? 3 : 2; var (away, along, from) = arc switch { Rules.GunArc.Bow => (Vector2.Up, Vector2.Right, Long / 2), Rules.GunArc.Stern => (Vector2.Down, Vector2.Right, Long / 2), Rules.GunArc.Port => (Vector2.Left, Vector2.Down, side), _ => (Vector2.Right, Vector2.Down, side) };
                var mid = Mid + away * (from + 7 + n * 7); Line(1, Look.AccentDeep); if (left < 1) { var gone = left <= 0 ? Ui.Danger : Ui.Warn; Line(1, gone); Line(left, Look.AccentDeep); } Line(left * ready, aims ? Ui.You : Look.Accent);
                void Line(float share, Color ink) { if (share > 0.01f) DrawLine(mid - along * (Bar / 2 * share), mid + along * (Bar / 2 * share), ink, wide); }
            }
            float y = 8; foreach (var (name, state) in Parts) { DrawRect(new Rect2(140, y, 116, 24), Look.Band); DrawRect(new Rect2(140.5f, y + 0.5f, 115, 23), state == 0 ? Look.Line : state == 1 ? Ui.Warn : Ui.Danger, false, 1); DrawString(Ui.WinFace, new Vector2(150, y + 17), name, HorizontalAlignment.Left, -1, 16, state == 0 ? Look.Muted : state == 1 ? Ui.Warn : Ui.Danger); y += 30; }
        }
    }

    /// <summary>What the field shows (check O7): three switches.</summary>
    bool _sights = true, _circles = true, _ways = true;

    void Panels()
    {
        var list = new VBoxContainer { MouseFilter = MouseFilterEnum.Stop }; list.AddThemeConstantOverride("separation", 0); _list = Framed(list); AddChild(_list); int n = 0;
        foreach (var s in Own())
        {
            int id = s.Id; var row = new ShipRow { Ship = id, Number = (++n).ToString(), Title = s.Class.Name, Pressed = shift => Choose([id], shift), Twice = () => { Choose([id]); Follow(); } }; _rows.Add(row); list.AddChild(row);
        }
        _list.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft); _list.OffsetLeft = 16; _list.OffsetRight = 16 + ListWide + 2; _list.OffsetTop = -16 - n * Row - 2; _list.OffsetBottom = -16;

        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(PanelWide, 0) }; box.AddThemeConstantOverride("separation", 0); _panel = Framed(box); AddChild(_panel);
        var head = new MarginContainer(); head.AddThemeConstantOverride("margin_left", 12); head.AddThemeConstantOverride("margin_top", 6); var words = new VBoxContainer(); words.AddThemeConstantOverride("separation", 0); words.AddChild(_name = Look.Words("", 24, Look.Text)); words.AddChild(_state = Look.Words("", 16, Look.Muted)); head.AddChild(words); box.AddChild(head);
        box.AddChild(_marks = new SystemMarks { CustomMinimumSize = new Vector2(PanelWide, 104), MouseFilter = MouseFilterEnum.Ignore });
        var keys = new HBoxContainer(); keys.AddThemeConstantOverride("separation", 0); box.AddChild(keys);
        Order("Stop", Key.X, () => Give(_chosen.Select(Rules.SpaceOrder.Stop).ToArray())); Order("Back up", Key.B, () => _backing = !_backing); Order("Defensive", Key.V, Behave);
        var shows = new HBoxContainer(); shows.AddThemeConstantOverride("separation", 0); box.AddChild(shows); Switch("Sight", () => _sights = !_sights, () => _sights); Switch("Guns", () => _circles = !_circles, () => _circles); Switch("Ways", () => _ways = !_ways, () => _ways);
        _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); _panel.OffsetRight = -16; _panel.OffsetLeft = -16 - PanelWide - 2; _panel.OffsetBottom = -16; _panel.OffsetTop = -16 - 250;

        AddChild(_help = Look.Words("", 16, Look.Text)); _help.HorizontalAlignment = HorizontalAlignment.Center; _help.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); _help.OffsetTop = 20; _help.OffsetBottom = 44;

        void Switch(string text, Action press, Func<bool> on)
        {
            var b = new Button { Text = text, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(PanelWide / 3f, 28), MouseDefaultCursorShape = CursorShape.PointingHand }; b.AddThemeFontOverride("font", Ui.WinFace); b.AddThemeFontSizeOverride("font_size", 16); foreach (string state in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(state, Look.Box(state == "hover" ? Look.CellHover : Look.Bg, Look.Line, 0, 1, 1, 0));
            void Ink() { foreach (string c in new[] { "font_color", "font_hover_color", "font_pressed_color" }) b.AddThemeColorOverride(c, on() ? Look.Text : Look.Soft); b.Text = (on() ? "[x] " : "[ ] ") + text; } b.Pressed += () => { press(); Ink(); }; Ink(); shows.AddChild(b);
        }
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
            Set(_name, _chosen.Count == 1 ? one.Class.Name : $"{_chosen.Count} ships"); Set(_state, _chosen.Count == 1 ? $"Hull {one.Hull / 1000}/{one.Class.HullMilli / 1000}  Shield {one.Shield / 1000}/{one.Class.ShieldMilli / 1000}" : Doing(one)); var parts = Systems(one); var guns = Reloads(one); if (_marked != one.Id) { _marked = one.Id; _marks.Hull = SpaceOutline.Of(_s.Ships[one.Id].Kind, Transform3D.Identity, Vector3.Up).Select(p => new Vector2(p.X, p.Z) / _s.Ships[one.Id].Kind.Length).ToArray(); _marks.QueueRedraw(); } if (!parts.SequenceEqual(_marks.Parts) || !guns.SequenceEqual(_marks.Guns)) { _marks.Parts = parts; _marks.Guns = guns; _marks.QueueRedraw(); }
            string how = $"{one.Behaviour}\n{TacticalLook.KeyLabel(Key.V)}"; if (_buttons["Defensive"].Text != how) _buttons["Defensive"].Text = how; if (_backs != _backing) { _backs = _backing; _buttons["Back up"].AddThemeColorOverride("font_color", _backing ? Ui.You : Look.Soft); }
        }
        string help = Help(); if (_help.Text != help) _help.Text = help;
        static void Set(Label l, string t) { if (l.Text != t) l.Text = t; }
    }
    /// <summary>What the buttons do here (check O8): in the order view, one line for what lies under the pointer.</summary>
    string Help()
    {
        if (_backing) return "Click where it should back up to. Its bow stays where it looks."; if (!_host.Paused || _overPanel) return ""; if (_grip is Grip.End or Grip.Point && _drawn) return "Let go where it should be."; if (_right && _drawn || _grip == Grip.Look && _drawn) return "Let go: it will look this way.";
        if (_chosen.Count == 0) return "Click one of your ships."; if (_under >= 0 && !Mine(_under)) return $"Right click: attack the {_log.Ships[_under].Class}."; if (_under >= 0 && !_chosen.Contains(_under)) return $"Click: choose the {_log.Ships[_under].Class}. Right click: escort it.";
        if (_under < 0) switch (Hold(_mouse).Grip) { case Grip.End: return "Drag: change where it goes."; case Grip.Look: return "Drag: which way it looks when it is there."; case Grip.Point: return "Drag: move this waypoint. Right click: take it away."; }
        return !_begun ? $"Right click where the {Named()} should go. The space bar starts the battle." : Input.IsKeyPressed(Key.Shift) ? "Right click: one more waypoint." : "Right click: go there. With Shift: one more waypoint. The space bar goes on.";
    }
    bool _backs;
    string Named() => _chosen.Count == 1 ? _log.Ships[_chosen[0]].Class : "ships";

    int _marked = -1;
    static (string, int)[] Systems(Rules.ShipView s)
    {
        int Of(Rules.SpaceSystem w) => s.Systems[(int)w]; int State(int hits, bool gone) => gone ? 2 : hits > 0 ? 1 : 0;
        return [("Shield", State(Of(Rules.SpaceSystem.ShieldGen), s.Shield == 0)), ("Engines", State(Of(Rules.SpaceSystem.Engines), (s.State & 4) != 0)), ("Jump drive", State(Of(Rules.SpaceSystem.Jump), false))];
    }

    /// <summary>For every battery the share of its shells that is left and how near the next shot is. A side's guns fire one after the other, so its bar fills and empties with every turn.</summary>
    (Rules.GunArc, Rules.GunKind, float, float, bool)[] Reloads(Rules.ShipView s) => s.Guns.Select((g, i) =>
    {
        var b = s.Class.Batteries[i]; float turn = b.ReloadTicks / (float)Math.Max(1, b.Turns.Length), wait = g.NextTurn < 0 ? 0 : (g.NextTurn - _view.Tick) / turn; return (g.Arc, g.Gun, b.Shells == 0 ? 0 : g.ShellsLeft / (float)b.Shells, MathF.Round(Math.Clamp(1 - wait, 0, 1) * 22) / 22, g.Target >= 0);
    }).ToArray();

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
