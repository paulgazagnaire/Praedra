using System;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Fast noise for what is worked out while a battle loads: thick clouds and the great skies of the maps (screens only). Tables, no dictionaries, no state: it may be asked from any thread.</summary>
public static class SkyNoise
{
    const int Block = 64; static readonly float[] Random = Fill();
    static float[] Fill() { var r = SpaceLook.Rng(60221); var t = new float[Block * Block * Block]; for (int i = 0; i < t.Length; i++) t[i] = (float)r(); return t; }

    /// <summary>Smooth noise in space, 0 to 1; repeats after 64.</summary>
    public static float N3(float px, float py, float pz)
    {
        float x0 = MathF.Floor(px), y0 = MathF.Floor(py), z0 = MathF.Floor(pz), x = px - x0, y = py - y0, z = pz - z0; int X = (int)x0 & 63, Y = ((int)y0 & 63) << 6, Z = ((int)z0 & 63) << 12, X1 = (X + 1) & 63, Y1 = (Y + 64) & 4095, Z1 = (Z + 4096) & 262143; var t = Random;
        x = x * x * (3 - 2 * x); y = y * y * (3 - 2 * y); z = z * z * (3 - 2 * z);
        float a = t[X | Y | Z], b = t[X | Y1 | Z], c = t[X | Y | Z1], d = t[X | Y1 | Z1]; a += (t[X1 | Y | Z] - a) * x; b += (t[X1 | Y1 | Z] - b) * x; c += (t[X1 | Y | Z1] - c) * x; d += (t[X1 | Y1 | Z1] - d) * x; a += (b - a) * y; c += (d - c) * y; return a + (c - a) * z;
    }
    public static float N3(Vector3 p) => N3(p.X, p.Y, p.Z);

    /// <summary>Layers of it, each turned a little and twice as fine; 0 to 1, mostly between 0.25 and 0.75.</summary>
    public static float Layers(float x, float y, float z, int n, float keep = 0.5f)
    {
        float a = 0.5f, s = 0, w = 0; for (int i = 0; i < n; i++) { s += a * N3(x, y, z); w += a; float X = 0.80f * x + 0.60f * y, Y = -0.60f * x + 0.80f * y; x = X * 2.03f + 17.3f; y = Y * 2.03f + 9.1f; z = z * 2.01f + 5.7f; a *= keep; } return s / w;
    }
    /// <summary>The same, folded, so that it runs in thin bright threads; 0 to 1.</summary>
    public static float Threads(float x, float y, float z, int n, float keep = 0.5f)
    {
        float a = 0.5f, s = 0, w = 0, last = 1; for (int i = 0; i < n; i++) { float v = 1 - MathF.Abs(2 * N3(x, y, z) - 1); v *= v; s += a * v * last; w += a; last = Math.Clamp(v * 1.6f, 0, 1); float X = 0.80f * x + 0.60f * y, Y = -0.60f * x + 0.80f * y; x = X * 2.07f + 17.3f; y = Y * 2.07f + 9.1f; z = z * 2.03f + 5.7f; a *= keep; } return s / w;
    }

    public static float Step(float a, float b, float v) { v = Math.Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }

    static readonly Lazy<ImageTexture3D> _fine = new(MakeFine);
    /// <summary>A small block of fine structure that repeats without a seam: red billows, green threads. Clouds take their nearest detail from it.</summary>
    public static ImageTexture3D Fine => _fine.Value;
    static ImageTexture3D MakeFine()
    {
        const int N = 64; var slices = new byte[N][];
        static float V(int x, int y, int z, int cells, int seed) // smooth noise that repeats after so many cells
        {
            float f = cells / (float)N, px = x * f, py = y * f, pz = z * f; int X = (int)px, Y = (int)py, Z = (int)pz; float u = px - X, v = py - Y, w = pz - Z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w); var t = Random;
            float At(int a, int b, int c) => t[((a % cells) * 7 + seed * 13 & 63) | (((b % cells) * 5 + seed * 29 & 63) << 6) | (((c % cells) * 11 + seed * 41 & 63) << 12)];
            float L(float a, float b, float k) => a + (b - a) * k;
            return L(L(L(At(X, Y, Z), At(X + 1, Y, Z), u), L(At(X, Y + 1, Z), At(X + 1, Y + 1, Z), u), v), L(L(At(X, Y, Z + 1), At(X + 1, Y, Z + 1), u), L(At(X, Y + 1, Z + 1), At(X + 1, Y + 1, Z + 1), u), v), w);
        }
        Parallel.For(0, N, z =>
        {
            var b = slices[z] = new byte[N * N * 2];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float Fold(int c, int s) => MathF.Abs(2 * V(x, y, z, c, s) - 1);
                float puff = Fold(6, 1) * 0.55f + Fold(12, 2) * 0.30f + Fold(25, 3) * 0.15f, thread = 1 - (Fold(5, 4) * 0.6f + Fold(11, 5) * 0.4f); int o = (y * N + x) * 2;
                b[o] = (byte)Math.Clamp(puff * 1.5f * 255, 0, 255); b[o + 1] = (byte)Math.Clamp(thread * thread * 255, 0, 255);
            }
        });
        var a = new Godot.Collections.Array<Image>(); foreach (var s in slices) a.Add(Image.CreateFromData(N, N, false, Image.Format.Rg8, s)); var tex = new ImageTexture3D(); tex.Create(Image.Format.Rg8, N, N, N, false, a); return tex;
    }

    /// <summary>A picture worked out on all cores: four numbers a spot, stored as they are (half precision when they may pass 1).</summary>
    public static ImageTexture Paint(int wide, int high, bool strong, Func<float, float, Vector4> at)
    {
        if (!strong)
        {
            var d = new byte[wide * high * 4]; Parallel.For(0, high, y => { for (int x = 0; x < wide; x++) { var v = at((x + 0.5f) / wide, (y + 0.5f) / high); int i = (y * wide + x) * 4; for (int k = 0; k < 4; k++) d[i + k] = (byte)Math.Clamp(v[k] * 255 + 0.5f, 0, 255); } });
            var im = Image.CreateFromData(wide, high, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
        }
        var h = new byte[wide * high * 8]; Parallel.For(0, high, y => { for (int x = 0; x < wide; x++) { var v = at((x + 0.5f) / wide, (y + 0.5f) / high); int i = (y * wide + x) * 8; for (int k = 0; k < 4; k++) BitConverter.TryWriteBytes(h.AsSpan(i + k * 2, 2), (System.Half)v[k]); } });
        var hm = Image.CreateFromData(wide, high, false, Image.Format.Rgbah, h); hm.GenerateMipmaps(); return ImageTexture.CreateFromImage(hm);
    }
}
