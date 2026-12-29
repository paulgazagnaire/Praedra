using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Everything solid of a place, and what is strewn between it. Stone is lit live: by the sun, by the glow of the place from below, by fire. What never changes comes finished: the shapes, the grain, and one picture of
/// the whole field as the sun sees it. That picture says how high over the gas the shadow at each spot reaches, so every rock shades itself and the others, and sixty rocks cost no more time at the start than six.
/// </summary>
public partial class SpaceBodies : Node3D
{
    /// <summary>What <see cref="Prepare"/> worked out beside the window.</summary>
    public sealed record Prepared(SpaceBody[] Bodies, StrewnLook[] Strewn, SpaceBake.Shade Shade, SpaceScars Scars);

    readonly List<ShaderMaterial> _mats = new(); readonly List<(Node3D Node, Vector3 Drift)> _drifting = new();
    /// <summary>All its materials: the scene tells them about the gas, the fire and the shadows.</summary>
    public IReadOnlyList<ShaderMaterial> Mats => _mats;
    readonly List<ShaderMaterial> _walls = new(); readonly Vector4[] _flames = new Vector4[12]; readonly float[] _burns = new float[12]; int _lit; // what is big enough to show whose engines burn beside it
    /// <summary>The engines of big ships that burn at this moment (order 144): where, how far their light reaches (metres), how bright. They light the stone and the ice beside them.</summary>
    public void Flames(List<(Vector3 At, float Reach, float Light)> all)
    {
        if (all.Count == 0 && _lit == 0) return; if (all.Count > _flames.Length) all.Sort((a, b) => (b.Reach * b.Light).CompareTo(a.Reach * a.Light)); int n = _lit = Math.Min(all.Count, _flames.Length);
        for (int i = 0; i < n; i++) { var p = all[i].At / SpaceLook.Unit; _flames[i] = new(p.X, p.Y, p.Z, all[i].Reach / SpaceLook.Unit); _burns[i] = all[i].Light; }
        foreach (var m in _walls) { m.Put("flames", _flames); m.Put("burns", _burns); m.Put("flame_n", n); }
    }

    public static Prepared Prepare(IEnumerable<SpaceBody> bodies, IEnumerable<StrewnLook> strewn)
    {
        var all = bodies.ToArray(); var few = strewn.ToArray(); foreach (var s in all.Where(b => b.Skin == null).Select(b => b.Stuff).Concat(few.Select(s => s.Stuff)).Distinct()) SpaceGrain.Of(s); foreach (var b in all.Where(b => b.Look is { Burst: true }).DistinctBy(b => b.Stuff)) SpaceGrain.Of(b.Stuff, b.Look); // the picture of ice in plates takes a second: not while somebody waits for the first picture
        var scars = Task.Run(() => new SpaceScars(all)); return new Prepared(all, few, Shade([.. all.Select(b => (b.Form, b.Place)), .. few.Where(s => s.Shades).SelectMany(s => s.At.Select(t => (s.Form, t)))]), scars.Result);
    }

    readonly SpaceBody[] _all; readonly Dictionary<(BodyStuff, BodyLook), ShaderMaterial> _struck = new(); static BodyLook LookOf(SpaceBody b) => b.Look ?? BodyLook.Of(b.Stuff);

    readonly List<MeshInstance3D> _great = new(); float _dot;

    /// <summary>
    /// A great rock may be off by one dot of the picture (SpaceForm's far versions): nobody sees less than a dot, and it is the small triangles that make its skin dear. space_body.gdshader forgives its shadow as much (`coarse`).
    /// Things with a skin of their own stay finer: their shaders do not forgive it.
    /// </summary>
    public void Dots(float dot) { if (dot == _dot) return; _dot = dot; foreach (var g in _great) g.LodBias = 1 / dot; }

    public SpaceBodies(Prepared p)
    {
        _all = p.Bodies;
        foreach (var kind in p.Bodies.GroupBy(b => (b.Stuff, Look: b.Skin != null ? null : b.Look ?? BodyLook.Of(b.Stuff), b.Skin)))
        {
            var mat = kind.Key.Skin?.Invoke() ?? Mat(kind.Key.Stuff, kind.Key.Look); if (kind.Key.Skin != null) _mats.Add(mat);
            foreach (var b in kind) { var node = new MeshInstance3D { Mesh = b.Form.Mesh, Transform = b.Place, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(node); if (kind.Key.Skin == null) _great.Add(node); }
        }
        foreach (var kind in p.Bodies.Where(SpaceScars.Grained).GroupBy(b => (b.Stuff, LookOf(b)))) // its own skin for the marks, and one mark deep inside a rock, so that it is ready before the first shell
        {
            _struck[kind.Key] = Mat(kind.Key.Stuff, kind.Key.Item2, "SCAR"); var b = kind.First(); AddChild(new MeshInstance3D { Mesh = SpaceStump.Seed(), Transform = b.Place * Transform3D.Identity.Scaled(Vector3.One * 0.001f), MaterialOverride = _struck[kind.Key], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        foreach (var s in p.Strewn)
        {
            var mat = Mat(s.Stuff, s.Look ?? BodyLook.Of(s.Stuff), Many(s)); mat.Put("haze_from", s.Haze.From); mat.Put("haze_gone", s.Haze.Gone); if (s.HazeInk is Vector3 ink) mat.Put("haze_ink", ink);
            float wide = s.At.Length == 0 ? 0 : s.At.Max(t => Math.Max(MathF.Abs(t.Origin.X), MathF.Abs(t.Origin.Z))), Patch = Math.Max(5000, wide / 2.5f);
            foreach (var part in s.At.GroupBy(t => (X: (int)MathF.Floor(t.Origin.X / Patch), Z: (int)MathF.Floor(t.Origin.Z / Patch))).OrderBy(g => g.Key)) // in patches: what is out of the picture costs nothing
            {
                var at = part.ToArray(); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = s.Form.Mesh, InstanceCount = at.Length }; var buf = new float[at.Length * 12];
                for (int i = 0; i < at.Length; i++) { var t = at[i]; for (int row = 0; row < 3; row++) { buf[i * 12 + row * 4] = t.Basis.X[row]; buf[i * 12 + row * 4 + 1] = t.Basis.Y[row]; buf[i * 12 + row * 4 + 2] = t.Basis.Z[row]; buf[i * 12 + row * 4 + 3] = t.Origin[row]; } }
                mm.Buffer = buf; var node = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, LodBias = Bias(at) }; AddChild(node); if (s.Drift != Vector3.Zero) _drifting.Add((node, s.Drift));
            }
        }
    }

    /// <summary>
    /// For the far versions of many stones drawn at once (SpaceForm): Godot picks one for all of them as if none were bigger than its shape, so their size has to go into LodBias, else they turn into dice.
    /// And eight times finer than a single rock: a crumb of two points must not lose one of them; it costs next to nothing.
    /// </summary>
    public static float Bias(Transform3D[] all) => 8 * MathF.Sqrt(all.Max(t => Math.Max(t.Basis.X.LengthSquared(), Math.Max(t.Basis.Y.LengthSquared(), t.Basis.Z.LengthSquared()))));

    /// <summary>What stone or ice is made of there, and what a mark on it is painted with. Null: it is a thing with a skin of its own, or no body at all.</summary>
    public (BodyStuff Stuff, BodyLook Look, Transform3D Place, ShaderMaterial Mark)? Grain(int stone) => stone >= 0 && stone < _all.Length && SpaceScars.Grained(_all[stone]) && _all[stone] is var b ? (b.Stuff, LookOf(b), b.Place, _struck[(b.Stuff, LookOf(b))]) : null;

    /// <summary>The layers of light they stand in, two at most: a rock sinks into them softly, what is strewn far below lies wholly in them.</summary>
    internal void Film(IReadOnlyList<(Texture2D Of, float At, float Feet)> films)
    {
        var at = Vector4.Zero; for (int i = 0; i < Math.Min(films.Count, 2); i++) { at[i * 2] = films[i].At / SpaceLook.Unit; at[i * 2 + 1] = SpaceLook.Unit / films[i].Feet; foreach (var m in _mats) m.Put(i == 0 ? "film_1" : "film_2", films[i].Of); }
        foreach (var m in _mats) m.Put("film_at", at);
    }

    /// <summary>Lets what drifts drift: t seconds since the battle began.</summary>
    public void Move(float t) { foreach (var (node, drift) in _drifting) node.Position = drift * t; }

    public static string[] Many(StrewnLook s) => s.At.Length > 20 ? ["STREWN", "PLAIN"] : ["STREWN"];
    ShaderMaterial Mat(BodyStuff stuff, BodyLook l, params string[] also) { var m = Paint(stuff, l, also); _mats.Add(m); if (!also.Contains("STREWN")) _walls.Add(m); return m; }
    /// <summary>The parts of its shader that this look needs (ShaderCheck asks too).</summary>
    public static string[] How(BodyStuff stuff, BodyLook l, params string[] also)
    {
        var how = also.ToList(); if (stuff == BodyStuff.Ice) how.Add("ICE"); if (l.Burst) how.Add("BURST"); if (l.Shine > 0) how.Add("SHINE"); if (l.Glow != Vector3.Zero || l.Ember != null) how.Add("GLOW"); if (l.Layers > 0) how.Add("LAYERS"); if (l.Mirrored != Vector3.Zero) how.Add("GLASS"); if (l.Silt != Vector3.Zero) how.Add("SILT"); return how.ToArray();
    }
    /// <summary>The skin of a stuff with this look, still without the light of the place.</summary>
    public static ShaderMaterial Paint(BodyStuff stuff, BodyLook l, params string[] also)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_body", How(stuff, l, also)) };
        m.Put("grain", SpaceGrain.Of(stuff, l)); m.Put("tone_dark", l.Dark); m.Put("tone_pale", l.Pale); m.Put("tone_dust", l.Dust); m.Put("dusty", l.Dusty); m.Put("edge_light", l.Edge); m.Put("bump", l.Bump);
        m.Put("shine", l.Shine); m.Put("tile", l.Tile); m.Put("glow", l.Glow); m.Put("inside", l.Inside); m.Put("layers", l.Layers); m.Put("mirrored", l.Mirrored); if (l.Silt != Vector3.Zero) m.Put("silt", l.Silt);
        if (l.Ember is var (a, b, ink, reach)) { m.Put("ember_a", a); m.Put("ember_b", b); m.Put("ember_ink", ink); m.Put("ember_reach", reach); } return m;
    }

    // ---------------------------------------------------------------- the field as the sun sees it

    const int Px = SpaceBake.ShadePx; const float Soft = 0.045f, SoftMost = 3.2f, Least = 0.12f; // a shadow's edge gets this much wider for every unit it falls, up to that; units of 45 m

    /// <summary>The shadows of all bodies: how much sun every spot of the gas gets, and up to what height over it (in SpaceBake.TopHigh) the shadow reaches.</summary>
    static SpaceBake.Shade Shade((SpaceForm Form, Transform3D Place)[] bodies)
    {
        var s = SpaceLook.Sun; float Gas = SpaceLook.GasY / SpaceLook.Unit; float cell = SpaceBake.Span / Px; var top = new float[Px * Px];
        var seen = new (Vector3[] Q, int[] Ix, int Low, int High)[bodies.Length]; // x, y: where on the gas its shadow falls (pixels); z: how high over it
        Parallel.For(0, bodies.Length, i =>
        {
            var b = bodies[i]; var place = b.Place; var q = new Vector3[b.Form.V.Length]; float low = 1e9f, high = -1e9f;
            for (int k = 0; k < q.Length; k++) { var p = place * b.Form.V[k] / SpaceLook.Unit; float up = p.Y - Gas, y = ((p.Z - s.Z / s.Y * up) / SpaceBake.Span + 0.5f) * Px; q[k] = new Vector3(((p.X - s.X / s.Y * up) / SpaceBake.Span + 0.5f) * Px, y, up); low = Math.Min(low, y); high = Math.Max(high, y); }
            seen[i] = (q, b.Form.Ix, (int)low, (int)high);
        });
        const int Band = 32;
        Parallel.For(0, Px / Band, band =>
        {
            int from = band * Band, to = from + Band - 1;
            foreach (var (q, ix, low, high) in seen)
            {
                if (high < from || low > to) continue;
                for (int t = 0; t < ix.Length; t += 3)
                {
                    Vector3 a = q[ix[t]], b = q[ix[t + 1]], c = q[ix[t + 2]]; if (a.Y < from && b.Y < from && c.Y < from || a.Y > to + 1 && b.Y > to + 1 && c.Y > to + 1 || a.Z < 0 && b.Z < 0 && c.Z < 0) continue;
                    float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); if (MathF.Abs(area) < 1e-9f) continue;
                    int y0 = Math.Max(from, (int)MathF.Ceiling(Math.Min(a.Y, Math.Min(b.Y, c.Y)) - 0.5f)), y1 = Math.Min(to, (int)(Math.Max(a.Y, Math.Max(b.Y, c.Y)) - 0.5f)), x0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)) - 0.5f)), x1 = Math.Min(Px - 1, (int)(Math.Max(a.X, Math.Max(b.X, c.X)) - 0.5f));
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f - a.X, py = y + 0.5f - a.Y, k1 = (px * (c.Y - a.Y) - py * (c.X - a.X)) / area, k2 = ((b.X - a.X) * py - (b.Y - a.Y) * px) / area; if (k1 < -1e-4f || k2 < -1e-4f || k1 + k2 > 1.0001f) continue;
                        float up = a.Z + k1 * (b.Z - a.Z) + k2 * (c.Z - a.Z); int i = y * Px + x; if (up > top[i]) top[i] = up;
                    }
                }
            }
        });
        // smaller and smaller copies: how much of a spot is covered, and how high the cover stands there
        const int Levels = 7; var cover = new float[Levels][]; var mean = new float[Levels][]; cover[0] = new float[Px * Px]; mean[0] = top; Parallel.For(0, Px, y => { for (int x = 0; x < Px; x++) cover[0][y * Px + x] = top[y * Px + x] > 0.02f ? 1 : 0; });
        for (int l = 1; l < Levels; l++)
        {
            int n = Px >> l, w = n * 2; float[] c0 = cover[l - 1], m0 = mean[l - 1], c = cover[l] = new float[n * n], m = mean[l] = new float[n * n];
            Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { int i = y * 2 * w + x * 2; float a = c0[i], b = c0[i + 1], d = c0[i + w], e = c0[i + w + 1], sum = a + b + d + e; c[y * n + x] = sum / 4; m[y * n + x] = sum <= 0 ? 0 : (a * m0[i] + b * m0[i + 1] + d * m0[i + w] + e * m0[i + w + 1]) / sum; } });
        }
        var light = new byte[Px * Px]; var along = new Vector2(s.X, s.Z).Normalized() / s.Y; var across = new Vector2(-s.Z, s.X).Normalized(); const int Tile = 32, Many = Px / Tile; float wide = SoftMost * 0.8f / cell; int far = (int)MathF.Ceiling(wide / s.Y / Tile) + 1;
        var taps = Taps.Select(t => across * t.X + along * t.Y).ToArray(); var nine = Nine.Select(t => (across * t.X + along * t.Y) * wide).ToArray(); float[] c5 = cover[5], m5 = mean[5], c2 = cover[2], m2 = mean[2];
        Parallel.For(0, Many * Many, tile =>
        {
            SpaceWork.GoesOn(); int cx = tile % Many, cy = tile / Many, tx = cx * Tile, ty = cy * Tile; bool any = false; // a tile is one spot of the fifth copy: where none stands so far round it, nothing takes any sun
            for (int y = Math.Max(0, cy - far); y <= Math.Min(Many - 1, cy + far) && !any; y++) for (int x = Math.Max(0, cx - far); x <= Math.Min(Many - 1, cx + far) && !any; x++) any = c5[y * Many + x] > 0;
            for (int y = ty; y < ty + Tile; y++) for (int x = tx; x < tx + Tile; x++)
            {
                float l = 1;
                if (any)
                {
                    float sum = 0, high = 0, c, h; foreach (var o in nine) { Look(c5, m5, 5, x + 0.5f + o.X, y + 0.5f + o.Y, out c, out h); sum += c; high += c * h; }
                    Look(c2, m2, 2, x + 0.5f, y + 0.5f, out c, out h); sum += c * 3; high += c * h * 3;
                    if (sum > 0.004f)
                    {
                        float r = Math.Clamp(Soft * (high / sum) / s.Y, Least, SoftMost), dark = 0, reach = r / cell; int level = Math.Clamp((int)MathF.Round(MathF.Log2(Math.Max(1, r * 0.42f / cell))), 0, 5); float[] cl = cover[level], ml = mean[level];
                        foreach (var t in taps) { Look(cl, ml, level, x + 0.5f + t.X * reach, y + 0.5f + t.Y * reach, out c, out _); dark += c; } l = 1 - Math.Min(1, dark / taps.Length);
                    }
                }
                light[y * Px + x] = (byte)(l * 255 + 0.5f);
            }
        });
        var high16 = new byte[Px * Px * 2]; Parallel.For(0, Px, y => { var row = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Half>(high16.AsSpan(y * Px * 2, Px * 2)); for (int x = 0; x < Px; x++) row[x] = (Half)(top[y * Px + x] / SpaceBake.TopHigh); });
        var li = Image.CreateFromData(Px, Px, false, Image.Format.R8, light); li.GenerateMipmaps(); return new SpaceBake.Shade(ImageTexture.CreateFromImage(li), ImageTexture.CreateFromImage(Image.CreateFromData(Px, Px, false, Image.Format.Rh, high16)));
    }
    /// <summary>How much of a spot of the picture is covered, and how high the cover stands there, in the copy number l.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    static void Look(float[] cover, float[] mean, int l, float x, float y, out float covered, out float high)
    {
        covered = high = 0; int n = Px >> l; float k = 1f / (1 << l); x = x * k - 0.5f; y = y * k - 0.5f; int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y); if (xi < 0 || yi < 0 || xi >= n - 1 || yi >= n - 1) return; float u = x - xi, v = y - yi; int i = yi * n + xi;
        float a = cover[i] * (1 - u) * (1 - v), b = cover[i + 1] * u * (1 - v), d = cover[i + n] * (1 - u) * v, e = cover[i + n + 1] * u * v, sum = a + b + d + e; if (sum <= 0) return; covered = sum; high = (a * mean[i] + b * mean[i + 1] + d * mean[i + n] + e * mean[i + n + 1]) / sum;
    }
    static readonly Vector2[] Taps = Disc(20), Nine = Disc(9);
    static Vector2[] Disc(int n) => Enumerable.Range(0, n).Select(i => { float a = i * 2.39996f, r = MathF.Sqrt((i + 0.5f) / n); return new Vector2(r * MathF.Cos(a), r * MathF.Sin(a)); }).ToArray();
}
