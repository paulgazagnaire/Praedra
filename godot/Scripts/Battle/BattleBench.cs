using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;
using Praedra.Core.Battle;

namespace PraedraViewer.Battle;

/// <summary>
/// The battle drawing test (tactical battle, step 1): how big a space battle this computer draws smoothly. Screens only: no rule is
/// decided here, ships fly on a fixed pattern and shots are decoration. It draws 20, then 40, then 80 capital ships of both sides with
/// every squadron their carriers hold and their guns firing at the rate the data gives (guns / reload of every battery), watched from
/// the battle's fixed slant at two distances, and measures the frame time. Results are shown on screen and written to
/// user://battle-drawing-test.txt. Reached from the start screen ("Battle drawing test") or `-- --battle-bench`.
///
/// Each stage runs twice: "full" draws every ship and craft with its full model at every distance; "light" swaps far capital ships to
/// their lower-detail versions (the same model with small parts left out, ShipModels.Spawn) and draws fighters as simple darts
/// (12 triangles), which is what the battle screen will do if "full" is too slow.
/// </summary>
public partial class BattleBench : Control
{
    public event Action Done;

    // the stages the brief asks for (02-brief-battle-screen-lead step 1): capital ships on the field, both sides together
    static readonly int[] Stages = { 20, 40, 80 };
    float Settle = 2f, Measure = 7f;                // seconds per phase: let the scene settle, then measure (`--bench-fast`: 0.5 and 1.5, for checks)
    const float Tile = 1000f;                       // metres a tile (design brief audit 4, proposed)
    const float FieldRadius = 15 * Tile;            // a normal field, 30 tiles across (design brief audit 3, proposed)
    const float Slant = 50f;                        // camera pitch below the horizon, degrees: X-COM's fixed slant (to be proposed in step 2)
    const float FighterShow = 6f;                   // fighters drawn six times their true size, so a 10 m craft is visible from the battle camera
    const int Craft = 12;                           // craft in a squadron (weapons.csv: a squadron's batteries have 12 guns)
    const float BoltSpeed = 4000f;                  // m/s, decoration only

    // A plausible fleet: the classes each side would bring, in turn. Bench data only (not a rule): it picks which models to draw.
    static readonly string[] HandMix = { "Edict", "Mandate", "Decree", "Warrant", "Writ", "Mandate II", "Decree II", "Statute", "Injunction", "Writ",
        "Mandate", "Decree", "Subpoena", "Warrant", "Tender", "Bond", "Mandate II", "Decree", "Writ", "Indenture" };
    static readonly string[] CollMix = { "Barricade", "Homeward", "Rake", "Shiv", "Wasp", "Jubilee", "Dodger", "Rake", "Snare", "Wasp",
        "Hauler", "Nest", "Shiv", "Mender", "Grudge", "Rake", "Homeward", "Wasp", "Ark", "Dodger" };
    static readonly string[] HandFighters = { "Gleaner", "Sickle", "Thresher", "Winnower" };
    static readonly string[] CollFighters = { "Swift", "Fang", "Ox", "Breaker" };

    sealed class Ship { public Node3D Node; public CombatClass C; public bool Hand; public Vector3 Home; public float Phase; public double ShotDebt; public float ShotsPerSec; }
    sealed class Squad { public string Cls; public bool Hand; public Ship Carrier; public Vector3 Centre; public float Phase, Radius; public int Group, Slot; }
    sealed class Bolt { public Vector3 From, To; public float T, Life; public bool Hand; }
    sealed class Result { public int Capitals, Squads, CraftN, Bolts; public string Detail, View; public double Fps, Low1, Worst, Update; public long Draws, Prims, Objects; }

    Node3D _world;
    Camera3D _cam;
    Label _status, _table;
    readonly List<Ship> _ships = new();
    readonly List<Squad> _squads = new();
    readonly List<Bolt> _bolts = new();
    readonly Dictionary<(string, bool), (MultiMeshInstance3D full, MultiMeshInstance3D light, List<Squad> list)> _fighterSets = new();
    MultiMeshInstance3D _boltsMesh, _flashMesh;
    readonly List<(Vector3 at, float t)> _flashes = new();
    float[] _boltBuf, _flashBuf;                    // reused every frame: transform (12 floats) + colour (4) per instance
    readonly Dictionary<(string, bool), float[]> _craftBuf = new();
    readonly List<double> _updateMs = new();        // the test's own per-frame work (moving ships, craft and shots), kept apart from drawing
    int _boltPeak;
    List<Ship> _hand, _coll;
    readonly List<Result> _results = new();
    readonly List<double> _frames = new();
    readonly List<(ulong d, ulong p, ulong o)> _info = new();
    int _stage = -1; int _phase; float _clock; bool _light; bool _finished; float _camAngle;
    readonly RandomNumberGenerator _rng = new() { Seed = 7 }; // screens only, decoration: never the core's GameRng
    DisplayServer.VSyncMode _oldVsync;
    string _renderer; bool _second;
    string OtherMode => _renderer == "gl_compatibility" ? "mobile" : "gl_compatibility";
    Button _again;
    PanelContainer _panel;
    // the last case (Admiral 2026-12-13): the real battle screen, 20 v 20, with a third of the ships drawn burning, so the numbers cover
    // the feel pass (hits, fires, smoke, wrecks, drives, backdrop). Settles at 4x so the fleets meet, then measures at 1x.
    TacticalScreen _feel; int _feelPhase; bool _feelDone; int _feelPuffPeak, _ringPeak, _wordPeak; string _feelBackdrop;
    const float FeelSettle = 12f;
    const string ResultFile = "user://battle-drawing-test.txt", FirstPassFile = "user://battle-drawing-test-first.txt";

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _renderer = RenderingServer.GetCurrentRenderingMethod();
        var args = OS.GetCmdlineUserArgs(); _second = args.Contains("--bench-second");
        if (args.Contains("--bench-fast")) { Settle = 0.5f; Measure = 1.5f; }
        // `--bench-shot FILE SECONDS`: a screenshot that many seconds in (checks and review)
        for (int at = 0; at + 2 < args.Length; at++)
            if (args[at] == "--bench-shot" && double.TryParse(args[at + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out double secs))
            {
                string file = args[at + 1];
                GetTree().CreateTimer(secs).Timeout += () => { GetViewport().GetTexture().GetImage().SavePng(file); GD.Print("Saved screenshot " + file); };
            }
        _oldVsync = DisplayServer.WindowGetVsyncMode();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // measure the headroom, not the screen's refresh

        _world = new Node3D { Name = "BenchWorld" };
        AddChild(_world);
        var env = new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("06080c"), TonemapMode = Godot.Environment.ToneMapper.Linear } };
        _world.AddChild(env);
        _cam = new Camera3D { Fov = 40, Near = 20, Far = 200000, Current = true };
        _world.AddChild(_cam);
        _world.AddChild(Grid());
        _boltsMesh = Instances(BoltMesh(), 20000, true);
        _flashMesh = Instances(FlashMesh(), 4000, true);

        var panel = _panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.035f, 0.043f, 0.067f, 0.88f), ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 12, ContentMarginBottom = 12 });
        panel.Position = new Vector2(16, 16);
        AddChild(panel);
        var box = new VBoxContainer();
        panel.AddChild(box);
        _status = new Label { Text = "Battle drawing test" };
        _status.AddThemeFontOverride("font", Ui.WinFace); _status.AddThemeFontSizeOverride("font_size", 16); _status.AddThemeColorOverride("font_color", Look.Text);
        box.AddChild(_status);
        _table = new Label();
        _table.AddThemeFontOverride("font", Ui.Mono ?? ThemeDB.FallbackFont); _table.AddThemeFontSizeOverride("font_size", 13); _table.AddThemeColorOverride("font_color", Look.Text);
        box.AddChild(_table);
        var row = new HBoxContainer();
        box.AddChild(row);
        row.AddChild(Ui.Button("Back to the start screen", Back));
        // the game draws with Godot's Mobile renderer (Metal on a Mac), or with Compatibility (OpenGL) where that is missing; the same test in the
        // other one shows what that buys. It needs a restart, so the game starts itself again and this window closes.
        if (!_second)
        {
            _again = Ui.Button("Run again in the other drawing mode (" + (OtherMode == "mobile" ? "Mobile" : "Compatibility") + ")", Relaunch);
            _again.Visible = false;
            row.AddChild(_again);
        }
        NextStage();
    }

    public override void _ExitTree() => Restore();
    void Restore() => DisplayServer.WindowSetVsyncMode(_oldVsync);

    /// <summary>"Back to the start screen", also mid-test (the script check leaves during the feel case, as a player may).</summary>
    internal void Back() { Restore(); Done?.Invoke(); }

    /// <summary>Short phases (as `--bench-fast`), for the script check.</summary>
    internal void Fast() { Settle = 0.5f; Measure = 1.5f; }

    /// <summary>For the script check: the feel case's battle screen while it runs, else null.</summary>
    internal TacticalScreen FeelScreen => _feel;

    // ---------------------------------------------------------------- stages

    void NextStage()
    {
        // order: 20 full, 20 light, 40 full, 40 light, 80 full, 80 light
        _stage++;
        if (_stage >= Stages.Length * 2) { if (!_feelDone) StartFeel(); else Finish(); return; }
        _light = _stage % 2 == 1;
        Populate(Stages[_stage / 2]);
        _phase = 0; _clock = 0; _frames.Clear(); _info.Clear(); _updateMs.Clear();
    }

    void Populate(int capitals)
    {
        foreach (var s in _ships) s.Node.QueueFree();
        foreach (var f in _fighterSets.Values) f.full.QueueFree();
        _ships.Clear(); _squads.Clear(); _fighterSets.Clear(); _bolts.Clear(); _flashes.Clear(); _craftBuf.Clear(); _hand = _coll = null; _boltPeak = 0;
        var data = GameBoot.LoadData().NewBattle;
        _rng.Seed = 7; // the same scene for both variants
        int per = capitals / 2;
        for (int side = 0; side < 2; side++)
        {
            bool hand = side == 0;
            var mix = hand ? HandMix : CollMix;
            var fighters = hand ? HandFighters : CollFighters;
            int cols = Math.Max(4, (int)Math.Ceiling(Math.Sqrt(per * 2.0)));
            for (int i = 0; i < per; i++)
            {
                var c = data.Class(mix[i % mix.Length]);
                var node = ShipModels.Spawn(c.Name, far: _light);
                // the two fleets face each other from 12 and 6 o'clock, ships two tiles apart in loose rows
                int row = i / cols, col = i % cols;
                float x = (col - (cols - 1) / 2f) * 2 * Tile + (row % 2) * Tile;
                float z = (hand ? 1 : -1) * (FieldRadius * 0.55f + row * 2.2f * Tile);
                var pos = new Vector3(x, 0, z);
                node.Position = pos;
                node.Rotation = new Vector3(0, hand ? 0 : Mathf.Pi, 0); // bow -Z: the Hand at 6 o'clock (+Z) faces north
                _world.AddChild(node);
                double rate = 0; foreach (var b in c.Batteries) rate += b.Guns / (double)b.Reload;
                var ship = new Ship { Node = node, C = c, Hand = hand, Home = pos, Phase = _rng.Randf() * 6.28f, ShotsPerSec = (float)rate };
                _ships.Add(ship);
                for (int q = 0; q < c.FighterSquadrons; q++)
                    _squads.Add(new Squad { Cls = fighters[(i + q) % fighters.Length], Hand = hand, Carrier = ship, Phase = _rng.Randf() * 6.28f, Radius = 600 + _rng.Randf() * 2500 });
            }
        }
        foreach (var g in _squads.GroupBy(s => (s.Cls, s.Hand)).OrderBy(g => g.Key.Cls, StringComparer.Ordinal).ThenBy(g => g.Key.Hand))
        {
            var list = g.ToList();
            var m = ShipModels.Get(g.Key.Cls);
            var full = Instances(_light ? Dart(g.Key.Hand) : m?.Mesh ?? Dart(g.Key.Hand), list.Count * Craft, false);
            var light = full;
            for (int i = 0; i < list.Count; i++) list[i].Slot = i;
            _fighterSets[g.Key] = (full, light, list);
        }
    }

    void Finish()
    {
        _finished = true;
        _status.Text = "Battle drawing test: done. Take a screenshot of this window and send it.";
        string text = Report();
        // after a second run, the run it followed is shown above it
        if (_second && Godot.FileAccess.FileExists(FirstPassFile)) text = Godot.FileAccess.GetFileAsString(FirstPassFile) + "\n" + text;
        _table.Text = text;
        try
        {
            using (var f = Godot.FileAccess.Open(ResultFile, Godot.FileAccess.ModeFlags.Write)) f?.StoreString(text);
            if (!_second) using (var f = Godot.FileAccess.Open(FirstPassFile, Godot.FileAccess.ModeFlags.Write)) f?.StoreString(text);
            _table.Text += "\nSaved to " + ProjectSettings.GlobalizePath(ResultFile);
        }
        catch (Exception e) { _table.Text += "\nCould not save the file: " + e.Message; }
        GD.Print(text);
        Restore();
        if (_again != null) _again.Visible = true;
        if (OS.GetCmdlineUserArgs().Contains("--bench-quit")) GetTree().Quit();
    }

    string Report()
    {
        var sb = new StringBuilder();
        var size = DisplayServer.WindowGetSize();
        sb.AppendLine($"Praedra battle drawing test, {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine($"Computer: {OS.GetName()} {OS.GetModelName()}, {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()})");
        sb.AppendLine($"Renderer: {_renderer}, {RenderingServer.GetVideoAdapterApiVersion()}; window {size.X} x {size.Y} px; screen refresh {DisplayServer.ScreenGetRefreshRate():0} Hz; vsync off while measuring");
        sb.AppendLine("Fighters drawn " + FighterShow + "x true size; " + Craft + " craft a squadron; bolts from guns/reload of every battery");
        sb.AppendLine();
        sb.AppendLine("ships  squads  craft  shots  detail  view   fps avg  fps 1% low  worst ms  test ms  draws  triangles  verdict");
        foreach (var r in _results)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,5}  {1,6}  {2,5}  {3,5}  {4,-6}  {5,-5}  {6,7:0}  {7,10:0}  {8,8:0.0}  {9,7:0.0}  {10,5}  {11,8:0.0}M  {12}",
                r.Capitals, r.Squads, r.CraftN, r.Bolts, r.Detail, r.View, r.Fps, r.Low1, r.Worst, r.Update, r.Draws, r.Prims / 1e6, Verdict(r)));
        sb.AppendLine();
        sb.AppendLine("smooth = 1% low at 50 fps or more; playable = 30 or more; too slow = under 30. shots = most bolts in flight at once.");
        sb.AppendLine("full = every ship and craft at full detail at any distance; light = far ships lose their small parts, fighters are simple darts.");
        sb.AppendLine("test ms = this test's own work per frame (moving ships, craft and shots), not drawing.");
        if (_feelNote != null) sb.AppendLine(_feelNote);
        return sb.ToString();
    }

    void Relaunch()
    {
        var args = new List<string> { "--rendering-method", OtherMode, "--", "--battle-bench", "--bench-second" };
        args.AddRange(OS.GetCmdlineUserArgs().Where(a => a is "--bench-fast" or "--bench-quit"));
        int pid = OS.CreateInstance(args.ToArray());
        if (pid > 0) GetTree().Quit();
        else _status.Text = "Could not start the game again in the other drawing mode. The results above are saved.";
    }

    static string Verdict(Result r) => r.Low1 >= 50 ? "smooth" : r.Low1 >= 30 ? "playable" : "too slow";

    // ---------------------------------------------------------------- per frame

    void StartFeel()
    {
        Populate(0);
        _world.Visible = false; _cam.Current = false;
        var setup = new BattleTestSetup
        {
            Name = "drawing-test-feel", You = "Watch", Enemy = "Computer", Owner = "Neutral", Diameter = 24, Debris = 8, FieldNumber = 3, Seed = 3, Fog = false, Speed = 4,
        };
        foreach (var g in HandMix.Take(20).GroupBy(x => x)) setup.Hand.Add(new() { Class = g.Key, Count = g.Count() });
        foreach (var g in CollMix.Take(20).GroupBy(x => x)) setup.Collective.Add(new() { Class = g.Key, Count = g.Count() });
        // the burning third lives on this screen only and goes with it (a static flag leaked into the next real battle)
        _feel = new TacticalScreen { Setup = setup, BenchBurnThird = true };
        AddChild(_feel);
        MoveChild(_panel, -1);
        _feelPhase = 0; _clock = 0; _frames.Clear(); _info.Clear(); _updateMs.Clear(); _feelPuffPeak = 0; _ringPeak = 0; _wordPeak = 0;
        _feelBackdrop = setup.Backdrop;
    }

    void FeelProcess(double delta)
    {
        _clock += (float)delta;
        // phases: 0 settle at 4x (the fleets meet), 1 measure with stars and planet, 2 a short settle with the backdrop off, 3 measure again;
        // then at play zoom (14 km over the fight, backdrop on): 4 settle, 5 measure with ship rings and ground words, 6 settle, 7 measure with
        // them off (the screen before the rings), so the row pair shows what the rings cost (Admiral 2026-12-17)
        bool measuring = _feelPhase is 1 or 3 or 5 or 7;
        if (measuring)
        {
            _frames.Add(delta); _updateMs.Add(_feelPhase >= 5 ? _feel.RingsMs : 0);
            _info.Add((RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),
                RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
                RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame)));
            _boltPeak = Math.Max(_boltPeak, _feel.BoltsInFlight);
            _feelPuffPeak = Math.Max(_feelPuffPeak, _feel.PuffsShown);
            if (_feelPhase == 5) { _ringPeak = Math.Max(_ringPeak, _feel.RingsDrawn); _wordPeak = Math.Max(_wordPeak, _feel.GroundLabelsCount); }
        }
        float limit = measuring ? Measure : _feelPhase == 0 ? FeelSettle : Settle;
        _status.Text = $"Battle drawing test: the battle screen, 20 v 20, fog off, a third of the ships burning, backdrop {_feel.BackdropMode}{(_feelPhase >= 4 ? (_feel.BenchRingsOff ? ", play zoom, rings off" : ", play zoom, rings on") : "")}, {(measuring ? "measuring" : "settling")} ({(int)(limit - _clock) + 1} s). Last step.";
        if (_clock < limit) return;
        _clock = 0;
        if (!measuring)
        {
            if (_feelPhase == 0) _feel.BenchSpeed(1);
            if (_feelPhase is 4 or 6) _feel.BenchPlayZoom();
            _feelPhase++; _frames.Clear(); _info.Clear(); _updateMs.Clear(); _boltPeak = 0; return;
        }
        if (_frames.Count > 0)
        {
            var sorted = _frames.OrderBy(x => x).ToList();
            double p99 = sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(sorted.Count * 0.99) - 1)];
            _results.Add(new Result
            {
                Capitals = 40, Squads = _feel.SquadronsShown, CraftN = _feel.SquadronsShown * Craft, Detail = _feelPhase >= 5 ? "play" : "feel", View = _feelPhase >= 5 ? (_feel.BenchRingsOff ? "no rg" : "rings") : _feel.BackdropMode == "off" ? "no bg" : "bg",
                Fps = _frames.Count / _frames.Sum(), Low1 = 1.0 / p99, Worst = sorted[^1] * 1000, Bolts = _boltPeak, Update = _updateMs.Count > 0 ? _updateMs.Average() : 0,
                Draws = (long)_info.Average(i => (double)i.d), Prims = (long)_info.Average(i => (double)i.p), Objects = (long)_info.Average(i => (double)i.o),
            });
        }
        if (_feelPhase == 1) { _feel.SetBackdrop("off"); _feelPhase = 2; _table.Text = Report(); return; }
        if (_feelPhase == 3) { _feel.SetBackdrop(_feelBackdrop); _feel.BenchPlayZoom(); _feelPhase = 4; _table.Text = Report(); return; }
        if (_feelPhase == 5) { _feel.BenchRingsOff = true; _feel.BenchPlayZoom(); _feelPhase = 6; _table.Text = Report(); return; }
        _feelNote = $"feel = the real battle screen, 20 v 20 (computer admirals, fog off), a third of the ships drawn burning, {_feelPuffPeak} glow and smoke puffs at most; its camera, 1x; bg = stars and planet, no bg = backdrop off.\n"
            + $"play = the same battle at play zoom (14 km over the fight, backdrop on): rings = ship rings and ground words on ({_ringPeak} rings, {_wordPeak} ground words at most), no rg = the screen without them (hex outlines and markers); test ms on these rows = building the rings and words each frame.";
        _feel.QueueFree(); _feel = null; _feelDone = true;
        _world.Visible = true; _cam.Current = true;
        Finish();
    }
    string _feelNote;

    public override void _Process(double delta)
    {
        if (_feel != null) { FeelProcess(delta); return; }
        float dt = (float)delta;
        ulong t0 = Time.GetTicksUsec();
        if (_ships.Count > 0) Animate(dt);
        double upd = (Time.GetTicksUsec() - t0) / 1000.0;
        if (_finished) { Orbit(dt, FieldRadius * 2.2f, Vector3.Zero); return; }
        _clock += dt;
        bool wide = _phase < 2;
        Orbit(dt, wide ? FieldRadius * 2.2f : 6000f, wide ? Vector3.Zero : new Vector3(0, 0, FieldRadius * 0.45f));
        bool measuring = _phase == 1 || _phase == 3;
        if (measuring)
        {
            _frames.Add(delta); _updateMs.Add(upd);
            _info.Add((RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),
                RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
                RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame)));
        }
        float limit = _phase % 2 == 0 ? Settle : Measure;
        int n = Stages[Math.Min(_stage / 2, Stages.Length - 1)];
        _status.Text = $"Battle drawing test: {n} capital ships, {_squads.Count} squadrons, fighters {(_light ? "light" : "full")}, {(wide ? "whole field" : "close")} view, "
            + $"{(measuring ? "measuring" : "settling")} ({(int)(limit - _clock) + 1} s). Step {_stage + 1} of {Stages.Length * 2}. Please wait about {RemainingSeconds()} s.";
        if (_clock < limit) return;
        if (measuring) Record(n, wide);
        _clock = 0; _phase++; _frames.Clear(); _info.Clear(); _updateMs.Clear(); _boltPeak = 0;
        if (_phase >= 4) NextStage();
    }

    int RemainingSeconds() => (int)((Stages.Length * 2 - _stage - 1) * 2 * (Settle + Measure) + (4 - _phase) * (Settle + Measure) / 2 - _clock);

    void Record(int capitals, bool wide)
    {
        if (_frames.Count == 0) return;
        var sorted = _frames.OrderBy(x => x).ToList();
        double total = _frames.Sum();
        double p99 = sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(sorted.Count * 0.99) - 1)];
        _results.Add(new Result
        {
            Capitals = capitals, Squads = _squads.Count, CraftN = _squads.Count * Craft, Detail = _light ? "light" : "full", View = wide ? "wide" : "close",
            Fps = _frames.Count / total, Low1 = 1.0 / p99, Worst = sorted[^1] * 1000,
            Bolts = _boltPeak, Update = _updateMs.Count == 0 ? 0 : _updateMs.Average(),
            Draws = (long)_info.Average(i => (double)i.d), Prims = (long)_info.Average(i => (double)i.p), Objects = (long)_info.Average(i => (double)i.o),
        });
        _table.Text = Report();
    }

    void Orbit(float dt, float dist, Vector3 target)
    {
        _camAngle += dt * 0.08f;
        float pitch = Mathf.DegToRad(Slant);
        var off = new Vector3(Mathf.Sin(_camAngle), 0, Mathf.Cos(_camAngle)) * Mathf.Cos(pitch) * dist + Vector3.Up * Mathf.Sin(pitch) * dist;
        _cam.Position = target + off;
        _cam.LookAt(target, Vector3.Up);
    }

    void Animate(float dt)
    {
        float t = Time.GetTicksMsec() / 1000f;
        foreach (var s in _ships)
        {
            // a slow drift and a gentle turn: every ship's transform changes every frame, as in a real battle
            s.Node.Position = s.Home + new Vector3(Mathf.Sin(t * 0.07f + s.Phase) * 300, 0, Mathf.Cos(t * 0.05f + s.Phase) * 300);
            s.Node.Rotation = new Vector3(0, (s.Hand ? 0 : Mathf.Pi) + Mathf.Sin(t * 0.04f + s.Phase) * 0.3f, 0);
        }
        // squadrons circle between the fleets
        foreach (var q in _squads)
        {
            float a = t * 0.25f + q.Phase;
            var mid = q.Carrier.Node.Position * 0.45f;
            q.Centre = mid + new Vector3(Mathf.Cos(a) * q.Radius, 150 + Mathf.Sin(a * 0.7f) * 120, Mathf.Sin(a) * q.Radius);
        }
        foreach (var (key, set) in _fighterSets)
        {
            var mm = set.full.Multimesh;
            if (!_craftBuf.TryGetValue(key, out var buf) || buf.Length != set.list.Count * Craft * 12) _craftBuf[key] = buf = new float[set.list.Count * Craft * 12];
            int k = 0;
            foreach (var q in set.list)
            {
                float a = t * 0.25f + q.Phase;
                var dir = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); // along the circle
                var basis = Basis.LookingAt(dir, Vector3.Up).Scaled(Vector3.One * FighterShow);
                for (int c = 0; c < Craft; c++)
                {
                    var p = q.Centre + new Vector3((c % 4 - 1.5f) * 120, (c / 4 - 1) * 40, (c / 4) * 120);
                    Write(buf, ref k, basis, p);
                }
            }
            mm.Buffer = buf;
        }
        Shoot(dt);
    }

    void Shoot(float dt)
    {
        if (_ships.Count == 0) return;
        _hand ??= _ships.Where(s => s.Hand).ToList(); _coll ??= _ships.Where(s => !s.Hand).ToList();
        var hand = _hand; var coll = _coll;
        foreach (var s in _ships)
        {
            s.ShotDebt += s.ShotsPerSec * dt;
            var foes = s.Hand ? coll : hand;
            while (s.ShotDebt >= 1 && _bolts.Count < _boltsMesh.Multimesh.InstanceCount)
            {
                s.ShotDebt -= 1;
                var to = foes[_rng.RandiRange(0, foes.Count - 1)].Node.Position + new Vector3(_rng.RandfRange(-150, 150), _rng.RandfRange(-40, 60), _rng.RandfRange(-150, 150));
                var from = s.Node.Position + new Vector3(_rng.RandfRange(-100, 100), 30, _rng.RandfRange(-200, 200));
                _bolts.Add(new Bolt { From = from, To = to, Life = from.DistanceTo(to) / BoltSpeed, Hand = s.Hand });
            }
            if (s.ShotDebt > 1) s.ShotDebt = 1; // pool full: drop the backlog rather than burst later
        }
        var bm = _boltsMesh.Multimesh; _boltBuf ??= new float[bm.InstanceCount * 16]; int k = 0, live = 0;
        for (int i = _bolts.Count - 1; i >= 0; i--)
        {
            var b = _bolts[i]; b.T += dt;
            if (b.T >= b.Life) { _flashes.Add((b.To, 0)); _bolts[i] = _bolts[^1]; _bolts.RemoveAt(_bolts.Count - 1); continue; }
            var dir = (b.To - b.From).Normalized();
            var p = b.From.Lerp(b.To, b.T / b.Life);
            Write(_boltBuf, ref k, Basis.LookingAt(dir, Vector3.Up), p);
            var c = b.Hand ? Ui.You : Ui.Enemy; _boltBuf[k++] = c.R; _boltBuf[k++] = c.G; _boltBuf[k++] = c.B; _boltBuf[k++] = 1; live++;
        }
        _boltPeak = Math.Max(_boltPeak, live);
        bm.Buffer = _boltBuf; bm.VisibleInstanceCount = live;
        var fm = _flashMesh.Multimesh; _flashBuf ??= new float[fm.InstanceCount * 16]; k = 0; int fl = 0;
        var face = _cam.GlobalTransform.Basis;
        for (int i = _flashes.Count - 1; i >= 0; i--)
        {
            var f = _flashes[i]; f.t += dt; if (f.t > 0.35f || fl >= fm.InstanceCount) { _flashes[i] = _flashes[^1]; _flashes.RemoveAt(_flashes.Count - 1); continue; } _flashes[i] = f;
            Write(_flashBuf, ref k, face.Scaled(Vector3.One * (1 + f.t * 6)), f.at);
            _flashBuf[k++] = 1; _flashBuf[k++] = 0.85f; _flashBuf[k++] = 0.6f; _flashBuf[k++] = 1 - f.t / 0.35f; fl++;
        }
        fm.Buffer = _flashBuf; fm.VisibleInstanceCount = fl;
    }

    /// <summary>One instance's transform as MultiMesh.Buffer wants it (12 floats, rows of the basis then the origin).</summary>
    static void Write(float[] buf, ref int k, Basis b, Vector3 p)
    {
        buf[k++] = b.X.X; buf[k++] = b.Y.X; buf[k++] = b.Z.X; buf[k++] = p.X;
        buf[k++] = b.X.Y; buf[k++] = b.Y.Y; buf[k++] = b.Z.Y; buf[k++] = p.Y;
        buf[k++] = b.X.Z; buf[k++] = b.Y.Z; buf[k++] = b.Z.Z; buf[k++] = p.Z;
    }

    // ---------------------------------------------------------------- meshes

    MultiMeshInstance3D Instances(Mesh mesh, int count, bool colours)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = colours, Mesh = mesh, InstanceCount = Math.Max(1, count) };
        var mi = new MultiMeshInstance3D { Multimesh = mm };
        _world.AddChild(mi);
        return mi;
    }

    /// <summary>A far fighter: a 12-triangle dart about 10 m long, in the side's colour.</summary>
    static ArrayMesh Dart(bool hand)
    {
        var c = hand ? Ui.You : Ui.Enemy;
        var v = new[] { new Vector3(0, 0, -6), new Vector3(-4, 0, 4), new Vector3(4, 0, 4), new Vector3(0, 1.5f, 3), new Vector3(0, -1.5f, 3) };
        int[] idx = { 0, 1, 3, 0, 3, 2, 0, 4, 1, 0, 2, 4, 1, 4, 3, 2, 3, 4 };
        return Simple(v, idx, c);
    }

    static ArrayMesh BoltMesh()
    {
        float w = 6, l = 160;
        var v = new[] { new Vector3(-w, 0, -l), new Vector3(w, 0, -l), new Vector3(w, 0, 0), new Vector3(-w, 0, 0),
                        new Vector3(0, -w, -l), new Vector3(0, w, -l), new Vector3(0, w, 0), new Vector3(0, -w, 0) };
        int[] idx = { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
        return Simple(v, idx, Colors.White, true);
    }

    static ArrayMesh FlashMesh()
    {
        float s = 60;
        var v = new[] { new Vector3(-s, -s, 0), new Vector3(s, -s, 0), new Vector3(s, s, 0), new Vector3(-s, s, 0) };
        return Simple(v, new[] { 0, 1, 2, 0, 2, 3 }, Colors.White, true, true);
    }

    static ArrayMesh Simple(Vector3[] v, int[] idx, Color c, bool instanceColour = false, bool blend = false)
    {
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.Index] = idx;
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var mat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = c, CullMode = BaseMaterial3D.CullModeEnum.Disabled, VertexColorUseAsAlbedo = instanceColour };
        if (blend) { mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; mat.BlendMode = BaseMaterial3D.BlendModeEnum.Add; }
        m.SurfaceSetMaterial(0, mat);
        return m;
    }

    /// <summary>The hex grid at 5% (the battle screen's own tiles, Paul's six-sided grid of 2026-12-12), one line mesh, every edge once.</summary>
    static MeshInstance3D Grid()
    {
        var pts = new List<Vector3>();
        int n = (int)(FieldRadius / Tile);
        foreach (var t in Praedra.Core.TacticalBattle.Field.DiscTiles(n))
        {
            var c = TacticalLook.World(t);
            for (int d = 0; d < 3; d++) { var (a, b) = TacticalLook.TileEdge(c, d); pts.Add(a); pts.Add(b); }
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pts.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);
        m.SurfaceSetMaterial(0, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 1, 1, 0.05f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha });
        return new MeshInstance3D { Mesh = m, Name = "Grid" };
    }
}
