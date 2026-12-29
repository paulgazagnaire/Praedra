using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The player's hands (order 38, part 2): a trackpad must be enough for everything.
// - camera: pinch or wheel = nearer and farther, two fingers = slide, Option with two fingers or the middle button = turn; W A S D (by their place on the keyboard) and the arrows slide,
//   Q and E turn, - and = zoom, the number of a chosen ship follows it, O shows the whole field;
// - choosing: click on a hull or its name (20 pixels beside it still count), Shift adds, a drag boxes, a double click takes the class, 1 to 9 the ships of the list;
// - orders: right click (two fingers tapped); Shift adds a waypoint; held and dragged it sets the way the ship will look; the end of a way, its chevron and its waypoints can be dragged with one finger.
public partial class SpaceCommand
{
    const float Near = 20, Drags = 7, PanSlide = 0.0053f, PanTurn = 1.7f; // pixels; share of the picture's width a unit of two-finger travel slides; degrees it turns

    readonly List<int> _chosen = new(); int _under = -1; float _underFor; Vector2 _mouse = new(-1, -1), _pressed; bool _left, _right, _drawn; // _drawn: the button has been dragged since it went down
    bool _backing; // the next click gives the order to back up
    /// <summary>What the left button has taken hold of.</summary>
    enum Grip { None, Box, End, Look, Point, Ship }
    Grip _grip; int _gripShip, _gripPoint; Vector3 _gripOff;

    public IReadOnlyList<int> Chosen => _chosen;
    /// <summary>For the checks: what the pointer rests on, the place on the field under a point of the picture, where the end of a ship's way, its chevron and its waypoints are, and the way that is shown for it.</summary>
    /// <summary>Everything that is written on the card at the end.</summary>
    public string CardSays => _card?.Says ?? ""; /// <summary>For the checks: it stands there to be read; what it says is known before.</summary>
    public bool CardStands => _card is { Visible: true };
    public int Pointed => _under; public Vector3 FieldAt(Vector2 p) => Ground(p); public Vector2 ShipAt(int ship) => Screen(_s.Ships[ship].Flight.Place(_clock)); public Vector2 EndAt(int ship) => Screen(End(ship).Value.At); public Vector2 ChevronAt(int ship) => Screen(Chevron(ship, End(ship).Value)); public Vector2[] PointsAt(int ship) => Left(ship).Select(p => Screen(SpaceLog.Place(p.X, p.Y))).ToArray(); public Rules.Plan WayOf(int ship) => PlanOf(ship); public int Ghosts => _ghosts.Count; public float GhostNose => _ghosts.Count > 0 ? _ghosts[0].Nose : 0; public bool WayShown => _shown != null && _shown.Ways.Any(w => w.Plan != null); public Vector2[] OutlineOf(int ship) { var e = End(ship).Value; return SpaceOutline.Of(_s.Ships[ship].Kind, Pose(e.At, e.Nose), Towards(e.At)).Select(Screen).ToArray(); } public float Metres => Pixel(); public string Refused => _no.Text != null && _real < _no.Until ? _no.Text : null; public int Nearest(Vector2 p) => Under(p);
    void Choose(IEnumerable<int> ids, bool add = false) { if (Over) return; _choices++; var those = ids.ToArray(); if (!add) { _chosen.Clear(); _loose.Clear(); } foreach (int i in those) if (i >= _log.Ships.Length) { if (!_loose.Contains(i) && StrayOf(i) != null) _loose.Add(i); } else if (!_chosen.Contains(i) && Choosable(i)) _chosen.Add(i); _backing = _turns = _holds = _strikes = false; _no = default; _barUntil = -99; /* what was said was said to the ship chosen before */ }
    /// <summary>Of the side the player leads, also when it is gone.</summary>
    bool Yours(int ship) => _log.Ships[ship].Hand;
    bool Mine(int ship) => Yours(ship) && _view.Ship(ship) != null;
    /// <summary>His own ones; whoever only watches can look at any of them.</summary>
    bool Choosable(int ship) => Mine(ship) || Watching && _view.Ship(ship) != null;

    // ---------------------------------------------------------------- what lies under the pointer

    /// <summary>The place on the field under a point of the picture.</summary>
    Vector3 Ground(Vector2 p) { if (OnPlaceMark(p) && Duty.Place is { } goal) return SpaceLog.Place(goal.X, goal.Y); var from = _s.Cam.ProjectRayOrigin(p); var way = _s.Cam.ProjectRayNormal(p); return from + way * (-from.Y / Math.Min(-1e-3f, way.Y)); }
    Vector2 Screen(Vector3 at) => _s.Cam.UnprojectPosition(at);
    /// <summary>In the picture and not under a panel.</summary>
    bool Open(Vector3 at)
    {
        var size = Wide; var p = Screen(at); return p.X > 20 && p.Y > 20 && p.X < size.X - 20 && p.Y < size.Y - 20 && !Taken().Any(r => r.HasPoint(p));
    }
    /// <summary>Where a name can be read: not in the shade that stands around anything written either, the list's, the card's and the clock's as well as the buttons'. In the first picture of The Convoy the names of the two Bonds were half gone above the buttons; in What the Hand Left the battle stopped for the Barricade, and its name lay black in the shade of the clock, the Mandate's and a Decree's in that of the card.</summary>
    bool Legible(Vector3 at) => Open(at) && Screen(at) is var p && !_panes.Any(q => q.On && q.Dark.HasArea() && q.Dark.GrowIndividual(q.Fades.X * 0.5f, q.Fades.Y * (q == _orderBar ? 0.75f : 0.5f), q.Fades.Z * 0.5f, q.Fades.W * 0.5f).HasPoint(p));
    Vector3 Towards(Vector3 at) => _s.Cam.Position - at;
    /// <summary>A ship can be touched while the player's side sees it, and not longer: a fading picture of a lost enemy is no ship.</summary>
    bool Here(SpaceShip s) => s.Node.Visible && _view.Ship(s.Index) != null;

    int Under(Vector2 p)
    {
        int best = -1; float least = Near + 0.01f, size = 1e9f;
        foreach (var s in _s.Ships)
        {
            if (!Here(s)) continue; var pose = s.Node.Transform; if (Screen(pose.Origin).DistanceTo(p) > Near + s.Long / Pixel()) continue;
            float off = SpaceOutline.Off(SpaceOutline.Of(s.Kind, pose, Towards(pose.Origin)).Select(Screen).ToArray(), p); if (off < least - 0.5f || off <= least + 0.5f && s.Long < size && off <= Near) { least = off; size = s.Long; best = s.Index; }
        }
        if (best >= 0) return best; foreach (var (ship, spots, half, _) in _s.Names()) if (Here(_s.Ships[ship]) && spots.Any(q => Screen(new Vector3(q.X, 0, q.Y)).DistanceTo(p) < half / Pixel() + 6)) return ship; return -1;
    }

    /// <summary>For the checks: whom a click there is for, how far beside a hull it is, and whether a contact lies there.</summary>
    public int MeantAt(Vector2 p) => Aims(p); public float OffHull(int ship, Vector2 p) { var s = _s.Ships[ship]; var pose = s.Node.Transform; return SpaceOutline.Off(SpaceOutline.Of(s.Kind, pose, Towards(pose.Origin)).Select(Screen).ToArray(), p); } public bool ContactAt(Vector2 p) => Unknown(p) != null || _fighter != null;
    const float MeansIt = 60, NoFarther = 600; // points beside an enemy at which it is still meant (order 100), and metres: from far out 60 points are kilometres, and a ship must still be sent past it (the Development lead)
    /// <summary>So far beside an enemy a click is still for it, in pixels.</summary>
    public float MeantWithin => Math.Min(MeansIt, NoFarther / Pixel());
    /// <summary>What a click there is for: what lies under it, else the enemy close beside it, when no rock, no friend and no other enemy lies nearer (order 100). A fast ship has flown on by the time the finger comes down.</summary>
    int Aims(Vector2 p)
    {
        int on = Under(p); if (on >= 0 || Nobody || Watching || _backing || _turns || _puts >= 0 || Input.IsKeyPressed(Key.Shift) || Unknown(p) != null || Hold(p).Grip != Grip.Box) return on;
        int best = -1; float most = MeantWithin, least = most; foreach (var s in _s.Ships) { if (!Here(s)) continue; var pose = s.Node.Transform; if (Screen(pose.Origin).DistanceTo(p) > most + s.Long / Pixel()) continue; float off = SpaceOutline.Off(SpaceOutline.Of(s.Kind, pose, Towards(pose.Origin)).Select(Screen).ToArray(), p); if (off < least) (least, best) = (off, s.Index); }
        if (best < 0 || Mine(best)) return -1; var at = Ground(p); foreach (var r in _view.Scene.RockCircles) { var mid = SpaceLog.Place(r.X, r.Y) with { Y = 0 }; float far = mid.DistanceTo(at), wide = r.R / 1000f; if (far <= wide || (far - wide) / Pixel() < 2 * most && Screen(mid + (at - mid) * (wide / far)).DistanceTo(p) < least) return -1; }
        return best;
    }

    /// <summary>Metres on the field in a point of the window, in the middle of the picture.</summary>
    float Pixel() => _s.Across / Math.Max(1, GetViewportRect().Size.X);

    /// <summary>What the pointer says a right click would do: a shield over a ship of yours, a cross-hair over an enemy.</summary>
    public TacticalLook.Cursor Hand { get; private set; }
    void Pointing(float dt)
    {
        if (_up is { } up) { _up = null; if (up.ButtonIndex == MouseButton.Left ? _left : _right) Button(up); } Menus(); _overPanel = !_left && !_right && OnPane(Pointer) && Beneath(Pointer) < 0;
        _edgeOver = _overPanel || _left || _right ? -1 : EdgeAt(_mouse); int now = _grip != Grip.None && _drawn || _overPanel || _edgeOver >= 0 ? -1 : _onTop || FighterAt(_mouse) != null ? Under(_mouse) : Aims(_mouse); if (now != _under) { if (_under >= 0) _s.Ships[_under].Hull.Put("picked", 0f); _under = now; _underFor = 0; } else _underFor += dt; _fighter = now >= 0 || _edgeOver >= 0 || _overPanel || _grip != Grip.None && _drawn ? null : FighterAt(_mouse); // a ship under the pointer goes first
        int on1 = _edgeOver >= 0 ? _view.Ship(_edgeOver) == null && LostAt(_edgeOver) == null ? -1 : _edgeOver : _backing || _turns ? -1 : _under >= 0 || _overPanel ? _under : MarkAt(_mouse); Hand = on1 < 0 || Watching || Nobody || _chosen.Count == 1 && _loose.Count == 0 && _chosen[0] == on1 ? TacticalLook.Cursor.Arrow : Mine(on1) ? TacticalLook.Cursor.Defend : TacticalLook.Cursor.Attack; TacticalLook.SetCursor(Hand);
        if (_under >= 0) _s.Ships[_under].Hull.Put("picked", Mathf.SmoothStep(0, 0.15f, _underFor) * (1 - Mathf.SmoothStep(0.8f, 1.2f, _underFor))); // the hull tints for a second, then the thin outline stays (check O5)
    }

    // ---------------------------------------------------------------- mouse and trackpad

    public override void _GuiInput(InputEvent e)
    {
        if (FilmRuns) { FilmHears(e); AcceptEvent(); return; } if (!_ready) return; if (e is InputEventMouse m) _mouse = m.Position; Stirs(e); if ((Opening || TooLate) && e is InputEventKey early) { if (early is { Pressed: true, Echo: false }) Early(early); AcceptEvent(); return; } if (Opening) { if (e is InputEventMouseButton { Pressed: true } or InputEventPanGesture or InputEventMagnifyGesture) Skip(); AcceptEvent(); return; } bool fingers = e is InputEventPanGesture or InputEventMagnifyGesture; if (fingers && _real - _slid < 0.15f || TooLate && (fingers || e is InputEventMouseButton)) { if (fingers) _slid = _real; AcceptEvent(); return; } // the keys come here first: this control holds the keyboard
        switch (e)
        {
            case InputEventMagnifyGesture g when g.Factor > 0.01f: if (Touches(MathF.Abs(MathF.Log(g.Factor)))) _eye.Zoom(1 / g.Factor, Ground(g.Position)); break;
            case InputEventPanGesture g when g.AltPressed: if (Touches(MathF.Abs(g.Delta.X) * PanSlide)) _eye.Spin(-g.Delta.X * PanTurn); break;
            case InputEventPanGesture g: if (Touches(g.Delta.Length() * PanSlide)) Slide(g.Delta * (_eye.Across * PanSlide)); break;
            case InputEventMouseButton b: Button(b); break;
            case InputEventMouseMotion d: Moved(d); break;
            case InputEventKey { Pressed: true, Echo: false } k when Picks(k): break;
            default: return;
        }
        AcceptEvent();
    }
    bool _overPanel;
    /// <summary>Where the pointer is, also while it is over a panel and the field hears nothing of it.</summary>
    public Vector2 Pointer { get; private set; } = new(-1, -1);
    InputEventMouseButton _up; // a button came up: the field hears of it before the next picture, or, when something else has taken it (a panel that has come under the pointer), it is told here. Without that a box stayed at the pointer for the rest of the battle
    public override void _Input(InputEvent e) { if (FilmRuns) return; if (e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left or MouseButton.Right }) _up = MakeInputLocal(e) as InputEventMouseButton; if (e is not InputEventMouseMotion { Relative: var by } || by.LengthSquared() > 1) _handAt = _real; if (e is InputEventMouse && MakeInputLocal(e) is InputEventMouse m) { if (m.Position != Pointer) _movedAt = _real; Pointer = m.Position; } }
    void Slide(Vector2 metres) { _withShip = false; _eye.Slide(metres.X, -metres.Y / Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant))); }

    void Button(InputEventMouseButton b)
    {
        if (b is { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } && JustGone(b.Position) && _wire.At(b.Position) is not { Name: "fire" or "guards" }) return; // it was meant for a line of news that is no longer there; the button is there
        if (b.Pressed && JustStopped && !Watching && (b.ButtonIndex == MouseButton.Right || b.ButtonIndex == MouseButton.Left && (_dying.Length > 0 || AsksRest) && !Covered(b.Position))) { if (b.ButtonIndex == MouseButton.Right) Refuse("It has just stopped. Nobody was sent", b.Position); return; } // this click was on its way before the battle stopped: the picture has moved from under it, and somebody else is chosen now (order 176, critic: the dying flagship was sent at the enemy with it). And a click that was to choose somebody would let go of the ship that is dying. The same 0.7 s as for the space bar; the buttons and the lists work at once
        if (!b.Pressed && _up?.ButtonIndex == b.ButtonIndex) _up = null; if (Over && b.ButtonIndex is (MouseButton.Left or MouseButton.Right)) { _left = _right = _drawn = false; _grip = Grip.None; return; } // the battle is decided: only the camera is left to move
        switch (b.ButtonIndex)
        {
            case MouseButton.WheelUp or MouseButton.WheelDown when b.Pressed && _puts >= 0: TurnPut(b.ButtonIndex == MouseButton.WheelUp ? 1 : -1); return;
            case MouseButton.WheelUp when b.Pressed: if (Touches()) _eye.Zoom(MathF.Pow(0.87f, Math.Max(1, b.Factor)), Ground(b.Position)); return;
            case MouseButton.WheelDown when b.Pressed: if (Touches()) _eye.Zoom(MathF.Pow(1 / 0.87f, Math.Max(1, b.Factor)), Ground(b.Position)); return;
            case MouseButton.Left when b.Pressed && b.DoubleClick: { int s = Under(b.Position); if (s >= 0 && Mine(s)) Choose(_view.Ships.Where(o => o.Side == Side && o.Class.Name == _log.Ships[s].Class).Select(o => o.Id), b.ShiftPressed); else if (s < 0 && StrayOf(StrayAt(b.Position)) is { } one) Choose(Strays().Where(f => f.Class.Name == one.Class.Name).Select(f => f.Id), b.ShiftPressed); return; }
            case MouseButton.Left when b.Pressed && _balance.At(b.Position) is { Name: "clock" or "help" or "follow" or "letgo" or "still" } top: if (top.Name == "help") ToggleControls(); else if (top.Name == "letgo") { if (!JustThere) LetThemGo(); } else if (top.Name == "still") ShowStill(); else if (top.Name == "follow") FollowAgain(); else TogglePause(); return;
            case MouseButton.Left or MouseButton.Right when b.Pressed && JustLeft(b.Position): return;
            case MouseButton.Left when b.Pressed && _wire.At(b.Position) is { Name: "fire" or "guards" } does: if (JustLaid(does.Name)) return; if (does.Name == "guards") SendGuards(); else Wake(); return;
            case MouseButton.Left when b.Pressed && EdgeAt(b.Position) is >= 0 and int far: Did("edge"); Sends(); _eye.Go(look: Leads(far)); return; // a ship outside the picture, or a line of news
            case MouseButton.Left when b.Pressed && OnPlaceMark(b.Position) && Hold(b.Position).Grip == Grip.Box: Did("edge"); Sends(); _eye.Go(look: Ground(b.Position)); return; // to the place the fight is about
            case MouseButton.Left when b.Pressed: if (_wreck < 0) _eye.Rest(); _left = true; _drawn = false; _pressed = b.Position; (_grip, _gripShip, _gripPoint) = Hold(b.Position); _gripOff = _grip == Grip.Ship ? _s.Ships[_gripShip].Flight.Place(_clock) with { Y = 0 } - Ground(b.Position) : _grip == Grip.End && End(_gripShip) is { } end ? end.At - Ground(b.Position) : default; return; // it does not jump to the pointer
            case MouseButton.Left when _left: _left = false; Let(b); _grip = Grip.None; return;
            case MouseButton.Right when b.Pressed && _balance.At(b.Position) is { Name: "clock" or "help" or "follow" or "letgo" or "still" }: return; // no place on the field is meant: it sent his Mandate there, out from behind the button
            case MouseButton.Right when b.Pressed: _rightMark = EdgeAt(b.Position) is >= 0 and int mark ? mark : _eye.Rides && Under(b.Position) is >= 0 and int meant ? meant : -1; if (_wreck < 0) _eye.Rest(); _right = true; _heldSince = _real; _drawn = false; _pressed = b.Position; _drop = b.ShiftPressed ? null : PointAt(b.Position); return;
            case MouseButton.Right when _right: _right = false; if (TakeMenu()) { _rightMark = -2; return; } if (_drop is var (ship, point)) Drop(ship, point); else if (_strikes) TakeStrike(_rightMark >= 0 ? _rightMark : Aims(_pressed), _pressed); else if (_holds) TakeHold(_rightMark >= 0 ? _rightMark : Aims(_pressed), _pressed); else if (!SendLoose(_pressed, b.ShiftPressed) || _chosen.Count > 0) Give(OrdersAt(_pressed, b.ShiftPressed, _drawn ? b.Position : null)); _drop = null; _rightMark = -2; if (_real - _heldSince > 0.7f && !_host.Paused) Did("hold"); return;
        }
    }
    int _rightMark = -2; // the mark at the edge the right button went down on; -1: on none, -2: it is not down
    float _heldSince; (int Ship, int Point)? _drop; // the waypoint the right button went down on: it goes when the button comes up

    void Moved(InputEventMouseMotion d)
    {
        if ((_left || _right) && !_drawn && !MenuUp && d.Position.DistanceTo(_pressed) > Drags) _drawn = true;
        if ((d.ButtonMask & MouseButtonMask.Middle) != 0 && Touches()) _eye.Spin(-d.Relative.X * 0.25f);
    }

    /// <summary>The left button goes down: on the end of a way, its chevron or a waypoint of a chosen ship it takes hold of it, elsewhere it begins a box.</summary>
    (Grip Grip, int Ship, int Point) Hold(Vector2 p)
    {
        foreach (int s in _chosen)
        {
            if (Retreats(s)) { if (PointAt(p) is var (by, set) && by == s) return (Grip.Point, s, set); continue; } // the rules choose where a retreat ends: that end cannot be moved
            if (End(s) is not { } end) continue; if (Screen(Chevron(s, end)).DistanceTo(p) < Room) return (Grip.Look, s, -1); if (PointAt(p) is var (ship, point) && ship == s) return (Grip.Point, s, point);
            if (Under(p) is int on && (on < 0 || on == s) && OnEnd(s, end, p)) return (Grip.End, s, -1); // anywhere on the outline
        }
        if (CanPlace && !_backing && !_turns && !_strikes && !_holds && Under(p) is >= 0 and int own && Mine(own)) return (Grip.Ship, own, -1);
        return (Grip.Box, -1, -1);
    }

    string OneTap => $"Two fingers: {They} there"; string _toldTap = ""; // for which ships he has heard it
    void Let(InputEventMouseButton b)
    {
        if (_grip is Grip.End or Grip.Look or Grip.Point) { if (_drawn) { Give(Dragged(b.Position)); Did(_grip switch { Grip.End => "end", Grip.Look => "look", _ => "point" }); } return; }
        if (_grip == Grip.Ship && _drawn) { PutDown(); return; }
        if (_strikes && !_drawn) { TakeStrike(Aims(b.Position), b.Position); return; }
        if (_holds && !_drawn) { TakeHold(Aims(b.Position), b.Position); return; }
        if (JustStruck && !_drawn && Aims(b.Position) is >= 0 and int late && !Mine(late)) { StrikeAt(late); return; }
        if ((_backing || _turns) && !_drawn) { Give(OrdersAt(b.Position, false, null)); return; }
        if (_drawn) { var box = new Rect2(_pressed, b.Position - _pressed).Abs(); Choose(Free(_s.Ships.Where(s => Here(s) && box.HasPoint(Screen(s.Node.Position))).Select(s => s.Index)).Concat(StraysIn(box)), b.ShiftPressed); return; }
        int on = Under(b.Position); if (on >= 0 && Choosable(on)) { if (b.ShiftPressed && _chosen.Contains(on)) _chosen.Remove(on); else { Choose([on], b.ShiftPressed); Did("choose"); } } else if (on < 0 && StrayAt(b.Position) is >= 0 and int craft) { if (b.ShiftPressed && _loose.Contains(craft)) _loose.Remove(craft); else { Choose([craft], b.ShiftPressed); Did("choose"); } } else if (on < 0 && !b.ShiftPressed && Aims(b.Position) < 0) { string those = string.Join(" ", _chosen.Concat(_loose)); if (Learns && !Nobody && _toldTap != those) { _toldTap = those; Refuse(OneTap, b.Position); return; } _toldTap = ""; /* whoever has never sent a ship tries it with the left button first: the ship stays chosen and he hears how; once more, and it is let go (QA-244) */ Choose([]); } // a click at an enemy never drops the chosen ship
    }

    // ---------------------------------------------------------------- keys, by their place on the keyboard

    /// <summary>Every frame: the keys that are held down slide the view.</summary>
    void Fingers(float dt)
    {
        if (Opening || FilmRuns) return;
        if (Input.IsKeyPressed(Key.Ctrl) || Input.IsKeyPressed(Key.Meta)) return; var go = Vector2.Zero; bool P(Key k) => Input.IsPhysicalKeyPressed(k); if (P(Key.W) || P(Key.Up)) go.Y += 1; if (P(Key.S) || P(Key.Down)) go.Y -= 1; if (P(Key.D) || P(Key.Right)) go.X += 1; if (P(Key.A) || P(Key.Left)) go.X -= 1;
        if (go != Vector2.Zero && Touches()) { go = go.Normalized() * (_eye.Across * 0.75f * dt); _withShip = false; _eye.Slide(go.X, go.Y); }
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (FilmRuns) { FilmHears(e); GetViewport().SetInputAsHandled(); return; } if (!_ready || e is not InputEventKey { Pressed: true, Echo: false } k) return; if (Opening || TooLate) Early(k); else if (!Does(k)) return; GetViewport().SetInputAsHandled();
    }
    /// <summary>The keys that choose ships: Tab the next idle one (else the engine takes it to go from button to button), Ctrl or Cmd + A all of them.</summary>
    bool Picks(InputEventKey k) { bool all = k.Keycode == Key.A && (k.CtrlPressed || k.MetaPressed); if (!all && k.Keycode != Key.Tab) return false; if (_page != null) return true; if (all) Choose(Free(Own().Select(s => s.Id)).Concat(Strays().Select(f => f.Id))); else Idle1(); return true; }
    bool Does(InputEventKey k) => (_page == null || k.Keycode is Key.Escape or Key.Space) && (Picks(k) || Sign(k.Keycode) || Key1(k.PhysicalKeycode == Key.None ? k.Keycode : k.PhysicalKeycode, k.ShiftPressed, k.CtrlPressed || k.MetaPressed));

    /// <summary>The zoom keys and the one for the sound go by the sign that is printed on them: on a French Mac the minus lies where an American keyboard has the equals sign.</summary>
    bool Sign(Key k)
    {
        if (k == Key.M) { SoundKey(); return true; } // by the letter too: on a French Mac it lies elsewhere
        bool wider = k is Key.Minus or Key.KpSubtract; if (!wider && k is not (Key.Equal or Key.Plus or Key.KpAdd)) return false; if (Watching && !Over) { Faster(!wider); return true; } if (Touches()) _eye.Go(across: wider ? _eye.Wanted * 1.5f : _eye.Wanted / 1.5f); return true;
    }

    bool Key1(Key k, bool shift, bool keep)
    {
        if (Over && k is not (Key.O or Key.Home or Key.Key0 or Key.Kp0 or Key.Q or Key.E)) return false;
        switch (k)
        {
            case Key.Space: if (_page != null) ToggleControls(); else TogglePause(); return true;
            case Key.O or Key.Home or Key.Key0 or Key.Kp0: if (GivesBack && _eye.Wanted > _eye.Whole.Across * 0.98f) FollowAgain(); /* pressed again: back to the fight */ else { Sends(); _eye.ShowWhole(); } return true;
            case Key.Q or Key.E when _puts >= 0: TurnPut(k == Key.Q ? -1 : 1); return true;
            case Key.Q: if (Touches()) _eye.Go(turn: 55); return true;
            case Key.E: if (Touches()) _eye.Go(turn: -55); return true;
            case Key.X: Do("Stop"); return true;
            case Key.B: Do("Back up"); return true;
            case Key.T: Do("Turn"); return true;
            case Key.V: Do("Defensive"); return true;
            case Key.R: Do("Retreat"); return true;
            case Key.C: Do("Quiet"); return true;
            case Key.N: Do("Attack"); return true;
            case Key.F: if (FollowKey) FollowAgain(); else Do("Field"); return true;
            case Key.H: Do("Hold beam"); return true;
            case Key.L: Do("Launch"); return true;
            case Key.G: if (_chosen.Count > 1) Do("Formation"); else Refuse("Choose several ships first", Pointer); return true;
            case Key.K: Do("Strike"); return true;
            case Key.Y when CanLetGo: LetThemGo(); return true;
            case Key.Escape when MenuUp: _menu = []; _right = false; _rightMark = -2; return true;
            case Key.Escape: if (_page != null || !_backing && !_turns && !_holds && !_strikes && Nobody) ToggleControls(); else if (_backing || _turns || _holds || _strikes) _backing = _turns = _holds = _strikes = false; else Choose([]); return true;
            case >= Key.Key1 and <= Key.Key9: return Numbered((int)(k - Key.Key1), keep, shift);
        }
        return false;
    }

    List<Rules.ShipView> Own() => _view.Ships.Where(s => s.Side == Side).ToList();

    /// <summary>Tab: the next ship that has nothing to do, else the next one.</summary>
    void Idle1()
    {
        var own = _numbered.Where(Mine).ToArray(); if (own.Length == 0) return; int at = _chosen.Count == 0 ? -1 : Array.IndexOf(own, _chosen[0]); var next = Enumerable.Range(1, own.Length).Select(i => own[(at + i + own.Length) % own.Length]).ToArray(); int idle = next.FirstOrDefault(i => OrderOf(i) == null && (_view.Ship(i).State & 4) == 0 && !Docked(i), next[0]); Restores(true); Choose([idle]);
    }

    Rules.SpaceBehaviour NextBehaviour() => BehaviourOf(_view.Ship(_chosen[0])) switch { Rules.SpaceBehaviour.Defensive => Rules.SpaceBehaviour.Aggressive, Rules.SpaceBehaviour.Aggressive => Rules.SpaceBehaviour.Passive, _ => Rules.SpaceBehaviour.Defensive };
    void Behave()
    {
        if (_chosen.Count == 0) return; var next = NextBehaviour();
        Give(_chosen.Select(i => Rules.SpaceOrder.Behave(i, next)).ToArray());
    }
}
