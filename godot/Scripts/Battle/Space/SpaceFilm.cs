using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Plays the new space battle with real mouse, trackpad and key events and films it with the pointer in the picture: `-- --space-film FILE [play=rough] [setup=first] [from=SECONDS already fought] [stills=N,N,...]`.
/// FILE: raw RGB pictures one after the other, 30 a second (give it a pipe to a film maker), or a .png name for the stills only: FILE-N.png is picture N.
/// The battle takes its steps between the pictures, so a film is the same every time, however slow the computer draws.
/// </summary>
public partial class SpaceFilm : Control
{
    /// <summary>A check: no picture is kept; it ends with a sum and leaves with 1 when one of its lines failed.</summary>
    public string Trial; public string Path; SpaceCommand _c; Control _pointer; IEnumerator<int> _play; Vector2 _at = new(900, 640); bool _shift; int _picture = -1, _wait; System.IO.Stream _out; HashSet<int> _stills; Vector2 _press; float _pressed = -9, _now;
    static string Opt(string k, string d) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(k + "="))?[(k.Length + 1)..] ?? d;
    static float F(string k, float d) => float.Parse(Opt(k, d.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
    const float Dt = 1 / 30f;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; AddChild(_c = new SpaceCommand { ByHand = Dt, Fought = F("from", 0), Setup = Opt("setup", "first"), Seed = (ulong)F("seed", 1) });
        _pointer = new Pointer { MouseFilter = MouseFilterEnum.Ignore, Film = this }; AddChild(_pointer); _pointer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); _stills = Opt("stills", "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet(); if (Path != null && !Path.EndsWith(".png")) _out = new System.IO.FileStream(Path, System.IO.FileMode.OpenOrCreate, System.IO.FileAccess.Write);
    }

    /// <summary>The pointer as the player sees it; a ring where a button went down.</summary>
    sealed partial class Pointer : Control
    {
        public SpaceFilm Film; static readonly Vector2[] Arrow = [new(0, 0), new(0, 19), new(4.6f, 15.2f), new(7.6f, 22), new(10.8f, 20.6f), new(7.9f, 14), new(13.6f, 14)];
        public override void _Draw() { var a = Arrow.Select(p => p * 1.15f + Film._at).ToArray(); if (Film._c.Ready && TacticalLook.CursorTexture(Film._c.Hand) is { } shape) DrawTexture(shape, Film._at - new Vector2(16, 16)); else { DrawColoredPolygon(a, Colors.White); DrawPolyline(a.Append(a[0]).ToArray(), Colors.Black, 1.4f, true); } float age = Film._now - Film._pressed; if (age < 0.35f) DrawArc(Film._press, 8 + age * 40, 0, Mathf.Tau, 40, new Color(1, 1, 1, 0.8f * (1 - age / 0.35f)), 2, true); }
    }

    public override void _Process(double delta)
    {
        if (!_c.Ready) return; if (_wait++ < 6) return; if (Trial != null) { Try(); return; } _play ??= (Opt("play", "rough") switch { "rough" => Rough(), "fight" => Fight(), _ => throw new ArgumentException("no such play") }).GetEnumerator();
        if (_picture >= 0) { var im = _out != null || _stills.Contains(_picture) ? GetViewport().GetTexture().GetImage() : null; if (_stills.Contains(_picture)) { im.SavePng(Path.Replace(".png", "").Replace(".fifo", "") + $"-{_picture}.png"); GD.Print("saved picture ", _picture); } if (_out != null) { im.Convert(Image.Format.Rgb8); _out.Write(im.GetData()); } }
        if (!_play.MoveNext() || _out == null && _picture >= _stills.Max()) { _out?.Dispose(); GD.Print($"{_picture + 1} pictures. {_c.Costs}"); GetTree().Quit(); SetProcess(false); return; }
        _picture++; _now += Dt; if (_out == null) GetViewport().Disable3D = !_stills.Contains(_picture); // only the pictures that are kept are drawn
        _pointer.QueueRedraw();
    }

    // ---------------------------------------------------------------- hands

    static void Send(InputEvent e) => Input.ParseInputEvent(e);
    Vector2 Window(Vector2 p) => p * ((Vector2)GetWindow().Size / GetViewportRect().Size);
    void Mouse(MouseButton b, bool down) { if (down) { _press = _at; _pressed = _now; } Send(new InputEventMouseButton { ButtonIndex = b, Pressed = down, Position = Window(_at), GlobalPosition = Window(_at), ShiftPressed = _shift }); }
    void Hit(Key k) { Send(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = true }); Send(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = false }); }
    void Shift(bool down) { _shift = down; Send(new InputEventKey { PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = down }); }
    IEnumerable<int> Wait(float seconds) { for (int i = 0; i < seconds / Dt; i++) yield return 0; }
    /// <summary>The hand goes there, soft at both ends and on a slight bow, as a hand does. to is asked in every picture: a ship moves on meanwhile.</summary>
    IEnumerable<int> Go(Func<Vector2> to, float seconds)
    {
        var from = _at; int n = Math.Max(1, (int)(seconds / Dt)); for (int i = 1; i <= n; i++) { float x = Mathf.SmoothStep(0, 1, i / (float)n); var end = to(); var way = end - from; var next = from + way * x + new Vector2(-way.Y, way.X) * (0.06f * MathF.Sin(x * Mathf.Pi)); Send(new InputEventMouseMotion { Position = Window(next), GlobalPosition = Window(next), Relative = Window(next - _at), ShiftPressed = _shift }); _at = next; yield return 0; }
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
