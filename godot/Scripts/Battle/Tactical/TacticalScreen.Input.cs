using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

// Picking and ordering (design brief, Orders; Paul's answers 2026-12-12): left click picks, Shift adds, a left drag boxes, a double click picks every
// ship of that class, Ctrl + a number keeps a group and the number picks it again. Right click orders: on an empty tile a move, on an enemy an
// attack (the engine refuses what it must), a right drag sets the arrival facing (the ghost shows the ship's outline and a bow chevron), Shift +
// right click adds a waypoint. While you defend in deployment, a right click places the picked ship in your zone.
public partial class TacticalScreen
{
    sealed class DragOrder { public Tile Tile; public Vector2 Screen; public int Facing = -1; public bool Aim; public int Attack = -1; public bool Append; }

    readonly HashSet<int> _sel = new();
    int _inspect = -1;            // an enemy (or, watching, any unit) shown in the panel without orders
    Tile? _hover;
    int _hoverUnit = -1;
    DragOrder _drag;
    Rect2? _box;
    bool _leftDown;
    Vector2 _leftStart;
    readonly Dictionary<int, List<int>> _groups = new();
    int _lastGroupKey = -1; double _lastGroupTime;

    IEnumerable<UnitView> PickedOwn() => _view.Own.Where(u => _sel.Contains(u.Id) && Mine(u));

    // The mouse on the battle picture reaches the screen itself (it lies under its panels, which take their own clicks); keys come unhandled.
    public override void _GuiInput(InputEvent e)
    {
        if (_ended) return;
        switch (e)
        {
            case InputEventMouseMotion mm: OnMotion(mm); AcceptEvent(); break;
            case InputEventMouseButton mb: OnButton(mb); AcceptEvent(); break;
            case InputEventMagnifyGesture mg: OnMagnify(mg); AcceptEvent(); break;
            case InputEventPanGesture pg: OnPan(pg); AcceptEvent(); break;
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_ended) return;
        if (e is InputEventKey k && k.Pressed && !k.Echo) OnKey(k);
    }

    void OnMotion(InputEventMouseMotion mm)
    {
        _mouseSeen = true;
        if (_turnDrag) { _yawGoal -= mm.Relative.X * 0.006f; _yaw = _yawGoal; }
        UpdateHover(mm.Position);
        if (_leftDown && (mm.Position - _leftStart).Length() > 6) _box = new Rect2(_leftStart, mm.Position - _leftStart).Abs();
        if (_drag != null && Ground(mm.Position) is Vector3 g)
        {
            var d = g - TacticalLook.World(_drag.Tile);
            _drag.Facing = d.Length() > TacticalLook.T * 0.3f && (mm.Position - _drag.Screen).Length() > 10 ? TacticalLook.FacingOf(d) : -1;
        }
        UpdateCursor();
    }

    void UpdateHover(Vector2 at)
    {
        _hover = Ground(at) is Vector3 g && _b.Field.In(TacticalLook.TileAt(g)) ? TacticalLook.TileAt(g) : null;
        _hoverUnit = PickAt(at);
        HoverList(at);
    }

    void UpdateCursor()
    {
        if (_you == null || !PickedOwn().Any()) { TacticalLook.SetCursor(TacticalLook.Cursor.Arrow); return; }
        if (_hover is not Tile t) { TacticalLook.SetCursor(TacticalLook.Cursor.Arrow); return; }
        bool enemy = _hoverUnit >= 0 && !IsYours(_hoverUnit) || _view.Markers.Any(m => m.Tiles.Contains(t));
        bool blocked = _view.KnownDebris.Contains(t);
        if (_b.Phase == Phase.Deployment)
            TacticalLook.SetCursor(_b.View(_eyes).Zone.Contains(t) && !blocked ? TacticalLook.Cursor.Place : TacticalLook.Cursor.Blocked);
        else TacticalLook.SetCursor(enemy ? TacticalLook.Cursor.Attack : blocked ? TacticalLook.Cursor.Blocked : TacticalLook.Cursor.Move);
    }

    void OnButton(InputEventMouseButton mb)
    {
        switch (mb.ButtonIndex)
        {
            case MouseButton.WheelUp when mb.Pressed: Zoom(1, mb.Position); break;
            case MouseButton.WheelDown when mb.Pressed: Zoom(-1, mb.Position); break;
            case MouseButton.Middle: _turnDrag = mb.Pressed; break;
            case MouseButton.Left:
                if (mb.Pressed && _drag is { Aim: true }) { FinishOrder(_drag); _drag = null; break; } // the facing aimed after Option + right click
                if (mb.Pressed)
                {
                    _leftDown = true; _leftStart = mb.Position;
                    if (mb.DoubleClick) { PickClass(PickAt(mb.Position)); _leftDown = false; }
                }
                else if (_leftDown)
                {
                    _leftDown = false;
                    if (_box is Rect2 r) { BoxPick(r, mb.ShiftPressed); _box = null; }
                    else ClickPick(PickAt(mb.Position), mb.ShiftPressed);
                }
                break;
            case MouseButton.Right:
                // a trackpad's two-finger tap gives no drag, so Option + right click aims instead: the ghost turns with the pointer and the
                // next click (either button) gives the facing; Esc drops it. A held right drag still sets the facing as before.
                if (mb.Pressed && _drag is { Aim: true }) { FinishOrder(_drag); _drag = null; }
                else if (mb.Pressed) { StartOrder(mb.Position, mb.ShiftPressed); if (_drag != null && mb.AltPressed) _drag.Aim = true; }
                else if (_drag is { Aim: false }) { FinishOrder(_drag); _drag = null; }
                break;
        }
        UpdateCursor();
    }

    void OnKey(InputEventKey k)
    {
        if (GetViewport().GuiGetFocusOwner() is LineEdit) return;
        // camera keys by their place on the keyboard (Q and E turn on QWERTY and AZERTY boards alike), F by its letter
        switch (k.PhysicalKeycode)
        {
            case Key.Q: Turn(-1); return;
            case Key.E: Turn(1); return;
        }
        if (k.Keycode == Key.F) { CentreKey(); return; }
        switch (k.Keycode)
        {
            case Key.Space: TogglePause(); break;
            case Key.Home: ShowWholeField(); break;
            case Key.Minus or Key.KpSubtract: ZoomBy(1 / 0.8f, GetViewportRect().Size / 2); break;
            case Key.Equal or Key.Plus or Key.KpAdd: ZoomBy(0.8f, GetViewportRect().Size / 2); break;
            case Key.Escape when _drag is { Aim: true }: _drag = null; break;
            case Key.Escape: _sel.Clear(); _inspect = -1; _drag = null; HudSelectionChanged(); break;
            case Key.X: OrderStop(); break;
            case >= Key.Key1 and <= Key.Key9:
                int n = (int)(k.Keycode - Key.Key1) + 1;
                if (k.CtrlPressed || k.MetaPressed) { _groups[n] = _sel.ToList(); Feed($"Group {n}: {_sel.Count} ship{(_sel.Count == 1 ? "" : "s")}.", Ui.Text3); }
                else if (_groups.TryGetValue(n, out var g))
                {
                    double now = Time.GetTicksMsec() / 1000.0;
                    SelectIds(g.Where(id => _view.Own.Any(u => u.Id == id)), k.ShiftPressed);
                    if (_lastGroupKey == n && now - _lastGroupTime < 0.4) FocusOn(_sel);
                    _lastGroupKey = n; _lastGroupTime = now;
                }
                break;
        }
    }

    // ---------------------------------------------------------------- picking

    /// <summary>The unit under a screen point: a side marker within reach of the mouse first (ships overhang their tiles), then the tile's units.</summary>
    int PickAt(Vector2 at)
    {
        int best = -1; float bestD = float.MaxValue;
        foreach (var d in _draw.Values)
        {
            if (!d.Visible || d.Gone || MarkerAt(d) is not Vector2 p) continue;
            float r = TacticalLook.MarkerSize(d.C?.Size ?? Praedra.Core.Battle.SizeClass.Medium) + 6;
            float dist = (p - at).Length();
            if (dist <= r && dist < bestD) { best = d.Id; bestD = dist; }
        }
        if (best >= 0) return best;
        if (Ground(at) is not Vector3 g) return -1;
        var t = TacticalLook.TileAt(g);
        var on = AllUnits.Where(u => u.Tiles.Contains(t)).OrderBy(u => Mine(u) ? 0 : 1).ThenBy(u => u.Id).FirstOrDefault();
        return on?.Id ?? -1;
    }

    void ClickPick(int id, bool add)
    {
        var u = id >= 0 ? Unit(id) : null;
        if (u != null && Mine(u))
        {
            _inspect = -1;
            if (add) { if (!_sel.Remove(id)) _sel.Add(id); }
            else { _sel.Clear(); _sel.Add(id); }
            PlayUi("ui-select", -14);
        }
        else if (u != null) { if (!add) _sel.Clear(); _inspect = id; }
        else if (!add) { _sel.Clear(); _inspect = -1; }
        HudSelectionChanged();
    }

    void PickClass(int id)
    {
        var u = id >= 0 ? Unit(id) : null;
        if (u == null || !Mine(u)) return;
        SelectIds(_view.Own.Where(x => x.ClassName == u.ClassName && Mine(x)).Select(x => x.Id), false);
    }

    void BoxPick(Rect2 r, bool add)
    {
        var ids = _draw.Values.Where(d => d.Visible && !d.Gone && Unit(d.Id) is UnitView u && Mine(u) && MarkerAt(d) is Vector2 p && r.HasPoint(p)).Select(d => d.Id);
        SelectIds(ids, add);
    }

    /// <summary>Picks these of your units (the script and the roster use it too).</summary>
    public void SelectIds(IEnumerable<int> ids, bool add = false)
    {
        if (!add) _sel.Clear();
        foreach (var id in ids) if (Unit(id) is UnitView u && Mine(u)) _sel.Add(id);
        _inspect = -1;
        HudSelectionChanged();
    }

    // ---------------------------------------------------------------- ordering

    void StartOrder(Vector2 at, bool append)
    {
        if (_you == null || !PickedOwn().Any() || Ground(at) is not Vector3 g) return;
        var t = TacticalLook.TileAt(g);
        int target = -1;
        int under = PickAt(at);
        if (under >= 0 && !IsYours(under)) target = under;
        else if (_view.Markers.FirstOrDefault(m => m.Tiles.Contains(t)) is MarkerView m) target = m.Id;
        _drag = new DragOrder { Tile = t, Screen = at, Append = append, Attack = _b.Phase == Phase.Deployment ? -1 : target };
    }

    void FinishOrder(DragOrder d)
    {
        var picked = PickedOwn().Select(u => u.Id).OrderBy(x => x).ToList();
        if (picked.Count == 0) return;
        if (_b.Phase == Phase.Deployment) { PlaceAt(picked[0], d.Tile, d.Facing); return; }
        if (d.Attack >= 0) OrderAttack(picked, d.Attack);
        else OrderMove(picked, d.Tile, d.Facing, d.Append);
    }

    /// <summary>Move order (m7-battle-tactical §11: Move). The screen's right click, and the script's.</summary>
    public long OrderMove(IReadOnlyList<int> units, Tile dest, int facing, bool append)
    {
        string words = $"move {units.Count} ship{(units.Count == 1 ? "" : "s")} to {dest}{(facing >= 0 ? $", facing {FacingWords(facing)}" : "")}{(append ? ", added waypoint" : "")}";
        return Send(new MoveOrder(units.ToList(), new[] { dest }, facing, append), words);
    }

    public long OrderAttack(IReadOnlyList<int> units, int target) => Send(new AttackOrder(units.ToList(), target), $"attack {NameOf(target)}");

    public long PlaceAt(int unit, Tile t, int facing)
    {
        if (facing < 0) facing = _b.View(_eyes).North ? 4 : 0; // face the enemy's edge unless you dragged a facing
        return Send(new PlaceOrder(unit, t, facing), $"place {NameOf(unit)} at {t}");
    }

    public void OrderStop() { var ids = PickedOwn().Select(u => u.Id).ToList(); if (ids.Count > 0) Send(new StopOrder(ids), "stop"); }
    public void OrderRetreat() { var ids = PickedOwn().Select(u => u.Id).ToList(); if (ids.Count > 0) Send(new RetreatOrder(ids), "retreat"); }
    public void OrderBehaviour(Behaviour b) { var ids = PickedOwn().Select(u => u.Id).ToList(); if (ids.Count > 0) Send(new SetBehaviourOrder(ids, b), b.ToString().ToLowerInvariant()); }

    static string FacingWords(int f) => new[] { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" }[f & 7];

    void TogglePause()
    {
        if (_b.Phase == Phase.Deployment) return;
        _paused = !_paused;
        UpdateHud();
    }
}
