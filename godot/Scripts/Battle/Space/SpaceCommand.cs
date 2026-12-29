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
    /// <summary>The set-up in space-scenes.csv, the battle's dice, and the number of the start: 0 is the one in the file, with every other number the ships stand a little elsewhere (65-first-fight-without-fighters, C5).</summary>
    public string Setup = "first"; public ulong Seed = 1, Start;
    /// <summary>The battle as it was put together on the page before it (SpaceBefore): its place, fleets, sides and enemy count then, and <see cref="Setup"/> is only what its record is called.</summary>
    public SpaceChoice Choice;
    /// <summary>The system one fights at when nobody has chosen one on the page (films and checks); null: just the place.</summary>
    public string FoughtAt;
    /// <summary>For films and checks: these ships of the Hand and of the Collective wait in the Deep. rule: m7-space-battle §32</summary>
    public (Rules.SpaceFleet Hand, Rules.SpaceFleet Collective) More;
    /// <summary>A film or a check: the battle takes its steps between the pictures, each of them so many seconds after the last, so that it is the same every time.</summary>
    public float ByHand;
    /// <summary>With ByHand: so many seconds the picture runs ahead of what the battle has told it. In the running game it does, by up to 0.15 s, and what is guessed there and then turns out otherwise is a jump that no other film shows.</summary>
    public float RunsAhead;
    /// <summary>With ByHand: so many seconds of the battle have been fought before the first picture, the player's side led by the rules engine's script.</summary>
    public float Fought;
    /// <summary>With ByHand: the script goes on leading the player's side after that. For films and checks of a battle that nobody plays.</summary>
    public bool Led; /// <summary>The player's side holds its fire and does nothing: a battle that is lost.</summary>
    public bool Idle; /// <summary>Who leads the enemy; null: whoever the rules engine sends in this set-up. For checks and films.</summary>
    public Rules.ISpaceCommander Against; /// <summary>Who leads the player's side in a check; null: the simple enemy.</summary>
    public Rules.ISpaceCommander Leader; void Script() { if (Idle) { foreach (var s in Own().Where(s => s.Behaviour != Rules.SpaceBehaviour.Passive)) _host.Give(Rules.SpaceOrder.Behave(s.Id, Rules.SpaceBehaviour.Passive)); return; } if (_view.Tick > 0) foreach (var o in (Leader ??= new Rules.SimpleEnemy(Side)).Think(_view)) _host.Give(o); /* from the first step on, as in the runner: the same battle as sim space run --starts fixed */ }
    /// <summary>What the player chose on the card at the end or behind the question mark.</summary>
    public event Action Leave, Again, Another;

    /// <summary>Whom the player leads: 0 the Hand, 1 the Collective.</summary>
    public int Side { get => Choice?.Side ?? _leads; set => _leads = value; } int _leads; const float BarHigh = 118; // the buttons and the line over them, points
    SpaceScreen _screen; SpaceScene _s; SpaceHost _host; SpaceLog _log; Rules.SpaceView _view; readonly SpaceEye _eye = new(); SpaceInk _ink, _over; Overlay _words;
    Task<(SpaceScene.Baked Baked, SpaceHost Host, SpaceLog Log)> _making; Func<Task<(SpaceScene.Baked Baked, SpaceHost Host, SpaceLog Log)>> _make; int _shader; float _clock, _grey, _real; double _beat; // _clock: the moment of the battle that is drawn; _real: seconds of the player

    /// <summary>What is written over the field: names, seconds, numbers, the answer to a refused order.</summary>
    sealed partial class Overlay : Control { public Action<Overlay> Paint; public override void _Draw() => Paint?.Invoke(this); }

    /// <summary>For the checks: what is set on every battle before it begins.</summary>
    public static Action<SpaceCommand> Before;
    /// <summary>A fight that is started by its name alone (--space-battle NAME, and a check with own=1) is led from the side the list gives the player: three of the fourteen are the Collective's, and from the other side one sees them from behind the enemy.</summary>
    public static bool AsListed;

    public override void _Ready()
    {
        if (_aheadOf == null || _aheadOf != ((object)Campaign?.Force ?? Choice)) CallOff(); /* no other place is built any more */ int ahead = _ahead; if (AsListed && Choice == null && Campaign == null && Chase == null && Filmed == null && Rules.SpaceFight.All(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data", "design")).FirstOrDefault(f => f.Id == Setup) is { } listed) Side = listed.Side; if (Filmed == null) Before?.Invoke(this); SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop; FocusMode = FocusModeEnum.All;
        string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"); bool byHand = ByHand > 0; string file = byHand || Filmed != null ? null : Written ?? SpaceRecords.New(Setup);
        _make = () => Task.Run(() => SpaceWork.Works(() =>
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); var said = "The battle itself ready after"; void Say(string what) { said += $" {what} {clock.ElapsedMilliseconds}"; SpaceWork.GoesOn(); } string design = System.IO.Path.Combine(data, "design"); Leaders(data); _called = Rules.SpaceRollCall.Load(design, Choice?.Fight ?? Setup); var rules = FoughtWith ?? Campaign?.Data ?? Rules.SpaceData.Load(data); var screen = _screen = SpaceScreen.Load(design); Say("rules"); var film = Filmed == null ? null : new SpaceRerun(Filmed, design, rules); var begun = film?.Begin() ?? Resumes?.Begin(design, rules, false, true); var scene = begun?.Scene ?? Campaign?.Scene ?? Chase?.Scene ?? Choice?.Scene(design, rules, Start) ?? SpaceGroundFile.Scene(design, Setup, rules).Start(Start, rules); if (begun == null && Campaign == null) for (int side = 0; side < 2; side++) if ((side == 0 ? More.Hand : More.Collective) is { } more) scene = scene.WithReserve(side, more.Ships, rules); if (begun == null && !Watching) scene = scene with { Person = Side }; Say("scene"); var host = new SpaceHost(begun ?? Campaign?.Battle(events: true, person: Watching ? -1 : Side) ?? Rules.SpaceBattle.Create(scene, rules, Seed, false, true), Side, film == null ? Leads(scene) : null, byHand || film != null, Watching, Resumes == null ? null : after => Resumes.Again(design, rules, false, true, after)) { Keeps = file, Chase = Chase, Mine = Watching && film == null ? Other(scene) : null, Rerun = film }; film?.Start(); Say("host");
            Rules.SpaceMath.Direction(1, 2); // its tables take a third of a second: not in the first picture
            SpaceLog log; lock (OneStart) log = SpaceLog.Start(scene, rules, host.First, screen, Side); log.Home = Chase == null ? Choice?.Over ?? FoughtAt : null; foreach (var c in rules.Names.Intersect(log.Ships.Select(s => s.Class))) SpaceOutline.Prepare(SpaceShips.Get(c)); Say("ships"); var baked = SpaceScene.BakeAway(log).Result; if (ahead == System.Threading.Volatile.Read(ref _ahead)) CallOff(); /* whatever still waits for its turn would only take the battle's time; but not what a page opened since then builds */ Say("place"); SpaceShips.Prepare(log.Ships.Select(s => SpaceShips.Get(s.Class))); Plans(log.Ships.Where(s => s.Hand).Select(s => s.Class)); Say("plans"); GD.Print(said + " ms"); return (baked, host, log);
        }));
    }

    IEnumerator<string> _raising; float _part; Control _loading; bool _ready;
    /// <summary>The battle's scene, one piece between two pictures, so that the loading picture never stands still (order 38, part 3).</summary>
    IEnumerable<string> Begin()
    {
        (var baked, _host, _log) = _making.Result; _view = _host.First; AddChild(_sounds = SpaceSounds.Load(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data", "design"))); AddChild(_s = new SpaceScene { Visible = false, StandsLit = _screen.StandsLitPercent / 100f }); MoveChild(_s, 0); foreach (string p in _s.Raise(baked, new SpaceParts(6))) yield return p; yield return "what is on"; _s.AddChild(_ink = new SpaceInk(false)); _s.AddChild(_over = new SpaceInk(true));
        AddChild(_words = new Overlay { MouseFilter = MouseFilterEnum.Ignore, Paint = Write }); _words.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MarkPlace();
        for (int i = 0; i < _log.Ships.Length; i++) _s.Ships[i].Flight.Guess(_log.Ahead(i, _view));
        if (ByHand > 0 && Fought > 0) { _host.Paused = false; while (_view.Tick * SpaceLog.Tenth < Fought && _view.Result == null) { Script(); _host.Work(true); Take(); } _host.Paused = true; _clock = _s.Now = Fought; _begun = true; }
        if (Resumes != null) { int n = 0; while (_host.Next(out var tock)) { Came(tock); if (++n % 40 == 0) yield return "what has happened"; } _news.Clear(); _clock = _s.Now = _view.Tick * SpaceLog.Tenth; _begun = true; }
        // it opens on ten kilometres with the player's own ships in the lower third (check C2)
        _s.Turn = Faces; var back = new Basis(Vector3.Up, Mathf.DegToRad(Faces)); float Near(Vector3 at) => at.Dot(back.Z); _eye.Radius = _s.Radius; _eye.Whole = _s.WholeView(); var own = _s.Ships.Where(s => s.You).Select(s => s.Flight.Place(_clock)).ToArray(); var mid = own.Aggregate(Vector3.Zero, (a, b) => a + b) / own.Length - back.Z * 1000;
        // and with the circle and the name of the nearest one above the help line (57-played-by-hand, point 8)
        var last = _s.Ships.Where(s => s.You).MaxBy(s => Near(s.Flight.Place(_clock))); var size = GetViewportRect().Size; float up = Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)), room = (size.Y / 2 - BarHigh) * SpaceEye.Fighting / size.X / up * 0.92f - last.Long * RingWide; mid += back.Z * Math.Max(0, Near(last.Flight.Place(_clock)) - room - Near(mid)); _eye.Set(mid, SpaceEye.Fighting, Faces);
        _s.Look = _eye.Look; _s.Across = _eye.Across; _s.Turn = _eye.Turn; foreach (string who in _admirals) LeaderArt.For(who, LeaderArt.Setting.ShipWindow); yield return "the first seconds"; foreach (string p in _s.Warm()) yield return p; _sounds.Warm(_where = Heard1);
        // whatever was needed only to build the scene goes now, in the last picture of the loading screen; during the battle the clean-ups of memory happen beside it and in small pieces
        GC.Collect(); _latency = System.Runtime.GCSettings.LatencyMode; System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        foreach (var c in Enum.GetValues<TacticalLook.Cursor>()) TacticalLook.CursorTexture(c); Choose([FirstShip()]); FacePane(); Panels(); GrabFocus(); _loading?.QueueFree(); _loading = null; OpenUp(); _ready = true; _ours = !Watching; /* from the first second on, and not from the first contact: his ships sail out of the picture before that too (order 233) */ Where(); _restsAt = _mouse; // whoever clicked in the menu and waits has not moved it since (65-first-fight-without-fighters, C9)
    }
    /// <summary>Where the pointer is after something else had it.</summary>
    void Where() { if (ByHand == 0 && GetViewportRect().HasPoint(GetViewport().GetMousePosition())) Pointer = _mouse = GetViewport().GetMousePosition(); /* both: whoever has not moved the mouse yet would read the words for the pointer in the upper left corner */ }
    int FirstShip() => _view.Ships.Where(s => s.Side == Side).OrderByDescending(s => s.Class.LengthMm).First().Id;

    /// <summary>The scene stands and the battle can be played.</summary>
    public bool Raised => _ready;
    public SpaceScene Scene => _s; public SpaceLog Log => _log; public SpaceEye Eye => _eye; public SpaceHost Host => _host; public Rules.SpaceView View => _view; public float Clock => _clock;
    public bool Paused => _host.Paused;
    /// <summary>For the checks: what the player's screen did for the last picture (milliseconds on the main thread, drawing not counted), and how many rings stand on the field.</summary>
    public double LastPicture { get; private set; } public int Rings => _rings.Count;

    /// <summary>For whoever plays from a file: nothing moves while he thinks, not even the pictures of a stopped battle.</summary>
    public bool Still;

    float _usual = 0.1f; ulong _drawnAt; // seconds that a picture takes here as a rule, and when the last one began
    /// <summary>Seconds since the last picture. One that takes far longer than the others counts for a tenth of a second at the most, so that no glide jumps. But on a computer that draws one picture a second a second is a second, else the view follows ten times too late and every wait lasts ten times as long; the engine never says more than 0.13 there, so the clock on the wall is asked.</summary>
    float Passed(double delta)
    {
        ulong now = Time.GetTicksMsec(); float wall = _drawnAt == 0 ? 0.1f : (now - _drawnAt) / 1000f; _drawnAt = now; if (delta < 0.1) { _usual += ((float)delta - _usual) * 0.1f; return (float)delta; } _usual += (Math.Min(1, wall) - _usual) * 0.1f; return Math.Min(Math.Max(0.1f, _usual), wall);
    }
    public override void _Process(double delta)
    {
        if (!_ready) { if (LeftEarly()) return; Load((float)delta); if (!_ready) return; }
        if (_loadsFrom != 0 && _firsts++ > 0) Stood(); /* with the first picture of the battle itself */ if (Still) return; float dt = ByHand > 0 ? ByHand : Passed(delta); _real += dt; RunFilm(dt);
        if (_host.Broken != null) { Sound(dt, true); if (!_failed) Fail("The battle broke off", _host.Broken); return; }
        if (_settles != null) { Sound(dt, true); SettleUp(); return; }
        double began = _host.Seconds; _swept = GC.GetTotalPauseDuration(); Cost(0); float was = _clock; OpenOn(dt); Run(dt); Leaves(dt); Lean(_clock - was); if (!_films) ShowKill(); Direct(dt); GoesToLast(); FollowsNobody(_clock - was); FollowsOn(); LeavesEmpty(_clock - was); LooksOutside(dt); Parts(_clock - was); KeepClose(_clock - was); Meet(); Join(); MindDying(); MindHunts(); Cost(1); Grey(dt); Fingers(dt); _eye.Whole = _s.WholeView(); _eye.Step(dt); _s.Look = _eye.Look; _s.Across = _eye.Across; _s.Turn = _eye.Turn; _s.Slant = _eye.Slant; Appear(dt); ShowFront(); if (ByHand == 0) _s.KeepPace(!Reading); _s.Advance(_clock - _s.Now, false, dt); Cost(2);
        Sound(dt); Pointing(dt); Calms(_step = dt); Cost(3); if (!Over && _page == null && !Opening) Ask(); AskTooLate(); AskLateHome(); CallsOut(); Cost(4); DrawOrders(); Cost(5); _step = dt; Lists(); EdgeOf(); End(); _words.QueueRedraw(); Cost(6); LastPicture = (_host.Seconds - began) * 1000; Weigh(); if (LastPicture > 5) { Slowest.Add((LastPicture, _real, string.Join(" ", _now.Select(n => n.ToString("0"))) + $", memory {(GC.GetTotalPauseDuration() - _swept).TotalMilliseconds:0}{Swept()}")); if (Slowest.Count > 40) Slowest.Remove(Slowest.Min()); }
    }

    /// <summary>An enemy fades in with the battle's clock. When the battle stops in that second, it goes on appearing all the same: it is in sight, so it can be seen and pointed at.</summary>
    void Appear(float dt) { foreach (var s in _s.Ships) s.Least = _view.Ship(s.Index) == null || s.You ? 0 : _host.Paused ? Math.Min(1, Math.Max(s.Shown, s.Least) + dt) : s.Shown > s.Least ? 0 : s.Least; }

    /// <summary>What a picture costs on the main thread, in milliseconds: the battle's news, the scene, the pointer, the question, the lines, the lists; on average and at most.</summary>
    public string Costs => string.Join(", ", new[] { "news", "scene", "pointer", "question", "lines", "lists" }.Select((n, i) => $"{n} {_sum[i] / Math.Max(1, _many):0.0} ({_most[i]:0.0})")) + $"; longest step {_host.LongestStep:0} ms, longest answer {_host.LongestAnswer:0} ms";
    /// <summary>For the check: what the question and the lines of the last picture cost, milliseconds.</summary>
    public double Asking => _now[3] + _now[4];
    readonly double[] _sum = new double[6], _most = new double[6], _now = new double[6]; int _many; double _mark;
    /// <summary>The pictures that took longest: when, how long, and which part of the work it was.</summary>
    public readonly List<(double Took, float At, string Of)> Slowest = new(); TimeSpan _swept;
    static string Swept() { var m = GC.GetGCMemoryInfo(GCKind.Any); return $" ms, generation {m.Generation}{(m.Concurrent ? " beside" : "")}{(m.Compacted ? " compacted" : "")}, kept {m.PromotedBytes >> 20} of {m.HeapSizeBytes >> 20} MB"; }
    void Cost(int stage) { if (stage > 0) _now[stage - 1] = _host.Seconds * 1000 - _mark; double now = _host.Seconds * 1000; if (stage == 0) _many++; else { _sum[stage - 1] += now - _mark; _most[stage - 1] = Math.Max(_most[stage - 1], now - _mark); } _mark = now; }

    // ---------------------------------------------------------------- the battle

    const float Slack = 0.15f; // seconds the moment that is drawn may be away from the battle
    /// <summary>Takes in what has happened, and moves the moment that is drawn. It runs smoothly by itself and is only led by the battle's clock: a tick that comes late is no jerk, because every ship goes on along its way meanwhile.</summary>
    void Run(float dt)
    {
        if (ByHand > 0 && Filmed != null) { FilmByHand(dt); return; }
        if (ByHand > 0)
        {
            for (int i = 0; i < 3 && (i == 0 || _host.More); i++) _host.Work(false); if (!_host.Paused) { _clock += dt; while (_view.Tick * SpaceLog.Tenth <= _clock - SpaceLog.Tenth - RunsAhead + 1e-4f && _view.Result == null) { if (Led) Script(); _host.Work(true); Take(); } } else _clock = Math.Max(_clock, Math.Min(_clock + dt, _view.Tick * SpaceLog.Tenth)); Take(); return; // a battle that stands is drawn as it stands: an enemy of this very tick too
        }
        Take(); float edge = _view.Tick * SpaceLog.Tenth, goal = edge + Math.Clamp((float)(_host.Ran - _beat) * _host.Speed - 0.03f, 0, Slack); // a tick that comes late: the ships go on along their ways for a moment, then the picture waits for the battle
        if (_host.Paused) { _clock = _clock > edge ? _clock : Math.Min(edge, _clock + dt * _host.Speed); return; }
        float step = dt * _host.Speed; if (_view.Result != null) { _clock += step; return; } // the battle is over, the wrecks drift on
        float off = goal - _clock - step; _clock += off > Slack ? step + off : off < -Slack ? 0 : step + Math.Max(off * Math.Min(1, dt * 3), -step * 0.5f); // never backwards: whatever is too early waits until the battle is there
    }

    void Take()
    {
        while (_host.Next(out var tock)) Came(tock); while (_host.Taken(out var way)) Took(way);
    }
    /// <summary>For the check: what the battle tells the player's side, before the screen makes anything of it.</summary>
    internal Action<IReadOnlyList<Rules.SpaceEvent>> Hears;
    void Came(SpaceHost.Tock tock)
    {
            if (tock.Anew) { _log.Begin(tock.View); _view = tock.View; for (int i = 0; i < _log.Ships.Length; i++) { _s.Ships[i].Flight.Stands(_log.Rows[i][0]); _s.Ships[i].Flight.Guess(_log.Ahead(i, _view)); } return; }
            Hears?.Invoke(tock.Events); _log.Add(tock.View, tock.Events); _view = tock.View; _beat = tock.At; for (int i = 0; i < _log.Ships.Length; i++) _s.Ships[i].Flight.Grow(_log.Rows[i][^1], _log.Ahead(i, _view)); _s.Grow(); Happened(tock.Events);
    }

    readonly Dictionary<int, (int Ship, Rules.GunKind Gun, int At)> _shotBy = new(); // whose shells are on their way, as far as the player's side saw who fired, and whom they are meant for
    void Happened(IReadOnlyList<Rules.SpaceEvent> events)
    {
        foreach (int i in _given.Where(g => g.Value < _view.Tick).Select(g => g.Key).ToArray()) { _given.Remove(i); _newest.Remove(i); } foreach (var (i, b) in _behaves.ToArray()) if (_view.Ship(i) is not { } s || s.Behaviour == b.Now || b.Tick + 5 < _view.Tick) _behaves.Remove(i); foreach (int i in _winged.Where(w => w.Value.Tick < _view.Tick).Select(w => w.Key).ToArray()) _winged.Remove(i); foreach (var (i, b) in _switched.ToArray()) if (_view.Ship(i)?.Field is not { } f || f.Switch == b.Now || b.Tick + 5 < _view.Tick) _switched.Remove(i);
        _chosen.RemoveAll(i => _view.Ship(i) == null); _loose.RemoveAll(i => StrayOf(i) == null); ShutIns();
        foreach (var e in events) switch (e)
            {
                case Rules.OrderRefused r when r.Order.Ship >= 0: _held.Remove(r.Order.Ship); if (!Watching) Refuse(Why(r.Why), Vector2.Inf); /* what an Admiral was refused is not the watcher's business */ break;
                // the ship flies its old way until the new one is laid out: until then the way in the battle's view is not the way of its order, and an old way is never shown
                case Rules.OrderTaken t when !SpaceHost.Aside(t.Order): if (t.Order.Kind == Rules.SpaceOrderKind.Stop) _awaits.Remove(t.Order.Ship); else _awaits.Add(t.Order.Ship); break;
                case Rules.TurnFired f: Listen(f); NoteShot(f); _shotBy[f.N] = (f.Ship, f.Gun, f.Target); if (f.Ship >= 0 && f.Mount != null) _firedAt[(f.Ship, f.Mount)] = _clock; break;
                case Rules.TurnLanded l: var by = _shotBy.TryGetValue(l.N, out var shot) ? shot : (Ship: -1, Gun: Rules.GunKind.Heavy, At: l.Target); Listen(l, by.Gun); Took(l, by.Ship, by.Gun); Blow(l, by.Ship); NoteWard(l, by.Ship, by.Gun, by.At); if (l is { Hits: > 0, Target: >= 0 }) { if (!_hits.TryGetValue(l.Target, out var hits)) _hits[l.Target] = hits = new(); hits.RemoveAll(h => l.Tick - h.Tick >= Pause); hits.Add((l.Tick, by.Ship, by.Gun)); } break;
                case Rules.ShieldChanged or Rules.ShipDestroyed or Rules.ShipLeft: Listen(e); break;
                case Rules.PlanMade p: _awaits.Remove(p.Ship); if (!_newest.ContainsKey(p.Ship)) _held.Remove(p.Ship); break;
            }
        foreach (var e in events) if (!_log.AboutCraft(e)) Tell(e); else TellCraft(e); TellBeaten(); Leavers(); Behind(); if (!Watching && !Over) { TellWaits(); TellHeld(); TellSought(); } Moments(events); MindStrays();
        foreach (int i in _awaits.Where(i => _view.Ship(i)?.Order == null).ToArray()) { _awaits.Remove(i); if (!_newest.ContainsKey(i)) _held.Remove(i); }
    }

    /// <summary>The order view (check O3): the picture turns grey and the ships light while the battle stands still, within 0.3 seconds, and back within 0.2. Until it starts for the first time only the ships do: the place keeps two thirds of its colours, for this is the first picture anybody sees of it, and it stands for a minute.</summary>
    void Grey(float dt)
    {
        if (_begun && _grey <= 0) _placeGrey = 1; // not with the key itself: the grey has to be gone first, or the place would flash grey
        bool stands = _host.Paused && (!Opening || _homewards && _open > _leaves + Home - 0.5f); _grey = Mathf.MoveToward(_grey, stands ? 1 : 0, dt / (stands ? 0.3f : 0.2f)); _s.Calm = Mathf.SmoothStep(0, 1, _grey); _s.Field.Dim = 1 - _s.Calm; RenderingServer.GlobalShaderParameterSet(SpaceNames.Of("space_grey"), _s.Calm); RenderingServer.GlobalShaderParameterSet(SpaceNames.Of("space_grey_place"), _s.Calm * _placeGrey);
    }
    const float FirstGrey = 0.34f; float _placeGrey = FirstGrey;

    public void TogglePause() { if (Over || JustStopped) return; _host.Paused = !_host.Paused; if (!_begun) Did("start"); _begun = true; }
    bool _begun; // the first line of help goes with the first start

    System.Runtime.GCLatencyMode? _latency;
    public override void _ExitTree() { WriteSpeed(); if (_latency is { } mode) System.Runtime.GCSettings.LatencyMode = mode; _host?.Dispose(); FreeBehind(); if (_dark != null) GetViewport().Disable3D = _drew; RenderingServer.GlobalShaderParameterSet(SpaceNames.Of("space_grey"), 0f); RenderingServer.GlobalShaderParameterSet(SpaceNames.Of("space_grey_place"), 0f); TacticalLook.ResetCursor(); }

    // ---------------------------------------------------------------- until it is there

    /// <summary>The loading picture: the place the battle will be fought at, and a line that fills. The heavy work is done on another thread; what has to be done here comes in small pieces, one between two pictures.</summary>
    void Load(float dt)
    {
        if (_failed) return; if (_loading == null) { AddChild(_loading = _bar = Loading()); return; } Stood();
        _bar.Now += dt; _bar.QueueRedraw(); if (_waited++ < 2) return; /* the picture is there before the heavy work begins */
        // as many pieces between two pictures as fit into a few thousandths of a second: one a picture made 180 of them, three seconds on a screen of 60 even when everything was ready long ago (order 222)
        ulong began = Time.GetTicksUsec(); bool Room() => Time.GetTicksUsec() - began < 6000;
        if (_shader < SpaceScene.Shaders.Length) { do { var (name, without) = SpaceScene.Shaders[_shader++]; SpaceLook.Shader(name, without); _piece = $"shader {name} {string.Join(' ', without)}"; if (_shader == 2) _making = _make(); } while (Room() && _shader < SpaceScene.Shaders.Length); return; } // the first two are what the other thread needs of the graphics chip
        if (_making.IsFaulted) { if (_failed) return; _loading.QueueFree(); Fail("The battle could not be made ready", _making.Exception.InnerException); return; }
        if (!_making.IsCompleted) { _bar.Done = Mathf.MoveToward(_bar.Done, Math.Max(_bar.Done, 0.75f * SpaceScene.Baking), dt * 0.5f); return; }
        _raising ??= Begin().GetEnumerator(); do { _bar.Done = Math.Min(1, Math.Max(_bar.Done, 0.75f) + 0.004f); if (!_raising.MoveNext()) { _raising = null; _piece = "the last"; return; } _piece = _raising.Current; } while (Room() && !SpaceScene.Draws(_piece));
    }
    /// <summary>Says it once in the middle of the picture, with the way back; the whole error goes into the game's log.</summary>
    void Fail(string what, Exception e) { _failed = true; GD.PushError($"{what}: {e}"); var way = SpaceHelp.Square($"{what}: {e.Message}\nClick to go back.", () => Leave?.Invoke()); way.AutowrapMode = TextServer.AutowrapMode.WordSmart; way.CustomMinimumSize = new Vector2(900, 110); AddChild(SpaceHelp.Middle(way, () => Tall)); }
    SpaceLoading _bar; bool _failed; int _waited; string _piece = "";
    ulong _loadsFrom, _loadsAt, _longest; int _firsts; string _longestAt = "";
    /// <summary>For the log, once a battle: how long the player waited for it on this computer, and the longest time the loading picture stood still. By the clock on the wall: the engine never says more than 0.13 seconds for one picture.</summary>
    void Stood()
    {
        ulong now = Time.GetTicksMsec(); if (_loadsFrom == 0) _loadsFrom = now; else if (now - _loadsAt > _longest) { _longest = now - _loadsAt; _longestAt = Stage; } _loadsAt = now; if (!_ready) return;
        GD.Print($"The battle: ready after {(now - _loadsFrom) / 1000.0:0.0} s, the longest standstill {_longest / 1000.0:0.0} s, at: {_longestAt}."); _loadsFrom = 0;
    }
    /// <summary>For the check: what the loading screen has just done.</summary>
    public string Stage => _making?.IsCompleted != false || _shader < SpaceScene.Shaders.Length ? _piece : $"the other thread at {SpaceScene.Baking:0.00}";
    /// <summary>The picture for the time until then: the place, both fleets, and what can be done. In a chase the enemy is who fled.</summary>
    public SpaceLoading Loading()
    {
        string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"), design = System.IO.Path.Combine(data, "design"); var rules = Rules.SpaceData.Load(data);
        var all = Rules.SpaceLeaders.Load(data); var led = Choice?.Pair(all) ?? all.Pair(Setup); if (Scouted != null) led = Side == 0 ? (led.Hand, "") : ("", led.Collective); var hulks = SpaceChart.Hulks(Arena ?? (Setup.Contains('+') ? SpaceGroundFile.Scene(design, Setup, rules) : null), rules); if (!Chased) { string fight = Choice?.Fight ?? Setup; var bar = SpaceLoading.Of(design, PlaceOf(design), Side, Choice?.Fleets ?? default, rules, all, led, over: Choice?.Over, found: Choice == null || Rules.SpaceFight.All(design).Any(f => f.Id == Choice.Fight && f.Fleets.IsEmpty) ? null : g => Choice.On(g, rules), lies: Filmed?.Turn ?? Arena?.Ground?.Turn ?? Choice?.Lies(Rules.SystemPlaces.Load(design)) ?? (Setup.StartsWith("map:", StringComparison.Ordinal) ? SpaceGroundFile.Named(Setup).Lies : 0), hulks: hulks, battles: OldBattles, known: Scouted, cold: SpaceCold.Page(rules.Params, Side, Arena?.Attacker ?? Choice?.Attacker ?? -1, Watching)); bar.Tells(design, fight, Choice != null); if (Arena is { } over) bar.Without = [.. new[] { 0, 1 }.Select(side => over.Squadrons.Where(q => q.Carrier < 0 && rules[q.Class].Side == side).Select(q => q.Class).ToArray() is { Length: > 0 } those ? $"{KindsOf(those)} {CameFrom(side)}" : "")]; return bar; }
        var met = Chase?.Scene ?? Arena; return SpaceLoading.Of(design, PlaceOf(design), Side, [met.Fleet(0, rules), met.Fleet(1, rules)], rules, all, led, HuntsMe ? "They came after you, and your jump drives are still hot." : "They fled here. You come out right behind them.",
            chase: met.Ground with { Sides = HuntsMe ? [met.Ground.Sides[1], met.Ground.Sides[0]] : met.Ground.Sides }, hunts: !HuntsMe, hulks: hulks, battles: OldBattles);
    }
}
