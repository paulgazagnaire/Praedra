using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;
using UnitDestroyed = Praedra.Core.TacticalBattle.UnitDestroyed;
using BattleEnded = Praedra.Core.TacticalBattle.BattleEnded;

namespace PraedraViewer.Battle;

/// <summary>
/// The played space battle on screen (tactical battle, step 2: the battle test mode). It draws what the engine's side view says and sends
/// the player's orders; it never decides a rule (m7-battle-tactical §18.6): paths, ranges, sight and results all come from
/// <see cref="TacticalBattle"/>. The engine moves in 100 ms ticks; the screen calls Step() 10 times a real second at 1x, never while paused,
/// and draws each unit between its last two ticks so motion is smooth.
///
/// Parts: this file (start, the tick loop, the view), .Camera (the fixed slant camera), .Field (grid, debris, zones, outlines),
/// .Units (models, side markers, shots), .Input (selecting and ordering), .Hud (top bar, roster, unit panel, messages, report).
/// </summary>
public partial class TacticalScreen : Control
{
    /// <summary>Leave the battle for the setup screen.</summary>
    public event Action Leave;
    /// <summary>Fight the same battle again (same setup and seeds).</summary>
    public event Action<BattleTestSetup> Again;

    public BattleTestSetup Setup;
    /// <summary>Command-line runs: a script that drives the screen (see TacticalScript), or null.</summary>
    public TacticalScript Script;

    TacticalBattle _b;
    TacticalData _data;
    TacticalParams _p;
    /// <summary>The side you command (null: you watch two computer admirals).</summary>
    Side? _you;
    /// <summary>The side whose eyes the screen uses and whose units are blue.</summary>
    Side _eyes;
    bool _fogOff;
    SideView _view;
    bool _paused;
    float _speed = 1f;
    double _acc;
    bool _ended;

    Node3D _world;
    Camera3D _cam;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop; // the battle picture takes the mouse (see _GuiInput)
        _data = TacticalBoot.Data;
        Setup ??= BattleTestSetup.Last;
        // the test mode's damage choice (Admiral: 100 / 70 / 50 so Paul can feel it); none = the data's DEFAULT
        _p = Setup.DamagePercent is int dp and > 0 ? TacticalBoot.Params with { TacticalDamagePercent = dp } : TacticalBoot.Params;
        // the specials script makes every special happen with both sides passive: no closing field, or it would push them all out first
        if (Script?.Kind == "specials") _p = _p with { ClosingField = false };
        _you = Setup.YouSide;
        _eyes = _you ?? Side.Hand;
        _fogOff = !Setup.Fog || (_you == null && !Setup.Fog);
        _speed = Setup.Speed <= 0 ? 1f : Setup.Speed;
        Pitch = PitchOverride ?? (Setup.Pitch is >= 20 and <= 89 ? Setup.Pitch : 55f);

        _world = new Node3D { Name = "BattleWorld" };
        AddChild(_world);
        var env = new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("06070a") } };
        _world.AddChild(env);
        BuildBackdrop(env.Environment);
        _cam = new Camera3D { Fov = 40, Near = 5, Far = 400000, Current = true };
        _world.AddChild(_cam);

        _b = TacticalBattle.Create(Setup.ToCore(), _data, _p);
        BuildField();
        BuildUnits();
        BuildHud();
        BuildAudio();
        BuildOverlay();
        BuildSpecials();
        RefreshView();
        CameraStart();
        BattleTestSetup.Last = Setup;
        // Nobody to place: start at once. You defend: deployment, you place your ships and press Begin (m7-battle-tactical §9.5).
        if (_b.Phase == Phase.Deployment && !(_you is Side y && Setup.OwnerSide == y)) BeginBattle();
        else if (_b.Phase == Phase.Deployment) { _paused = true; Feed("Deployment: you defend. Pick a ship, right-click a tile in the blue zone to place it (drag to face it). Press Begin when ready.", Ui.Warn); }
        Script?.Attach(this);
    }

    public override void _ExitTree()
    {
        TacticalLook.ResetCursor();
        if (!_ended && _b != null && _b.Tick > 0) WriteLog();
    }

    static string OrderText(TacticalOrder o)
    {
        string u = "[" + string.Join(",", o.Units) + "]";
        return o switch
        {
            MoveOrder m => $"Move {u} to {string.Join(" ", m.Waypoints)} facing {m.Facing} append {m.Append}",
            AttackOrder a => $"Attack {u} target {a.Target}",
            SetBehaviourOrder b => $"Behaviour {u} {b.Behaviour}",
            PlaceOrder p => $"Place {p.Unit} at {p.Anchor} facing {p.Facing}",
            _ => $"{o.GetType().Name} {u}",
        };
    }

    /// <summary>The battle's record in user://battle-logs/: the setup, every order with its tick (all a replay needs, m7-battle-tactical §11.1)
    /// and the result, so an odd battle can be handed to the rules lead as it happened.</summary>
    void WriteLog()
    {
        try
        {
            string dir = ProjectSettings.GlobalizePath("user://battle-logs");
            System.IO.Directory.CreateDirectory(dir);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# Praedra battle test mode: one battle");
            sb.AppendLine(System.Text.Json.JsonSerializer.Serialize(Setup));
            sb.AppendLine($"field {_b.D} tiles, tick {_b.Tick}, phase {_b.Phase}, hash {_b.StateHash():X16}");
            foreach (var (tick, side, order) in _b.OrderLog) sb.AppendLine($"{tick}\t{side}\t{OrderText(order)}");
            if (_b.Result is TacticalResult r) sb.AppendLine($"result: Hand {r.Summary.HandOutcome}, Collective {r.Summary.CollectiveOutcome}, {r.Ticks} ticks, hash {r.Hash:X16}");
            string file = System.IO.Path.Combine(dir, $"battle-{DateTime.Now:yyyy-MM-dd-HHmmss}.txt");
            System.IO.File.WriteAllText(file, sb.ToString());
            Script?.Log($"battle log {file}");
        }
        catch (Exception e) { GD.PrintErr("battle log: " + e.Message); }
    }

    void BeginBattle()
    {
        _b.Begin();
        _paused = false;
        AfterTick();
        UpdateHud();
    }

    /// <summary>The engine side whose view the screen reads: yours, or everything when fog is off (the observer view, never given to an admiral).</summary>
    SideView ReadView() => _fogOff ? _b.ObserverView() : _b.View(_eyes);

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!_paused && !_ended && _b.Phase == Phase.Running)
        {
            _acc += delta * 10 * _speed; // 10 ticks a second at 1x (m7-battle-tactical §18.1)
            int steps = 0;
            while (_acc >= 1 && steps < 40 && _b.Phase == Phase.Running)
            {
                _acc -= 1;
                SnapshotPrev();
                _b.Step();
                AfterTick();
                steps++;
            }
            if (steps == 40) _acc = 0;
        }
        float frac = _paused || _b.Phase != Phase.Running ? 1f : (float)Math.Clamp(_acc, 0, 1);
        CameraProcess(dt);
        PlaceUnits(frac, _paused || _ended || _b.Phase != Phase.Running ? 0 : dt * _speed);
        EffectsProcess(dt * (_paused ? 0 : _speed));
        DrivesProcess();
        SquadronsProcess();
        BackdropProcess(dt);
        AudioProcess(dt, _paused || _ended ? 0 : dt * _speed);
        DrawDynamic();
        long ringsAt = System.Diagnostics.Stopwatch.GetTimestamp(); DrawRings(); RingsMs = System.Diagnostics.Stopwatch.GetElapsedTime(ringsAt).TotalMilliseconds;
        DrawSpecials();
        _overlay.QueueRedraw();
        HudProcess(dt);
        EndingProcess(dt);
        Script?.Process(dt);
    }

    /// <summary>After each engine tick: read the view and the events.</summary>
    void AfterTick()
    {
        if (_b.Phase != Phase.Deployment) _ordered.Clear(); // the engine has taken the orders given while paused: its view shows them now
        RefreshView();
        foreach (var e in _b.DrainEvents(_fogOff ? null : _eyes)) { if (e.Tick < _view.Tick - 1) StaleEvents++; OnEvent(e); } // a tick's events carry the tick before the view's (Tick++ ends Step)
        UnderFireTick();
        FlushSquadronLines();
        if (_b.Phase == Phase.Ended && !_ended) BeginEnding(); // the ending banner, then the report (Admiral on #610)
    }

    /// <summary>For the scripts: events read after their own tick (an old backlog told again). Must stay 0.</summary>
    internal int StaleEvents;

    /// <summary>Fog on or off (test mode): the screen reads the other reader from now on. Its backlog is everything up to now, which the
    /// screen has already told (or kept hidden) through the old reader: dropped, so turning the fog off never tells the whole battle again
    /// (found on the squadron fold, Ponytail on #631). rule: m7-battle-tactical §18.4</summary>
    void ToggleFog()
    {
        _fogOff = !_fogOff;
        _b.DrainEvents(_fogOff ? null : _eyes);
        RefreshView();
        UpdateHud();
    }

    void RefreshView()
    {
        _view = ReadView();
        // the view's own units include the squadrons in their hangars (m7-battle-tactical §18.2): they are not on the field, so nothing
        // draws, outlines or picks them; the carrier's panel lists them
        _own = _view.Own.Where(u => !u.Docked).ToList();
        // kept after the squadron leaves the view, so the event of its going (after this refresh) still knows it was aboard
        foreach (var u in _view.Own.OrderBy(u => u.Id))
            if (u.Docked) { NameNew(u); _lastSide[u.Id] = u.Side; _aboard.Add(u.Id); }
            else _aboard.Remove(u.Id);
        SyncUnits();
        FieldFromView();
        FightTrack();
        _viewDirty = true;
    }

    bool _viewDirty;

    // ---------------------------------------------------------------- what the screen knows about a unit (from the view only)

    /// <summary>Your units on the field (the view's own units without the docked squadrons).</summary>
    List<UnitView> _own = new();
    /// <summary>Squadrons in a hangar at the last view: one that "jumps out" left aboard its carrier.</summary>
    readonly HashSet<int> _aboard = new();
    IEnumerable<UnitView> AllUnits => _own.Concat(_view.Enemies);
    bool Mine(UnitView u) => _you is Side y && u.Side == y;
    bool Blue(Side s) => s == _eyes;
    Color SideColor(Side s) => Blue(s) ? TacticalLook.You : TacticalLook.Enemy;
    UnitView Unit(int id) => _view.Own.FirstOrDefault(u => u.Id == id) ?? _view.Enemies.FirstOrDefault(u => u.Id == id);
    MarkerView Marker(int id) => _view.Markers.FirstOrDefault(m => m.Id == id);
    TClass Class(string name) => _data.TryClass(name, out var c) ? c : null;

    /// <summary>A unit's name on screen: its class, with a number when its side has several of it ("Mandate 2"). Numbers are given the first
    /// time a unit is seen and kept, so a ship keeps its name after it is destroyed or lost from sight.</summary>
    string NameOf(int id)
    {
        if (_names.TryGetValue(id, out var n)) return n;
        return Marker(id)?.ClassName ?? (id < 0 ? "an unseen ship" : "a ship");
    }

    readonly Dictionary<int, string> _names = new();
    readonly Dictionary<(Side, string), int> _nameCount = new();

    void NameNew(UnitView u)
    {
        if (_names.ContainsKey(u.Id)) return;
        // your own side is known whole from the start: number by id. The enemy in the order you meet them, and only from what you have met:
        // the first Rake you see is "Rake", the second "Rake 2" (a number from the setup would tell you their fleet through the fog).
        _nameCount.TryGetValue((u.Side, u.ClassName), out int k);
        _nameCount[(u.Side, u.ClassName)] = ++k;
        bool knownWhole = _fogOff || Blue(u.Side);
        bool several = k > 1 || (knownWhole && _setupCount(u.Side, u.ClassName) > 1);
        _names[u.Id] = several ? $"{u.ClassName} {k}" : u.ClassName;
    }

    int _setupCount(Side s, string cls) => Setup.Count(s, cls);

    // ---------------------------------------------------------------- events out of the engine. rule: m7-battle-tactical §18.4

    readonly Dictionary<long, string> _orderWords = new();

    void OnEvent(TacticalEvent e)
    {
        switch (e)
        {
            case Salvo s: _salvoLog.Add((s.Shooter, s.Target, s.Guns, s.Hits)); UnderFireSalvo(s); OnSalvo(s); OnFireSeen(s); SoundSalvo(s); SoundSquadron(s); break;
            case Damage d: OnDamage(d); OnHitCounted(d); SoundDamage(d); break;
            case UnitDestroyed d:
                _killLog.Add((d.Tick, d.Unit, d.By));
                SoundDestroyed(d.Unit);
                OnDestroyed(d.Unit);
                // a hulk removed by the hulk rule: "dead in space" with no engines, else "out of the fight", as the report calls it (Admiral on #610, #630)
                if (IsSquadronUnit(d.Unit)) FeedSquadronLost(d.Unit); // a squadron never drawn folds too, by its class (Ponytail on #631)
                else Feed(d.By < 0 && d.Tick == _hulkTick ? $"{NameOf(d.Unit)} is {HulkFeedWords(d.Unit)}." : $"{NameOf(d.Unit)} destroyed.", IsYours(d.Unit) ? TacticalLook.Danger : Ui.Good, FeedRank.Loss);
                OnLossCounted(d.Unit);
                break;
            // the computer admirals' refused orders are theirs, not yours: not shown when you watch (Admiral, after the film strips)
            case OrderRejected when _you == null: break;
            case OrderRejected r when _toldRefused.Remove(r.Seq): break; // already refused when it was given, paused
            case OrderRejected r:
                PlayUi("ui-refused", -8);
                Feed($"Order refused{(_orderWords.TryGetValue(r.Seq, out var w) ? $" ({w})" : "")}: {TacticalLook.RejectWords(r.Reason)}.", TacticalLook.Danger);
                CursorNote($"Refused: {TacticalLook.RejectWords(r.Reason)}", TacticalLook.Danger);
                break;
            case CannotHurtYet c:
                Feed($"{NameOf(c.Unit)} cannot hurt {NameOf(c.Target)} yet: no gun of it gets through. It closes to range and holds fire.", TacticalLook.Warn, FeedRank.Notice);
                break;
            case CannotTurn c: Feed($"{NameOf(c.Unit)} cannot turn: the facing you gave is dropped, the move stands.", TacticalLook.Warn, FeedRank.Notice); break;
            case PathBlocked p: if (IsYours(p.Unit)) Feed($"{NameOf(p.Unit)} is blocked and looks for another way.", Ui.Text3, FeedRank.Notice); break;
            case TargetLost t: if (IsYours(t.Unit)) Feed($"{NameOf(t.Unit)} lost its target.", Ui.Text3, FeedRank.Notice); break;
            case EnemySighted s when FirstSighting(s.Unit): SoundSighted(); if (!_fogOff) Feed($"Enemy sighted: {NameOf(s.Unit)}.", TacticalLook.Enemy); break;
            case EnemySighted: break; // seen again after slipping out of sight: the marker shows it, the messages stay quiet
            case RetreatStarted r: Feed($"{NameOf(r.Unit)} heads for the edge to jump out.", Ui.Text2); break;
            case CountdownStarted c: Feed($"{NameOf(c.Unit)} at the edge: jump in {_p.JumpTicks / 10} s.", Ui.Text2); break;
            case UnitRetreated r when _aboard.Contains(r.Unit): Feed($"{NameOf(r.Unit)} left aboard its carrier.", Ui.Text3); break;
            case UnitRetreated r: SoundJump(r.Unit); OnLeft(r.Unit); OnGoneCounted(r.Unit); Feed($"{NameOf(r.Unit)} jumped out.", Ui.Text2); break;
            case ForcedOut f: SoundJump(f.Unit); OnLeft(f.Unit); OnGoneCounted(f.Unit); Feed($"{NameOf(f.Unit)} was pushed off the field by the closing field.", TacticalLook.Warn); break;
            case ClosingWarning c: if (Blue(c.Side)) PlayUi("alarm-closing", -6); Feed($"{(Blue(c.Side) ? "Your" : "The enemy's")} edge of the field starts closing in {c.TicksLeft / 10} s: {(Blue(c.Side) ? "attack, or be pushed out" : "they must attack")}.", TacticalLook.Warn); break;
            case RowClosed c: if (Blue(c.Side)) PlayUi("alarm-closing", -6); Feed($"A row of {(Blue(c.Side) ? "your" : "the enemy's")} edge closed.", TacticalLook.Warn); break;
            case FlagshipChanged f: if (f.To >= 0) Feed($"Flagship of {TacticalLook.SideName(f.Side)}: {NameOf(f.To)}.", Ui.Text2); break;
            case SquadronLaunched l:
                _launched[l.Carrier] = _launched.GetValueOrDefault(l.Carrier) + 1;
                break;
            case SquadronDocked k:
                _docked[k.Carrier] = _docked.GetValueOrDefault(k.Carrier) + 1;
                OnLeft(k.Squadron, quiet: true);
                break;
            case SquadronLost q:
                OnLeft(q.Squadron, quiet: true);
                FeedSquadronLost(q.Squadron); // folded with the side's other squadron losses (Admiral on #630); the report lists each
                OnLossCounted(q.Squadron);
                break;
            case DebrisFound f:
                // your ships came upon debris you did not know: it is on your map now (one line at most every 20 s)
                if (_view.Tick - _lastDebrisLine >= 200) { _lastDebrisLine = _view.Tick; Feed($"{NameOf(f.Unit)} found debris: it is on your map now.", Ui.Text3, FeedRank.Notice); }
                break;
            case HidingEnded:
                PlayUi("alarm-sighted", -4);
                Feed("No more hiding: every ship on the field is in sight of both sides until the end.", TacticalLook.Warn);
                break;
            // a capital ship with no way forward backs one hex astern at half speed (own side only). rule: m7-battle-tactical §18.3 (#596)
            case BackingOut bo: if (IsYours(bo.Unit)) { _backingOut[bo.Unit] = bo.Tick; Feed($"{NameOf(bo.Unit)} is backing out: no way forward, it backs one hex astern.", Ui.Text3, FeedRank.Notice); } break;
            // 30 s with nobody able to hurt anybody: the battle ends indecisive. rule: m7-battle-tactical §17.3 (#596)
            case NoFightLeft: Feed("Nobody can hurt anybody: the battle ends.", TacticalLook.Warn); break;
            case HulksLost h: _hulkTick = h.Tick; Feed(Blue(h.Side) ? "Your last ships can neither fight nor leave: they count as destroyed." : $"{Cap(TacticalLook.SideName(h.Side))}'s last ships can neither fight nor leave: they count as destroyed.", Blue(h.Side) ? TacticalLook.Danger : Ui.Good); break;
            case BattleEnded: break;
            default: OnSpecialEvent(e); break;
        }
    }

    readonly SortedDictionary<int, int> _launched = new(), _docked = new();
    int _lastDebrisLine = -1000;

    /// <summary>Launches and dockings of one tick, one line a carrier ("Mandate launched 4 squadrons"), not one a squadron.</summary>
    void FlushSquadronLines()
    {
        foreach (var (c, n) in _launched)
        {
            SoundLaunch(c);
            Feed($"{NameOf(c)} launched {n} squadron{(n == 1 ? "" : "s")}.", IsYours(c) ? Ui.Text2 : TacticalLook.Enemy);
        }
        foreach (var (c, n) in _docked)
            if (IsYours(c)) Feed($"{n} squadron{(n == 1 ? "" : "s")} docked on {NameOf(c)}: repairing.", Ui.Text2);
        _launched.Clear(); _docked.Clear();
    }

    bool IsYours(int id) => Unit(id) is UnitView u ? Blue(u.Side) : _lastSide.TryGetValue(id, out var s) && Blue(s);
    readonly Dictionary<int, Side> _lastSide = new();
    /// <summary>A ship the hulk rule removed: "dead in space" when its engines were out too, else "out of the fight" (it could still move;
    /// Admiral on #630). From the engine's end record of that ship.</summary>
    string HulkFeedWords(int id) => _b.Result?.Units.FirstOrDefault(x => x.Id == id) is UnitRecord r ? (HulkWords(r) == "Dead in space" ? "dead in space" : "out of the fight") : "out of the fight";

    static string HulkWords(UnitRecord r) => r.Hits.Count > 3 && r.Hits[3] >= 4 ? "Dead in space" : "Out of the fight";

    /// <summary>The tick the hulk rule ended the battle (its removals are "dead in space" or "out of the fight"), or -1.</summary>
    int _hulkTick = -1;

    // ---------------------------------------------------------------- orders in (the only way the screen changes the battle)

    /// <summary>Sends an order for the side you command. Returns the sequence number, or -1 when you command nobody.</summary>
    long Send(TacticalOrder o, string words)
    {
        if (_you is not Side y) { Feed("You are watching: the computer admirals give the orders.", Ui.Text3); return -1; }
        long seq = _b.Submit(y, o);
        _orderWords[seq] = words;
        SoundOrder(o);
        Ping(o);
        // paused: the engine takes it at its next step; show it now (Admiral, after the first-five film)
        if (_b.Phase == Phase.Running && _paused) OrderedWhilePaused(o, seq, words);
        // during deployment orders apply at once: show it now
        if (_b.Phase == Phase.Deployment) AfterTick();
        return seq;
    }
}
