using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The light test (28-work-order-screen-light-test.md): can this computer draw the new space battle fast enough? One click, about five minutes, one table. It builds the scene
/// up in seven steps, each in two views, then takes one part at a time out of the heaviest battle to see what it costs, and does all of that in the three drawing modes Godot has.
/// A mode can only be chosen when a program starts, so for the other two the game starts itself again and waits. At the end the heaviest battle runs for a minute without a break in
/// the mode the game uses today, because a computer without a fan gets slower as it warms up.
/// Reached from Battle test mode, or `-- --light-test`. For our own checks: `--light-test-fast` (a few pictures of each case), `--light-test-quit`, `--light-test-window` (no full screen), `--light-test-stills DIR` (a still of every case).
/// </summary>
public partial class LightTest : Control
{
    public event Action Done;

    const float Settle = 0.5f, Measure = 3f, HeatSeconds = 60f, Goal = 60f, TurnSpeed = 8f; // seconds, pictures a second, degrees a second
    const string Report = "user://praedra-speed-test.txt";
    string Today; string[] Modes; // the mode this game draws in comes first, then the others
    string ModeName(string m) => (m switch { "gl_compatibility" => "Compatibility", "mobile" => "Mobile", _ => "Forward+" }) + (m == Today ? " (today)" : "");

    sealed record Case(string Key, string What, SpaceParts Parts, bool Field);
    sealed record Row(double Avg, double Slow, double OwnMs, double GpuMs, int Pictures, long Draws, long Triangles);

    static readonly string[] Steps =
    {
        "1 space, the planet", "2 + gas, dots, 4,000 specks", "3 + sun, 21 rocks, shadows", "4 + four ships, lights, engines", "5 + glow and clean edges", "6 + one thick cloud", "7 + the heaviest battle",
    };
    static readonly (string key, string what, SpaceParts parts)[] Prices =
    {
        ("gas", "without the gas", new(Gas: false)), ("dots", "without the dots", new(Dots: false)), ("specks", "without the specks", new(Specks: false)), ("shadows", "without shadows", new(Shadows: false)),
        ("glow", "without the glow", new(Glow: false)), ("edges", "without clean edges", new(Edges: false)), ("firelight", "without light from fire", new(FireLight: false)), ("sharp", "all on, 3D at 3/4 sharpness", new(Sharp: 0.75f)),
    };

    static List<Case> Cases()
    {
        var l = new List<Case>();
        foreach (bool field in new[] { true, false }) for (int i = 1; i <= 7; i++) l.Add(new((field ? "field" : "fight") + i, Steps[i - 1], new SpaceParts(i), field));
        l.AddRange(Prices.Select(p => new Case(p.key, p.what, p.parts, false))); return l;
    }

    readonly Dictionary<(string mode, string key), Row> _rows = new(); readonly Dictionary<string, string> _failed = new(StringComparer.Ordinal);
    readonly List<Case> _cases = Cases(); readonly List<double> _times = new(), _own = new(), _gpu = new();
    string _mode, _asked; bool _child, _fast, _quit; string _stills; SpaceScene _scene; Label _line; ColorRect _dark; Window.ModeEnum _oldMode; DisplayServer.VSyncMode _oldVsync;
    enum Phase { Open, Warm, Run, Other, Heat, Table } Phase _phase; int _at, _frame, _drawn; double _clock; ulong _last, _patience; int _pid; bool _ran; string _heard; int _craft, _squadrons; readonly Dictionary<string, (double Ready, double Still)> _loads = new(); double _still; ulong _since; System.Threading.Tasks.Task<SpaceScene.Baked> _baking; double _heatFirst, _heatLast;

    static string File(string mode) => "user://speed-test-" + mode + ".txt";
    static string N(double v, string f = "0") => v.ToString(f, CultureInfo.InvariantCulture);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); FocusMode = FocusModeEnum.All; GrabFocus();
        var args = OS.GetCmdlineUserArgs(); _child = args.Contains("--light-test-child"); _fast = args.Contains("--light-test-fast"); _quit = args.Contains("--light-test-quit"); int st = Array.IndexOf(args, "--light-test-stills"); if (st >= 0) _stills = args[st + 1]; _mode = RenderingServer.GetCurrentRenderingMethod();
        Today = _child ? ProjectSettings.GetSettingWithOverride("rendering/renderer/rendering_method").AsString() : _mode; Modes = new[] { "gl_compatibility", "mobile", "forward_plus" }.OrderBy(m => m != Today).ToArray();
        _asked = _child ? args.SkipWhile(a => a != "--light-test-child").Skip(1).FirstOrDefault() ?? _mode : _mode; if (_asked != _mode) { Tell("cannot", _asked); GetTree().Quit(); SetProcess(false); return; } // Godot fell back to another mode
        if (_child) Tell("started", _mode); // the first sign of life: opening the game and its first shaders can take a long time on a computer that never did it
        _oldMode = GetWindow().Mode; _oldVsync = DisplayServer.WindowGetVsyncMode(); if (!args.Contains("--light-test-window")) GetWindow().Mode = Window.ModeEnum.Fullscreen;
        if (_oldVsync != DisplayServer.VSyncMode.Disabled) DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // we want to know what the computer can do, not what the screen shows
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        _dark = new ColorRect { Color = Colors.Black, Visible = false, MouseFilter = MouseFilterEnum.Ignore }; _dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(_dark);
        _line = new Label(); _line.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new Color(0.02f, 0.05f, 0.045f, 0.8f), ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 8, ContentMarginBottom = 8 }); _line.AddThemeFontOverride("font", Ui.WinFace); _line.AddThemeFontSizeOverride("font_size", 16); _line.AddThemeColorOverride("font_color", Colors.White); AddChild(_line); _line.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft, LayoutPresetMode.KeepSize, 20); _line.GrowVertical = GrowDirection.Begin;
        if (!_child) foreach (string m in Modes) if (FileAccess.FileExists(File(m))) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(File(m)));
        Say("Speed test of the new battle. Getting ready..."); _phase = Phase.Open;
    }

    public override void _ExitTree()
    {
        if (_child) return; if (_phase == Phase.Other) CloseOther();
        RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftLow); // Godot's own setting, as the rest of the game has it
        GetWindow().Mode = _oldMode; DisplayServer.WindowSetVsyncMode(_oldVsync); OS.LowProcessorUsageMode = false; RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), false);
    }

    public override void _UnhandledKeyInput(InputEvent e) { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { if (_child) { Tell("stopped", _mode); GetTree().Quit(); } else Leave(); } }
    void Leave() { if (_quit) GetTree().Quit(); else Done?.Invoke(); }

    void Say(string s) => _line.Text = s;
    string Left()
    {
        double per = Settle + Measure, s = (_cases.Count - _at) * per + (_child ? 0 : (Modes.Length - 1) * (_cases.Count * per + 6)); int turn = Array.IndexOf(Modes, _mode); if (_child) s += (Modes.Length - 1 - turn) * (_cases.Count * per + 6);
        s += HeatSeconds; return s > 75 ? "about " + N(Math.Ceiling(s / 60)) + " minutes left" : "about a minute left";
    }

    // ---------------------------------------------------------------- the run

    void Open()
    {
        _scene = new SpaceScene(); AddChild(_scene); MoveChild(_scene, 0); _scene.Build(_baking.Result); _craft = _scene.Fight.CraftOut; _squadrons = _scene.Fight.Squadrons;
        _at = 0; _frame = 0; _phase = Phase.Warm; Begin(_cases[0]);
    }

    void Begin(Case c)
    {
        _scene.Now = 30; _scene.Turn = -25; _scene.Across = c.Field ? 0 : 10000; _scene.Fight.TakeTurns = false; _scene.Set(c.Parts); // every case sees the same three seconds: both ships die in them
        _clock = 0; _frame = 0; _times.Clear(); _own.Clear(); _gpu.Clear();
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec(); double dt = _last == 0 ? 0 : (now - _last) / 1e6; _last = now; int drawn = Engine.GetFramesDrawn(); bool shown = drawn != _drawn; _drawn = drawn; _frame++;
        switch (_phase)
        {
            case Phase.Open: // the battle is worked out beside the window, which goes on living
                if (_baking != null) _still = Math.Max(_still, dt);
                if (_baking == null) { if (_frame > 3) { _since = Time.GetTicksMsec(); _baking = SpaceScene.BakeAway(); } }
                else if (_baking.IsFaulted) { if (_frame % 60 == 1) GD.PushError(_baking.Exception.GetBaseException().ToString()); Say("The battle could not be made ready: " + _baking.Exception.GetBaseException().Message + ". Escape goes back."); }
                else if (_baking.IsCompleted) Open(); else Say($"Speed test of the new battle. Getting the battle ready: {N((Time.GetTicksMsec() - _since) / 1000)} seconds");
                return;
            case Phase.Warm: // every case once, so that no measured picture has to wait for a shader
                if (_frame == 1) { if (_at == 0) _loads[_mode] = ((Time.GetTicksMsec() - _since) / 1000.0, Math.Max(_still, dt)); Step(0.05f); return; } // the first picture is there
                Step(0.6f); if (_frame < (_fast ? 2 : 4)) return;
                if (_child) Tell("warm", N(_at)); // a sign of life: preparing the shaders can take longer than the first copy waits in silence
                if (++_at < _cases.Count) Begin(_cases[_at]); else { _at = 0; _phase = Phase.Run; Begin(_cases[0]); }
                return;
            case Phase.Run:
            {
                if (!shown && _frame > 1) { return; } // the system shows nothing at the moment (another window in front): such a picture would count as very fast
                _clock += dt; bool measuring = _clock >= (_fast ? 0 : Settle) && _frame > (_fast ? 1 : 3); if (measuring) Note(dt);
                if (_clock >= Settle + Measure && _times.Count >= 3 || _fast && _times.Count >= 3)
                {
                    var c = _cases[_at]; _rows[(_mode, c.Key)] = Sum(); if (_stills != null) GetViewport().GetTexture().GetImage().SavePng($"{_stills}/{_mode}-{_at + 1:00}-{c.Key}.png"); if (_child) Tell("at", N(_at));
                    if (++_at < _cases.Count) { Begin(_cases[_at]); return; }
                    if (_child) { SendRows(); GetTree().Quit(); SetProcess(false); return; }
                    Free(); _phase = Phase.Other; _at = 0; StartOther(); return;
                }
                Say($"Speed test: how fast does this computer draw the new battle?   {ModeName(_mode)}, {_at + 1} of {_cases.Count}: {_cases[_at].What}   {Left()}   Esc stops it");
                Step(_fast ? 1.0f : (float)Math.Min(dt, 0.25)); return;
            }
            case Phase.Other: Wait(now); return;
            case Phase.Heat:
                if (!shown && _frame > 1) return;
                _clock += dt; if (_frame > 3) Note(dt);
                double end = _fast ? 3 : HeatSeconds; Say($"Speed test: the heaviest battle for a minute without a break, to see if the computer slows down as it gets warm   {N(Math.Max(0, end - _clock))} seconds left");
                if (_clock >= end && _times.Count >= 6)
                {
                    int k = Math.Max(1, _times.Count / 6); _heatFirst = 1 / _times.Take(k).Average(); _heatLast = 1 / _times.TakeLast(k).Average(); _rows[(_mode, "heat")] = Sum(); Free(); ShowTable(); return;
                }
                Step(_fast ? 1.3f : (float)Math.Min(dt, 0.25)); return;
        }
    }

    void Step(float dt) { ulong a = Time.GetTicksUsec(); _scene.Turn += dt * TurnSpeed; _scene.Advance(dt); _ownNow = (Time.GetTicksUsec() - a) / 1000.0; }
    double _ownNow;

    void Note(double dt) { _times.Add(dt); _own.Add(_ownNow); _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid())); }

    Row Sum()
    {
        var s = _times.OrderBy(x => x).ToList(); double slow = s[Math.Min(s.Count - 1, (int)Math.Ceiling(s.Count * 0.99) - 1)]; // the slowest one in a hundred pictures
        return new Row(_times.Count / _times.Sum(), 1 / slow, _own.Average(), _gpu.Average(), _times.Count, (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame));
    }

    void Free() { if (_scene == null) return; RemoveChild(_scene); _scene.QueueFree(); _scene = null; _dark.Visible = true; }

    // ---------------------------------------------------------------- the other drawing modes: the game starts itself again

    /// <summary>What the second copy of the game tells the first one, in a small file: "started", "warm N" and "at N" while it works, then its rows and "done"; or "cannot", "stopped".</summary>
    void Tell(string word, string rest) { using var f = FileAccess.Open(File(_asked), FileAccess.ModeFlags.Write); f?.StoreString(word + "\t" + rest + "\n"); }

    void SendRows()
    {
        var sb = new StringBuilder(); foreach (var ((_, key), r) in _rows) sb.Append(string.Join('\t', "row", key, N(r.Avg, "R"), N(r.Slow, "R"), N(r.OwnMs, "R"), N(r.GpuMs, "R"), r.Pictures, r.Draws, r.Triangles)).Append('\n');
        sb.Append(string.Join('\t', "load", N(_loads[_mode].Ready, "R"), N(_loads[_mode].Still, "R"))).Append('\n');
        using var f = FileAccess.Open(File(_mode), FileAccess.ModeFlags.Write); f?.StoreString(sb + "done\t" + _mode + "\n");
    }

    void StartOther()
    {
        _at++; if (_at >= Modes.Length) { OS.LowProcessorUsageMode = false; StartHeat(); return; }
        string m = Modes[_at]; Say($"Speed test: the game now opens a second time to try the drawing mode \"{ModeName(m)}\". Please wait, it closes by itself."); OS.LowProcessorUsageMode = true; // this copy stays quiet meanwhile
        var args = new List<string> { "--rendering-method", m, "--resolution", GetWindow().Size.X + "x" + GetWindow().Size.Y, "--", "--light-test-child", m }; args.AddRange(OS.GetCmdlineUserArgs().Where(a => a is "--light-test-fast" or "--light-test-window")); if (_stills != null) args.AddRange(new[] { "--light-test-stills", _stills });
        _heard = null; _ran = false; _patience = Time.GetTicksMsec(); _pid = OS.CreateInstance(args.ToArray()); if (_pid <= 0) { _failed[m] = "did not start"; StartOther(); }
    }

    void Wait(ulong now)
    {
        QueueRedraw(); if (_frame % 5 != 0) return; string m = Modes[_at], file = File(m), text = FileAccess.FileExists(file) ? FileAccess.GetFileAsString(file) : null;
        if (text != null && text != _heard) { _heard = text; _patience = Time.GetTicksMsec(); }
        if (text != null && text.EndsWith("done\t" + m + "\n", StringComparison.Ordinal))
        {
            foreach (string l in text.Split('\n')) { var p = l.Split('\t'); if (p[0] == "load") _loads[m] = (D(p[1]), D(p[2])); if (p[0] == "row") _rows[(m, p[1])] = new Row(D(p[2]), D(p[3]), D(p[4]), D(p[5]), int.Parse(p[6], CultureInfo.InvariantCulture), long.Parse(p[7], CultureInfo.InvariantCulture), long.Parse(p[8], CultureInfo.InvariantCulture)); }
            StartOther(); return;
        }
        if (text != null && text.StartsWith("cannot", StringComparison.Ordinal)) { _failed[m] = "does not work on this computer"; StartOther(); return; }
        if (text != null && text.StartsWith("stopped", StringComparison.Ordinal)) { Leave(); return; }
        double silent = (Time.GetTicksMsec() - _patience) / 1000.0; bool runs = OS.IsProcessRunning(_pid); _ran |= runs;
        if (silent > (_fast ? 240 : 120) || _ran && !runs && silent > 20) { CloseOther(); _failed[m] = "did not finish"; StartOther(); }
    }
    /// <summary>Closes the second copy we started ourselves. A system that never once said it runs is not believed when it says it is gone.</summary>
    void CloseOther() { if (_pid > 0 && (!_ran || OS.IsProcessRunning(_pid))) OS.Kill(_pid); }
    static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);

    void StartHeat()
    {
        GetWindow().GrabFocus(); GrabFocus(); _scene = new SpaceScene(); AddChild(_scene); MoveChild(_scene, 0); _scene.Build(_baking.Result); _dark.Visible = false; _phase = Phase.Heat; Begin(_cases[13]); _scene.Fight.TakeTurns = true; _last = 0;
    }

    // ---------------------------------------------------------------- the table

    bool Mac => OS.GetName() == "macOS";
    static string Chip() { string c = OS.GetProcessorName().Trim(), v = RenderingServer.GetVideoAdapterName().Trim(); return c.Length == 0 ? v : v.Length == 0 || v.Contains(c, StringComparison.Ordinal) ? c : c + ", " + v; }

    string Plain()
    {
        var a = _rows[(Today, "fight7")]; var b = _rows[(Today, "field7")]; double avg = Math.Min(a.Avg, b.Avg), slow = Math.Min(a.Slow, b.Slow);
        return $"{(Mac ? "Your Mac" : "This computer")} draws the heaviest battle at {N(avg, avg < 10 ? "0.0" : "0")} pictures a second. The goal is {N(Goal)}.";
    }

    string Second()
    {
        var best = Modes.Where(m => _rows.ContainsKey((m, "fight7"))).Select(m => (m, avg: Math.Min(_rows[(m, "fight7")].Avg, _rows[(m, "field7")].Avg), slow: Math.Min(_rows[(m, "fight7")].Slow, _rows[(m, "field7")].Slow))).ToList();
        return "In its slowest moments: " + string.Join(", ", best.Select(b => $"{N(b.slow, b.slow < 10 ? "0.0" : "0")} in {ModeName(b.m)}")) + $". After a minute without a break: {N(_heatLast, _heatLast < 10 ? "0.0" : "0")}, at its start {N(_heatFirst, _heatFirst < 10 ? "0.0" : "0")}.";
    }

    string Table()
    {
        var sb = new StringBuilder(); var size = GetWindow().Size; const int W = 34; string F(double v) => N(v, v < 10 ? "0.0" : "0");
        string Two(string m, string key) => _rows.TryGetValue((m, key), out var r) ? $"{F(r.Avg),5} {F(r.Slow),5}" : _failed.ContainsKey(m) ? "    -     -" : "    ?     ?";
        sb.AppendLine($"Chip: {Chip()}"); sb.AppendLine($"Picture: {size.X} x {size.Y} pixels. {(DisplayServer.ScreenGetRefreshRate() > 0 ? "The screen shows " + N(DisplayServer.ScreenGetRefreshRate()) + " pictures a second at most. " : "")}{OS.GetName()} {OS.GetVersion()}, {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine($"Heaviest battle: 16 ships, {_squadrons} squadrons ({_craft} craft), every gun firing, two ships blow up"); sb.AppendLine("Seconds from the start of loading to its first picture: " + string.Join(", ", Modes.Where(_loads.ContainsKey).Select(m => $"{ModeName(m)} {N(_loads[m].Ready, "0.0")} (window stood still for {N(_loads[m].Still, "0.0")})"))); sb.AppendLine();
        sb.AppendLine("Pictures a second: first the average, then the slowest one in a hundred"); sb.AppendLine();
        sb.AppendLine(new string(' ', W) + string.Join("   ", Modes.Select(m => ModeName(m).PadRight(25)))); sb.AppendLine("The scene, part by part".PadRight(W) + string.Join("   ", Modes.Select(_ => " 10 km view   whole field ")));
        for (int i = 1; i <= 7; i++) sb.AppendLine(Steps[i - 1].PadRight(W) + string.Join("   ", Modes.Select(m => Two(m, "fight" + i) + "   " + Two(m, "field" + i))));
        sb.AppendLine(); sb.AppendLine("Step 7 in the 10 km view".PadRight(W) + string.Join("   ", Modes.Select(_ => "              time saved ")));
        foreach (var (key, what, _) in Prices)
            sb.AppendLine(what.PadRight(W) + string.Join("   ", Modes.Select(m => { if (!_rows.TryGetValue((m, key), out var r)) return Two(m, key).PadRight(25); double saved = 1000 / _rows[(m, "fight7")].Avg - 1000 / r.Avg; return Two(m, key) + $"   {N(saved, "0.0"),6} ms   "; })));
        sb.AppendLine(); var h = _rows[(Today, "heat")]; sb.AppendLine("Step 7 for one minute".PadRight(W) + Two(Today, "heat") + $"   first ten seconds {F(_heatFirst)}, last ten seconds {F(_heatLast)}");
        foreach (var (m, why) in _failed.OrderBy(f => f.Key, StringComparer.Ordinal)) sb.AppendLine($"{ModeName(m)}: {why}.");
        foreach (string m in Modes) if (Held(m) is double cap) sb.AppendLine($"{ModeName(m)} never went over {N(cap)}: the system holds it at the screen's own speed, so its real reserve is larger than shown.");
        return sb.ToString().TrimEnd('\n', '\r');
    }

    /// <summary>True speed hidden: some systems never let a program draw more pictures than the screen shows. Then the two lightest scenes both sit exactly at the screen's speed.</summary>
    double? Held(string m)
    {
        double hz = DisplayServer.ScreenGetRefreshRate(); if (hz <= 0 || !_rows.TryGetValue((m, "fight1"), out var a) || !_rows.TryGetValue((m, "field1"), out var b)) return null;
        return Math.Abs(a.Avg - hz) < hz * 0.03 && Math.Abs(b.Avg - hz) < hz * 0.03 ? hz : null;
    }

    /// <summary>For us, below the table in the file only: how much of each picture is our own sums, how long the graphics chip worked, how much there was to draw.</summary>
    string Details()
    {
        var sb = new StringBuilder("\nFor the developers: mode, scene, pictures measured, our own sums ms, graphics chip ms, draws, triangles\n");
        foreach (string m in Modes) foreach (string key in _cases.Select(c => c.Key).Append("heat")) if (_rows.TryGetValue((m, key), out var r)) sb.AppendLine($"{m,-17} {key,-10} {r.Pictures,5} {N(r.OwnMs, "0.00"),7} {N(r.GpuMs, "0.00"),7} {r.Draws,5} {r.Triangles,9}");
        return sb.ToString();
    }

    void ShowTable()
    {
        _phase = Phase.Table; _line.Visible = false; string table = Table(), text = Plain() + "\n" + Second() + "\n\n" + table + "\n"; string saved;
        using (var f = FileAccess.Open(Report, FileAccess.ModeFlags.Write)) { f?.StoreString(text + Details()); saved = f == null ? "The text could not be saved." : "The same text is saved in " + ProjectSettings.GlobalizePath(Report); }
        GD.Print(text + Details());
        var back = new ColorRect { Color = new Color("0b1412") }; back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(back); var mid = new CenterContainer(); mid.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(mid); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 10); mid.AddChild(v);
        Label L(string s, Font f, int px, Color c) { var l = new Label { Text = s }; l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", px); l.AddThemeColorOverride("font_color", c); v.AddChild(l); return l; }
        L(Plain(), Ui.WinFace, 32, Colors.White); L(Second(), Ui.WinFace, 16, Look.Text); L(table, Ui.Mono ?? ThemeDB.FallbackFont, 12, Look.Text); L("Please send a picture of this screen. " + saved, Ui.WinFace, 16, Look.Text);
        var row = new HBoxContainer(); v.AddChild(row); row.AddChild(Ui.Button("Back", Leave));
        var args = OS.GetCmdlineUserArgs(); int shot = Array.IndexOf(args, "--light-test-shot");
        if (shot >= 0 || _quit) GetTree().CreateTimer(1).Timeout += () => { if (shot >= 0) GetViewport().GetTexture().GetImage().SavePng(args[shot + 1]); GD.Print(Complete() ? "LIGHT TEST COMPLETE: every case measured in every mode" : "LIGHT TEST NOT COMPLETE"); if (_quit) GetTree().Quit(Complete() ? 0 : 1); };
    }

    /// <summary>For our own check: is there a number for every case in every mode?</summary>
    bool Complete() => _failed.Count == 0 && _rows.ContainsKey((Today, "heat")) && Modes.All(m => _cases.All(c => _rows.TryGetValue((m, c.Key), out var r) && r.Pictures >= 3));
}
