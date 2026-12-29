using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Plays the new space battle with real mouse, trackpad and key events and films it with the pointer in the picture: `-- --space-film FILE [play=rough] [setup=first | hides=attack or defend: The Shallows, both sides do nothing, so the edge moves in after 90 s] [from=SECONDS already fought] [stills=N,N,...] [cut=FIRST,LAST pictures: one part of a film, so that several can be made at the same time] [fast=FROM,EVERY,FROM,EVERY,...: from that picture on only every so many is kept]`.
/// FILE: raw RGB pictures one after the other, 30 a second (give it a pipe to a film maker), or a .png name for the stills only: FILE-N.png is picture N.
/// The battle takes its steps between the pictures, so a film is the same every time, however slow the computer draws.
/// </summary>
public partial class SpaceFilm : Control
{
    /// <summary>A check: no picture is kept; it ends with a sum and leaves with 1 when one of its lines failed.</summary>
    public string Trial; public string Path; SpaceCommand _c; Control _pointer; IEnumerator<int> _play; Vector2 _at = new(900, 640), _seen = new(900, 640); // where the hand is, and where the game knows it to be: a picture later, as with every mouse
     bool _shift; int _picture = -1, _wait; System.IO.Stream _out; HashSet<int> _stills; Vector2 _press; float _pressed = -9, _now;
    (int From, int To) _cut = (0, int.MaxValue); bool Kept(int picture) => _live && _shoot || _stills.Contains(picture) || _out != null && picture >= _cut.From && picture < _cut.To && Fast(picture); int[] _fast = []; bool Fast(int p) { for (int i = _fast.Length - 2; i >= 0; i -= 2) if (p >= _fast[i]) return (p - _fast[i]) % _fast[i + 1] == 0; return true; }
    static string Opt(string k, string d) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(k + "="))?[(k.Length + 1)..] ?? d;
    static float F(string k, float d) => float.Parse(Opt(k, d.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
    static Praedra.Core.SpaceBattle.SpaceFleet Several(string k) => Opt(k, "") is { Length: > 0 } ships ? Praedra.Core.SpaceBattle.SpaceFleet.Parse(ships.Replace('_', ' ')) : null; // wait-hand=Writ*2+Bond_II
    static readonly float Dt = 1 / F("fps", 30); bool Real => Trial is "yours" or "live" or "real" or "steady" or "shells" or "laid" or "load" or "waits" or "quick" || Opt("real", "0") == "1"; // the battle runs on its own thread and by the clock, as in the game

    public override void _Ready()
    {
        if (Blind) { GetWindow().Size = new Vector2I(1280, 720); } /* nobody opened a window: as wide as with a screen, else every place in the picture is another one */
        if (Trial != null && !Real) GetViewport().Disable3D = true; /* the first picture of the sky alone takes a machine without a graphics chip a minute, and most checks begin another battle at once */ SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; SpaceCommand.AsListed = Opt("own", "0") == "1"; if (Trial != "first") SpaceCommand.SentSoFar = 3; /* the hand of every other trial has played before: it is not told how to send a ship */ AddChild(_c = new SpaceCommand { StopsForDying = false, More = (Several("wait-hand"), Several("wait-collective")), FoughtAt = Opt("over", null), Watching = Opt("watch", "") != "" || Trial == "director", StopsAtContact = Trial == null && Opt("play", "") is "lines" or "game" || Trial == "contact", Led = Opt("led", "0") == "1", Side = (int)F("side", 0), Opens = Opt("opens", "0") == "1", ByHand = Real ? 0 : Dt, Fought = F("from", 0), Choice = Hides ?? OtherSide(), Against = Hides == null ? null : new Nobody(), Idle = Hides != null, Setup = Opt("setup", "first"), Start = (ulong)F("start", 0), Seed = (ulong)F("seed", 1) }); if (Opt("again", "") is { Length: > 0 } again) { RemoveChild(_c); _c.QueueFree(); _c = SpaceCommand.Watch(Praedra.Core.SpaceBattle.SpaceRecord.Read(again), "again", Praedra.Core.SpaceBattle.SpaceData.Load(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data")), (int)F("side", 0)); _c.ByHand = Dt; AddChild(_c); }
        _pointer = new Pointer { MouseFilter = MouseFilterEnum.Ignore, Film = this }; AddChild(_pointer); _pointer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); _stills = Opt("stills", "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet(); if (Opt("cut", "") is { Length: > 0 } cut) { var c = cut.Split(','); _cut = (int.Parse(c[0]), int.Parse(c[1])); } if (Opt("fast", "") is { Length: > 0 } fast) _fast = fast.Split(',').Select(int.Parse).ToArray(); if (Path != null && !Path.EndsWith(".png")) _out = new System.IO.FileStream(Path, System.IO.FileMode.OpenOrCreate, System.IO.FileAccess.Write);
    }

    /// <summary>The pointer as the player sees it; a ring where a button went down.</summary>
    sealed partial class Pointer : Control
    {
        public SpaceFilm Film; static readonly Vector2[] Arrow = [new(0, 0), new(0, 19), new(4.6f, 15.2f), new(7.6f, 22), new(10.8f, 20.6f), new(7.9f, 14), new(13.6f, 14)];
        public override void _Draw() { var a = Arrow.Select(p => p * 1.15f + Film._seen).ToArray(); if (Film._c.Raised && TacticalLook.CursorTexture(Film._c.Hand) is { } shape) DrawTexture(shape, Film._seen - new Vector2(16, 16)); else { DrawColoredPolygon(a, Colors.White); DrawPolyline(a.Append(a[0]).ToArray(), Colors.Black, 1.4f, true); } float age = Film._now - Film._pressed; if (age < 0.35f) DrawArc(Film._press, 8 + age * 40, 0, Mathf.Tau, 40, new Color(1, 1, 1, 0.8f * (1 - age / 0.35f)), 2, true); }
    }

    public override void _Process(double delta)
    {
        if (_live && GetChildren().OfType<SpaceCommand>().LastOrDefault() is { } now) _c = now; /* "Watch it again" puts another one in its place */ if (Trial == "load") { Loads(); return; } if (Trial == "waits") { WaitsTold(); return; } if (!_c.Raised) return; if (_wait++ < 6) return; if (Trial != null) { Try(); return; } _play ??= (Opt("play", "rough") switch { "rough" => Rough(), "fight" => Fight(), "pad" => Pad(), "watch" => Watch(), "help" => Asks(), "view" => Looks(), "arrow" => Arrow(), "lines" => Lines(), "duel" => Duel(), "follow" => Follows(), "open" => Open(), "again" => AgainWhole(), "game" => Game(), "wing" => Wing(), "dogfight" => Dogfight(), _ => throw new ArgumentException("no such play") }).GetEnumerator();
        if (_picture >= 0 && _picture != _taken) { _taken = _picture; var im = Kept(_picture) ? GetViewport().GetTexture().GetImage() : null; if (im != null && _live && _shoot) { _shoot = false; Shoot(im); } if (_stills.Contains(_picture)) { im.SavePng(Path.Replace(".png", "").Replace(".fifo", "") + $"-{_picture}.png"); GD.Print("saved picture ", _picture, ": ", _c.Asked); } if (_out != null && im != null) { im.Convert(Image.Format.Rgb8); _out.Write(im.GetData()); } }
        bool more = _play.MoveNext(); if (_c.Still = more && _play.Current == Waits) { GetViewport().Disable3D = true; System.Threading.Thread.Sleep(40); return; } // nobody has said what to do next
        if (!more || _picture + 1 >= (_out == null ? _live ? int.MaxValue : _stills.Max() + 1 : _cut.To)) { _out?.Dispose(); GD.Print($"{_picture + 1} pictures. {_c.Costs}"); GetTree().Quit(); SetProcess(false); return; }
        _seen = _c.Pointer.X < 0 ? _at : _c.Pointer; _picture++; _now += Dt; GetViewport().Disable3D = !Kept(_picture); // only the pictures that are kept are drawn
        if (Opt("play", "") == "again") RenderingServer.RenderLoopEnabled = Kept(_picture); // nor the small pictures of gas and clouds in between
        if (_live) RenderingServer.ViewportSetActive(GetViewport().GetViewportRid(), Kept(_picture)); // played by hand: nor the words and lines over the field, which cost ten times what the battle does
        _pointer.QueueRedraw();
    }

    // ---------------------------------------------------------------- hands

    static void Send(InputEvent e) => Input.ParseInputEvent(e);
    Vector2 Window(Vector2 p) => p * ((Vector2)GetWindow().Size / GetViewportRect().Size);
    void Mouse(MouseButton b, bool down) { if (down) { _press = _at; _pressed = _now; } Send(new InputEventMouseButton { ButtonIndex = b, Pressed = down, Position = Window(_at), GlobalPosition = Window(_at), ShiftPressed = _shift }); }
    bool _ctrl, _cmd; // held with the next key
    void Hit(Key k) { Send(new InputEventKey { PhysicalKeycode = k, Keycode = k, ShiftPressed = _shift, CtrlPressed = _ctrl, MetaPressed = _cmd, Pressed = true }); Send(new InputEventKey { PhysicalKeycode = k, Keycode = k, ShiftPressed = _shift, CtrlPressed = _ctrl, MetaPressed = _cmd, Pressed = false }); }
    void Shift(bool down) { _shift = down; Send(new InputEventKey { PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = down }); }
    IEnumerable<int> Wait(float seconds) { if (Real) { float until = _now + seconds; while (_now < until) yield return 0; } else for (int i = 0; i < seconds / Dt; i++) yield return 0; }
    /// <summary>The hand goes there, soft at both ends and on a slight bow, as a hand does. to is asked in every picture: a ship moves on meanwhile.</summary>
    IEnumerable<int> Go(Func<Vector2> to, float seconds)
    {
        var from = _at; int n = Math.Max(1, (int)(seconds / Dt)); float began = _now; bool live = Real; float part = 0; for (int i = 1; part < 1; i++) { part = live ? Math.Min(1, (_now - began + 1 / 60f) / seconds) : i / (float)n; float x = Mathf.SmoothStep(0, 1, part); var end = to(); var way = end - from; var next = from + way * x + new Vector2(-way.Y, way.X) * (0.06f * MathF.Sin(x * Mathf.Pi)); Send(new InputEventMouseMotion { Position = Window(next), GlobalPosition = Window(next), Relative = Window(next - _at), ShiftPressed = _shift }); _at = next; yield return 0; }
    }
    IEnumerable<int> Click(MouseButton b) { Mouse(b, true); yield return 0; yield return 0; Mouse(b, false); yield return 0; }
    IEnumerable<int> Pinch(float factor, float seconds) { int n = (int)(seconds / Dt); for (int i = 0; i < n; i++) { Send(new InputEventMagnifyGesture { Position = Window(_at), Factor = MathF.Pow(factor, 1f / n) }); yield return 0; } }
    IEnumerable<int> Pan(Vector2 units, float seconds, bool alt = false) { int n = (int)(seconds / Dt); for (int i = 0; i < n; i++) { Send(new InputEventPanGesture { Position = Window(_at), Delta = units / n, AltPressed = alt }); yield return 0; } }
    Func<Vector2> Field(float x, float y) => () => _c.Scene.Cam.UnprojectPosition(new Vector3(x, 0, -y));
    Func<Vector2> On(int ship) => () => _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[ship].Node.Position);

    // ---------------------------------------------------------------- plays

    /// <summary>The second half of it, in the middle of a fight: who can shoot whom from there, a place behind a rock, an attack.</summary>
    IEnumerable<int> Fight()
    {
        _at = new Vector2(760, 470); foreach (int i in Wait(0.2f)) yield return i; Hit(Key.Space); foreach (int i in Wait(1.6f)) yield return i; Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i;
        foreach (int i in Go(On(2), 1.0f)) yield return i; foreach (int i in Wait(1.0f)) yield return i; foreach (int i in Go(Field(1500, -900), 1.0f)) yield return i; foreach (int i in Wait(0.6f)) yield return i;
        foreach (int i in Go(Field(2900, -2600), 1.4f)) yield return i; foreach (int i in Wait(1.0f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Wait(0.4f)) yield return i;
        Hit(Key.Key2); foreach (int i in Go(On(3), 1.2f)) yield return i; foreach (int i in Wait(0.6f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Wait(0.4f)) yield return i; Hit(Key.Space); foreach (int i in Wait(3.5f)) yield return i;
    }

    /// <summary>The place behind a rock, seen from that enemy, so many metres from the rock's middle.</summary>
    Vector3 Cover(Vector3 rock, int foe, float away) { var from = _c.Scene.Ships[foe].Flight.Place(_c.Clock); return rock + (rock - from).Normalized() * away; }
    Func<Vector2> There(Vector3 at) => () => _c.Scene.Cam.UnprojectPosition(at);
    /// <summary>Two fingers pressed on the trackpad and held: the way shows as long as they rest there, and the order is given when they come up.</summary>
    IEnumerable<int> Hold(float seconds) { Mouse(MouseButton.Right, true); foreach (int i in Wait(seconds)) yield return i; Mouse(MouseButton.Right, false); yield return 0; }

    /// <summary>A trackpad and nothing else, in the middle of a fight: taps, a dragged chevron, pinch and slide. The Writ is sent into cover from the order view, the Mandate while the battle runs.</summary>
    IEnumerable<int> Pad()
    {
        IEnumerable<int> All(params IEnumerable<int>[] parts) { foreach (var p in parts) foreach (int i in p) yield return i; } var small = new Vector3(-206, 0, 2083); var big = new Vector3(2360, 0, 1310); _at = new Vector2(700, 330); Hit(Key.Space);
        foreach (int i in All(Wait(1.2f), Pinch(1.22f, 0.8f), Wait(0.3f), Pan(new Vector2(5, 5), 0.6f), Go(On(2), 0.8f), Wait(1.6f))) yield return i; Hit(Key.Space); foreach (int i in All(Wait(0.7f), Go(On(1), 0.9f), Wait(0.3f), Click(MouseButton.Left), Wait(0.3f))) yield return i;
        var hide = Cover(small, 2, 430); foreach (int i in All(Go(There(hide + new Vector3(700, 0, -300)), 1.0f), Wait(0.7f), Go(There(hide), 0.9f), Wait(0.9f), Click(MouseButton.Right), Wait(0.5f))) yield return i;
        foreach (int i in Go(() => _c.ChevronAt(1), 0.7f)) yield return i; Mouse(MouseButton.Left, true); yield return 0; foreach (int i in All(Go(There(hide + new Vector3(900, 0, -500)), 0.9f), Wait(0.4f))) yield return i; Mouse(MouseButton.Left, false); foreach (int i in Wait(0.7f)) yield return i;
        Hit(Key.Space); foreach (int i in All(Wait(2.2f), Pinch(1 / 1.6f, 1.0f), Go(On(0), 0.9f), Click(MouseButton.Left), Wait(0.3f))) yield return i; var lee = Cover(big, 2, 1050); foreach (int i in All(Go(There(lee), 1.2f), Hold(1.6f), Wait(3), Pan(new Vector2(4, 2), 0.8f), Wait(2.5f), Go(On(3), 1), Wait(1.4f), Go(There(Middle()), 1), Pinch(1.35f, 1.2f), Wait(12))) yield return i;
    }

    /// <summary>A whole battle as somebody plays it who watches it (68-camera-and-last-points): from a second before the first contact to a few seconds after the card. One order, the Mandate at the Rake as soon as it is seen; the camera is never touched.</summary>
    IEnumerable<int> Game()
    {
        _at = Size * new Vector2(0.7f, 0.96f); Hit(Key.Space); bool sent = false; while (_c.View.Result == null)
        {
            yield return 0; if (!_c.Paused) continue; GD.Print($"stopped at picture {_picture}"); int rake = Enemy("Rake"); if (rake >= 0 && !sent) { sent = true; foreach (int i in Wait(1.6f)) yield return i; foreach (int i in Choose(Own(0))) yield return i; foreach (int i in Go(On(rake), 0.7f)) yield return i; foreach (int i in Wait(1.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Wait(0.7f)) yield return i; foreach (int i in Go(() => Size * new Vector2(0.7f, 0.96f), 0.7f)) yield return i; } else foreach (int i in Wait(2.2f)) yield return i;
            Hit(Key.Space); yield return 0; yield return 0;
        }
        while (!_c.Ended) yield return 0; GD.Print($"the card comes with picture {_picture}: {_c.CardSays}"); foreach (int i in Wait(6)) yield return i;
    }

    /// <summary>Nobody gives an order: the battle is only started.</summary>
    IEnumerable<int> Watch() { foreach (int i in Wait(F("still", 0.2f))) yield return i; Hit(Key.Space); foreach (int i in Wait(900)) yield return i; }
    /// <summary>again=RECORD play=again: the film of a battle that is over ("Watch it again"), from its first picture to its card, without a hand; says in the log what the camera shows, from when to when.</summary>
    IEnumerable<int> AgainWhole()
    {
        _at = new Vector2(-50, -50); SpaceCommand.Scene1 was = default; float since = 0; int card = 0; string Name(int unit) => unit < 0 ? "nobody" : unit < _c.Log.Ships.Length ? $"{_c.Log.Ships[unit].Class} {unit}" : $"squadron {unit}";
        for (; card < 3 / Dt; card += _c.Clock > _c.CardAt || _c.Dark ? 1 : 0) { var now = _c.Films ? _c.Filming : new("by itself", -1, -1, 0); if (now.What != was.What || now.Ship != was.Ship || now.With != was.With) { GD.Print($"SHOWS picture {_picture} film {_now:0.0} battle {_c.Clock:0.0}: {now.What} {Name(now.Ship)} with {Name(now.With)}, after {_now - since:0.0} s, across {_c.Eye.Across:0} turn {_c.Eye.Turn:0} slant {_c.Eye.Slant:0}"); was = now; since = _now; } yield return 0; }
    }
    /// <summary>The way in, with opens=1; nobody touches anything.</summary>
    IEnumerable<int> Open() { _at = new Vector2(-50, -50); for (; ; ) yield return 0; }
    /// <summary>The camera with one of the player's ships (F) and nobody's hand in the picture: ship=0; with led=1 the script fights the battle.</summary>
    IEnumerable<int> Follows() { _at = new Vector2(-50, -50); foreach (int i in Choose(Own((int)F("ship", 0)))) yield return i; Hit(_c.KeyOf(Own((int)F("ship", 0)))); Hit(Key.Space); for (; ; ) yield return 0; }
    /// <summary>Two ships in the middle of the picture and nobody's hand in it: pair=1,3 across=10000 turn=0; fps=60 for a film of so many pictures a second.</summary>
    IEnumerable<int> Duel()
    {
        var pair = Opt("pair", "1,3").Split(',').Select(int.Parse).ToArray(); _at = new Vector2(-50, -50); Hit(Key.Escape); Hit(Key.Space); for (; ; ) { var p = pair.Select(i => _c.Scene.Ships[i].Flight.Place(_c.Clock)).ToArray(); _c.Eye.Set((p[0] + p[^1]) / 2, F("across", 10000), F("turn", 0)); yield return 0; }
    }
    /// <summary>A made-up wing of six leaves the Mandate and makes runs at the Rake (62-work-order-one-fighter): the camera at the bow first, then as wide as wing and enemy need (or across=METRES: steady between the two, on=enemy: on the enemy), other=Wasp: those without torpedoes go for that one, with after=SECONDS,ACROSS,FIGHTER close to one of them from then on; point=SECONDS,FIGHTER: the pointer on it from then on.</summary>
    IEnumerable<int> Wing()
    {
        _at = new Vector2(-50, -50); Hit(Key.Escape); Hit(Key.Space); yield return 0; int big = Own(0), foe = Array.FindIndex(_c.Scene.Ships.ToArray(), s => s.Kind.Name == Opt("foe", "Rake")); float began = _c.Clock, wide = F("across", 0); var made = new SpaceMadeUpWing(_c.Scene, big, foe, Opt("other", "") is { Length: > 0 } other ? Array.FindIndex(_c.Scene.Ships.ToArray(), s => s.Kind.Name == other) : -1, began + F("wait", 0.7f), Opt("wing", "Sickle,Sickle,Thresher,Thresher,Winnower,Thresher").Split(','));
        float[] Of(string k) => Opt(k, "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray(); var after = Of("after"); var point = Of("point"); Vector3 at = made.Bow(began).At + made.Bow(began).Way * 700; float across = wide > 0 ? wide : 3200; bool on = Opt("on", "") == "enemy"; /* on=enemy: the camera stays with the ship they attack */ float turn = F("turn", 0);
        while (true)
        {
            float t = _c.Clock - began; var fly = made.Squadrons.Where(q => q.Flies(_c.Clock)).Select(q => q.Way(_c.Clock)).ToArray(); var enemy = _c.Scene.Ships[foe].Flight.Place(_c.Clock); Vector3 to = made.Bow(_c.Clock).At + made.Bow(_c.Clock).Way * 700; float goal = 3200;
            if (t > 4.5f && fly.Length > 0) { var box = fly.Append(enemy).ToArray(); var least = box.Aggregate((a, b) => a.Min(b)); var most = box.Aggregate((a, b) => a.Max(b)); to = (least + most) / 2; goal = wide > 0 ? wide : Math.Clamp(Math.Max(most.X - least.X, (most.Z - least.Z) * 1.5f) + 2600, 4800, 10000); }
            if (wide > 0) { goal = wide; to = on ? enemy : (_c.Scene.Ships[big].Flight.Place(_c.Clock) + enemy) / 2; }
            if (after.Length > 0 && t > after[0]) { to = made.Squadrons[(int)after[2]].Way(_c.Clock); goal = after[1]; }
            float soft = 1 - MathF.Exp(-Dt * (after.Length > 0 && t > after[0] + 1 ? 3 : 1.3f)); at = at.Lerp(to with { Y = 0 }, t < 0.05f ? 1 : soft); across = MathF.Exp(Mathf.Lerp(MathF.Log(across), MathF.Log(goal), 1 - MathF.Exp(-Dt * 1.1f))); _c.Eye.Set(at, across, turn);
            if (point.Length > 0 && t > point[0]) { var q = made.Squadrons[(int)point[1]]; if (_at.X < 0) _at = new Vector2(700, 400); _at = _at.Lerp(_c.Scene.Cam.UnprojectPosition(q.Way(_c.Clock)), 1 - MathF.Exp(-Dt * 40)); Send(new InputEventMouseMotion { Position = Window(_at), GlobalPosition = Window(_at) }); }
            yield return 0;
        }
    }
    /// <summary>Fighters against fighters beside the Mandate: yours=CLASSES, theirs=CLASSES, across=METRES; the camera stands still.</summary>
    IEnumerable<int> Dogfight()
    {
        _at = new Vector2(-50, -50); Hit(Key.Escape); Hit(Key.Space); yield return 0; int big = Own(0); var made = SpaceMadeUpWing.Dogfight(_c.Scene, big, F("beside", 1900), _c.Clock, Opt("yours", "Sickle,Sickle,Sickle").Split(','), Opt("theirs", "Fang,Fang,Fang").Split(',')); var at = made.Middle.Lerp(_c.Scene.Ships[big].Flight.Place(_c.Clock), 0.35f) with { Y = 0 };
        while (true) { _c.Eye.Set(at, F("across", 8000), F("turn", 0)); yield return 0; }
    }
    /// <summary>The question mark, and back to the battle.</summary>
    IEnumerable<int> Asks() { foreach (int i in Wait(0.4f)) yield return i; foreach (int i in Go(() => _c.Question, 0.5f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; foreach (int i in Wait(2)) yield return i; }

    /// <summary>One still of the order view: across=2000|10000|15000, ship=0|1 chosen, the pointer on x=,y= of the field (metres) or on ship on=.</summary>
    IEnumerable<int> Looks()
    {
        int ship = (int)F("ship", 0), on = (int)F("on", -1); var at = new Vector3(F("x", 0), 0, -F("y", 0)); foreach (int i in Choose(ship)) yield return i; float across = F("across", 10000); _c.Eye.Set(across < 5000 ? _c.Scene.Ships[ship].Flight.Place(_c.Clock) + new Vector3(F("dx", 0), 0, -F("dy", 0)) : across > 12000 ? Vector3.Zero : Middle(), across, F("turn", 0)); yield return 0; foreach (int i in Go(on >= 0 ? On(on) : There(at), 0.5f)) yield return i; foreach (int i in Wait(4)) yield return i;
    }

    /// <summary>For review 56: a place is looked for with a hand that does not hurry, a two-finger tap, then the arrow is taken hold of and turned, then the outline is moved. Once in a grey picture.</summary>
    IEnumerable<int> Arrow()
    {
        IEnumerable<int> All(params IEnumerable<int>[] parts) { foreach (var p in parts) foreach (int i in p) yield return i; } var small = new Vector3(-206, 0, 2083); _at = new Vector2(640, 420); foreach (int i in Choose(1)) yield return i; _c.Eye.Set(Middle() + new Vector3(-300, 0, 500), 8000, 0); var hide = Cover(small, 2, 430);
        foreach (int i in All(Wait(0.3f), Go(There(hide + new Vector3(900, 0, -300)), 0.9f), Go(There(hide + new Vector3(500, 0, 500)), 0.9f), Go(There(hide), 0.9f), Wait(0.4f), Click(MouseButton.Right), Wait(0.5f), Go(() => _c.ChevronAt(1), 0.9f), Wait(0.3f))) yield return i;
        Mouse(MouseButton.Left, true); yield return 0; foreach (int i in All(Go(There(hide + new Vector3(900, 0, -500)), 1.0f), Wait(0.3f))) yield return i; Mouse(MouseButton.Left, false); foreach (int i in All(Wait(0.4f), Go(() => _c.EndAt(1) + new Vector2(10, 4), 0.6f), Wait(0.2f))) yield return i;
        Mouse(MouseButton.Left, true); yield return 0; foreach (int i in All(Go(There(hide + new Vector3(-700, 0, 300)), 0.9f), Wait(0.3f))) yield return i; Mouse(MouseButton.Left, false); foreach (int i in Wait(1.2f)) yield return i;
    }

    /// <summary>The first look for the Admiral: the way on the screen before the click, the answer to the click, waypoints, the start, an order in the running battle.</summary>
    IEnumerable<int> Rough()
    {
        foreach (int i in Wait(0.8f)) yield return i;
        foreach (int i in Go(Field(-1200, -4200), 1.6f)) yield return i; foreach (int i in Go(Field(-2600, -2600), 1.6f)) yield return i; foreach (int i in Wait(0.5f)) yield return i;
        Mouse(MouseButton.Right, true); yield return 0; foreach (int i in Go(Field(-1400, -1500), 0.9f)) yield return i; foreach (int i in Wait(0.4f)) yield return i; Mouse(MouseButton.Right, false); foreach (int i in Wait(0.7f)) yield return i;
        foreach (int i in Go(On(1), 0.9f)) yield return i; foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i;
        foreach (int i in Go(Field(1500, -3000), 1.0f)) yield return i; foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i;
        Shift(true); foreach (int i in Go(Field(1900, -800), 0.9f)) yield return i; foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; Shift(false); foreach (int i in Wait(0.4f)) yield return i;
        Hit(Key.Space); foreach (int i in Wait(2.0f)) yield return i; foreach (int i in Go(On(0), 0.8f)) yield return i; foreach (int i in Pinch(2.2f, 1.0f)) yield return i; foreach (int i in Wait(1.2f)) yield return i; foreach (int i in Pinch(1 / 2.2f, 1.0f)) yield return i;
        foreach (int i in Go(Field(3000, -2200), 0.9f)) yield return i; Mouse(MouseButton.Right, true); yield return 0; foreach (int i in Wait(0.6f)) yield return i; Mouse(MouseButton.Right, false); foreach (int i in Wait(2.5f)) yield return i;
    }
}
