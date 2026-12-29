using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What lies behind the battle, far to near, each piece drawn by itself and so each with a speed of its own (order 72 C): the far sky and the stars, which only turn with the camera; planets and moons, real balls 60 to 100 km away.
/// The gas sheet with its veils lies in front of all this (space_gas.gdshader). All of it is worked out once while the battle loads; a picture only looks it up.
/// </summary>
public sealed partial class SpaceBackdrop : Node3D
{
    /// <summary>A planet's finished skin: its colours with the shadows of its mountains, and its clouds. Both show the half that the field sees (equal areas, <see cref="Span"/> radii of a flat map across).</summary>
    public sealed record Globe(SpacePlanet Planet, ImageTexture Ground, ImageTexture Cover, Basis Seen, Vector3 Axis);
    public sealed record Prepared(ImageTexture Far, ArrayMesh Stars, Globe[] Globes, SpaceShine[] Shines, Vector3 Sun, float Reach = 0.84f);

    const float Reach = 0.84f;    // the far sky's picture: a direction's x and z through 1 - y, from -this to this: straight down is its middle, 1 would be the horizon. The film's camera, 28 degrees low, sees 0.80 in a corner of its picture, the player's own 0.63
    const float FarMost = 0.5f;   // the brightest light it can hold (stored as a root, so that the dark keeps its steps)
    const float Span = 3.0f;      // a globe's map: 2 x sin(half the angle) from the middle, up to 97 degrees
    /// <summary>A world close below shows less of itself: its map holds what can be seen from anywhere 20 km round the middle of the field, and is finer for it.</summary>
    static float SpanOf(SpacePlanet p) { float far = Math.Max(p.At.Length() - 2000, p.Radius * 1.001f), seen = MathF.Acos(p.Radius / far) + MathF.Atan(20000 / far); return Math.Min(Span, 4 * MathF.Sin(seen / 2) * 1.03f); }
    const float HugeBox = 400000; // it is never left out for being far away

    /// <summary>Beside the window, under the bake's lock. had: the same place over another system, its far sky and its stars are the same.</summary>
    public static Prepared Prepare(SpaceSky sky, Prepared had = null)
    {
        var globes = sky.Planets.Select(p => Ball(p, p.Day ?? Side(p, sky.Sun.Way))).ToArray(); if (had != null) return had with { Globes = globes };
        if (sky.Own) return new Prepared(null, null, globes, [], sky.Sun.Way);
        var (plain, seen) = SpaceSky.Plain((sky.Gas ?? new GasLook()).Middle * 0.55f, new Vector3(0.030f, 0.016f, 0.020f), 3, 0.8f); var far = sky.Far ?? plain; var through = sky.StarsSeen ?? (sky.Far == null ? seen : null);
        return new Prepared(FarSky(far, ReachOf(sky)), StarField(sky.Stars, through, sky.Horizon), globes, sky.Shines.ToArray(), sky.Sun.Way, ReachOf(sky));
    }

    static ImageTexture Finish(int n, Image.Format f, byte[] d) { var im = Image.CreateFromData(n, n, false, f, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im); }
    static byte Root(float v) => (byte)Math.Clamp(MathF.Sqrt(Math.Max(v, 0)) * 255 + 0.5f, 0, 255);

    static float ReachOf(SpaceSky sky) => sky.Horizon ? 1.45f : Reach; // 1.45: twenty degrees above the horizon
    static ImageTexture FarSky(Func<Vector3, Vector3> far, float Reach)
    {
        const int N = 2048; var d = new byte[N * N * 3];
        Parallel.For(0, N, y => { for (int x = 0; x < N; x++) { float u = ((x + 0.5f) / N * 2 - 1) * Reach, v = ((y + 0.5f) / N * 2 - 1) * Reach, r = u * u + v * v; if (r < 0.02f || r > Reach * Reach) continue; var c = far(new Vector3(2 * u, r - 1, 2 * v) / (1 + r)) / FarMost; int i = (y * N + x) * 3; d[i] = Root(c.X); d[i + 1] = Root(c.Y); d[i + 2] = Root(c.Z); } });
        return Finish(N, Image.Format.Rgb8, d);
    }

    /// <summary>The stars as one mesh: four corners each, its direction as their place. Most lie in a band; the bright ones are few.</summary>
    static ArrayMesh StarField(StarsLook look, Func<Vector3, float> through, bool horizon)
    {
        int most = Math.Max(1, look.Many), n = most + most * 3 / 7 + (horizon ? most : 0); var pole = look.Pole.Normalized(); var v = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var c = new Color[n * 4]; var ix = new int[n * 6]; int k = 0;
        foreach (var b in new (int Seed, int Many, double From, double High)[] { (13, most, 0.42, 0.56), (14, most * 3 / 7, 0.18, 0.24), (15, horizon ? most : 0, -0.38, 0.56) }) // as many on each piece of sky; the second lot stands so near the horizon that only the film's low camera sees it
        {
            var r = SpaceLook.Rng(look.Seed * 7919 + b.Seed); int end = k + b.Many;
            for (int tries = 0; k < end && tries < b.Many * 40; tries++)
            {
                float y = -(float)(b.From + b.High * r()), a = (float)(r() * Math.Tau), s = MathF.Sqrt(1 - y * y); var d = new Vector3(s * MathF.Cos(a), y, s * MathF.Sin(a)); float off = d.Dot(pole) + 0.10f * (SpaceNoise.Cloud(d * 3 + Vector3.One * 40, 3) - 0.5f), band = MathF.Exp(-off * off / 0.045f), chance = (1 - look.Band) * 0.35f + look.Band * band; double dice = r(), big = r(), warm = r(), lit = r();
                if (dice > chance || through != null && lit > through(d)) continue;
                float light = 0.11f / MathF.Pow((float)big + 0.0009f, 0.68f); int size = light > 2.2f ? 3 : light > 0.8f ? 2 : 1; light = Math.Min(light, 3.2f) * look.Bright; // the light of many small ones and few big ones, as it is
                var tint = warm < 0.34 ? new Vector3(1.0f, 0.90f, 0.76f) : warm < 0.72 ? new Vector3(1, 0.97f, 0.93f) : new Vector3(0.80f, 0.90f, 1.0f); var ink = new Color(tint.X * light, tint.Y * light, tint.Z * light, size);
                for (int q = 0; q < 4; q++) { v[k * 4 + q] = d; uv[k * 4 + q] = new Vector2(q & 1, q >> 1); c[k * 4 + q] = ink; } int o = k * 4; ix[k * 6] = o; ix[k * 6 + 1] = o + 1; ix[k * 6 + 2] = o + 2; ix[k * 6 + 3] = o + 1; ix[k * 6 + 4] = o + 3; ix[k * 6 + 5] = o + 2; k++;
            }
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v[..(k * 4)]; arrays[(int)Mesh.ArrayType.TexUV] = uv[..(k * 4)]; arrays[(int)Mesh.ArrayType.Custom0] = c[..(k * 4)].SelectMany(q => new[] { q.R, q.G, q.B, q.A }).ToArray(); arrays[(int)Mesh.ArrayType.Index] = ix[..(k * 6)];
        var m = new ArrayMesh(); m.Fill(Mesh.PrimitiveType.Triangles, arrays, (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift)); return m;
    }

    // ---------------------------------------------------------------- planets

    /// <summary>The map's axes: z from the planet to the middle of the field; and the planet's own axis, leaning as one sees it.</summary>
    static (Basis Seen, Vector3 Axis) Turned(SpacePlanet p)
    {
        var z = (-p.At).Normalized(); var up = (Vector3.Up - z * z.Y).Normalized(); if (z.Y > 0.999f) up = Vector3.Forward; var x = up.Cross(z); float lean = Mathf.DegToRad(p.Lean), tip = Mathf.DegToRad(p.Ring?.Tip ?? p.Tip);
        return (new Basis(x, up, z), ((up * Mathf.Cos(lean) + x * Mathf.Sin(lean)) * Mathf.Cos(tip) + z * Mathf.Sin(tip)).Normalized());
    }

    /// <summary>The way to the sun for a moon that is never to be full (<see cref="SpaceMoon.Fullest"/>): as it stands across the line of sight, but no further behind the camera than that.</summary>
    static Vector3 Side(SpacePlanet p, Vector3 sun)
    {
        var to = -p.At.Normalized(); float full = to.Dot(sun); if (!p.Relief || full <= p.Fullest) return sun; var across = (sun - to * full).Normalized(); return across * MathF.Sqrt(1 - p.Fullest * p.Fullest) + to * p.Fullest;
    }

    static Globe Ball(SpacePlanet p, Vector3 sun)
    {
        if (p.Look != null) { var (lies, across) = Turned(p); return new Globe(p, p.Blown != null && !SpaceHome.Whole(p.Look) ? Dust(p, sun, lies, across) : null, null, lies, across); } // the graphics chip paints it (SpaceHome), but not the storm of dust that a place lays over it
        float big = p.Radius / p.At.Length(); int n = big > 0.16f ? 2048 : big > 0.07f ? 1024 : 512; var (seen, axis) = Turned(p); var e1 = axis.Cross(Math.Abs(axis.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(); var e2 = axis.Cross(e1); var skin = new SpaceGlobe(p); bool byNight = p.Towns > 0 || p.Shone != Vector3.Zero || p.Kind == PlanetKind.Lava; // else nobody sees more of the night side than that it is there
        var high = new float[n * n]; var cloud = p.Clouds > 0.01f ? new float[n * n] : null; var way = new Vector3[n * n]; var colour = new byte[n * n * 4];
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                float u = ((x + 0.5f) / n * 2 - 1) * Span / 2, v = -((y + 0.5f) / n * 2 - 1) * Span / 2, r2 = u * u + v * v; if (r2 > 2.45f) continue; if (r2 > 2.24f) { u *= 1.4967f / MathF.Sqrt(r2); v *= 1.4967f / MathF.Sqrt(r2); r2 = 2.24f; }
                float k = MathF.Sqrt(1 - r2 / 4); var d = seen.X * (u * k) + seen.Y * (v * k) + seen.Z * (1 - r2 / 2); int i = y * n + x; way[i] = d; if (p.Relief) continue; if (!byNight && d.Dot(sun) < -0.16f) { colour[i * 4] = colour[i * 4 + 1] = colour[i * 4 + 2] = 90; colour[i * 4 + 3] = 128; continue; } var q = new Vector3(d.Dot(e1), d.Dot(axis), d.Dot(e2)); var c = skin.At(q, out high[i]); if (cloud != null) cloud[i] = skin.Cloud(q);
                colour[i * 4] = Root(c.X); colour[i * 4 + 1] = Root(c.Y); colour[i * 4 + 2] = Root(c.Z);
            }
        });
        if (p.Relief) return new Globe(p, Finish(n, Image.Format.Rgba8, SpaceMoonSkin.Paint(p, sun, way, n, d => { float z = d.Dot(seen.Z), k = MathF.Sqrt(2 / Math.Max(1 + z, 0.05f)) / Span; return new Vector2(d.Dot(seen.X) * k + 0.5f, 0.5f - d.Dot(seen.Y) * k); })), null, seen, axis);
        // how much more or less sun a slope gets than the ball itself does there
        float Relief(float[] h, int x, int y, float tall)
        {
            int x0 = Math.Max(x - 1, 0), x1 = Math.Min(x + 1, n - 1), y0 = Math.Max(y - 1, 0), y1 = Math.Min(y + 1, n - 1); Vector3 P(int i) => way[i] * (1 + h[i] * tall); var a = P(y * n + x1) - P(y * n + x0); var b = P(y0 * n + x) - P(y1 * n + x); var m = a.Cross(b); if (m.LengthSquared() < 1e-14f) return 1; m = m.Normalized();
            float flat = way[y * n + x].Dot(sun), steep = m.Dot(sun); return Math.Clamp((Math.Max(steep, 0) + 0.06f) / (Math.Max(flat, 0) + 0.06f), 0, 2);
        }
        var cover = cloud == null ? null : new byte[n * n * 2];
        Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { int i = y * n + x; if (way[i] == default || !byNight && way[i].Dot(sun) < -0.16f) continue; colour[i * 4 + 3] = (byte)(Relief(high, x, y, skin.Tall) * 127.5f); if (cover != null) { cover[i * 2] = (byte)Math.Clamp(cloud[i] * 255, 0, 255); cover[i * 2 + 1] = (byte)(Relief(cloud, x, y, 0.010f) * 127.5f); } } });
        return new Globe(p, Finish(n, Image.Format.Rgba8, colour), cover == null ? null : Finish(n, Image.Format.Rg8, cover), seen, axis);
    }

    /// <summary>A storm of dust for a planet that the graphics chip paints (<see cref="SpacePlanet.Blown"/> over a system): r how thick, g the light on its heaps, b how light it is itself, a the thin dust over all of the world. It lies on the same map as the planet's own pictures.</summary>
    static ImageTexture Dust(SpacePlanet p, Vector3 sun, Basis seen, Vector3 axis)
    {
        const int n = 1536; float span = SpanOf(p), tall = 0.010f; var e1 = axis.Cross(Math.Abs(axis.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(); var e2 = axis.Cross(e1); var skin = new SpaceGlobe(p); var way = new Vector3[n * n]; var storm = new (float Dust, float Tone, float High, float Veil)[n * n]; var d = new byte[n * n * 4];
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                float u = ((x + 0.5f) / n * 2 - 1) * span / 2, v = -((y + 0.5f) / n * 2 - 1) * span / 2, r2 = u * u + v * v; if (r2 > 2.24f) continue; float k = MathF.Sqrt(1 - r2 / 4); var to = seen.X * (u * k) + seen.Y * (v * k) + seen.Z * (1 - r2 / 2); if (to.Dot(sun) < -0.16f) continue; // nobody sees it at night
                way[y * n + x] = to; storm[y * n + x] = skin.Over(new Vector3(to.Dot(e1), to.Dot(axis), to.Dot(e2)));
            }
        });
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x; var s = storm[i]; int x0 = Math.Max(x - 1, 0), x1 = Math.Min(x + 1, n - 1), y0 = Math.Max(y - 1, 0), y1 = Math.Min(y + 1, n - 1); float slope = 1; Vector3 P(int j) => way[j] * (1 + storm[j].High * tall);
                if (way[y * n + x0] != default && way[y * n + x1] != default && way[y0 * n + x] != default && way[y1 * n + x] != default) { var m = (P(y * n + x1) - P(y * n + x0)).Cross(P(y0 * n + x) - P(y1 * n + x)); if (m.LengthSquared() > 1e-14f) slope = Math.Clamp((Math.Max(m.Normalized().Dot(sun), 0) + 0.06f) / (Math.Max(way[i].Dot(sun), 0) + 0.06f), 0, 2); }
                byte B(float v) => (byte)Math.Clamp(v * 255 + 0.5f, 0, 255); d[i * 4] = B(s.Dust); d[i * 4 + 1] = B(slope / 2); d[i * 4 + 2] = B(s.Tone / 2); d[i * 4 + 3] = B(s.Veil);
            }
        });
        return Finish(n, Image.Format.Rgba8, d);
    }

    // ---------------------------------------------------------------- in the scene

    /// <summary>All its materials, for the scene's loop of shared uniforms.</summary>
    public List<ShaderMaterial> Mats { get; } = new();
    ShaderMaterial _starMat; (Vector3 At, float Radius)[] _globeAt = [];
    /// <summary>All but the stars is drawn in dots and small (<see cref="SpaceBehind"/>).</summary>
    public void Hang(SpaceBehind small, bool gas) { if (_starMat != null) _starMat.RenderPriority = gas ? -60 : -71; /* without gas a place may have a sheet of its own at -70 over them */ foreach (var n in new[] { _far, _globes, _shines }) small.Take(n); }
    /// <summary>One more ball that hides the stars.</summary>
    public void Ball(Vector3 at, float radius) => _globeAt = [.. _globeAt, (at, radius)];
    /// <summary>Before every picture: which part of the stars the planets hide from here.</summary>
    public void Follow(Vector3 eye) { if (_starMat == null) return; int n = Math.Min(6, _globeAt.Length); var b = new Vector4[6]; for (int i = 0; i < n; i++) { var to = _globeAt[i].At - eye; float far = to.Length(), k = _globeAt[i].Radius / far; to /= far; b[i] = new Vector4(to.X, to.Y, to.Z, MathF.Sqrt(Math.Max(0, 1 - k * k))); } _starMat.Put("balls", b); _starMat.Put("ball_n", n); }
    readonly Node3D _far = new(), _stars = new(), _globes = new(), _shines = new();
    /// <summary>Its pieces by name, for the price list and for a first drawing one by one.</summary>
    public IEnumerable<(string Name, Node3D Node)> Pieces => [("far sky", _far), ("stars", _stars), ("planets", _globes), ("shines", _shines)];

    public SpaceBackdrop(Prepared p)
    {
        foreach (var (_, n) in Pieces) AddChild(n); var box = new Aabb(Vector3.One * -HugeBox, Vector3.One * HugeBox * 2);
        ShaderMaterial Piece(Node3D root, Mesh mesh, string shader, int at, params string[] with) { var m = new ShaderMaterial { Shader = SpaceLook.Shader(shader, with), RenderPriority = at }; Mats.Add(m); root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = box, IgnoreOcclusionCulling = true }); return m; }
        var whole = new QuadMesh { Size = Vector2.One * 2 };
        _globeAt = p.Globes.Where(g => g.Planet.Look == null || !SpaceHome.Whole(g.Planet.Look)).Select(g => (g.Planet.At, g.Planet.Radius)).ToArray();
        if (p.Far != null) // else the place draws its own
        {
            var sky = Piece(_far, whole, "space_sky", -100); sky.Put("far_map", p.Far); sky.Put("reach", p.Reach); sky.Put("most", FarMost);
            _starMat = Piece(_stars, p.Stars, "space_star", -60); // over the gas and the planets, sharp
        }
        foreach (var s in p.Shines) { var m = Piece(_shines, whole, "space_shine", -92); m.Put("way", s.Way.Normalized()); m.Put("size", Mathf.Tan(Mathf.DegToRad(s.Size / 2))); m.Put("colour", s.Colour); m.Put("glow_wide", s.Reach); m.Put("glow", s.Glow); m.Put("beams", s.Beams); }
        int nth = 0; foreach (var g in p.Globes.OrderByDescending(g => g.Planet.At.Length())) // the far ones first
        {
            var l = g.Planet; const float U = SpaceLook.Unit; var with = new List<string>(); if (g.Cover != null) with.Add("CLOUDS"); if (l.Ring != null) with.Add("RING"); if (l.Air.LengthSquared() > 1e-8f) with.Add("AIR"); if (l.Look != null) { with.Add("HOME"); if (l.Shoals > 0) with.Add("SEA"); } else if (l.Kind == PlanetKind.Lava) with.Add("LAVA"); else if (l.Relief) with.Add("BARE"); if (l.IsMoon && l.Relief && l.Radius < 0.08f * l.At.Length()) with.Add("ROUND");
            if (l.Look is { } at && SpaceHome.Whole(at))
            {
                var flat = Piece(_globes, whole, "space_whole", -90 + Math.Min(nth++, 8)); flat.Put("ball", new Vector4(l.At.X / U, l.At.Y / U, l.At.Z / U, l.Radius / U)); flat.Put("map_x", g.Seen.X); flat.Put("map_y", g.Seen.Y); AddChild(new SpaceHome(flat, l, g.Seen, l.Day ?? p.Sun, Span)); continue;
            }
            if (l.Look is { OOn: true } or { EOn: true }) with.Add("BAND"); if (l.Look == null && l.Day != null) with.Add("OWN_DAY"); if (l.Shone != Vector3.Zero) with.Add("SHONE"); if (l.Struck != null) with.Add("STRUCK"); if (l.Look != null && g.Ground != null) with.Add("BLOWN");
            var m = Piece(_globes, whole, "space_planet", -90 + Math.Min(nth++, 8), [.. with]); m.Put("ball", new Vector4(l.At.X / U, l.At.Y / U, l.At.Z / U, l.Radius / U)); m.Put("map_x", g.Seen.X); m.Put("map_y", g.Seen.Y); m.Put("map_z", g.Seen.Z); float span = l.Look == null ? Span : SpanOf(l); m.Put("span", span);
            if (l.Look == null) m.Put("ground", g.Ground); if (g.Cover != null) m.Put("cover", g.Cover); m.Put("cloud_ink", l.CloudColour); m.Put("air", l.Air); m.Put("air_wide", l.AirWide); m.Put("dusk", l.Dusk); m.Put("dusk_wide", l.DuskWide); m.Put("bright", l.Bright); m.Put("towns", l.Towns); m.Put("lost", l.NightLost); m.Put("axis", g.Axis);
            if (l.Ring is { } ring) { m.Put("ring", new Vector4(ring.From, ring.To, ring.Thick, ring.Seed * 0.37f)); m.Put("ring_light", ring.Light); m.Put("ring_dark", ring.Dark); m.Put("noise", SpaceLook.Noise); }
            if (l.Look == null && l.Day is { } own) m.Put("day_from", own); if (l.Shone != Vector3.Zero) { m.Put("shone", l.Shone); m.Put("shone_from", l.ShoneFrom); } if (l.Struck is { } hit) { m.Put("struck_at", hit.At); m.Put("struck_wide", hit.Wide); m.Put("ripples", SpaceLook.GasMap); }
            if (l.Look != null) { var day = l.Day ?? p.Sun; m.Put("day_from", day); m.Put("torn", l.Torn); m.Put("drowned", l.Drowned); if (l.Torn > 0 || l.Drowned > 0) m.Put("wisps", SpaceLook.GasMap); if (g.Ground != null) { m.Put("storm", g.Ground); m.Put("sand", l.Colours[4]); m.Put("sand_thin", l.Colours[2]); } AddChild(new SpaceHome(m, l, g.Seen, day, span)); }
        }
    }
}
