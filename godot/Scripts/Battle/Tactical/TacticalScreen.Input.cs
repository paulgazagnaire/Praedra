using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

// Picking and ordering (design brief, Orders; Paul's answers 2026-12-12): left click picks, Shift adds, a left drag boxes, a double click picks every
// ship of that class, Ctrl + a number keeps a group and the number picks it again. A click on a squadron picks its whole wing (Ctrl + click: that
// squadron alone); with squadrons picked, the cursor over a ship of yours turns into a shield and a right click sends them to defend it. Right click orders: on an empty tile a move, on an enemy an
// attack (the engine refuses what it must), a right drag sets the arrival facing (the ghost shows the ship's outline and a bow chevron), Shift +
// right click adds a waypoint. While you defend in deployment, a right click places the picked ship in your zone.
public partial class TacticalScreen
{
    sealed class DragOrder { public Tile Tile; public Vector2 Screen; public int Facing = -1; public bool Aim; public int Attack = -1; public int Defend = -1; public bool Append; }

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

    IEnumerable<UnitView> PickedOwn() => _own.Where(u => _sel.Contains(u.Id) && Mine(u));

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
        _mouseSeen = true; _mouseAt = mm.Position;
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
        else if (_holdArmed) TacticalLook.SetCursor(enemy ? TacticalLook.Cursor.Attack : TacticalLook.Cursor.Blocked);
        else if (_retreatArmed && _b.Field.IsEdge(t)) TacticalLook.SetCursor(blocked ? TacticalLook.Cursor.Blocked : TacticalLook.Cursor.Move);
        else if (DefendTarget(t) >= 0) TacticalLook.SetCursor(TacticalLook.Cursor.Defend);
        else TacticalLook.SetCursor(enemy ? TacticalLook.Cursor.Attack : blocked ? TacticalLook.Cursor.Blocked : TacticalLook.Cursor.Move);
    }

    /// <summary>The ship of yours the picked squadrons would defend from here (the unit under the mouse, or a ship on the tile), or -1: only
    /// when a squadron is picked and the ship is a capital ship on the field (m7-battle-tactical §11 Defend).</summary>
    int DefendTarget(Tile t)
    {
        if (!PickedOwn().Any(u => u.IsSquadron)) return -1;
        if (_hoverUnit >= 0 && Unit(_hoverUnit) is UnitView h && Mine(h) && !h.IsSquadron && !h.Docked && !_sel.Contains(h.Id)) return h.Id;
        return _own.FirstOrDefault(u => Mine(u) && !u.IsSquadron && u.Tiles.Contains(t) && !_sel.Contains(u.Id))?.Id ?? -1;
    }

    void OnButton(InputEventMouseButton mb)
    {
        _mouseAt = mb.Position;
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
                    else { ClickPick(PickAt(mb.Position), mb.ShiftPressed, mb.CtrlPressed || mb.MetaPressed); OpenHoverListNow(mb.Position); }
                }
                break;
            case MouseButton.Right:
                // a trackpad's two-finger tap gives no drag, so Option + right click aims instead: the ghost turns with the pointer and the
                // next click (either button) gives the facing; Esc drops it. A held right drag still sets the facing as before.
                if (mb.Pressed && _drag is { Aim: true }) { FinishOrder(_drag); _drag = null; }
                else if (mb.Pressed) { if (!SpecialRightClick(mb.Position)) { StartOrder(mb.Position, mb.ShiftPressed); if (_drag != null && mb.AltPressed) _drag.Aim = true; } }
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
        if (k.Keycode == Key.G) { GoToFight(); return; }
        switch (k.Keycode)
        {
            case Key.Space: TogglePause(); break;
            case Key.Home or Key.H: ShowWholeField(); break;
            case Key.Minus or Key.KpSubtract: ZoomBy(1 / 0.8f, GetViewportRect().Size / 2); break;
            case Key.Equal or Key.Plus or Key.KpAdd: ZoomBy(0.8f, GetViewportRect().Size / 2); break;
            case Key.Escape when _drag is { Aim: true }: _drag = null; break;
            case Key.Escape:
                if (_holdArmed || _retreatArmed) { _holdArmed = false; _retreatArmed = false; _viewDirty = true; break; }
                _sel.Clear(); _inspect = -1; _drag = null; HudSelectionChanged(); break;
            case Key.X: OrderStop(); break;
            case >= Key.Key1 and <= Key.Key9:
                int n = (int)(k.Keycode - Key.Key1) + 1;
                if (k.CtrlPressed || k.MetaPressed) { _groups[n] = _sel.ToList(); Feed($"Group {n}: {_sel.Count} ship{(_sel.Count == 1 ? "" : "s")}.", Ui.Text3); }
                else if (_groups.TryGetValue(n, out var g))
                {
                    double now = Time.GetTicksMsec() / 1000.0;
                    SelectIds(g.Where(id => _own.Any(u => u.Id == id)), k.ShiftPressed);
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
            // a squadron: the whole drawn marker (arrow, craft count to its right, strength bar below) plus a margin, since it flies while the
            // hand moves to it (film: the click on a flying wing missed)
            if (Unit(d.Id) is { IsSquadron: true }) { p += new Vector2(10, 2); r = Math.Max(r, 30); }
            float dist = (p - at).Length();
            if (dist <= r && dist < bestD) { best = d.Id; bestD = dist; }
        }
        if (best >= 0) return best;
        if (Ground(at) is not Vector3 g) return -1;
        var t = TacticalLook.TileAt(g);
        var on = AllUnits.Where(u => u.Tiles.Contains(t)).OrderBy(u => Mine(u) ? 0 : 1).ThenBy(u => u.IsSquadron ? 1 : 0).ThenBy(u => u.Id).FirstOrDefault();
        return on?.Id ?? -1;
    }

    /// <summary>The squadrons of your wing (m7-battle-tactical §13.2: the screen picks a wing by any of its squadrons).</summary>
    IEnumerable<int> WingOf(UnitView u) => u.IsSquadron && u.Wing >= 0 ? _own.Where(x => x.IsSquadron && x.Wing == u.Wing && Mine(x)).Select(x => x.Id) : new[] { u.Id };

    void ClickPick(int id, bool add, bool single = false)
    {
        var u = id >= 0 ? Unit(id) : null;
        if (u != null && Mine(u))
        {
            _inspect = -1;
            var ids = single ? new List<int> { id } : WingOf(u).ToList();
            if (add) { if (ids.All(_sel.Contains)) foreach (var x in ids) _sel.Remove(x); else foreach (var x in ids) _sel.Add(x); }
            else { _sel.Clear(); foreach (var x in ids) _sel.Add(x); }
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
        SelectIds(_own.Where(x => x.ClassName == u.ClassName && Mine(x)).Select(x => x.Id), false);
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
        foreach (var id in ids) if (Unit(id) is UnitView u && Mine(u) && !u.Docked) _sel.Add(id);
        _inspect = -1;
        HudSelectionChanged();
    }

    // ---------------------------------------------------------------- ordering

    void StartOrder(Vector2 at, bool append)
    {
        if (_you == null) return;
        // a right click with nothing picked used to do nothing at all (orders film, #604): say why, where the eyes are
        if (!PickedOwn().Any()) { CursorNote("Select a ship first", Look.Soft, 2.5); return; }
        if (Ground(at) is not Vector3 g) return;
        var t = TacticalLook.TileAt(g);
        int target = -1;
        int under = PickAt(at);
        if (under >= 0 && !IsYours(under)) target = under;
        else if (_view.Markers.FirstOrDefault(m => m.Tiles.Contains(t)) is MarkerView m) target = m.Id;
        int defend = _b.Phase == Phase.Deployment || target >= 0 ? -1 : DefendTarget(t);
        _drag = new DragOrder { Tile = t, Screen = at, Append = append, Attack = _b.Phase == Phase.Deployment ? -1 : target, Defend = defend };
    }

    void FinishOrder(DragOrder d)
    {
        var picked = PickedOwn().Select(u => u.Id).OrderBy(x => x).ToList();
        if (picked.Count == 0) return;
        if (_b.Phase == Phase.Deployment) { PlaceAt(picked[0], d.Tile, d.Facing); return; }
        if (d.Attack >= 0) OrderAttack(picked, d.Attack);
        else if (d.Defend >= 0)
        {
            // the squadrons defend the ship; ships picked with them go to its tile
            var squads = picked.Where(id => Unit(id)?.IsSquadron == true).ToList();
            var ships = picked.Except(squads).ToList();
            OrderDefend(squads, d.Defend);
            if (ships.Count > 0) OrderMove(ships, d.Tile, d.Facing, d.Append);
        }
        else OrderMove(picked, d.Tile, d.Facing, d.Append);
    }

    public long OrderDefend(IReadOnlyList<int> squads, int ship) =>
        Send(new DefendOrder(squads.ToList(), ship), $"{squads.Count} squadron{(squads.Count == 1 ? "" : "s")} defend {NameOf(ship)}");

    /// <summary>Launch: each picked carrier puts its docked squadrons out (m7-battle-tactical §11 Launch, 5 s).</summary>
    public void OrderLaunch(IEnumerable<int> carriers)
    {
        var list = carriers.ToList();
        foreach (var c in list) Send(new LaunchOrder(c), $"{NameOf(c)} launch");
        if (list.Count == 0) return;
        PlayUi("ui-launch", -8);
        Feed($"{string.Join(", ", list.Select(NameOf))}: launching {(list.Count == 1 ? "its" : "their")} squadrons in 5 s.", TacticalLook.YouLight, FeedRank.Notice);
    }

    /// <summary>Recall: each picked carrier calls its squadrons home; they dock 2 s after reaching it (m7-battle-tactical §11 Recall, §13.3).</summary>
    public void OrderRecall(IEnumerable<int> carriers)
    {
        var list = carriers.ToList();
        foreach (var c in list) Send(new RecallOrder(c), $"{NameOf(c)} recall");
        if (list.Count == 0) return;
        PlayUi("ui-recall", -8);
        Feed($"{string.Join(", ", list.Select(NameOf))} {(list.Count == 1 ? "calls its" : "call their")} squadrons home.", TacticalLook.YouLight, FeedRank.Notice);
    }

    /// <summary>The second retreat order of a carrier waiting at the edge: said and heard, since the engine answers it only with the jump itself.</summary>
    void JumpNowSaid(IEnumerable<int> carriers)
    {
        var list = carriers.ToList();
        if (list.Count == 0) return;
        PlayUi("ui-jump", -6);
        int left = _own.Count(x => x.IsSquadron && list.Contains(x.Carrier));
        Feed($"{string.Join(", ", list.Select(NameOf))}: jump now{(left > 0 ? $", leaving {left} squadron{(left == 1 ? "" : "s")} behind" : "")}.", TacticalLook.Warn);
    }

    /// <summary>The picked squadrons become one wing (m7-battle-tactical §13.2: split or merge).</summary>
    public void OrderWing()
    {
        var ids = PickedOwn().Where(u => u.IsSquadron).Select(u => u.Id).ToList();
        if (ids.Count > 0) Send(new SetWingOrder(ids), $"{ids.Count} squadron{(ids.Count == 1 ? "" : "s")} form a wing");
    }

    /// <summary>Move order (m7-battle-tactical §11: Move). The screen's right click, and the script's.</summary>
    public long OrderMove(IReadOnlyList<int> units, Tile dest, int facing, bool append)
    {
        string words = $"move {units.Count} ship{(units.Count == 1 ? "" : "s")} to {dest}{(facing >= 0 ? $", facing {FacingWords(facing)}" : "")}{(append ? ", added waypoint" : "")}";
        RememberArrival(units, dest, facing, append);
        return Send(new MoveOrder(units.ToList(), new[] { dest }, facing, append), words);
    }

    public long OrderAttack(IReadOnlyList<int> units, int target) => Send(new AttackOrder(units.ToList(), target), $"attack {NameOf(target)}");

    public long PlaceAt(int unit, Tile t, int facing)
    {
        if (facing < 0) facing = _b.View(_eyes).North ? 4 : 0; // face the enemy's edge unless you dragged a facing
        return Send(new PlaceOrder(unit, t, facing), $"place {NameOf(unit)} at {t}");
    }

    public void OrderStop() { var ids = PickedOwn().Select(u => u.Id).ToList(); if (ids.Count > 0) Send(new StopOrder(ids), "stop"); }
    /// <summary>Retreat the picked ships. Squadrons cannot jump on their own (m7-battle-tactical §13.6): they are left out and told to dock.</summary>
    public void OrderRetreat()
    {
        var ids = PickedOwn().Where(u => !u.IsSquadron).Select(u => u.Id).ToList();
        if (PickedOwn().Any(u => u.IsSquadron)) Feed("Squadrons cannot jump out on their own: recall them to a carrier before it leaves.", TacticalLook.Warn);
        if (ids.Count > 0) Send(new RetreatOrder(ids), "retreat");
    }
    public void OrderBehaviour(Behaviour b) { var ids = PickedOwn().Select(u => u.Id).ToList(); if (ids.Count > 0) Send(new SetBehaviourOrder(ids, b), b.ToString().ToLowerInvariant()); }

    static string FacingWords(int f) => new[] { "north", "north-east", "south-east", "south", "south-west", "north-west" }[((f % 6) + 6) % 6];

    void TogglePause()
    {
        if (_b.Phase == Phase.Deployment) return;
        _paused = !_paused;
        UpdateHud();
    }
}
