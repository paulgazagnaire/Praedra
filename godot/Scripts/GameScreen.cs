using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Map;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// The game screen. Layout (Paul's mockup, 2026-10-28): the map fills the window, small dark pieces float at its edges, and everything longer
/// (a system's details, Fleets, Leaders, Missions, the log, a sector's systems) opens as a window on demand. All rules live in
/// the core; this reads the state through the <see cref="GameSession"/>, submits orders and calls the session's StepDay (the only thing that
/// advances the game). The parts live in the GameScreen.*.cs files: Shell (the frame), Hud (the selection card and the message corner),
/// Drawer (the window), System, Build, Fleet, Move, Attention, Log,
/// Dialogs, Goal, Search, Characters, Missions.
/// </summary>
public partial class GameScreen : Control
{
    public event Action BackToMenu;
    public event Action<string> LoadRequested;

    static readonly int[] Speeds = { 1, 2, 5 };           // the speed buttons: 1x, 2x, 5x (Paul's top bar 2026-11-15 dropped 10x)
    const double SecondsPerDay = 8.0;                      // a day lasts 8 seconds at 1x (Paul 2026-10-29), 1.6 s at 5x
    const int DefaultSpeedIndex = 2;                       // 5x when the player presses Play
    const int MaxStepsPerFrame = 30;
    const float PanPixelsPerSecond = 700f;
    const int AutosaveEvery = 30;                          // days
    const int MaxLogItems = 400;                           // rows in the Log list at once (the filter's newest)
    // messages kept for the Log's filters: each filter shows its own newest MaxLogItems. With one 400 cap for all, Sibyl's order lines pushed a
    // Reconnaissance result out of Logs > Leaders within weeks (QA's UI game, 2026-11-27, item 6)
    const int MaxLogKept = 4000;

    public GameSession S { get; private set; }
    public Galaxy G => S.Data.Galaxy;
    public GalaxyView View => _view;

    GalaxyView _view;
    FleetLayer _fleets;
    bool _showHowToOnStart;

    bool _playing;
    int _speedIndex = DefaultSpeedIndex;
    double _acc;
    bool _panelDirty = true, _fleetListDirty = true, _attentionDirty = true;
    double _panelTimer;
    string _pauseNote;
    /// <summary>The pause words that came with a report: closing that report clears them, the report was the news (QA playthrough 2026-11-27,
    /// item 13: "Paused: an invasion..." stayed after the report closed).</summary>
    string _reportNote;

    // Screenshot options (set by Main from the command line).
    public string ShotPath;
    public int ShotFrames = 30;
    public string DumpPath;   // --dump-ui: also write what each control draws, for the Paper file
    int _mapShotIn;           // frames until the map-only picture of --dump-ui
    int _frame;

    /// <param name="newGame">true for a fresh game from the start screen (the very first one shows the How to play overlay).</param>
    public void Init(GameSession session, bool newGame = false)
    {
        S = session; S.Notes = ScreenSaveText; _showHowToOnStart = newGame; _suppliers.Clear(); _supplierPick.Clear();
        RestoreScreen(S.Host.ScreenNotes);   // what a loaded save kept of the screen's own (the yards' Destination)
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Theme = Ui.Theme;
        UiSettings.Load();
        UiSettings.ApplyScale(GetTree().Root);
        BuildUi();

        _view.ZonesOn = S.Host.Settings.InfluenceZones;   // influence zones replace sectors on the map (rule: m6-influence-zones §Z8)
        _view.Init(G);
        // Fog of war: owners and states of systems that are not yours come from your side's picture; unexplored systems are dim; uprisings
        // and blockades show only where you see live. rule: m5-fog-and-hq §F3, §N2, §N8
        _view.OwnerOf = i => S.KnownOwnerOf(G.Systems[i].Name).Owner;
        _view.IsUnknown = i => { string n = G.Systems[i].Name; return !S.Explored(n) && S.OwnerOf(n) != S.Player; };
        _view.IsDestroyed = i => S.IsDestroyed(G.Systems[i].Name); // rule: m5-harvester §2 effect 6 (the side's own picture knows)
        _view.IsHq = i => HqSideAt(i) != null;
        _view.HqSide = HqSideAt;   // the seal is the HQ's side's, its colour the holder's as you know it
        _view.IsUprising = i => { string n = G.Systems[i].Name; return S.Sees(n) && S.Host.Support.IsUprising(n); };
        _view.IsBlockaded = i => { string n = G.Systems[i].Name; return S.Sees(n) && S.Game.State.Blockades.ContainsKey(n); };
        _view.IsPayingLane = IsPayingLane; // the player's own paying toll links only (rule: m6-lane-tolls §T-7)
        _view.IsCutLane = IsCutLane;       // and the ones a raider has cut (GameScreen.Lanes.cs)
        _view.ZoneSources = ZoneSources;   // influence zones as you know them (rule: m6-influence-zones)
        _view.Mark = LayerMarkOf;
        _view.StateChanged += OnViewChanged;
        _view.SystemPicked += OnSystemPicked;
        _view.SectorClicked += OpenSector;
        _view.FleetPicker = _fleets.Pick;
        _view.FleetShiftClicked += ShiftPickOnMap;   // several fleets picked on the map (Paul 2026-11-21)
        _view.FleetGroup = _fleets.GroupOf;            // several fleets in orbit share one marker (Paul 2026-11-22)
        _view.FleetGroupClicked += ShowFleetGroup;
        _view.FleetGroupShiftClicked += ShiftPickGroup;
        _view.FleetDoubleClicked += OpenFleetFromMap;   // Paul 2026-11-23: a double-click on a lone fleet opens its window
        _view.RightClicked += OnMapRightClick;
        _view.EnemyMarkerPicker = _fleets.PickEnemySystem;
        _fleets.Player = S.Player;
        _view.Player = S.Player;
        _view.LabelObstacles = MapLabelObstacles;
        _fleets.Boxes = MapBoxes;
        _fleets.Planned = () => S.PlannedMoves;
        _fleets.NameOf = S.NameOf;   // a fleet renamed today shows its new name at once
        _fleets.Elusive = id => S.Game.State.Fleets.TryGetValue(id, out var ef) && ef.Side == Me && IsElusive(ef);
        _fleets.EnemyFleets = () => S.Fog.VisibleFleets(S.Player);
        // pursuits: who is stuck and who is after whom. rule: m7-pursuit §2, §3
        _fleets.Stuck = f => f.Side == Me ? S.HuntOf(f.Id)?.ArrivalDay : null;
        _fleets.StuckThere = at => S.Host.Pursuits.Running.FirstOrDefault(p => p.Side == Me && p.To == at)?.ArrivalDay;
        _fleets.Chasing = f => f.At == null && S.PursuitOf(f) is { } p ? "c" + S.PursuingWords(p)[1..] : null;   // after the name and a dot, so small
        _fleets.CharacterRoutes = CharacterRoutes;
        _fleets.Movers = Movers;
        _fleets.ShowDeliveries = UiSettings.ShowDeliveries;
        _fleets.HqRoute = () => S.OwnHq is { Status: Praedra.Core.Fog.HqStatus.InTransit } h ? (h.Path, h.HopIndex, GameSession.HqArrivalDay(h)) : null;
        _fleets.Bind(S.Game, G);

        // Start with the map centred on the player's headquarters.
        string home = S.MyHqSystem ?? (S.OwnHq is { Status: Praedra.Core.Fog.HqStatus.InTransit } th ? th.Path[^1] : GameBoot.HandCapital);
        if (G.TryFindSystem(home, out int homeIdx)) { _view.FocusOn(homeIdx, 2.4f); }
        // "Press Play" lives in the pill only (impeccable critique 2026-11-14: it was said twice, and the card cut it off)
        S.Say($"You lead the {S.NameOf(S.Player)} from {home}. F1 explains how to play.", MsgKind.Info, home);   // not news: grey, so green keeps meaning good news (ui-inspo review 2026-11-14)
        foreach (var m in S.Messages) AddLogItem(m, false);
        if (S.Game.Day == 0) _pauseNote = StartNote;
        if (ShowChase() && UiSettings.PausePursuit) _pauseNote = "Paused: the enemy ran";   // a game saved with the choice still open
        RefreshTop();
        if (S.CardWasOpen) Callable.From(() => RunDay()).CallDeferred(); // that morning is over: the battle's card stands there again. rule: 78-the-campaign-fights 4
        if (_showHowToOnStart && GameBoot.HowToUnseen()) ShowHowTo();
    }

    /// <summary>Whose headquarters the player knows at a system: their own always, the enemy's only when known (the Hand: KnownHq).</summary>
    Side? HqSideAt(int i)
    {
        string name = G.Systems[i].Name;
        if (name == S.MyHqSystem) return S.Player;
        if (name == S.EnemyHqSystem) return S.Enemy;
        return null;
    }


    // ================================================================== clock, loop

    void TogglePlay()
    {
        if (S.Winner != null || OverlayOpen || ChaseHoldsClock() || BattleHoldsClock()) return;
        _playing = !_playing;
        if (_playing) { _pauseNote = null; HideModal(_reportPanel); }
        RefreshTop();
    }

    void Pause(string note = null)
    {
        _playing = false;
        if (note != null) _pauseNote = note;
        RefreshTop();
    }

    void SetSpeed(int idx)
    {
        _speedIndex = Math.Clamp(idx, 0, Speeds.Length - 1);
        for (int i = 0; i < _speedChips.Count; i++) _speedChips[i].SetPressedNoSignal(i == _speedIndex);
    }

    public void StepOne()
    {
        if (S.Winner != null || OverlayOpen || ChaseHoldsClock() || BattleHoldsClock()) return;
        RunDay();
    }

    /// <summary>One day. Returns false when something asked for a pause.</summary>
    bool RunDay()
    {
        CloseChase();
        var oc = S.StepDay();
        if (oc.Waits) { AskBattles(); return false; }   // rule: 78-the-campaign-fights 3: the same day goes on when he has answered
        _retreatPending.Clear();
        _pauseNote = null;
        foreach (var m in oc.New) AddLogItem(m, true);
        if (S.Game.Day % AutosaveEvery == 0) Autosave();
        _panelDirty = true; _fleetListDirty = true; _attentionDirty = true;
        _view.QueueRedraw(); // owners, blockades and uprisings may have changed
        RefreshSectorView();
        RefreshMgmt();
        if (oc.Winner is Side w) { ShowVictory(w); Pause(); return false; }

        // The core's own pauses (a battle, a capture, an invasion, a harvest), each of which the Settings can switch off; then the events the
        // player chose to stop on.
        string capital = CapitalThreatPause();   // every day, so it remembers what it saw even when another stop fires
        string why = oc.PauseReason != null && UiSettings.PausesOn(oc.PauseReason) ? oc.PauseReason : null;
        string note = why switch
        {
            "battle" => "Paused: a battle was fought",
            "captured" => "Paused: a system changed hands",
            "invaded" or "invasion" => "Paused: an invasion was fought",
            "destroyed" => "Paused: the harvester destroyed a system",
            null => null,
            _ => "Paused",
        };
        // the enemy ran: the card on the map is the news, and the battle's report waits behind its link (Paul 2026-12-24). rule: m7-pursuit §1
        _chaseReport = oc.Popup;
        if (ShowChase() && UiSettings.PausePursuit)
        {
            Pause("Paused: the enemy ran");
            return false;
        }
        if (why != null && oc.Popup != null) { ShowReport(oc.Popup); _reportNote = note; }
        note ??= ChosenPause(oc.New);
        if (note == null && capital != null) { note = capital; ShowTab(DrawerTab.Needs); }
        if (note != null) { Pause(note); return false; }
        RefreshTop();
        return true;
    }

    void Autosave()
    {
        try { GameBoot.WriteSave(GameBoot.AutoSaveSlot, SaveText(), S.Player, S.Level, S.Game.Day, S.WorldsHeld); }
        catch (Exception e) { GD.PrintErr("Autosave failed: " + e.Message); }
    }

    public override void _Process(double delta)
    {
        if (_view == null) return;
        MarkOverlaps();

        if (_playing)
        {
            _acc += delta * (Speeds[_speedIndex] / SecondsPerDay);
            int steps = 0;
            while (_acc >= 1.0 && steps < MaxStepsPerFrame && _playing) { _acc -= 1.0; steps++; if (!RunDay()) break; }
            if (_acc > MaxStepsPerFrame || !_playing) _acc = 0;
        }
        _fleets.DayFraction = _playing ? (float)Math.Min(_acc, 0.999) : 0f;

        TickToasts(delta);
        TickTip();
        TickHover(delta);
        TickLaneHover(delta);
        TickSectorView(delta);
        TickMgmt(delta);
        PlaceChase();
        TickBattle();

        var pan = Vector2.Zero;
        if (!OverlayOpen && !SectorViewOpen && GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            if (Input.IsKeyPressed(Key.Left)) pan.X -= 1;
            if (Input.IsKeyPressed(Key.Right)) pan.X += 1;
            if (Input.IsKeyPressed(Key.Up)) pan.Y -= 1;
            if (Input.IsKeyPressed(Key.Down)) pan.Y += 1;
        }
        if (pan != Vector2.Zero) _view.PanPixels(pan * PanPixelsPerSecond * (float)delta);

        _panelTimer -= delta;
        if (_attentionDirty && _panelTimer <= 0) { _attentionDirty = false; RefreshAttention(); }
        if (_panelDirty && _panelTimer <= 0 && !ReadingTip(_pv)) { _panelDirty = false; _panelTimer = 0.2; RebuildPanel(); RefreshTop(); }
        if (_fleetListDirty) { _fleetListDirty = false; if (_tab == DrawerTab.Fleets) _panelDirty = true; }

        if (ShotPath != null && ++_frame >= ShotFrames)
        {
            GetViewport().GetTexture().GetImage().SavePng(ShotPath);
            GD.Print("Saved screenshot " + ShotPath);
            ShotPath = null;
            if (DumpPath != null)
            {
                // --dump-ui (tools/paper-sync/): what each control draws, then the map alone (every panel hidden) two frames later
                UiDump.Write(GetTree().Root, DumpPath, ShotPanels());
                UiDump.HideAllBut(_view);
                _mapShotIn = 3;
                return;
            }
            GetTree().Quit();
        }
        if (_mapShotIn > 0 && --_mapShotIn == 0)
        {
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.ChangeExtension(DumpPath, ".map.png"));
            GetTree().Quit();
        }
    }

    /// <summary>Hold Alt (Option on a Mac) to see every system name and every mover's words; let go and the map is sparse again (Paul
    /// 2026-11-18, pick 9). Read here, before any box can take the key, and never marked handled: Alt does nothing else.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is InputEventKey { Keycode: Key.Alt } k && _view != null) _view.ShowAllNames = k.Pressed;
        TrackTip(e);
        RenameClickElsewhere(e);   // a fleet's name being typed is kept by a click outside its box
    }

    public override void _Notification(int what)
    {
        // the release of Alt never comes when the window loses the keyboard (Cmd+Tab away while holding it): let go of it then
        if ((what == NotificationWMWindowFocusOut || what == NotificationApplicationFocusOut) && _view != null) _view.ShowAllNames = false;
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } k) return;
        if (_victoryPanel.Visible && k.Keycode != Key.Escape) return;
        bool cmd = k.CtrlPressed || k.MetaPressed;
        if (cmd && k.Keycode == Key.S) { QuickSave(); GetViewport().SetInputAsHandled(); return; }
        if (OverlayOpen && k.Keycode != Key.Escape && k.Keycode != Key.F1) return;
        switch (k.Keycode)
        {
            case Key.F1: ToggleHowTo(); break;
            case Key.Space: TogglePlay(); break;
            case Key.N: StepOne(); break;
            case Key.Q: ShowTab(DrawerTab.Needs); break;
            case Key.F: OpenFleets(); break;   // the selected fleet's window, else the drawer's fleets (Paul 2026-11-21)
            case Key.C: ToggleCharacters(); break;
            case Key.M: ToggleMissions(); break;
            case Key.E: ShowTab(DrawerTab.Log); break;
            case Key.S: ToggleSectorView(); break;
            case Key.L: CycleLanes(); break;
            case Key.V: NextLayer(); break;
            case Key.G: ShowGoal(); break;
            case Key.Tab when _view.SelectedFleet >= 0: CycleFleetHere(k.ShiftPressed ? -1 : 1); break;
            case Key.Slash: FocusSearch(); break;
            case Key.Backspace when _moveFleet >= 0: DropWaypoint(); break;
            case Key.Enter or Key.KpEnter when BattleOpen: FightBattle(); break;
            case Key.Enter or Key.KpEnter when ChaseOpen && !InMoveMode: AcceptChase(); break;
            case Key.Enter or Key.KpEnter when _moveFleet >= 0 && _waypoints.Count > 0: SendToLastWaypoint(); break;
            case Key.Escape: Escape(); break;
            case Key.Left when SectorViewOpen: StepSector(-1); break;
            case Key.Right when SectorViewOpen: StepSector(1); break;
            case Key.Home: _view.ResetView(); break;
            case Key.H when !cmd: GoToCapital(k.ShiftPressed ? S.Enemy : S.Player); break;   // the HQ buttons' job (pick 10)
            case Key.Equal: case Key.Plus: case Key.KpAdd: _view.ZoomCentre(1.25f); break;
            case Key.Minus: case Key.KpSubtract: _view.ZoomCentre(1f / 1.25f); break;
            case Key.Key1: SetSpeed(0); break;
            case Key.Key2: SetSpeed(1); break;
            case Key.Key3: SetSpeed(2); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Esc closes the topmost thing: a dialog, the menu, the search, a move being planned, the planner, the sector window, the window,
    /// then the selection.</summary>
    void Escape()
    {
        if (_victoryPanel.Visible) return;
        if (_menuPopup.Visible) { ToggleMenu(); return; }
        if (CloseTopModal()) return;
        if (_searchResults.Visible) { CloseSearch(); return; }
        if (_layersCard.Visible) { ToggleLayers(); return; }
        if (ChaseOpen && !InMoveMode) { DeclineChase(); return; }   // "Let them go", as the button says
        if (InMoveMode && !_mgLayer.Visible) { CancelMove(); return; }   // the windows stepped aside for a fleet's move: Esc cancels it, as its banner says
        if (_pickMission) { CancelMove(); PlanChanged(); return; }   // a mission's target pick: Esc cancels the pick, the Mission window stays
        if (ClearPicks()) return;   // Escape first lets picked units go, then closes windows
        if (ClearMapPicks()) return;   // then the fleets picked on the map
        if (CloseTopMgmt()) return;
        if (SectorViewOpen) { CloseSectorView(); return; }
        if (InMoveMode) { CancelMove(); return; }
        if (_plan != null) { ClosePlanner(); return; }
        if (_drawer.Visible) { CloseDrawer(); return; }
        if (_view.SelectedFleet >= 0 || _view.Selected >= 0) { _view.SelectedFleet = -1; _view.Select(-1); return; }
    }
}
