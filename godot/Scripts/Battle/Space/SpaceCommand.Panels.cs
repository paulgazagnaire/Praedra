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
    const int Row = 62, ListWide = 344, PanelWide = 348, Letters = 24; // at 810 high: nothing that is written is smaller than a sixtieth of the picture
    Control _list, _panel; Button _question; PanelContainer _strip; Label _help; readonly List<ShipRow> _rows = new(); Label _name, _health, _state; readonly Dictionary<string, Button> _buttons = new(); SystemMarks _marks;

    /// <summary>One ship in the list: its number, its name, hull and shield, what it is doing.</summary>
    sealed partial class ShipRow : Control
    {
        public int Ship; public string Number, Title, Doing; public float Hull, Shield; public bool Chosen, Over; public Action<bool> Pressed; public Action Twice;
        public override void _Ready() { CustomMinimumSize = new Vector2(ListWide, Row); MouseEntered += () => { Over = true; QueueRedraw(); }; MouseExited += () => { Over = false; QueueRedraw(); }; MouseDefaultCursorShape = CursorShape.PointingHand; }
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } b) { if (b.DoubleClick) Twice?.Invoke(); else Pressed?.Invoke(b.ShiftPressed); AcceptEvent(); } }
        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Chosen ? Look.Band : Over ? Look.CellHover : Look.Bg); DrawRect(new Rect2(0, Size.Y - 1, Size.X, 1), Look.Line); if (Chosen) DrawRect(new Rect2(0, 0, 2, Size.Y - 1), Ui.You);
            DrawString(Ui.WinFace, new Vector2(12, 26), Number, HorizontalAlignment.Left, -1, Letters, Look.Muted); DrawString(Ui.WinFace, new Vector2(34, 26), Title, HorizontalAlignment.Left, -1, Letters, Chosen ? Look.Text : Look.Muted); DrawString(Ui.WinFace, new Vector2(34, 51), Doing, HorizontalAlignment.Left, Size.X - 40, Letters, Look.Muted);
            float x = Size.X - 122; DrawRect(new Rect2(x, 12, 110, 6), Look.AccentDeep); DrawRect(new Rect2(x, 12, 110 * Hull, 6), Hull < 1 / 3f ? Ui.Danger : Hull < 2 / 3f ? Ui.Warn : Look.Accent); DrawRect(new Rect2(x, 21, 110, 3), Look.Line); DrawRect(new Rect2(x, 21, 110 * Shield, 3), Ui.You);
        }
    }

    /// <summary>The ship from above with its bow up, and one mark for each thing the rules can break, amber when it is damaged (check O6): the guns of each side, with how far they have reloaded, and beside it shield, engines and jump drive.</summary>
    sealed partial class SystemMarks : Control
    {
        public (string Name, int State)[] Parts = []; // 0 whole, 1 damaged, 2 gone
        public Vector2[] Hull = []; public (Rules.GunArc Arc, Rules.GunKind Gun, float Left, float Ready, bool Aims)[] Guns = [];
        /// <summary>The lamp under this place, or nothing: then it is the little ship with its guns.</summary>
        public string PartAt(Vector2 p) => p.X < 176 ? null : Parts.ElementAtOrDefault((int)((p.Y - 4) / 37)).Name;
        const float Long = 70, Bar = 54; static readonly Vector2 Mid = new(84, 60);
        public override void _Draw()
        {
            if (Hull.Length > 2) { DrawColoredPolygon(Hull.Select(p => Mid + p * Long).ToArray(), Look.Band); DrawPolyline(Hull.Append(Hull[0]).Select(p => Mid + p * Long).ToArray(), Look.Accent, 1, true); }
            var side = Hull.Length > 2 ? Hull.Max(p => p.X) * Long : 10; var used = new int[4]; foreach (var (arc, gun, left, ready, aims) in Guns)
            {
                int n = used[(int)arc]++; float wide = gun == Rules.GunKind.Heavy ? 4 : gun == Rules.GunKind.Pulse ? 3 : 2; var (away, along, from) = arc switch { Rules.GunArc.Bow => (Vector2.Up, Vector2.Right, Long / 2), Rules.GunArc.Stern => (Vector2.Down, Vector2.Right, Long / 2), Rules.GunArc.Port => (Vector2.Left, Vector2.Down, side), _ => (Vector2.Right, Vector2.Down, side) };
                var mid = Mid + away * (from + 7 + n * 7); Line(1, Look.AccentDeep); if (left < 1) { var gone = left <= 0 ? Ui.Danger : Ui.Warn; Line(1, gone); Line(left, Look.AccentDeep); } Line(left * ready, aims ? Ui.You : Look.Accent);
                void Line(float share, Color ink) { if (share > 0.01f) DrawLine(mid - along * (Bar / 2 * share), mid + along * (Bar / 2 * share), ink, wide); }
            }
            float y = 4; foreach (var (name, state) in Parts) { var lamp = state == 0 ? Look.AccentDeep : state == 1 ? Ui.Warn : Ui.Danger; DrawRect(new Rect2(188, y + 11, 10, 10), lamp); DrawString(Ui.WinFace, new Vector2(208, y + 24), name, HorizontalAlignment.Left, -1, Letters, state == 0 ? Look.Muted : lamp); y += 37; } // a word with a lamp: nothing to press
        }
    }

    /// <summary>A switch in the game's look: a square with a thin line, a tick in it when it is on.</summary>
    sealed partial class Tick : Control
    {
        public string Text; public Func<bool> On; public Action Press; bool _over;
        public override void _Ready() { MouseDefaultCursorShape = CursorShape.PointingHand; MouseEntered += () => { _over = true; QueueRedraw(); }; MouseExited += () => { _over = false; QueueRedraw(); }; }
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) { Press(); QueueRedraw(); AcceptEvent(); } }
        public override void _Draw()
        {
            if (_over) DrawRect(new Rect2(Vector2.Zero, Size), Look.CellHover); DrawRect(new Rect2(0, 0, Size.X, 1), Look.Line); var ink = On() ? Look.Text : Look.Muted; DrawRect(new Rect2(12.5f, 11.5f, 15, 15), Look.Muted, false, 1);
            if (On()) DrawPolyline([new Vector2(15.5f, 19), new Vector2(19, 22.5f), new Vector2(25, 15)], new Color("bababa"), 2); DrawString(Ui.WinFace, new Vector2(36, 27), Text, HorizontalAlignment.Left, -1, Letters, ink);
        }
    }

    /// <summary>What the field shows (check O7): three switches.</summary>
    bool _sights = true, _circles = true, _ways = true;
    /// <summary>For the check: the field without a single line.</summary>
    public void Bare() => _sights = _circles = _ways = false;

    void Panels()
    {
        var list = new VBoxContainer { MouseFilter = MouseFilterEnum.Stop }; list.AddThemeConstantOverride("separation", 0); _list = Framed(list); AddChild(_list); int n = 0;
        foreach (var s in Own())
        {
            int id = s.Id; var row = new ShipRow { Ship = id, Number = (++n).ToString(), Title = s.Class.Name, Pressed = shift => { Restores(true); Choose([id], shift); }, Twice = () => { Choose([id]); Follow(); } }; _rows.Add(row); list.AddChild(row);
        }
        _list.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft); _list.OffsetLeft = 16; _list.OffsetRight = 16 + ListWide + 2; _list.OffsetTop = -16 - n * Row - 2; _list.OffsetBottom = -16;

        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(PanelWide, 0) }; box.AddThemeConstantOverride("separation", 0); _panel = Framed(box); AddChild(_panel);
        var head = new MarginContainer(); foreach (string side in new[] { "left", "right" }) head.AddThemeConstantOverride("margin_" + side, 12); head.AddThemeConstantOverride("margin_top", 6); var words = new VBoxContainer(); words.AddThemeConstantOverride("separation", 0); var first = new HBoxContainer(); first.AddChild(_name = Look.Words("", 32, Look.Text)); _name.SizeFlagsHorizontal = SizeFlags.ExpandFill; first.AddChild(_health = Look.Words("", Letters, Look.Muted)); words.AddChild(first); words.AddChild(_state = Look.Words("", Letters, Look.Muted)); head.AddChild(words); box.AddChild(head);
        box.AddChild(_marks = new SystemMarks { CustomMinimumSize = new Vector2(PanelWide, 122), MouseFilter = MouseFilterEnum.Ignore });
        var keys = new HBoxContainer(); keys.AddThemeConstantOverride("separation", 4); var room2 = new MarginContainer(); foreach (string side in new[] { "left", "right", "bottom" }) room2.AddThemeConstantOverride("margin_" + side, 8); room2.AddChild(keys); box.AddChild(room2);
        Order("Stop", 54, Key.X, () => Give(_chosen.Select(Rules.SpaceOrder.Stop).ToArray())); Order("Back up", 78, Key.B, () => _backing = !_backing); Order("Defensive", 110, Key.V, Behave); Order("Retreat", 78, Key.R, () => Retreat(Input.IsKeyPressed(Key.Shift)));
        var shows = new HBoxContainer(); shows.AddThemeConstantOverride("separation", 0); box.AddChild(shows); Switch("Sight", () => _sights = !_sights, () => _sights); Switch("Guns", () => _circles = !_circles, () => _circles); Switch("Ways", () => _ways = !_ways, () => _ways);
        _panel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); _panel.OffsetRight = -16; _panel.OffsetLeft = -16 - PanelWide - 2; _panel.OffsetBottom = -16; _panel.OffsetTop = -16 - 306;

        AddChild(_strip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore }); _strip.AddThemeStyleboxOverride("panel", Look.Box(new Color(Look.Bg, 0.88f), Look.Line, 1, 1, 1, 1)); var room = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }; room.AddThemeConstantOverride("margin_left", 16); room.AddThemeConstantOverride("margin_right", 16); room.AddThemeConstantOverride("margin_top", 6); room.AddThemeConstantOverride("margin_bottom", 6); room.AddChild(_help = Look.Words("", Letters, Look.Text)); _strip.AddChild(room);
        AddChild(_question = SpaceHelp.Square("?", ToggleControls)); _question.TooltipText = "Controls, and the way out"; _question.AddThemeStyleboxOverride("normal", Look.Box(Look.Bg, Look.Line, 1, 1, 1, 1)); _question.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight); _question.OffsetLeft = -16 - 52; _question.OffsetRight = -16; _question.OffsetTop = 16; _question.OffsetBottom = 16 + 52;
        Resized += Fit; Fit();

        void Switch(string text, Action press, Func<bool> on)
        {
            var t = new Tick { Text = text, On = on, Press = press, CustomMinimumSize = new Vector2(PanelWide / 3f, 38) }; shows.AddChild(t); _ticks.Add(t);
        }
        void Order(string text, float wide, Key key, Action press)
        {
            var b = new Button { Text = text + "\n" + TacticalLook.KeyLabel(key), FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(wide, 60), ClipText = true, MouseDefaultCursorShape = CursorShape.PointingHand }; b.AddThemeConstantOverride("line_spacing", -2); b.AddThemeFontOverride("font", Ui.WinFace); b.AddThemeFontSizeOverride("font_size", Letters);
            Lit(b, false); b.Pressed += press; keys.AddChild(b); _buttons[text] = b;
        }
        Control Framed(Control inside) { var p = new PanelContainer { MouseFilter = MouseFilterEnum.Stop }; p.AddThemeStyleboxOverride("panel", Look.Box(Look.Bg, Look.Line, 1, 1, 1, 1)); p.AddChild(inside); return p; }
    }

    /// <summary>A square button as in the other windows; lit: in blue, because this is what is on.</summary>
    static void Lit(Button b, bool lit)
    {
        foreach (var (state, bg, ink, edge) in new[] { ("normal", Look.ButtonFill, Look.Muted, Look.Soft), ("hover", Look.Line, Look.Text, Look.Muted), ("pressed", Look.Band, Look.Text, Look.Text), ("hover_pressed", Look.Band, Look.Text, Look.Text) }) { b.AddThemeStyleboxOverride(state, Look.Box(bg, lit ? Ui.You : edge, 1, 1, 1, 1)); b.AddThemeColorOverride(state == "normal" ? "font_color" : "font_" + state + "_color", lit ? Ui.You : ink); }
    }

    /// <summary>Everything written grows with the height of the picture, so that it stays as large as on 810 points.</summary>
    void Fit() { float k = Tall; _list.PivotOffset = new Vector2(0, _list.Size.Y); _panel.PivotOffset = _panel.Size; _question.PivotOffset = new Vector2(_question.Size.X, 0); _list.Scale = _panel.Scale = _strip.Scale = _question.Scale = Vector2.One * k; var w = GetWindow().Size; _s.Readable(73f * w.Y / w.X, Open, BarRoom); } // 73: letters are 0.44 of a name's line, a sixtieth of the picture's height at least
    float Tall => Math.Max(0.5f, GetViewportRect().Size.Y / 810);

    void Lists()
    {
        foreach (var r in _rows)
        {
            var s = _view.Ship(r.Ship); float hull = s == null ? 0 : s.Hull / (float)s.Class.HullMilli, shield = s == null || s.Class.ShieldMilli == 0 ? 0 : s.Shield / (float)s.Class.ShieldMilli; string doing = s != null ? Doing(s) : _away.Contains(r.Ship) ? "Got away" : "Lost"; if (s == null && _away.Contains(r.Ship)) (hull, shield) = (r.Hull, r.Shield); bool chosen = _chosen.Contains(r.Ship);
            if (r.Hull != hull || r.Shield != shield || r.Doing != doing || r.Chosen != chosen) { r.Hull = hull; r.Shield = shield; r.Doing = doing; r.Chosen = chosen; r.QueueRedraw(); }
        }
        var one = _chosen.Count > 0 ? _view.Ship(_chosen[0]) : null; _panel.Visible = one != null && !Over && _page == null && !Opening; _list.Visible = !Over && _page == null && !Opening; _question.Visible = !Over && !Opening; if (one != null)
        {
            Set(_name, _chosen.Count == 1 ? one.Class.Name : $"{_chosen.Count} ships"); Set(_health, _chosen.Count == 1 ? $"Hull {one.Hull / 1000}/{one.Class.HullMilli / 1000}" : ""); Set(_state, _chosen.Count == 1 ? ShieldWords(one) : Doing(one)); var parts = Systems(one); var guns = Reloads(one); if (_marked != one.Id) { _marked = one.Id; _marks.Hull = SpaceOutline.Of(_s.Ships[one.Id].Kind, Transform3D.Identity, Vector3.Up * 1e5f).Select(p => new Vector2(p.X, p.Z) / _s.Ships[one.Id].Kind.Length).ToArray(); _marks.QueueRedraw(); } if (!parts.SequenceEqual(_marks.Parts) || !guns.SequenceEqual(_marks.Guns)) { _marks.Parts = parts; _marks.Guns = guns; _marks.QueueRedraw(); }
            string how = $"{BehaviourOf(one)}\n{TacticalLook.KeyLabel(Key.V)}"; if (_buttons["Defensive"].Text != how) _buttons["Defensive"].Text = how; bool backs = _backing || OrderOf(one.Id)?.Kind == Rules.SpaceOrderKind.Back; if (_backs != backs) Lit(_buttons["Back up"], _backs = backs); bool leaves = Retreats(one.Id), can = _chosen.Any(i => _view.Ship(i) is { CannotLeave: null }); if (_leavesNow != (leaves, can)) { _leavesNow = (leaves, can); Lit(_buttons["Retreat"], leaves); _buttons["Retreat"].Modulate = new Color(1, 1, 1, can ? 1 : 0.45f); }
        }
        string help = Help(); bool fresh = _help.Text != help; if (fresh) { _help.Text = help; _strip.Size = Vector2.Zero; } _strip.Visible = help != ""; Under();
        // between the list and the panel; when there is no room for one line, it takes two
        void Under()
        {
            float k = Tall, from = 16 + (ListWide + 2) * k + 12, to = Size.X - 16 - (PanelWide + 2) * k - 12, most = (to - from) / k - 34, wide = Ui.WinFace.GetStringSize(help, HorizontalAlignment.Left, -1, Letters).X; var mode = wide > most ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
            // above the marks that stand at the lower edge; it comes down again when no mark is near, or with the next line
            float Step()
            {
                float up = 0, high = _strip.Size.Y * k, wide1 = _strip.Size.X * k; Rect2 At(float by) => new((from + to - wide1) / 2, Size.Y - 16 - high - by, wide1, high); for (int i = 0; i < 6; i++) { var place = At(up).Grow(6 * k); float top = _edge.Where(e => e.Box.Intersects(place)).Select(e => e.Box.Position.Y).DefaultIfEmpty(-1).Min(); if (top < 0) break; up = Size.Y - 16 - top + 6.5f * k; }
                if (up < _lift && !fresh && _edge.Any(e => e.Box.Intersects(At(0).Grow(40 * k)))) up = _lift; return _lift = fresh || up > _lift ? up : Mathf.MoveToward(_lift, up, (float)GetProcessDeltaTime() * 300 * k);
            }
            if (_help.AutowrapMode != mode) { _help.AutowrapMode = mode; _strip.Size = Vector2.Zero; } _help.CustomMinimumSize = new Vector2(wide > most ? Math.Min(most, wide * 0.56f + 40) : 0, 0); _help.HorizontalAlignment = HorizontalAlignment.Center; int lines = wide > most ? (int)Math.Ceiling(wide / _help.CustomMinimumSize.X) : 1; bool same = lines == _lines; _lines = lines; // a label knows only in the next picture how high its new line makes it
            var place = _strip.GetGlobalRect(); bool covers = _s.Ships.Any(q => q.Node.Visible && Ring(q) is var (mid, r) && mid.DistanceTo(mid.Clamp(place.Position, place.End)) < r); _stripLit = Mathf.MoveToward(_stripLit, covers ? 1 / 3f : 1, (float)GetProcessDeltaTime() * 4); _strip.Modulate = new Color(1, 1, 1, same ? _stripLit : 0); _strip.Size = _strip.GetCombinedMinimumSize(); _strip.Position = new Vector2((from + to - _strip.Size.X * k) / 2, Size.Y - 16 - _strip.Size.Y * k - Step()).Round(); float high = Math.Max(_helpPlace.Size.Y, _strip.Size.Y * k); _helpPlace = new Rect2(from, Size.Y - 16 - high, to - from, high); (HelpStands, _helpWas) = (_helpWas == _strip.GetGlobalRect(), _strip.GetGlobalRect());
        }
        static void Set(Label l, string t) { if (l.Text != t) l.Text = t; }
    }
    /// <summary>What the buttons do here (check O8): in the order view, one line for what lies under the pointer.</summary>
    const string Tap = "Two-finger tap (or right click)";
    /// <summary>Where the help line stands as a rule: the camera keeps the ships it shows out of it.</summary>
    public string Helps => _strip.Visible ? _help.Text : ""; /// <summary>For the checks: where that line stands and in how many lines, where list and panel stand, and what the panel says of the shield, with the room that is left beside it.</summary>
    /// <summary>For the checks: the line of help stands where it stood in the picture before. What is written on the field makes way for it one picture later.</summary>
    public bool HelpStands { get; private set; } Rect2 _helpWas;
    public Rect2 HelpBox => _strip.GetGlobalRect(); public int HelpLines => _help.GetLineCount(); public Rect2 ListBox => _list.GetGlobalRect(); public Rect2 PanelBox => _panel.GetGlobalRect(); public string ShieldSays => _state.Text; public float ShieldRoom => PanelWide - 24 - _state.GetMinimumSize().X;
    Rect2 _helpPlace; int _lines = 1; float _stripLit = 1, _lift; // _lift: how far the line has stepped up
    /// <summary>The circle a ship stands in, in the picture: its middle and how far it reaches.</summary>
    (Vector2 Mid, float R) Ring(SpaceShip s) => (Screen(s.Node.Position), s.Kind.Length * RingWide / Pixel() * Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)));
    bool _ordered; // the player has given an order in this battle
    /// <summary>What the player has done himself, over all battles since the game was started. A line that tells him how goes for good once he has done it three times (57-played-by-hand, point 8); what a line says about the battle stays.</summary>
    static readonly Dictionary<string, int> _done = new(StringComparer.Ordinal); const int Knows = 3;
    static void Did(string what) => _done[what] = _done.GetValueOrDefault(what) + 1;
    static string How(string what, string line) => _done.GetValueOrDefault(what) < Knows ? line : "";
    string Help()
    {
        if (Over || _page != null || _wreck >= 0 && !_overPanel && _edgeOver < 0) return ""; if (Opening) return "Any key or click: to your ships."; if (_real < _contactUntil - Waits + WaitsFirst && _host.Paused) return _contactWords; if (_edgeOver >= 0 && !_overPanel) return OnMark(); if (_backing) return How("back", "Tap where it should back up to. It flies there stern first."); if (_overPanel) return OnPanel();
        if (_chosen.Count > 0 && !_view.Ships.Any(v => Mine(v.Id) && InPicture(v.Id))) return $"None of your ships is in the picture. {TacticalLook.KeyLabel(Key.F)}: to the {Named()}. {TacticalLook.KeyLabel(Key.H)}: the whole field.";
        if (_under >= 0 && !Mine(_under) && _grip == Grip.None && _view.Ship(_under) is { } foe) return OnEnemy(foe);
        if (Faster() is { } line) return line; if (_real < _leftUntil && !_eye.Follows) return $"{TacticalLook.KeyLabel(Key.F)}: the camera follows the {Named()}.";
        // until he has given one order in this battle it says how, wherever the pointer lies (65-first-fight-without-fighters, C8); whoever has done it in battles before knows
        if (!_ordered && _done.GetValueOrDefault("move") + _done.GetValueOrDefault("attack") < Knows && (_under < 0 || _chosen.Contains(_under)) && _grip == Grip.None && !_right) return (_chosen.Count == 0 ? $"Click one of your ships, then two-finger tap (or right click) where it should go. " : $"{Tap}: the {Named()} {(_chosen.Count == 1 ? "goes" : "go")} there. ") + (!_begun ? "The space bar starts the battle." : _host.Paused ? "The space bar goes on." : "The space bar stops the battle.");
        if (!_host.Paused) return _real < _hintUntil && !_right ? How("hold", "Press with two fingers and hold to see the way first.") : "";
        if (_grip is Grip.End or Grip.Point && _drawn) return How("end", "Let go where it should be."); if (_right && _drawn || _grip == Grip.Look && _drawn) return How("look", "Let go: it will look this way.");
        if (_real < _contactUntil) return _contactWords; if (_chosen.Count == 0) return How("choose", "Click one of your ships."); if (_under >= 0 && !_chosen.Contains(_under)) return (How("choose", $"Click: choose the {_log.Ships[_under].Class}. ") + How("escort", $"{Tap}: escort it.")).Trim();
        if (_under < 0) switch (Hold(_mouse).Grip) { case Grip.End: return How("end", "Drag: change where it goes."); case Grip.Look: return How("look", "Drag: which way it looks when it is there."); case Grip.Point: return How("point", $"Drag: move this waypoint. {Tap}: take it away."); }
        if (Ground(_mouse).Length() > SpaceLook.FieldRadius) return $"The field ends here. The {Named()} {(_chosen.Count == 1 ? "goes" : "go")} as far as its edge."; if (!_begun) return (How("move", $"Tap with two fingers (or right click) where the {Named()} should go. ") + How("start", "The space bar starts the battle.")).Trim();
        return Input.IsKeyPressed(Key.Shift) ? How("more", $"{Tap}: one more waypoint.") : (How("move", $"{Tap}: go there. ") + How("more", "Shift: one more waypoint.")).Trim();
    }
    /// <summary>A ship that is sent after a faster one: said while its way is shown, and for a while after the order. rule: m7-space-battle §10.10</summary>
    string Faster()
    {
        var after = (_right ? _shown?.Ways.FirstOrDefault(w => w.TooSlow)?.Order : null) ?? _chosen.Where(s => _real - _sent.GetValueOrDefault(s, -99) < 8 && (_held.TryGetValue(s, out var w) ? w.TooSlow : _view.Ship(s)?.TooSlow == true)).Select(OrderOf).FirstOrDefault();
        return after == null ? null : $"The {_log.Ships[after.Target].Class} is faster. The {_log.Ships[after.Ship].Class} only reaches it when it comes near.";
    }
    /// <summary>
    /// An enemy under the pointer: hull and shield, then what it is good for, in one line (65-first-fight-without-fighters, C3), then how to attack it. When only ships with CIWS are chosen and it has armour, that comes instead: it is about the order he is about to give.
    /// rule: m7-space-battle §12.5, §12.10
    /// </summary>
    string OnEnemy(Rules.ShipView foe)
    {
        string how = $"{foe.Class.Name}: hull {Math.Max(1, foe.Hull * 100 / foe.Class.HullMilli)}%, {(foe.Class.ShieldMilli == 0 ? "no shield" : foe.Shield == 0 ? "shield down" : $"shield {Math.Max(1, foe.Shield * 100 / foe.Class.ShieldMilli)}%")}."; bool attacks = _chosen.Count > 0 && !_chosen.All(c => OrderOf(c) is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == foe.Id);
        if (Goes(foe.Id) is { } going) return $"{how} It is leaving{(float.IsNaN(going.Seconds) ? "" : $", gone in {(going.Sure ? "" : "about ")}{(going.Sure ? Mathf.CeilToInt(going.Seconds) : Mathf.RoundToInt(going.Seconds / 5) * 5)} s")}.{(attacks ? How("attack", " Two-finger tap: attack it.") : "")}";
        if (attacks && foe.Class.Armoured && _chosen.All(c => _view.Ship(c)?.Class.Small == true)) return how + (StaysOut(foe.Id) ? " It waits out of reach until the shield is down." : " Armour. CIWS only bites the engines, from behind.");
        string tap = attacks ? How("attack", " Two-finger tap: attack it.") : "";
        if (foe.Class.Small) return how + " It cannot break a shield." + (tap != "" ? tap : " It kills small ships that have lost theirs."); // no more than two lines on the player's own screen, and how to attack comes first
        return $"{how} {(_view.Ships.Count(s => s.Side == foe.Side && !s.Class.Small) == 1 ? "The only one here that can break a shield." : $"Its {(foe.Class.Batteries.Any(b => b.Gun == Rules.GunKind.Heavy) ? "heavy" : "pulse")} guns break shields.")}{tap}";
    }
    /// <summary>Whoever is chosen will not go in, or does not, while the shield of this one is up. The rules engine says so. rule: m7-space-battle §19.6</summary>
    bool StaysOut(int foe) => _shown?.Ways.Any(w => w.Waits && w.Order.Target == foe) == true || _chosen.Any(c => _view.Ship(c) is { Waits: true } && OrderOf(c)?.Target == foe);
    /// <summary>A mark at the edge is a ship: one click brings the camera there, a tap with two fingers gives the order it would give on the ship itself.</summary>
    string OnMark() => _view.Ship(_edgeOver) == null ? How("edge", _log.Deaths.Any(d => d.Ship == _edgeOver) ? "Click: go to the wreck." : $"Click: go to where the {_log.Ships[_edgeOver].Class} was seen last.") : (How("edge", $"Click: go to the {_log.Ships[_edgeOver].Class}. ") + (_chosen.Count == 0 || _chosen.Count == 1 && _chosen[0] == _edgeOver ? "" : Mine(_edgeOver) ? How("escort", "Two-finger tap: escort it.") : How("attack", "Two-finger tap: attack it."))).Trim();
    /// <summary>What lies under the pointer in the list or the panel, in one line: what it shows, what it does when it is pressed.</summary>
    string OnPanel()
    {
        foreach (var r in _rows) if (Over(r)) return $"Click: choose the {r.Title}. Double click: go there and follow it."; if (!_panel.Visible) return ""; foreach (var (name, b) in _buttons) if (Over(b)) return name switch
        {
            "Stop" => "Stop: it brakes and then holds its place.", "Retreat" => OnLeave(), "Back up" => "Back up: press, then tap where it should go. It flies there stern first. For a place behind it the bow stays where it looks now.",
            _ => $"{(BehaviourOf(_view.Ship(_chosen[0])) switch { Rules.SpaceBehaviour.Aggressive => "Aggressive: attacks the nearest enemy it sees.", Rules.SpaceBehaviour.Passive => "Passive: holds its fire.", _ => "Defensive: keeps its place and fires at everything in reach." })} Press to change.",
        };
        foreach (var t in _ticks) if (Over(t)) return t.Text switch { "Sight" => "The thin grey line: how far it sees. Behind rocks and in gas it sees nothing.", "Guns" => $"The circles: how far each of its guns reaches.{(_view.Ship(_chosen[0]) is { } s && s.Class.Batteries.Any(b => b.Gun == Rules.GunKind.Ciws) ? " CIWS cannot hurt a ship while its shield is up." : "")}", _ => "The lines: where your ships are going." };
        if (!Over(_marks)) return ""; var on = _marks.GetGlobalTransform().AffineInverse() * Pointer; return _marks.PartAt(on) switch
        {
            "Shield" => "Each hit on the shield generator takes a quarter off how fast the shield comes back. With four it is gone for good.", "Engines" => "Each hit on the engines takes a quarter off push and top speed. With four the ship drifts and can only turn.",
            _ => "The guns of each side. A bar fills while they load. Blue: they aim. Amber: some are shot out.",
        };
        bool Over(Control c) => c.GetGlobalRect().HasPoint(Pointer);
    }
    readonly List<Tick> _ticks = new();
    bool _backs; (bool, bool) _leavesNow = (false, true);
    string Named() => _chosen.Count == 1 ? _log.Ships[_chosen[0]].Class : "ships";

    int _marked = -1;
    /// <summary>The shield in the panel: how much there is, who holds it down, or in how many seconds it comes back if nothing hits the ship until then. That is what a rock is good for (review 56).</summary>
    string ShieldWords(Rules.ShipView s)
    {
        if (s.Shield > 0 || s.Class.ShieldMilli == 0) return $"Shield {s.Shield / 1000}/{s.Class.ShieldMilli / 1000}"; if (s.ShieldBackAt < 0) return "Shield gone"; var hits = _hits.GetValueOrDefault(s.Id)?.Where(h => _view.Tick - h.Tick < Pause).ToArray() ?? [];
        if (hits.Length > 0 && hits.All(h => h.Gun == Rules.GunKind.Ciws) && hits.Select(h => h.By).Where(b => b >= 0).Distinct().ToArray() is { Length: > 0 } by) return "Shield down, held by " + (by.Select(b => _log.Ships[b].Class).Distinct().Count() == 1 ? $"{(by.Length == 1 ? "the" : by.Length)} {_log.Ships[by[0]].Class}{(by.Length == 1 ? "" : "s")}" : $"{by.Length} ships");
        return hits.Any(h => _view.Tick - h.Tick <= 10) ? "Shield down" : $"Shield back in {Math.Max(1, (s.ShieldBackAt - _view.Tick + 9) / 10)} s"; // while hits keep coming nobody can say when
    }
    int Pause => _view.Data.Params is { VolleyFire: true } p ? p.ShieldPauseVolleyTicks : _view.Data.Params.ShieldPauseTicks; // ticks without a hit until a shield starts again
    /// <summary>What has hit each ship of late: when, whose shells they were (-1: nobody saw it) and from which gun. A shield that is down stays down for as long as CIWS dots keep meeting the ship, although they do nothing else to a big one (65-first-fight-without-fighters, C4).</summary>
    readonly Dictionary<int, List<(int Tick, int By, Rules.GunKind Gun)>> _hits = new();
    static (string, int)[] Systems(Rules.ShipView s)
    {
        int Of(Rules.SpaceSystem w) => s.Systems[(int)w]; int State(int hits, bool gone) => gone ? 2 : hits > 0 ? 1 : 0;
        return [("Shield", State(Of(Rules.SpaceSystem.ShieldGen), Of(Rules.SpaceSystem.ShieldGen) >= Rules.SpaceDamage.Broken)), ("Engines", State(Of(Rules.SpaceSystem.Engines), (s.State & 4) != 0))];
    }

    /// <summary>For every battery the share of its shells that is left and how near the next shot is. A side's guns fire one after the other, so its bar fills and empties with every turn.</summary>
    (Rules.GunArc, Rules.GunKind, float, float, bool)[] Reloads(Rules.ShipView s) => s.Guns.Select((g, i) =>
    {
        var b = s.Class.Batteries[i]; float turn = b.ReloadTicks / (float)Math.Max(1, b.Turns.Length), wait = g.NextTurn < 0 ? 0 : (g.NextTurn - _view.Tick) / turn; return (g.Arc, g.Gun, b.Shells == 0 ? 0 : g.ShellsLeft / (float)b.Shells, MathF.Round(Math.Clamp(1 - wait, 0, 1) * 22) / 22, g.Target >= 0);
    }).ToArray();

    readonly Dictionary<int, float> _waits = new(); const float WaitsLong = 5; // seconds a ship has to stand before the list says so: they step round one another all the time
    /// <summary>What a ship is doing, in one line.</summary>
    string Doing(Rules.ShipView s)
    {
        if ((s.State & 4) != 0) return "Engines shot out"; var o = OrderOf(s.Id); var plan = PlanOf(s.Id); if ((s.WaitsFor ?? s.MakesWayFor) is int by && !_newest.ContainsKey(s.Id)) { if (_waits.TryAdd(s.Id, _clock) || _clock - _waits[s.Id] < WaitsLong) { } else return s.WaitsFor == null ? "Making way for the " + _log.Ships[by].Class : by < 0 ? "Held up by a rock" : "Held up by the " + _log.Ships[by].Class; } else _waits.Remove(s.Id); if (o?.Kind == Rules.SpaceOrderKind.Retreat) return Goes(s.Id) is not { } going || float.IsNaN(going.Seconds) ? "Leaving" : going.Counts ? going.Words : $"Leaving, {Mathf.CeilToInt(going.Seconds)} s"; string left = plan == null ? "" : $", {Math.Max(0, (plan.Arrive - _view.Tick) / 10)} s"; if (s.WayAhead.Length > 0) left = "";
        return o?.Kind switch
        {
            Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Back when plan == null && !_newest.ContainsKey(s.Id) && !_awaits.Contains(s.Id) && !o.Points.IsEmpty && Rules.SpaceMath.Length(o.Points[^1].X - s.Motion.Xmm, o.Points[^1].Y - s.Motion.Ymm) < 200_000 => "Holding its place", // it is there and minds the enemy; the order only ends with the next one
            Rules.SpaceOrderKind.Move => "Moving" + left, Rules.SpaceOrderKind.Back => "Backing up" + left, Rules.SpaceOrderKind.Attack when s.Waits && !_newest.ContainsKey(s.Id) => "Waiting: its shield is up", Rules.SpaceOrderKind.Attack => "Attacking the " + _log.Ships[o.Target].Class + (_view.Ship(o.Target) is { } foe && foe.Hull < foe.Class.HullMilli ? $", {Math.Max(1, foe.Hull * 100 / foe.Class.HullMilli)}% left" : ""), Rules.SpaceOrderKind.Escort => "Escorting the " + _log.Ships[o.Target].Class,
            _ => s.Motion.Speed == 0 ? "Holding its place" : "Stopping",
        };
    }

    // ---------------------------------------------------------------- words over the field

    void Write(Overlay on)
    {
        if (!_ready) return; if (!Over && _page == null) { DrawHurt(on); DrawFighterWords(on); }
        foreach (var (at, text, ink, middle) in _texts) Words(at, text, ink, middle); foreach (var at in _turning) on.DrawArc(at, 8, _real * 7, _real * 7 + 4.4f, 20, Colors.White, 2, true); _turning.Clear();
        if (_left && _drawn && _grip == Grip.Box) { var r = new Rect2(_pressed, _mouse - _pressed).Abs(); on.DrawRect(r, new Color(Ui.You, 0.10f)); on.DrawRect(r, new Color(Ui.You, 0.9f), false, 1); }
        if (_no.Text != null && _real < _no.Until) Words(_no.At + new Vector2(18, -8), _no.Text, Orange, false);
        DrawEdge(on); WriteNews(on);
        void Words(Vector2 at, string text, Color ink, bool middle)
        {
            var f = Ui.WinFace; int size = Mathf.RoundToInt(Letters * Tall); if (middle) at.X -= f.GetStringSize(text, HorizontalAlignment.Left, -1, size).X / 2; at = at.Round(); on.DrawStringOutline(f, at, text, HorizontalAlignment.Left, -1, size, Mathf.RoundToInt(8 * Tall), new Color(0, 0.01f, 0.02f, 0.9f)); on.DrawString(f, at, text, HorizontalAlignment.Left, -1, size, ink);
        }
    }
}
