using System;
using System.Collections.Generic;
using System.Linq;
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
    public const float FieldRadius = 7500f;     // a normal field: 15 km across. A battle's own is SpaceScene.Radius

    // What follows belongs to the place of the battle that is worked out or drawn now. It is set before anything is worked out: read it there, never keep it in a static field.
    /// <summary>Towards the sun.</summary>
    public static Vector3 Sun { get; private set; } = new SunLook().Way;
    /// <summary>The height of the gas sheet: 150 m below the ships (check L3).</summary>
    public static float GasY { get; private set; } = -150f;
    /// <summary>The view of this place (order 208): degrees the camera looks down and how wide its lens is, 52 and 30 nearly everywhere (check C1; the lens of the target pictures); and how far down in the picture the place stands that it looks at, a share of its height: over a half, so that ground behind it and the sky come in.</summary>
    public static float Slant { get; private set; } = new ViewLook().Slant; public static float Fov { get; private set; } = new ViewLook().Lens; public static float Low { get; private set; } = new ViewLook().Low;
    /// <summary>A camera so far from the place it looks at: where it stands, seen from there, and the way back along its axis. The axis goes past the place, above it.</summary>
    public static (Vector3 Stand, Vector3 Back) Stands(float turn, float slant, float far)
    {
        float a = Mathf.DegToRad(turn), s = Mathf.DegToRad(slant), under = s + MathF.Atan((2 * Low - 1) * MathF.Tan(Mathf.DegToRad(Fov / 2))); Vector3 To(float up) => new(MathF.Sin(a) * MathF.Cos(up), MathF.Sin(up), MathF.Cos(a) * MathF.Cos(up)); return (To(under) * far, To(s));
    }
    /// <summary>Metres across the pictures of the field from above (shadows, fire light, wakes): 20 km for a field of 15.</summary>
    public static float Span { get; private set; } = 20000;
    public static float SpanOf(float radius) => Math.Max(20000, radius * 8 / 3);
    /// <summary>From here on this place's sun, gas and size count.</summary>
    public static void Under(SunLook sun, GasLook gas, float radius, ViewLook view) { (Slant, Fov, Low) = (view.Slant, view.Lens, view.Low); if (System.Environment.GetEnvironmentVariable("TRY_VIEW") is { Length: > 0 } tried) { var n = tried.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); (Slant, Fov, Low) = (n[0], n[1], n[2]); } /* TRY */ Sun = sun.Way; GasY = -(gas?.Low ?? 150); Span = SpanOf(radius); SpaceBake.From(Sun); }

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
            _named[s.GetInstanceId()] = (name, without); return _shaders[key] = s;
        }
    }
    // Told apart by their numbers, not by the C# object: a material can hand its shader back in a new wrapper.
    static readonly Dictionary<ulong, (string Name, string[] Without)> _named = new();
    /// <summary>The same shader with one more switch.</summary>
    public static Shader With(Shader s, string more)
    {
        (string Name, string[] Without) was; bool known; lock (_shaders) known = _named.TryGetValue(s.GetInstanceId(), out was);
        if (known) return was.Without.Contains(more) ? s : Shader(was.Name, [.. was.Without, more]);
        string code = s.Code, line = "#define " + more + "\n"; if (code.Contains(line)) return s;
        int at = code.IndexOf('\n', code.IndexOf("shader_type", StringComparison.Ordinal)) + 1; return new Shader { Code = code.Insert(at, line) };
    }

    // ---------------------------------------------------------------- noise pictures

    static readonly Lazy<byte[]> _gasBytes = new(MakeGas); static readonly Lazy<ImageTexture> _gas = new(() => Picture(2048, _gasBytes.Value)), _noise = new(() => Picture(512, MakeNoise()));
    public static ImageTexture GasMap => _gas.Value;
    public static ImageTexture Noise => _noise.Value;

    /// <summary>Where the gas of a place lies high and where it is open: a map of the field and 6.5 km around it, the height that leaves the wanted share of the field open, and how many units the map is across. Finer than a picture's
    /// 255 steps, or a shore would run in stairs.</summary>
    public static (ImageTexture Map, float Open, float Span) Banks(GasLook gas, float banks, Vector2 piece, float radius)
    {
        const int N = 1024; float span = 2 * (radius + 6500) / Unit, r = radius / Unit; var high = new float[N * N]; var d = new byte[N * N * 2];
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                // broad banks drawn out the way the gas flows, bent so that their shores curl
                var p = new Vector2((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f) * span; var q = new Vector3((0.86f * p.X + 0.5f * p.Y) * 0.72f, (-0.5f * p.X + 0.86f * p.Y) * 1.3f, 0) * (banks * 10) + new Vector3(piece.X * 31 + 7, piece.Y * 31 + 3, 5.5f);
                var bent = new Vector3(SpaceNoise.Cloud(q * 1.6f + Vector3.One * 13, 4) - 0.5f, SpaceNoise.Cloud(q * 1.6f + Vector3.One * 29, 4) - 0.5f, 0); float b = SpaceNoise.Cloud(q + bent * 1.5f, 6, 0.52f);
                high[y * N + x] = b;
            }
        });
        // every place's banks are equally high, whatever piece of the pattern it has; then comes the shape it asked for
        float mean = high.Average(), spread = MathF.Sqrt(high.Average(v => (v - mean) * (v - mean)));
        Parallel.For(0, N, y =>
        {
            var row = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Half>(d.AsSpan(y * N * 2, N * 2));
            for (int x = 0; x < N; x++)
            {
                var p = new Vector2((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f) * span * Unit; float b = 0.5f + 0.085f * (high[y * N + x] - mean) / spread;
                foreach (var s in gas.Shape) { float k = 1 - Math.Clamp(p.DistanceTo(new Vector2(s.X, s.Z)) / s.R, 0, 1); b += s.More * k * k * (3 - 2 * k); } high[y * N + x] = b; row[x] = (Half)b;
            }
        });
        var all = new List<float>(); for (int y = 0; y < N; y += 8) for (int x = 0; x < N; x += 8) if (new Vector2(x - N / 2, y - N / 2).Length() * span / N < r) all.Add(high[y * N + x]); all.Sort();
        return (ImageTexture.CreateFromImage(Image.CreateFromData(N, N, false, Image.Format.Rh, d)), gas.Open <= 0 ? -9 : all[(int)Math.Clamp(gas.Open * all.Count, 0, all.Count - 1)], span);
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
        m.Put("sun_dir", sun.Way); m.Put("sun_colour", sun.Colour * sun.Strength); m.Put("sky_light", sun.Above); m.Put("gas_light", sun.Below); m.Put("fill_light", sun.Fill); m.Put("fill_up", sun.FillUp); m.Put("gas_map", GasMap);
        gas ??= new GasLook { Amount = 0, Open = 1 }; m.Put("gas_deep", gas.Deep); m.Put("gas_mid", gas.Middle); m.Put("gas_hi", gas.Bright); m.Put("gas_y", -gas.Low / Unit); m.Put("gas_amount", gas.Amount);
        m.Put("sunlight", gas.Sunlight); m.Put("haze", gas.Haze); m.Put("sun_fade", gas.Fade);
    }
}
