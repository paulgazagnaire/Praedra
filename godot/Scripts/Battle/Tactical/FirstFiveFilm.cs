using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

/// <summary>
/// The first five minutes of a new player, on film (Admiral, after #605). `-- --first-five DIR`: from the main menu, with no setup remembered,
/// the hands click what a newcomer would: Battle test mode, Fight with the setup untouched, watch the first minute, pause, give one order, play
/// to the end, read the report, Fight again; then, because the default path never deploys, Leave and the "You: Defend" switch for deployment.
/// Real input only (the viewport's own events, like a mouse and keyboard). A picture at every screen change, before and after every click, and
/// every 5 s inside a screen, with the hands' mouse drawn in; one sheet per stage; a log of what each screen offered and said. Facts and
/// pictures only, no checks: the ranked list is written by a person reading them.
/// </summary>
public partial class FirstFiveFilm : CanvasLayer
{
    public string OutDir = "user://first-five";

    Control _overlay;
    Label _stamp, _hands;
    Vector2 _mouse = new(-100, -100);
    MouseButton _held = MouseButton.None;
    readonly List<string> _log = new();
    readonly List<(string File, string Tag)> _stageShots = new();
    string _stage = "";
    int _stageNo, _shotNo;
    double _t0;
    Node _lastScreen;

    /// <summary>The player's own files the film must not see (a newcomer has no last setup and has never seen the keys help) and must not
    /// lose: moved aside at the start and put back when the film ends, however it ends (Ponytail and the Development lead, #607: the first
    /// version deleted them, so a run on Paul's Mac would have wiped his remembered battle setup).</summary>
    static string[] PlayerFiles => new[]
    {
        Path.Combine(ProjectSettings.GlobalizePath(BattleTestSetup.SaveDir), "_last.json"),
        ProjectSettings.GlobalizePath(TacticalScreen.KeysSeenFile),
    };

    const string Aside = ".before-first-five";

    /// <summary>Moves the player's files aside. An aside copy left by a film that crashed is the player's real file: it is kept, and the
    /// film-made file in its place is dropped.</summary>
    public static void ForgetLastSetup()
    {
        foreach (var f in PlayerFiles)
        {
            if (File.Exists(f + Aside)) { if (File.Exists(f)) File.Delete(f); }
            else if (File.Exists(f)) File.Move(f, f + Aside);
        }
    }

    /// <summary>Puts the player's files back; a file only the film made goes.</summary>
    public static void RestorePlayerFiles()
    {
        foreach (var f in PlayerFiles)
        {
            if (File.Exists(f + Aside)) File.Move(f + Aside, f, overwrite: true);
            else if (File.Exists(f)) File.Delete(f);
        }
    }

    bool _restored;

    void Restore() { if (_restored) return; _restored = true; RestorePlayerFiles(); }

    public override void _ExitTree() => Restore();

    public override void _Ready()
    {
        Layer = 100;
        _overlay = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _overlay.Draw += PaintMouse;
        AddChild(_overlay);
        _stamp = Caption(14, new Color(1, 0.9f, 0.45f), 8);
        _hands = Caption(16, Colors.White, 30);
        Directory.CreateDirectory(Dir);
        _t0 = Now;
        _ = Run();
    }

    Label Caption(int size, Color c, float fromBottom)
    {
        var l = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", c);
        l.AddThemeColorOverride("font_outline_color", Colors.Black);
        l.AddThemeConstantOverride("outline_size", 6);
        l.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        l.OffsetTop = -fromBottom - size - 6; l.OffsetBottom = -fromBottom;
        _overlay.AddChild(l);
        return l;
    }

    string Dir => ProjectSettings.GlobalizePath(OutDir);
    static double Now => Time.GetTicksMsec() / 1000.0;
    void Log(string s) { string line = $"[{Now - _t0,6:0.0} s] {s}"; _log.Add(line); GD.Print("FIRST-FIVE " + line); File.WriteAllLines(Path.Combine(Dir, "first-five.log"), _log); }

    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    async Task Wait(double s) { double end = Now + s; while (Now < end) await Frames(1); }

    Node Screen() => GetParent().GetChildren().Where(c => c != this && c is Control).LastOrDefault();
    TacticalScreen Battle => Screen() as TacticalScreen;

    // ------------------------------------------------------------------ pictures

    async Task Shot(string tag)
    {
        _stamp.Text = $"{_stage}   {tag}   {(Battle is TacticalScreen b ? "battle " + TacticalLook.Clock(b.FfTick) : "")}";
        _overlay.QueueRedraw();
        await Frames(2);
        string file = $"{_stageNo:00}-{++_shotNo:000}.png";
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Dir, file));
        _stageShots.Add((file, tag));
    }

    void Stage(string name)
    {
        Sheet();
        _stageNo++; _stage = $"{_stageNo}. {name}"; _stageShots.Clear();
        // FIRST_FIVE_STAGES=N stops after N stages (a quick look while working on one screen)
        if (int.TryParse(System.Environment.GetEnvironmentVariable("FIRST_FIVE_STAGES"), out int stop) && _stageNo > stop) throw new OperationCanceledException($"stopped after {stop} stages");
        Log($"STAGE {_stage}");
    }

    /// <summary>The stage's pictures on one sheet, half size, four across, in chunks of 16 so a long stage gives several sheets.</summary>
    void Sheet()
    {
        if (_stageShots.Count == 0) return;
        string slug = new string(_stage.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        for (int part = 0; part * 16 < _stageShots.Count; part++)
        {
            var chunk = _stageShots.Skip(part * 16).Take(16).ToList();
            var imgs = chunk.Select(f => Image.LoadFromFile(Path.Combine(Dir, f.File))).ToList();
            int w = imgs[0].GetWidth() / 2, h = imgs[0].GetHeight() / 2, gap = 6, cols = Math.Min(4, imgs.Count), rows = (imgs.Count + cols - 1) / cols;
            var sheet = Image.CreateEmpty(cols * w + (cols + 1) * gap, rows * h + (rows + 1) * gap, false, Image.Format.Rgb8);
            sheet.Fill(new Color(0.1f, 0.1f, 0.12f));
            for (int i = 0; i < imgs.Count; i++)
            {
                var im = imgs[i]; im.Convert(Image.Format.Rgb8); im.Resize(w, h, Image.Interpolation.Bilinear);
                sheet.BlitRect(im, new Rect2I(0, 0, w, h), new Vector2I(gap + (i % cols) * (w + gap), gap + (i / cols) * (h + gap)));
            }
            string file = $"sheet-{slug}{(_stageShots.Count > 16 ? $"-{part + 1}" : "")}.png";
            sheet.SavePng(Path.Combine(Dir, file));
            Log($"sheet {file}: {string.Join(" | ", chunk.Select(c => c.Tag))}");
        }
    }

    /// <summary>Watch: a picture every 5 s, and at once when the screen changes, until <paramref name="until"/> or the time runs out.</summary>
    async Task Watch(double seconds, Func<bool> until = null, string what = "watching")
    {
        double end = Now + seconds, next = Now + 5;
        while (Now < end && !(until?.Invoke() ?? false))
        {
            await Frames(1);
            if (Screen() != _lastScreen) { _lastScreen = Screen(); await Wait(0.5); await Shot($"screen changed: {_lastScreen?.GetType().Name}"); next = Now + 5; continue; }
            if (Now >= next) { await Shot(what); next += 5; }
        }
    }

    // ------------------------------------------------------------------ hands

    void Push(InputEvent e) => GetViewport().PushInput(e, true);

    async Task MoveTo(Vector2 to, double seconds = 0.35)
    {
        var from = _mouse.X < 0 ? to + new Vector2(-80, 60) : _mouse;
        int steps = Math.Max(2, (int)(seconds * 30));
        for (int i = 1; i <= steps; i++)
        {
            var p = from.Lerp(to, i / (float)steps);
            Push(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = p - _mouse, ButtonMask = _held == MouseButton.Left ? MouseButtonMask.Left : _held == MouseButton.Right ? MouseButtonMask.Right : 0 });
            _mouse = p; _overlay.QueueRedraw();
            await Frames(1);
        }
    }

    async Task Click(Vector2 at, MouseButton b, string hands, bool shots = true)
    {
        _hands.Text = hands;
        await MoveTo(at);
        await Wait(0.25);
        if (shots) await Shot("before: " + hands);
        _held = b; _overlay.QueueRedraw();
        Push(new InputEventMouseButton { ButtonIndex = b, Pressed = true, Position = at, GlobalPosition = at, ButtonMask = b == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right });
        await Wait(0.12);
        _held = MouseButton.None;
        Push(new InputEventMouseButton { ButtonIndex = b, Pressed = false, Position = at, GlobalPosition = at });
        _overlay.QueueRedraw();
        await Wait(0.6);
        if (shots) await Shot("after: " + hands);
        Log($"HANDS {hands} at ({at.X:0},{at.Y:0})");
    }

    async Task Key(Key k, string hands)
    {
        _hands.Text = hands;
        Push(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true });
        await Frames(2);
        Push(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = false });
        await Wait(0.5);
        await Shot("after: " + hands);
        Log($"HANDS {hands}");
    }

    void PaintMouse()
    {
        var p = _mouse;
        if (p.X < 0) return;
        if (_held != MouseButton.None)
        {
            _overlay.DrawArc(p, 18, 0, Mathf.Tau, 24, new Color(0, 0, 0, 0.8f), 5);
            _overlay.DrawArc(p, 18, 0, Mathf.Tau, 24, _held == MouseButton.Left ? Colors.White : new Color(1, 0.85f, 0.3f), 2.5f);
        }
        var arrow = new[] { p, p + new Vector2(0, 22), p + new Vector2(6, 16), p + new Vector2(10, 25), p + new Vector2(14, 23), p + new Vector2(10, 15), p + new Vector2(17, 15) };
        _overlay.DrawColoredPolygon(arrow, Colors.White);
        _overlay.DrawPolyline(arrow.Append(p).ToArray(), Colors.Black, 1.5f);
    }

    /// <summary>A button on the current screen by its text (starts with), shown and on the screen; the first one from the top.</summary>
    BaseButton FindButton(string startsWith) =>
        All<BaseButton>(Screen()).Where(b => b.IsVisibleInTree() && UiTest.TextOf(b).StartsWith(startsWith, StringComparison.OrdinalIgnoreCase) && OnScreen(b))
            .OrderBy(b => b.GetGlobalRect().Position.Y).FirstOrDefault();

    bool OnScreen(Control c) => GetViewport().GetVisibleRect().Encloses(c.GetGlobalRect()) || GetViewport().GetVisibleRect().HasPoint(c.GetGlobalRect().GetCenter());

    static IEnumerable<T> All<T>(Node n) where T : Node
    {
        if (n == null) yield break;
        if (n is T t) yield return t;
        foreach (Node c in n.GetChildren()) foreach (var x in All<T>(c)) yield return x;
    }

    async Task<bool> ClickButton(string startsWith, string hands)
    {
        var b = FindButton(startsWith);
        if (b == null) { Log($"NO BUTTON \"{startsWith}\" on {Screen()?.GetType().Name}"); return false; }
        await Click(b.GetGlobalRect().GetCenter(), MouseButton.Left, hands);
        return true;
    }

    // ------------------------------------------------------------------ the film

    async Task Run()
    {
        try { await Film(); }
        catch (Exception e) { Log("EXCEPTION " + e); }
        Sheet();
        Log("END of the film");
        await Frames(10);
        Restore();
        GetTree().Quit();
    }

    async Task Film()
    {
        await Frames(30);
        _lastScreen = Screen();

        Stage("Main menu");
        await Shot("the game opens");
        Log("MENU buttons: " + string.Join(" | ", All<Button>(Screen()).Where(b => b.IsVisibleInTree()).Select(b => b.Text)));
        await ClickButton("Battle test mode", "LEFT CLICK Battle test mode");
        await Frames(20); _lastScreen = Screen();

        Stage("Setup screen, untouched");
        await Shot("the setup screen as it opens");
        Census();
        await Watch(5, what: "reading");
        if (await ClickButton("More settings", "LEFT CLICK More settings (to see that the folded page fits too)"))
        {
            await Frames(10); _lastScreen = Screen();
            await Shot("More settings open");
            Census();
            await ClickButton("Hide more settings", "LEFT CLICK Hide more settings");
            await Frames(10); _lastScreen = Screen();
        }
        if (System.Environment.GetEnvironmentVariable("FIRST_FIVE_ONLY") == "deployment") { await Deployment(); return; } // a quick look at one stage
        // seed runs (Admiral on #610: First battle across 10 seeds): the same preset on field and battle seed N
        if (int.TryParse(System.Environment.GetEnvironmentVariable("FIRST_FIVE_SEED"), out int seedN) && Screen() is BattleSetupScreen setupScreen)
        { setupScreen.FfSeed(seedN); Log($"SEED RUN: field and battle seed {seedN}"); }
        await ClickButton("The old battle", "LEFT CLICK The old battle (nothing changed)");
        await Frames(20); _lastScreen = Screen();

        var b = Battle;
        if (b == null) { Log("NO BATTLE after Fight"); return; }
        Stage("The battle opens");
        await Shot($"first look, phase {b.FfPhase}");
        Log($"PHASE {b.FfPhase} at {TacticalLook.Clock(b.FfTick)}; paused {b.FfPaused}; keys help shown {b.FfKeysShown}");
        Log("KEYS HELP: " + b.FfKeysText.Replace("\n", " // "));
        Log($"KEYS HELP size: {b.FfKeysText.Split('\n').Length} lines, {b.FfKeysText.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length} words");
        if (b.FfPhase == Phase.Deployment) await Watch(10, what: "deployment, hands off");
        else Log("NO DEPLOYMENT: the battle began at once (you do not own the field)");

        Stage("First 60 seconds, hands off");
        int said0 = b.FfSaid.Count;
        int keysGoneAt = -1, keysUpAt = b.FfKeysShown ? b.FfTick : -1;
        double next = Now;
        while (b.FfTick < 600 && !b.FfEnded)
        {
            await Frames(1);
            if (keysUpAt < 0 && b.FfKeysShown) { keysUpAt = b.FfTick; await Shot("the keys help comes up by itself"); }
            if (keysUpAt >= 0 && keysGoneAt < 0 && !b.FfKeysShown) { keysGoneAt = b.FfTick; await Shot("the keys help hides itself"); }
            if (Now >= next) { await Shot("hands off"); next += 5; }
        }
        Log($"KEYS HELP came up by itself at {(keysUpAt < 0 ? "never" : TacticalLook.Clock(keysUpAt))}");
        Log($"KEYS HELP hid itself at {(keysGoneAt < 0 ? "never" : TacticalLook.Clock(keysGoneAt))}");
        Log($"FEED in the first minute: {string.Join(" | ", b.FfSaid.Skip(said0))}");
        Log($"ENEMIES SEEN at 1:00: {string.Join(", ", b.FfEnemiesSeen().Select(e => e.Name))}");

        Stage("Keys help");
        if (await ClickButton("?", "LEFT CLICK ? (the help comes back)"))
        {
            await Watch(10, what: "reading the keys for 10 s");
            await ClickButton("Close", "LEFT CLICK Close on the help");
        }

        Stage("Pause");
        await MoveTo(GetViewport().GetVisibleRect().Size / 2 + new Vector2(0, 80));
        await Key(Godot.Key.Space, "SPACE: pause");
        Log($"paused {b.FfPaused}");

        Stage("One order");
        var view = GetViewport().GetVisibleRect();
        var own = b.FfOwnShips().Where(s => view.HasPoint(s.At)).OrderBy(s => (s.At - view.Size / 2).Length()).ToList();
        if (own.Count == 0) { Log("NO SHIP of yours on screen to click"); }
        else
        {
            var ship = own[0];
            await Click(ship.At, MouseButton.Left, $"LEFT CLICK the {ship.Name} (the ship nearest the middle of the screen)");
            var foe = b.FfEnemiesSeen().Where(e => view.HasPoint(e.At)).OrderBy(e => (e.At - ship.At).Length()).FirstOrDefault();
            if (foe.Name != null)
                await Click(foe.At, MouseButton.Right, $"RIGHT CLICK the {foe.Name} (the nearest enemy on screen)");
            else
            {
                var a = b.FfAnchor(ship.Id);
                var goal = a;
                for (int i = 0; i < 5; i++) { var step = Enumerable.Range(0, 6).Select(d => goal.Step(d)).Where(b.FfIn).OrderBy(t => Field.Steps(t, new Tile(0, 0))).First(); goal = step; }
                await Click(b.FfScreenOf(goal), MouseButton.Right, "RIGHT CLICK an empty hex 5 tiles towards the middle of the field");
            }
            Log($"ORDER the {ship.Name} now has: {b.FfOrder(ship.Id)}");
        }
        await Key(Godot.Key.Space, "SPACE: play");
        await Wait(1.0);
        if (own.Count > 0) Log($"ORDER one second after play, the {own[0].Name} has: {b.FfOrder(own[0].Id)}");

        Stage("To the end, hands off");
        if (float.TryParse(System.Environment.GetEnvironmentVariable("FIRST_FIVE_FAST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float fast) && fast > 1)
        { b.FfSpeed = fast; Log($"hands off at {fast}x (seed run)"); }
        int said1 = b.FfSaid.Count;
        await Watch(9 * 60, () => b.FfEnded || !IsInstanceValid(b), "hands off");
        if (!IsInstanceValid(b) || !b.FfEnded) { Log("THE BATTLE DID NOT END in 9 minutes"); return; }
        Log($"FEED from the order to the end: {string.Join(" | ", b.FfSaid.Skip(said1))}");
        // the exact replay: the setup, every order the ENGINE received with its tick, and the result hash (rules lead, 2026-12-13)
        Log($"REPLAY setup {b.FfSetupJson}");
        foreach (var line in b.FfOrderLog()) Log($"REPLAY order {line}");
        Log($"REPLAY result {b.FfResult?.Ticks} ticks, hash {b.FfResult?.Hash:X16}");

        await Shot($"the ending banner: {b.FfEndBanner}");
        await Watch(8, () => b.FfReportOpen || !IsInstanceValid(b), "the ending banner, then the report");
        if (!IsInstanceValid(b) || !b.FfReportOpen) { Log("THE REPORT DID NOT OPEN after the ending banner"); return; }
        Stage("End report");
        await Wait(1.0);
        await Shot("the end report");
        Report(b);
        await Watch(5, what: "reading the report");
        await ClickButton("Fight again", "LEFT CLICK Fight again (same fleets, same dice)");
        await Frames(20); _lastScreen = Screen();

        Stage("Fight again");
        await Shot($"what Fight again opens: {Screen()?.GetType().Name}, phase {Battle?.FfPhase}");
        await Watch(6, what: "the new battle");
        await ClickButton("Leave", "LEFT CLICK Leave");
        await Frames(20); _lastScreen = Screen();

        await Deployment();
    }

    async Task Deployment()
    {
        Stage("Deployment, you defend");
        await Shot("back on the setup screen");
        if (!await ClickButton("Defend", "LEFT CLICK the switch 'You: Defend'")) return;
        await Frames(10); _lastScreen = Screen();
        await Shot("after picking Defend");
        await ClickButton("The old battle", "LEFT CLICK The old battle");
        await Frames(20); _lastScreen = Screen();
        var d = Battle;
        if (d == null) return;
        await Shot($"first look, phase {d.FfPhase}");
        Log($"DEPLOYMENT phase {d.FfPhase}; feed: {string.Join(" | ", d.FfSaid)}");
        await Watch(10, what: "deployment, hands off");
        await ClickButton("Begin battle", "LEFT CLICK Begin battle");
        await Watch(6, what: "after Begin");
    }

    /// <summary>What the setup screen offers: every control a newcomer could touch, and how many show without scrolling.</summary>
    void Census()
    {
        var s = Screen();
        var view = GetViewport().GetVisibleRect();
        var controls = All<Control>(s).Where(c => c.IsVisibleInTree() && c is BaseButton or SpinBox or LineEdit or OptionButton or Slider).ToList();
        var shown = controls.Where(c => view.HasPoint(c.GetGlobalRect().GetCenter())).ToList();
        Log($"SETUP controls: {controls.Count} in all, {shown.Count} on the first screen without scrolling");
        foreach (var g in controls.GroupBy(c => c.GetType().Name)) Log($"   {g.Key}: {g.Count()}");
        Log("SETUP buttons on the first screen: " + string.Join(" | ", shown.OfType<Button>().Select(b => b.Text.Length == 0 ? "(no text)" : b.Text)));
        var sc = All<ScrollContainer>(s).FirstOrDefault();
        if (sc != null) Log($"SETUP page {(sc.GetChild(0) is Control w ? w.Size.X : 0):0} px wide in a {view.Size.X:0} px window; buttons cut by the right edge: " +
            string.Join(" | ", controls.OfType<Button>().Where(c => c.GetGlobalRect().End.X > view.End.X && c.GetGlobalRect().Position.X < view.End.X).Select(c => c.Text)));
        if (sc != null) Log($"SETUP page {(sc.GetChild(0) is Control inner ? inner.Size.Y : 0):0} px tall in a {sc.Size.Y:0} px window");
        Log("SETUP words: " + string.Join(" | ", All<Label>(s).Where(l => l.IsVisibleInTree() && view.HasPoint(l.GetGlobalRect().GetCenter())).Select(l => l.Text.Replace("\n", " / ")).Take(60)));
    }

    /// <summary>The report as the newcomer sees it, and a two-line verdict drafted only from facts the engine reports (kills with their shooter,
    /// first sighting and first shot, the result's per-ship numbers). The draft is written to the log, never shown in the game.</summary>
    void Report(TacticalScreen b)
    {
        var words = All<Label>(b).Where(l => l.IsVisibleInTree() && l.Text.Length > 0).Select(l => l.Text.Replace("\n", " // ")).ToList();
        Log("REPORT words: " + string.Join(" || ", words.Where(w => w.Length < 400)));
        var r = b.FfResult;
        Side me = b.FfEyes;
        string Class(int id) => r.Units.FirstOrDefault(u => u.Id == id)?.ClassName ?? "?";
        bool Mine(int id) => r.Units.FirstOrDefault(u => u.Id == id)?.Side == me;
        var myLosses = b.FfKills.Where(k => Mine(k.Unit) && r.Units.First(u => u.Id == k.Unit).ClassName is var c && !IsSquad(r, k.Unit)).ToList();
        var theirLosses = b.FfKills.Where(k => !Mine(k.Unit) && !IsSquad(r, k.Unit)).ToList();
        string Top(IEnumerable<(int Tick, int Unit, int By)> ks) =>
            ks.Where(k => k.By >= 0).GroupBy(k => Class(k.By)).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} ({g.Count()})").FirstOrDefault() ?? "nobody";
        int firstMine = myLosses.Select(k => k.Tick).DefaultIfEmpty(-1).Min(), firstTheirs = theirLosses.Select(k => k.Tick).DefaultIfEmpty(-1).Min();
        var mineR = r.Units.Where(u => u.Side == me).ToList(); var theirR = r.Units.Where(u => u.Side != me).ToList();
        int Pct(List<UnitRecord> us) => us.Sum(u => u.Shots) == 0 ? 0 : 100 * us.Sum(u => u.ShotsHit) / us.Sum(u => u.Shots);
        Log($"VERDICT FACTS: you lost {myLosses.Count} ships (most by {Top(myLosses)}), first at {(firstMine < 0 ? "never" : TacticalLook.Clock(firstMine))}; " +
            $"you destroyed {theirLosses.Count} (most by your {Top(theirLosses)}), first at {(firstTheirs < 0 ? "never" : TacticalLook.Clock(firstTheirs))}; " +
            $"first sighting {TacticalLook.Clock(Math.Max(0, r.FirstSightTick))}, first shot {TacticalLook.Clock(Math.Max(0, r.FirstShotTick))}; " +
            $"hits {Pct(mineR)}% yours v {Pct(theirR)}% theirs; damage dealt {mineR.Sum(u => u.DealtHull + u.DealtShield) / 1000:N0} v taken {mineR.Sum(u => u.TakenHull + u.TakenShield) / 1000:N0}; " +
            $"outcome {(me == Side.Hand ? r.Summary.HandOutcome : r.Summary.CollectiveOutcome)}");
    }

    static bool IsSquad(TacticalResult r, int id) => TacticalBoot.Data.Classes.FirstOrDefault(c => c.Name == r.Units.FirstOrDefault(u => u.Id == id)?.ClassName)?.IsSquadron ?? false;
}
