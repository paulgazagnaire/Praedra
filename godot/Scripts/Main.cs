using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Godot;
using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Defenses;
using Praedra.Core.Fleets;
using Praedra.Core.Setup;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// Root: shows the start screen or the game screen, and runs the command-line modes (--smoke, --screenshot).
/// All rules live in Praedra.Core; the screens only draw, submit orders and call the session's StepDay.
/// </summary>
public partial class Main : Control
{
    string[] _args;
    Control _screen;

    public override void _Ready()
    {
        _args = OS.GetCmdlineUserArgs();
        Theme = Ui.Theme;
        UiSettings.Load();
        if (!_args.Contains("--playtest") && DisplayServer.GetName() != "headless") UiSettings.ApplyScale(GetTree().Root);
        // --uiscale 1.4 (screenshots): the interface size of Settings, without saving it
        if (float.TryParse(Arg("--uiscale"), NumberStyles.Float, CultureInfo.InvariantCulture, out float uiScale)) { UiSettings.ScaleOverride = uiScale; UiSettings.ApplyScale(GetTree().Root); }
        bool smoke = _args.Contains("--smoke") || (DisplayServer.GetName() == "headless" && !_args.Contains("--playtest"));
        GameBoot.LoadData();
        if (_args.Contains("--playtest")) { Playtest(); return; }
        if (Arg("--tour") is string tourList) { Tour(tourList, ArgAfter("--tour", 2), ArgAfter("--tour", 3)); return; }
        if (Arg("--planet-shots") is string shotDir) { PlanetShots(shotDir); return; }
        // the tactical space battle, step 1: the battle drawing test and the ship model line-up (Scripts/Battle/)
        if (_args.Contains("--battle-bench")) { ShowBench(); return; }
        // the new space battle (Scripts/Battle/Space/): one still of its scene for review
        if (_args.Contains("--light-test") || _args.Contains("--light-test-child")) { ShowLightTest(); return; }
        if (_args.Contains("--light-test-click")) { ShowBattleSetup(); Battle.Space.LightTestClick.Start(this); return; }
        if (_args.Contains("--space-battle")) { Battle.Space.SpaceCommand.AsListed = true; ShowSpaceBattle(Arg("--space-battle") is string setup && !setup.StartsWith("--") ? setup : "first", (ulong)(NewGameSeed() ?? 1)); return; }
        if (Arg("--space-map") is string place) { ShowSpaceBattle("map:" + place, (ulong)(NewGameSeed() ?? 1)); return; } // one of the places (Scripts/Battle/Space/Maps) with the first battle's ships
        if (Arg("--space-film") is string film) { Swap(new Battle.Space.SpaceFilm { Path = film }); return; }
        if (_args.Contains("--space-before")) { ShowSpaceDoor(); return; } // the page before the new battle
        if (Arg("--space-after") is string after) { AddChild(new Battle.Space.SpaceAfterCheck { Main = this, Path = after, Show = (choice, seed, start) => ShowSpaceBattle(choice.Name, seed, start, choice) }); return; }
        if (Arg("--first-moment") is string first) { Home.FirstLight.TakeFirst(this, first); return; } // the picture the engine shows before the game is there (tools/home-screen/first-moment.py)
        if (_args.Contains("--shader-check")) { GetTree().Quit(ShaderCheck.Run()); return; } // every shader there is, with each of its switches
        if (Arg("--home-check") is string homes) { ShowMenu(); AddChild(new Home.HomeCheck { Dir = homes }); return; } // the home screen's pages, with a real pointer and real keys
        if (Arg("--space-door") is string door) { ShowMenu(); AddChild(new Battle.Space.SpaceDoorCheck { Main = this, Path = door }); return; }
        if (Arg("--space-trial") is string trial) { Swap(new Battle.Space.SpaceFilm { Trial = trial }); return; }
        if (Arg("--space-still") is string still) { Swap(new Battle.Space.SpaceStill { Path = still }); return; }
        // the tactical space battle, step 2: the battle test mode, its scripted checks and review pictures (Scripts/Battle/Tactical/)
        if (float.TryParse(Arg("--battle-pitch"), NumberStyles.Float, CultureInfo.InvariantCulture, out float pitch)) Battle.TacticalScreen.Pitch = (Battle.TacticalScreen.PitchOverride = pitch).Value;
        if (Arg("--battle-script") is string script)
        {
            var sc = new Battle.TacticalScript { Kind = script, OutDir = ArgAfter("--battle-script", 2) ?? "user://battle-script" };
            ShowBattle(Battle.TacticalScript.SetupFor(script), sc);
            return;
        }
        // the first five minutes of a new player, filmed from the main menu to "Fight again" (Admiral, after #605)
        if (Arg("--first-five") is string firstFive) { Battle.FirstFiveFilm.ForgetLastSetup(); ShowMenu(); AddChild(new Battle.FirstFiveFilm { OutDir = firstFive }); return; }
        if (Arg("--battle-scene") is string scene) { Swap(new Battle.TacticalShowcase { Kind = scene, OutDir = ArgAfter("--battle-scene", 2) ?? "user://battle-scenes" }); return; }
        if (_args.Contains("--battle-test")) { ShowBattleSetup(); if (Arg("--screenshot") is string setupShot) ScreenshotLater(setupShot, 45); return; }
        if (Arg("--ship-lineup") is string lineup)
        {
            int at = Array.IndexOf(_args, "--ship-lineup");
            Swap(new Battle.ShipLineup { ShotPath = lineup, Group = at + 2 < _args.Length && !_args[at + 2].StartsWith("--") ? _args[at + 2] : "hand", Dither = _args.Contains("--dither"), Far = int.TryParse(Arg("--far"), out int far) ? far : 0 });
            return;
        }
        if (Arg("--ship-portraits") is string portraits) { Swap(new ShipPortraitSheet { ShotPath = portraits, Group = ArgAfter("--ship-portraits", 2) ?? "hand", CardW = int.TryParse(ArgAfter("--ship-portraits", 3), out int pw) ? pw : 0, CardH = int.TryParse(ArgAfter("--ship-portraits", 4), out int ph) ? ph : 0 }); return; }
        if (_args.Contains("--close-check")) { ThrowAway(); GC.Collect(0, GCCollectionMode.Forced, blocking: false); GetTree().Quit(); return; } // closes over a heap of thrown-away things (check-packed.sh)
        if (smoke) { Smoke(); GetTree().Quit(); return; }

        // --zones on|off: switch InfluenceZones for the games started or loaded here (screenshots; rule: m6-influence-zones §Switch)
        if (Arg("--zones") is "on" or "off") GameBoot.InfluenceZonesOn = Arg("--zones") == "on";
        string shot = null; int shotFrames = 30;
        for (int i = 0; i < _args.Length; i++)
            if (_args[i] == "--screenshot" && i + 1 < _args.Length)
            {
                shot = _args[i + 1];
                if (i + 2 < _args.Length && int.TryParse(_args[i + 2], out int fr)) shotFrames = fr;
            }

        if (_args.Contains("--menu") || (shot == null && !_args.Contains("--newgame"))) { ShowMenu(shot, shotFrames); return; }
        var side = Arg("--side") == "Hand" ? Side.Hand : Side.Collective;
        var preset = Enum.TryParse(Arg("--preset"), true, out Preset p) ? p : Preset.Medium;
        var rules = Arg("--rules")?.ToLowerInvariant() switch { "classic" => Praedra.Core.Battle.BattleRuleset.Classic, "space" => Praedra.Core.Battle.BattleRuleset.Space, _ => Praedra.Core.Battle.BattleRuleset.New }; // DEFAULT New (m4-battle-new; Paul 2026-10-18)
        StartGame(GameSession.New(GameBoot.LoadData(), side, preset, rules, NewGameSeed()), shot, shotFrames, true);
    }

    /// <summary>The seed of a new game: `--seed N` if given, 1 in the automated playtest (it must stay reproducible), else null = a fresh seed per game.</summary>
    int? NewGameSeed() =>
        int.TryParse(Arg("--seed"), out int n) ? n : _args.Contains("--playtest") ? 1 : null;

    string Arg(string name)
    {
        int i = Array.IndexOf(_args, name);
        return i >= 0 && i + 1 < _args.Length ? _args[i + 1] : null;
    }

    void Swap(Control next)
    {
        if (_screen != null) { RemoveChild(_screen); _screen.QueueFree(); }
        _screen = next;
        AddChild(next);
    }

    /// <summary>For the check of the home screen: it hears what was asked for, and no game starts.</summary>
    internal Action<Side, Preset, Praedra.Core.Battle.BattleRuleset> AskedForGame; internal void BackToMenu() => ShowMenu();

    void ShowMenu(string shot = null, int shotFrames = 30)
    {
        var menu = new StartMenu();
        menu.NewGameRequested += (side, preset, rules) => { if (AskedForGame != null) AskedForGame(side, preset, rules); else StartGame(GameSession.New(GameBoot.LoadData(), side, preset, rules, NewGameSeed()), newGame: true); };
        menu.LoadRequested += LoadSave;
        menu.QuitRequested += Leave;
        menu.BattleTestRequested += ShowSpaceDoor;
        Swap(menu);
        if (shot != null) ScreenshotLater(shot, shotFrames);
    }

    /// <summary>The last thing the game does: what .NET has given up already is cleaned away before the engine goes. Otherwise that clean-up still runs beside a closing engine and the game dies while it closes
    /// (once in 20 playtests; 8 of 8 times in the packed game with <c>--close-check</c>).</summary>
    public override void _ExitTree()
    {
        if (_args.Contains("--close-check")) GD.PrintErr($"closing at {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}"); // check-packed.sh counts from here; an error is written at once, a plain line of the packed game goes down with a process that is killed
        Guard(); Battle.Space.SpaceWork.Closes(); Drain(); GC.Collect(); GC.WaitForPendingFinalizers(); if (_args.Contains("stuck")) System.Threading.Thread.Sleep(System.Threading.Timeout.Infinite);
    }

    /// <summary>Why Godot 4.7.1 stays open (caught with a debugger, 4 of 4 times after a battle in the campaign): its workers are told to stop while shaders of the last battle still wait in the queue of its low tasks. A worker that finds something in the queue goes back to sleep
    /// without having said that it is done, somebody else takes the task, and nobody wakes the first one again. So the queue is emptied while the engine is still whole: low tasks are taken in their order, and when this one is done, all before it have been taken.</summary>
    internal static void Drain() => WorkerThreadPool.WaitForTaskCompletion(WorkerThreadPool.AddTask(Callable.From(() => { })));

    const int ClosesWithin = 5; // seconds
    /// <summary>Godot 4.7.1 sometimes never comes to an end: its main thread waits for its own workers while they all sleep (a race in WorkerThreadPool, "pre exit languages", seen three times in one night). A player would have a dead window that only a forced quit takes away.
    /// The tree is gone when this starts: nothing can call the quit off any more, and whatever saves has saved. So a process that is still there after five seconds ends itself, and says so in its log. It leaves with 137, that a check can count it.</summary>
    static void Guard() => new System.Threading.Thread(() =>
    {
        System.Threading.Thread.Sleep(ClosesWithin * 1000); GD.PrintErr($"The engine did not close within {ClosesWithin} s, the process ends itself."); System.Diagnostics.Process.GetCurrentProcess().Kill();
    }) { IsBackground = true, Name = "closes" }.Start();

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void ThrowAway() { for (int i = 0; i < 60_000; i++) _ = new StyleBoxFlat(); }

    /// <summary>Quits, but not while the home screen's picture is still being made beside the window: the engine must not go away under it.</summary>
    async void Leave() { while (!Home.DotPicture.Quiet) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); GetTree().Quit(); }

    void ShowBench() => ShowBench(false);

    void ShowBench(bool fromSetup)
    {
        var bench = new Battle.BattleBench();
        bench.Done += () => { if (fromSetup) ShowBattleSetup(); else ShowMenu(); };
        Swap(bench);
    }

    /// <summary>The battle test mode (tactical space battle): the setup screen, then the battle, then back. The normal game is untouched.</summary>
    void ShowBattleSetup()
    {
        var setup = new Battle.BattleSetupScreen();
        setup.Back += () => ShowMenu();
        setup.Fight += s => ShowBattle(s);
        setup.DrawingTest += () => ShowBench(true);
        setup.LightTest += ShowLightTest; setup.NewBattle += ShowSpaceDoor;
        Swap(setup);
    }

    /// <summary>The speed test of the new space battle's look (Scripts/Battle/Space/LightTest.cs).</summary>
    void ShowLightTest()
    {
        var test = new Battle.Space.LightTest();
        test.Done += ShowBattleSetup;
        Swap(test);
    }

    /// <summary>The new space battle (Scripts/Battle/Space): its door, then the battle, then back. Every fight from the door has a start and dice of its own, drawn here and written down in its record: from one fixed start one and the same plan wins nearly always or nearly never. "Again" has the same start and other dice, "Another start" puts the ships elsewhere. rule: m7-space-battle §2.3 (68-camera-and-last-points A5)</summary>
    void ShowSpaceDoor()
    {
        var door = new Battle.Space.SpaceBefore(); door.Back += () => { Battle.Space.SpaceCommand.CallOff(); ShowMenu(); }; door.Old += () => { Battle.Space.SpaceCommand.CallOff(); ShowBattleSetup(); }; door.Fight += choice => ShowSpaceBattle(choice.Name, Drawn(), choice.Start ?? Drawn(), choice); Swap(door);
        static ulong Drawn() => GD.Randi() % 999_999 + 1; // start 0 is the one in the data, for checks and films
    }

    /// <summary>chase: the player went after those who ran from the last battle (m7-pursuit §C); "Again" is the same chase with other dice, "Another start" puts the ships elsewhere at the same place.</summary>
    void ShowSpaceBattle(string name, ulong seed, ulong start = 0, Battle.Space.SpaceChoice choice = null, Praedra.Core.SpaceBattle.SpaceChase chase = null)
    {
        var battle = new Battle.Space.SpaceCommand { Setup = name, Seed = seed, Start = start, Choice = choice, Chase = chase }; battle.Leave += () => ShowMenu(); battle.New += ShowSpaceDoor; battle.Pursues += next => ShowSpaceBattle(name + " chase", next.Dice, start, choice, next);
        if (chase != null) { battle.Again += () => ShowSpaceBattle(name, seed + 1, start, choice, chase); battle.Another += () => { ulong n = chase.Scene.Number + 1; ShowSpaceBattle(name, seed + 1, start, choice, Praedra.Core.SpaceBattle.SpaceChase.Start(chase.First, chase.Hunter, chase.Scene.Ground, n)); }; Swap(battle); return; }
        battle.Another += () => ShowSpaceBattle(name, seed + 1, start + 1, choice); battle.Again += () => ShowSpaceBattle(name, seed + 1, start, choice); Swap(battle);
    }

    /// <summary>A battle that is over, once more: the map stands still behind it. rule: 78-the-campaign-fights 2</summary>
    void ShowBattleAgain(GameScreen map, Praedra.Core.SpaceBattle.SpaceRecord record, string system)
    {
        var battle = Battle.Space.SpaceCommand.Watch(record, system, map.S.Host.Battles.SpaceRules, (int)map.S.Player);
        battle.Leave += () => { RemoveChild(battle); battle.QueueFree(); map.ProcessMode = ProcessModeEnum.Inherit; map.Visible = true; };
        map.Visible = false; map.ProcessMode = ProcessModeEnum.Disabled; AddChild(battle);
    }

    /// <summary>That battle as he is going to see it: the page before it tells no more than the card on the map.</summary>
    static Battle.Space.SpaceCommand CampaignBattle(GameSession s, Praedra.Core.SpaceBattle.CampaignFight fight, Praedra.Core.SpaceBattle.SpaceRecord left)
    {
        var battle = new Battle.Space.SpaceCommand { Setup = "campaign " + fight.Force.System, Campaign = fight, OldBattles = s.WrecksOf(fight).Battles, Written = s.RecordOf(fight), Resumes = left, Choice = Battle.Space.SpaceCommand.Page(fight, (int)s.Player, s.Host.Battles.Params.SpaceGrade, s.AdmiralsOf(fight)) };
        if (s.BriefOf(fight) is { Blind: true } brief) battle.Scouted = new Praedra.Core.SpaceBattle.SpaceFleet(brief.Theirs.Take(Praedra.Core.SpaceBattle.SpaceFleet.MostShips).Select(u => new Praedra.Core.SpaceBattle.FleetShip(u.Class.Name)).ToImmutableArray()); // the page tells no more than the card
        return battle;
    }

    /// <summary>A battle of the campaign that the player fights himself: the map stays as it is behind it, and is there again when it is over. rule: 78-the-campaign-fights, part F</summary>
    void ShowCampaignBattle(GameScreen map, Praedra.Core.SpaceBattle.CampaignFight fight, Praedra.Core.SpaceBattle.SpaceRecord left, Action<Praedra.Core.SpaceBattle.CampaignOutcome, bool> done)
    {
        var battle = CampaignBattle(map.S, fight, left);
        void Back(Praedra.Core.SpaceBattle.CampaignOutcome outcome, bool seen) { RemoveChild(battle); battle.QueueFree(); map.ProcessMode = ProcessModeEnum.Inherit; map.Visible = true; if (outcome != null) done(outcome, seen); }
        battle.Settled += Back; battle.Menu += () => { RemoveChild(battle); battle.QueueFree(); ShowMenu(); }; battle.Leave += () => Back(null, false); // null: the picture could not be made, and the card is still there
        map.Visible = false; map.ProcessMode = ProcessModeEnum.Disabled; AddChild(battle);
    }

    void ShowBattle(Battle.BattleTestSetup s, Battle.TacticalScript script = null)
    {
        var screen = new Battle.TacticalScreen { Setup = s, Script = script };
        screen.Leave += ShowBattleSetup;
        screen.Again += again => ShowBattle(again);
        Swap(screen);
    }

    /// <summary>The value <paramref name="k"/> places after a flag (`--battle-script orders DIR`: k 2 is DIR), or null.</summary>
    string ArgAfter(string name, int k)
    {
        int i = Array.IndexOf(_args, name);
        return i >= 0 && i + k < _args.Length && !_args[i + k].StartsWith("--") ? _args[i + k] : null;
    }

    void ScreenshotLater(string path, int frames)
    {
        var t = GetTree().CreateTimer(frames / 30.0);
        t.Timeout += () =>
        {
            GetViewport().GetTexture().GetImage().SavePng(path); GD.Print("Saved screenshot " + path);
            // --dump-ui file.json: what each control draws, for rebuilding the screen as layers in Paper (tools/paper-sync/)
            if (Arg("--dump-ui") is string dump) UiDump.Write(GetTree().Root, dump, (_screen as GameScreen)?.ShotPanels() ?? new List<(string, Control)> { ("Screen", _screen) });
            GetTree().Quit();
        };
    }

    void LoadSave(string path)
    {
        var save = GameBoot.ReadSave(path);
        if (save == null) { GD.PrintErr("No usable save at " + path); return; }
        try { StartGame(GameSession.Load(GameBoot.LoadData(), save.Value.player, save.Value.json, save.Value.level)); }
        catch (Exception e) { GD.PrintErr("Load failed: " + e.Message); }
    }

    void StartGame(GameSession session, string shot = null, int shotFrames = 30, bool applyArgs = false, bool newGame = false)
    {
        var gs = new GameScreen();
        gs.Init(session, newGame);
        gs.BackToMenu += () => ShowMenu();
        gs.LoadRequested += LoadSave;
        gs.WatchRequested += (record, system) => ShowBattleAgain(gs, record, system);
        gs.FightRequested += (fight, left, done) => ShowCampaignBattle(gs, fight, left, done);
        Swap(gs);
        if (applyArgs) ApplyArgs(gs);
        if (shot != null) { gs.ShotPath = shot; gs.ShotFrames = shotFrames; gs.DumpPath = Arg("--dump-ui"); }
    }

    void ApplyArgs(GameScreen gs)
    {
        var g = gs.G;
        for (int i = 0; i < _args.Length; i++)
        {
            switch (_args[i])
            {
                case "--days" when i + 1 < _args.Length:
                    for (int d = int.Parse(_args[i + 1]); d > 0; d--) gs.StepOne();
                    break;
                case "--zoom" when i + 1 < _args.Length:
                    gs.View.SetZoom(float.Parse(_args[i + 1], CultureInfo.InvariantCulture));
                    break;
                case "--focus" when i + 1 < _args.Length:
                    if (g.TryFindSystem(_args[i + 1], out int idx))
                    {
                        float z = 4f;
                        if (i + 2 < _args.Length && float.TryParse(_args[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out float zz)) z = zz;
                        gs.View.FocusOn(idx, z);
                        gs.SelectSystem(_args[i + 1]);
                    }
                    break;
                case "--howto": gs.ShotShowHowTo(); break;
                case "--meet" when i + 3 < _args.Length: gs.S.OpponentIdle = !_args.Contains("awake"); foreach (var (side, ships) in new[] { (gs.S.Player, _args[i + 1]), (gs.S.Enemy, _args[i + 2]) }) { int fleet = gs.S.Host.Fleets.AddFleet(side, "Test", ships.Split(','), _args[i + 3]); if (_args.Contains("led")) LedBy(gs.S, fleet); } break;   // two fleets at one system, for the card before a battle (the computer gives no orders, or it would send its own away; `awake`: it does, and comes after you when you flee; `led`: an Admiral aboard on both sides): --rules space --meet Decree,Writ Rake,Wasp Charter
                case "--come" when i + 3 < _args.Length: gs.S.OpponentIdle = true; SendTo(gs.S, _args[i + 1], _args[i + 2], _args[i + 3]); break;   // the enemy stands at that system and your fleet is on its way there (free flight: `--rules space`)
                case "--open" when i + 1 < _args.Length: gs.ShotOpenSection(_args[i + 1]); break;
                case "--moveto" when i + 1 < _args.Length: gs.ShotMove(_args[i + 1]); break;
                case "--preview" when i + 1 < _args.Length: gs.ShotPreview(_args[i + 1]); break;
                case "--trap" when i + 1 < _args.Length: gs.ShotTrap(_args[i + 1]); break;
                case "--waypoint" when i + 1 < _args.Length: gs.ShotWaypoint(_args[i + 1]); break;
                case "--lookat" when i + 2 < _args.Length: gs.ShotLookAt(_args[i + 1], float.Parse(_args[i + 2], CultureInfo.InvariantCulture)); break;
                case "--filter" when i + 1 < _args.Length: gs.ShotFilter(_args[i + 1]); break;
                case "--characters": gs.ShotCharacters(); break;
                case "--click" when i + 1 < _args.Length: gs.ShotClick(_args[i + 1]); break;
                case "--popmenu" when i + 1 < _args.Length: gs.ShotMenu(_args[i + 1]); break;
                case "--infocard" when i + 1 < _args.Length: gs.ShotInfoCard(_args[i + 1]); break;
                case "--leadertip" when i + 1 < _args.Length: gs.ShotLeaderTip(_args[i + 1]); break;   // a leader's hover card (spaces as _)
                case "--ecocard" when i + 1 < _args.Length: gs.ShotEcoCard(_args[i + 1]); break;
                case "--sibyl": gs.ShotSibylOn(); break;   // both her switches on, before --days
                case "--lanecard" when i + 2 < _args.Length: gs.ShotLaneCard(_args[i + 1], _args[i + 2]); break;   // the toll card of the link between two systems
                case "--build" when i + 4 < _args.Length: gs.ShotBuild(_args[i + 1], _args[i + 2], _args[i + 3], int.Parse(_args[i + 4], CultureInfo.InvariantCulture)); break;
                case "--pickunits" when i + 1 < _args.Length: gs.ShotPick(int.Parse(_args[i + 1], CultureInfo.InvariantCulture)); break;
                case "--pick" when i + 1 < _args.Length: gs.PickSystem(_args[i + 1]); break;
                case "--search" when i + 1 < _args.Length: gs.SetSearch(_args[i + 1]); break;
                case "--hover" when i + 1 < _args.Length: gs.HoverTextFor(_args[i + 1]); break;
                case "--missions": gs.ShotMissions(); break;
                case "--layer" when i + 1 < _args.Length: gs.ShotLayer(_args[i + 1]); break;
                case "--sectors": gs.ShotSectors(); break;
                case "--sector" when i + 1 < _args.Length: gs.ShotSector(_args[i + 1]); break;
                case "--window" when i + 2 < _args.Length: gs.ShotWindow(_args[i + 1], _args[i + 2]); break;
                case "--drag" when i + 1 < _args.Length: gs.MgShowDrag(_args[i + 1]); break;
                case "--goal": gs.ShotGoal(); break;
                case "--dialog" when i + 1 < _args.Length: gs.ShotDialog(_args[i + 1]); break;
                case "--strike" when i + 1 < _args.Length: gs.ShotStrike(_args[i + 1]); break;
                case "--damage" when i + 1 < _args.Length: gs.ShotDamage(float.Parse(_args[i + 1], CultureInfo.InvariantCulture)); break;
                case "--sectorhover" when i + 1 < _args.Length: gs.ShotSectorHover(_args[i + 1]); break;
                case "--routes" when i + 1 < _args.Length: gs.SetRoutesShown(_args[i + 1] != "off"); break;
                case "--deselect": gs.View.Select(-1); break;
                case "--alt": gs.HoldAlt(true); break;   // every name and label, as while Alt is held
                case "--sectorlook" when i + 1 < _args.Length:   // off | territory (GalaxyView.Territory.cs)
                    if (Enum.TryParse(_args[i + 1], true, out SectorLook look)) GalaxyView.Look = look;
                    GD.Print("Sectors: " + gs.View.HoldSummary());
                    break;
                case "--mapclick" when i + 1 < _args.Length: if (g.TryFindSystem(_args[i + 1], out int mc)) gs.View.Select(mc); break;
                case "--close": gs.ShotCloseWindow(); break;
                case "--gamemenu": gs.ShotOpenMenu(); break;
                case "--fleet" when i + 1 < _args.Length:
                    foreach (var f in gs.S.Game.State.Fleets.Values) if (f.Name == _args[i + 1]) gs.SelectFleet(f.Id, true);
                    break;
            }
        }
    }

    /// <summary>
    /// `--planet-shots DIR [--planets A,B,...] [--at SECONDS] [--frames N]`: draws the sector window's live planets (Ui/PlanetLive.cs) of the named
    /// systems (default: a few of every kind) into DIR as PNGs, each 96 dots as the tile shows it, and its harvested remnant beside it
    /// (name-harvested.png), after SECONDS of motion (default 0, the start, as the baked thumbnails). For checking the port against the
    /// Planet Maker (tools/planet-maker/README.md, "Live planets in the game"). With `--frames N` it then redraws them all N frames in a
    /// row and prints the time a frame takes, to see what the live tiles cost on a given machine.
    /// </summary>
    async void PlanetShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir);
        var names = (Arg("--planets") ?? "Charter,Ardlinn,Consolatio").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        double at = double.TryParse(Arg("--at"), NumberStyles.Float, CultureInfo.InvariantCulture, out double t) ? t : 0;
        var shots = new List<(string File, PlanetLive Planet)>();
        foreach (var n in names)
        {
            var look = PlanetLook.Of(n);
            if (look == null) { GD.PrintErr("no live planet settings for " + n); continue; }
            foreach (bool harv in new[] { false, true })
            {
                var pl = new PlanetLive(look, harv, PlanetLive.Dots);
                AddChild(pl);
                for (double done = 0; done < at - 1e-9; done += 0.1) pl.Advance(Math.Min(0.1, at - done));
                shots.Add(($"{dir}/{n.ToLowerInvariant().Replace(' ', '-')}{(harv ? "-harvested" : "")}.png", pl));
            }
        }
        for (int i = 0; i < 4; i++)
        {
            foreach (var (_, pl) in shots) pl.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        foreach (var (file, pl) in shots)
        {
            pl.GetTexture().GetImage().SavePng(file);
            GD.Print("Saved " + file);
        }
        // how long a frame takes with every planet above redrawn each frame, against a frame with none (the window's own cost)
        if (int.TryParse(Arg("--frames"), out int frames) && frames > 0)
        {
            double Run(bool draw)
            {
                ulong t0 = 0;
                for (int i = 0; i <= frames; i++)
                {
                    if (i == 1) t0 = Time.GetTicksUsec();
                    if (draw) foreach (var (_, pl) in shots) pl.Advance(1.0 / 60);
                    RenderingServer.ForceDraw(false);
                }
                return (Time.GetTicksUsec() - t0) / 1000.0 / frames;
            }
            double none = Run(false), all = Run(true);
            GD.Print($"{shots.Count} live planets: {all:0.0} ms a frame, {none:0.0} ms without them: {(all - none) / shots.Count:0.00} ms a planet");
        }
        GetTree().Quit();
    }

    // ================================================================== headless smoke test

    static void Check(bool ok, string what)
    {
        if (!ok) { GD.PrintErr("SMOKE FAILED: " + what); throw new InvalidOperationException("smoke: " + what); }
    }

    /// <summary>Plays 60 days of a new game headless with a couple of scripted orders, and checks that a save loads back to the same game.</summary>
    void Smoke()
    {
        var data = GameBoot.LoadData();
        var s = GameSession.New(data, Side.Collective, Preset.Medium, seed: 1);
        var me = s.Player;
        Check(data.Galaxy.Systems.Count > 100, "galaxy loaded");
        var mine = s.Game.State.SystemOwners.Where(kv => kv.Value == me).Select(kv => kv.Key).ToList();
        Check(mine.Count > 0, "player owns systems");

        // scripted orders: move a fleet, build something, and one order that must be refused (bombard own system)
        var fleet = s.Game.State.Fleets.Values.First(f => f.Side == me && f.At != null && s.Host.Fleets.SpeedOf(f) > 0);
        string dest = mine.First(m => m != fleet.At && s.Host.Fleets.FindPath(fleet.At!, m, s.Host.Fleets.SpeedOf(fleet)).Ok);
        s.Track(s.Host.Fleets.SubmitMove(me, fleet.Id, dest), $"Move {fleet.Name} to {dest}");
        var yard = s.Host.Economy.Objects.FirstOrDefault(o => o.Category == Praedra.Core.Economy.ObjectCategory.Facility && o.Completed && o.Side == null
            && o.Class == "Orbital Shipyard" && s.OwnerOf(o.System!) == me);
        if (yard != null) s.Track(s.Host.Construction.SubmitBuild(me, yard.System!, YardFamily.Shipyard, "Dodger", 1), "Build a corvette");
        s.Track(s.Host.Bombardment.SubmitBombard(me, fleet.Id, fleet.At!, BombardCategory.General), "Bombard own system (expected refusal)");

        int refusals = 0, saveDay = 30; string json = null, hash = null;
        for (int day = 0; day < 60; day++)
        {
            if (day == saveDay) { json = s.SaveText(); hash = s.Host.StateHash(); }
            var oc = s.StepDay();
            refusals += oc.New.Count(m => m.Kind == MsgKind.Bad && m.Text.StartsWith("Order refused", StringComparison.Ordinal));
        }
        Check(s.Game.Day == 60, "60 days");
        Check(refusals >= 1, "the bad order was refused with a message");
        GD.Print($"OK new game: {data.Galaxy.Systems.Count} systems, {s.Game.State.Fleets.Count} fleets, day {s.Game.Day}, {s.Messages.Count} messages, {refusals} refusal(s)");
        foreach (var m in s.Messages.Take(25)) GD.Print($"  Day {m.Day}: {m.Text}");

        // save / load round trip: load the day-30 save, run to day 60, same hash as the uninterrupted game
        var loaded = GameSession.Load(data, me, json);
        Check(loaded.Host.StateHash() == hash, "loaded save has the saved hash");
        string end = s.Host.StateHash();
        for (int i = 0; i < 30; i++) loaded.StepDay();
        // the loaded game never got the day-0 orders' bookkeeping but the orders are in the save/state, so the hashes must match
        Check(loaded.Host.StateHash() == end, "loaded game continues like the original");
        GD.Print("OK save/load round trip");
        GD.Print($"OK winner: {(GameBoot.WinnerOf(s.Host)?.ToString() ?? "none yet")}");
    }
}
