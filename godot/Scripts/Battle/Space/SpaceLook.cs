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
    public const float White = 4.266f;          // white point of the picture's tone curve; its square is WHITE2 in space_common.gdshaderinc
    public const float Slant = 52f, Fov = 30f;  // the camera (check C1; the lens of the target pictures)
    public const float FieldRadius = 7500f;     // a normal field: 15 km across. A battle's own is SpaceScene.Radius

    // What follows belongs to the place of the battle that is worked out or drawn now. It is set before anything is worked out: read it there, never keep it in a static field.
    /// <summary>Towards the sun.</summary>
    public static Vector3 Sun { get; private set; } = new SunLook().Way;
    /// <summary>The height of the gas sheet: 150 m below the ships (check L3).</summary>
    public static float GasY { get; private set; } = -150f;
    /// <summary>Metres across the pictures of the field from above (shadows, fire light, wakes): 20 km for a field of 15.</summary>
    public static float Span { get; private set; } = 20000;
    public static float SpanOf(float radius) => Math.Max(20000, radius * 8 / 3);
    /// <summary>From here on this place's sun, gas and size count.</summary>
    public static void Under(SunLook sun, GasLook gas, float radius) { Sun = sun.Way; GasY = -(gas?.Low ?? 150); Span = SpanOf(radius); SpaceBake.From(Sun); }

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
        lock (_shaders) // a battle may be worked out beside the window while the window asks for a shader
        {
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
    }

    // ---------------------------------------------------------------- noise pictures

    static readonly Lazy<byte[]> _gasBytes = new(MakeGas); static readonly Lazy<ImageTexture> _gas = new(() => Picture(2048, _gasBytes.Value)), _noise = new(() => Picture(512, MakeNoise()));
    public static ImageTexture GasMap => _gas.Value;
    public static ImageTexture Noise => _noise.Value;

    /// <summary>The broad clouds of the gas picture at a place of it (0 to 1, repeating), a little blurred as the shader's gas_bank reads them.</summary>
    static float Broad(float u, float v, int blur)
    {
        var d = _gasBytes.Value; float s = 0; int x = (int)(Mathf.PosMod(u, 1) * 2048), y = (int)(Mathf.PosMod(v, 1) * 2048); for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) s += d[(((y + (j - 2) * blur) & 2047) * 2048 + ((x + (i - 2) * blur) & 2047)) * 4]; return s / (16 * 255f);
    }
    /// <summary>Which height of the bank pattern leaves this share of the field open (the same formula as gas_bank in space_gas_colour.gdshaderinc). banks: one unit in that pattern; x, y: which piece of it.</summary>
    public static float Shoreline(float open, float banks, Vector2 piece, float radius, (float X, float Z, float R, float More)[] shape)
    {
        if (open <= 0) return -9; var all = new List<float>(); float r = radius / Unit; for (int i = 0; i < 6000; i++) { float a = i * 2.39996f, far = r * MathF.Sqrt((i + 0.5f) / 6000); var p = new Vector2(far * MathF.Cos(a), far * MathF.Sin(a)); var q = p * banks + piece; float b = 0.66f * Broad(q.X, q.Y, 2) + 0.34f * Broad(q.Y * 2.7f + 0.31f, q.X * 2.7f + 0.31f, 1);
            foreach (var s in shape) { float k = 1 - Math.Clamp(p.DistanceTo(new Vector2(s.X, s.Z) / Unit) * Unit / s.R, 0, 1); b += s.More * k * k * (3 - 2 * k); } all.Add(b); }
        all.Sort(); return all[(int)Math.Clamp(open * all.Count, 0, all.Count - 1)];
    }

    static ImageTexture Picture(int n, byte[] rgba)
    {
        var im = Image.CreateFromData(n, n, false, Image.Format.Rgba8, rgba);
        im.GenerateMipmaps();
        return ImageTexture.CreateFromImage(im);
    }

    internal static float Hash(int x, int y, int seed)
    {
        uint h = unchecked((uint)(x * 374761393 + y * 668265263 + seed * 1274126177));
        h = unchecked((h ^ (h >> 13)) * 1274126177u); h ^= h >> 16;
        return (h & 0xffffff) / 16777216f;
    }

    /// <summary>Smooth value noise that repeats after px by py cells.</summary>
    internal static float Value(float x, float y, int px, int py, int seed)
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
    public static void Common(ShaderMaterial m, SunLook sun, GasLook gas)
    {
        m.SetShaderParameter("sun_dir", sun.Way); m.SetShaderParameter("sun_colour", sun.Colour * sun.Strength); m.SetShaderParameter("sky_light", sun.Above); m.SetShaderParameter("gas_light", sun.Below); m.SetShaderParameter("gas_map", GasMap);
        gas ??= new GasLook { Amount = 0, Open = 1 }; m.SetShaderParameter("gas_deep", gas.Deep); m.SetShaderParameter("gas_mid", gas.Middle); m.SetShaderParameter("gas_hi", gas.Bright); m.SetShaderParameter("gas_y", -gas.Low / Unit); m.SetShaderParameter("gas_amount", gas.Amount);
        m.SetShaderParameter("sunlight", gas.Sunlight); m.SetShaderParameter("haze", gas.Haze); m.SetShaderParameter("sun_fade", gas.Fade);
    }
}
