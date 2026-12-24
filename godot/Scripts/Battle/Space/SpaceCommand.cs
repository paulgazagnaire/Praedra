using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The new space battle as the player fights it: the picture (SpaceScene), the battle beside it (SpaceHost), the camera (SpaceEye), and here the player: whom he has chosen, what he orders, what he sees before he orders it.
/// Everything it knows comes from <see cref="Rules.SpaceView"/> of the player's side; every answer about a way or a gun comes from the rules engine. Nothing here decides a rule.
/// </summary>
public partial class SpaceCommand : Control
{
    /// <summary>The set-up in space-scenes.csv, and the battle's dice.</summary>
    public string Setup = "first"; public ulong Seed = 1;
    /// <summary>A film or a check: the battle takes its steps between the pictures, each of them so many seconds after the last, so that it is the same every time.</summary>
    public float ByHand;
    /// <summary>With ByHand: so many seconds of the battle have been fought before the first picture, the player's side led by the rules engine's script.</summary>
    public float Fought;
    public event Action Leave;

    const int Side = 0; // the Hand
    SpaceScene _s; SpaceHost _host; SpaceLog _log; Rules.SpaceView _view; readonly SpaceEye _eye = new(); SpaceInk _ink, _over; Overlay _words;
    Task<(SpaceScene.Baked Baked, SpaceHost Host, SpaceLog Log)> _making; float _clock, _grey, _real; double _beat; // _clock: the moment of the battle that is drawn; _real: seconds of the player

    /// <summary>What is written over the field: names, seconds, numbers, the answer to a refused order.</summary>
    sealed partial class Overlay : Control { public Action<Overlay> Paint; public override void _Draw() => Paint?.Invoke(this); }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop; FocusMode = FocusModeEnum.All;
        string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"); bool byHand = ByHand > 0;
        _making = Task.Run(() =>
        {
            var rules = Rules.SpaceData.Load(data); var scene = Rules.SpaceScene.Load(System.IO.Path.Combine(data, "design"), Setup); var host = new SpaceHost(Rules.SpaceBattle.Create(scene, rules, Seed, false, true), Side, new Rules.SimpleEnemy(1 - Side), byHand);
            Rules.SpaceMath.Direction(1, 2); // its tables take a third of a second: not in the first picture
            var log = SpaceLog.Start(scene, rules, host.First); foreach (var c in rules.Names.Intersect(log.Ships.Select(s => s.Class))) SpaceOutline.Prepare(SpaceShips.Get(c)); return (SpaceScene.BakeAway(log).Result, host, log);
        });
    }

    void Begin()
    {
        (var baked, _host, _log) = _making.Result; _view = _host.First; AddChild(_s = new SpaceScene()); _s.Build(baked); _s.Set(new SpaceParts(6)); _s.AddChild(_ink = new SpaceInk(false)); _s.AddChild(_over = new SpaceInk(true));
        AddChild(_words = new Overlay { MouseFilter = MouseFilterEnum.Ignore, Paint = Write }); _words.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        for (int i = 0; i < _log.Ships.Length; i++) _s.Ships[i].Flight.Guess(_log.Ahead(i, _view));
        if (ByHand > 0 && Fought > 0) { var lead = new Rules.SimpleEnemy(Side); _host.Paused = false; while (_view.Tick * SpaceLog.Tenth < Fought) { foreach (var o in lead.Think(_view)) _host.Give(o); _host.Work(true); Take(); } _host.Paused = true; _clock = _s.Now = Fought; _begun = true; }
        // it opens on ten kilometres with the player's own ships in the lower third (check C2)
        _s.Turn = 0; _eye.Whole = _s.WholeView(); var own = _s.Ships.Where(s => s.You).Select(s => s.Flight.Place(_clock)).ToArray(); var mid = own.Aggregate(Vector3.Zero, (a, b) => a + b) / own.Length; _eye.Set(mid + Vector3.Forward * 1000, SpaceEye.Fighting, 0);
        // whatever was needed only to build the scene goes now, in the last picture of the loading screen; during the battle the clean-ups of memory happen beside it and in small pieces
        GC.Collect(); _latency = System.Runtime.GCSettings.LatencyMode; System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        foreach (var c in Enum.GetValues<TacticalLook.Cursor>()) TacticalLook.CursorTexture(c); Choose([FirstShip()]); Panels(); GrabFocus();
    }
    int FirstShip() => _view.Ships.Where(s => s.Side == Side).OrderByDescending(s => s.Class.LengthMm).First().Id;

    public bool Ready => _s != null;
    public SpaceScene Scene => _s; public SpaceEye Eye => _eye; public SpaceHost Host => _host; public Rules.SpaceView View => _view; public float Clock => _clock;
    public bool Paused => _host.Paused;
    /// <summary>For the checks: what the player's screen did for the last picture (milliseconds on the main thread, drawing not counted), and how many rings stand on the field.</summary>
    public double LastPicture { get; private set; } public int Rings => _rings.Count;

    public override void _Process(double delta)
    {
        if (_s == null) { if (!_making.IsCompleted) { QueueRedraw(); return; } Begin(); }
        float dt = ByHand > 0 ? ByHand : Math.Min(0.1f, (float)delta); _real += dt;
        if (_host.Broken != null) throw new InvalidOperationException("the battle's own thread broke: " + _host.Broken.Message, _host.Broken);
        double began = _host.Seconds; _swept = GC.GetTotalPauseDuration(); Cost(0); Run(dt); Cost(1); Grey(dt); Fingers(dt); _eye.Whole = _s.WholeView(); _eye.Step(dt); _s.Look = _eye.Look; _s.Across = _eye.Across; _s.Turn = _eye.Turn; _s.Advance(_clock - _s.Now, false, dt); Cost(2);
        Pointing(dt); Cost(3); Ask(); Cost(4); DrawOrders(); Cost(5); Lists(); _words.QueueRedraw(); Cost(6); LastPicture = (_host.Seconds - began) * 1000; if (LastPicture > 5) { Slowest.Add((LastPicture, _real, string.Join(" ", _now.Select(n => n.ToString("0"))) + $", memory {(GC.GetTotalPauseDuration() - _swept).TotalMilliseconds:0}{Swept()}")); if (Slowest.Count > 40) Slowest.Remove(Slowest.Min()); }
    }

    /// <summary>What a picture costs on the main thread, in milliseconds: the battle's news, the scene, the pointer, the question, the lines, the lists; on average and at most.</summary>
    public string Costs => string.Join(", ", new[] { "news", "scene", "pointer", "question", "lines", "lists" }.Select((n, i) => $"{n} {_sum[i] / Math.Max(1, _many):0.0} ({_most[i]:0.0})")) + $"; longest step {_host.LongestStep:0} ms, longest answer {_host.LongestAnswer:0} ms";
    readonly double[] _sum = new double[6], _most = new double[6], _now = new double[6]; int _many; double _mark;
    /// <summary>The pictures that took longest: when, how long, and which part of the work it was.</summary>
    public readonly List<(double Took, float At, string Of)> Slowest = new(); TimeSpan _swept;
    static string Swept() { var m = GC.GetGCMemoryInfo(GCKind.Any); return $" ms, generation {m.Generation}{(m.Concurrent ? " beside" : "")}{(m.Compacted ? " compacted" : "")}, kept {m.PromotedBytes >> 20} of {m.HeapSizeBytes >> 20} MB"; }
    void Cost(int stage) { if (stage > 0) _now[stage - 1] = _host.Seconds * 1000 - _mark; double now = _host.Seconds * 1000; if (stage == 0) _many++; else { _sum[stage - 1] += now - _mark; _most[stage - 1] = Math.Max(_most[stage - 1], now - _mark); } _mark = now; }

    // ---------------------------------------------------------------- the battle

    /// <summary>Takes in what has happened, and moves the moment that is drawn. It runs smoothly by itself and is only led by the battle's clock: a tick that comes late is no jerk, because every ship goes on along its way meanwhile.</summary>
    void Run(float dt)
    {
        if (ByHand > 0)
        {
            _host.Work(false); if (!_host.Paused) { _clock += dt; while (_view.Tick * SpaceLog.Tenth <= _clock - SpaceLog.Tenth + 1e-4f && _view.Result == null) { _host.Work(true); Take(); } } Take(); return;
        }
        Take(); float edge = _view.Tick * SpaceLog.Tenth, goal = _host.Paused ? edge : edge + (float)(_host.Seconds - _beat) * _host.Speed - 0.03f;
        if (_host.Paused) { _clock = _clock > edge ? _clock : Math.Min(edge, _clock + dt * _host.Speed); return; }
        _clock += dt * _host.Speed; float off = goal - _clock; _clock = Math.Abs(off) > 0.25f ? Math.Max(_clock, goal) : _clock + Math.Max(off * Math.Min(1, dt * 3), -dt * _host.Speed * 0.5f); // never backwards
    }

    void Take()
    {
        while (_host.Next(out var tock))
        {
            _log.Add(tock.View, tock.Events); _view = tock.View; _beat = tock.At; for (int i = 0; i < _log.Ships.Length; i++) _s.Ships[i].Flight.Grow(_log.Rows[i][^1], _log.Ahead(i, _view)); _s.Grow(); Happened(tock.Events);
        }
        while (_host.Taken(out var way)) Took(way);
    }

    void Happened(IReadOnlyList<Rules.SpaceEvent> events)
    {
        foreach (int i in _given.Where(g => g.Value < _view.Tick).Select(g => g.Key).ToArray()) { _given.Remove(i); _newest.Remove(i); }
        _chosen.RemoveAll(i => _view.Ship(i) == null);
        foreach (var e in events) switch (e)
            {
                case Rules.OrderRefused r when r.Order.Ship >= 0: _held.Remove(r.Order.Ship); Refuse(Why(r.Why), Vector2.Inf); break;
                // the ship flies its old way until the new one is laid out: until then the way in the battle's view is not the way of its order, and an old way is never shown
                case Rules.OrderTaken t when t.Order.Kind is not Rules.SpaceOrderKind.Behaviour: if (t.Order.Kind == Rules.SpaceOrderKind.Stop) _awaits.Remove(t.Order.Ship); else _awaits.Add(t.Order.Ship); break;
                case Rules.TurnLanded { Hits: > 0, Target: >= 0 } h: _hit[h.Target] = h.Tick; break;
                case Rules.PlanMade p: _awaits.Remove(p.Ship); if (!_newest.ContainsKey(p.Ship)) _held.Remove(p.Ship); break;
            }
        foreach (int i in _awaits.Where(i => _view.Ship(i)?.Order == null).ToArray()) { _awaits.Remove(i); if (!_newest.ContainsKey(i)) _held.Remove(i); }
    }

    /// <summary>The order view (check O3): the picture turns grey while the battle stands still, within 0.3 seconds.</summary>
    void Grey(float dt)
    {
        _grey = Mathf.MoveToward(_grey, _host.Paused ? 1 : 0, dt / 0.3f); _s.Calm = Mathf.SmoothStep(0, 1, _grey); _s.Field.Dim = 1 - _s.Calm; RenderingServer.GlobalShaderParameterSet("space_grey", _s.Calm);
    }

    public void TogglePause() { _host.Paused = !_host.Paused; _begun = true; }
    bool _begun; // the first line of help goes with the first start

    System.Runtime.GCLatencyMode? _latency;
    public override void _ExitTree() { if (_latency is { } mode) System.Runtime.GCSettings.LatencyMode = mode; _host?.Dispose(); RenderingServer.GlobalShaderParameterSet("space_grey", 0f); TacticalLook.ResetCursor(); }

    public override void _Draw() { if (_s == null) { DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black); DrawString(Ui.Operator, Size / 2 + new Vector2(-90, 0), "Making the battle ready" + new string('.', 1 + (int)(Time.GetTicksMsec() / 400 % 3)), HorizontalAlignment.Left, -1, 16, Look.Text); } }
}
