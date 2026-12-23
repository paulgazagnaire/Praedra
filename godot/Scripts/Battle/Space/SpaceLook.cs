using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The look of the new space battle (screens only; no rule is decided here): the sun, the colours and the noise pictures every material uses.
/// The numbers are those of the two target pictures (specs/space-combat/tactical/26-the-look.md and first-scene-source/scene.js). That code
/// counts in units of 45 m, and so do the shaders; everything in C# is in metres.
/// Every picture is worked out here at the start and never loaded from a file.
/// </summary>
public static class SpaceLook
{
    public const float Unit = 45f;              // metres in one unit of the target pictures
    public const float GasY = -150f;            // the gas sheet lies 150 m below the ships (check L3)
    public const float SunUp = 20f;             // degrees above the field (check L4)
    public const float White = 4.266f;          // white point of the picture's tone curve; its square is WHITE2 in space_common.gdshaderinc
    public const float Slant = 52f, Fov = 30f;  // the camera (check C1; the lens of the target pictures)
    public const float FieldRadius = 7500f;     // a normal field: 15 km across

    /// <summary>Towards the sun: behind the scene, upper left in the target pictures.</summary>
    public static readonly Vector3 Sun = new Vector3(-0.60f, Mathf.Tan(Mathf.DegToRad(SunUp)), -0.80f).Normalized();

    // the side colours of the whole game (Ui.You, Ui.Enemy), as light; fire is white, cream and yellow, never orange (check L17)
    public static readonly Vector3 You = new(0.10f, 0.40f, 0.87f), Foe = new(0.87f, 0.22f, 0.062f), Engine = new(0.16f, 0.62f, 1.35f);

    public static Vector3 U(float x, float y, float z) => new Vector3(x, y, z) * Unit;

    // ---------------------------------------------------------------- shaders with parts left out

    static readonly Dictionary<string, Shader> _shaders = new(StringComparer.Ordinal);

    /// <summary>A shader of this folder, compiled with the given switches (NO_GAS, NO_DOTS, NO_FIRE_LIGHT, WRECK). The price list leaves a
    /// part out for real this way: a part that is only made invisible would still cost its time.</summary>
    public static Shader Shader(string name, params string[] without)
    {
        string key = name + "|" + string.Join(",", without);
        if (_shaders.TryGetValue(key, out var s)) return s;
        s = GD.Load<Shader>("res://Scripts/Battle/Space/" + name + ".gdshader");
        if (without.Length > 0)
        {
            string code = s.Code; int at = code.IndexOf("shader_type", StringComparison.Ordinal); at = code.IndexOf('\n', at) + 1;
            foreach (string d in without) code = code.Insert(at, "#define " + d + "\n");
            s = new Shader { Code = code };
        }
        return _shaders[key] = s;
    }

    // ---------------------------------------------------------------- noise pictures

    static ImageTexture _gas, _noise, _rock;
    public static ImageTexture GasMap => _gas ??= Picture(2048, MakeGas());
    public static ImageTexture Noise => _noise ??= Picture(512, MakeNoise());
    public static ImageTexture RockSkin => _rock ??= Picture(1024, MakeRock());

    static ImageTexture Picture(int n, byte[] rgba)
    {
        var im = Image.CreateFromData(n, n, false, Image.Format.Rgba8, rgba);
        im.GenerateMipmaps();
        return ImageTexture.CreateFromImage(im);
    }

    static float Hash(int x, int y, int seed)
    {
        uint h = unchecked((uint)(x * 374761393 + y * 668265263 + seed * 1274126177));
        h = unchecked((h ^ (h >> 13)) * 1274126177u); h ^= h >> 16;
        return (h & 0xffffff) / 16777216f;
    }

    /// <summary>Smooth value noise that repeats after px by py cells.</summary>
    static float Value(float x, float y, int px, int py, int seed)
    {
        float fx = MathF.Floor(x), fy = MathF.Floor(y); int xi = (int)fx, yi = (int)fy; float u = x - fx, v = y - fy;
        u = u * u * u * (u * (u * 6 - 15) + 10); v = v * v * v * (v * (v * 6 - 15) + 10);
        int x0 = Mathf.PosMod(xi, px), x1 = Mathf.PosMod(xi + 1, px), y0 = Mathf.PosMod(yi, py), y1 = Mathf.PosMod(yi + 1, py);
        float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
        return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
    }

    /// <summary>Layers of value noise, each half as wide as the one before; x and y in cells of the first layer.</summary>
    static float Layers(float x, float y, int px, int py, int n, int seed)
    {
        float a = 0.5f, s = 0, w = 0;
        for (int i = 0; i < n; i++) { s += a * Value(x, y, px, py, seed + i * 31); w += a; x *= 2; y *= 2; px *= 2; py *= 2; a *= 0.52f; }
        return s / w;
    }

    static byte B(float v) => (byte)Math.Clamp((int)(v * 255f + 0.5f), 0, 255);

    /// <summary>The gas, seen from above, repeating without a seam: broad clouds, fine folds, and two kinds of thin bright threads. The folds come
    /// from pushing noise about with other noise (scene.js "gas map").</summary>
    static byte[] MakeGas()
    {
        const int N = 2048; var d = new byte[N * N * 4];
        Parallel.For(0, N, y =>
        {
            float v = y / (float)N;
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N;
                float w1 = Layers(u * 6, v * 11, 6, 11, 4, 1) - 0.5f, w2 = Layers(u * 6, v * 11, 6, 11, 4, 2) - 0.5f;
                float r1 = Layers(u * 9 + 3.2f * w1, v * 19 + 3.2f * w2, 9, 19, 4, 3) - 0.5f, r2 = Layers(u * 9 + 3.2f * w1, v * 19 + 3.2f * w2, 9, 19, 4, 4) - 0.5f;
                float broad = Layers(u * 5 + 2.6f * r1, v * 10 + 2.6f * r2, 5, 10, 5, 5);
                float fine = Layers(u * 14 + 4.4f * r1 + 2 * w1, v * 27 + 4.4f * r2 + 2 * w2, 14, 27, 6, 6);
                float t1 = 1 - MathF.Abs(2 * Layers(u * 11 + 3.8f * r1, v * 21 + 3.8f * r2, 11, 21, 5, 7) - 1);
                float t2 = 1 - MathF.Abs(2 * Layers(u * 23 + 4.8f * r1, v * 46 + 4.8f * r2, 23, 46, 5, 8) - 1);
                float t12 = t1 * t1, t22 = t2 * t2, t14 = t12 * t12, t24 = t22 * t22;
                int i = (y * N + x) * 4;
                d[i] = B(broad); d[i + 1] = B(fine); d[i + 2] = B(t14 * t12 * t1); d[i + 3] = B(t24 * t24 * t2);
            }
        });
        return d;
    }

    /// <summary>The Ship Designer's noise for worked steel (logic.js "noiseTex"): cloud, fine, rolling grain, scratches. Also the wear of fire and smoke.</summary>
    static byte[] MakeNoise()
    {
        const int N = 512; var d = new byte[N * N * 4]; var scr = new float[N * N]; var rng = Rng(4711);
        for (int k = 0; k < 260; k++)
        {
            double x = rng() * N, y = rng() * N; double a = (rng() - 0.5) * (rng() < 0.8 ? 0.22 : 2.6), n = 14 + rng() * rng() * 150, s = 0.25 + rng() * 0.75;
            for (int i = 0; i < n; i++)
            {
                int at = Mathf.PosMod((int)y, N) * N + Mathf.PosMod((int)x, N);
                scr[at] = Math.Max(scr[at], (float)(s * Math.Sin(Math.PI * i / n))); x += Math.Cos(a); y += Math.Sin(a);
            }
        }
        static float Wide(float v) => Math.Clamp((v - 0.5f) * 1.9f + 0.5f, 0, 1);
        Parallel.For(0, N, y =>
        {
            float v = y / (float)N;
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N; int i = y * N + x;
                d[i * 4] = B(Wide(Layers(u * 4, v * 4, 4, 4, 6, 11)));
                d[i * 4 + 1] = B(Wide((Value(u * 64, v * 64, 64, 64, 21) * 0.6f + Value(u * 128, v * 128, 128, 128, 22) * 0.8f + Value(u * 256, v * 256, 256, 256, 23)) / 2.4f));
                d[i * 4 + 2] = B(Wide((Value(u * 5, v * 128, 5, 128, 31) + Value(u * 9, v * 256, 9, 256, 32) * 0.9f + Value(u * 18, v * 256, 18, 256, 33) * 0.6f) / 2.5f));
                d[i * 4 + 3] = B(scr[i]);
            }
        });
        return d;
    }

    /// <summary>The skin of an asteroid: slope across, slope along, height, mottling.</summary>
    static byte[] MakeRock()
    {
        const int N = 1024; var h = new float[N * N]; var d = new byte[N * N * 4];
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float w = Layers(u * 4, v * 4, 4, 4, 4, 41) - 0.5f, q = Layers(u * 4, v * 4, 4, 4, 4, 42) - 0.5f;
                float ridge = 1 - MathF.Abs(2 * Layers(u * 5 + 1.4f * w, v * 5 + 1.4f * q, 5, 5, 6, 43) - 1);
                float lump = Layers(u * 9 + 1.0f * q, v * 9, 9, 9, 7, 44);
                h[y * N + x] = 0.55f * ridge * ridge + 0.45f * lump;
            }
        });
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                float c = h[y * N + x], sx = h[y * N + (x + 1) % N] - h[y * N + (x + N - 1) % N], sy = h[(y + 1) % N * N + x] - h[(y + N - 1) % N * N + x];
                int i = (y * N + x) * 4; const float K = N / 2f * 0.030f;
                d[i] = B(0.5f + 0.5f * Math.Clamp(sx * K, -1, 1)); d[i + 1] = B(0.5f + 0.5f * Math.Clamp(sy * K, -1, 1));
                d[i + 2] = B((c - 0.25f) * 1.7f); d[i + 3] = B((Layers(x / 64f, y / 64f, 16, 16, 5, 45) - 0.5f) * 1.8f + 0.5f);
            }
        });
        return d;
    }

    /// <summary>The target pictures' own random numbers, so that a rock with the same number has the same shape there and here (screens only).</summary>
    public static Func<double> Rng(int seed)
    {
        int s = seed;
        return () =>
        {
            unchecked
            {
                s += 0x6D2B79F5; int t = (s ^ (int)((uint)s >> 15)) * (1 | s);
                t = (t + (t ^ (int)((uint)t >> 7)) * (61 | t)) ^ t;
                return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
            }
        };
    }

    /// <summary>What every material of the scene that knows the gas needs.</summary>
    public static void Common(ShaderMaterial m)
    {
        m.SetShaderParameter("sun_dir", Sun);
        m.SetShaderParameter("gas_map", GasMap);
    }
}
