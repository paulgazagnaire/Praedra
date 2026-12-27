using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>What a surface is made of, close up.</summary>
public enum BodyStuff { Stone, Metal, Rubble, Ice, Crust }

/// <summary>
/// The grain of stone, metal, rubble, ice and crust: pictures that repeat without a seam, worked out once. Red and green: how the ground slopes, blue: how deep it lies (0 a crack, 1 a peak), alpha: how light its colour is.
/// The shader lays them on from three sides at true size, so that a grain is as large on a small rock as on a big one: that is how one sees how big a rock is.
/// </summary>
public static class SpaceGrain
{
    public const int N = 1024;
    static readonly Dictionary<BodyStuff, Lazy<ImageTexture>> _of = new();
    static SpaceGrain() { foreach (var s in Enum.GetValues<BodyStuff>()) _of[s] = new(() => Picture(s)); }
    public static ImageTexture Of(BodyStuff s) => _of[s].Value;
    /// <summary>The grain of what looks so: ice that has burst has one of its own.</summary>
    public static ImageTexture Of(BodyStuff s, BodyLook l) => l.Burst ? _burst.Value : Of(s);
    static readonly Lazy<ImageTexture> _burst = new(Burst);

    static float V(float u, float v, int n, int seed) => SpaceLook.Value(u * n, v * n, n, n, seed);
    static float Vs(float u, float v, int n, int layers, int seed) { float a = 0.5f, s = 0, w = 0; for (int i = 0; i < layers; i++) { s += a * V(u, v, n << i, seed + i); w += a; a *= 0.55f; } return s / w; }
    static (float First, float Second, float Who) Cells(float u, float v, int n, int seed)
    {
        u *= n; v *= n; int X = (int)MathF.Floor(u), Y = (int)MathF.Floor(v); float a = 9, b = 9, who = 0;
        for (int y = Y - 1; y <= Y + 1; y++) for (int x = X - 1; x <= X + 1; x++)
        {
            int cx = Mathf.PosMod(x, n), cy = Mathf.PosMod(y, n); float dx = x + 0.08f + 0.84f * SpaceLook.Hash(cx, cy, seed) - u, dy = y + 0.08f + 0.84f * SpaceLook.Hash(cx, cy, seed + 1) - v, d = dx * dx + dy * dy;
            if (d < a) { b = a; a = d; who = SpaceLook.Hash(cx, cy, seed + 2); } else if (d < b) b = d;
        }
        return (MathF.Sqrt(a), MathF.Sqrt(b), who);
    }
    static float Soft(float a, float b, float v) => SpaceForm.Soft(a, b, v);

    static ImageTexture Picture(BodyStuff stuff)
    {
        var h = new float[N * N]; var c = new float[N * N]; int seed = 900 + (int)stuff * 50; float steep = stuff switch { BodyStuff.Stone => 15, BodyStuff.Metal => 11, BodyStuff.Rubble => 14, BodyStuff.Ice => 7, _ => 13 };
        Parallel.For(0, N, y =>
        {
            float v = (y + 0.5f) / N;
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, wu = u + 0.02f * (V(u, v, 9, seed) - 0.5f), wv = v + 0.02f * (V(u, v, 9, seed + 1) - 0.5f), up, light;
                switch (stuff)
                {
                    case BodyStuff.Metal:
                    { // broken faces, each tilted its own way, a bright line where two meet, scratches along
                        var (a, b, who) = Cells(wu, wv, 9, seed + 2); var (a2, b2, who2) = Cells(wu, wv, 26, seed + 5); float face = who * 0.5f + (who - 0.5f) * a * 0.9f, edge = Soft(0.10f, 0, b - a);
                        up = 0.55f * face + 0.16f * who2 * Soft(0, 0.25f, b2 - a2) + 0.10f * Vs(u, v, 40, 4, seed + 8) - 0.10f * edge; light = 0.35f + 0.35f * who + 0.45f * edge * V(u, v, 7, seed + 12) + 0.25f * (Vs(u, v, 60, 3, seed + 14) - 0.5f); break;
                    }
                    case BodyStuff.Rubble:
                    { // boulders in gravel in dust
                        float Dome(int n, int s, float most) { var (a, _, who) = Cells(wu, wv, n, s); float r = 0.22f + 0.36f * who; return who > most ? 0 : MathF.Sqrt(Math.Max(0, r * r - a * a)) / n * 14; }
                        float big = Dome(11, seed + 2, 0.55f), mid = Dome(27, seed + 5, 0.75f), small = Dome(70, seed + 8, 0.9f); up = Math.Max(big, Math.Max(mid, small)) + 0.14f * Vs(u, v, 24, 4, seed + 11); light = 0.42f + 0.30f * Vs(u, v, 14, 4, seed + 13) + (big > mid ? 0.10f : 0); break;
                    }
                    case BodyStuff.Ice:
                    { // snow the wind has combed into long low ridges, frost, and here and there a crack that begins and ends: no net of them, else a floe looks tiled
                        float Combed(int n, int s2) { float a = SpaceLook.Value(u * n + 0.8f * V(u, v, 6, s2 + 1), v * n * 4, n, n * 4, s2); return 1 - MathF.Abs(2 * a - 1); }
                        float Line(int n, int s2, float wide, float most) => Soft(wide, 0, MathF.Abs(Vs(wu, wv, n, 3, s2) - 0.5f)) * Soft(most, most + 0.12f, V(u, v, n + 2, s2 + 7));
                        float ridges = 0.6f * Combed(9, seed + 2) + 0.4f * Combed(21, seed + 5), crack = Line(3, seed + 20, 0.006f, 0.50f), fine = Line(7, seed + 30, 0.010f, 0.58f), frost = Vs(u, v, 30, 5, seed + 10);
                        up = 0.42f + 0.22f * Vs(u, v, 7, 3, seed + 15) + 0.10f * ridges * ridges * Soft(0.35f, 0.65f, V(u, v, 4, seed + 40)) - 0.30f * crack - 0.12f * fine + 0.12f * frost; light = 0.30f + 0.5f * Soft(0.35f, 0.7f, frost) * V(u, v, 10, seed + 18) + 0.10f * ridges + 0.45f * crack + 0.25f * fine; break;
                    }
                    default:
                    { // stone and crust: grain, pits of all sizes, a few cracks
                        float grain = Vs(wu, wv, 22, 6, seed + 2), folds = 1 - MathF.Abs(2 * Vs(wu, wv, 8, 5, seed + 9) - 1), pits = 0;
                        void Pits(int n, int s, float most, float deep) { var (a, _, who) = Cells(u, v, n, s); if (who > most) return; float r = 0.14f + 0.30f * who / most, q = a / r; pits += q < 1 ? -deep * r * (1 - q * q) : deep * 0.35f * r * Soft(1.6f, 1, q); }
                        Pits(7, seed + 16, 0.45f, 0.75f); Pits(17, seed + 20, 0.4f, 0.42f); Pits(41, seed + 24, 0.45f, 0.20f);
                        var (a, b, who2) = Cells(wu, wv, 6, seed + 28); float crack = Soft(0.030f, 0, b - a) * Soft(0.5f, 0.62f, V(u, v, 5, seed + 31)); up = 0.32f + 0.34f * grain + 0.22f * folds * folds + pits - 0.12f * crack;
                        light = 0.30f + 0.42f * Vs(u, v, 6, 5, seed + 33) + 0.35f * (grain - 0.5f) + 0.10f * who2 - 0.25f * crack; if (stuff == BodyStuff.Crust) up += 0.10f * Vs(u, v, 70, 3, seed + 36); break;
                    }
                }
                h[y * N + x] = up; c[y * N + x] = light;
            }
        });
        return Laid(h, c, steep);
    }

    static ImageTexture Laid(float[] h, float[] c, float steep, Vector2[] tilt = null)
    {
        // how deep a spot lies: beside the mean of what is round it
        var mean = Blurred(h, 14); var d = new byte[N * N * 4];
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                int i = y * N + x; float gx = h[y * N + (x + 1 & N - 1)] - h[y * N + (x - 1 & N - 1)], gy = h[(y + 1 & N - 1) * N + x] - h[(y - 1 & N - 1) * N + x];
                if (tilt != null) { gx += tilt[i].X / steep; gy += tilt[i].Y / steep; }
                d[i * 4] = B(0.5f + gx * steep * 0.5f); d[i * 4 + 1] = B(0.5f + gy * steep * 0.5f); d[i * 4 + 2] = B(0.5f + (h[i] - mean[i]) * 3.2f); d[i * 4 + 3] = B(c[i]);
            }
        });
        var im = Image.CreateFromData(N, N, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
        static byte B(float q) => (byte)Math.Clamp((int)(q * 255 + 0.5f), 0, 255);
    }

    /// <summary>Ice that has burst: flat plates in two sizes, each tilted its own way and as clear or as white as it broke, with a hard edge where two meet; long straight cracks that begin and end; frost on some plates.</summary>
    static ImageTexture Burst()
    {
        const int seed = 1300; var h = new float[N * N]; var c = new float[N * N]; var tilt = new Vector2[N * N];
        (int A, int B, float At, float Wide)[] cracks = [(1, 2, 0.13f, 0.0022f), (2, -1, 0.61f, 0.0018f), (3, 1, 0.37f, 0.0028f), (-1, 3, 0.83f, 0.0024f), (2, 3, 0.05f, 0.0030f), (1, 0, 0.44f, 0.0012f), (3, -2, 0.71f, 0.0030f)]; // whole numbers: such a line meets itself where the picture repeats
        Parallel.For(0, N, y =>
        {
            float v = (y + 0.5f) / N;
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, wu = u + 0.012f * (V(u, v, 5, seed) - 0.5f), wv = v + 0.012f * (V(u, v, 5, seed + 1) - 0.5f);
                var (a, b, who) = Cells(wu, wv, 5, seed + 2); var (a2, b2, who2) = Cells(wu, wv, 14, seed + 5); float whole = Soft(0.35f, 0.60f, who2); // half of the great plates' pieces still hang together
                static Vector2 Way(float w) => new(MathF.Cos(w * 97.3f), MathF.Sin(w * 97.3f)); var way = Way(who) * (0.16f + 0.20f * (who * 7.7f % 1)) + Way(who2) * (0.14f + 0.16f * (who2 * 5.3f % 1)) * whole;
                float split = 0; foreach (var (A, B, at, wide) in cracks) { float q = A * u + B * v - at; q = MathF.Abs(q - MathF.Round(q)) / MathF.Sqrt(A * A + B * B); split = Math.Max(split, Soft(wide, wide * 0.3f, q) * Soft(0.50f, 0.60f, V(u, v, 4, seed + 20 + A * 5 + B))); }
                float seam = Soft(0.030f, 0.004f, b - a), small = Soft(0.030f, 0.006f, b2 - a2) * whole, frost = Vs(u, v, 30, 5, seed + 10), snow = Soft(0.45f, 0.75f, 0.6f * V(u, v, 6, seed + 12) + 0.4f * frost);
                h[y * N + x] = 0.45f + 0.05f * (who - 0.5f) + 0.05f * (who2 - 0.5f) * whole - 0.10f * seam - 0.06f * small - 0.22f * split + 0.05f * frost * snow; tilt[y * N + x] = way * (1 - 0.5f * snow);
                float clear = Soft(0.42f, 0.62f, V(u, v, 3, seed + 14) + 0.10f * (who2 - 0.5f)); // whole stretches are old clear ice, dark, and the rest burst white
                c[y * N + x] = 0.14f + 0.34f * who * who + 0.20f * who2 * whole + 0.24f * snow + 0.12f * (frost - 0.5f) - 0.18f * clear;
            }
        });
        return Laid(h, c, 7, tilt);
    }

    static float[] Blurred(float[] h, int r)
    {
        var a = new float[N * N]; var b = new float[N * N];
        Parallel.For(0, N, y => { float s = 0; for (int x = -r; x <= r; x++) s += h[y * N + (x & N - 1)]; for (int x = 0; x < N; x++) { a[y * N + x] = s / (2 * r + 1); s += h[y * N + (x + r + 1 & N - 1)] - h[y * N + (x - r & N - 1)]; } });
        Parallel.For(0, N, x => { float s = 0; for (int y = -r; y <= r; y++) s += a[(y & N - 1) * N + x]; for (int y = 0; y < N; y++) { b[y * N + x] = s / (2 * r + 1); s += a[(y + r + 1 & N - 1) * N + x] - a[(y - r & N - 1) * N + x]; } });
        return b;
    }
}
