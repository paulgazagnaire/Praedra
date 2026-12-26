using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A world right under a field, so large and so near that a baked skin would be a blur (<see cref="SpacePlanet"/> is for the ones far away): a ball asked for along every line of sight by a shader of the place itself, sharp at every
/// height of the camera. The shaders include world_common.gdshaderinc: there it has a map in kilometres round the point that looks up at the field, x to the east, y to the south.
/// </summary>
public static class SpaceWorld
{
    /// <summary>It lies under the field as the player sees it, whichever side he comes from (<see cref="SpaceSeen.Sky"/>). middle: metres from the middle of the field; radius: metres. day: the way to the sun as the world sees it (its night may begin under the field).</summary>
    public static ShaderMaterial Under(Node3D root, SpaceSeen seen, string shader, Vector3 middle, float radius, Vector3 day)
    {
        var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader(shader), RenderPriority = -88 }); middle = seen.Sky * middle; var pole = -middle.Normalized(); var x = seen.Sky.X; x = (x - pole * x.Dot(pole)).Normalized();
        m.Put("middle", middle / 1000); m.Put("radius", radius / 1000); m.Put("pole", pole); m.Put("map_x", x); m.Put("map_y", x.Cross(pole)); m.Put("day_from", seen.Sky * day.Normalized());
        m.Put("gas_map", SpaceLook.GasMap); m.Put("grain", SpaceLook.Noise);
        root.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = m, IgnoreOcclusionCulling = true, CustomAabb = new Aabb(Vector3.One * -4e5f, Vector3.One * 8e5f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); seen.Ball?.Invoke(middle, radius); return m;
    }
    /// <summary>A direction: degrees as on a compass, degrees over the horizon.</summary>
    public static Vector3 Way(float from, float up) { float a = Mathf.DegToRad(from), u = Mathf.DegToRad(up); return new Vector3(MathF.Sin(a) * MathF.Cos(u), MathF.Sin(u), -MathF.Cos(a) * MathF.Cos(u)); }
    /// <summary>Where a place on such a world's map lies in the field's own metres. at: kilometres on the map; high: metres over its ground.</summary>
    public static Transform3D On(Vector3 middle, float radius, Vector2 at, float high, float heading)
    {
        var pole = -middle.Normalized(); var x = Vector3.Right; x = (x - pole * x.Dot(pole)).Normalized(); var y = x.Cross(pole); float r = radius / 1000, far = at.Length(), w = far / r; var side = far < 1e-4f ? x : (x * at.X + y * at.Y) / far; var n = pole * MathF.Cos(w) + side * MathF.Sin(w);
        var ahead = (-y * MathF.Cos(Mathf.DegToRad(heading)) + x * MathF.Sin(Mathf.DegToRad(heading))); ahead = (ahead - n * ahead.Dot(n)).Normalized(); return new Transform3D(new Basis(ahead.Cross(n), n, -ahead), middle + n * (radius + high));
    }

    /// <summary>A picture from a function of its place (0 to 1), four channels.</summary>
    public static ImageTexture Paint(int n, Func<float, float, Color> at)
    {
        var d = new byte[n * n * 4]; Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { var c = at((x + 0.5f) / n, (y + 0.5f) / n); int i = (y * n + x) * 4; d[i] = B(c.R); d[i + 1] = B(c.G); d[i + 2] = B(c.B); d[i + 3] = B(c.A); } }); var im = Image.CreateFromData(n, n, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
        static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255);
    }

    /// <summary>
    /// Land that water has shaped, once all the water is gone. Rain falls on a made-up relief and runs downhill until it meets the sea: so its beds branch as real ones do, grow on their way and end in salt. n: the picture's side; sea: how high it stood (0.3 to 0.6);
    /// sun: where it comes from on the map (x east, y south). r the beds, g what lay under water (its lakes and the sea, 1 is deep), b the light on the slopes (0.5 is flat), alpha how high the land is.
    /// </summary>
    public static ImageTexture Drained(int n, int seed, float sea, Vector2 sun)
    {
        const int M = 512, Bed = 12; int all = M * M; var high = new float[all]; var off = new Vector3(seed * 3.7f, seed * 1.3f, 0.5f); sun = sun.Normalized();
        Parallel.For(0, M, y => { for (int x = 0; x < M; x++) { var q = new Vector3(x, y, 0) / M; high[y * M + x] = 0.80f * SpaceNoise.Cloud(q * 5.5f + off, 7) + 0.20f * SpaceNoise.Ridge(q * 9 + off, 5); } });
        // from the sea and the rim upwards, always the lowest place next: whoever is reached from a place drains into it, and hollows fill up on the way (they were lakes)
        var level = new float[all]; var to = new int[all]; var seen = new bool[all]; var order = new List<int>(all); var next = new PriorityQueue<int, (float, int)>(); void Reach(int k, float at, int from) { seen[k] = true; level[k] = at; to[k] = from; next.Enqueue(k, (at, k)); }
        for (int k = 0; k < all; k++) { int x = k % M, y = k / M; if (high[k] < sea || x == 0 || y == 0 || x == M - 1 || y == M - 1) Reach(k, Math.Max(high[k], sea), -1); }
        while (next.TryDequeue(out int k, out _)) { order.Add(k); int x = k % M, y = k / M; for (int j = Math.Max(y - 1, 0); j <= Math.Min(y + 1, M - 1); j++) for (int i = Math.Max(x - 1, 0); i <= Math.Min(x + 1, M - 1); i++) { int o = j * M + i; if (!seen[o]) Reach(o, Math.Max(high[o], level[k] + 1e-6f), k); } }
        var rain = new float[all]; Array.Fill(rain, 1); for (int i = all - 1; i >= 0; i--) { int k = order[i]; if (to[k] >= 0) rain[to[k]] += rain[k]; }
        // what so much water leaves behind: steep where little of it runs, flat along the great beds, a ridge wherever two of them back on to each other
        var land = new float[all]; foreach (int k in order) if (to[k] >= 0) { int o = to[k]; float far = k % M != o % M && k / M != o / M ? 1.414f : 1; land[k] = land[o] + (level[k] > high[k] + 0.004f ? 0 : far * MathF.Pow(rain[k], -0.45f) * (0.6f + 0.8f * SpaceLook.Hash(k % M, k / M, seed + 2))); } var soft = new float[all]; Parallel.For(1, M - 1, y => { for (int x = 1; x < M - 1; x++) { int k = y * M + x; soft[k] = (4 * land[k] + 2 * (land[k - 1] + land[k + 1] + land[k - M] + land[k + M]) + land[k - M - 1] + land[k - M + 1] + land[k + M - 1] + land[k + M + 1]) / 16; } });
        // no bed runs in steps: every place a little off its square, then twice half way to where it drains
        var at = new Vector2[all]; for (int k = 0; k < all; k++) at[k] = new Vector2(k % M + 0.15f + 0.7f * SpaceLook.Hash(k % M, k / M, seed), k / M + 0.15f + 0.7f * SpaceLook.Hash(k % M, k / M, seed + 1)); for (int pass = 0; pass < 2; pass++) { var was = (Vector2[])at.Clone(); for (int k = 0; k < all; k++) if (to[k] >= 0) at[k] = (was[k] + was[to[k]]) / 2; }
        var bed = new float[n * n]; float big = (float)n / M; foreach (int k in order)
        {
            if (rain[k] < Bed || to[k] < 0 || high[k] < sea) continue; Vector2 a = at[k] * big, b = at[to[k]] * big, w = b - a; float wide = 0.40f + 0.034f * MathF.Sqrt(rain[k]), bright = Math.Clamp(0.05f + 0.16f * MathF.Log(rain[k] / Bed), 0, 1), edge = wide + 1.2f, len = Math.Max(w.LengthSquared(), 1e-6f);
            for (int y = Math.Max((int)(Math.Min(a.Y, b.Y) - edge), 0); y <= Math.Min((int)(Math.Max(a.Y, b.Y) + edge), n - 1); y++) for (int x = Math.Max((int)(Math.Min(a.X, b.X) - edge), 0); x <= Math.Min((int)(Math.Max(a.X, b.X) + edge), n - 1); x++)
            { var c = new Vector2(x + 0.5f, y + 0.5f); float d = c.DistanceTo(a + w * Math.Clamp((c - a).Dot(w) / len, 0, 1)); bed[y * n + x] = Math.Max(bed[y * n + x], bright * Math.Clamp(wide + 0.6f - d, 0, 1)); }
        }
        float On(float[] f, float x, float y) { x = Math.Clamp(x * M - 0.5f, 0, M - 1.001f); y = Math.Clamp(y * M - 0.5f, 0, M - 1.001f); int i = (int)x, j = (int)y, k = j * M + i; x -= i; y -= j; return (f[k] * (1 - x) + f[k + 1] * x) * (1 - y) + (f[k + M] * (1 - x) + f[k + M + 1] * x) * y; }
        return Paint(n, (u, v) => { float h = On(high, u, v), wet = Math.Max(On(level, u, v), h) - h, lit = On(soft, u - sun.X * 0.7f / M, v - sun.Y * 0.7f / M) - On(soft, u + sun.X * 0.7f / M, v + sun.Y * 0.7f / M); return new Color(bed[(int)(v * n) * n + (int)(u * n)], wet * 9, 0.5f + 0.30f * lit, On(soft, u, v) / 40); });
    }

    /// <summary>A piece of works and halls that repeats: straight streets, each block cut in two again and again. r streets, g single lamps, b how busy a block is, alpha roofs in rows.</summary>
    public static ImageTexture Works(int n, int seed)
    {
        var r = SpaceLook.Rng(seed); float R() => (float)r(); var street = new float[n * n]; var lamp = new float[n * n]; var busy = new float[n * n]; var roof = new float[n * n]; int W(int v) => ((v % n) + n) % n;
        void Line(int x0, int y0, int x1, int y1, float bright, float wide)
        {
            bool flat = y0 == y1; int len = flat ? x1 - x0 : y1 - y0, half = (int)MathF.Ceiling(wide * 1.6f); for (int i = 0; i <= len; i++) for (int o = -half; o <= half; o++) { int x = W(flat ? x0 + i : x0 + o), y = W(flat ? y0 + o : y0 + i), k = y * n + x; street[k] = Math.Max(street[k], bright * MathF.Exp(-o * o / (wide * wide))); }
            int step = 5 + (int)(R() * 7); for (int i = step / 2; i < len; i += step) { if (R() < 0.25f) continue; float b = bright * (0.35f + 0.65f * R()); int cx = flat ? x0 + i : x0, cy = flat ? y0 : y0 + i; for (int a = -2; a <= 2; a++) for (int c = -2; c <= 2; c++) { int k = W(cy + a) * n + W(cx + c); lamp[k] = Math.Max(lamp[k], b * MathF.Exp(-(a * a + c * c) / 1.1f)); } }
        }
        void Cut(int x0, int y0, int x1, int y1, int deep, float life)
        {
            int w = x1 - x0, h = y1 - y0; life = Math.Clamp(life + (R() - 0.5f) * 0.5f, 0.05f, 1); if (Math.Min(w, h) < 22 || deep > 3 && R() < 0.14f)
            {
                bool rows = R() < 0.55f, across = w > h; int gap = 4 + (int)(R() * 4); float tone = 0.25f + 0.75f * R(); for (int y = y0 + 3; y < y1 - 2; y++) for (int x = x0 + 3; x < x1 - 2; x++) { int k = W(y) * n + W(x); busy[k] = life; roof[k] = rows ? ((across ? x : y) % gap < gap / 2 ? tone : tone * 0.35f) : tone * 0.6f; }
                if (life > 0.55f && R() < 0.5f) { int cx = (x0 + x1) / 2, cy = (y0 + y1) / 2; for (int a = -5; a <= 5; a++) for (int c = -5; c <= 5; c++) { int k = W(cy + a) * n + W(cx + c); lamp[k] = Math.Max(lamp[k], MathF.Exp(-(a * a + c * c) / 5f)); } } return;
            }
            float f = 0.32f + 0.36f * R(), bright = deep switch { 0 => 1f, 1 => 0.9f, 2 => 0.7f, 3 => 0.5f, 4 => 0.36f, _ => 0.24f } * (0.5f + 0.5f * life), wide = deep < 2 ? 1.9f : deep < 4 ? 1.3f : 0.9f;
            if (w > h * (0.8f + 0.4f * R())) { int c = x0 + (int)(w * f); Line(c, y0, c, y1, bright, wide); Cut(x0, y0, c, y1, deep + 1, life); Cut(c, y0, x1, y1, deep + 1, life); } else { int c = y0 + (int)(h * f); Line(x0, c, x1, c, bright, wide); Cut(x0, y0, x1, c, deep + 1, life); Cut(x0, c, x1, y1, deep + 1, life); }
        }
        Cut(0, 0, n, n, 0, 0.55f); return Paint(n, (u, v) => { int k = (int)(v * n) * n + (int)(u * n); return new Color(street[k], lamp[k], busy[k], roof[k]); });
    }
}
