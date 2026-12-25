using System;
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
    static float Noise(Vector2 p, float z, int layers) => SpaceNoise.Cloud(new Vector3(p.X, p.Y, z), layers);

    /// <summary>The whole ground under the field, reach kilometres to each side: r avenues, g how much light burns round them, b basins, alpha from gold to white. Every district grows from its own middle as frost does: arms, twigs on the
    /// arms, twigs on the twigs, until it meets its neighbour or a shore.</summary>
    public static ImageTexture World(int n, float reach, Vector2 heart)
    {
        var r = SpaceLook.Rng(4711); float R() => (float)r(); float px = 2 * reach / n; const float Step = 15.5f; int cells = (int)(reach / Step) + 1; var line = new float[n * n]; var glow = new float[n * n];
        float Wet(Vector2 p) { var w = p + new Vector2(Noise(p * 0.12f, 3, 3) - 0.5f, Noise(p * 0.12f, 11, 3) - 0.5f) * 5; if (p.DistanceTo(heart) < 17) return 0; var (e, x, y) = Cell(w / 19f, 5); float much = H(x, y, 91) < 0.17f ? SpaceNoise.Step(0.03f, 0.20f, e + 0.16f * (Noise(p * 0.22f, 7, 4) - 0.5f)) : 0; var (e2, x2, y2) = Cell(w / 7f, 23); return H(x2, y2, 57) < 0.05f ? Math.Max(much, SpaceNoise.Step(0.06f, 0.24f, e2)) : much; }
        var wet = new float[n * n]; Parallel.For(0, n, y => { for (int x = 0; x < n; x++) wet[y * n + x] = Wet(new Vector2((x + 0.5f) * px - reach, (y + 0.5f) * px - reach)); }); float At(float[] f, Vector2 p) { int x = (int)((p.X + reach) / px), y = (int)((p.Y + reach) / px); return x < 0 || y < 0 || x >= n || y >= n ? 1 : f[y * n + x]; }
        var hubs = new System.Collections.Generic.List<(Vector2 At, float Big, float White, float Bright)> { (heart, 1.5f, 0.62f, 0.86f) }; for (int y = -cells; y <= cells; y++) for (int x = -cells; x <= cells; x++) { var p = new Vector2(x + (y & 1) * 0.5f + 0.7f * (R() - 0.5f), y + 0.7f * (R() - 0.5f)) * Step; float big = 0.55f + 0.75f * R() * R() + 0.2f * R(), white = R() * R(), bright = 0.45f + 0.65f * R(); if (p.DistanceTo(heart) < 15 || At(wet, p) > 0.1f) continue; hubs.Add((p, big, white, bright)); }
        int Nearest(Vector2 p, out float d, out float second) { int best = -1; d = second = 1e9f; for (int i = 0; i < hubs.Count; i++) { float q = hubs[i].At.DistanceTo(p) / hubs[i].Big; if (q < d) { second = d; d = q; best = i; } else if (q < second) second = q; } return best; }
        void Draw(Vector2 a, Vector2 b, float from, float to, float wide) // one straight piece, kilometres
        {
            var pa = (a + Vector2.One * reach) / px; var pb = (b + Vector2.One * reach) / px; float w = Math.Max(wide / px, 0.62f); int x0 = (int)MathF.Floor(Math.Min(pa.X, pb.X) - w * 2.2f), x1 = (int)MathF.Ceiling(Math.Max(pa.X, pb.X) + w * 2.2f), y0 = (int)MathF.Floor(Math.Min(pa.Y, pb.Y) - w * 2.2f), y1 = (int)MathF.Ceiling(Math.Max(pa.Y, pb.Y) + w * 2.2f); var way = pb - pa; float len = Math.Max(way.LengthSquared(), 1e-4f);
            for (int y = Math.Max(0, y0); y <= Math.Min(n - 1, y1); y++) for (int x = Math.Max(0, x0); x <= Math.Min(n - 1, x1); x++) { var q = new Vector2(x + 0.5f, y + 0.5f); float f = Math.Clamp((q - pa).Dot(way) / len, 0, 1), d = (pa + way * f).DistanceTo(q) / w, v = Mathf.Lerp(from, to, f) * MathF.Exp(-d * d); int k = y * n + x; if (v > line[k]) line[k] = v; }
        }
        void Grow(int hub, Vector2 at, float angle, float far, float bright, int deep)
        {
            var h = hubs[hub]; float gone = 0, piece = deep == 0 ? 0.55f : 0.42f, next = piece * (0.6f + R()); int side = R() < 0.5f ? -1 : 1; float turn = (R() - 0.5f) * 0.05f; while (gone < far)
            {
                angle += turn + (R() - 0.5f) * 0.16f; var to = at + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * piece; if (At(wet, to) > 0.35f || Nearest(to, out float d, out float second) != hub || second - d < 0.35f) return; float f0 = gone / far, f1 = (gone + piece) / far; Draw(at, to, bright * (1 - 0.62f * f0), bright * (1 - 0.62f * f1), deep == 0 ? 0.075f : 0.055f); at = to; gone += piece; next -= piece;
                if (next < 0 && deep < 3) { float left = (far - gone) * (deep == 0 ? 0.62f : 0.55f); if (left > 0.4f) { Grow(hub, at, angle + side * (0.95f + 0.2f * R()), left * (0.6f + 0.6f * R()), bright * (deep == 0 ? 0.80f : 0.78f) * (1 - 0.35f * f1), deep + 1); side = -side; } next = (deep == 0 ? 0.42f : 0.5f) + 0.45f * R(); }
            }
        }
        for (int i = 0; i < hubs.Count; i++) { var h = hubs[i]; int arms = i == 0 ? 12 : 5 + (int)(R() * 4); float turn = R() * Mathf.Tau; for (int a = 0; a < arms; a++) Grow(i, h.At, turn + (a + (i == 0 ? 0 : 0.35f * (R() - 0.5f))) * Mathf.Tau / arms, (i == 0 ? 12.5f : 8.5f * h.Big) * (0.8f + 0.4f * R()), h.Bright, 0); }
        // the great roads from middle to middle: straight, over water on a bridge
        for (int i = 0; i < hubs.Count; i++) for (int j = i + 1; j < hubs.Count; j++) { float d = hubs[i].At.DistanceTo(hubs[j].At); if (d > Step * 1.45f || H(i, j, 3) > 0.62f) continue; float b = 0.34f + 0.3f * H(i, j, 5); Draw(hubs[i].At, hubs[j].At, b * 0.8f, b * 0.8f, 0.05f); }
        return SpaceWorld.Paint(n, (u, v) =>
        {
            var p = new Vector2(u * 2 - 1, v * 2 - 1) * reach; int k = (int)(v * n) * n + (int)(u * n), hub = Nearest(p, out float d, out float second); var h = hubs[hub]; float middle = MathF.Exp(-p.DistanceTo(h.At) / (1.15f * h.Big)), burn = h.Bright * (0.20f + 0.80f * MathF.Exp(-p.DistanceTo(h.At) / (4.2f * h.Big))) * (0.35f + 1.1f * SpaceNoise.Step(0.30f, 0.68f, Noise(p * 0.16f, 41, 5)));
            return new Color(Math.Min(1, line[k] * 0.85f + 0.5f * middle * h.Bright), Math.Min(1, burn * (0.6f + 0.4f * SpaceNoise.Step(0, 1.2f, second - d))), wet[k], Math.Clamp(h.White + 0.35f * middle, 0, 1));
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
