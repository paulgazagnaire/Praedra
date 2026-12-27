using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The thin part of a place's clouds (order 155: no cloud stands alone): a torn veil that runs from one thick cloud to the next, or out to the edge of the field. Way: metres, x to the right, z towards a camera at 0 degrees, and half
/// how wide it is there. It lies under the ships and hides nothing.
/// </summary>
public sealed record VeilLook(params (float X, float Z, float Wide)[] Way)
{
    /// <summary>How much of it there is where it begins and where it ends.</summary>
    public float From { get; init; } = 1; public float To { get; init; } = 1;
    /// <summary>Which of the place's two veil colours it has there: 0 the first, 1 the second.</summary>
    public float HueFrom { get; init; } public float HueTo { get; init; }
    /// <summary>How deep its folds are: at 0 it is a smooth band, at 1 it lies over itself and shows the bright lines of a curtain. And how much of it is torn away (0 to 1).</summary>
    public float Folds { get; init; } = 1; public float Torn { get; init; } = 0.52f;
    /// <summary>0: a curtain of threads, torn all over. 1: gas: soft and whole along its middle, torn at its sides, and it thins out quickly behind the cloud it comes from.</summary>
    public float Gas { get; init; }
    public int Seed { get; init; }
}

/// <summary>The colours of a place's veils in its sun, one for each end of the hue, and in their own shade (light, not picture colours); Most: how much they may hide of what lies under them; Sharp: how much of their threads one sees, 0 is mist and 1 is hair; Lumps: how much it bulges like a cloud, 0 is smooth cloth; Wind: which way its fine wisps are drawn out (length 1), none and they curl every way.</summary>
public sealed record VeilInk(Vector3 Lit, Vector3 Other, Vector3 Shade, float Most = 0.5f, float Sharp = 0.3f, float Lumps = 0, Vector2 Wind = default)
{
    /// <summary>As <see cref="CloudLook.Pale"/>.</summary>
    public float Pale { get; init; }
}

/// <summary>
/// Paints all veils of a place into one map as seen from above, once, while the battle loads. A veil is a thin sheet that hangs in the wind: thousands of threads side by side, each a little beside its neighbour. Where the sheet turns
/// back over itself its threads lie close together, and that is a bright line, as in a curtain or in the light on the floor of a pool.
/// r: how much, g: how much of the sun reaches it, b: its hue, a: how much of another sheet that lies deeper.
/// </summary>
public static class SpaceVeils
{
    /// <summary>All veils of a place, finished: their colours, how much of them is where, the sheet they are drawn on, and whether some of it lies deeper (gas has no second sheet: it is soft, nobody sees the one move against the other, and looking it up costs time).</summary>
    public sealed record Prepared(VeilInk Ink, ImageTexture Map, ArrayMesh Sheet, bool Deep);

    /// <summary>Off only to measure what they cost (`off=veils` in a still).</summary>
    public static bool On = true;
    const int N = 1536, Sheets = 3;

    public static Prepared Paint(IReadOnlyList<VeilLook> looks, VeilInk ink, Vector3 sun, bool wide)
    {
        if (!On || ink == null || looks.Count == 0) return null; float span = SpaceLook.Span, px = span / N, far = wide ? SpaceMap.WidePlaces : 1; var maps = new float[looks.Count][][]; var boxes = new Rect2I[looks.Count];
        Parallel.For(0, looks.Count, k => maps[k] = Threads(looks[k], px, far, out boxes[k]));
        float[] near = new float[N * N], deep = new float[N * N], hue = new float[N * N]; var some = new bool[Cells * Cells];
        for (int k = 0; k < looks.Count; k++) { var b = boxes[k]; var m = maps[k]; Parallel.For(0, b.Size.Y, y => { for (int x = 0; x < b.Size.X; x++) { int o = y * b.Size.X + x, i = (b.Position.Y + y) * N + b.Position.X + x; near[i] += m[0][o]; deep[i] += m[1][o]; hue[i] += m[2][o]; } }); }
        near = Soft(near, px, ink.Sharp); deep = Soft(deep, px, ink.Sharp); if (ink.Lumps > 0) Parallel.For(0, N, y => { for (int x = 0; x < N; x++) if (near[y * N + x] is > 0.002f and var much) near[y * N + x] = much * Math.Max(0, 1 + ink.Lumps * 3.4f * (SkyNoise.Layers(x * px / 620, y * px / 620, 3.3f, 5, 0.55f) - 0.47f)); }); var to = new Vector2(sun.X, sun.Z).Normalized(); var bytes = new byte[N * N * 4];
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                int i = y * N + x; float all = near[i] + deep[i], before = 0; if (all > 0.002f) for (int s = 1; s <= 7; s++) { float d = 34 * s * (1 + 0.25f * s) / px; int a = Math.Clamp((int)(x + to.X * d), 0, N - 1), b = Math.Clamp((int)(y + to.Y * d), 0, N - 1); before += near[b * N + a]; }
                float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1, rim = SkyNoise.Step(0.99f, 0.80f, Math.Max(Math.Abs(u), Math.Abs(v))); // it is gone before the map ends
                bytes[i * 4] = Byte((1 - MathF.Exp(-1.3f * near[i])) * rim); bytes[i * 4 + 1] = Byte(0.25f + 0.75f * MathF.Exp(-0.22f * before)); bytes[i * 4 + 2] = Byte(all > 1e-4f ? hue[i] / all : 0); bytes[i * 4 + 3] = Byte((1 - MathF.Exp(-1.3f * deep[i])) * rim); if (Math.Max(bytes[i * 4], bytes[i * 4 + 3]) > 8) some[y * Cells / N * Cells + x * Cells / N] = true;
            }
        });
        var im = Image.CreateFromData(N, N, false, Image.Format.Rgba8, bytes); im.GenerateMipmaps(); return new(ink, ImageTexture.CreateFromImage(im), Net(some, 2), looks.Any(l => l.Gas < 1)); static byte Byte(float v) => (byte)(Math.Clamp(v, 0, 1) * 255 + 0.5f);
    }

    /// <summary>The field in so many squares a side: a sheet of haze or veils is only as big as the squares that have something in them, empty space costs nothing.</summary>
    public const int Cells = 64;

    /// <summary>The net of such a sheet: these squares and so many round each of them, for what the wind and the slanted view move.</summary>
    public static ArrayMesh Net(bool[] some, int room)
    {
        bool Near(int x, int z) { for (int b = Math.Max(0, z - room); b <= Math.Min(Cells - 1, z + room); b++) for (int a = Math.Max(0, x - room); a <= Math.Min(Cells - 1, x + room); a++) if (some[b * Cells + a]) return true; return false; }
        const int Row = Cells + 1; var v = new Vector3[Row * Row]; for (int i = 0; i < v.Length; i++) v[i] = new Vector3((float)(i % Row) / Cells - 0.5f, 0, (float)(i / Row) / Cells - 0.5f) * SpaceLook.Span; var ix = new List<int>();
        for (int z = 0; z < Cells; z++) for (int x = 0; x < Cells; x++) if (Near(x, z)) { int o = z * Row + x; ix.AddRange([o, o + 1, o + Row, o + 1, o + Row + 1, o + Row]); }
        var m = new ArrayMesh(); if (ix.Count == 0) return m; var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.Index] = ix.ToArray(); m.Fill(Mesh.PrimitiveType.Triangles, arrays); return m;
    }

    /// <summary>The threads and the cloth between them: so much of what lies there stays sharp, the rest is spread over 150 m.</summary>
    static float[] Soft(float[] all, float px, float sharp)
    {
        int r = Math.Max(1, (int)(75 / px)); var a = (float[])all.Clone(); var b = new float[N * N];
        for (int n = 0; n < 4; n++) { int step = n % 2 == 0 ? 1 : N, line = n % 2 == 0 ? N : 1; var (from, to) = (a, b); Parallel.For(0, N, k => { int o = k * line; float sum = 0; for (int i = 0; i <= r; i++) sum += from[o + i * step]; for (int i = 0; i < N; i++) { to[o + i * step] = sum / (2 * r + 1); if (i + r + 1 < N) sum += from[o + (i + r + 1) * step]; if (i - r >= 0) sum -= from[o + (i - r) * step]; } }); (a, b) = (b, a); }
        for (int i = 0; i < a.Length; i++) a[i] = a[i] * (1 - sharp) + all[i] * sharp; return a;
    }

    /// <summary>The threads of one veil, laid down one by one: how much lies on every spot of the box round it, how much of it belongs to the deeper sheet, and the hue times how much.</summary>
    static float[][] Threads(VeilLook l, float px, float far, out Rect2I box)
    {
        const float Cell = 130; var way = l.Way.Select(w => new Vector3(w.X * far, w.Z * far, w.Wide * far)).ToArray(); int parts = way.Length - 1; var lengths = new float[parts + 1]; for (int i = 0; i < parts; i++) lengths[i + 1] = lengths[i] + new Vector2(way[i + 1].X - way[i].X, way[i + 1].Y - way[i].Y).Length(); float length = lengths[parts];
        Vector3 At(float d) { int i = 0; while (i < parts - 1 && d > lengths[i + 1]) i++; return Spline(i, (d - lengths[i]) / (lengths[i + 1] - lengths[i])); }
        Vector3 Spline(int i, float t) { Vector3 a = i > 0 ? way[i - 1] : way[0] * 2 - way[1], b = way[i], c = way[i + 1], d = i + 2 <= parts ? way[i + 2] : way[parts] * 2 - way[parts - 1]; return 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t)); }
        float most = way.Max(w => w.Z), x0 = way.Min(w => w.X) - 2.2f * most, x1 = way.Max(w => w.X) + 2.2f * most, y0 = way.Min(w => w.Y) - 2.2f * most, y1 = way.Max(w => w.Y) + 2.2f * most; int Pix(float v) => Math.Clamp((int)(v / px + N / 2f), 0, N - 1);
        box = new Rect2I(Pix(x0), Pix(y0), Pix(x1) - Pix(x0) + 1, Pix(y1) - Pix(y0) + 1); int w0 = box.Size.X, h0 = box.Size.Y; var near = new float[w0 * h0]; var deep = new float[w0 * h0]; var hue = new float[w0 * h0]; if (w0 < 3 || h0 < 3) return [near, deep, hue];
        // a grid over the sheet, across it and along it: where each knot of it hangs, and how much cloth there is
        const int Across = 96; int along = Math.Max(4, (int)(length / Cell)); var place = new Vector2[(Across + 1) * (along + 1)]; var cloth = new float[(Across + 1) * (along + 1)];
        for (int sheet = 0; sheet < Sheets; sheet++)
        {
            float z = l.Seed * 7.3f + sheet * 19.1f;
            for (int j = 0; j <= along; j++)
            {
                float t = (float)j / along, d = t * length; var p = At(d); var q = At(Math.Min(d + 60, length)) - At(Math.Max(d - 60, 0)); var fore = new Vector2(q.X, q.Y).Normalized(); var side = new Vector2(-fore.Y, fore.X); float much = Mathf.Lerp(l.To, l.From, MathF.Pow(1 - t, 1 + 0.6f * l.Gas)), a = d / 1000;
                for (int i = 0; i <= Across; i++)
                {
                    float s = 2f * i / Across - 1, wave = 1.15f * (SkyNoise.N3(s * 1.3f + z, a * 0.42f, z) - 0.5f) + 0.55f * (SkyNoise.N3(s * 3.1f + z, a * 0.9f + 5, z + 3) - 0.5f) + 0.12f * (SkyNoise.N3(s * 7.5f, a * 1.9f + 9, z + 7) - 0.5f), drift = 0.7f * (SkyNoise.N3(a * 0.55f, z, 2.2f) - 0.5f);
                    float hangs = 0.72f * s + l.Folds * 1.25f * wave + drift; place[j * (Across + 1) + i] = new Vector2(p.X, p.Y) + side * (hangs * p.Z) + fore * (l.Folds * 260 * (SkyNoise.N3(s * 2.2f, a * 0.7f, z + 11) - 0.5f));
                    float torn = SkyNoise.Layers(s * 2.6f + z, a * 0.55f, z + 13, 3), rags = SkyNoise.Threads(s * 5.5f + z, a * 0.35f, z + 17, 3), hole = l.Torn + l.Gas * (0.62f * s * s - 0.24f); cloth[j * (Across + 1) + i] = much * p.Z / most * MathF.Pow(Math.Max(0, 1 - s * s), 0.7f + 0.5f * l.Gas) * SkyNoise.Step(hole - 0.12f, hole + 0.16f - 0.06f * l.Gas, torn + 0.30f * (rags - 0.3f)) * (0.35f + 1.3f * Mathf.Lerp(rags, 0.45f, 0.35f * l.Gas)) * 2 / Sheets;
                }
            }
            // its threads: so many that between two of them there is never a gap, even where the veil is widest
            int threads = (int)(1.9f * most / px * 2.2f), steps = (int)(length / px / 0.9f); float one = 1.44f * most * length / px / px / threads / steps; var into = sheet == Sheets - 1 && l.Gas < 1 ? deep : near;
            for (int a = 0; a < threads; a++)
            {
                float s = (a + 0.5f) / threads * Across; int i = Math.Min((int)s, Across - 1); s -= i; float hair = 0.45f + 1.1f * SpaceLook.Hash(a, sheet, 731 + l.Seed); float shift = SpaceLook.Hash(a, sheet, 732 + l.Seed);
                for (int b = 0; b < steps; b++)
                {
                    float t = (b + shift) / steps * along; int j = Math.Min((int)t, along - 1), k = j * (Across + 1) + i; t -= j; float c0 = cloth[k] + (cloth[k + 1] - cloth[k]) * s, c1 = cloth[k + Across + 1] + (cloth[k + Across + 2] - cloth[k + Across + 1]) * s, much = c0 + (c1 - c0) * t; if (much < 0.004f) continue;
                    var p = place[k].Lerp(place[k + 1], s); p += (place[k + Across + 1].Lerp(place[k + Across + 2], s) - p) * t; float x = p.X / px + N / 2f - box.Position.X - 0.5f, y = p.Y / px + N / 2f - box.Position.Y - 0.5f; int X = (int)x, Y = (int)y; if (x < 0 || y < 0 || X >= w0 - 1 || Y >= h0 - 1) continue; x -= X; y -= Y;
                    much *= one * hair; int o = Y * w0 + X; into[o] += much * (1 - x) * (1 - y); into[o + 1] += much * x * (1 - y); into[o + w0] += much * (1 - x) * y; into[o + w0 + 1] += much * x * y; hue[o] += much * Mathf.Lerp(l.HueFrom, l.HueTo, (float)b / steps);
                }
            }
        }
        return [near, deep, hue];
    }
}
