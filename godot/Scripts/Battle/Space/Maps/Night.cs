using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Night Side: low over a world of cities, at night. Webs of light, dark seas, a storm that flickers, an aurora, and along the edge of the world the line of dawn that comes up slowly.</summary>
public sealed class Night : SkyPlace
{
    public override string Id => "night";
    public override string Title => "Night Side";
    public override string Words => "Nearly nothing to hide behind. Five rocks in the middle, and whoever holds them holds the field.";
    /// <summary>The light of a moon, and of the cities below.</summary>
    public override SunLook Sun => new() { From = 38, Up = 34, Colour = new(0.62f, 0.70f, 0.74f), Above = new(0.036f, 0.052f, 0.064f), Below = new(0.095f, 0.080f, 0.070f) };
    public override GasLook Gas => new() { Deep = new(0.0022f, 0.0040f, 0.0050f), Middle = new(0.0080f, 0.0140f, 0.0160f), Bright = new(0.040f, 0.066f, 0.070f), Open = 0.80f, Amount = 0.5f, Shore = 0.16f, Veils = 0, Seed = 5 };
    public override bool Pebbles => false;

    SpaceBody[] _rocks; public override IEnumerable<SpaceBody> Bodies() => _rocks ??= Five().ToArray();
    static IEnumerable<SpaceBody> Five()
    {
        yield return new SpaceBody(SpaceForms.Rock(23, 48), BodyStuff.Stone, new Vector3(-650, -90, -420), 520, new Vector3(0.1f, 0.35f, 0.12f));
        yield return new SpaceBody(SpaceForms.Metal(17, 44), BodyStuff.Metal, new Vector3(560, -60, -780), 400, new Vector3(0.3f, 1.3f, -0.2f));
        yield return new SpaceBody(SpaceForms.Rock(95, 44, new Vector3(0.85f, 0.8f, 1.25f)), BodyStuff.Stone, new Vector3(820, -70, 360), 470, new Vector3(-0.2f, 2.4f, 0.3f));
        yield return new SpaceBody(SpaceForms.Rubble(41, 40), BodyStuff.Rubble, new Vector3(-240, -40, 850), 340, new Vector3(0.1f, 3.6f, 0.1f));
        yield return new SpaceBody(SpaceForms.Rock(183, 40), BodyStuff.Stone, new Vector3(-1200, -40, 450), 300, new Vector3(0.5f, 5.2f, 0.2f));
    }

    // ---------------------------------------------------------------- the world: kilometres. It is a small world and near, so that it slides under the field
    const float R = 168, High = 26, Lean = 18, Reach = 118; // its middle lies towards a camera at 0 degrees: there one sees over its edge
    static readonly Vector3 Middle = new Vector3(0, -Mathf.Cos(Mathf.DegToRad(Lean)), Mathf.Sin(Mathf.DegToRad(Lean))) * (R + High);

    static float Land(float x, float y) { float wx = SkyNoise.Layers(x * 0.03f, y * 0.03f, 1.7f, 4) - 0.5f, wy = SkyNoise.Layers(x * 0.03f, y * 0.03f, 7.7f, 4) - 0.5f; return SkyNoise.Layers(x * 0.021f + 1.2f * wx + 4, y * 0.021f + 1.2f * wy, 3.3f, 7, 0.55f) - 0.485f; }

    static ImageTexture Bake(int n)
    {
        var land = new float[n * n]; float px = 2 * Reach / n; Parallel.For(0, n, j => { for (int i = 0; i < n; i++) land[j * n + i] = Land((i + 0.5f) * px - Reach, (j + 0.5f) * px - Reach); });
        float Ground(Vector2 p) { int i = (int)((p.X + Reach) / px), j = (int)((p.Y + Reach) / px); return i < 0 || j < 0 || i >= n || j >= n ? -1 : land[j * n + i]; }
        // how densely people live, on a coarser picture: along the coasts, round a few great cities, in fingers, never evenly
        var r = SpaceLook.Rng(4711); float F() => (float)r(); var towns = new List<(Vector2 At, float Wide)>();
        for (int i = 0; i < 9000 && towns.Count < 150; i++)
        {
            var p = new Vector2(F() * 2 - 1, F() * 2 - 1) * Reach; float g = Ground(p), wide = towns.Count < 16 ? 9 + 11 * F() : 1.2f + 5 * F() * F(); if (g < 0.004f || g > 0.09f && F() < 0.7f) continue; if (towns.Any(t => (t.At - p).Length() < 0.95f * (t.Wide + wide))) continue; towns.Add((p, wide));
        }
        int c = n / 4; var live = new float[c * c]; Parallel.For(0, c, j =>
        {
            for (int i = 0; i < c; i++)
            {
                var p = new Vector2((i + 0.5f) * 8 * Reach / n - Reach, (j + 0.5f) * 8 * Reach / n - Reach); float s = 0, warp = SkyNoise.Layers(p.X * 0.20f, p.Y * 0.20f, 5.1f, 6, 0.6f) - 0.5f, wide1 = SkyNoise.Layers(p.X * 0.045f, p.Y * 0.045f, 8.1f, 4);
                foreach (var (at, wide) in towns) { float d = (p - at).Length() / wide; if (d > 3f) continue; d += 1.9f * warp; s = Math.Max(s, MathF.Exp(-Math.Max(d, 0) * 1.9f) * (0.62f + 0.02f * wide)); }
                live[j * c + i] = Math.Clamp(s + 0.62f * SkyNoise.Step(0.46f, 0.72f, wide1 + 0.55f * warp) * (0.4f + 1.6f * (warp + 0.3f)), 0, 1);
            }
        });
        float Live(float u, float v) { float a = Math.Clamp(u * c - 0.5f, 0, c - 1.01f), b = Math.Clamp(v * c - 0.5f, 0, c - 1.01f); int i = (int)a, j = (int)b; a -= i; b -= j; int k = j * c + i; float x = live[k] + (live[k + 1] - live[k]) * a, y = live[k + c] + (live[k + c + 1] - live[k + c]) * a; return x + (y - x) * b; }
        float At(Vector2 p) => MathF.Abs(p.X) >= Reach || MathF.Abs(p.Y) >= Reach ? 0 : Live((p.X / Reach + 1) / 2, (p.Y / Reach + 1) / 2);
        // the web of ways: three nets, each finer one only where people live
        var road = new float[n * n];
        void Dot(Vector2 p, float bright)
        {
            float a = (p.X + Reach) / px - 0.5f, b = (p.Y + Reach) / px - 0.5f; int i = (int)MathF.Floor(a), j = (int)MathF.Floor(b); if (i < 0 || j < 0 || i >= n - 1 || j >= n - 1) return; a -= i; b -= j; int k = j * n + i; if (land[k] <= 0) bright *= 0.18f;
            road[k] = Math.Max(road[k], bright * (1 - a) * (1 - b)); road[k + 1] = Math.Max(road[k + 1], bright * a * (1 - b)); road[k + n] = Math.Max(road[k + n], bright * (1 - a) * b); road[k + n + 1] = Math.Max(road[k + n + 1], bright * a * b);
        }
        void Way(Vector2 a, Vector2 b, float bright, float bend, float needs)
        {
            float far = (b - a).Length(); int m = (int)(far / px * 1.6f) + 1; var side = new Vector2(a.Y - b.Y, b.X - a.X) / far;
            for (int i = 0; i <= m; i++) { float t = (float)i / m, w = MathF.Sin(MathF.PI * t); var p = a + (b - a) * t; p += side * (w * bend * far * (SkyNoise.Layers(p.X * 1.1f / far + a.X, p.Y * 1.1f / far, 2.2f, 3) - 0.5f)); float people = At(p); Dot(p, bright * SkyNoise.Step(needs * 0.4f, needs + 0.25f, people) * (0.35f + 0.75f * people)); }
        }
        foreach (var (wide, bright, needs, keep, seed) in new[] { (13f, 1.0f, 0.02f, 0.85f, 21), (4.6f, 0.62f, 0.12f, 0.80f, 24), (1.7f, 0.36f, 0.26f, 0.78f, 27) })
        {
            int m = (int)(2 * Reach / wide) + 1; Vector2 Knot(int x, int y) => new((x + 0.5f + 0.85f * (SpaceLook.Hash(x, y, seed) - 0.5f)) * wide - Reach, (y + 0.5f + 0.85f * (SpaceLook.Hash(x, y, seed + 1) - 0.5f)) * wide - Reach);
            for (int y = 0; y < m; y++) for (int x = 0; x < m; x++) { var k = Knot(x, y); if (needs > 0.05f && At(k) < needs * 0.5f) continue; if (SpaceLook.Hash(x, y, seed + 2) < keep) Way(k, Knot(x + 1, y), bright, 0.9f, needs); if (SpaceLook.Hash(x, y, seed + 3) < keep) Way(k, Knot(x, y + 1), bright, 0.9f, needs); if (SpaceLook.Hash(x, y, seed + 4) < 0.28f) Way(k, Knot(x + 1, y + 1), bright * 0.8f, 0.9f, needs); }
        }
        return SkyNoise.Paint(n, n, false, (u, v) => { int k = Math.Min((int)(v * n), n - 1) * n + Math.Min((int)(u * n), n - 1); float g = land[k]; return new(Live(u, v) * SkyNoise.Step(-0.001f, 0.004f, g), Math.Min(1, road[k]), Math.Clamp(0.5f + g * 5, 0, 1), 0); });
    }

    /// <summary>A piece of city that repeats without a seam: r avenues and streets, g single lamps, b how busy a block is.</summary>
    static ImageTexture City(int n)
    {
        static Vector2 Seat(int x, int y, int cells, int seed) => new(x + 0.5f + 0.75f * (SpaceLook.Hash((x % cells + cells) % cells, (y % cells + cells) % cells, seed) - 0.5f), y + 0.5f + 0.75f * (SpaceLook.Hash((x % cells + cells) % cells, (y % cells + cells) % cells, seed + 1) - 0.5f));
        static (float Edge, float Id) Cells(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells; int X = (int)MathF.Floor(x), Y = (int)MathF.Floor(y); float best = 9; Vector2 near = default; int bx = 0, by = 0; var p = new Vector2(x, y);
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { var s = Seat(X + i, Y + j, cells, seed); float d = (s - p).LengthSquared(); if (d < best) { best = d; near = s; bx = X + i; by = Y + j; } }
            float edge = 9; for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) { var s = Seat(bx + i, by + j, cells, seed); var e = s - near; if (e.LengthSquared() < 1e-4f) continue; edge = Math.Min(edge, ((near + s) / 2 - p).Dot(e.Normalized())); }
            return (edge, SpaceLook.Hash((bx % cells + cells) % cells, (by % cells + cells) % cells, seed + 2));
        }
        return SkyNoise.Paint(n, n, false, (u, v) =>
        {
            var (a, ida) = Cells(u, v, 7, 31); var (b, idb) = Cells(u, v, 24, 41); var (c, idc) = Cells(u, v, 64, 51); float Line(float e, float cells, float w) { float d = e / cells * n / w; return MathF.Exp(-d * d); }
            float busy = 0.35f + 0.65f * ida, line = Math.Max(Line(a, 7, 2.6f), Math.Max(Line(b, 24, 1.7f) * (0.35f + 0.5f * idb), Line(c, 64, 1.1f) * 0.42f * SkyNoise.Step(0.25f, 0.6f, idb * 0.6f + busy * 0.4f)));
            float x = u * 150, y = v * 150; int X = (int)x, Y = (int)y; float lamp = 0; { float h = SpaceLook.Hash(X, Y, 61); if (h < 0.42f) { float dx = x - X - 0.3f - 0.4f * SpaceLook.Hash(X, Y, 62), dy = y - Y - 0.3f - 0.4f * SpaceLook.Hash(X, Y, 63), d = MathF.Sqrt(dx * dx + dy * dy) / 150 * n / 1.25f; lamp = MathF.Exp(-d * d) * (0.2f + 0.8f * MathF.Pow(SpaceLook.Hash(X, Y, 64), 5)); } }
            return new(line, lamp, busy * (0.5f + 0.5f * idb) * (0.6f + 0.4f * idc), 0);
        });
    }

    /// <summary>The weather of the world: r how thick the clouds are.</summary>
    static ImageTexture Weather(int n) => SkyNoise.Paint(n, n, false, (u, v) =>
    {
        float x = (u * 2 - 1) * Reach, y = (v * 2 - 1) * Reach, dx = x + 34, dy = y - 22, far = MathF.Sqrt(dx * dx + dy * dy), turn = 3.2f * MathF.Exp(-far / 15), cx = MathF.Cos(turn), sx = MathF.Sin(turn); x = dx * cx - dy * sx - 34; y = dx * sx + dy * cx + 22;
        float wx = SkyNoise.Layers(x * 0.05f, y * 0.05f, 2.7f, 4) - 0.5f, wy = SkyNoise.Layers(x * 0.05f, y * 0.05f, 5.7f, 4) - 0.5f, k = SkyNoise.Layers(x * 0.036f + 1.6f * wx, y * 0.065f + 1.6f * wy, 9.1f, 7, 0.56f), storm = MathF.Exp(-far * far / 260); float cover = SkyNoise.Step(0.50f, 0.74f, k + 0.16f * storm); return new(cover, SkyNoise.Threads(x * 0.09f + wx, y * 0.16f + wy, 3.9f, 5) * SkyNoise.Step(0.42f, 0.6f, k), 0, 0);
    });

    protected override ImageTexture[] Paint() => [Bake(2560), City(1024), Weather(1280)];
    public override void More(Node3D root, SpaceSeen seen)
    {
        var sky = Whole(root, seen, "Maps/night_sky"); sky.SetShaderParameter("world_map", Pictures[0]); sky.SetShaderParameter("city_map", Pictures[1]); sky.SetShaderParameter("weather_map", Pictures[2]); sky.SetShaderParameter("middle", Middle); sky.SetShaderParameter("radius", R); sky.SetShaderParameter("reach", Reach); sky.SetShaderParameter("dawn_at", Towards(-24, 0)); seen.Each += q => sky.SetShaderParameter("flashes", new[] { Flash(0, q.Now), Flash(1, q.Now), Flash(2, q.Now) });
        // the aurora: long folded curtains of light, standing between the world and the field
        (Vector2[] Path, float Low, float Tall, float Bright, Vector3 Foot, Vector3 Top)[] all =
        [
            ([new(-26, -7), new(-15, -11), new(-6, -7.5f), new(3, -11.5f), new(12, -8.5f), new(26, -14)], -10.5f, 5.2f, 1.0f, new(0.10f, 0.80f, 0.62f), new(0.34f, 0.16f, 0.62f)),
            ([new(-24, -13), new(-12, -16), new(-1, -14.5f), new(9, -18.5f), new(22, -18)], -12f, 5.5f, 0.6f, new(0.08f, 0.62f, 0.60f), new(0.42f, 0.14f, 0.46f)),
            ([new(9, 22), new(12, 12), new(8.5f, 4), new(13, -3), new(19, -9)], -11f, 4.6f, 0.7f, new(0.10f, 0.74f, 0.64f), new(0.30f, 0.16f, 0.60f)),
        ];
        int seed = 0; foreach (var a in all) { var m = Told(seen, new ShaderMaterial { Shader = SpaceLook.Shader("Maps/night_aurora"), RenderPriority = -90 }); m.SetShaderParameter("gas_map", SpaceLook.GasMap); m.SetShaderParameter("bright", a.Bright); m.SetShaderParameter("foot", a.Foot); m.SetShaderParameter("top", a.Top); m.SetShaderParameter("seed", 3.7f * seed++); root.AddChild(new MeshInstance3D { Mesh = Curtain(a.Path, a.Low, a.Tall), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 2, ExtraCullMargin = 4000 }); }
    }

    /// <summary>A curtain along a path (kilometres, x right, z towards the camera): a strip of quads; how it folds and moves is the shader's work.</summary>
    static ArrayMesh Curtain(Vector2[] path, float low, float tall)
    {
        const int Along = 420, Up = 5; var v = new Vector3[(Along + 1) * (Up + 1)]; var nn = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var ix = new int[Along * Up * 6]; float walked = 0; Vector2 last = default;
        Vector2 On(float t) { float s = t * (path.Length - 1); int i = Math.Clamp((int)s, 0, path.Length - 2); s -= i; Vector2 a = path[Math.Max(i - 1, 0)], b = path[i], c = path[i + 1], d = path[Math.Min(i + 2, path.Length - 1)]; return 0.5f * (2 * b + (c - a) * s + (2 * a - 5 * b + 4 * c - d) * s * s + (3 * b - a - 3 * c + d) * s * s * s); }
        for (int i = 0; i <= Along; i++) { var p = On((float)i / Along); if (i > 0) walked += (p - last).Length(); last = p; var side = (On(Math.Min(1, (i + 0.5f) / Along)) - On(Math.Max(0, (i - 0.5f) / Along))).Normalized(); for (int k = 0; k <= Up; k++) { int o = i * (Up + 1) + k; v[o] = new Vector3(p.X, low + tall * k / Up, p.Y) * 1000; nn[o] = new Vector3(-side.Y, 0, side.X); uv[o] = new Vector2(walked, (float)k / Up); } }
        for (int i = 0, o = 0; i < Along; i++) for (int k = 0; k < Up; k++) { int a = i * (Up + 1) + k, b = a + Up + 1; ix[o++] = a; ix[o++] = b; ix[o++] = a + 1; ix[o++] = a + 1; ix[o++] = b; ix[o++] = b + 1; }
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Normal] = nn; arr[(int)Mesh.ArrayType.TexUV] = uv; arr[(int)Mesh.ArrayType.TexUV2] = uv.Select(q => new Vector2(q.X / walked, 0)).ToArray(); arr[(int)Mesh.ArrayType.Index] = ix; var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); return mesh;
    }

    /// <summary>Lightning over the world: places on its map (kilometres) and how bright.</summary>
    static Vector3 Flash(int k, float t)
    {
        float every = 2.3f + 1.7f * k; int n = (int)MathF.Floor(t / every); float F(int i) => SpaceLook.Hash(n, i, 760 + k); float age = t - (n + 0.7f * F(1)) * every; if (age < 0 || age > 0.9f) return default; float b = Strokes(age, F);
        float w = F(20) * Mathf.Tau, r = 11 * MathF.Sqrt(F(21)); return new(-34 + r * MathF.Cos(w), 22 + r * MathF.Sin(w), b);
    }
}
