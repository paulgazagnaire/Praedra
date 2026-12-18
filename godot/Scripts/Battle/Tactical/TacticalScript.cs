using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Praedra.Core.TacticalBattle;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

/// <summary>
/// A scripted run of the battle screen from the command line, for checks and review pictures (02-brief-battle-screen-lead step 2: "a scripted run
/// proving orders reach the engine"). `-- --battle-script orders OUT_DIR` plays a battle through the screen's own mouse and keyboard handling
/// (events pushed into the viewport, as a player's clicks are), checks after each order that the engine's view shows it, takes pictures, lets
/// the battle run to its end and writes OUT_DIR/battle-script.log with PASS or FAIL lines. The exit code is the number of failures.
/// `-- --battle-script feel OUT_DIR` takes the feel pass pictures (hits, burning, a death and its wreck) and checks the wreck goes.
/// `-- --battle-script after-bench OUT_DIR` runs the drawing test into its feel case, leaves it there, and checks no real battle draws a ship burning.
/// `-- --battle-script film-open|film-edict|film-carriers|film-breakoff|film-refused|film-rearguard OUT_DIR` films a whole battle as a player sees it (TacticalScreen.Film.cs).
/// `-- --battle-script film-orders OUT_DIR` films the player's hands: every kind of order, 4 pictures a second around each (TacticalScreen.OrdersFilm.cs).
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
        "look" or "feel" or "after-bench" => new BattleTestSetup
        {
            Name = "script-look", Enemy = "Scripted", You = "Hand", Owner = "Hand", FieldNumber = 3, Seed = 2, Debris = 8,
            Hand = { new() { Class = "Mandate", Count = 2 }, new() { Class = "Decree", Count = 2 }, new() { Class = "Warrant", Count = 2 }, new() { Class = "Writ", Count = 2 }, new() { Class = "Statute", Count = 1 }, new() { Class = "Edict", Count = 1 } },
            Collective = { new() { Class = "Barricade", Count = 1 }, new() { Class = "Rake", Count = 2 }, new() { Class = "Shiv", Count = 2 }, new() { Class = "Homeward", Count = 1 }, new() { Class = "Wasp", Count = 1 }, new() { Class = "Dodger", Count = 1 } },
        },
        // the whole field with heavy debris: wreckage must read as an obstacle, not a unit, at a glance
        "debris" => new BattleTestSetup
        {
            Name = "script-debris", Enemy = "Scripted", You = "Hand", Owner = "Hand", FieldNumber = 3, Seed = 2, Debris = 14,
            Hand = { new() { Class = "Mandate", Count = 2 }, new() { Class = "Decree", Count = 2 }, new() { Class = "Warrant", Count = 2 }, new() { Class = "Writ", Count = 2 }, new() { Class = "Statute", Count = 1 }, new() { Class = "Edict", Count = 1 } },
            Collective = { new() { Class = "Barricade", Count = 1 }, new() { Class = "Rake", Count = 2 }, new() { Class = "Shiv", Count = 2 }, new() { Class = "Homeward", Count = 1 }, new() { Class = "Wasp", Count = 1 }, new() { Class = "Dodger", Count = 1 } },
        },
        // carriers and squadrons (screen step 3): you attack, so the battle starts at once; the Mandate and the Decree are full, so the Mandate
        // leaving would strand its squadrons (the warning before a retreat)
        "fighters" or "closing" => new BattleTestSetup
        {
            Name = "script-fighters", Enemy = "Scripted", You = "Hand", Owner = "Collective", FieldNumber = 3, Seed = 1, Debris = 8,
            Hand = { new() { Class = "Mandate", Count = 1 }, new() { Class = "Decree", Count = 1 }, new() { Class = "Writ", Count = 1 }, new() { Class = "Warrant", Count = 1 },
                new() { Class = "Sickle", Count = 4 }, new() { Class = "Gleaner", Count = 2 }, new() { Class = "Thresher", Count = 2 } },
            Collective = { new() { Class = "Barricade", Count = 1 }, new() { Class = "Rake", Count = 1 }, new() { Class = "Shiv", Count = 1 },
                new() { Class = "Fang", Count = 4 }, new() { Class = "Swift", Count = 3 } },
        },
        // specials (Step 4 on screen): the enemy stands still and the script gives its orders straight to the engine, so every special can be
        // made to happen; both sides passive so nobody dies before the checks
        // the rules lead's #596 events on screen: two unarmed ships (nobody can hurt anybody: the battle ends after 30 s, NoFightLeft)
        "notices" => new BattleTestSetup
        {
            Name = "script-notices", Enemy = "Still", You = "Hand", Owner = "Neutral", Diameter = 20, Seed = 1, FieldNumber = 1, Debris = 0,
            Hand = { new() { Class = "Bond", Count = 1 } },
            Collective = { new() { Class = "Barge", Count = 1 } },
        },
        // battle film strips (Admiral, after #599): the computer admiral on both sides, fog on through the Hand's eyes, 1x, whole battles
        // 1. the main open matchup: the old "Normal, 10 against 7", now "Hopeless" (the Hand attacks into the Collective's system)
        "film-open" => Film(BattleTestSetup.Preset(BattleTestSetup.Hopeless)),
        // ship rings and damage on the ground (Admiral, 2026-12-17): you command the Hand against the computer, mid-fight pictures at play zoom
        "rings-first" => Play(BattleTestSetup.Preset(BattleTestSetup.FirstName)),
        "rings-fair" => Play(BattleTestSetup.Preset(BattleTestSetup.FairName)),
        // a battle your side ends as a hulk (Admiral on #630; found with a headless probe: a lone Mandate against a Grudge and a Rake loses its
        // guns and its jump drive with its engines working in 19 of 60 seeds, never its engines): the banner, the words, the report
        "rings-hulk" => new BattleTestSetup
        {
            Name = "rings-hulk", You = "Hand", Enemy = "Computer", Owner = "Neutral", Fog = true, Speed = 1, Backdrop = "planet", Debris = 8, FieldNumber = 2, Seed = 2,
            Hand = { new() { Class = "Mandate", Count = 1 } },
            Collective = { new() { Class = "Grudge", Count = 1 }, new() { Class = "Rake", Count = 1 } },
        },
        // 2. the Hand defends with an Edict and escorts against a Collective line led by a Barricade, 8% debris
        "film-edict" => Film(new BattleTestSetup
        {
            Name = "film-edict", Owner = "Hand", Debris = 8, FieldNumber = 2, Seed = 1,
            Hand = { new() { Class = "Edict", Count = 1 }, new() { Class = "Mandate", Count = 2 }, new() { Class = "Decree", Count = 2 }, new() { Class = "Warrant", Count = 2 }, new() { Class = "Writ", Count = 2 } },
            Collective = { new() { Class = "Barricade", Count = 1 }, new() { Class = "Homeward", Count = 1 }, new() { Class = "Rake", Count = 3 }, new() { Class = "Shiv", Count = 2 }, new() { Class = "Wasp", Count = 1 }, new() { Class = "Dodger", Count = 1 } },
        }),
        // 3. carriers on both sides, fighters heavy: the test mode's "Carriers and fighters, 4 against 4" (every carrier full or nearly)
        "film-carriers" => Film(BattleTestSetup.Preset(BattleTestSetup.Carriers)),
        // the computer admiral breaking off (Admiral on #609): you command the Hand and give no order; seeds found with a headless probe
        // 4. it leaves after a hit: the fair fleet on open ground, battle seed 6 (the Collective destroys the Statute at about 2:20, then breaks off)
        "film-breakoff" => new BattleTestSetup
        {
            Name = "film-breakoff", You = "Hand", Enemy = "Computer", Owner = "Neutral", Fog = true, Speed = 1, Backdrop = "planet", Debris = 8, FieldNumber = 1, Seed = 6,
            Hand = { new() { Class = "Mandate", Count = 3 }, new() { Class = "Decree", Count = 3 }, new() { Class = "Injunction", Count = 2 }, new() { Class = "Statute", Count = 2 }, new() { Class = "Warrant", Count = 2 } },
            Collective = { new() { Class = "Barricade", Count = 1 }, new() { Class = "Rake", Count = 2 }, new() { Class = "Shiv", Count = 1 }, new() { Class = "Homeward", Count = 1 }, new() { Class = "Wasp", Count = 1 }, new() { Class = "Dodger", Count = 1 } },
        },
        // 5. it refuses battle: the Hand attacks into the Collective's system with far more ships
        "film-refused" => new BattleTestSetup
        {
            Name = "film-refused", You = "Hand", Enemy = "Computer", Owner = "Collective", Fog = true, Speed = 1, Backdrop = "planet", Debris = 8, FieldNumber = 1, Seed = 1,
            Hand = { new() { Class = "Mandate", Count = 3 }, new() { Class = "Decree", Count = 3 }, new() { Class = "Warrant", Count = 2 } },
            Collective = { new() { Class = "Rake", Count = 1 }, new() { Class = "Shiv", Count = 1 }, new() { Class = "Wasp", Count = 1 }, new() { Class = "Dodger", Count = 1 } },
        },
        // 6. a rearguard: the fair preset, both computer admirals, the Hand breaks off and its Mandate covers the withdrawal at 2:36 (rules lead's
        // seed 14, #609 744286a; seed 25 is the backup, the Injunction covers at 2:30)
        "film-rearguard" or "film-rearguard-25" => new BattleTestSetup
        {
            Name = kind, You = "Watch", Enemy = "Computer", Owner = "Neutral", Fog = true, Speed = 1, Backdrop = "planet", Debris = 8,
            FieldNumber = kind.EndsWith("-25") ? 25 : 14, Seed = kind.EndsWith("-25") ? 25 : 14,
            Hand = { new() { Class = "Mandate", Count = 3 }, new() { Class = "Decree", Count = 3 }, new() { Class = "Injunction", Count = 2 }, new() { Class = "Statute", Count = 2 },
                new() { Class = "Warrant", Count = 2 }, new() { Class = "Sickle", Count = 6 }, new() { Class = "Gleaner", Count = 4 }, new() { Class = "Thresher", Count = 2 } },
            Collective = { new() { Class = "Barricade", Count = 1 }, new() { Class = "Rake", Count = 2 }, new() { Class = "Shiv", Count = 1 }, new() { Class = "Homeward", Count = 1 },
                new() { Class = "Wasp", Count = 1 }, new() { Class = "Dodger", Count = 1 }, new() { Class = "Fang", Count = 3 }, new() { Class = "Swift", Count = 3 }, new() { Class = "Breaker", Count = 2 } },
        },
        // a lone Wasp against ten leaves before any shot: Refused, never Beaten (rules lead #616), "They refused battle."
        "refused-early" => new BattleTestSetup
        {
            Name = "script-refused-early", You = "Hand", Enemy = "Computer", Owner = "Neutral", Diameter = 16, Seed = 1, FieldNumber = 1, Debris = 0,
            Hand = { new() { Class = "Mandate", Count = 3 }, new() { Class = "Decree", Count = 3 }, new() { Class = "Injunction", Count = 2 }, new() { Class = "Statute", Count = 2 } },
            Collective = { new() { Class = "Wasp", Count = 1 } },
        },
        // the same, a Shiv: it fires, breaks off and is caught on its way out (the banner said "the enemy has left the field": fixed)
        "caught" => new BattleTestSetup
        {
            Name = "script-caught", You = "Hand", Enemy = "Computer", Owner = "Neutral", Diameter = 20, Seed = 1, FieldNumber = 1, Debris = 0,
            Hand = { new() { Class = "Mandate", Count = 3 }, new() { Class = "Decree", Count = 3 }, new() { Class = "Injunction", Count = 2 }, new() { Class = "Statute", Count = 2 } },
            Collective = { new() { Class = "Shiv", Count = 1 } },
        },
        // the rules lead's #611 case (T122c hopeless-fight seeds, #611 949970e): the Collective fires, is beaten and leaves having lost nothing;
        // seed 19 = 1671 ticks, result hash F5ABC439DB0B799F, the Hand loses nothing
        "beaten-fired" => new BattleTestSetup
        {
            Name = "script-beaten-fired", You = "Hand", Enemy = "Computer", Owner = "Neutral", Seed = 19, FieldNumber = 19, Debris = 8,
            Hand = { new() { Class = "Mandate", Count = 4 }, new() { Class = "Decree", Count = 2 }, new() { Class = "Statute", Count = 1 } },
            Collective = { new() { Class = "Rake", Count = 2 }, new() { Class = "Grudge", Count = 1 } },
        },
        // Shivs and Wasps that hit two Decrees and leave: FiredAndLeft (#611 949970e), never "refused battle" (Admiral)
        "fired-left" => new BattleTestSetup
        {
            Name = "script-fired-left", You = "Hand", Enemy = "Computer", Owner = "Neutral", Diameter = 30, Seed = 1, FieldNumber = 1, Debris = 0,
            Hand = { new() { Class = "Mandate", Count = 3 }, new() { Class = "Decree", Count = 3 }, new() { Class = "Injunction", Count = 2 }, new() { Class = "Statute", Count = 2 } },
            Collective = { new() { Class = "Shiv", Count = 2 }, new() { Class = "Wasp", Count = 2 } },
        },
        // a ship under fire that cannot reply (Admiral on #610): a Passive Mandate parked 7 steps from a Grudge (reach 8 against its 6,
        // but sight only 6), spotted by a passive Wasp (sight 10) close by
        "underfire" or "selfdefence" => new BattleTestSetup
        {
            Name = "script-underfire", You = "Hand", Enemy = "Still", Owner = "Neutral", Diameter = 22, Seed = 1, FieldNumber = 1, Debris = 0,
            Hand = { new() { Class = "Mandate", Count = 1 } },
            Collective = { new() { Class = "Grudge", Count = 1 }, new() { Class = "Wasp", Count = 1 } },
        },
        // the player's hands (Admiral, after #602): you command the Hand against the computer admiral, fog on, 1x; every kind of order
        "film-orders" => new BattleTestSetup
        {
            Name = "film-orders", You = "Hand", Enemy = "Computer", Owner = "Collective", Fog = true, Speed = 1, Diameter = 22, Debris = 8, FieldNumber = 3, Seed = 2,
            Hand = { new() { Class = "Edict", Count = 1 }, new() { Class = "Subpoena", Count = 1 }, new() { Class = "Mandate", Count = 2 }, new() { Class = "Decree", Count = 2 },
                new() { Class = "Writ", Count = 1 }, new() { Class = "Warrant", Count = 1 }, new() { Class = "Sickle", Count = 4 }, new() { Class = "Gleaner", Count = 2 } },
            Collective = { new() { Class = "Barricade", Count = 1 }, new() { Class = "Rake", Count = 2 }, new() { Class = "Shiv", Count = 1 }, new() { Class = "Wasp", Count = 1 },
                new() { Class = "Dodger", Count = 1 }, new() { Class = "Fang", Count = 3 }, new() { Class = "Swift", Count = 2 } },
        },
        "specials" => new BattleTestSetup
        {
            Name = "script-specials", Enemy = "Still", You = "Hand", Owner = "Neutral", Diameter = 22, Seed = 1, FieldNumber = 1, Debris = 0,
            Hand = { new() { Class = "Edict", Count = 1 }, new() { Class = "Subpoena", Count = 1 }, new() { Class = "Mandate", Count = 1 }, new() { Class = "Decree", Count = 1 } },
            Collective = { new() { Class = "Snare", Count = 1 }, new() { Class = "Rake", Count = 1 }, new() { Class = "Shiv", Count = 1 }, new() { Class = "Wasp", Count = 1 } },
        },
        _ => new BattleTestSetup
        {
            Name = "script-orders", Enemy = "Scripted", You = "Hand", Owner = "Hand", FieldNumber = 3, Seed = 1, Debris = 8,
            Hand = { new() { Class = "Mandate", Count = 2 }, new() { Class = "Writ", Count = 1 }, new() { Class = "Warrant", Count = 1 } },
            Collective = { new() { Class = "Rake", Count = 2 }, new() { Class = "Shiv", Count = 1 }, new() { Class = "Wasp", Count = 1 } },
        },
    };

    /// <summary>A preset played as the Hand against the computer admiral, fog on, at 1x (the rings scripts: the pictures before and after
    /// the rings are taken from this same battle).</summary>
    static BattleTestSetup Play(BattleTestSetup from)
    {
        var s = from.Copy();
        s.You = "Hand"; s.Enemy = "Computer"; s.Fog = true; s.Speed = 1; s.Backdrop = "planet"; s.Seed = 2; s.FieldNumber = 2;
        return s;
    }

    /// <summary>A film strip's battle: the setup as given, watched (two computer admirals) with fog on through the Hand's eyes, at 1x.</summary>
    static BattleTestSetup Film(BattleTestSetup from)
    {
        var s = from.Copy();
        s.You = "Watch"; s.Enemy = "Computer"; s.Fog = true; s.Speed = 1; s.Backdrop = "planet";
        return s;
    }

    public void Attach(TacticalScreen s)
    {
        _s = s;
        Log($"battle script '{Kind}', renderer {RenderingServer.GetCurrentRenderingMethod()}, pitch {TacticalScreen.Pitch}");
        _ = Guarded(s, Kind is "look" or "debris" ? s.ScriptLook(this) : Kind == "specials" ? s.ScriptSpecials(this) : Kind == "fighters" ? s.ScriptFighters(this) : Kind == "closing" ? s.ScriptClosing(this) : Kind == "camera" ? s.ScriptCamera(this) : Kind == "feel" ? s.ScriptFeel(this) : Kind == "notices" ? s.ScriptNotices(this) : Kind == "underfire" ? s.ScriptUnderFire(this) : Kind == "rings-hulk" ? s.ScriptRingsHulk(this) : Kind.StartsWith("rings-") ? s.ScriptRings(this) : Kind == "selfdefence" ? s.ScriptSelfDefence(this) : Kind is "refused-early" or "caught" or "beaten-fired" or "fired-left" ? s.ScriptOutmatched(this) : Kind == "after-bench" ? s.ScriptAfterBench(this) : Kind == "film-orders" ? s.ScriptOrdersFilm(this) : Kind.StartsWith("film") ? s.ScriptFilm(this) : s.ScriptOrders(this));
    }

    /// <summary>A script that throws is a failure with its exception in the log, not a run that hangs until the time limit.</summary>
    async System.Threading.Tasks.Task Guarded(TacticalScreen s, System.Threading.Tasks.Task run)
    {
        try { await run; }
        catch (Exception e) { Log("EXCEPTION " + e); Failures++; Finish(s.GetTree()); }
    }

    /// <summary>A check run after every frame of the battle screen while a script plays (the rings scripts' audits).</summary>
    internal Action EachFrame;

    public void Process(float dt) => EachFrame?.Invoke();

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

    /// <summary>The hex nearest a place given as whole tile steps east (x) and south (y) of the centre: script positions, whatever the grid.</summary>
    static Tile Sq(float x, float y) => TacticalLook.TileAt(new Vector3(x * TacticalLook.T, 0, y * TacticalLook.T));

    void Push(InputEvent e) => GetViewport().PushInput(e, true);

    void Mouse(MouseButton b, bool pressed, Vector2 at, bool shift = false, bool dbl = false)
    {
        _scriptMouse = at; _scriptButton = pressed ? b : MouseButton.None; _scriptShift = shift && pressed;
        Push(new InputEventMouseButton { ButtonIndex = b, Pressed = pressed, Position = at, GlobalPosition = at, ShiftPressed = shift, DoubleClick = dbl });
    }

    void MoveMouse(Vector2 at, Vector2 rel)
    {
        _scriptMouse = at;
        Push(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = rel, ButtonMask = _scriptButton switch { MouseButton.Left => MouseButtonMask.Left, MouseButton.Right => MouseButtonMask.Right, _ => 0 } });
    }

    /// <summary>Where the script's mouse is and what it holds (the orders film draws it: a screenshot has no cursor).</summary>
    Vector2 _scriptMouse = new(-100, -100);
    MouseButton _scriptButton = MouseButton.None;
    bool _scriptShift;

    async Task Click(MouseButton b, Vector2 at, bool shift = false)
    {
        MoveMouse(at, Vector2.Zero); await Frames(1);
        Mouse(b, true, at, shift); await Frames(1);
        Mouse(b, false, at, shift); await Frames(2);
    }

    /// <summary>
    /// A panel button clicked as a player does it, on a RUNNING battle (Admiral, after #604: a check that passes only paused does not count): the
    /// battle plays during the click, the mouse rests on the button, the press lasts 0.12 s (at least one engine tick), then the pause is put
    /// back as it was. Returns whether the button was still the one on screen at the release.
    /// </summary>
    async Task<bool> RealClick(Button b)
    {
        if (b == null) return false;
        bool was = _paused; _paused = false;
        var at = b.GetGlobalRect().GetCenter();
        MoveMouse(at, Vector2.Zero); await WaitSeconds(0.15);
        Mouse(MouseButton.Left, true, at); await WaitSeconds(0.12);
        bool same = IsInstanceValid(b) && !b.IsQueuedForDeletion();
        Mouse(MouseButton.Left, false, at); await Frames(2);
        _paused = was;
        return same;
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

        // 1. pick a ship by clicking its marker; place it on a free tile of the zone with a dragged facing (south-east)
        var own = _own.OrderBy(u => u.Id).ToList();
        var a = own[0];
        await Reveal(a.Anchor);
        if (_draw.TryGetValue(a.Id, out var da) && MarkerAt(da) is Vector2 ma) await Click(MouseButton.Left, ma);
        sc.Check(_sel.Count == 1 && _sel.Contains(a.Id), $"left click on a marker picks {NameOf(a.Id)}");
        var zone = _b.View(you).Zone;
        var used = new HashSet<Tile>(_own.SelectMany(u => u.Tiles));
        var debris = new HashSet<Tile>(_view.KnownDebris);
        var spot = zone.Where(t => !used.Contains(t) && !debris.Contains(t) && !used.Any(x => Field.Steps(x, t) <= 1))
            .OrderBy(t => Math.Abs(t.X - 3)).ThenBy(t => t.South).First();
        await Reveal(spot);
        await DragRight(ScreenOf(spot), ScreenOf(new Tile(spot.X + 2, spot.Y)));
        a = Own(a.Id);
        sc.Check(a.Anchor == spot && a.Facing == 2, $"right drag in the zone places it at {spot} facing south-east (engine: {a.Anchor}, facing {a.Facing})");
        await Shot(sc, "script-2-placed.png");

        // 2. Begin
        sc.Check(await RealClick(_beginBtn), "Begin battle takes a real click");
        await Frames(3);
        sc.Check(_b.Phase == Phase.Running, "Begin battle starts the clock");
        _paused = true;

        // fog you can see: the shaded area is the engine's sight, every own ship stands in it, and some of the field is not seen
        await Ticks(1);
        sc.Check(_sight != null && _own.All(u => _sight.Contains(u.Anchor)) && _sight.Count < _b.Field.Tiles.Count,
            $"fog: {_sight?.Count ?? 0} of {_b.Field.Tiles.Count} tiles seen, every own ship inside");
        ShowWholeField(); await Frames(40);
        await Shot(sc, "script-fog-whole.png");

        // the four firing sides of one picked ship, with their labels
        SelectIds(new[] { a.Id });
        await Reveal(a.Anchor);
        _distGoal = 14000; await Frames(30);
        sc.Check(_arcs == null, $"a plain pick does not draw {NameOf(a.Id)}'s firing sides (Admiral, after the orders film)");
        HoldKey(Godot.Key.R, true); await Frames(3);
        sc.Check(_arcs is { } arcs && arcs.id == a.Id && arcs.fire.Count == 4 && arcs.fire.Any(f => f > 0), $"R held: {NameOf(a.Id)}'s four firing sides");
        await Shot(sc, "script-arcs.png");
        HoldKey(Godot.Key.R, false); await Frames(2);
        if (_draw.TryGetValue(a.Id, out var dArc) && MarkerAt(dArc) is Vector2 mArc) { MoveMouse(mArc, Vector2.Zero); await Frames(3); }
        sc.Check(_arcs is { } arcsH && arcsH.id == a.Id, "the mouse on the picked ship: its firing sides too");
        MoveMouse(new Vector2(20, 400), Vector2.Zero); await Frames(2);

        // 3. right click on an empty tile: a move
        var b = own[1];
        await Reveal(b.Anchor);
        if (_draw.TryGetValue(b.Id, out var db) && MarkerAt(db) is Vector2 mb) await Click(MouseButton.Left, mb);
        sc.Check(_sel.SetEquals(new[] { b.Id }), $"click picks {NameOf(b.Id)} alone");
        int toward = _b.View(you).North ? 1 : -1;
        Tile Free(Tile near) => _b.Field.Tiles.Where(t => !debris.Contains(t) && !used.Contains(t)).OrderBy(t => Field.Dist2(t, near)).ThenBy(t => t.South).ThenBy(t => t.X).First();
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
            sc.Check(_feed.Skip(Math.Max(0, before - 1)).Any(f => f.L.Text.Contains("debris")), $"a move onto known debris {rock} is refused and the refusal is shown");
        }

        // 7. a right drag gives an arrival facing; run until the ship arrives and check it faces north-west
        var c = own[2];
        SelectIds(new[] { c.Id });
        var dest3 = Free(new Tile(c.Anchor.X - 2, c.Anchor.Y + toward * 2));
        await Reveal(dest3);
        await DragRight(ScreenOf(dest3), ScreenOf(new Tile(dest3.X - 2, dest3.Y))); // two hexes north-west: facing 5
        await Ticks(1);
        sc.Check(Own(c.Id).Order == OrderKind.Move, $"right drag gives {NameOf(c.Id)} a move with a facing");
        for (int i = 0; i < 1200 && Own(c.Id) is UnitView cv && (cv.Order == OrderKind.Move || cv.TurnFrom != cv.TurnTo); i++) await Ticks(1);
        var cEnd = Own(c.Id);
        sc.Check(cEnd != null && cEnd.Anchor == dest3 && cEnd.Facing == 5, $"it arrives at {dest3} facing north-west (engine: {cEnd?.Anchor}, facing {cEnd?.Facing})");

        // 7b. a group order: while the right button is held the ghosts show where each ship goes; after release the engine sends them exactly there
        var grp = _own.Where(Mine).OrderBy(u => u.Id).Take(3).ToList();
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
            if (!midShot && _bolts.Count > 30) { _speed = 1; FocusOn(_own.Select(u => u.Id)); await Frames(30); await Shot(sc, "script-5-fight.png"); midShot = true; _speed = 16; }
        }
        sc.Check(_ended, $"the battle ends (at {TacticalLook.Clock(_view.Tick)})");
        await Frames(5);
        await Shot(sc, "script-6a-ending-banner.png");
        await AwaitReport(sc);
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

    static IEnumerable<Node> Tree(Node n) { foreach (Node c in n.GetChildren()) { yield return c; foreach (var d in Tree(c)) yield return d; } }

    Button PanelButton(string startsWith) => Tree(_unitBox).OfType<Button>().FirstOrDefault(b => b.Text.StartsWith(startsWith) && !b.IsQueuedForDeletion());
    bool PanelSays(string part) => Tree(_unitBox).OfType<Label>().Any(l => !l.IsQueuedForDeletion() && l.Text.Contains(part));

    async Task Refresh() { _viewDirty = true; await Frames(3); }

    static void HoldKey(Godot.Key k, bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = k, Pressed = down });

    /// <summary>Squadrons through the screen (step 3): the hangar, Launch, a wing picked by one click, one squadron by Ctrl+click, the crowded
    /// tile's list with Shift, the shield cursor and Defend, the stranded warning before a retreat, Recall and docking, then the fight.</summary>
    public async Task ScriptFighters(TacticalScript sc)
    {
        await Frames(10);
        sc.Check(_b.Phase == Phase.Running, "you attack: the battle starts at once");
        _paused = true;
        var docked = _view.Own.Where(u => u.Docked).Select(u => u.Id).ToList();
        sc.Check(docked.Count == 8, $"8 squadrons start aboard their carriers (engine: {docked.Count})");
        sc.Check(docked.All(id => !_draw.ContainsKey(id)) && !_rosterRows.Keys.Any(k => k.StartsWith("w")), "docked squadrons are not drawn and have no roster row");
        var mandate = _own.First(u => u.ClassName == "Mandate");
        var decree = _own.First(u => u.ClassName == "Decree");

        // 1. the carrier's panel: its hangar
        await Reveal(mandate.Anchor);
        _distGoal = 9000; await Frames(30);
        if (_draw.TryGetValue(mandate.Id, out var dm) && MarkerAt(dm) is Vector2 mm) await Click(MouseButton.Left, mm);
        await Refresh();
        sc.Check(_sel.SetEquals(new[] { mandate.Id }) && PanelSays("Hangar: 6 aboard"), "a click on the Mandate shows its hangar: 6 aboard");
        sc.Check(PanelButton("Launch") is Button lb && !lb.Disabled && PanelButton("Recall") is Button rb0 && rb0.Disabled, "Launch is offered, Recall is not (none out)");
        await Shot(sc, "fighters-1-hangar.png");

        // 2. Launch: in 5 s the six squadrons are on the field, drawn, with markers
        sc.Check(await RealClick(PanelButton("Launch")), "the Launch button is there and takes a real click on the running battle");
        await Ticks(1);
        sc.Check(Own(mandate.Id).LaunchTicksLeft >= 0, $"Launch reaches the engine (launching, {Own(mandate.Id).LaunchTicksLeft} ticks left)");
        await Ticks(55);
        var out1 = _own.Where(u => u.IsSquadron && u.Carrier == mandate.Id).ToList();
        sc.Check(out1.Count == 6, $"6 squadrons launched (engine: {out1.Count} out)");
        // at play zoom the marker alone stands for a squadron (Admiral, after the film strips); its craft show when the camera is close
        sc.Check(out1.All(u => _draw.TryGetValue(u.Id, out var d) && d.Visible && d.CraftNow == 12 && d.Craft.Count(c => c.Visible) == (CraftClose ? 12 : 0) && MarkerAt(d) != null),
            $"each has 12 craft and a marker ({(CraftClose ? "close: craft drawn" : "play zoom: craft hidden, marker with its count")})");
        float wasDist = _dist;
        _dist = _distGoal = TacticalLook.SquadCraftDist * 0.6f; await Frames(3);
        sc.Check(out1.All(u => _draw.TryGetValue(u.Id, out var d) && d.Craft.Count(c => c.Visible) == 12), "zoomed in, each squadron shows its 12 craft");
        _dist = _distGoal = wasDist; await Frames(3);
        sc.Check(_feed.Any(f => f.L.Text.Contains("launched 6 squadrons")), "the messages say: launched 6 squadrons");
        sc.Check(_rosterRows.Keys.Count(k => k.StartsWith("w")) == 1, "the roster shows the wing as one row");
        await Frames(5);
        await Shot(sc, "fighters-2-launched.png");

        // 3. a click on one squadron picks its wing; Ctrl+click picks that squadron alone
        var q0 = out1[0];
        _sel.Clear(); HudSelectionChanged();
        await Reveal(TacticalLook.World(q0.Anchor));
        if (_draw.TryGetValue(q0.Id, out var dq) && MarkerAt(dq) is Vector2 mq) await Click(MouseButton.Left, mq);
        sc.Check(_sel.SetEquals(out1.Select(u => u.Id)), $"a click on a squadron picks its whole wing ({_sel.Count} picked)");
        await Refresh();
        sc.Check(PanelSays("'s wing"), "the panel names the wing");
        await Shot(sc, "fighters-3-wing.png");
        if (_draw.TryGetValue(q0.Id, out dq) && MarkerAt(dq) is Vector2 mq2)
        {
            MoveMouse(mq2, Vector2.Zero); await Frames(1);
            Push(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = mq2, GlobalPosition = mq2, CtrlPressed = true }); await Frames(1);
            Push(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = mq2, GlobalPosition = mq2, CtrlPressed = true }); await Frames(2);
        }
        sc.Check(_sel.SetEquals(new[] { q0.Id }), $"Ctrl+click picks that squadron alone ({_sel.Count} picked)");

        // 4. the crowded tile: its list, and Shift+click picks several from it
        var crowded = _own.GroupBy(u => u.Anchor).OrderByDescending(g => g.Count()).First();
        await Reveal(crowded.Key);
        _distGoal = 7000; await Frames(30);
        var at = ScreenOf(crowded.Key);
        MoveMouse(new Vector2(GetViewportRect().Size.X * 0.75f, GetViewportRect().Size.Y * 0.2f), Vector2.Zero); await Frames(2); // off the tile (and off the camera buttons) first (the click before opened its list)
        sc.Check(!_hoverPanel.Visible, "away from the tile its list closes");
        double t0 = Time.GetTicksMsec() / 1000.0;
        MoveMouse(at, Vector2.Zero); await Frames(1);
        // the cloud renders slowly: check the delay only when this frame came within it
        if (Time.GetTicksMsec() / 1000.0 - t0 < HoverDelay) sc.Check(!_hoverPanel.Visible, "the list waits a moment before it opens (hover delay)");
        else sc.Log("hover delay not checked: the frame took longer than the delay");
        for (int i = 0; i < 120 && !_hoverPanel.Visible; i++) await Frames(1);
        var rows = Tree(_hoverBox).OfType<Button>().Where(b => b.HasMeta("unit") && !b.IsQueuedForDeletion()).ToList();
        sc.Check(_hoverPanel.Visible && rows.Count == crowded.Count(), $"the tile {crowded.Key} lists its {crowded.Count()} units ({rows.Count} rows)");
        var squadRows = rows.Where(b => Unit((int)b.GetMeta("unit"))?.IsSquadron == true).Take(2).ToList();
        _sel.Clear(); HudSelectionChanged();
        HoldKey(Godot.Key.Shift, true);
        int rowClicks = 0;
        foreach (var b in squadRows) { if (await RealClick(b)) rowClicks++; await Frames(1); }
        sc.Check(squadRows.Count > 0 && rowClicks == squadRows.Count, $"every squadron roster row takes a real Shift click ({rowClicks} of {squadRows.Count})");
        HoldKey(Godot.Key.Shift, false);
        var two = squadRows.Select(b => (int)b.GetMeta("unit")).ToList();
        sc.Check(two.Count == 2 && _sel.SetEquals(two) && squadRows.All(b => b.Text.StartsWith("> ")), $"Shift+click in the list picks two squadrons, marked in the list ({_sel.Count} picked)");
        await Shot(sc, "fighters-4-tile-list.png");

        // 5. the wing over the Decree: the shield cursor; a right click sends it to defend the Decree
        SelectIds(out1.Select(u => u.Id));
        decree = Own(decree.Id);
        await Reveal(decree.Anchor);
        _distGoal = 12000; await Frames(30);
        if (_draw.TryGetValue(decree.Id, out var dd) && MarkerAt(dd) is Vector2 md)
        {
            MoveMouse(md, Vector2.Zero); await Frames(2);
            sc.Check(TacticalLook.Current == TacticalLook.Cursor.Defend, $"the cursor over the Decree is the shield ({TacticalLook.Current})");
            MoveMouse(ScreenOf(_b.Field.Tiles.First(t => !_own.Any(u => u.Tiles.Contains(t)) && !_view.KnownDebris.Contains(t) && Field.Dist2(t, decree.Anchor) > 8 && Field.Dist2(t, decree.Anchor) < 30)), Vector2.Zero); await Frames(2);
            sc.Check(TacticalLook.Current == TacticalLook.Cursor.Move, $"over an empty tile it is the move cursor again ({TacticalLook.Current})");
            await Click(MouseButton.Right, md);
        }
        await Ticks(1);
        sc.Check(out1.All(u => Own(u.Id) is UnitView v && v.Order == OrderKind.Defend && v.OrderTarget == decree.Id), "a right click on the Decree: the wing defends it (engine: Defend)");
        await Ticks(30);
        await Shot(sc, "fighters-5-defend.png");

        // 6. before a retreat: the Mandate's squadrons would have nowhere to land (the Decree is full)
        SelectIds(new[] { mandate.Id });
        await Reveal(Own(mandate.Id).Anchor);
        await Refresh();
        int strand = Own(mandate.Id).StrandedIfLeaves;
        sc.Check(await RealClick(PanelButton("Retreat")), "the Retreat button is there and takes a real click");
        await Refresh();
        sc.Check(strand == 6 && PanelSays("6 squadrons will have no carrier") && PanelButton("Retreat: click again (6 stranded)") != null,
            $"the first Retreat click warns: 6 squadrons stranded (engine: {strand})");
        await Shot(sc, "fighters-6-retreat-warning.png");
        sc.Check(Own(mandate.Id).Order != OrderKind.Retreat, "one click gives no retreat");

        // 7. Recall: the squadrons fly home and dock; the hangar shows them again
        SelectIds(new[] { mandate.Id });
        await Refresh();
        sc.Check(await RealClick(PanelButton("Recall")), "the Recall button is there and takes a real click");
        await Ticks(1);
        sc.Check(out1.All(u => Own(u.Id)?.Order == OrderKind.Recall), "Recall reaches the engine (each squadron: Recall)");
        for (int i = 0; i < 600 && _own.Any(u => u.IsSquadron && u.Carrier == mandate.Id); i++) await Ticks(1);
        await Refresh();
        int home = Own(mandate.Id).DockedSquadrons?.Count ?? 0;
        sc.Check(home == 6 && out1.All(u => !_draw.ContainsKey(u.Id) || Own(u.Id)?.Docked == false), $"all 6 docked again, gone from the picture (engine: {home} docked)");
        sc.Check(_feed.Any(f => f.L.Text.Contains("docked on")) && PanelSays($"Hangar: {home} aboard"), $"the messages and the hangar say so (hangar: {home} aboard)");
        sc.Check(out1.Where(u => Own(u.Id)?.Docked == true).All(u => !_draw.ContainsKey(u.Id)), "every docked squadron left the picture");

        // 8. launch again, take the fleet to the middle and fight; pictures of squadrons at work, then the whole field
        sc.Check(await RealClick(PanelButton("Launch")), "Launch again: the button is there and takes a real click");
        await Ticks(60);
        var all = _own.Where(Mine).Select(u => u.Id).ToList();
        SelectIds(all);
        OrderBehaviour(Behaviour.Aggressive);
        var mid = _b.Field.Tiles.Where(t => !_view.KnownDebris.Contains(t)).OrderBy(t => Field.Dist2(t, new Tile(0, 0))).First();
        OrderMove(all, mid, -1, false);
        _sel.Clear();
        _paused = false; _speed = 8;
        double started = Time.GetTicksMsec() / 1000.0;
        bool shot = false;
        while (!_ended && Time.GetTicksMsec() / 1000.0 - started < 240)
        {
            await Frames(1);
            var firing = _draw.Values.Where(d => d.Squad && d.Visible && !d.Gone).ToList();
            if (!shot && _bolts.Count > 40 && firing.Count > 0 && _view.Enemies.Count > 0)
            {
                _speed = 1; _paused = true;
                var f = firing.OrderBy(d => _view.Enemies.Min(e => (TacticalLook.World(e.Anchor) - d.Shown).Length())).First();
                _pivotGoal = _pivot = f.Shown with { Y = 0 }; _distGoal = _dist = 6000;
                await Frames(25);
                await Shot(sc, "fighters-7-fight-close.png");
                ShowWholeField(); await Frames(45);
                await Shot(sc, "fighters-8-fight-whole.png");
                shot = true; _paused = false; _speed = 16;
            }
        }
        sc.Check(shot, "squadrons fought on screen (pictures taken)");
        sc.Check(_ended, $"the battle ends (at {TacticalLook.Clock(_view.Tick)})");
        await AwaitReport(sc);
        await Shot(sc, "fighters-9-report.png");
        sc.Log("sounds played: " + string.Join(", ", SoundsPlayed.Select(kv => $"{kv.Key} {kv.Value}")));
        sc.Check(SoundsPlayed.GetValueOrDefault("fighter-pass") > 0, "the fighter fly-by sound played");
        sc.Finish(GetTree());
    }

    /// <summary>The closing field's warnings (Admiral, #582 review): you attack and sit still with squadrons out; the banner counts down from
    /// 30 s, the next row shows and flashes, a ship or squadron on it is named, and squadrons left with no berth are called out.</summary>
    public async Task ScriptClosing(TacticalScript sc)
    {
        await Frames(10);
        sc.Check(_b.Phase == Phase.Running && _view.IsAttacker, "you attack: your edge can close");
        var mandate = _own.First(u => u.ClassName == "Mandate");
        OrderLaunch(new[] { mandate.Id });
        _paused = true;
        int H = (int)_eyes;
        async Task Until(Func<bool> done, int max) { for (int i = 0; i < max && !done() && _b.Phase == Phase.Running; i++) await Ticks(1); await Frames(3); }

        await Until(() => _view.TicksToClose[H] is >= 0 and <= 300, 3000);
        sc.Check(_banner.Visible && BannerLines.FirstOrDefault()?.StartsWith("Fire or advance: your edge of the field closes in 0:30") == true,
            $"30 s before the first row: the banner counts down ({BannerLines.FirstOrDefault()})");
        sc.Check(_nextRow.Count > 0 && _nextRow.All(t => !_b.ClosingTiles(_eyes, _view.ClosedRows[H]).Contains(t)), $"the row that closes next is shown ({_nextRow.Count} tiles)");
        FocusOn(_own.Select(u => u.Id)); _distGoal = 22000; await Frames(45);
        await Shot(sc, "closing-1-countdown.png");

        await Until(() => _view.TicksToClose[H] <= 80, 400);
        sc.Check(BannerLines.FirstOrDefault()?.Contains("0:08") == true, $"the countdown runs ({BannerLines.FirstOrDefault()})");
        await Shot(sc, "closing-2-flash.png");

        int played = SoundsPlayed.GetValueOrDefault("alarm-closing");
        await Until(() => _view.ClosedRows[H] > 0, 200);
        sc.Check(_view.ClosedRows[H] == 1 && SoundsPlayed.GetValueOrDefault("alarm-closing") > played, "the first row closes with the alarm");
        sc.Check(BannerLines.FirstOrDefault()?.StartsWith("Your edge is closing: the next row goes in") == true, $"then the banner gives the next row ({BannerLines.FirstOrDefault()})");

        await Until(() => BannerLines.Any(l => l.Contains("on that row")), 2000);
        var line = BannerLines.FirstOrDefault(l => l.Contains("on that row"));
        sc.Check(line != null && _banner.SelfModulate.A <= 1f, $"a unit on the next row is named in red ({line})");
        var onRow = _own.Where(u => _nextRow.Contains(u.Anchor)).ToList();
        string all = string.Join(" / ", BannerLines);
        sc.Check(onRow.Count > 0 && onRow.All(u => all.Contains(NameOf(u.Id)) || all.Contains("more")) && (!onRow.Any(u => u.IsSquadron) || all.Contains("lost in")),
            $"the named units are the ones on the row ({string.Join(", ", onRow.Select(u => NameOf(u.Id)))}): {all}");
        if (onRow.Count > 0) { _pivotGoal = _pivot = TacticalLook.World(onRow[0].Anchor); _distGoal = _dist = 16000; }
        await Frames(30);
        await Shot(sc, "closing-3-on-row.png");

        await Until(() => Own(mandate.Id) == null, 3000);
        await Until(() => BannerLines.Any(l => l.Contains("no carrier with room")) || _said.Any(l => l.Contains("had no carrier with room")), 20);
        // on hexes the first row can take the squadrons' only other carrier too, so they are lost at once: then the messages say so
        sc.Check(Own(mandate.Id) == null && (BannerLines.Any(l => l.Contains("no carrier with room")) || _said.Any(l => l.StartsWith("You lost") && l.Contains("squadron"))), $"the Mandate pushed out: its squadrons out are called out, or their loss told ({BannerLines.LastOrDefault()}; phase {_b.Phase}, tick {_view.Tick}, rows {_view.ClosedRows[H]}, mandate {Own(mandate.Id)?.Anchor})");
        FocusOn(_own.Select(u => u.Id)); _distGoal = 22000; await Frames(45);
        await Shot(sc, "closing-4-stranded.png");
        sc.Finish(GetTree());
    }

    /// <summary>The specials through the screen (Admiral's list after #584): interdiction on and off with the whole-field rim, an enemy jump
    /// blocked then counting down over its marker, the Hold beam with its pull slid, the trapped side's banner and arrow, retreat by a picked
    /// edge tile and its blocked jump, the computer admiral's break-off banner, refusal words, and the computer admiral as the default enemy.</summary>
    public async Task ScriptSpecials(TacticalScript sc)
    {
        await Frames(10);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        _paused = true;
        var them = _you == Side.Hand ? Side.Collective : Side.Hand;
        long Enemy(TacticalOrder o) => _b.Submit(them, o);
        async Task Until(Func<bool> done, int max) { for (int i = 0; i < max && !done() && _b.Phase == Phase.Running; i += 3) await Ticks(3); await Frames(3); }
        bool Said(string part) => _said.Any(l => l.Contains(part));
        int Id(Side s, string cls) => _b.ObserverView().Own.First(u => u.Side == s && u.ClassName == cls).Id;
        int edict = Id(_eyes, "Edict"), subpoena = Id(_eyes, "Subpoena"), mandate = Id(_eyes, "Mandate"), decree = Id(_eyes, "Decree");
        int snare = Id(them, "Snare"), rake = Id(them, "Rake"), shiv = Id(them, "Shiv"), wasp = Id(them, "Wasp");

        var def = new BattleTestSetup { You = "Hand" }.ToCore();
        sc.Check(def.Collective.Commander == Commander.Computer && new BattleTestSetup { You = "Hand", Enemy = "Scripted" }.ToCore().Collective.Commander == Commander.Scripted,
            "the test mode's default enemy is the computer admiral; Scripted is still a choice");

        // both sides passive, then into sight of each other
        SelectIds(_own.Where(Mine).Select(u => u.Id)); OrderBehaviour(Behaviour.Passive);
        var theirs = new[] { snare, rake, shiv, wasp };
        Enemy(new SetBehaviourOrder(theirs, Behaviour.Passive));
        int sy = Math.Sign(_own.Where(Mine).Average(u => u.Anchor.South)); if (sy == 0) sy = 1;
        // meet near the east edge, so an enemy leaving by it stays in your sight
        OrderMove(_own.Where(Mine).Select(u => u.Id).ToList(), Sq(6, sy * 2), -1, false);
        Enemy(new MoveOrder(theirs, new[] { Sq(6, -sy * 2) }));
        _sel.Clear();
        await Until(() => _view.Enemies.Count >= 3, 900);
        sc.Check(_view.Enemies.Count >= 3, $"the fleets meet in the middle ({_view.Enemies.Count} enemies in sight)");

        // 1. your interdiction field: the panel's switch, the rim of the whole field
        SelectIds(new[] { subpoena }); await Refresh();
        var on = PanelButton("Interdiction: off");
        sc.Check(on != null, "a ship with a gravity well shows the interdiction switch");
        SelectIds(new[] { mandate }); await Refresh();
        sc.Check(PanelButton("Interdiction") == null && PanelButton("Hold beam") == null, "a Mandate (no gravity well, Hold beam power 3) shows neither special");
        SelectIds(new[] { subpoena }); await Refresh();
        on = PanelButton("Interdiction: off");
        sc.Check(on != null && await RealClick(on), "the interdiction switch is there and takes a real click on the running battle");
        await Ticks(2); await Refresh();
        sc.Check(Own(subpoena)?.Interdicting == true && Said("interdiction field is on") && PanelButton("Interdiction: on") != null, "the switch turns the field on: the engine has it, the messages say so");
        ShowWholeField(); _dist = _distGoal; _pivot = _pivotGoal; await Frames(20);
        await Shot(sc, "specials-1-interdiction-whole-field.png");

        // 2. an enemy tries to jump out under your field: its countdown is blocked, shown over its marker
        var rakeEdge = _edges.OrderByDescending(t => TacticalLook.World(t).X).ThenBy(t => Math.Abs(t.South + 2 * sy)).First(); // the east edge, a little toward the enemy
        Enemy(new SetBehaviourOrder(new[] { rake }, Behaviour.Defensive)); // a quiet (passive) ship is harder to see: this one must be seen leaving
        Enemy(new RetreatOrder(new[] { rake }, new[] { rakeEdge }));
        await Until(() => Unit(rake) is UnitView r0 && r0.CountdownTicksLeft >= 0, 1500);
        var ro0 = _b.ObserverView().Own.FirstOrDefault(u => u.Id == rake);
        sc.Log($"Rake: edge {rakeEdge}, at {ro0?.Anchor}, order {ro0?.Order}, countdown {ro0?.CountdownTicksLeft}, seen {Unit(rake) != null}, retreat orders logged {_b.OrderLog.Count(o => o.Order is RetreatOrder)}");
        await Ticks(6); await Frames(2);
        sc.Check(Unit(rake)?.CountdownTicksLeft == _p.JumpTicks, $"an enemy at the edge under your field: its countdown stays full ({Unit(rake)?.CountdownTicksLeft})");
        sc.Check(CountdownsShown.Any(c => c.StartsWith("Rake") && c.EndsWith("jump blocked")), $"\"jump blocked\" shows over the Rake ({string.Join("; ", CountdownsShown)})");
        FocusOn(new[] { rake }); _distGoal = 14000; await Frames(45);
        await Shot(sc, "specials-2-enemy-jump-blocked.png");

        // 3. the field off: the Rake's countdown runs, seen over its marker
        SelectIds(new[] { subpoena }); await Refresh();
        var off = PanelButton("Interdiction: on");
        sc.Check(off != null && await RealClick(off), "the interdiction switch shows on and takes a real click to turn it off");
        await Until(() => Unit(rake) is UnitView r && r.CountdownTicksLeft >= 0 && r.CountdownTicksLeft < _p.JumpTicks - 20, 300);
        await Frames(2);
        sc.Check(Own(subpoena)?.Interdicting == false && CountdownsShown.Any(c => c.StartsWith("Rake: jump 0:")), $"field off: the enemy's jump countdown runs over its marker ({string.Join("; ", CountdownsShown)})");
        await Shot(sc, "specials-3-enemy-countdown.png");
        await Until(() => Unit(rake) == null, 400);
        sc.Check(Unit(rake) == null && Said("Rake jumped out"), "the Rake jumps out when its countdown ends");

        // 4. the Hold beam: armed from the panel, a right click on the Shiv; the beam holds and pulls, the pull slides on screen
        SelectIds(new[] { edict }); await Refresh();
        var hb = PanelButton("Hold beam");
        sc.Check(hb != null, "the Edict shows the Hold beam");
        sc.Check(hb != null && await RealClick(hb), "the Hold beam button is there and takes a real click on the running battle");
        await Refresh();
        sc.Check(_holdArmed && PanelSays("Hold beam ready"), "Hold beam armed: the panel asks for a target");
        // the Shiv stops hiding and closes to 3 hexes of the Edict, so your side sees it (a passive, quiet ship is hard to see: §6.3)
        Enemy(new SetBehaviourOrder(new[] { shiv }, Behaviour.Defensive));
        var ea = Own(edict).Anchor; var sa = _b.ObserverView().Own.First(u => u.Id == shiv).Anchor;
        var near = _b.Field.Tiles.Where(t => Field.Steps(t, ea) == 3).OrderBy(t => Field.Steps(t, sa)).First();
        Enemy(new MoveOrder(new[] { shiv }, new[] { near }));
        await Until(() => Unit(shiv) != null && _b.ObserverView().Own.First(u => u.Id == shiv).Anchor == near, 600);
        if (Unit(shiv) is UnitView sv0) await Reveal(sv0.Anchor);
        if (_draw.TryGetValue(shiv, out var dsv) && MarkerAt(dsv) is Vector2 sm) await Click(MouseButton.Right, sm);
        await Ticks(1); await Refresh();
        sc.Check(!_holdArmed && Own(edict)?.Order == OrderKind.HoldBeam && Own(edict)?.OrderTarget == shiv, $"the right click on the Shiv gives the Edict its Hold beam order (shiv seen {Unit(shiv) != null}, said: {string.Join(" | ", _said.TakeLast(2))})");
        await Until(() => Own(edict)?.Holding == shiv, 1500);
        sc.Check(Own(edict)?.Holding == shiv && Said("holds Shiv in its Hold beam"), "the Edict holds the Shiv, and you are told");
        var before = Unit(shiv)?.Anchor ?? new Tile(0, 0);
        bool slid = false; float gap0 = 0;
        for (int i = 0; i < 80 && Unit(shiv)?.Anchor == before; i++) { await Ticks(1); }
        if (Unit(shiv) is UnitView sv2 && sv2.Anchor != before && _draw.TryGetValue(shiv, out var ds))
        {
            await Frames(1);
            gap0 = (ds.Shown - ds.Cur).Length();
            await Frames(20);
            float gap1 = (ds.Shown - ds.Cur).Length();
            slid = gap0 > 100 && gap1 < gap0;
            sc.Log($"pull: {before} -> {sv2.Anchor}, shown {gap0:0} m from the new tile one frame after, {gap1:0} m 20 frames later");
        }
        sc.Check(slid, "the pull moves the Shiv one tile and the screen slides it there (no jump)");
        FocusOn(new[] { edict, shiv }); await Frames(45);
        await Shot(sc, "specials-4-hold-beam.png");
        long refused = OrderHoldBeam(mandate, wasp);
        await Ticks(1);
        sc.Check(Said("its Hold beam is too weak to hold a ship"), "a Hold beam too weak is refused in plain words");

        // 5. the enemy's field on you from out of sight: banner, arrow on the rim toward it
        Enemy(new MoveOrder(new[] { snare }, new[] { Sq(-_b.Field.Radius + 2, -sy * 3) }));
        await Until(() => !_view.Enemies.Any(u => u.Id == snare), 1500);
        Enemy(new InterdictionOrder(snare, true));
        await Ticks(2);
        sc.Check(_view.Interdicted.Count == 1 && Said("Enemy interdiction field"), $"an enemy field on you: the messages say so ({(_view.Enemies.Any(u => u.Id == snare) ? "interdictor in sight" : "interdictor unseen")})");
        sc.Check(BannerLines.Any(l => l.StartsWith("Enemy interdiction field, ")), $"and a banner stays up: {BannerLines.FirstOrDefault(l => l.StartsWith("Enemy"))}");
        if (!_view.Enemies.Any(u => u.Id == snare))
            sc.Check(BannerLines.Any(l => l.Contains("somewhere to the")) && TrapHints.Any(h => h.Unit < 0), "the interdictor unseen: the banner and the arrow on the rim give its direction");
        ShowWholeField(); _dist = _distGoal; _pivot = _pivotGoal; await Frames(20);
        await Shot(sc, "specials-5-trapped-hint.png");

        // 6. retreat by an edge you pick: Retreat armed lights the edge, a right click on an edge tile sends the ships there
        SelectIds(new[] { mandate, decree }); await Refresh();
        var rb = PanelButton("Retreat");
        sc.Check(rb != null && await RealClick(rb), "the Retreat button is there and takes a real click on the running battle");
        await Refresh();
        // Space, Space (pause, play) keeps the Retreat armed (Admiral, after #604: Space used to drop it)
        bool pausedBefore = _paused;
        await PressKey(Godot.Key.Space); await Frames(2);
        bool pausedMid = _paused;
        await PressKey(Godot.Key.Space); await Frames(2); await Refresh();
        sc.Check(pausedMid != pausedBefore && _paused == pausedBefore && _retreatArmed && PanelButton("Retreat: click again") != null,
            $"Space, Space pauses and plays and the Retreat stays armed (paused {pausedBefore} > {pausedMid} > {_paused}, armed {_retreatArmed})");
        var east = _edges.OrderByDescending(t => TacticalLook.World(t).X).ThenBy(t => Math.Abs(t.South)).First();
        await Reveal(east); _distGoal = 16000; await Frames(30);
        MoveMouse(ScreenOf(east), Vector2.Zero); await Frames(3);
        sc.Check(_retreatArmed, "Retreat armed: the edge tiles light up");
        await Shot(sc, "specials-6-edge-pick.png");
        await Click(MouseButton.Right, ScreenOf(east));
        await Ticks(1); await Refresh();
        var ro = _b.OrderLog.LastOrDefault().Order as RetreatOrder;
        sc.Check(ro != null && ro.Edges != null && ro.Edges.Count == 2 && ro.Edges.Distinct().Count() == 2 && ro.Edges.All(_b.Field.IsEdge) && ro.Edges.All(t => Field.Dist2(t, east) <= 8),
            $"a right click on an edge tile retreats both ships by their own edge tiles there ({(ro?.Edges == null ? "none" : string.Join(" ", ro.Edges))})");
        sc.Check(Own(mandate)?.Order == OrderKind.Retreat, "the engine has the retreat");
        await Until(() => Said("Mandate's jump was stopped"), 2500);
        await Frames(2);
        sc.Check(Said("Mandate's jump was stopped: an enemy interdiction field is on") && CountdownsShown.Any(c => c.StartsWith("Mandate: jump blocked")),
            $"at the edge your jump is blocked by the enemy's field: message and \"jump blocked\" over it ({string.Join("; ", CountdownsShown)})");
        FocusOn(new[] { mandate }); _distGoal = 14000; await Frames(45);
        await Shot(sc, "specials-7-your-jump-blocked.png");

        // 7. a computer admiral breaking off: a banner, not only a line
        // the other side is told only once it sees a ship leaving (Admiral on #585): the Wasp, in sight, heads out
        Enemy(new RetreatOrder(new[] { wasp }));
        Enemy(new BreakOffOrder());
        await Until(() => Said("the Collective breaks off") || Said("The Collective breaks off"), 300);
        sc.Check(BannerLines.Any(l => l.StartsWith("The Collective breaks off")), $"the break-off is a banner ({string.Join(" / ", BannerLines)})");
        await Shot(sc, "specials-8-breaking-off.png");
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
            sc.Check(await RealClick(CameraButtons[key]), $"camera button {key} takes a real click");
            await Settle();
        }
        float d2 = _distGoal; await Press("in");
        sc.Check(_distGoal < d2, "the + button zooms in");
        float d3 = _distGoal; await Press("out");
        sc.Check(_distGoal > d3, "the - button zooms out");
        float y1 = _yawGoal; await Press("left");
        sc.Check(Math.Abs(_yawGoal - (y1 - Mathf.Pi / 3)) < 1e-3f && Math.Abs(Mathf.AngleDifference(_yaw, _yawGoal)) < 0.02f, "the < button turns 60 degrees, eased to rest");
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
        sc.Check(Math.Abs(_yawGoal - (y2 - Mathf.Pi / 3)) < 1e-3f, "the key in Q's place turns the view on an AZERTY board");
        string help = _keysText;
        sc.Check(help.Contains($"{TacticalLook.SlideKeys} slide") && help.Contains($"{TacticalLook.TurnKeys} turn") && CameraButtons["left"].TooltipText.Contains($"({TacticalLook.KeyLabel(Godot.Key.Q)},"),
            $"the help and the turn buttons name the keys as this keyboard prints them ({TacticalLook.SlideKeys} slide, {TacticalLook.TurnKeys} turn)");

        // Option + right click aims a facing: the ghost turns with the pointer, the next click gives it (a two-finger tap cannot drag)
        var ship = fleet.First(u => !u.IsSquadron);
        await Reveal(ship.Anchor);
        _distGoal = 12000; await Settle();
        if (_draw.TryGetValue(ship.Id, out var dsh) && MarkerAt(dsh) is Vector2 mk) await Click(MouseButton.Left, mk);
        var dt = new Tile(ship.Anchor.X, ship.Anchor.Y + (ship.Anchor.South > 0 ? -3 : 3)); // toward the middle: on the field
        var sp = ScreenOf(dt);
        MoveMouse(sp, Vector2.Zero); await Frames(1);
        Push(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = sp, GlobalPosition = sp, AltPressed = true }); await Frames(1);
        Push(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = false, Position = sp, GlobalPosition = sp, AltPressed = true }); await Frames(1);
        int orders = _b.OrderLog.Count;
        sc.Check(_drag is { Aim: true } && orders == _b.OrderLog.Count, "Option + right click waits for the facing (no order yet)");
        var aimAt = ScreenOf(new Tile(dt.X + 3, dt.Y)); // south-east of it: facing 2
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
        SelectIds(_own.Where(Mine).Select(u => u.Id));
        OrderBehaviour(Behaviour.Aggressive);
        _sel.Clear();
        _paused = false; _speed = 8;
        double started = Time.GetTicksMsec() / 1000.0;
        while (_bolts.Count < 60 && !_ended && Time.GetTicksMsec() / 1000.0 - started < 150) await Frames(1);
        _speed = 1;
        await Frames(20);
        await Shot(sc, $"look-{tag}-whole.png");
        // feel pass A: the opening view as the first builds drew it (markers full size, no fade, 22 km) and as now; then an order's ping
        _paused = true;
        TacticalLook.MarkerScale = 1f; TacticalLook.MarkerFade = false; TacticalLook.PlayZoomScale = 1f;
        CameraStart(); await Frames(20);
        await Shot(sc, $"feel-a-{tag}-old.png");
        TacticalLook.MarkerScale = 0.67f; TacticalLook.MarkerFade = true; TacticalLook.PlayZoomScale = 0.7f;
        CameraStart(); await Frames(20);
        await Shot(sc, $"feel-a-{tag}-new.png");
        var pinger = _own.Where(Mine).FirstOrDefault(u => !u.IsSquadron);
        if (pinger != null && _you != null)
        {
            var to = _b.Field.Tiles.Where(t => !_view.KnownDebris.Contains(t) && Field.Steps(t, pinger.Anchor) == 2).OrderBy(t => t.South).ThenBy(t => t.X).First();
            SelectIds(new[] { pinger.Id }); OrderMove(new List<int> { pinger.Id }, to, -1, false);
            await Frames(2);
            sc.Check(PingsShown > 0, $"a move order shows its ping on the tile ({PingsShown} ring)");
            await Shot(sc, $"feel-a-{tag}-ping.png");
            await Frames(40);
            sc.Check(PingsShown == 0, "the ping is gone after a moment");
        }
        // the grid at three distances, paused, with two ships picked and the mouse on a tile (hover 30%, picked outlines): the hex pass pictures
        _paused = true;
        ShowWholeField(); _dist = _distGoal; _pivot = _pivotGoal; await Frames(20);
        await Shot(sc, $"look-{tag}-field.png");
        SelectIds(_own.Where(Mine).Take(2).Select(u => u.Id));
        FocusOn(_own.Select(u => u.Id)); _distGoal = _dist = 22000; _pivot = _pivotGoal; await Frames(20);
        if (_own.Count > 0) { var ht = _b.Field.Tiles.Where(t => !_view.KnownDebris.Contains(t) && Field.Steps(t, _own[0].Anchor) == 3).First(); MoveMouse(ScreenOf(ht), Vector2.Zero); await Frames(5); }
        await Shot(sc, $"look-{tag}-play.png");
        _paused = false;
        // close: your ship nearest an enemy you see (the fight, not the empty middle of the fleet)
        var closeOn = _own.Where(Mine).OrderBy(u => _view.Enemies.Count == 0 ? 0 : _view.Enemies.Min(e => Field.Steps(e.Anchor, u.Anchor))).ThenBy(u => u.Id).Take(1).Select(u => u.Id).ToList();
        FocusOn(closeOn.Count > 0 ? closeOn : _own.Select(u => u.Id));
        _distGoal = 7000; _dist = 7000; _pivot = _pivotGoal;
        await Frames(20);
        await Shot(sc, $"look-{tag}-close.png");
        // the debris up close: wreckage, in the ships' light
        if (_view.KnownDebris.Count > 0)
        {
            var rock = _view.KnownDebris.OrderBy(t => Field.Dist2(t, _own.Count > 0 ? _own[0].Anchor : new Tile(0, 0))).First();
            _pivotGoal = _pivot = TacticalLook.World(rock); _distGoal = 5500; _dist = 5500;
            await Frames(20);
            await Shot(sc, $"look-{tag}-debris.png");
        }
        sc.Finish(GetTree());
    }
}

public partial class TacticalScreen
{
    /// <summary>Feel pass B pictures: a shot on a shield, a shot on bare hull, a burning ship, a death (the blast), its wreck a few seconds
    /// later and up close, and the wreck gone after WreckSeconds. The battle runs at one speed; each picture pauses on the moment.</summary>
    public async Task ScriptFeel(TacticalScript sc)
    {
        await Frames(10);
        // feel pass C: the backdrop (stars, the system's planet far below) behind the whole field, and the firing-side cards
        sc.Check(BackdropSystem != null && _planet != null, $"the backdrop draws a live planet ({BackdropSystem ?? "none"})");
        ShowWholeField(); _dist = _distGoal; _pivot = _pivotGoal; await Frames(20);
        await Shot(sc, "feel-c-1-backdrop-whole.png");
        if (_planet != null) { _planet.GetTexture().GetImage().SavePng(sc.Path("feel-c-0-planet-picture.png")); sc.Log("picture feel-c-0-planet-picture.png"); }
        if (OS.GetEnvironment("FEEL_ONLY_BACKDROP") == "1") { sc.Finish(GetTree()); return; }
        var cardShip = _own.Where(Mine).First(u => !u.IsSquadron);
        SelectIds(new[] { cardShip.Id });
        FocusOn(new[] { cardShip.Id }); _distGoal = _dist = 14000; _pivot = _pivotGoal; await Frames(20);
        HoldKey(Godot.Key.R, true); await Frames(3);
        sc.Check(_arcs is { } arcs0 && arcs0.id == cardShip.Id, "R held on a picked ship shows its four firing-side cards");
        await Shot(sc, "feel-c-2-firing-cards.png");
        HoldKey(Godot.Key.R, false);
        _sel.Clear(); await Frames(3);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        SelectIds(_own.Where(Mine).Select(u => u.Id));
        OrderBehaviour(Behaviour.Aggressive);
        _sel.Clear();
        double Now() => Time.GetTicksMsec() / 1000.0;
        {
            // eased starts: a ship that sets off is drawn slower than its engine place at first, then catches up; its drives light up
            _paused = false; _speed = 2;
            double t0 = Now(); Draw mover = null;
            while (Now() - t0 < 60 && mover == null)
            {
                await Frames(1);
                mover = _draw.Values.Where(d => d.Visible && !d.Gone && !d.Squad && Blue(d.Side) && (d.Cur - d.Prev).LengthSquared() > 1).OrderBy(d => d.Id).FirstOrDefault();
            }
            sc.Check(mover != null, "a ship sets off");
            if (mover != null)
            {
                float lag0 = (mover.Prev.Lerp(mover.Cur, 1) - mover.Shown).Length();
                await Frames(90);
                sc.Check(mover.Drive > 0.2f, $"a moving ship's drives light up (drive {mover.Drive:0.00}, lag at the start {lag0:0} m)");
                _paused = true;
                FocusOn(new[] { mover.Id }); _distGoal = _dist = 9000; _pivot = _pivotGoal; await Frames(10);
                await Shot(sc, "feel-c-3-drives.png");
            }
        }
        async Task<bool> RunUntil(Func<bool> done, float speed, double seconds)
        {
            _paused = false; _speed = speed;
            double t0 = Now();
            while (!done() && !_ended && Now() - t0 < seconds) await Frames(1);
            _paused = true;
            return done();
        }
        async Task Look(Vector3 at, float dist, string file)
        {
            _pivotGoal = _pivot = new Vector3(at.X, 0, at.Z); _distGoal = _dist = dist;
            await Frames(6);
            await Shot(sc, file);
        }
        // the fleets close at speed; then one speed so each hit is drawn
        await RunUntil(() => _bolts.Count > 40, 8, 150);
        LastShieldHit = LastHullHit = LastBreakUp = (-1, default);
        bool shield = await RunUntil(() => LastShieldHit.unit >= 0, 1, 60);
        sc.Check(shield && PuffsShown > 0, $"a shot on a shield draws a flare ({PuffsShown} puffs)");
        if (shield) await Look(LastShieldHit.at, 4500, "feel-b-1-shield-hit.png");
        bool hull = await RunUntil(() => LastHullHit.unit >= 0 && _draw.TryGetValue(LastHullHit.unit, out var d) && d.Visible, 1, 90);
        sc.Check(hull, "a shot on bare hull draws sparks, fire and smoke");
        if (hull) await Look(LastHullHit.at, 4500, "feel-b-2-hull-hit.png");
        // a ship under half its hull burns, under a quarter it vents and lists
        bool Hurt(float below) => _draw.Values.Any(d => d.Visible && !d.Gone && !d.Squad && Unit(d.Id) is { } u && u.HullMax > 0 && u.Hull < u.HullMax * below);
        Draw Worst() => _draw.Values.Where(d => d.Visible && !d.Gone && !d.Squad && Unit(d.Id) is { HullMax: > 0 }).OrderBy(d => (float)Unit(d.Id).Hull / Unit(d.Id).HullMax).ThenBy(d => d.Id).First();
        for (int tries = 0; tries < 4; tries++)
        {
            // wait for a ship under half, let its fires grow for a moment, and picture it if it is still alive and still under half
            if (!await RunUntil(() => Hurt(0.5f), 2, 150)) break;
            await RunUntil(() => false, 1, 1.5);
            if (!Hurt(0.5f)) continue;
            var w = Worst(); await Look(w.Shown, 5000, "feel-b-3-burning.png"); break;
        }
        sc.Check(Hurt(0.5f) || LastBreakUp.unit >= 0, "a ship fell under half its hull (burning drawn)");
        if (await RunUntil(() => Hurt(0.25f), 2, 120))
        {
            await RunUntil(() => false, 1, 2);
            var w = Worst();
            sc.Check(Math.Abs(w.Node.Rotation.Z) > 0.001f, $"a ship under a quarter hull lists ({Mathf.RadToDeg(w.Node.Rotation.Z):0.0} degrees)");
            await Look(w.Shown, 4000, "feel-b-4-venting-listing.png");
        }
        // a death: the blast, then the wreck
        LastBreakUp = (-1, default);
        bool died = await RunUntil(() => LastBreakUp.unit >= 0, 2, 200);
        sc.Check(died, "a ship was destroyed and broke up");
        if (died)
        {
            var at = LastBreakUp.at;
            _paused = false; _speed = 1; await Frames(8); _paused = true;
            await Look(at, 5500, "feel-b-5-death-blast.png");
            sc.Check(WrecksShown >= 1, $"the destroyed ship leaves a wreck ({WrecksShown} pieces)");
            await RunUntil(() => false, 1, 5);
            await Look(at, 5500, "feel-b-6-wreck-5s.png");
            await Look(at, 2600, "feel-b-7-wreck-close.png");
            // the wreck goes after WreckSeconds (battle seconds): run at 4x and check
            int before = WrecksShown;
            float old = WreckSeconds; WreckSeconds = 12; // shortened only for the check (the setting, not a rule)
            await RunUntil(() => WrecksShown < before, 4, 30);
            WreckSeconds = old;
            sc.Check(WrecksShown < before, $"wrecks shrink away after their time ({before} -> {WrecksShown})");
        }
        // the whole battle: wrecks and burning ships at play zoom
        await RunUntil(() => false, 4, 10);
        FocusOn(_own.Select(u => u.Id)); _distGoal = _dist = 14000; _pivot = _pivotGoal;
        await Frames(10);
        await Shot(sc, "feel-b-8-play-zoom.png");
        sc.Finish(GetTree());
    }

    /// <summary>
    /// The drawing test's burning third must die with the drawing test (Development lead, #598: a static flag leaked into real battles). Runs the
    /// real drawing test into its feel case, checks that screen burns, leaves the test there ("Back", as a player may), then checks this
    /// battle and a fresh one draw no ship burning that is not hurt.
    /// </summary>
    public async Task ScriptAfterBench(TacticalScript sc)
    {
        await Frames(10);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        var bench = new BattleBench();
        bench.Fast();
        AddChild(bench);
        int waited = 0;
        while (bench.FeelScreen == null && waited++ < 20000) await Frames(1);
        sc.Check(bench.FeelScreen != null, $"the drawing test reaches its feel case ({waited} frames)");
        if (bench.FeelScreen is TacticalScreen feel)
        {
            int most = 0;
            for (int i = 0; i < 90; i++) { await Frames(1); most = Math.Max(most, feel.ForcedBurning); }
            sc.Check(feel.BenchBurnThird && most > 0, $"the drawing test's own screen draws a third of its ships burning ({most} ships)");
            await Shot(sc, "after-bench-1-feel-case.png");
        }
        bench.Back(); // leave mid-test, the case the static flag got wrong
        bench.QueueFree();
        await Frames(5);
        _cam.Current = true;
        int here = 0;
        for (int i = 0; i < 120; i++) { await Frames(1); here = Math.Max(here, ForcedBurning); }
        sc.Check(!BenchBurnThird && here == 0, $"this battle, open during the drawing test, draws no ship burning that is not hurt (flag {BenchBurnThird}, {here} ships)");
        await Shot(sc, "after-bench-2-this-battle.png");
        var fresh = new TacticalScreen { Setup = TacticalScript.SetupFor("fighters") };
        AddChild(fresh);
        int there = 0;
        for (int i = 0; i < 150; i++) { await Frames(1); there = Math.Max(there, fresh.ForcedBurning); }
        sc.Check(!fresh.BenchBurnThird && there == 0, $"a real battle started after the drawing test draws no ship burning that is not hurt (flag {fresh.BenchBurnThird}, {there} ships)");
        await Shot(sc, "after-bench-3-new-battle.png");
        sc.Finish(GetTree());
    }
}

public partial class TacticalScreen
{
    /// <summary>The rules lead's #596 events on screen: "backing out" over your ship (the event is fed to the screen: making a real boxed-in
    /// ship needs the engine's test hooks), and a real battle of two unarmed ships ending with "Nobody can hurt anybody" in the report.</summary>
    /// <summary>A ship of yours hit for 6 s without firing back gets its ring pulsing red and one feed line; a real click on the line, with the
    /// battle running, selects the ship and centres on it (Admiral on #610). The hulks at the end are "dead in space" (no engines) or "out of the fight" in the feed and the report.</summary>
    public async Task ScriptUnderFire(TacticalScript sc)
    {
        await Frames(10);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        var them = _you == Side.Hand ? Side.Collective : Side.Hand;
        int mandate = _b.ObserverView().Own.First(u => u.Side == _eyes && u.ClassName == "Mandate").Id;
        var grudge = _b.ObserverView().Own.First(u => u.Side == them && u.ClassName == "Grudge");
        // Passive: since the rules lead's self-defence (#609 cb5d248) a Defensive ship closes in on what hits it from beyond its reach, so
        // the warning is for a ship that will not reply on its own (Passive, or a shooter it cannot see)
        SelectIds(new[] { mandate }); OrderBehaviour(Behaviour.Passive);
        var wasp = _b.ObserverView().Own.First(u => u.Side == them && u.ClassName == "Wasp");
        _b.Submit(them, new SetBehaviourOrder(new[] { grudge.Id }, Behaviour.Defensive)); // fires at what is in reach, never closes
        _b.Submit(them, new SetBehaviourOrder(new[] { wasp.Id }, Behaviour.Passive));
        int myReach = Own(mandate)?.Reach?.Max() ?? -1;
        var ma = Own(mandate).Anchor;
        // as close to the spotting Wasp as can be: a quiet Passive ship is seen from fewer tiles (stealth, sheet §9)
        var goal = _b.Field.Tiles.Where(t => _b.Field.Open(t) && Field.Steps(t, grudge.Anchor) == 7 && t != wasp.Anchor)
            .OrderBy(t => Field.Steps(t, wasp.Anchor)).ThenBy(t => Field.Steps(t, ma)).ThenBy(Field.Order).First();
        sc.Log($"the Mandate (reach {myReach}) goes to {goal}, 7 steps from the Grudge at {grudge.Anchor} (Grudge reach {string.Join("/", grudge.Reach ?? new int[0])}, sees {grudge.Sight}; the Wasp at {wasp.Anchor} sees {wasp.Sight})");
        sc.Check(myReach >= 0 && myReach < 7, $"the Mandate cannot reach 7 steps (its reach {myReach})");
        OrderMove(new List<int> { mandate }, goal, -1, false);
        _sel.Clear(); HudSelectionChanged();
        _paused = false; _speed = 4;
        double t0 = Time.GetTicksMsec() / 1000.0;
        FeedLine line = null;
        while (!_ended && Time.GetTicksMsec() / 1000.0 - t0 < 150 && (line = _feed.FirstOrDefault(f => f.Text.Contains("cannot reply"))) == null) await Frames(1);
        sc.Check(line != null, $"a feed line says a ship cannot reply (at {TacticalLook.Clock(_view.Tick)}): \"{line?.Text}\"");
        if (line == null) { sc.Finish(GetTree()); return; }
        _speed = 1;
        var id = _fire.Where(x => CannotReply(x.Key, x.Value)).Select(x => x.Key).FirstOrDefault(-1);
        await Frames(3);
        sc.Check(CannotReplyShown.Count > 0, $"the ship's ring pulses red: it cannot reply ({string.Join(", ", CannotReplyShown)})");
        await Shot(sc, "underfire-1-warning.png");
        // the click: the battle runs, the camera looks elsewhere first, the mouse goes to the line
        ShowWholeField(); await Frames(30);
        _sel.Clear(); HudSelectionChanged();
        var at = line.L.GetGlobalRect().GetCenter();
        await Click(MouseButton.Left, at);
        await Frames(30);
        sc.Check(id >= 0 && _sel.Count == 1 && _sel.Contains(id), $"clicking the line selects the ship ({(id >= 0 ? NameOf(id) : "none")}; selected: {string.Join(", ", _sel.Select(NameOf))})");
        bool centred = id >= 0 && _draw.TryGetValue(id, out var dd) && (new Vector3(dd.Shown.X, 0, dd.Shown.Z) - _pivotGoal).Length() < TacticalLook.T * 3;
        sc.Check(centred, "and centres the camera on it");
        sc.Check(!_paused, "the battle kept running through the click");
        await Shot(sc, "underfire-2-after-click.png");
        // to the end
        _speed = 8;
        t0 = Time.GetTicksMsec() / 1000.0;
        while (!_ended && Time.GetTicksMsec() / 1000.0 - t0 < 120) await Frames(1);
        sc.Check(_ended, $"the battle ends (at {TacticalLook.Clock(_view.Tick)})");
        if (_b.Result is { EndedHulks: true } hr)
            foreach (var u in hr.Units.Where(x => x.End == UnitEnd.Destroyed && x.Hull > 0 && _killLog.Any(k => k.Unit == x.Id && k.By < 0)))
            {
                string want = u.Hits[3] >= 4 ? "is dead in space." : "is out of the fight.";
                sc.Check(_said.Contains($"{NameOf(u.Id)} {want}"), $"a hulk the hulk rule removes says \"{NameOf(u.Id)} {want}\" (engines {(u.Hits[3] >= 4 ? "out" : "working")})");
            }
        else sc.Log("no hulk ending in this run: the hulk line is not checked here");
        await AwaitReport(sc);
        await Shot(sc, "underfire-3-report.png");
        sc.Finish(GetTree());
    }

    /// <summary>
    /// Self-defence on the screen (Admiral, 2026-12-13): a Defensive Mandate parked 7 steps from a Grudge that out-ranges it closes on it by
    /// itself (rules lead #609, sheet §12). The panel and roster must say so in the own-decision tone and its path must be dashed; a player's
    /// order given by real clicks on the running battle then reads in white with a solid path. A player always tells what they ordered from
    /// what the ship decided.
    /// </summary>
    public async Task ScriptSelfDefence(TacticalScript sc)
    {
        await Frames(10);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        var them = _you == Side.Hand ? Side.Collective : Side.Hand;
        int mandate = _b.ObserverView().Own.First(u => u.Side == _eyes && u.ClassName == "Mandate").Id;
        var grudge = _b.ObserverView().Own.First(u => u.Side == them && u.ClassName == "Grudge");
        var wasp = _b.ObserverView().Own.First(u => u.Side == them && u.ClassName == "Wasp");
        SelectIds(new[] { mandate }); OrderBehaviour(Behaviour.Defensive);
        _b.Submit(them, new SetBehaviourOrder(new[] { grudge.Id }, Behaviour.Defensive));
        _b.Submit(them, new SetBehaviourOrder(new[] { wasp.Id }, Behaviour.Passive));
        var ma = Own(mandate).Anchor;
        var goal = _b.Field.Tiles.Where(t => _b.Field.Open(t) && Field.Steps(t, grudge.Anchor) == 7 && t != wasp.Anchor)
            .OrderBy(t => Field.Steps(t, wasp.Anchor)).ThenBy(t => Field.Steps(t, ma)).ThenBy(Field.Order).First();
        OrderMove(new List<int> { mandate }, goal, -1, false);
        _sel.Clear(); HudSelectionChanged();
        _paused = false; _speed = 4;
        double t0 = Time.GetTicksMsec() / 1000.0;
        while (!_ended && Time.GetTicksMsec() / 1000.0 - t0 < 150 && !(Own(mandate) is { SelfDefence: true, Order: OrderKind.Attack })) await Frames(1);
        var v = Own(mandate);
        sc.Check(v is { SelfDefence: true, OrderAuto: true, Order: OrderKind.Attack } && v.OrderTarget == grudge.Id,
            $"the Defensive Mandate closes on the Grudge by itself (engine at {TacticalLook.Clock(_view.Tick)}: {v?.Order} on {v?.OrderTarget}, self-defence {v?.SelfDefence}, auto {v?.OrderAuto})");
        if (v is not { SelfDefence: true }) { sc.Finish(GetTree()); return; }
        _speed = 1;
        // the real click on the ship, the battle running
        FocusOn(new[] { mandate }); _distGoal = _dist = 9000; _pivot = _pivotGoal; await Frames(20);
        await Click(MouseButton.Left, ScreenOf(Own(mandate).Anchor));
        await Frames(12);
        sc.Check(_sel.Count == 1 && _sel.Contains(mandate), $"a left click on the running battle picks the Mandate (picked: {string.Join(", ", _sel.Select(NameOf))})");
        sc.Check(!_paused, "the battle kept running");
        string want = $"Closing on the {NameOf(grudge.Id)} that is hitting it (self-defence).";
        var label = AllLabels(_unitBox).FirstOrDefault(l => l.Text.StartsWith("Closing on"));
        sc.Check(label != null && label.Text == want, $"the panel says \"{want}\" (panel: \"{label?.Text ?? string.Join(" / ", AllLabels(_unitBox).Select(l => l.Text))}\")");
        sc.Check(label != null && label.GetThemeColor("font_color") == AutoTone, $"in the own-decision tone, not the white of an order ({label?.GetThemeColor("font_color")})");
        var tag = AllLabels(_unitBox).FirstOrDefault(l => l.Text == AutoTag);
        sc.Check(tag != null && tag.IsVisibleInTree() && label != null && tag.GetParent() == label.GetParent(), $"with a boxed \"{AutoTag}\" tag before the words (colour alone fails anyone who does not see violet well)");
        var row = _rosterRows.Values.FirstOrDefault(r => r.ids.Contains(mandate));
        sc.Check(row.state != null && row.state.Text == $"{AutoTag} · self-defence" && row.state.GetThemeColor("font_color") == AutoTone,
            $"the roster says \"{AutoTag} · self-defence\" in the same tone (roster: \"{row.state?.Text}\")");
        await Frames(3);
        sc.Check(Own(mandate)?.Path is { Count: > 0 } ? DashesPainted > 0 : true, $"its path is drawn dashed ({DashesPainted} dashes, path {Own(mandate)?.Path?.Count ?? 0} tiles)");
        if (Own(mandate)?.Path is not { Count: > 0 }) sc.Log("no path at this moment (already in reach): the dashes are not checked here");
        await Shot(sc, "selfdefence-1-closing.png");
        // a player's order by a real right click: white words, solid path
        var away = _b.Field.Tiles.Where(t => _b.Field.Open(t) && Field.Steps(t, Own(mandate).Anchor) is >= 3 and <= 4)
            .OrderByDescending(t => Field.Steps(t, grudge.Anchor)).ThenBy(Field.Order).First();
        await Click(MouseButton.Right, ScreenOf(away));
        await Frames(15);
        v = Own(mandate);
        sc.Check(v is { Order: OrderKind.Move, OrderAuto: false }, $"a right click on {away} gives the player's own move (engine: {v?.Order}, auto {v?.OrderAuto}, self-defence {v?.SelfDefence})");
        var words = AllLabels(_unitBox).FirstOrDefault(l => l.Text.StartsWith("Moving"));
        sc.Check(words != null && words.GetThemeColor("font_color") == Look.Text, $"the panel says \"{words?.Text}\" in white ({words?.GetThemeColor("font_color")})");
        sc.Check(!AllLabels(_unitBox).Any(l => l.Text == AutoTag) && row.state.Text == "moving", $"no \"{AutoTag}\" tag on the player's order, in the panel or the roster (roster: \"{row.state.Text}\")");
        await Frames(3);
        sc.Check(DashesPainted == 0, $"and its path is solid ({DashesPainted} dashes)");
        sc.Check(!_paused, "the battle kept running through both clicks");
        await Shot(sc, "selfdefence-2-your-order.png");
        sc.Finish(GetTree());
    }

    /// <summary>
    /// The break-off words at the end of a battle, on four fixtures. beaten-fired: the rules lead's seed 19, the Collective fires, is beaten and
    /// leaves having lost nothing (#611): "badly outmatched" (Admiral); Beaten is not told to the enemy during play (sheet §16.5.8), so the
    /// banner and the report carry it. refused-early: a lone Wasp leaves before any shot: Refused (rules lead #616), "They refused battle."
    /// fired-left: Shivs hit two Decrees and leave: FiredAndLeft, "after hitting your Decree". caught: a Shiv destroyed on its way out.
    /// </summary>
    public async Task ScriptOutmatched(TacticalScript sc)
    {
        await Frames(10);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        _paused = false; _speed = 8;
        double t0 = Time.GetTicksMsec() / 1000.0;
        while (!_ended && Time.GetTicksMsec() / 1000.0 - t0 < 200) await Frames(1);
        sc.Check(_ended, $"the battle ends (at {TacticalLook.Clock(_view.Tick)})");
        var r = _b.Result;
        if (r == null) { sc.Finish(GetTree()); return; }
        int coll = (int)Side.Collective;
        if (sc.Kind == "caught")
        {
            sc.Log($"the Collective: break-off {r.BreakOff[coll]}, outcome {r.Summary.CollectiveOutcome}");
            sc.Check(r.BreakOff[coll] != BreakOffReason.None && r.Summary.CollectiveOutcome == Praedra.Core.Battle.BattleOutcome.Annihilated, "the Shiv broke off and was destroyed on its way out (the engine)");
            await Frames(3);
            sc.Check(EndBannerText.StartsWith("The enemy fleet is destroyed.") && EndBannerText.Contains("It was breaking off when its last ship went down."), $"the banner says so, not \"left the field\": \"{EndBannerText}\"");
            await Shot(sc, "caught-1-banner.png");
            await AwaitReport(sc);
            sc.Finish(GetTree()); return;
        }
        if (sc.Kind == "fired-left")
        {
            sc.Log($"the Collective: break-off {r.BreakOff[coll]}, outcome {r.Outcome[(int)Side.Hand]}; feed: {string.Join(" | ", _said.Where(l => l.Contains("breaks off") || l.Contains("refuses")))}");
            sc.Check(r.BreakOff[coll] == BreakOffReason.FiredAndLeft, $"the engine: the Collective hit something and left (FiredAndLeft; got {r.BreakOff[coll]})");
            await Frames(3);
            sc.Check(EndBannerText.Contains("They broke off after hitting your ") && !EndBannerText.Contains("refused"), $"the banner names the ship they hit, never \"refused\": \"{EndBannerText}\"");
            string fedName = _said.FirstOrDefault(l => l.StartsWith("The Collective breaks off after hitting "))?["The Collective breaks off ".Length..].TrimEnd('.');
            sc.Check(fedName != null && EndBannerText.Contains($"They broke off {fedName}."), $"the feed during play named the same ship as the banner (feed: \"{fedName}\")");
            await Shot(sc, "fired-left-1-banner.png");
            await AwaitReport(sc);
            var lines = AllLabels(this).Select(l => l.Text).ToList();
            sc.Check(lines.Any(t => t.StartsWith("Enemy withdrew")) && lines.Any(t => t.StartsWith("They broke off after hitting your ")) && !lines.Any(t => t.Contains("refused")),
                $"the report: \"{lines.FirstOrDefault(t => t.StartsWith("Enemy withdrew"))}\" / \"{lines.FirstOrDefault(t => t.StartsWith("They broke off"))}\", no \"refused\"");
            await Shot(sc, "fired-left-2-report.png");
            sc.Finish(GetTree()); return;
        }
        if (sc.Kind == "refused-early")
        {
            bool shot = _salvoLog.Any(x => !IsYours(x.Shooter));
            sc.Log($"the Collective: break-off {r.BreakOff[coll]}, outcome {r.Outcome[(int)Side.Hand]}, fired {shot}");
            sc.Check(r.BreakOff[coll] == BreakOffReason.Refused && !shot, $"the engine: the Wasp left before any shot, Refused (got {r.BreakOff[coll]}, fired {shot})");
            sc.Check(_said.Contains("The Collective refuses battle."), "the feed says \"The Collective refuses battle.\" during play");
            await Frames(3);
            sc.Check(EndBannerText.Contains("They refused battle.") && !EndBannerText.Contains("outmatched"), $"the ending banner: \"{EndBannerText}\"");
            await Shot(sc, "refused-early-1-banner.png");
            await AwaitReport(sc);
            var lines = AllLabels(this).Select(l => l.Text).ToList();
            sc.Check(lines.Any(t => t.StartsWith("Enemy withdrew")) && lines.Contains("They refused battle: they left before any contact."),
                $"the report: \"{lines.FirstOrDefault(t => t.StartsWith("Enemy withdrew"))}\" / \"{lines.FirstOrDefault(t => t.StartsWith("They refused"))}\"");
            await Shot(sc, "refused-early-2-report.png");
            sc.Finish(GetTree()); return;
        }
        if (sc.Kind == "beaten-fired")
            sc.Check(r.Ticks == 1671 && r.Hash.ToString("X16") == "F5ABC439DB0B799F", $"the screen plays the rules lead's seed 19 bit for bit ({r.Ticks} ticks, hash {r.Hash:X16}; headless 1671, F5ABC439DB0B799F)");
        bool fired = _salvoLog.Any(x => !IsYours(x.Shooter));
        sc.Log($"the Collective: break-off {r.BreakOff[coll]}, lost cost {r.CostLost[coll]}, fired {fired}; feed: {string.Join(" | ", _said.TakeLast(4))}");
        sc.Check(r.BreakOff[coll] == BreakOffReason.Beaten && r.CostLost[coll] == 0 && fired, $"the Collective fired, then left Beaten without a loss: #611's leave (fired {fired})");
        await Frames(3);
        sc.Check(EndBannerText.Contains("They broke off: they were badly outmatched."), $"the ending banner: \"{EndBannerText}\"");
        await Shot(sc, $"{sc.Kind}-1-banner.png");
        await AwaitReport(sc);
        bool inReport = AllLabels(this).Any(l => l.Text.Contains("The Collective broke off without losing a ship: it was badly outmatched."));
        sc.Check(inReport, "the report says \"The Collective broke off without losing a ship: it was badly outmatched.\"");
        // during play Beaten reaches the enemy as a plain break-off (§16.5.8): the banner and the report carry the truth
        sc.Check(_said.Contains("The Collective breaks off.") && !_said.Any(l => l.Contains("badly outmatched") || l.Contains("is beaten")),
                "the feed said only \"The Collective breaks off.\" during play (Beaten is hidden from the enemy, §16.5.8)");
        await Shot(sc, $"{sc.Kind}-2-report.png");
        sc.Finish(GetTree());
    }

    /// <summary>
    /// Ship rings and damage on the ground (Admiral, 2026-12-17): a real battle against the computer admiral, hands off, to the middle of the
    /// fight; pictures at play zoom and close, running and paused.
    /// </summary>
    /// <summary>What the rings audit counted, frame by frame, over a whole scripted battle (Admiral on #630: a check for each of the four).</summary>
    sealed class RingsAudit
    {
        public int Frames, DeadWithEngines, CannotReplyOnGround, PulseMissing, PulseFrames, Covered, WarnMost, WarnSameShip, WarnTooSoon, LossDropped, Merged,
            MergeTooLong, NewLineInWindow, SquadNamed, FoldMost, FireToldNoGun, ClosingBesideHulk, NoGunClosing, Merges, FoldBiggest, HulkFrames,
            SquadDown, SquadFresh;
        /// <summary>Per side (yours, theirs): the highest squadron total shown so far, and the line that shows it.</summary>
        public readonly int[] SquadMax = new int[2];
        public readonly object[] SquadLine = new object[2];
        public readonly Dictionary<object, int> Counts = new();
        public readonly SortedSet<string> Words = new();
        public readonly Dictionary<object, double> Lines = new();
        public readonly Dictionary<int, double> WarnBorn = new();
    }

    RingsAudit StartRingsAudit(TacticalScript sc)
    {
        var a = new RingsAudit();
        sc.EachFrame = () =>
        {
            double now = Now;
            a.Frames++;
            // 1. the words name what is out; "dead in space" only with no engines
            foreach (var (id, shown) in GroundLabelsShown)
                foreach (var w in shown)
                {
                    a.Words.Add(w);
                    if (w == "CANNOT REPLY") a.CannotReplyOnGround++;
                    if (w == "DEAD IN SPACE" && Unit(id) is UnitView du && du.Hits is { } h && h[3] < 4) a.DeadWithEngines++;
                }
            // 2. a label never covers another ship's ring (unless shown on pick or hover, place 0)
            foreach (var (id, rect) in GroundLabelRects)
                if (GroundLabelPlace.GetValueOrDefault(id) != 0 && RingRects.Any(o => o.Key != id && o.Value.Intersects(rect))) a.Covered++;
            // 3. "cannot reply" is the ring pulsing red
            foreach (var u in _own.Where(x => !x.IsSquadron && _fire.TryGetValue(x.Id, out var f) && CannotReply(x.Id, f) && _ringOf.ContainsKey(x.Id) && _ringOf[x.Id].Node.Visible))
            {
                a.PulseFrames++;
                if (_ringOf[u.Id].Key.Red <= 0) a.PulseMissing++;
            }
            // 4. the feed: two warnings at most, one line per ship per 20 s, repeats merged, kills and losses keep their place
            var warns = _feed.Where(f => f.Rank == FeedRank.Warning).ToList();
            a.WarnMost = Math.Max(a.WarnMost, warns.Count);
            if (warns.Where(f => f.Ship >= 0).GroupBy(f => f.Ship).Any(g => g.Count() > 1)) a.WarnSameShip++;
            // a line that comes back inside its 20 s of battle (pushed out by the cap, or faded) is the same line with its count: same FirstTick
            foreach (var f in warns.Where(f => f.Ship >= 0 && !a.Lines.ContainsKey(f)))
            {
                if (a.WarnBorn.TryGetValue(f.Ship, out var born) && f.FirstTick != (int)born && f.FirstTick - born < WarnMergeTicks) { a.WarnTooSoon++; sc.Log($"two warning lines for {NameOf(f.Ship)} within 20 s of battle"); }
                if (a.WarnBorn.TryGetValue(f.Ship, out var b2) && f.FirstTick != (int)b2 && f.Count > 1) { a.NewLineInWindow++; sc.Log($"a new line for {NameOf(f.Ship)} after 20 s of battle carries an old count"); }
                a.WarnBorn[f.Ship] = f.FirstTick;
            }
            // c. a merge never reaches past 20 s of battle from the line's first moment
            foreach (var f in warns)
            {
                int was = a.Counts.GetValueOrDefault(f, f.Count);
                if (f.Count > was) a.Merges++;
                if (f.Count > was && f.AtTick - f.FirstTick >= WarnMergeTicks) { a.MergeTooLong++; sc.Log($"a merge {f.AtTick - f.FirstTick} ticks after the line began: {f.L.Text}"); }
                a.Counts[f] = f.Count;
            }
            if (warns.Any(f => f.Count > 1)) a.Merged++;
            // b. squadrons: no line names a lost squadron; one folded line per side at most
            // (a squadron the screen never drew would read "a ship destroyed." or "<class> destroyed.": named too)
            var squadLines = new HashSet<string>(_draw.Values.Where(d => d.C?.IsSquadron == true).Select(d => $"{NameOf(d.Id)} destroyed."));
            a.SquadNamed += _feed.Count(f => f.Rank == FeedRank.Loss && (squadLines.Contains(f.Text) || f.Text == "a ship destroyed."
                || (f.Text.EndsWith(" destroyed.") && SquadronClass(System.Text.RegularExpressions.Regex.Replace(f.Text[..^" destroyed.".Length], @" \d+$", "")))));
            foreach (var f in _feed.Where(f => f.Text.Contains(" lost ") && f.Text.Contains("squadron")))
                if (int.TryParse(f.Text.Split(' ')[2], out var fn))
                {
                    a.FoldBiggest = Math.Max(a.FoldBiggest, fn);
                    // the side's running total: it only goes up; a fresh line (a later 10 s window) carries on from the last one
                    int k = f.Text.StartsWith("You ") ? 0 : 1;
                    if (fn < a.SquadMax[k]) { a.SquadDown++; sc.Log($"a squadron count went down: {f.Text} after {a.SquadMax[k]}"); }
                    if (a.SquadLine[k] != null && !ReferenceEquals(a.SquadLine[k], f) && a.SquadMax[k] > 0)
                    {
                        a.SquadFresh++;
                        sc.Log($"[{TacticalLook.Clock(_view.Tick)}] a fresh squadron line after the 10 s window: \"{f.Text}\" (the last line said {a.SquadMax[k]})");
                    }
                    a.SquadLine[k] = f; a.SquadMax[k] = Math.Max(a.SquadMax[k], fn);
                }
            a.FoldMost = Math.Max(a.FoldMost, Math.Max(_feed.Count(f => f.Text.StartsWith("You lost ") && f.Text.Contains("squadron")), _feed.Count(f => f.Text.StartsWith("They lost ") && f.Text.Contains("squadron"))));
            // a. no closing line tells a side that cannot fire to fire; none beside the hulk warning
            bool canFire = SideCanFire(_eyes);
            bool closing = BannerLines.Any(l => l.Contains("your edge of the field closes in") || l.StartsWith("Your edge is closing"));
            if (closing && !canFire) { a.NoGunClosing++; if (BannerLines.Any(l => l.Contains("Fire or advance")) || _objClock.Text.Contains("fire")) a.FireToldNoGun++; }
            if (BannerLines.Any(l => l.Contains("can neither fight nor leave"))) { a.HulkFrames++; if (closing || _objClock.Visible) a.ClosingBesideHulk++; }
            foreach (var f in _feed) a.Lines.TryAdd(f, now);
            foreach (var (line, born) in a.Lines.ToList())
            {
                var fl = (FeedLine)line;
                if (_feed.Contains(fl)) continue;
                var (hold, fade) = FeedLife(fl.Rank);
                // a kill or loss goes early only when every line left is a kill or loss too (seven of them)
                // (a side's squadron line handing over to the next window's line is the same line moving on, not a loss pushed out)
                string side = fl.Text.Split(' ')[0];
                bool handedOver = fl.Text.Contains(" lost ") && fl.Text.Contains("squadron") && _feed.Any(x => x.Text.StartsWith(side + " lost ") && x.Text.Contains("squadron"));
                if (fl.Rank == FeedRank.Loss && !handedOver && now - fl.At < hold + fade - 0.5 && _feed.Any(x => x.Rank != FeedRank.Loss)) { a.LossDropped++; sc.Log($"a loss line left early for a lesser line: {fl.Text}"); }
                a.Lines.Remove(line);
            }
        };
        return a;
    }

    void CheckRingsAudit(TacticalScript sc, RingsAudit a, bool needPulse)
    {
        sc.EachFrame = null;
        sc.Log($"audit: {a.Merges} warning merges, biggest squadron fold {a.FoldBiggest}, {a.NoGunClosing} frames of closing line with no gun, {a.HulkFrames} frames of hulk warning");
        sc.Log($"audit over {a.Frames} frames: words {(a.Words.Count == 0 ? "none" : string.Join(", ", a.Words))}; red pulse {a.PulseFrames} ship-frames; most warnings on screen {a.WarnMost}; merged lines seen in {a.Merged} frames");
        sc.Check(a.DeadWithEngines == 0, $"\"DEAD IN SPACE\" only on a ship with no engines ({a.DeadWithEngines} frames on one with engines)");
        sc.Check(a.Covered == 0, $"no label covers another ship's ring ({a.Covered} label-frames did)");
        sc.Check(a.CannotReplyOnGround == 0, $"\"CANNOT REPLY\" is never a ground label ({a.CannotReplyOnGround})");
        sc.Check(a.PulseMissing == 0 && (!needPulse || a.PulseFrames > 0), $"a ship that cannot reply has its ring pulsing red ({a.PulseFrames} ship-frames, {a.PulseMissing} without the pulse)");
        sc.Check(a.WarnMost <= WarnLinesMax && a.WarnSameShip == 0 && a.WarnTooSoon == 0, $"the feed holds two warnings at most, one line per ship per 20 s (most {a.WarnMost}, same ship twice {a.WarnSameShip}, too soon {a.WarnTooSoon})");
        sc.Check(a.LossDropped == 0, $"kills and losses keep their place in the feed ({a.LossDropped} pushed out early)");
        sc.Check(a.MergeTooLong == 0 && a.NewLineInWindow == 0, $"warning merges count battle time: none past 20 s of battle ({a.MergeTooLong}), a new line after it starts at x1 ({a.NewLineInWindow})");
        sc.Check(a.SquadNamed == 0 && a.FoldMost <= 1, $"squadron losses fold into one line per side (named squadron lines {a.SquadNamed}, most folded lines a side {a.FoldMost}; told yours {SquadLossesTold[0]}, theirs {SquadLossesTold[1]}; folded by class without a drawing {SquadUndrawnFolded})");
        sc.Check(a.SquadDown == 0, $"a side's squadron count only goes up over the battle ({a.SquadDown} times it went down; fresh lines after a window {a.SquadFresh})");
        sc.Check(StaleEvents == 0, $"no event is told after its own tick, fog switches included ({StaleEvents} late)");
        // each script must have met its case, or the rule above was never tried (a skipped check fails)
        if (sc.Kind == "rings-first") sc.Check(a.Merges > 0, $"a repeated warning was merged in place ({a.Merges} merges)");
        if (sc.Kind == "rings-fair")
        {
            sc.Check(a.FoldBiggest >= 2, $"squadron losses were folded (biggest line: {a.FoldBiggest} squadrons)");
            sc.Check(a.SquadFresh > 0, $"squadrons were lost across two 10 s windows and the fresh line carried the count on ({a.SquadFresh} fresh lines)");
        }
        if (sc.Kind == "rings-hulk") sc.Check(a.NoGunClosing > 0 && a.HulkFrames > 0, $"the closing line was seen with no gun able to fire ({a.NoGunClosing} frames) and the hulk warning shown ({a.HulkFrames} frames)");
        sc.Check(a.FireToldNoGun == 0 && a.ClosingBesideHulk == 0, $"no closing line tells a side that cannot fire to fire ({a.FireToldNoGun} of {a.NoGunClosing} frames), none beside the hulk warning ({a.ClosingBesideHulk})");
    }

    public async Task ScriptRings(TacticalScript sc)
    {
        await Frames(10);
        var audit = StartRingsAudit(sc);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        _paused = false; _speed = 4;
        double t0 = Time.GetTicksMsec() / 1000.0;
        while (!_ended && _lastFire == null && Time.GetTicksMsec() / 1000.0 - t0 < 120) await Frames(1);
        sc.Check(_lastFire != null, $"the fight starts (first shot at {TacticalLook.Clock(_view.Tick)})");
        int until = _view.Tick + 450; // 45 s of fighting
        while (!_ended && _view.Tick < until && Time.GetTicksMsec() / 1000.0 - t0 < 200) await Frames(1);
        _speed = 1;
        sc.Log($"mid-fight at {TacticalLook.Clock(_view.Tick)}: {_own.Count(u => Mine(u) && !u.IsSquadron)} of your ships, {AllUnits.Count(u => !Mine(u) && !u.IsSquadron)} enemy ships seen");
        // the pictures first, at the moment the pictures before the rings were taken (first shot + 45 s, no click yet)
        foreach (var (name, dist) in new[] { ("play", 14000f), ("close", 8000f) })
        {
            if (_lastFire is Vector3 at) _pivotGoal = _pivot = new Vector3(at.X, 0, at.Z);
            _distGoal = _dist = dist;
            await Frames(20);
            await Shot(sc, $"{sc.Kind}-{name}.png");
            foreach (var u in _own.Where(u => Mine(u) && !u.IsSquadron).OrderBy(u => u.Id))
                sc.Log($"  {NameOf(u.Id)}: hull {u.Hull}/{u.HullMax}, hits [{string.Join(",", u.Hits ?? Array.Empty<int>())}], fire [{string.Join(",", u.FirepowerMilli ?? Array.Empty<long>())}], ground [{string.Join(", ", GroundStates(u))}]");
        }
        if (_lastFire is Vector3 fight) _pivotGoal = _pivot = new Vector3(fight.X, 0, fight.Z);
        _distGoal = _dist = 14000;
        await WaitSeconds(1.5);
        // one ring per ship seen, none for squadrons (Admiral 2026-12-17: the ring is the "this is a unit" cue)
        int seen = AllUnits.Count(u => !u.IsSquadron && _draw.TryGetValue(u.Id, out var dd) && dd.Visible && !dd.Gone);
        sc.Check(seen > 0 && RingsDrawn == seen, $"one ring under every ship on screen ({RingsDrawn} rings, {seen} ships seen)");
        sc.Check(Math.Abs(GridAlphaNow - 0.02f) < 0.004f, $"the grid steps back to 2% while the battle runs (now {GridAlphaNow * 100:0.0}%)");
        // a real Space pauses: the grid comes back to 5%
        await PressKey(Godot.Key.Space); await WaitSeconds(0.8);
        sc.Check(_paused && Math.Abs(GridAlphaNow - 0.05f) < 0.004f, $"Space pauses and the grid is back at 5% (paused {_paused}, {GridAlphaNow * 100:0.0}%)");
        await PressKey(Godot.Key.Space); await WaitSeconds(0.8);
        sc.Check(!_paused && Math.Abs(GridAlphaNow - 0.02f) < 0.004f, $"Space plays and the grid is back at 2% ({GridAlphaNow * 100:0.0}%)");
        // a real right-button order drag on a running battle: 5% while the button is held, 2% again after
        var mine = _own.Where(u => Mine(u) && !u.IsSquadron && _draw.TryGetValue(u.Id, out var dm) && dm.Visible && !dm.Gone).OrderBy(u => u.Id).FirstOrDefault();
        sc.Check(mine != null, "a ship of yours to order");
        if (mine != null)
        {
            await Reveal(_draw[mine.Id].Shown);
            await Click(MouseButton.Left, _cam.UnprojectPosition(_draw[mine.Id].Shown));
            sc.Check(_sel.Contains(mine.Id), $"a left click picks the {NameOf(mine.Id)}");
            var from = _cam.UnprojectPosition(TacticalLook.World(new Tile(mine.Anchor.X - 2, mine.Anchor.Y + 1)));
            var to = from + new Vector2(90, 0);
            MoveMouse(from, Vector2.Zero); await Frames(1);
            Mouse(MouseButton.Right, true, from); await Frames(1);
            for (int i = 1; i <= 6; i++) { MoveMouse(from.Lerp(to, i / 6f), (to - from) / 6); await Frames(1); }
            await WaitSeconds(0.8);
            sc.Check(_drag != null && Math.Abs(GridAlphaNow - 0.05f) < 0.004f, $"while an order is being given the grid is at 5% (dragging {_drag != null}, {GridAlphaNow * 100:0.0}%)");
            Mouse(MouseButton.Right, false, to); await WaitSeconds(0.8);
            sc.Check(_drag == null && Math.Abs(GridAlphaNow - 0.02f) < 0.004f, $"order given, the grid steps back to 2% ({GridAlphaNow * 100:0.0}%)");
            if (_lastFire is Vector3 back) _pivotGoal = _pivot = new Vector3(back.X, 0, back.Z);
            _distGoal = _dist = 14000;
        }
        // damage on the ground: watch 14 s of play; every label is your own ship's, at most two, most serious first, as the engine reports them;
        // bright for 6 s after the state begins, then calm while it lasts
        int bad = 0, enemy = 0, labelled = 0; bool bright = false, calm = false; var said = new SortedSet<string>();
        double end = Now + 14;
        while (Now < end && !_ended)
        {
            await Frames(1);
            double now = Time.GetTicksMsec() / 1000.0;
            foreach (var (id, shown) in GroundLabelsShown)
            {
                var u = Unit(id);
                if (u == null || !Mine(u)) { enemy++; continue; }
                labelled = Math.Max(labelled, GroundLabelsShown.Count);
                var want = GroundStates(u).Take(2).ToArray();
                if (shown.Length > 2 || (GroundLabelsTick == _view.Tick && !shown.SequenceEqual(want))) { bad++; sc.Log($"label mismatch {NameOf(id)}: shown [{string.Join(", ", shown)}] engine [{string.Join(", ", want)}]"); }
                for (int i = 0; i < shown.Length; i++)
                {
                    said.Add(shown[i]);
                    float a = _groundLabels[id][i].Modulate.A, age = (float)LabelAge(id, shown[i]);
                    if (age < LabelBright - 0.1f) { bright |= a == 1f; if (a != 1f) bad++; }
                    else if (age > LabelBright + 0.1f) { calm |= Math.Abs(a - LabelRest) < 0.01f; if (Math.Abs(a - LabelRest) > 0.01f) bad++; }
                }
            }
        }
        sc.Log($"ground labels seen: {(said.Count == 0 ? "none" : string.Join(", ", said))} (most ships labelled at once {labelled})");
        sc.Check(bad == 0 && enemy == 0, $"every label is your own ship's, at most two, as the engine reports them, bright then calm ({bad} wrong, {enemy} on enemies)");
        if (sc.Kind == "rings-first")
        {
            sc.Check(said.Count > 0, "the First battle shows damage on the ground");
            sc.Check(bright && calm, $"a label is bright for its first 6 s and calm after (bright {bright}, calm {calm})");
            sc.Check(said.Contains("GUNS OUT") && said.Contains("JUMP DRIVE OUT") && !said.Contains("DEAD IN SPACE"),
                "the Mandate with no guns and no jump drive but working engines says GUNS OUT and JUMP DRIVE OUT, not DEAD IN SPACE");
        }
        // the labels' places as the camera turns round the fight: real Q presses, a sixth of a turn each
        var places = new SortedSet<string>(); int crowdedId = -1;
        for (int turn = 0; turn < 6 && !_ended; turn++)
        {
            await PressKey(Godot.Key.Q); await WaitSeconds(1.0);
            foreach (var (id, p) in GroundLabelPlace) { places.Add(p switch { -1 => "under", 1 => "above", 0 => "picked", _ => "held back" }); if (p == 2 && crowdedId < 0) crowdedId = id; }
        }
        sc.Log($"label places seen as the camera turns: {(places.Count == 0 ? "none" : string.Join(", ", places))}");
        if (sc.Kind == "rings-first" && !_ended)
        {
            // crowd a labelled ship on purpose, as a player can: real clicks send your two other ships to just above and just below it on
            // screen; its words then have no room under nor above (held back), and come back while the pointer is on it
            var lab = _own.Where(u => Mine(u) && !u.IsSquadron && GroundLabelsShown.ContainsKey(u.Id)).OrderBy(u => u.Id).FirstOrDefault();
            var others = _own.Where(u => Mine(u) && !u.IsSquadron && u.Id != lab?.Id && _draw.ContainsKey(u.Id)).OrderBy(u => lab == null ? 0 : Field.Steps(u.Anchor, lab.Anchor)).ThenBy(u => u.Id).Take(2).ToList(); // the two nearest
            sc.Check(lab != null && others.Count == 2, $"a labelled ship and two others to crowd it ({(lab == null ? "none labelled" : NameOf(lab.Id))}, {others.Count} others)");
            if (lab != null && others.Count == 2)
            {
                _speed = 2;
                var right = _cam.GlobalBasis.X with { Y = 0 }; right = right.Normalized();
                var away = -right.Cross(Vector3.Up);
                var at = _draw[lab.Id].Shown with { Y = 0 };
                for (int i = 0; i < 2; i++)
                {
                    var goal = TacticalLook.TileAt(TacticalLook.World(lab.Anchor) + away * (i == 0 ? 1f : -1f) * TacticalLook.T); // the next tile up and down the screen (1.8 tiles rounded to two tiles away in 4 runs of 5, where the words still fit)
                    await Reveal(at);
                    await Click(MouseButton.Left, _cam.UnprojectPosition(_draw[others[i].Id].Shown));
                    await Click(MouseButton.Right, _cam.UnprojectPosition(TacticalLook.World(goal)));
                    sc.Log($"  {NameOf(others[i].Id)} sent to {goal} ({(i == 0 ? "above" : "below")} the {NameOf(lab.Id)} on screen)");
                }
                await Click(MouseButton.Left, new Vector2(720, 700)); // pick nothing: the pointer leaves the ships
                _distGoal = 14000; _pivotGoal = at;
                double tc = Now;
                while (!_ended && Now - tc < 60 && GroundLabelPlace.GetValueOrDefault(lab.Id) != 2)
                {
                    await Frames(1);
                    if (Engine.GetFramesDrawn() % 120 == 0 && Unit(lab.Id) is UnitView lv)
                        sc.Log($"    [{TacticalLook.Clock(_view.Tick)}] {NameOf(lab.Id)} at {lv.Anchor} place {GroundLabelPlace.GetValueOrDefault(lab.Id, -9)} hover {_hoverUnit} sel {string.Join(",", _sel)} words [{string.Join(",", GroundStates(lv))}]; "
                            + string.Join("; ", others.Select(o => $"{NameOf(o.Id)} at {Unit(o.Id)?.Anchor}")) + $"; screen {_cam.UnprojectPosition(_draw[lab.Id].Shown)}");
                }
                sc.Check(GroundLabelPlace.GetValueOrDefault(lab.Id) == 2 && !GroundLabelsShown.ContainsKey(lab.Id),
                    $"with a ring above and below it on screen, the {NameOf(lab.Id)}'s words are held back (after {Now - tc:0} s)");
                await Shot(sc, "rings-first-crowded.png");
                if (_draw.TryGetValue(lab.Id, out var cd))
                {
                    MoveMouse(_cam.UnprojectPosition(cd.Shown), Vector2.Zero); await WaitSeconds(0.5);
                    sc.Check(_hoverUnit == lab.Id && GroundLabelPlace.GetValueOrDefault(lab.Id) == 0 && GroundLabelsShown.ContainsKey(lab.Id),
                        $"they show while the pointer is on the {NameOf(lab.Id)}");
                    await Shot(sc, "rings-first-crowded-hover.png");
                    MoveMouse(new Vector2(720, 700), Vector2.Zero);
                }
            }
        }
        if (sc.Kind == "rings-fair" && !_ended)
        {
            // the Fog chip, clicked off and on again on the running battle: the screen reads the other side's events from then on, and
            // nothing from before is told again (each switch used to replay the whole battle's backlog from the first tick)
            int lateBefore = StaleEvents, linesBefore = _said.Count;
            sc.Check(await RealClick(_fogBtn) && _fogOff, "a real click on Fog turns the fog off");
            await WaitSeconds(3);
            sc.Log($"  fog off: {_said.Count - linesBefore} new feed words in 3 s, {StaleEvents - lateBefore} late events");
            sc.Check(await RealClick(_fogBtn) && !_fogOff, "a second click turns it back on");
            await WaitSeconds(2);
            sc.Check(StaleEvents == lateBefore, $"switching the fog off and on tells nothing from before again ({StaleEvents - lateBefore} late events)");
        }
        // the whole battle's audit: speed 4 to the end, the camera on the fight
        _speed = 4;
        double tEnd = Now;
        while (!_ended && Now - tEnd < 150) { if (_lastFire is Vector3 lf) _pivotGoal = new Vector3(lf.X, 0, lf.Z); await Frames(1); }
        if (sc.Kind == "rings-fair" && _b.Result is TacticalResult res)
        {
            // "They lost N" counts what you were told, each squadron once. An enemy squadron that dies where you never saw it is never told
            // (no line, not counted); one seen and destroyed in the same beat, never drawn, is told and folds by its class (Ponytail on #631;
            // 0 in 204 computer battles probed, so the scripts cannot meet it: the core test KnownClassNameKeepsTheFog covers the lookup)
            static bool Lost(UnitEnd e) => e is UnitEnd.Destroyed or UnitEnd.LostWithCarrier or UnitEnd.LostNoBerth or UnitEnd.ForcedOut;
            var theirs = res.Units.Where(u => u.Side != _eyes && SquadronClass(u.ClassName) && Lost(u.End)).ToList();
            var unseen = theirs.Where(u => !_draw.ContainsKey(u.Id)).ToList();
            sc.Log($"enemy squadrons lost {theirs.Count}: never drawn {unseen.Count} ({unseen.Count(u => u.End == UnitEnd.Destroyed)} destroyed in space, "
                + $"{unseen.Count(u => u.End == UnitEnd.LostWithCarrier)} with their carrier); told {SquadLossesTold[1]}, of them folded by class without a drawing {SquadUndrawnFolded}");
            int told = theirs.Count(u => _squadTold.Contains(u.Id));
            sc.Check(SquadLossesTold[1] == told && told <= theirs.Count && unseen.Count(u => _squadTold.Contains(u.Id)) == SquadUndrawnFolded,
                $"\"They lost N squadrons\" counts the enemy losses you were told of, each once ({SquadLossesTold[1]} told, {theirs.Count} lost in all, {SquadUndrawnFolded} seen only as they died)");
        }
        CheckRingsAudit(sc, audit, needPulse: true);
        sc.Finish(GetTree());
    }

    public async Task ScriptRingsHulk(TacticalScript sc)
    {
        await Frames(10);
        var audit = StartRingsAudit(sc);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        _paused = false; _speed = 4;
        var mandate = _own.First(u => Mine(u) && !u.IsSquadron);
        string bannerSeen = null; int bannerTick = -1, stretchTick = -1; bool shot = false; var words = new SortedSet<string>();
        double t0 = Now;
        while (!_ended && Now - t0 < 200)
        {
            if (Unit(mandate.Id) is UnitView mv && _draw.TryGetValue(mv.Id, out var md)) { _pivotGoal = md.Shown with { Y = 0 }; _distGoal = 14000; }
            if (GroundLabelsShown.TryGetValue(mandate.Id, out var w)) foreach (var x in w) words.Add(x);
            if (stretchTick < 0 && _b.HulkStretch is (Side hs, int from) && hs == _eyes) stretchTick = from;
            if (bannerSeen == null && BannerLines.FirstOrDefault(l => l.Contains("can neither fight nor leave")) is string bl) { bannerSeen = bl; bannerTick = _view.Tick; }
            if (bannerSeen != null && !shot) { _speed = 1; await WaitSeconds(0.5); await Shot(sc, "rings-hulk-1-banner.png"); shot = true; _speed = 4; }
            await Frames(1);
        }
        sc.Check(_ended && _b.Result is { EndedHulks: true }, $"the battle ends by the hulk rule (ended {_ended}, at {TacticalLook.Clock(_view.Tick)})");
        sc.Log($"the Mandate's ground words: {(words.Count == 0 ? "none" : string.Join(", ", words))}; hulk stretch from tick {stretchTick}, banner first at tick {bannerTick}: \"{bannerSeen}\"");
        sc.Check(bannerSeen != null && bannerSeen.StartsWith("Your last ships can neither fight nor leave: the battle ends in") && bannerTick >= stretchTick && bannerTick - stretchTick <= 2
            && _b.Result is { } res && res.Ticks - bannerTick >= 80,
            "when the hulk timer starts for your side, the banner says your last ships can neither fight nor leave and the battle ends in 10 s");
        var rec = _b.Result?.Units.First(u => u.Id == mandate.Id);
        bool enginesOut = rec != null && rec.Hits[3] >= 4;
        sc.Check(words.Contains("GUNS OUT") && (enginesOut || !words.Contains("DEAD IN SPACE")), $"its ground words name what is out ({string.Join(", ", words)}; engines {(enginesOut ? "out" : "working")})");
        string want = enginesOut ? "is dead in space." : "is out of the fight.";
        sc.Check(_said.Contains($"{NameOf(mandate.Id)} {want}"), $"the feed says \"{NameOf(mandate.Id)} {want}\"");
        await AwaitReport(sc);
        var row = _b.Result is { } r2 ? ReportRows(r2, _eyes).FirstOrDefault(x => x.Name == NameOfRecord(rec, r2)) : default;
        sc.Check(row.End == (enginesOut ? "Dead in space" : "Out of the fight"), $"the report says \"{row.End}\" for the {row.Name}");
        await Shot(sc, "rings-hulk-2-report.png");
        CheckRingsAudit(sc, audit, needPulse: false);
        sc.Finish(GetTree());
    }

    public async Task ScriptNotices(TacticalScript sc)
    {
        await Frames(10);
        if (_b.Phase == Phase.Deployment) BeginBattle();
        await Ticks(2);
        var bond = _own.Where(Mine).First(u => !u.IsSquadron);
        OnEvent(new BackingOut(_view.Tick, bond.Id));
        FocusOn(new[] { bond.Id }); _distGoal = _dist = 7000; _pivot = _pivotGoal; await Frames(10);
        sc.Check(_said.Any(l => l.Contains("backing out")), "BackingOut puts a line in the feed");
        sc.Check(BackingShown.Contains(NameOf(bond.Id)), $"\"backing out\" shows over the ship ({string.Join("; ", BackingShown)})");
        await Shot(sc, "notices-1-backing-out.png");
        await Ticks(30);
        await Frames(3);
        sc.Check(BackingShown.Count == 0, "the notice goes when the ship is not stepping astern");
        // nobody can hurt anybody: the engine ends the battle after 30 s
        _paused = false; _speed = 8;
        double t0 = Time.GetTicksMsec() / 1000.0;
        while (!_ended && Time.GetTicksMsec() / 1000.0 - t0 < 60) await Frames(1);
        // the ending banner: a click in its first 0.5 s does not skip it (Admiral on #610)
        double endAt = Time.GetTicksMsec() / 1000.0;
        var mid = GetViewportRect().Size / 2;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = mid, GlobalPosition = mid });
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = mid, GlobalPosition = mid });
        await Frames(3);
        sc.Check(_ended && !ReportOpen && _endBanner != null, $"a click {Time.GetTicksMsec() / 1000.0 - endAt:0.00} s into the ending banner does not skip it");
        await Frames(7);
        sc.Check(_ended && _b.Result is { EndedNoFight: true }, $"two unarmed ships: the battle ends with nobody able to hurt anybody (at {TacticalLook.Clock(_b.Result?.Ticks ?? 0)})");
        sc.Check(_said.Any(l => l.Contains("Nobody can hurt anybody")), "NoFightLeft puts a line in the feed");
        sc.Check(EndBannerText.Contains("Nobody can hurt anybody"), $"the ending banner says why: \"{EndBannerText}\"");
        await Shot(sc, "notices-2a-ending-banner.png");
        while (Time.GetTicksMsec() / 1000.0 - endAt < 0.8) await Frames(1);
        sc.Check(!ReportOpen, "the banner is still up before the skip");
        HoldKey(Key.Space, true); HoldKey(Key.Space, false);
        await Frames(3);
        double skippedAt = Time.GetTicksMsec() / 1000.0 - endAt;
        sc.Check(ReportOpen && skippedAt < EndBannerSeconds - 0.5, $"a key after 0.5 s skips the banner: the report is open {skippedAt:0.00} s after the end");
        await AwaitReport(sc);
        bool inReport = AllLabels(this).Any(l => l.Text.Contains("Nobody can hurt anybody: the battle ends."));
        sc.Check(inReport, "the end report says why: \"Nobody can hurt anybody: the battle ends.\"");
        await Shot(sc, "notices-2-report.png");
        sc.Finish(GetTree());
    }

    static IEnumerable<Label> AllLabels(Node n)
    {
        foreach (Node c in n.GetChildren())
        {
            if (c is Label l) yield return l;
            foreach (var x in AllLabels(c)) yield return x;
        }
    }
}
