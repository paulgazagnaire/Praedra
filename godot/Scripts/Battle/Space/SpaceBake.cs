using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What never moves in a battle is worked out once, when the battle loads, and only looked up afterwards: the shadows of the rocks (on the gas, on each other and on
/// themselves) and the skin of the rocks. That allows the target pictures' own recipes (scene.js), which are far too dear for every picture:
/// a shadow that gets softer the farther it falls, and stone worked out for every spot. Lengths in units of 45 m.
/// </summary>
public static class SpaceBake
{
    /// <summary>How much of the sun every spot of the gas sees, and up to what height the shadow over that spot reaches.</summary>
    public sealed record Shade(ImageTexture Light, ImageTexture Top) { /// <summary>The shadows of thick clouds alone: r how much of the sun they take, g how high the shadow reaches (as in Top). None: null.</summary>
        public ImageTexture Clouds { get; init; } }
    /// <summary>One rock's skin: its fine slopes and its colour, and how much of the sun each spot of it sees. Both unrolled from the ball of directions around its middle (octahedron).</summary>
    public sealed record Skin(ImageTexture Stone, ImageTexture Light);

    public const int ShadePx = 4096, TopPx = 1024;
    /// <summary>Units across both pictures of the field, the same as the field map's: read it only while something is worked out (<see cref="SpaceLook.Under"/>).</summary>
    public static float Span => SpaceLook.Span / SpaceLook.Unit;
    public const float TopHigh = 40f;                             // the top picture counts heights over the gas from 0 to this
    const float Soft = 0.045f, SoftMost = 3.2f;                   // a shadow's edge gets this much wider per unit it falls, up to that (scene.js "sh")
    static float Gas => SpaceLook.GasY / SpaceLook.Unit;

    // the field as the sun sees it: two axes across its light, the third towards it
    static Vector3 S, A, B;
    /// <summary>The sun of the place that is worked out next.</summary>
    internal static void From(Vector3 sun) { S = sun; A = new Vector3(S.Z, 0, -S.X).Normalized(); B = S.Cross(A); }

    // ---------------------------------------------------------------- a rock as the sun sees it

    /// <summary>A rock seen from the sun: which spots it covers and how near to the sun it is there, also in smaller and smaller copies, so that a wide soft edge needs few looks.</summary>
    sealed class Blocker
    {
        public float U0, V0, U1, V1, High = -1e9f, Low = 1e9f, Cell; readonly int[] _w, _h; readonly float[][] _cover, _front; readonly int _levels;

        public Blocker(Vector3[] v, int[] ix)
        {
            U0 = V0 = 1e9f; U1 = V1 = -1e9f; var q = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) { q[i] = new Vector3(v[i].Dot(A), v[i].Dot(B), v[i].Dot(S)); U0 = Math.Min(U0, q[i].X); U1 = Math.Max(U1, q[i].X); V0 = Math.Min(V0, q[i].Y); V1 = Math.Max(V1, q[i].Y); High = Math.Max(High, q[i].Z); Low = Math.Min(Low, q[i].Z); }
            Cell = Math.Max(U1 - U0, V1 - V0) / 504; int side = 512; _levels = 8; _w = new int[_levels]; _h = new int[_levels]; _cover = new float[_levels][]; _front = new float[_levels][];
            U0 -= Cell * 4; V0 -= Cell * 4; // a rim of four free spots all round
            var c = new float[side * side]; var f = new float[side * side]; Array.Fill(f, -1e9f);
            for (int t = 0; t < ix.Length; t += 3)
            {
                Vector3 a = q[ix[t]], b = q[ix[t + 1]], d = q[ix[t + 2]]; float ax = (a.X - U0) / Cell, ay = (a.Y - V0) / Cell, bx = (b.X - U0) / Cell, by = (b.Y - V0) / Cell, dx = (d.X - U0) / Cell, dy = (d.Y - V0) / Cell;
                float area = (bx - ax) * (dy - ay) - (by - ay) * (dx - ax); if (MathF.Abs(area) < 1e-9f) continue;
                int x0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(ax, Math.Min(bx, dx)) - 0.5f)), x1 = Math.Min(side - 1, (int)(Math.Max(ax, Math.Max(bx, dx)) - 0.5f)), y0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(ay, Math.Min(by, dy)) - 0.5f)), y1 = Math.Min(side - 1, (int)(Math.Max(ay, Math.Max(by, dy)) - 0.5f));
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f, k1 = ((px - ax) * (dy - ay) - (py - ay) * (dx - ax)) / area, k2 = ((bx - ax) * (py - ay) - (by - ay) * (px - ax)) / area; if (k1 < -1e-4f || k2 < -1e-4f || k1 + k2 > 1.0001f) continue;
                    int i = y * side + x; c[i] = 1; f[i] = Math.Max(f[i], a.Z + k1 * (b.Z - a.Z) + k2 * (d.Z - a.Z));
                }
            }
            for (int l = 0; l < _levels; l++)
            {
                _w[l] = _h[l] = side; _cover[l] = c; _front[l] = f; if (l == _levels - 1) break; int half = side / 2; var c2 = new float[half * half]; var f2 = new float[half * half];
                for (int y = 0; y < half; y++) for (int x = 0; x < half; x++)
                {
                    int i = y * 2 * side + x * 2; float sum = c[i] + c[i + 1] + c[i + side] + c[i + side + 1]; c2[y * half + x] = sum / 4;
                    f2[y * half + x] = sum <= 0 ? -1e9f : (c[i] * f[i] + c[i + 1] * f[i + 1] + c[i + side] * f[i + side] + c[i + side + 1] * f[i + side + 1]) / sum;
                }
                c = c2; f = f2; side = half;
            }
        }

        /// <summary>How much of a spot this wide the rock covers, and how near to the sun it is there.</summary>
        void Look(float u, float v, int l, out float cover, out float front)
        {
            float size = Cell * (1 << l), x = (u - U0) / size - 0.5f, y = (v - V0) / size - 0.5f; int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y), w = _w[l]; float fx = x - xi, fy = y - yi; var c = _cover[l]; var f = _front[l]; cover = 0; front = 0;
            for (int k = 0; k < 4; k++)
            {
                int cx = xi + (k & 1), cy = yi + (k >> 1); if ((uint)cx >= (uint)w || (uint)cy >= (uint)w) continue; float g = c[cy * w + cx]; if (g <= 0) continue;
                g *= ((k & 1) == 0 ? 1 - fx : fx) * (k < 2 ? 1 - fy : fy); cover += g; front += g * f[cy * w + cx];
            }
            if (cover > 0) front /= cover;
        }

        /// <summary>How much of the sun this rock leaves for a spot. bias, slope: how far in front of the spot something has to stand to count, so that a rock does not shade the very spot it is.</summary>
        public float Light(float u, float v, float w, float bias, float slope, float least, ref float top)
        {
            if (High <= w + bias || u < U0 - SoftMost || v < V0 - SoftMost || u > U1 + SoftMost || v > V1 + SoftMost) return 1;
            float wide = Math.Clamp(Soft * (High - w), least, SoftMost), sum = 0, near = 0; int l = Level(wide * 0.6f);
            for (int i = 0; i < 9; i++) { var t = Nine[i]; Look(u + t.X * wide, v + t.Y * wide, l, out float c, out float f); if (c > 0 && f > w + bias) { sum += c; near += c * f; } }
            if (sum < 0.004f) return 1; near /= sum; float r = Math.Clamp(Soft * (near - w), least, SoftMost), dark = 0, step = r * 0.36f; l = Level(step); float cell = Cell * (1 << l);
            foreach (var t in Taps)
            {
                Look(u + t.X * r, v + t.Y * r, l, out float c, out float f); if (c <= 0) continue; float free = bias + slope * (t.Z * r + cell);
                dark += c * Math.Clamp((f - w - free) / (0.35f * free + 0.02f), 0, 1);
            }
            top = Math.Max(top, near); return 1 - Math.Min(1, dark / Taps.Length);
        }
        int Level(float wide) => Math.Clamp((int)MathF.Round(MathF.Log2(Math.Max(1, wide / Cell))), 0, _levels - 1);
    }

    static readonly Vector3[] Taps = Disc(28), Nine = Disc(9);
    static Vector3[] Disc(int n) => Enumerable.Range(0, n).Select(i => { float a = i * 2.39996f, r = MathF.Sqrt((i + 0.5f) / n); return new Vector3(r * MathF.Cos(a), r * MathF.Sin(a), r); }).ToArray();

    // ---------------------------------------------------------------- all rocks of a battle

    readonly record struct Solid(SpaceRocks.Rock Rock, Vector3[] V, int[] Ix, Blocker Seen);

    /// <summary>The finished shadows of a place whose stones lie in the wide shadow of its planet (SpaceMap.Dusk): it takes a part of their sun, however high they float, and leaves them their shape. Ships are not asked: they have lights of their own and must stay to be seen.</summary>
    public static Shade Dusk(Shade shade, Func<Vector3, float> lit, Vector3 sun)
    {
        if (lit == null) return shade; var had = shade.Clouds?.GetImage(); had?.Convert(Image.Format.Rgh); int M = had?.GetWidth() ?? 512; var d = had?.GetData() ?? new byte[M * M * 4]; float step = Span * SpaceLook.Unit / M; var up = sun * (-SpaceLook.GasY / sun.Y);
        Parallel.For(0, M, z => // what the thick clouds take of the sun is already in there: both together
        {
            var row = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Half>(d.AsSpan(z * M * 4, M * 4)); for (int x = 0; x < M; x++) { float left = Math.Clamp(lit(new Vector3((x + 0.5f) * step - Span * SpaceLook.Unit / 2 + up.X, 0, (z + 0.5f) * step - Span * SpaceLook.Unit / 2 + up.Z)), 0, 1); row[x * 2] = (Half)(1 - (1 - (float)row[x * 2]) * left); if (left < 0.998f) row[x * 2 + 1] = (Half)1; }
        });
        return new(shade.Light, shade.Top) { Clouds = ImageTexture.CreateFromImage(Image.CreateFromData(M, M, false, Image.Format.Rgh, d)) };
    }

    /// <summary>The finished shadows of a place with a night laid over them that something in its sky throws (SpaceMap.Night): it reaches up as high as anything flies.</summary>
    public static Shade Night(Shade shade, Func<Vector3, float> lit, Vector3 sun)
    {
        if (lit == null) return shade; const int M = 512; var rough = new float[M * M]; float step = Span * SpaceLook.Unit / M; var up = sun * (-SpaceLook.GasY / sun.Y); // the spot of gas a ship is asked for lies where its shadow falls
        Parallel.For(0, M, z => { for (int x = 0; x < M; x++) rough[z * M + x] = Math.Clamp(lit(new Vector3((x + 0.5f) * step - Span * SpaceLook.Unit / 2 + up.X, 0, (z + 0.5f) * step - Span * SpaceLook.Unit / 2 + up.Z)), 0, 1); });
        var li = shade.Light.GetImage(); li.ClearMipmaps(); var ti = shade.Top.GetImage(); ti.ClearMipmaps(); ti.Convert(Image.Format.Rh); int n = li.GetWidth(), nt = ti.GetWidth(); var light = li.GetData(); var top = ti.GetData();
        Parallel.For(0, nt, y => // where a rock's shadow lies too it keeps that one's height as long as the night is thin: else the rock itself would go black
        {
            var row = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Half>(top.AsSpan(y * nt * 2, nt * 2)); for (int x = 0; x < nt; x++) { float here = rough[y * M / nt * M + x * M / nt]; if (here < (light[y * n / nt * n + x * n / nt] > 250 ? 0.998f : 0.5f)) row[x] = (Half)1; }
        });
        Parallel.For(0, n, y =>
        {
            float v = Math.Clamp((y + 0.5f) / n * M - 0.5f, 0, M - 1.001f); int yi = (int)v; v -= yi;
            for (int x = 0; x < n; x++) { float u = Math.Clamp((x + 0.5f) / n * M - 0.5f, 0, M - 1.001f); int i = yi * M + (int)u; u -= (int)u; light[y * n + x] = (byte)(light[y * n + x] * Mathf.Lerp(Mathf.Lerp(rough[i], rough[i + 1], u), Mathf.Lerp(rough[i + M], rough[i + M + 1], u), v) + 0.5f); }
        });
        li = Image.CreateFromData(n, n, false, Image.Format.R8, light); li.GenerateMipmaps(); return new(ImageTexture.CreateFromImage(li), ImageTexture.CreateFromImage(Image.CreateFromData(nt, nt, false, Image.Format.Rh, top))) { Clouds = shade.Clouds };
    }

    /// <summary>Works out everything about the rocks of one battle.</summary>
    public static (Shade shade, Skin[] skins) Rocks(IReadOnlyList<SpaceRocks.Rock> rocks)
    {
        var solid = new Solid[rocks.Count]; var meshes = rocks.Select(r => SpaceRocks.Mesh(r)).Select(m => m.SurfaceGetArrays(0)).Select(a => (a[(int)Mesh.ArrayType.Vertex].AsVector3Array(), a[(int)Mesh.ArrayType.Index].AsInt32Array())).ToArray();
        Parallel.For(0, rocks.Count, i =>
        {
            var place = SpaceRocks.Place(rocks[i]); var v = meshes[i].Item1.Select(p => place * p / SpaceLook.Unit).ToArray(); solid[i] = new Solid(rocks[i], v, meshes[i].Item2, new Blocker(v, meshes[i].Item2));
        });
        return (OnGas(solid.Select(s => s.Seen).ToArray()), solid.Select(s => Stone(s, solid)).ToArray());
    }

    static ImageTexture Finish(int n, Image.Format format, byte[] d) { var im = Image.CreateFromData(n, n, false, format, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im); }

    static Shade OnGas(Blocker[] rocks)
    {
        const int Tile = 64, Many = ShadePx / Tile, Few = ShadePx / TopPx; var light = new byte[ShadePx * ShadePx]; var top = new byte[TopPx * TopPx];
        float cell = Span / ShadePx; Array.Fill(light, (byte)255);
        Parallel.For(0, Many * Many, k =>
        {
            int tx = k % Many * Tile, ty = k / Many * Tile; Vector3 At(float x, float y) => new((x + 0.5f) * cell - Span / 2, Gas, (y + 0.5f) * cell - Span / 2);
            var mid = At(tx + Tile / 2, ty + Tile / 2); float u = mid.Dot(A), v = mid.Dot(B), w = mid.Dot(S), far = cell * Tile * 0.75f + SoftMost;
            var here = rocks.Where(r => u > r.U0 - far && u < r.U1 + far && v > r.V0 - far && v < r.V1 + far && r.High > w - far).ToArray(); if (here.Length == 0) return;
            for (int y = ty; y < ty + Tile; y++) for (int x = tx; x < tx + Tile; x++)
            {
                var p = At(x, y); u = p.Dot(A); v = p.Dot(B); w = p.Dot(S); float l = 1, high = -1e9f; foreach (var r in here) l *= r.Light(u, v, w, 0.02f, 0, 0.12f, ref high);
                light[y * ShadePx + x] = (byte)(l * 255 + 0.5f); if (x % Few == Few / 2 && y % Few == Few / 2 && high > -1e8f) top[y / Few * TopPx + x / Few] = (byte)Math.Clamp((high - w) * S.Y / TopHigh * 255 + 0.5f, 0, 255);
            }
        });
        return new Shade(Finish(ShadePx, Image.Format.R8, light), Finish(TopPx, Image.Format.R8, top));
    }

    // ---------------------------------------------------------------- stone

    static int SkinPx(SpaceRocks.Size s) => s switch { SpaceRocks.Size.Large => 2048, SpaceRocks.Size.Medium => 1024, _ => 512 };

    // the ball of directions unrolled into a square: up is its middle, down its four corners (space_rock.gdshader "unrolled")
    static Vector2 Unroll(Vector3 d) { d /= MathF.Abs(d.X) + MathF.Abs(d.Y) + MathF.Abs(d.Z); return d.Y >= 0 ? new Vector2(d.X, d.Z) : new Vector2((1 - MathF.Abs(d.Z)) * (d.X < 0 ? -1 : 1), (1 - MathF.Abs(d.X)) * (d.Z < 0 ? -1 : 1)); }
    static Vector3 Roll(float x, float z) { float y = 1 - MathF.Abs(x) - MathF.Abs(z); return (y >= 0 ? new Vector3(x, y, z) : new Vector3((1 - MathF.Abs(z)) * (x < 0 ? -1 : 1), y, (1 - MathF.Abs(x)) * (z < 0 ? -1 : 1))).Normalized(); }

    static Skin Stone(Solid me, Solid[] all)
    {
        int n = SkinPx(me.Rock.Size), m = n / 2; var stone = new byte[n * n * 4]; var light = new byte[m * m]; var off = new Vector3(me.Rock.At.X, me.Rock.At.Z, me.Rock.Shape) * 0.37f;
        // where its surface is, seen from its middle: its own triangles, unrolled
        var far = new float[m * m]; var v = me.V; var c = me.Rock.At; var at = v.Select(p => { var q = Unroll(p - c); return new Vector3((q.X * 0.5f + 0.5f) * m, (q.Y * 0.5f + 0.5f) * m, (p - c).Length()); }).ToArray(); var ix = me.Ix;
        for (int t = 0; t < ix.Length; t += 3)
        {
            Vector3 a = at[ix[t]], b = at[ix[t + 1]], d = at[ix[t + 2]]; float x0 = Math.Min(a.X, Math.Min(b.X, d.X)), x1 = Math.Max(a.X, Math.Max(b.X, d.X)), y0 = Math.Min(a.Y, Math.Min(b.Y, d.Y)), y1 = Math.Max(a.Y, Math.Max(b.Y, d.Y)); if (x1 - x0 > m / 4 || y1 - y0 > m / 4) continue;
            float area = (b.X - a.X) * (d.Y - a.Y) - (b.Y - a.Y) * (d.X - a.X); if (MathF.Abs(area) < 1e-9f) continue;
            for (int y = Math.Max(0, (int)(y0 - 0.5f)); y <= Math.Min(m - 1, (int)y1); y++) for (int x = Math.Max(0, (int)(x0 - 0.5f)); x <= Math.Min(m - 1, (int)x1); x++)
            {
                float px = x + 0.5f, py = y + 0.5f, k1 = ((px - a.X) * (d.Y - a.Y) - (py - a.Y) * (d.X - a.X)) / area, k2 = ((b.X - a.X) * (py - a.Y) - (b.Y - a.Y) * (px - a.X)) / area; if (k1 < -0.02f || k2 < -0.02f || k1 + k2 > 1.02f) continue;
                far[y * m + x] = a.Z + k1 * (b.Z - a.Z) + k2 * (d.Z - a.Z);
            }
        }
        Parallel.For(0, n, y =>
        {
            float z = (y + 0.5f) / n * 2 - 1; Span<float> g = stackalloc float[3];
            for (int x = 0; x < n; x++)
            {
                var d = Roll((x + 0.5f) / n * 2 - 1, z); int i = (y * n + x) * 4; if (d.Y < -0.8f) { stone[i] = stone[i + 1] = stone[i + 2] = 128; stone[i + 3] = 100; continue; } // never seen from above
                float r = far[(y >> 1) * m + (x >> 1)], r1 = far[Math.Clamp((y >> 1) + ((y & 1) * 2 - 1), 0, m - 1) * m + (x >> 1)], r2 = far[(y >> 1) * m + Math.Clamp((x >> 1) + ((x & 1) * 2 - 1), 0, m - 1)]; r = r1 > 0 && r2 > 0 ? r * 0.5f + (r1 + r2) * 0.25f : r;
                var p = d * (r > 0 ? r / me.Rock.R : 0.88f) + off; float rk = Layered(p.X, p.Y, p.Z, 5, n, null), rf = Layered(p.X, p.Y, p.Z, 19, n, null); Layered(p.X, p.Y, p.Z, 9, n, g);
                float a = (0.55f + 1.44f * rk * rk) * (0.75f + 0.5f * rf), k = 0.055f / SlopeMost;
                stone[i] = Signed(g[0] * k); stone[i + 1] = Signed(g[1] * k); stone[i + 2] = Signed(g[2] * k); stone[i + 3] = (byte)Math.Clamp(a / 2.5f * 255 + 0.5f, 0, 255);
            }
        });
        var near = all.Where(o => o.Seen.High > me.Seen.Low && o.Seen.U0 < me.Seen.U1 && o.Seen.U1 > me.Seen.U0 && o.Seen.V0 < me.Seen.V1 && o.Seen.V1 > me.Seen.V0).Select(o => o.Seen).ToArray(); float bias = 0.008f * me.Rock.R, least = 0.006f * me.Rock.R;
        Parallel.For(0, m, y =>
        {
            for (int x = 0; x < m; x++)
            {
                float r = far[y * m + x]; if (r <= 0) { light[y * m + x] = 128; continue; } var p = c + Roll((x + 0.5f) / m * 2 - 1, (y + 0.5f) / m * 2 - 1) * r; float l = 1, high = 0; foreach (var o in near) l *= o.Light(p.Dot(A), p.Dot(B), p.Dot(S), bias, 1.1f, least, ref high);
                light[y * m + x] = (byte)(l * 255 + 0.5f);
            }
        });
        return new Skin(Finish(n, Image.Format.Rgba8, stone), Finish(m, Image.Format.R8, light));
    }
    /// <summary>The steepest fine slope the skin can hold; space_rock.gdshader multiplies by it again.</summary>
    public const float SlopeMost = 2f;
    static byte Signed(float v) => (byte)Math.Clamp(v * 127 + 128, 1, 255);

    // smooth noise from a block of 64 x 64 x 64 random numbers, and layers of it, each turned and 2.13 times as fine (scene.js "f3")
    const int Block = 64; static readonly float[] Random = MakeRandom(), Finer = MakeFiner();
    static float[] MakeRandom() { var r = SpaceLook.Rng(90210); var t = new float[Block * Block * Block]; for (int i = 0; i < t.Length; i++) t[i] = (float)r(); return t; }
    /// <summary>For each of the five layers: how a place of the stone becomes a place in the block, nine numbers a layer.</summary>
    static float[] MakeFiner()
    {
        float[] turn = { 0, 0.80f, 0.60f, -0.80f, 0.36f, -0.48f, -0.60f, -0.48f, 0.64f }, l = new float[45]; l[0] = l[4] = l[8] = 1;
        for (int i = 1; i < 5; i++) for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++) { float s = 0; for (int k = 0; k < 3; k++) s += turn[y * 3 + k] * l[(i - 1) * 9 + k * 3 + x]; l[i * 9 + y * 3 + x] = s * 2.13f; }
        return l;
    }

    /// <summary>Five layers of noise at a place of the stone, f cells to a radius in the first one, and (if asked for) how steeply it climbs there along x, y and z. Layers finer than the picture can hold are left out.</summary>
    static float Layered(float px, float py, float pz, float f, int px0, Span<float> slope)
    {
        float a = 0.5f, s = 0, fine = f; bool want = slope.Length > 0; if (want) slope[0] = slope[1] = slope[2] = 0; px *= f; py *= f; pz *= f; var m = Finer;
        for (int i = 0; i < 45; i += 9, a *= 0.55f, fine *= 2.13f)
        {
            if (fine > px0 * 0.33f) { s += a * 0.5f; continue; } float o = 57 + 5.1f / 9 * i;
            s += a * Noise(m[i] * px + m[i + 1] * py + m[i + 2] * pz + o, m[i + 3] * px + m[i + 4] * py + m[i + 5] * pz + o, m[i + 6] * px + m[i + 7] * py + m[i + 8] * pz + o, want, out float gx, out float gy, out float gz);
            if (!want) continue; float k = a * f * (i == 36 ? 0.6f : 1); slope[0] += (m[i] * gx + m[i + 3] * gy + m[i + 6] * gz) * k; slope[1] += (m[i + 1] * gx + m[i + 4] * gy + m[i + 7] * gz) * k; slope[2] += (m[i + 2] * gx + m[i + 5] * gy + m[i + 8] * gz) * k;
        }
        return s / 1.05f;
    }
    internal static float Noise(float px, float py, float pz) => Noise(px, py, pz, false, out _, out _, out _);
    static float Noise(float px, float py, float pz, bool slope, out float gx, out float gy, out float gz)
    {
        float x0 = MathF.Floor(px), y0 = MathF.Floor(py), z0 = MathF.Floor(pz), x = px - x0, y = py - y0, z = pz - z0; int X = (int)x0 & 63, Y = ((int)y0 & 63) << 6, Z = ((int)z0 & 63) << 12, X1 = (X + 1) & 63, Y1 = (Y + 64) & 4095, Z1 = (Z + 4096) & 262143; var t = Random;
        float u = x * x * (3 - 2 * x), v = y * y * (3 - 2 * y), w = z * z * (3 - 2 * z), a = t[X | Y | Z], c = t[X | Y1 | Z], e = t[X | Y | Z1], h = t[X | Y1 | Z1], ba = t[X1 | Y | Z] - a, dc = t[X1 | Y1 | Z] - c, fe = t[X1 | Y | Z1] - e, kh = t[X1 | Y1 | Z1] - h;
        float ab = a + ba * u, cd = c + dc * u, ef = e + fe * u, hk = h + kh * u, q0 = ab + (cd - ab) * v, q1 = ef + (hk - ef) * v; gx = gy = gz = 0;
        if (slope) { float g0 = ba + (dc - ba) * v, g1 = fe + (kh - fe) * v; gx = (g0 + (g1 - g0) * w) * 6 * x * (1 - x); gy = ((cd - ab) + ((hk - ef) - (cd - ab)) * w) * 6 * y * (1 - y); gz = (q1 - q0) * 6 * z * (1 - z); }
        return q0 + (q1 - q0) * w;
    }
}
