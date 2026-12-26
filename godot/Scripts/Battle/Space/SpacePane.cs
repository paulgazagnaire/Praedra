using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A place on the picture where something is written, without a box (70-the-battle-screen, A). What stands on it is told anew in every picture; it is drawn again only when it has changed. Its shade is drawn by <see cref="SpaceShade"/>, together with that of the others.
/// Everything is in points of a picture at least 1,440 wide; the letters are Pixel Operator 16, a ship's name 32.
/// </summary>
public sealed partial class SpacePane : Control
{
    enum What : byte { Fill, Frame, Words, Picture, Arc, Line, Dots }
    readonly record struct Piece(What Is, Rect2 At, Color Ink, string Text, object Of, float From, float To, float Wide);
    /// <summary>Something on it that can be pressed or pointed at: its name, and the ship or the number it stands for.</summary>
    public readonly record struct Spot(Rect2 Box, string Name, int Of);

    List<Piece> _now = new(64), _drawn = new(64); readonly ShaderMaterial _words; public readonly List<Spot> Spots = new(); float _lit, _points = 1;
    /// <summary>It is to be there.</summary>
    public bool On { get; private set; }
    /// <summary>How much of it is there: it comes and goes within a fifth of a second.</summary>
    public float Lit => _lit; const float Takes = 0.2f;
    /// <summary>The place it takes, in points; the shade inside of which it is full, and how far that fades to the left, the top, the right and the bottom.</summary>
    public Rect2 Box; public Rect2 Dark; public Vector4 Fades;
    /// <summary>The pointer rests on its place, not on the field. Without it clicks go through to the field.</summary>
    public bool Holds; /// <summary>Left or right button on it: which one, what lies there (null: nothing), and the event.</summary>
    public Action<SpacePane, Spot?, InputEventMouseButton> Pressed; /// <summary>The pointer moves with the left button down.</summary>
    public Action<SpacePane, Spot?> Drawn; /// <summary>Wheel, two fingers and all else: the camera goes on under the words.</summary>
    public Action<InputEvent> Else;

    public SpacePane() { _words = new ShaderMaterial { Shader = SpaceLook.Shader("space_words") }; Material = _words; TextureFilter = TextureFilterEnum.Nearest; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Ready() => SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    public override bool _HasPoint(Vector2 p) => Holds && On && Box.HasPoint(p) && Lets?.Invoke(p) != true;
    /// <summary>Whether something behind it is meant there: a ship shines through and takes the click (order 85c).</summary>
    public Func<Vector2, bool> Lets;
    /// <summary>How much of it stands, 0 to 1: less while the pointer is on what lies behind it.</summary>
    public float Stands = 1;
    public Spot? At(Vector2 p) { if (On) for (int i = Spots.Count - 1; i >= 0; i--) if (Spots[i].Box.HasPoint(p)) return Spots[i]; return null; }
    public Spot? Named(string name, int? of = null) { foreach (var s in Spots) if (s.Name == name && (of == null || s.Of == of)) return s; return null; }

    /// <summary>One picture further. on: it is to be there, and write says what stands on it now; when it goes, what stood there last goes with it.</summary>
    public void Tell(bool on, float dt, float points, Action<SpacePane> write)
    {
        On = on; _lit = Mathf.MoveToward(_lit, on ? 1 : 0, dt / Takes); if (on) { _now.Clear(); Spots.Clear(); write(this); if (Dark.HasArea()) Dark = UnderWords(); if (!Same()) { (_now, _drawn) = (_drawn, _now); QueueRedraw(); } }
        Visible = _lit > 0; MouseFilter = Holds && on ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore; if (points != _points) { _points = points; QueueRedraw(); } if (Visible) { _words.Put("lit", _lit * Stands); _words.Put("points", points); }
    }
    /// <summary>All words in its shade stand on the full of it, wherever its edge was put: over white ice the dots of the edge are as bright as the letters. In steps of 16, or the edge would tremble with every number that changes. What stands far from it (the "?" in the corner) does not pull it there.</summary>
    Rect2 UnderWords()
    {
        Vector2 from = Dark.Position, to = Dark.End; var reach = new Rect2(from - new Vector2(Fades.X, Fades.Y), Dark.Size + new Vector2(Fades.X + Fades.Z, Fades.Y + Fades.W)); foreach (var p in _now) if (p.Is == What.Words && p.At.Intersects(reach)) { from = new(MathF.Min(from.X, MathF.Floor((p.At.Position.X - 6) / 16) * 16), MathF.Min(from.Y, p.At.Position.Y - 6)); to = new(MathF.Max(to.X, MathF.Ceiling((p.At.End.X + 6) / 16) * 16), MathF.Max(to.Y, p.At.End.Y + 6)); }
        return new(from, to - from);
    }
    bool Same() { if (_now.Count != _drawn.Count) return false; for (int i = 0; i < _now.Count; i++) if (_now[i] != _drawn[i]) return false; return true; }

    // ---------------------------------------------------------------- what can stand on it

    public const int Letters = 16, High = 20; // of the letters, of a line
    /// <summary>How wide these words are. The same ones are asked for in every picture: what was measured once is kept.</summary>
    public static float Wide(string text, int size = Letters)
    {
        if (_wide.TryGetValue((text, size), out float w)) return w; if (_wide.Count > 2000) _wide.Clear(); return _wide[(text, size)] = Ui.WinFace.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
    }
    static readonly Dictionary<(string, int), float> _wide = new();
    public void Fill(float x, float y, float w, float h, Color ink) => _now.Add(new(What.Fill, new Rect2(x, y, w, h), ink, null, null, 0, 0, 0));
    public void Frame(Rect2 r, Color ink) => _now.Add(new(What.Frame, r, ink, null, null, 0, 0, 0));
    /// <summary>A line of words; x, y: its upper left corner, or its upper right one with right, or its middle.</summary>
    /// <summary>How wide the widest line is that has been written since Begin at this height or lower.</summary>
    public float Broad(float from) { float most = 0; foreach (var w in _now) if (w.Is == What.Words && w.At.Position.Y >= from) most = Math.Max(most, w.At.Size.X); return most; }
    public float Words(float x, float y, string text, Color ink, int size = Letters, bool right = false, bool middle = false) { float wide = Wide(text, size); _now.Add(new(What.Words, new Rect2(MathF.Round(right ? x - wide : middle ? x - wide / 2 : x), y, wide, size), ink, text, null, 0, 0, size)); return wide; }
    /// <summary>An icon in the four tones of its side.</summary>
    public void Picture(float x, float y, ImageTexture of, int scale = 1, float strong = 1, bool mirrored = false) { if (of != null) _now.Add(new(What.Picture, new Rect2(MathF.Round(x), MathF.Round(y), of.GetWidth() * scale, of.GetHeight() * scale), new Color(1, 1, 1, strong), null, of, mirrored ? 1 : 0, 0, 0)); }
    /// <summary>A bar: how full, in what colour.</summary>
    public void Bar(float x, float y, float w, float h, float full, Color ink) { float thin = Half(h), at = y + Half(h - thin); Fill(x, at, w, thin, Look.Line); if (full > 0) Fill(x, at, MathF.Max(1, MathF.Round(w * full)), thin, ink); }
    /// <summary>Half as thick, on whole pixels of the screen and never thinner than one (Paul, 26 December, 21:15).</summary>
    public float Half(float thick) => MathF.Max(1, MathF.Round(thick / 2 * _points)) / _points;
    /// <summary>A piece of an ellipse; from and to in degrees, clockwise from the right. dotted: as round dots so far apart.</summary>
    public void Arc(Vector2 mid, Vector2 r, float from, float to, float wide, Color ink, bool dotted = false) { if (Math.Abs(to - from) > 0.3f) _now.Add(new(dotted ? What.Dots : What.Arc, new Rect2(mid, r), ink, null, null, from, to, wide)); }
    public void Line(Vector2 a, Vector2 b, float wide, Color ink) => _now.Add(new(What.Line, new Rect2(a, b - a), ink, null, null, 0, 0, wide));

    public override void _Draw()
    {
        foreach (var p in _drawn) switch (p.Is)
            {
                case What.Fill: DrawRect(p.At, p.Ink); break;
                case What.Frame: { float thin = MathF.Max(1, MathF.Round(_points)) / _points; Vector2 a = (p.At.Position * _points).Round() / _points, b = (p.At.End * _points).Round() / _points; float wide = b.X - a.X, high = b.Y - a.Y; DrawRect(new Rect2(a, wide, thin), p.Ink); DrawRect(new Rect2(a.X, b.Y - thin, wide, thin), p.Ink); DrawRect(new Rect2(a.X, a.Y + thin, thin, high - 2 * thin), p.Ink); DrawRect(new Rect2(b.X - thin, a.Y + thin, thin, high - 2 * thin), p.Ink); break; } // four strips on whole pixels of the screen: in a window of 1280 x 800 a line of one point fell between two pixels, and one side of the frame was gone
                case What.Words: DrawString(Ui.WinFace, ((p.At.Position + new Vector2(0, p.Wide == Letters ? 15 : 27)) * _points).Round() / _points, /* on whole pixels of the screen, or the last row of the letters is cut off */ p.Text, HorizontalAlignment.Left, -1, (int)p.Wide, p.Ink); break;
                case What.Picture: DrawTextureRect((Texture2D)p.Of, p.From > 0 ? new Rect2(p.At.Position, new Vector2(-p.At.Size.X, p.At.Size.Y)) : p.At, false, p.Ink); break;
                case What.Line: DrawLine(p.At.Position, p.At.End, p.Ink, p.Wide); break;
                case What.Arc: { int n = Math.Max(4, (int)(Math.Abs(p.To - p.From) / 4)); var line = new Vector2[n + 1]; for (int i = 0; i <= n; i++) line[i] = On1(p, i / (float)n); DrawPolyline(line, p.Ink, Math.Max(p.Wide, 1 / _points), true); break; } // never thinner than a pixel of the screen
                case What.Dots: { float far = 0; var at = On1(p, 0); DrawRect(Dot(at), p.Ink); for (int i = 1; i <= 200; i++) { var next = On1(p, i / 200f); far += next.DistanceTo(at); at = next; if (far < p.Wide) continue; far = 0; DrawRect(Dot(at), p.Ink); } break; }
            }
        Rect2 Dot(Vector2 at) => new(((at - Vector2.One * 0.5f) * _points).Round() / _points, Vector2.One);
        static Vector2 On1(in Piece p, float share) { float a = Mathf.DegToRad(Mathf.Lerp(p.From, p.To, share)); return p.At.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * p.At.Size; }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } b) Pressed?.Invoke(this, At(b.Position), b); else if (e is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } m) Drawn?.Invoke(this, At(m.Position)); else if (e is not InputEventMouseMotion) Else?.Invoke(e); AcceptEvent();
    }
}

/// <summary>The shades of all these places in one piece: a rectangle for each, so that only the pixels cost something that are darker.</summary>
public sealed partial class SpaceShade : Control
{
    readonly SpacePane[] _all; readonly ShaderMaterial _dark = new() { Shader = SpaceLook.Shader("space_pane") }; readonly Vector4[] _place, _fades; readonly float[] _lit; Rect2[] _drawn = []; const int Holes = 8; readonly Vector4[] _holes = new Vector4[Holes]; readonly float[] _wide = new float[Holes]; int _open;
    public SpaceShade(params SpacePane[] all) { _all = all; Material = _dark; MouseFilter = MouseFilterEnum.Ignore; (_place, _fades, _lit) = (new Vector4[10], new Vector4[10], new float[10]); }
    SpaceShade() : this([]) { }
    public override void _Ready() => SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    /// <summary>Places where the shade is thin: middle, half width and height in points, and how wide open it is, 0 to 1. A ship under a panel shines through there; wide open only while the pointer is on it, or a fleet behind the list would leave no name readable (seen at the stop for a dying ship, 26 December).</summary>
    public IEnumerable<float> Opened { get { for (int i = 0; i < _open; i++) yield return _holes[i].Z; } }
    public void Open(IEnumerable<(Vector2 At, Vector2 Half, float Wide)> those) { _open = 0; foreach (var (at, half, wide) in those) if (_open < Holes) { _wide[_open] = wide; _holes[_open++] = new Vector4(at.X, at.Y, half.X, half.Y); } }
    public void Lay(float points)
    {
        var frame = new Rect2(Vector2.Zero, GetViewportRect().Size); var now = new Rect2[_all.Length]; for (int i = 0; i < _all.Length; i++)
        {
            var p = _all[i]; var d = p.Dark; _place[i] = new Vector4(d.Position.X, d.Position.Y, d.End.X, d.End.Y); _fades[i] = p.Fades; _lit[i] = d.HasArea() ? p.Lit : 0; now[i] = _lit[i] <= 0 ? default : new Rect2(d.Position - new Vector2(p.Fades.X, p.Fades.Y), d.Size + new Vector2(p.Fades.X + p.Fades.Z, p.Fades.Y + p.Fades.W)).Intersection(frame);
        }
        _dark.Put("place", _place); _dark.Put("fades", _fades); _dark.Put("lit", _lit); _dark.Put("many", _all.Length); _dark.Put("holes", _holes); _dark.Put("opened", _wide); _dark.Put("open", _open); _dark.Put("points", points); if (!now.AsSpan().SequenceEqual(_drawn)) { _drawn = now; QueueRedraw(); }
    }
    public override void _Draw() { for (int i = 0; i < _drawn.Length; i++) if (_drawn[i].HasArea()) DrawRect(_drawn[i], new Color(i / 255f, 0, 0)); }
    /// <summary>For the check: how much of the picture is more than half covered.</summary>
    public float Covers() { float all = 0; foreach (var p in _all) if (p.Lit > 0) all += new Rect2(p.Dark.Position - new Vector2(p.Fades.X, p.Fades.Y) / 2, p.Dark.Size + new Vector2(p.Fades.X + p.Fades.Z, p.Fades.Y + p.Fades.W) / 2).Intersection(new Rect2(Vector2.Zero, GetViewportRect().Size)).Area; return all / GetViewportRect().Area; }
}
