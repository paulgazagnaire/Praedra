using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The thin glowing lines that lie flat on the field, and the names that curve along them (check L22). Blue is you, orange the enemy.
/// A name keeps to its circle but slides along it so that it never lies over a hull or over another name; when there is no such place it is not shown.</summary>
public partial class SpaceLines : Node3D
{
    readonly List<(Node3D ring, Node3D ship, float round)> _rings = new(); readonly List<Title> _words = new();
    readonly List<ShaderMaterial> _mats = new(); // one for each ring, in the same order
    readonly Dictionary<Node3D, float> _shown = new(); // ships of a battle: how much of them is in sight

    /// <summary>A word on its circle. at: where on the circle, in radians from the camera's side, to the right positive. fade 0 to 1.</summary>
    sealed class Title { public MeshInstance3D Node; public Node3D Ship; public ShaderMaterial Mat; public float R, Round, High, Wide, Best, At = float.NaN, Next, Fade = 1, Grow = 1, Aside, Room, Up = 1, Long = 1, Lying = 1, Leaning; public bool Near; public readonly Vector2[] Spots = new Vector2[7]; }
    /// <summary>A hull as the names see it: middle, way, half length and half width on the field, with room for its height as seen from the camera.</summary>
    readonly record struct Body(Vector2 At, Vector2 Way, float Long, float Wide, float Ring, Node3D Ship, float Half, float Beam, float Rise); // Half, Beam: without that room; Rise: how far its height reaches along the view

    /// <summary>The ring round a ship: four broken quarters, one for each side of the hull; for a big ship a thick piece shows the side that fires.</summary>
    public void Ship(Node3D ship, string name, bool you, float radius, float strength, bool thick)
    {
        var c = you ? SpaceLook.You : SpaceLook.Foe;
        Add(ship, radius, c * strength, 3.0f, true, 0, radius); if (thick) Add(ship, radius * 1.068f, c * strength * 0.9f, 5.8f, false, 1, radius);
        var pale = (c * 0.9f + Vector3.One * 0.42f) * 1.6f; // light, with only a breath of the side's colour: the ring says whose it is, the name has to be read on any ground
        float line = (2.0f + radius / SpaceLook.Unit * 0.07f) * SpaceLook.Unit; Word(ship, name.ToUpperInvariant(), radius * 1.1f + 47 + line * 0.45f, 0.12f, pale, line, true); _words[^1].Round = radius;
    }

    /// <summary>A labelled circle: how far a kind of gun reaches (check K2).</summary>
    public void Reach(Node3D ship, string word, bool you, float radius)
    {
        var c = you ? SpaceLook.You : SpaceLook.Foe;
        Add(ship, radius, c * 0.34f, 1.7f, false, 2); Word(ship, word, radius + 105, 0.21f, c * 0.9f + Vector3.One * 0.14f, 118, false);
    }

    /// <summary>The ring round a ship that is drawn smaller than its model (SpaceShipSize): the free space between hull and ring stays.</summary>
    static float Drawn(float radius) => (radius - SpaceScene.RingOff) * SpaceShipSize.Share + SpaceScene.RingOff;

    // kind: 0 quarters, 1 a thick arc ahead, 2 whole; hull: the ring's radius round a ship of full size, 0: it does not shrink with the ship
    void Add(Node3D ship, float r, Vector3 colour, float px, bool quarters, int kind, float hull = 0)
    {
        const int N = 192; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var round = new List<Vector2>(); var ix = new List<int>();
        for (int i = 0; i <= N; i++)
        {
            float a = Mathf.Tau * i / N; var d = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
            v.Add(d * r); v.Add(d * r); n.Add(d); n.Add(d); uv.Add(new Vector2(-1, px)); uv.Add(new Vector2(1, px)); float turn = i / (float)N * 4 + 0.5f; round.Add(new Vector2(turn, kind == 0 ? 1 : 0)); round.Add(round[^1]);
            if (i == N) break; float mid = (i + 0.5f) / N;
            if (kind == 0) { float q = Mathf.PosMod(mid * 4 + 0.5f, 1); if (q < 0.03f || q > 0.97f) continue; } // gaps at the four corners
            if (kind == 1 && Math.Abs(Mathf.PosMod(mid + 0.5f, 1) - 0.5f) > 0.105f) continue;
            int k = i * 2; ix.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = n.ToArray(); arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arrays[(int)Mesh.ArrayType.TexUV2] = round.ToArray(); arrays[(int)Mesh.ArrayType.Index] = ix.ToArray();
        var m = new ArrayMesh(); m.Fill(Mesh.PrimitiveType.Triangles, arrays);
        var mat = new ShaderMaterial { Shader = SpaceLook.Shader("space_line"), RenderPriority = 5 }; mat.Put("colour", colour); m.SurfaceSetMaterial(0, mat); _mats.Add(mat);
        var mi = new MeshInstance3D { Mesh = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 200 }; AddChild(mi); _rings.Add((mi, ship, hull));
    }

    /// <summary>A word laid flat along a circle around the ship, bent with it (scene.js "label"). It likes the camera's side of the circle best (near) or the far one;
    /// off: radians to the left of the middle. r and height in metres; the height is that of the line, a little more than that of the letters.</summary>
    void Word(Node3D ship, string text, float r, float off, Vector3 c, float height, bool near)
    {
        var tex = Letters(text); const int N = 40; var v = new Vector3[N * 2 + 2]; var uv = new Vector2[N * 2 + 2]; var ix = new List<int>();
        for (int i = 0; i <= N; i++)
        {
            for (int k = 0; k < 2; k++) uv[i * 2 + k] = new Vector2(i / (float)N, k); // space_word.gdshader bends it
            if (i < N) { int k = i * 2; ix.AddRange(new[] { k, k + 2, k + 3, k, k + 3, k + 1 }); }
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.TexUV] = uv; arrays[(int)Mesh.ArrayType.Index] = ix.ToArray();
        var m = new ArrayMesh(); m.Fill(Mesh.PrimitiveType.Triangles, arrays); var mat = new ShaderMaterial { Shader = SpaceLook.Shader("space_word"), RenderPriority = 12 }; mat.Put("word", tex); mat.Put("colour", c); m.SurfaceSetMaterial(0, mat);
        float big = r + height * 4; var mi = new MeshInstance3D { Mesh = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-big, -10, -big), new Vector3(2 * big, 20, 2 * big)) }; AddChild(mi);
        float wide = height * tex.GetWidth() / tex.GetHeight(); _words.Add(new Title { Node = mi, Ship = ship, Mat = mat, R = r, High = height, Wide = wide, Near = near, Best = near ? -off : Mathf.Pi - off });
    }

    /// <summary>A word in the game's own letters as a picture with smaller copies of itself, so that it stays clean when it is small on the screen.</summary>
    const int Dot = 4; /* a dot of the letters in that picture. The slant of the font's own N is three dots high: small and bent it is an H, and the Snare was called Share (the Admiral, 26 December, 13:15) */ static readonly string[] Slanted = ["##...##", "###..##", "###..##", "####.##", "##.#.##", "##.####", "##..###", "##..###", "##...##"];
    static ImageTexture Letters(string text)
    {
        const int Px = 64, High = 80; var size = new Vector2I(Px, 0); var im = Image.CreateEmpty(Px * text.Length + 16, High, false, Image.Format.Rgba8); float at = 4;
        if (Ui.OperatorBold is FontFile f)
        {
            float up = f.GetAscent(Px), down = f.GetDescent(Px), line = High / 2f + (up - down) / 2;
            foreach (char ch in text)
            {
                if (ch == 'N') { for (int y = 0; y < Slanted.Length; y++) for (int x = 0; x < Slanted[y].Length; x++) if (Slanted[y][x] == '#') im.FillRect(new Rect2I((int)at + (x + 1) * Dot, (int)line + (y - Slanted.Length) * Dot, Dot, Dot), Colors.White); at += (Slanted[0].Length + 2) * Dot; continue; }
                int g = f.GetGlyphIndex(Px, ch, 0); f.RenderGlyph(0, size, g); int page = f.GetGlyphTextureIdx(0, size, g);
                if (page >= 0) { var sheet = f.GetTextureImage(0, size, page); var rect = f.GetGlyphUVRect(0, size, g); var o = f.GetGlyphOffset(0, size, g); sheet.Convert(Image.Format.Rgba8); im.BlendRect(sheet, new Rect2I((Vector2I)rect.Position, (Vector2I)rect.Size), new Vector2I((int)(at + o.X), (int)(line + o.Y))); }
                at += f.GetCharSize(ch, Px).X;
            }
        }
        var cut = Image.CreateEmpty((int)at + 4, High, false, Image.Format.R8); for (int y = 0; y < High; y++) for (int x = 0; x < cut.GetWidth(); x++) cut.SetPixel(x, y, new Color(im.GetPixel(x, y).A, 0, 0));
        cut.GenerateMipmaps(); return ImageTexture.CreateFromImage(cut);
    }

    /// <summary>Follows the ships and lays the names out for this camera; dt 0 (a still) lays them out at once, without a fade. scale: screen pixels in one pixel of a picture 1,920 wide; metre: screen pixels in a metre at the middle of the field; all: every hull in the picture;
    /// taken: other lines' names that are already laid out.</summary>
    public void Follow(float cameraYaw, float scale, float metre, float dt, IEnumerable<SpaceShip> all, SpaceLines first = null)
    {
        foreach (var (ring, ship, round) in _rings) { ring.Position = ship.Position; ring.Rotation = new Vector3(0, ship.Rotation.Y, 0); ring.Visible = ship.Visible; if (round > 0) ring.Scale = Vector3.One * (Drawn(round) / round); }
        foreach (var w in _words) if (w.Round > 0) w.R = Drawn(w.Round) * 1.1f + 47 + w.High * 0.45f;
        _below.Clear(); foreach (var s in all) if (s.Index >= 0) { _shown[s.Node] = s.Shown * Strong; if (Under != null) _below[s.Node] = s.InSight ? Under(s.Index) * scale / (Eye.Metre(s.Node.Position) * Eye.Lying(s.Node.Position)) : -1; }
        for (int i = 0; i < _rings.Count; i++) if (_shown.TryGetValue(_rings[i].ship, out float shown)) { _rings[i].ring.Visible &= shown > 0; _mats[i].Put("fade", shown); }
        if (Full != null) { _full.Clear(); foreach (var s in all) if (s.Index >= 0) _full[s.Node] = Full(s.Index); for (int i = 0; i < _rings.Count; i++) if (_full.TryGetValue(_rings[i].ship, out float full)) _mats[i].Put("full", full); }
        foreach (var m in _mats) m.Put("screen_scale", scale);
        _bodies.Clear(); var from = _toCamera = new Vector2(Mathf.Sin(cameraYaw), Mathf.Cos(cameraYaw));
        foreach (var s in all)
        {
            if (!s.Node.Visible) continue; var f = s.Forward; var way = new Vector2(f.X, f.Z).Normalized(); float big = s.Flight?.Scale ?? 1, rise = s.Kind.Size.Y * big * 0.5f * Eye.Leans(s.Node.Position), along = Math.Abs(way.Dot(from));
            _bodies.Add(new Body(Flat(s.Node), way, s.Long * 0.5f + rise * along, s.Kind.Size.X * big * 0.5f + rise, SpaceScene.SideRing(s), s.Node, s.Long * 0.5f, s.Kind.Size.X * big * 0.5f, rise));
        }
        _laid.Clear(); if (first != null) foreach (var w in first._words) if (w.Node.Visible) _laid.Add(w);
        foreach (var w in _words)
        {
            float seen = _shown.TryGetValue(w.Ship, out float some) ? some : 1; w.Room = _below.GetValueOrDefault(w.Ship); if (w.Room < 0) seen = 0; /* on the player's screen the name of a lost ship goes at once: a mark with words of its own takes its place */ if (!w.Ship.Visible || seen <= 0) { w.Node.Visible = false; w.At = float.NaN; continue; }
            (metre, w.Lying, w.Leaning) = (Eye.Metre(w.Ship.Position), Eye.Lying(w.Ship.Position), Eye.Leaning(w.Ship.Position)); w.Grow = Math.Max(MathF.Pow(Math.Max(1, metre / (Playing * scale)), 0.54f - 1), Math.Max(Least * scale, 21) / Math.Max(1e-6f, w.High * metre)); // closer than at the playing distance it grows more slowly than the ship, 1.6 times from 10 km to 4.2 km as in the target pictures; in the widest view, and in a small window, it stays large enough to read
            if (float.IsNaN(w.At) || dt <= 0 && !Free(w, w.At, cameraYaw, 20, out _)) { w.At = w.Next = Pick(w, cameraYaw); w.Fade = 1; }
            else if (w.Next == w.At)
            {
                float now = w.At == Nowhere ? Never : Cost(w, w.At, cameraYaw, 20); bool sooner = now >= Covered; if (now < Never && Open != null && now > 0.3f) w.Aside += dt; else w.Aside = 0;
                if (now >= Never || w.Aside > (sooner ? 0.3f : 1.5f)) { w.Aside = 0; float p = Pick(w, cameraYaw); if (p != w.At && (now >= Never || p != Nowhere && Cost(w, p, cameraYaw, 55) < now - 0.25f)) { w.Next = p; if (w.At == Nowhere) { w.At = p; w.Fade = 0; } } } // it had to step aside, or something lies over it, and it could lie better
            }
            if (w.Next != w.At) { w.Fade -= dt / 0.12f; if (w.Fade <= 0) { w.At = w.Next = Pick(w, cameraYaw); w.Fade = 0; } } else w.Fade = Math.Min(1, w.Fade + dt / 0.2f);
            bool shown = w.At != Nowhere && Free(w, w.At, cameraYaw, 0, out _); w.Node.Visible = shown; if (!shown) continue; _laid.Add(w);
            w.Node.Position = w.Ship.Position; w.Node.Rotation = new Vector3(0, cameraYaw, 0); bool near = Math.Abs(w.At) < Mathf.Pi / 2;
            (w.Up, w.Long) = Lifts(w.Lying, w.At); w.Mat.Put("place", new Vector4(w.R + (w.Grow * w.Up - 1) * w.High * 0.5f, w.At, w.High * w.Grow * w.Up, w.Wide * w.Grow * w.Long)); w.Mat.Put("near", near ? 1f : -1f); w.Mat.Put("aside", w.Leaning); w.Mat.Put("upright", new Vector4(Stood(w.Lying), w.Lying, w.High * w.Grow * Common, w.Wide * w.Grow)); w.Mat.Put("fade", w.Fade * seen);
        }
    }

    /// <summary>How strongly names and rings stand there, 0: not at all, as long as a place shows itself before a fight (order 188).</summary>
    public float Strong = 1;
    /// <summary>How full the shield of this ship is, 0 to 1: its ring closes and breaks up with it. Nothing: every ring is whole.</summary>
    public Func<int, float> Full; readonly Dictionary<Node3D, float> _full = new();
    const float Playing = 0.192f; // screen pixels in a metre at the playing distance, 10 km across a picture 1,920 wide
    const float Nowhere = 99; readonly List<Body> _bodies = new(); readonly List<Title> _laid = new();
    static readonly float[] Slides = { 0, 0.14f, -0.14f, 0.28f, -0.28f, 0.42f, -0.42f, 0.56f, -0.56f, 0.72f, -0.72f, 0.9f, -0.9f, 1.08f, -1.08f };

    /// <summary>The best free place on the circle: near the middle of the side it likes, then of the other side; outside other ships' rings if it can be.</summary>
    float Pick(Title w, float yaw)
    {
        float best = Nowhere, least = Never;
        for (int side = 0; side < 2; side++) foreach (float d in Slides)
        {
            float at = side == 0 ? w.Best + d : Mathf.Pi - w.Best + d; if (at > Mathf.Pi) at -= Mathf.Tau; if (Math.Abs(Math.Abs(at) - Mathf.Pi / 2) < 0.30f) continue;
            if (Math.Abs(d) + side * Across >= least) continue; float cost = Cost(w, at, yaw, 55); if (cost < least) { least = cost; best = at; }
        }
        return best;
    }

    const float Never = 1e9f, Covered = 9, Across = 1.3f; // costs: no room there, something lies over it, the other side of the ring
    /// <summary>How badly a name lies there: how far from the middle of its side, on which side, in how much of another ship's ring, and whether something covers it.</summary>
    float Cost(Title w, float at, float yaw, float room)
    {
        bool other = Math.Cos(at) * Math.Cos(w.Best) < 0; float d = Math.Abs(Mathf.AngleDifference(at, other ? Mathf.Pi - w.Best : w.Best)), cost = d + (other ? Across : 0); if (!Free(w, at, yaw, room, out float crowded)) return Never;
        return cost + crowded + (Open != null && d > 0.6f ? 1 : 0) + (Hidden(w) ? Covered : 0);
    }

    /// <summary>The height of a name's line at least, in pixels of a picture 1,920 wide: the letters are not quite half of it. On the player's screen no letter is smaller than a sixtieth of the picture (review 53).</summary>
    public float Least = 17;
    /// <summary>Whether that place on the field can be seen: in the picture and not under a panel. Nothing: every place can.</summary>
    public Func<Vector3, bool> Open; /// <summary>Whether the ship itself stands in the picture and under no panel; one in the mere shade of a panel gets the side on which its name can be read.</summary>
    public Func<Vector3, bool> Stands;
    /// <summary>How much room the bars of this ship take beyond its name, in pixels of a picture 1,920 wide. Nothing: there are none.</summary>
    public Func<int, float> Under; readonly Dictionary<Node3D, float> _below = new();
    /// <summary>Where the camera stands and which way is back from what it looks at; Pixels: what a thing as big as it is far off takes of the picture. Set before <see cref="Follow"/>.</summary>
    public readonly record struct Seen(Vector3 At, Vector3 Back, float Pixels)
    {
        float Deep(Vector3 at) => Math.Max(1, (At - at).Dot(Back));
        /// <summary>Screen pixels in a metre there.</summary>
        public float Metre(Vector3 at) => Pixels / Deep(at);
        /// <summary>How high a circle on the field shows there, as a share of its width.</summary>
        public float Lying(Vector3 at) => Math.Clamp((At.Y - at.Y) / Deep(at), 0.05f, 1);
        /// <summary>The lines of the field that run towards the camera lean to the side in the picture, the more the farther from its middle and the lower one looks: so far to the right for one step down.</summary>
        public float Leaning(Vector3 at) => Math.Clamp(((at.X - At.X) * Back.Z - (at.Z - At.Z) * Back.X) / Math.Max(1, At.Y - at.Y), -8, 8);
        /// <summary>How many metres behind it the point of the field lies that a thing one metre over the field covers.</summary>
        public float Leans(Vector3 at) => new Vector2(At.X - at.X, At.Z - at.Z).Length() / Math.Max(1, At.Y - at.Y);
    }
    public Seen Eye;
    /// <summary>Seen from low down (order 208) all that lies on the field is foreshortened, and a name before the bow would be a smear: it is made so much higher and longer that its letters show as they do from the common height. On the field's common view: 1 and 1.</summary>
    static (float Up, float Long) Lifts(float lying, float at)
    {
        if (lying >= Common) return (1, 1); float s = Mathf.Sin(at), c = Mathf.Cos(at); s *= s; c *= c; float was = Common * Common, now = lying * lying; return (Mathf.Sqrt((s + was * c) / (s + now * c)), Mathf.Sqrt((c + was * s) / (c + now * s)));
    }
    /// <summary>From low down a name that lies flat on the field is a smear as soon as it slides away from the middle of its circle: "MANDATE" on its side, "RAKE" pulled apart (The Dust Ring, 27 December). There it keeps to its circle, but its letters stand up in the picture, square to the line they stand on. 0: it lies as on the field's common view; 1: it stands.</summary>
    static float Stood(float lying) => Math.Clamp((Common - lying) / 0.12f, 0, 1);
    /// <summary>The same as in space_word.gdshader: the middle of the word's line, so far along it (-0.5 to 0.5), seen from the ship: to the right and towards the camera, in metres on the field; and which way its letters stand there, as long as half a line is high.</summary>
    static (Vector2 At, Vector2 Up) Standing(Title w, float at, float along)
    {
        float f = w.Lying, t = w.Leaning, round = w.R - w.High * 0.5f, s = Mathf.Sin(at), c = Mathf.Cos(at), e = c - f * t * s, runs = Mathf.Sqrt(e * e + f * f * s * s), wide = w.Wide * w.Grow, from = Mathf.Atan2(f * s, e), bend = Math.Min(f / (round * runs * runs * runs), Bent / wide), to = from + bend * (c > 0 ? 1 : -1) * along * wide;
        var up = new Vector2(Mathf.Sin(to), Mathf.Cos(to)) * (w.High * w.Grow * Common * 0.5f); var p = new Vector2(s + f * t * c, f * c) * round + new Vector2(Mathf.Sin(to) - Mathf.Sin(from), Mathf.Cos(to) - Mathf.Cos(from)) / bend + up; Vector2 OnField(Vector2 v) => new(v.X - v.Y * t, v.Y / f); return (OnField(p), OnField(up));
    }
    /// <summary>The way on the field that goes straight down in the picture there, towards the camera.</summary>
    static Vector2 Upwards(Title w, Vector2 back) => back - new Vector2(back.Y, -back.X) * (w.Leaning * w.Lying);
    const float Bent = 0.9f; // radians, from the first letter to the last: round the flat end of a small circle a long name was bent like a hook
    const float Common = 0.66f; // the least there is of it in the picture from 52 degrees: at its far edge
    Vector2 _toCamera; /// <summary>The point of the plane that lies behind a ship for the camera: the ship's own place, but for one that has risen over a friend (SpaceLevels).</summary>
    Vector2 Flat(Node3D ship) => new Vector2(ship.Position.X, ship.Position.Z) - _toCamera * (ship.Position.Y * Eye.Leans(ship.Position));
    bool Hidden(Title w) { if (Open == null || !(Stands ?? Open)(w.Ship.Position)) return false; var o = Flat(w.Ship); bool stands = Stood(w.Lying) > 0.5f; foreach (var q in w.Spots) { var high = stands ? Upwards(w, _toCamera) * (w.High * w.Grow * 0.36f * Common / w.Lying) : (q - o).Normalized() * (w.High * w.Grow * w.Up * 0.36f); if (!Open(new Vector3(q.X + high.X, 0, q.Y + high.Y)) || !Open(new Vector3(q.X - high.X, 0, q.Y - high.Y))) return true; } return false; } // where Free last looked; a ship that is out of the picture keeps its name where it is

    const float Crowds = 0.3f, BarsWide = 1.2f; // what each spot inside another ship's ring costs: with half of them there the other side is better; half the bars' width against their room
    /// <summary>Whether a name could lie there with this much room (metres) to every hull and every name laid out before it. crowded: how much of it would lie inside another ship's ring.</summary>
    const float Deck = 0.6f; // a name over the deck of a friend its ship is just passing over: only when there is no place beside the hulls, but better than none
    static bool Above(Title w, Body b) => w.Ship.Position.Y > b.Ship.Position.Y + 40;
    /// <summary>From a point of the field to a hull as it looks in the picture: what lies along the view is foreshortened there. In metres across the picture; nothing: over it.</summary>
    float Beside(Body b, Vector2 p, float yaw)
    {
        var right = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw)); var near = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)) * Eye.Lying(b.Ship.Position); Vector2 Seen(Vector2 v) => new(v.Dot(right), v.Dot(near)); var l = Seen(b.Way * b.Half); var w = Seen(b.Way.Orthogonal() * b.Beam); float least = 1e9f; Span<Vector2> c = [l + w, l - w, -l - w, -l + w];
        for (int k = -2; k <= 2; k++) // its deck, its keel and what lies between them
        {
            var e = p - b.At + new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)) * (b.Rise * k / 2f); if (Math.Abs(e.Dot(b.Way)) < b.Half && Math.Abs(e.Cross(b.Way)) < b.Beam) return 0; var at = Seen(e); for (int i = 0; i < 4; i++) { var a = c[i]; var side = c[(i + 1) % 4] - a; least = Math.Min(least, (a + side * Math.Clamp((at - a).Dot(side) / Math.Max(1e-3f, side.LengthSquared()), 0, 1)).DistanceTo(at)); }
        }
        return least;
    }
    bool Free(Title w, float at, float yaw, float room, out float crowded)
    {
        crowded = 0; var (up, along) = Lifts(w.Lying, at); float high = w.High * w.Grow * up, r = w.R + (w.Grow * up - 1) * w.High * 0.5f, half = high * 0.36f, wide = w.Wide * w.Grow * along * 0.5f; var o = Flat(w.Ship);
        Body? own = null; foreach (var b in _bodies) if (b.Ship == w.Ship) own = b; float gap = own is { } me ? r - me.Ring : 0, mine = -1;
        if (own is { } hull && hull.Ring > 0) { var middle = new Vector2(Mathf.Sin(yaw + at), Mathf.Cos(yaw + at)) * r; if (Stood(w.Lying) is > 0 and var some) { var (m, _) = Standing(w, at, 0); middle = middle.Lerp(new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw)) * m.X + new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)) * m.Y, some); } mine = Beside(hull, o + middle, yaw); }
        float stood = Stood(w.Lying); var right = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw)); var back = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)); Vector2 On(Vector2 v) => right * v.X + back * v.Y;
        for (int i = 0; i < 7; i++)
        {
            float a = yaw + at + (i / 3f - 1) * (wide - half) / r; var p = o + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r; if (stood > 0) p = p.Lerp(o + On(Standing(w, at, (i / 3f - 1) * 0.42f).At), stood); w.Spots[i] = p;
            foreach (var b in _bodies)
            {
                var e = p - b.At; float x = Math.Max(0, Math.Abs(e.Dot(b.Way)) - b.Long), y = Math.Max(0, Math.Abs(e.Cross(b.Way)) - b.Wide), far = half + room; if (x * x + y * y < far * far) { if (!Above(w, b)) return false; crowded += Deck; }
                if (b.Ship == w.Ship) continue; float off = e.Length() - b.Ring; if (off < 0) crowded += Crowds; else if (off < gap * 2 && mine >= 0) crowded += Crowds * 0.6f; // just outside another ship's ring it reads as the name of that one
                if (i == 3 && mine >= 0 && off < mine * 2 && Beside(b, p, yaw) < mine * (room > 0 ? 1.15f : 1) && Beside(b, own.Value.At, yaw) > 0) return false; // two hulls over one another have no side of their own. Never nearer to another ship than to its own, rather no name at all (the Admiral, 26 December, 14:08)
            }
            foreach (var n in _laid) { if (n == w) continue; float far = half + n.High * n.Grow * n.Up * 0.36f + room; foreach (var q in n.Spots) if ((p - q).LengthSquared() < far * far) return false; }
        }
        // the bars beyond the name, as wide as they are drawn: three spots are enough
        if (w.Room > 0) for (int i = -1; i <= 1; i++)
        {
            float a = yaw + at, far = r + half + w.Room * 0.5f; var p = (o + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * far).Lerp(w.Spots[3] + Upwards(w, back) * ((Mathf.Cos(at) > 0 ? 1 : -1) * (half + w.Room * 0.5f)), stood) + new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw)) * (i * w.Room * BarsWide);
            foreach (var b in _bodies) if (b.Ship != w.Ship) { var e = p - b.At; if (Math.Abs(e.Dot(b.Way)) < b.Long + w.Room * 0.5f && Math.Abs(e.Cross(b.Way)) < b.Wide + w.Room * 0.5f) { if (!Above(w, b)) return false; crowded += Deck; } if (e.LengthSquared() < b.Ring * b.Ring) crowded += Crowds; }
        }
        return true;
    }

    /// <summary>How far a ship's ring and its name reach from its middle, wherever on the ring the name lies: metres.</summary>
    public float Round(Node3D ship) { float far = 0; foreach (var w in _words) if (w.Ship == ship && w.Near) far = Math.Max(far, w.R + (w.Grow * w.Up - 1) * w.High * 0.5f + w.High * w.Grow * w.Up * 0.36f); return far; }

    /// <summary>The names as they lie now, for the checks: the corners of each on the field, and the ship it belongs to.</summary>
    public IEnumerable<(Node3D ship, Vector2[] spots, float half, float lit)> Laid() { foreach (var w in _words) if (w.Node.Visible) yield return (w.Ship, w.Spots, w.High * w.Grow * w.Up * 0.36f, w.Fade); }
}
