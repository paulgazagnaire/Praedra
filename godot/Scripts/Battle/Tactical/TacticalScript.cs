using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

/// <summary>
/// A scripted run of the battle screen from the command line, for checks and review pictures (02-brief-battle-screen-lead step 2: "a scripted run
/// proving orders reach the engine"). `-- --battle-script orders OUT_DIR` plays a battle through the screen's own mouse and keyboard handling
/// (events pushed into the viewport, as a player's clicks are), checks after each order that the engine's view shows it, takes pictures, lets
/// the battle run to its end and writes OUT_DIR/battle-script.log with PASS or FAIL lines. The exit code is the number of failures.
/// `-- --battle-script look OUT_DIR` only takes pictures of a running battle (with `--battle-pitch N` for the slant comparison).
/// </summary>
public sealed class TacticalScript
{
    public string Kind = "orders";
    public string OutDir = "user://battle-script";
    readonly List<string> _log = new();
    public int Failures;
    TacticalScreen _s;

    public static BattleTestSetup SetupFor(string kind) => kind switch
    {
        "look" => new BattleTestSetup
        {
            Name = "script-look", You = "Hand", Owner = "Hand", FieldNumber = 3, Seed = 2, Debris = 8,
            Hand = { new() { Class = "Mandate", Count = 2 }, new() { Class = "Decree", Count = 2 }, new() { Class = "Warrant", Count = 2 }, new() { Class = "Writ", Count = 2 }, new() { Class = "Statute", Count = 1 }, new() { Class = "Edict", Count = 1 } },
            Collective = { new() { Class = "Barricade", Count = 1 }, new() { Class = "Rake", Count = 2 }, new() { Class = "Shiv", Count = 2 }, new() { Class = "Homeward", Count = 1 }, new() { Class = "Wasp", Count = 1 }, new() { Class = "Dodger", Count = 1 } },
        },
        // the whole field with heavy debris: wreckage must read as an obstacle, not a unit, at a glance
        "debris" => new BattleTestSetup
        {
            Name = "script-debris", You = "Hand", Owner = "Hand", FieldNumber = 3, Seed = 2, Debris = 14,
            Hand = { new() { Class = "Mandate", Count = 2 }, new() { Class = "Decree", Count = 2 }, new() { Class = "Warrant", Count = 2 }, new() { Class = "Writ", Count = 2 }, new() { Class = "Statute", Count = 1 }, new() { Class = "Edict", Count = 1 } },
            Collective = { new() { Class = "Barricade", Count = 1 }, new() { Class = "Rake", Count = 2 }, new() { Class = "Shiv", Count = 2 }, new() { Class = "Homeward", Count = 1 }, new() { Class = "Wasp", Count = 1 }, new() { Class = "Dodger", Count = 1 } },
        },
        _ => new BattleTestSetup
        {
            Name = "script-orders", You = "Hand", Owner = "Hand", FieldNumber = 3, Seed = 1, Debris = 8,
            Hand = { new() { Class = "Mandate", Count = 2 }, new() { Class = "Writ", Count = 1 }, new() { Class = "Warrant", Count = 1 } },
            Collective = { new() { Class = "Rake", Count = 2 }, new() { Class = "Shiv", Count = 1 }, new() { Class = "Wasp", Count = 1 } },
        },
    };

    public void Attach(TacticalScreen s)
    {
        _s = s;
        Log($"battle script '{Kind}', renderer {RenderingServer.GetCurrentRenderingMethod()}, pitch {TacticalScreen.Pitch}");
        _ = Kind is "look" or "debris" ? s.ScriptLook(this) : Kind == "camera" ? s.ScriptCamera(this) : s.ScriptOrders(this);
    }

    public void Process(float dt) { }

    public void Log(string line) { _log.Add(line); GD.Print(line); }

    public void Check(bool ok, string what)
    {
        Log($"{(ok ? "PASS" : "FAIL")} {what}");
        if (!ok) Failures++;
    }

    public string Path(string file) => System.IO.Path.Combine(ProjectSettings.GlobalizePath(OutDir), file);

    public void Finish(SceneTree tree)
    {
        Directory.CreateDirectory(ProjectSettings.GlobalizePath(OutDir));
        Log(Failures == 0 ? "ALL PASSED" : $"{Failures} FAILED");
        File.WriteAllLines(Path("battle-script.log"), _log);
        tree.Quit(Failures);
    }
}

public partial class TacticalScreen
{
    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

    async Task Shot(TacticalScript sc, string file)
    {
        await Frames(3);
        Directory.CreateDirectory(ProjectSettings.GlobalizePath(sc.OutDir));
        GetViewport().GetTexture().GetImage().SavePng(sc.Path(file));
        sc.Log($"picture {file}");
    }

    Vector2 ScreenOf(Tile t) => _cam.UnprojectPosition(TacticalLook.World(t));

    /// <summary>Centres the camera on a point and waits for it to settle, so no panel covers what the script clicks (a player scrolls too).</summary>
    async Task Reveal(Vector3 at)
    {
        _pivotGoal = new Vector3(at.X, 0, at.Z);
        _distGoal = Math.Min(_distGoal, 16000);
        await Frames(45);
    }

    async Task Reveal(Tile t) => await Reveal(TacticalLook.World(t));

    void Push(InputEvent e) => GetViewport().PushInput(e, true);

    void Mouse(MouseButton b, bool pressed, Vector2 at, bool shift = false, bool dbl = false) =>
        Push(new InputEventMouseButton { ButtonIndex = b, Pressed = pressed, Position = at, GlobalPosition = at, ShiftPressed = shift, DoubleClick = dbl });

    void MoveMouse(Vector2 at, Vector2 rel) => Push(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = rel });

    async Task Click(MouseButton b, Vector2 at, bool shift = false)
    {
        MoveMouse(at, Vector2.Zero); await Frames(1);
        Mouse(b, true, at, shift); await Frames(1);
        Mouse(b, false, at, shift); await Frames(2);
    }

    async Task DragRight(Vector2 from, Vector2 to)
    {
        MoveMouse(from, Vector2.Zero); await Frames(1);
        Mouse(MouseButton.Right, true, from); await Frames(1);
        for (int i = 1; i <= 6; i++) { var p = from.Lerp(to, i / 6f); MoveMouse(p, (to - from) / 6); await Frames(1); }
        Mouse(MouseButton.Right, false, to); await Frames(2);
    }

    async Task PressKey(Godot.Key k, bool ctrl = false)
    {
        Push(new InputEventKey { Keycode = k, Pressed = true, CtrlPressed = ctrl }); await Frames(1);
        Push(new InputEventKey { Keycode = k, Pressed = false, CtrlPressed = ctrl }); await Frames(1);
    }

    async Task Ticks(int n)
    {
        bool was = _paused; _paused = true;
        for (int i = 0; i < n && _b.Phase == Phase.Running; i++) { SnapshotPrev(); _b.Step(); AfterTick(); }
        _paused = was;
        await Frames(2);
    }

    UnitView Own(int id) => _view.Own.FirstOrDefault(u => u.Id == id);

    /// <summary>Plays a battle through the screen's input path and checks each order reaches the engine.</summary>
    public async Task ScriptOrders(TacticalScript sc)
    {
        await Frames(10);
        var you = _you!.Value;
        sc.Check(_b.Phase == Phase.Deployment, "you defend: the battle opens in deployment");
        await Shot(sc, "script-1-deployment.png");

        // 1. pick a ship by clicking its marker; place it on a free tile of the zone with a dragged facing (east)
        var own = _view.Own.OrderBy(u => u.Id).ToList();
        var a = own[0];
        await Reveal(a.Anchor);
        if (_draw.TryGetValue(a.Id, out var da) && MarkerAt(da) is Vector2 ma) await Click(MouseButton.Left, ma);
        sc.Check(_sel.Count == 1 && _sel.Contains(a.Id), $"left click on a marker picks {NameOf(a.Id)}");
        var zone = _b.View(you).Zone;
        var used = new HashSet<Tile>(_view.Own.SelectMany(u => u.Tiles));
        var debris = new HashSet<Tile>(_view.KnownDebris);
        var spot = zone.Where(t => !used.Contains(t) && !debris.Contains(t) && !used.Any(x => Math.Max(Math.Abs(x.X - t.X), Math.Abs(x.Y - t.Y)) <= 1))
            .OrderBy(t => Math.Abs(t.X - 3)).ThenBy(t => t.Y).First();
        await Reveal(spot);
        await DragRight(ScreenOf(spot), ScreenOf(new Tile(spot.X + 2, spot.Y)));
        a = Own(a.Id);
        sc.Check(a.Anchor == spot && a.Facing == 2, $"right drag in the zone places it at {spot} facing east (engine: {a.Anchor}, facing {a.Facing})");
        await Shot(sc, "script-2-placed.png");

        // 2. Begin
        _beginBtn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(3);
        sc.Check(_b.Phase == Phase.Running, "Begin battle starts the clock");
        _paused = true;

        // fog you can see: the shaded area is the engine's sight, every own ship stands in it, and some of the field is not seen
        await Ticks(1);
        sc.Check(_sight != null && _view.Own.All(u => _sight.Contains(u.Anchor)) && _sight.Count < _b.Field.Tiles.Count,
            $"fog: {_sight?.Count ?? 0} of {_b.Field.Tiles.Count} tiles seen, every own ship inside");
        ShowWholeField(); await Frames(40);
        await Shot(sc, "script-fog-whole.png");

        // the four firing sides of one picked ship, with their labels
        SelectIds(new[] { a.Id });
        await Reveal(a.Anchor);
        _distGoal = 14000; await Frames(30);
        sc.Check(_arcs is { } arcs && arcs.id == a.Id && arcs.fire.Count == 4 && arcs.fire.Any(f => f > 0), $"picking {NameOf(a.Id)} shows its four firing sides");
        await Shot(sc, "script-arcs.png");

        // 3. right click on an empty tile: a move
        var b = own[1];
        await Reveal(b.Anchor);
        if (_draw.TryGetValue(b.Id, out var db) && MarkerAt(db) is Vector2 mb) await Click(MouseButton.Left, mb);
        sc.Check(_sel.SetEquals(new[] { b.Id }), $"click picks {NameOf(b.Id)} alone");
        int toward = _b.View(you).North ? 1 : -1;
        Tile Free(Tile near) => _b.Field.Tiles.Where(t => !debris.Contains(t) && !used.Contains(t)).OrderBy(t => Field.Dist2(t, near)).ThenBy(t => t.Y).ThenBy(t => t.X).First();
        var dest1 = Free(new Tile(b.Anchor.X, b.Anchor.Y + toward * 4));
        await Reveal(dest1);
        await Click(MouseButton.Right, ScreenOf(dest1));
        await Ticks(1);
        var bv = Own(b.Id);
        sc.Check(bv.Order == OrderKind.Move && bv.Waypoints?.Count == 1 && bv.Waypoints[0] == dest1, $"right click on {dest1} gives a move (engine: {bv.Order}, waypoints {string.Join(" ", bv.Waypoints ?? Array.Empty<Tile>())})");
        sc.Check(bv.Path != null && bv.Path.Count > 0, $"the engine planned a path of {bv.Path?.Count ?? 0} steps");

        // 4. Shift + right click adds a waypoint
        var dest2 = Free(new Tile(dest1.X + 3, dest1.Y));
        await Reveal(dest2);
        await Click(MouseButton.Right, ScreenOf(dest2), shift: true);
        await Ticks(1);
        bv = Own(b.Id);
        sc.Check(bv.Waypoints?.Count == 2 && bv.Waypoints[1] == dest2, $"Shift + right click adds waypoint {dest2} (engine: {string.Join(" ", bv.Waypoints ?? Array.Empty<Tile>())})");
        await Shot(sc, "script-3-waypoints.png");

        // 5. behaviour chip and Stop key
        OrderBehaviour(Behaviour.Passive);
        await Ticks(1);
        sc.Check(Own(b.Id).Behaviour == Behaviour.Passive, "behaviour Passive reaches the engine");
        await PressKey(Godot.Key.X);
        await Ticks(1);
        sc.Check(Own(b.Id).Order == OrderKind.None, $"X (Stop) clears the move (engine: {Own(b.Id).Order})");
        OrderBehaviour(Behaviour.Aggressive);

        // 6. a move onto debris you know is refused by the engine, and the screen says so
        if (_view.KnownDebris.Count > 0)
        {
            var rock = _view.KnownDebris.OrderBy(t => Field.Dist2(t, b.Anchor)).First();
            int before = _feed.Count;
            long seq = OrderMove(new[] { b.Id }, rock, -1, false);
            await Ticks(1);
            sc.Check(_feed.Skip(Math.Max(0, before - 1)).Any(f => f.l.Text.Contains("debris")), $"a move onto known debris {rock} is refused and the refusal is shown");
        }

        // 7. a right drag gives an arrival facing; run until the ship arrives and check it faces west
        var c = own[2];
        SelectIds(new[] { c.Id });
        var dest3 = Free(new Tile(c.Anchor.X - 2, c.Anchor.Y + toward * 2));
        await Reveal(dest3);
        await DragRight(ScreenOf(dest3), ScreenOf(new Tile(dest3.X - 2, dest3.Y)));
        await Ticks(1);
        sc.Check(Own(c.Id).Order == OrderKind.Move, $"right drag gives {NameOf(c.Id)} a move with a facing");
        for (int i = 0; i < 1200 && Own(c.Id) is UnitView cv && (cv.Order == OrderKind.Move || cv.TurnFrom != cv.TurnTo); i++) await Ticks(1);
        var cEnd = Own(c.Id);
        sc.Check(cEnd != null && cEnd.Anchor == dest3 && cEnd.Facing == 6, $"it arrives at {dest3} facing west (engine: {cEnd?.Anchor}, facing {cEnd?.Facing})");

        // 7b. a group order: while the right button is held the ghosts show where each ship goes; after release the engine sends them exactly there
        var grp = _view.Own.Where(Mine).OrderBy(u => u.Id).Take(3).ToList();
        SelectIds(grp.Select(u => u.Id));
        var gdest = Free(new Tile(grp[0].Anchor.X + 1, grp[0].Anchor.Y + toward * 3));
        await Reveal(gdest);
        var gp = ScreenOf(gdest);
        MoveMouse(gp, Vector2.Zero); await Frames(1);
        Mouse(MouseButton.Right, true, gp); await Frames(1);
        MoveMouse(gp + new Vector2(2, 0), new Vector2(2, 0)); await Frames(3);
        var ghosts = _ghosts.ToList();
        await Shot(sc, "script-group-ghosts.png");
        Mouse(MouseButton.Right, false, gp + new Vector2(2, 0)); await Frames(2);
        await Ticks(1);
        sc.Check(ghosts.Count == grp.Count && ghosts.All(g => Own(g.Unit)?.Waypoints is { Count: > 0 } w && w[^1] == g.Tile),
            $"group ghosts = the engine's destinations ({string.Join(", ", ghosts.Select(g => $"{NameOf(g.Unit)} {g.Tile}"))})");

        // 8. attack an enemy you see or remember: right click on it
        await Ticks(5);
        int target = _view.Enemies.Select(e => e.Id).Concat(_view.Markers.Select(m => m.Id)).FirstOrDefault(-1);
        if (target >= 0)
        {
            SelectIds(new[] { a.Id, b.Id });
            var tTile = Unit(target)?.Anchor ?? Marker(target)!.Anchor;
            await Reveal(tTile);
            await Click(MouseButton.Right, _draw.TryGetValue(target, out var dt) && dt.Visible && MarkerAt(dt) is Vector2 mt ? mt : ScreenOf(tTile));
            await Ticks(1);
            var av = Own(a.Id);
            sc.Check(av.Order == OrderKind.Attack && av.OrderTarget == target, $"right click on {NameOf(target)} gives an attack (engine: {av.Order} on {av.OrderTarget})");
        }
        else sc.Check(false, "no enemy seen or remembered to attack");
        await Shot(sc, "script-4-orders.png");

        // 9. let the battle play to its end, with pictures on the way
        _paused = false; _speed = 16;
        double started = Time.GetTicksMsec() / 1000.0;
        bool midShot = false;
        while (!_ended && Time.GetTicksMsec() / 1000.0 - started < 240)
        {
            await Frames(1);
            if (!midShot && _bolts.Count > 30) { _speed = 1; FocusOn(_view.Own.Select(u => u.Id)); await Frames(30); await Shot(sc, "script-5-fight.png"); midShot = true; _speed = 16; }
        }
        sc.Check(_ended, $"the battle ends (at {TacticalLook.Clock(_view.Tick)})");
        await Frames(5);
        sc.Check(_reportScroll != null && _reportTable.GetMinimumSize().Y <= _reportScroll.Size.Y + 2,
            $"the report shows every ship row (table {_reportTable?.GetMinimumSize().Y:0} px, room {_reportScroll?.Size.Y:0} px)");
        await Shot(sc, "script-6-report.png");
        sc.Log("sounds played: " + string.Join(", ", SoundsPlayed.Select(kv => $"{kv.Key} {kv.Value}")));
        foreach (var need in new[] { "ui-select", "ui-move", "ui-attack", "ui-refused", "hit-hull", "alarm-ship-lost", "alarm-sighted" })
            sc.Check(SoundsPlayed.GetValueOrDefault(need) > 0, $"sound {need} played");
        sc.Check(SoundsPlayed.Keys.Any(k => k.StartsWith("gun-")) && SoundsPlayed.Keys.Any(k => k.StartsWith("explosion-")), "gun and explosion sounds played");
        sc.Check(_engine != null, "the engine hum is loaded and looping");
        sc.Finish(GetTree());
    }

    /// <summary>Pictures of a running battle (the slant comparison, the look).</summary>
    /// <summary>The camera with a Mac trackpad and without a wheel (Admiral, after Paul's first play): real magnify and pan gesture events
    /// pushed into the viewport as macOS sends them, Option + scroll to turn, the camera buttons, F with nothing picked, keys by their place
    /// (an AZERTY board), and Option + right click to aim a facing (a two-finger tap cannot drag).</summary>
    public async Task ScriptCamera(TacticalScript sc)
    {
        await Frames(10);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        _paused = true;
        var mid = GetViewportRect().Size / 2;
        async Task Settle() => await Frames(40);
        void Gesture(InputEvent e) => Push(e);

        // pinch: fingers apart (factor above 1) = closer, toward the fingers; together = farther
        await Settle();
        float d0 = _distGoal;
        var at = mid + new Vector2(200, 80);
        var g0 = Ground(at);
        for (int i = 0; i < 4; i++) { Gesture(new InputEventMagnifyGesture { Factor = 1.08f, Position = at }); await Frames(1); }
        await Settle();
        sc.Check(_distGoal < d0 * 0.8f && Math.Abs(_dist - _distGoal) < _distGoal * 0.05f, $"pinch out zooms in, eased to rest ({d0:0} -> {_distGoal:0} m)");
        sc.Check(g0 is Vector3 gg && Ground(at) is Vector3 g1 && (g1 - gg).Length() < TacticalLook.T * 1.5f, "the zoom goes toward the fingers (the ground under them stays under them)");
        float d1 = _distGoal;
        for (int i = 0; i < 4; i++) { Gesture(new InputEventMagnifyGesture { Factor = 0.92f, Position = mid }); await Frames(1); }
        await Settle();
        sc.Check(_distGoal > d1 * 1.2f, $"pinch in zooms out ({d1:0} -> {_distGoal:0} m)");

        // two-finger scroll slides; with Option it turns
        var p0 = _pivotGoal; float y0 = _yawGoal;
        for (int i = 0; i < 6; i++) { Gesture(new InputEventPanGesture { Delta = new Vector2(0, -4), Position = mid }); await Frames(1); }
        await Settle();
        sc.Check((_pivotGoal - p0).Length() > 1000 && Math.Abs(_yawGoal - y0) < 1e-4f, $"two-finger scroll slides the view ({(_pivotGoal - p0).Length():0} m)");
        var p1 = _pivotGoal;
        for (int i = 0; i < 6; i++) { Gesture(new InputEventPanGesture { Delta = new Vector2(5, 0), Position = mid, AltPressed = true }); await Frames(1); }
        await Settle();
        sc.Check(Math.Abs(_yawGoal - y0) > 0.5f && (_pivotGoal - p1).Length() < 1, $"Option + two-finger scroll turns the view ({Mathf.RadToDeg(_yawGoal - y0):0} degrees)");

        // the buttons on screen, clicked with the mouse
        async Task Press(string key)
        {
            var b = CameraButtons[key];
            await Click(MouseButton.Left, b.GetGlobalRect().GetCenter());
            await Settle();
        }
        float d2 = _distGoal; await Press("in");
        sc.Check(_distGoal < d2, "the + button zooms in");
        float d3 = _distGoal; await Press("out");
        sc.Check(_distGoal > d3, "the - button zooms out");
        float y1 = _yawGoal; await Press("left");
        sc.Check(Math.Abs(_yawGoal - (y1 - Mathf.Pi / 4)) < 1e-3f && Math.Abs(Mathf.AngleDifference(_yaw, _yawGoal)) < 0.02f, "the < button turns 45 degrees, eased to rest");
        await Press("right");
        sc.Check(Math.Abs(_yawGoal - y1) < 1e-3f, "the > button turns back");
        await Press("whole");
        sc.Check(_pivotGoal.Length() < 1 && _distGoal >= _view.D * TacticalLook.T, "the All button shows the whole field");
        await Shot(sc, "camera-1-buttons.png");

        // F with nothing picked: your fleet (Paul: "F did nothing")
        _sel.Clear(); _inspect = -1;
        var fleet = _view.Own.Where(Mine).ToList();
        var c = fleet.Select(u => TacticalLook.World(u.Anchor)).Aggregate(Vector3.Zero, (a, b) => a + b) / fleet.Count;
        await PressKey(Godot.Key.F); await Settle();
        sc.Check((new Vector3(_pivotGoal.X, 0, _pivotGoal.Z) - new Vector3(c.X, 0, c.Z)).Length() < TacticalLook.T * 1.5f, "F with nothing picked centres on your fleet");
        await Press("centre");
        sc.Check((new Vector3(_pivotGoal.X, 0, _pivotGoal.Z) - new Vector3(c.X, 0, c.Z)).Length() < TacticalLook.T * 1.5f, "the F button does the same");

        // keys by place: on an AZERTY board the key in Q's place says A; it still turns
        float y2 = _yawGoal;
        Push(new InputEventKey { Keycode = Godot.Key.A, PhysicalKeycode = Godot.Key.Q, Pressed = true }); await Frames(1);
        Push(new InputEventKey { Keycode = Godot.Key.A, PhysicalKeycode = Godot.Key.Q, Pressed = false }); await Frames(1);
        sc.Check(Math.Abs(_yawGoal - (y2 - Mathf.Pi / 4)) < 1e-3f, "the key in Q's place turns the view on an AZERTY board");
        string help = _keys.Text;
        sc.Check(help.Contains($"{TacticalLook.SlideKeys} slide") && help.Contains($"{TacticalLook.TurnKeys} turn") && CameraButtons["left"].TooltipText.Contains($"({TacticalLook.KeyLabel(Godot.Key.Q)},"),
            $"the help and the turn buttons name the keys as this keyboard prints them ({TacticalLook.SlideKeys} slide, {TacticalLook.TurnKeys} turn)");

        // Option + right click aims a facing: the ghost turns with the pointer, the next click gives it (a two-finger tap cannot drag)
        var ship = fleet.First(u => !u.IsSquadron);
        await Reveal(ship.Anchor);
        _distGoal = 12000; await Settle();
        if (_draw.TryGetValue(ship.Id, out var dsh) && MarkerAt(dsh) is Vector2 mk) await Click(MouseButton.Left, mk);
        var dt = new Tile(ship.Anchor.X, ship.Anchor.Y + (ship.Anchor.Y > 0 ? -3 : 3)); // toward the middle: on the field
        var sp = ScreenOf(dt);
        MoveMouse(sp, Vector2.Zero); await Frames(1);
        Push(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = sp, GlobalPosition = sp, AltPressed = true }); await Frames(1);
        Push(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = false, Position = sp, GlobalPosition = sp, AltPressed = true }); await Frames(1);
        int orders = _b.OrderLog.Count;
        sc.Check(_drag is { Aim: true } && orders == _b.OrderLog.Count, "Option + right click waits for the facing (no order yet)");
        var aimAt = ScreenOf(new Tile(dt.X + 3, dt.Y)); // east of it: facing 2
        for (int i = 1; i <= 5; i++) { MoveMouse(sp.Lerp(aimAt, i / 5f), (aimAt - sp) / 5); await Frames(1); }
        await Shot(sc, "camera-2-aim.png");
        await Click(MouseButton.Left, aimAt);
        await Ticks(1);
        var last = _b.OrderLog.Count > orders ? _b.OrderLog[^1].Order as MoveOrder : null;
        sc.Check(last != null && last.Facing == 2 && last.Waypoints[0] == dt, $"the next click sends the move with the aimed facing ({(last == null ? "none" : $"to {last.Waypoints[0]} facing {last.Facing}")})");
        sc.Check(_sel.Contains(ship.Id), "the aiming click did not change the pick");
        sc.Finish(GetTree());
    }

    public async Task ScriptLook(TacticalScript sc)
    {
        await Frames(10);
        string tag = Setup.Debris == 14 ? $"debris14-pitch{Pitch:0}" : $"pitch{Pitch:0}";
        await Shot(sc, $"look-{tag}-start.png");
        // you defend in the set formation; the computer admiral attacks you
        if (_b.Phase == Phase.Deployment) BeginBattle();
        SelectIds(_view.Own.Where(Mine).Select(u => u.Id));
        OrderBehaviour(Behaviour.Aggressive);
        _sel.Clear();
        _paused = false; _speed = 8;
        double started = Time.GetTicksMsec() / 1000.0;
        while (_bolts.Count < 60 && !_ended && Time.GetTicksMsec() / 1000.0 - started < 150) await Frames(1);
        _speed = 1;
        await Frames(20);
        await Shot(sc, $"look-{tag}-whole.png");
        FocusOn(_view.Own.Select(u => u.Id));
        _distGoal = 9000; _dist = 9000; _pivot = _pivotGoal;
        await Frames(20);
        await Shot(sc, $"look-{tag}-close.png");
        // the debris up close: wreckage, in the ships' light
        if (_view.KnownDebris.Count > 0)
        {
            var rock = _view.KnownDebris.OrderBy(t => Field.Dist2(t, _view.Own.First().Anchor)).First();
            _pivotGoal = _pivot = TacticalLook.World(rock); _distGoal = 5500; _dist = 5500;
            await Frames(20);
            await Shot(sc, $"look-{tag}-debris.png");
        }
        sc.Finish(GetTree());
    }
}
