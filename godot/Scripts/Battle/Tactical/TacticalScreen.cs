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
        // the test mode's damage choice (Admiral: 100 / 70 / 50 so Paul can feel it); none = the data's DEFAULT
        _p = Setup.DamagePercent is int dp and > 0 ? TacticalBoot.Params with { TacticalDamagePercent = dp } : TacticalBoot.Params;
        Setup ??= BattleTestSetup.Last;
        _you = Setup.YouSide;
        _eyes = _you ?? Side.Hand;
        _fogOff = !Setup.Fog || (_you == null && !Setup.Fog);
        _speed = Setup.Speed <= 0 ? 1f : Setup.Speed;
        Pitch = PitchOverride ?? (Setup.Pitch is >= 20 and <= 89 ? Setup.Pitch : 55f);

        _world = new Node3D { Name = "BattleWorld" };
        AddChild(_world);
        var env = new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("06070a") } };
        _world.AddChild(env);
        _cam = new Camera3D { Fov = 40, Near = 5, Far = 400000, Current = true };
        _world.AddChild(_cam);

        _b = TacticalBattle.Create(Setup.ToCore(), _data, _p);
        BuildField();
        BuildUnits();
        BuildHud();
        BuildAudio();
        BuildOverlay();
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
        PlaceUnits(frac);
        EffectsProcess(dt * (_paused ? 0 : _speed));
        AudioProcess(dt, _paused || _ended ? 0 : dt * _speed);
        DrawDynamic();
        _overlay.QueueRedraw();
        HudProcess(dt);
        Script?.Process(dt);
    }

    /// <summary>After each engine tick: read the view and the events.</summary>
    void AfterTick()
    {
        RefreshView();
        foreach (var e in _b.DrainEvents(_fogOff ? null : _eyes)) OnEvent(e);
        if (_b.Phase == Phase.Ended && !_ended) { _ended = true; WriteLog(); ShowReport(); }
    }

    void RefreshView()
    {
        _view = ReadView();
        SyncUnits();
        FieldFromView();
        _viewDirty = true;
    }

    bool _viewDirty;

    // ---------------------------------------------------------------- what the screen knows about a unit (from the view only)

    IEnumerable<UnitView> AllUnits => _view.Own.Concat(_view.Enemies);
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
            case Salvo s: OnSalvo(s); SoundSalvo(s); break;
            case Damage d: OnDamage(d); SoundDamage(d); break;
            case UnitDestroyed d:
                SoundDestroyed(d.Unit);
                OnDestroyed(d.Unit);
                Feed($"{NameOf(d.Unit)} destroyed.", IsYours(d.Unit) ? TacticalLook.Danger : Ui.Good);
                break;
            case OrderRejected r:
                PlayUi("ui-refused", -8);
                Feed($"Order refused{(_orderWords.TryGetValue(r.Seq, out var w) ? $" ({w})" : "")}: {TacticalLook.RejectWords(r.Reason)}.", TacticalLook.Danger);
                break;
            case CannotHurtYet c:
                Feed($"{NameOf(c.Unit)} cannot hurt {NameOf(c.Target)} yet: no gun of it gets through. It closes to range and holds fire.", TacticalLook.Warn);
                break;
            case CannotTurn c: Feed($"{NameOf(c.Unit)} cannot turn: the facing you gave is dropped, the move stands.", TacticalLook.Warn); break;
            case PathBlocked p: if (IsYours(p.Unit)) Feed($"{NameOf(p.Unit)} is blocked and looks for another way.", Ui.Text3); break;
            case TargetLost t: if (IsYours(t.Unit)) Feed($"{NameOf(t.Unit)} lost its target.", Ui.Text3); break;
            case EnemySighted s: SoundSighted(); if (!_fogOff) Feed($"Enemy sighted: {NameOf(s.Unit)}.", TacticalLook.Enemy); break;
            case RetreatStarted r: Feed($"{NameOf(r.Unit)} heads for the edge to jump out.", Ui.Text2); break;
            case CountdownStarted c: Feed($"{NameOf(c.Unit)} at the edge: jump in {_p.JumpTicks / 10} s.", Ui.Text2); break;
            case UnitRetreated r: SoundJump(r.Unit); OnLeft(r.Unit); Feed($"{NameOf(r.Unit)} jumped out.", Ui.Text2); break;
            case ForcedOut f: SoundJump(f.Unit); OnLeft(f.Unit); Feed($"{NameOf(f.Unit)} was pushed off the field by the closing field.", TacticalLook.Warn); break;
            case ClosingWarning c: if (Blue(c.Side)) PlayUi("alarm-closing", -6); Feed($"{(Blue(c.Side) ? "Your" : "The enemy's")} edge of the field starts closing in {c.TicksLeft / 10} s: {(Blue(c.Side) ? "attack, or be pushed out" : "they must attack")}.", TacticalLook.Warn); break;
            case RowClosed c: if (Blue(c.Side)) PlayUi("alarm-closing", -12); Feed($"A row of {(Blue(c.Side) ? "your" : "the enemy's")} edge closed.", TacticalLook.Warn); break;
            case FlagshipChanged f: if (f.To >= 0) Feed($"Flagship of {TacticalLook.SideName(f.Side)}: {NameOf(f.To)}.", Ui.Text2); break;
            case HidingEnded:
                PlayUi("alarm-sighted", -4);
                Feed("No more hiding: every ship on the field is in sight of both sides until the end.", TacticalLook.Warn);
                break;
            case BattleEnded: break;
        }
    }

    bool IsYours(int id) => Unit(id) is UnitView u ? Blue(u.Side) : _lastSide.TryGetValue(id, out var s) && Blue(s);
    readonly Dictionary<int, Side> _lastSide = new();

    // ---------------------------------------------------------------- orders in (the only way the screen changes the battle)

    /// <summary>Sends an order for the side you command. Returns the sequence number, or -1 when you command nobody.</summary>
    long Send(TacticalOrder o, string words)
    {
        if (_you is not Side y) { Feed("You are watching: the computer admirals give the orders.", Ui.Text3); return -1; }
        long seq = _b.Submit(y, o);
        _orderWords[seq] = words;
        SoundOrder(o);
        // during deployment orders apply at once: show it now
        if (_b.Phase == Phase.Deployment) AfterTick();
        return seq;
    }
}
