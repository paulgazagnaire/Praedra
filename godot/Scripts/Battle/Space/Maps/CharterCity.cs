using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The two pictures the city under Charter is drawn from (charter_world.gdshader). Districts are cells round their own middle, never a grid: avenues run where two cells meet, streets where the smaller cells inside them do.</summary>
static class CharterCity
{
    static float H(int x, int y, int k) => SpaceLook.Hash(x, y, k);
    /// <summary>How far a point is from the border of its cell (in cells), and which cell it is. wrap: the pattern repeats after so many cells, 0 never.</summary>
    static (float Edge, int Cx, int Cy) Cell(Vector2 p, int seed, int wrap = 0, float loose = 0.86f)
    {
        int bx = (int)MathF.Floor(p.X), by = (int)MathF.Floor(p.Y); int W(int v) => wrap == 0 ? v : ((v % wrap) + wrap) % wrap; Vector2 At(int x, int y) => new(x + 0.5f + loose * (H(W(x), W(y), seed) - 0.5f), y + 0.5f + loose * (H(W(x), W(y), seed + 71) - 0.5f));
        float best = 1e9f; Vector2 mine = default; int cx = 0, cy = 0; for (int y = by - 1; y <= by + 1; y++) for (int x = bx - 1; x <= bx + 1; x++) { var q = At(x, y); float d = q.DistanceSquaredTo(p); if (d < best) { best = d; mine = q; cx = x; cy = y; } }
        float edge = 1e9f; for (int y = cy - 2; y <= cy + 2; y++) for (int x = cx - 2; x <= cx + 2; x++) { if (x == cx && y == cy) continue; var q = At(x, y); var way = q - mine; edge = Math.Min(edge, ((mine + q) / 2 - p).Dot(way) / way.Length()); }
        return (edge, W(cx), W(cy));
    }
    /// <summary>The old seas, kilometres: east, south, how wide. One lies behind the middle of the field from every side, so that it is dark where the ships fight.</summary>
    static readonly (float X, float Y, float Big)[] Basins = [(-1, -57, 14), (-56, -30, 12), (64, -60, 15), (34, -88, 9), (-26, -92, 9), (-58, 16, 14), (-88, -58, 10), (60, 6, 13), (4, 60, 14), (-44, 74, 12), (56, 62, 13), (98, -22, 11), (-98, 30, 12), (20, 104, 12), (-14, 12, 7)];
    static float Noise(Vector2 p, float z, int layers) => SpaceNoise.Cloud(new Vector3(p.X, p.Y, z), layers);

    /// <summary>The whole ground under the field, reach kilometres to each side: r avenues, g how much light burns round them, b basins, alpha from gold to white. Every district grows from its own middle as frost does: arms, twigs on the
    /// arms, twigs on the twigs, until it meets its neighbour or a shore.</summary>
    public static ImageTexture World(int n, float reach, Vector2 heart)
    {
        var r = SpaceLook.Rng(4711); float R() => (float)r(); float px = 2 * reach / n; const float Step = 15.5f; int cells = (int)(reach / Step) + 1; var line = new float[n * n]; var glow = new float[n * n];
        // how deep in a basin a point lies: over 0.35 is water; bays, points and islands come from the noise
        float Sea(Vector2 p) { var w = p + new Vector2(Noise(p * 0.055f, 3, 4) - 0.5f, Noise(p * 0.055f, 11, 4) - 0.5f) * 26; float f = -9; foreach (var (x, y, big) in Basins) f = Math.Max(f, 1 - w.DistanceTo(new Vector2(x, y)) / big); return f < -1.2f ? f : f + 1.35f * (Noise(p * 0.15f, 7, 6) - 0.5f); }
        var sea = new float[n * n]; var wet = new float[n * n]; Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { float f = sea[y * n + x] = Sea(new Vector2((x + 0.5f) * px - reach, (y + 0.5f) * px - reach)); wet[y * n + x] = SpaceNoise.Step(0.27f, 0.43f, f); } }); float At(float[] f, Vector2 p) { int x = (int)((p.X + reach) / px), y = (int)((p.Y + reach) / px); return x < 0 || y < 0 || x >= n || y >= n ? 1 : f[y * n + x]; }
        var hubs = new System.Collections.Generic.List<(Vector2 At, float Big, float White, float Bright)> { (heart, 1.45f, 0.42f, 0.66f) }; for (int y = -cells; y <= cells; y++) for (int x = -cells; x <= cells; x++) { var p = new Vector2(x + (y & 1) * 0.5f + 0.7f * (R() - 0.5f), y + 0.7f * (R() - 0.5f)) * Step; float big = 0.55f + 0.75f * R() * R() + 0.2f * R(), white = R() * R(), bright = (0.45f + 0.65f * R()) * (1 - 0.34f * MathF.Exp(-MathF.Pow((p.Length() - 54) / 26, 2))); if (p.DistanceTo(heart) < 15 || At(wet, p) > 0.1f) continue; hubs.Add((p, big, white, bright)); }
        // which middles can be the nearest one: looked up by squares of eight kilometres
        const float Square = 8; int wide = (int)(2 * reach / Square) + 3; var close = new int[wide * wide][]; Parallel.For(0, close.Length, i => { var mid = new Vector2(i % wide - 0.5f, i / wide - 0.5f) * Square - Vector2.One * reach; close[i] = [.. Enumerable.Range(0, hubs.Count).Where(h => hubs[h].At.DistanceTo(mid) < 44)]; });
        int Nearest(Vector2 p, out float d, out float second) { int best = 0, at = Math.Clamp((int)((p.Y + reach) / Square) + 1, 0, wide - 1) * wide + Math.Clamp((int)((p.X + reach) / Square) + 1, 0, wide - 1); d = second = 1e9f; foreach (int i in close[at]) { float q = hubs[i].At.DistanceTo(p) / hubs[i].Big; if (q < d) { second = d; d = q; best = i; } else if (q < second) second = q; } return best; }
        void Draw(Vector2 a, Vector2 b, float from, float to, float wide) // one straight piece, kilometres
        {
            var pa = (a + Vector2.One * reach) / px; var pb = (b + Vector2.One * reach) / px; float w = Math.Max(wide / px, 0.62f); int x0 = (int)MathF.Floor(Math.Min(pa.X, pb.X) - w * 2.2f), x1 = (int)MathF.Ceiling(Math.Max(pa.X, pb.X) + w * 2.2f), y0 = (int)MathF.Floor(Math.Min(pa.Y, pb.Y) - w * 2.2f), y1 = (int)MathF.Ceiling(Math.Max(pa.Y, pb.Y) + w * 2.2f); var way = pb - pa; float len = Math.Max(way.LengthSquared(), 1e-4f);
            for (int y = Math.Max(0, y0); y <= Math.Min(n - 1, y1); y++) for (int x = Math.Max(0, x0); x <= Math.Min(n - 1, x1); x++) { var q = new Vector2(x + 0.5f, y + 0.5f); float f = Math.Clamp((q - pa).Dot(way) / len, 0, 1), d = (pa + way * f).DistanceTo(q) / w, v = Mathf.Lerp(from, to, f) * MathF.Exp(-d * d); int k = y * n + x; if (v > line[k]) line[k] = v; }
        }
        void Grow(int hub, Vector2 at, float angle, float far, float bright, int deep)
        {
            var h = hubs[hub]; float gone = 0, piece = deep == 0 ? 0.55f : 0.42f, next = piece * (0.6f + R()); int side = R() < 0.5f ? -1 : 1; float turn = (R() - 0.5f) * (R() < 0.6f ? 0.24f : 0.07f); while (gone < far)
            {
                angle += turn + (R() - 0.5f) * 0.16f; Vector2 On(float by) => at + new Vector2(MathF.Cos(angle + by), MathF.Sin(angle + by)) * piece; if (At(wet, On(0)) > 0.10f) { float by = 9; for (float q = 0.2f; q < 1.7f && by > 8; q += 0.2f) foreach (float s in new[] { side * q, -side * q }) if (At(wet, On(s)) <= 0.10f) { by = s; break; } if (by > 8) return; angle += by; } // along the shore
                var to = On(0); if (Nearest(to, out float d, out float second) != hub || second - d < 0.35f) return; float f0 = gone / far, f1 = (gone + piece) / far; Draw(at, to, bright * (1 - 0.62f * f0), bright * (1 - 0.62f * f1), deep == 0 ? 0.075f : 0.055f); at = to; gone += piece; next -= piece;
                if (next < 0 && deep < 3) { float left = (far - gone) * (deep == 0 ? 0.62f : 0.55f); if (left > 0.4f) { Grow(hub, at, angle + side * (0.95f + 0.2f * R()), left * (0.6f + 0.6f * R()), bright * (deep == 0 ? 0.80f : 0.78f) * (1 - 0.35f * f1), deep + 1); side = -side; } next = (deep == 0 ? 0.42f : 0.5f) + 0.45f * R(); }
            }
        }
        for (int i = 0; i < hubs.Count; i++)
        {
            var h = hubs[i]; int arms = i == 0 ? 11 : 4 + (int)(R() * 4); float turn = R() * Mathf.Tau; for (int a = 0; a < arms; a++) { float way = turn + (a + (i == 0 ? 0.15f : 0.6f) * (R() - 0.5f)) * Mathf.Tau / arms, off = h.Big * (0.15f + 0.9f * R()), lean = (R() - 0.5f) * 0.9f; Grow(i, h.At + new Vector2(MathF.Cos(way), MathF.Sin(way)) * off, way + lean, (i == 0 ? 12.5f : 8.5f * h.Big) * (0.8f + 0.4f * R()), h.Bright, 0); }
            // round roads about the middle, seldom closed
            int rings = i == 0 ? 3 : (int)(R() * 2.6f); for (int q = 0; q < rings; q++) { float far = h.Big * (1.25f + 1.9f * q) * (0.85f + 0.3f * R()), from = R() * Mathf.Tau, much = Mathf.Tau * (0.45f + 0.7f * R()), wave = R() * 9, bright = h.Bright * (0.72f - 0.13f * q); int m = 14 + (int)(far * 7); Vector2 On(int k) { float w = from + much * k / m; return h.At + new Vector2(MathF.Cos(w), MathF.Sin(w)) * far * (1 + 0.07f * MathF.Sin(w * 3 + wave)); } for (int k = 0; k < m; k++) if (At(wet, On(k + 1)) < 0.2f) Draw(On(k), On(k + 1), bright, bright, 0.06f); }
        }
        // the great roads from middle to middle: in long bends, round the water where they can, over it on a bridge where not
        for (int i = 0; i < hubs.Count; i++) for (int j = i + 1; j < hubs.Count; j++)
        {
            var (at, to) = (hubs[i].At, hubs[j].At); float d = at.DistanceTo(to); if (d > Step * 1.45f || H(i, j, 3) > 0.62f) continue; float b = (0.34f + 0.3f * H(i, j, 5)) * 0.8f, angle = (to - at).Angle() + 1.5f * (H(i, j, 9) - 0.5f);
            for (int k = 0; k < 90 && at.DistanceTo(to) > 0.45f; k++)
            {
                float left = at.DistanceTo(to), most = left < 4 ? 0.35f : 0.075f; angle += Math.Clamp(Mathf.AngleDifference(angle, (to - at).Angle()), -most, most); Vector2 On(float by, float far) => at + new Vector2(MathF.Cos(angle + by), MathF.Sin(angle + by)) * far;
                if (left > 2.5f && At(wet, On(0, 1.2f)) > 0.10f) { float l = At(wet, On(-0.6f, 1.2f)), r2 = At(wet, On(0.6f, 1.2f)); if (Math.Min(l, r2) < 0.5f) angle += l < r2 ? -0.32f : 0.32f; } var next = On(0, 0.45f); Draw(at, next, b, b, 0.05f); at = next;
            }
        }
        return SpaceWorld.Paint(n, (u, v) =>
        {
            var p = new Vector2(u * 2 - 1, v * 2 - 1) * reach; int k = (int)(v * n) * n + (int)(u * n), hub = Nearest(p, out float d, out float second); var h = hubs[hub]; float middle = MathF.Exp(-p.DistanceTo(h.At) / (1.15f * h.Big)), burn = h.Bright * (0.20f + 0.80f * MathF.Exp(-p.DistanceTo(h.At) / (4.2f * h.Big))) * (0.35f + 1.1f * SpaceNoise.Step(0.30f, 0.68f, Noise(p * 0.16f, 41, 5)));
            float shore = MathF.Exp(-MathF.Pow((sea[k] - 0.215f) / 0.016f, 2)) * (0.25f + 0.55f * SpaceNoise.Step(0.40f, 0.62f, Noise(p * 0.09f, 53, 3)));
            return new Color(Math.Min(1, Math.Max(line[k], shore) * 0.85f + 0.5f * middle * h.Bright), Math.Min(1, burn * (0.6f + 0.4f * SpaceNoise.Step(0, 1.2f, second - d))), wet[k], Math.Clamp(h.White + 0.35f * middle, 0, 1));
        });
    }

    /// <summary>A piece of streets that repeats: r streets, g lanes, b single lamps, alpha roofs. Its lines are as wide as they are because it is mostly seen small.</summary>
    public static ImageTexture Frost(int n) => SpaceWorld.Paint(n, (u, v) =>
    {
        var p = new Vector2(u, v); var (e1, x1, y1) = Cell(p * 11, 101, 11); var (e2, x2, y2) = Cell(p * 34, 131, 34, 0.8f); var (e3, x3, y3) = Cell(p * 104, 171, 104, 0.7f); float soft = 1f / n; float Line(float e, float cells, float wide) => MathF.Exp(-MathF.Pow(e / cells / (soft * wide), 2));
        float life = H(x2, y2, 7), r = Math.Max(Line(e1, 11, 2.2f), (0.35f + 0.55f * life) * Line(e2, 34, 1.7f)), g = Line(e3, 104, 1.5f) * (0.15f + 0.85f * H(x2, y2, 8)) * (0.4f + 0.6f * H(x1, y1, 6)), middle = 0.5f - Math.Min(e3, 0.5f);
        float lamp = H(x3, y3, 3) > 0.86f ? MathF.Exp(-MathF.Pow(middle / 0.30f, 2)) : 0; return new Color(r, g, lamp, 0.3f * H(x1, y1, 9) + 0.4f * H(x2, y2, 11) + 0.3f * H(x3, y3, 13));
    });
}
