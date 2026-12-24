using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Where people live on the world of Night Side, and the lamps they light. Light from up here comes in points: dense in the hearts of the cities, in chains along the roads, and dark land between.</summary>
public static class NightLights
{
    public const float Reach = 118; // kilometres from the middle of the map to its rim

    static float Land(float x, float y) { float wx = SkyNoise.Layers(x * 0.03f, y * 0.03f, 1.7f, 4) - 0.5f, wy = SkyNoise.Layers(x * 0.03f, y * 0.03f, 7.7f, 4) - 0.5f; return SkyNoise.Layers(x * 0.021f + 1.2f * wx + 4, y * 0.021f + 1.2f * wy, 3.3f, 7, 0.55f) - 0.485f; }

    /// <summary>The map of the world: r how many lamps burn there (0 none, 1 all), g the same along the roads, b land over sea.</summary>
    public static ImageTexture World(int n)
    {
        var land = new float[n * n]; float px = 2 * Reach / n; Parallel.For(0, n, j => { for (int i = 0; i < n; i++) land[j * n + i] = Land((i + 0.5f) * px - Reach, (j + 0.5f) * px - Reach); });
        float Ground(Vector2 p) { int i = (int)((p.X + Reach) / px), j = (int)((p.Y + Reach) / px); return i < 0 || j < 0 || i >= n || j >= n ? -1 : land[j * n + i]; }
        var r = SpaceLook.Rng(4711); float F() => (float)r(); var towns = new List<(Vector2 At, float Wide, float Bright)>();
        // a few great cities, harbours by choice; round each its suburbs; and towns of every size
        for (int i = 0; i < 20000 && towns.Count < 42; i++) { var p = new Vector2(F() * 2 - 1, F() * 2 - 1) * Reach * 0.95f; float g = Ground(p), wide = 3.6f + 8.0f * F() * F(); if (g < 0.006f || g > 0.06f || towns.Any(t => (t.At - p).Length() < 1.45f * (t.Wide + wide))) continue; towns.Add((p, wide, 1)); }
        foreach (var (at, wide, _) in towns.ToArray()) for (int i = 0; i < 16; i++) { float a = F() * Mathf.Tau, far = wide * (0.8f + 2.1f * F()); var p = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * far; if (Ground(p) > 0.003f) towns.Add((p, wide * (0.10f + 0.22f * F() * F()) + 0.4f, 0.55f + 0.35f * F())); }
        int great = towns.Count; for (int i = 0; i < 20000 && towns.Count < great + 330; i++) { var p = new Vector2(F() * 2 - 1, F() * 2 - 1) * Reach; float g = Ground(p), wide = 0.35f + 2.1f * MathF.Pow(F(), 3); if (g < 0.004f || F() < g * 7 || towns.Any(t => (t.At - p).Length() < 1.3f * (t.Wide + wide) + 1.5f)) continue; towns.Add((p, wide, 0.45f + 0.4f * F())); }
        var road = new float[n * n]; void Dot(Vector2 p, float bright)
        {
            float a = (p.X + Reach) / px - 0.5f, b = (p.Y + Reach) / px - 0.5f; int i = (int)MathF.Floor(a), j = (int)MathF.Floor(b); if (i < 0 || j < 0 || i >= n - 1 || j >= n - 1) return; a -= i; b -= j; int k = j * n + i;
            road[k] = Math.Max(road[k], bright * (1 - a) * (1 - b)); road[k + 1] = Math.Max(road[k + 1], bright * a * (1 - b)); road[k + n] = Math.Max(road[k + n], bright * (1 - a) * b); road[k + n + 1] = Math.Max(road[k + n + 1], bright * a * b);
        }
        // every town has a road to its two or three nearest neighbours that are bigger, as roads grow; where it would cross the sea there is none
        int all = towns.Count; for (int i = 0; i < all; i++)
        {
            var (at, wide, _) = towns[i]; foreach (var (to, w2, _) in towns.Take(all).Where(t => t.Wide > wide).OrderBy(t => (t.At - at).LengthSquared()).Take(wide > 1.2f ? 3 : 2).ToArray())
            {
                float far = (to - at).Length(); if (far > 46) continue; int m = (int)(far / px * 1.5f) + 1; var side = new Vector2(at.Y - to.Y, to.X - at.X) / far; var way = new Vector2[m + 1]; int wet = 0;
                for (int k = 0; k <= m; k++) { float t = (float)k / m, w = MathF.Sin(MathF.PI * t); var p = at + (to - at) * t; p += side * w * (far * 0.75f * (SkyNoise.Layers(p.X * 0.9f / far + at.X, p.Y * 0.9f / far, 2.2f, 3) - 0.5f) + 1.6f * (SkyNoise.Layers(p.X * 0.33f, p.Y * 0.33f, 5.2f, 3) - 0.5f)); way[k] = p; if (Ground(p) < 0) wet++; }
                if (wet > m / 12) continue; float bright = 0.30f + 0.22f * F() + 0.12f * SkyNoise.Step(1, 4, wide); foreach (var p in way) Dot(p, bright); for (float d = 2 + 5 * F(); d < far; d += 2.5f + 9 * F()) towns.Add((way[(int)(d / far * m)], 0.18f + 0.35f * F() * F(), 0.35f + 0.4f * F())); // villages along it
            }
        }
        int c = n / 2; var live = new float[c * c]; float cell = 2 * Reach / c; foreach (var (at, wide, bright) in towns)
        {
            float reach = wide * 3.4f; int i0 = Math.Max(0, (int)((at.X - reach + Reach) / cell)), i1 = Math.Min(c - 1, (int)((at.X + reach + Reach) / cell)), j0 = Math.Max(0, (int)((at.Y - reach + Reach) / cell)), j1 = Math.Min(c - 1, (int)((at.Y + reach + Reach) / cell)); if (j1 < j0 || i1 < i0) continue;
            Parallel.For(j0, j1 + 1, j =>
            {
                for (int i = i0; i <= i1; i++)
                {
                    var e = new Vector2((i + 0.5f) * cell - Reach, (j + 0.5f) * cell - Reach) - at; float d = e.Length() / wide; if (d > 3.4f) continue; var q = e / wide; var w = e.Length() > 1e-4f ? e.Normalized() : Vector2.Zero;
                    float finger = SkyNoise.Layers(w.X * 2.6f + at.X, w.Y * 2.6f + at.Y, d * 0.35f, 3), broken = SkyNoise.Layers(q.X * 2.7f + at.Y, q.Y * 2.7f, 4.4f, 5, 0.6f); d *= 1.30f - 0.65f * finger; float s = bright * MathF.Exp(-d * 1.35f) * (0.35f + 1.3f * broken) + (broken - 0.52f) * 1.5f * MathF.Exp(-d * 0.8f) * SkyNoise.Step(0.1f, 0.5f, d) - 0.05f;
                    int o = j * c + i; live[o] = Math.Max(live[o], Math.Clamp(s, 0, 1)); // (each row belongs to one worker, the towns come one after the other)
                }
            });
        }
        float Live(float u, float v) { float a = Math.Clamp(u * c - 0.5f, 0, c - 1.01f), b = Math.Clamp(v * c - 0.5f, 0, c - 1.01f); int i = (int)a, j = (int)b; a -= i; b -= j; int k = j * c + i; float x = live[k] + (live[k + 1] - live[k]) * a, y = live[k + c] + (live[k + c + 1] - live[k + c]) * a; return x + (y - x) * b; }
        return SkyNoise.Paint(n, n, false, (u, v) => { int k = Math.Min((int)(v * n), n - 1) * n + Math.Min((int)(u * n), n - 1); float g = land[k]; return new(Live(u, v) * SkyNoise.Step(-0.001f, 0.003f, g), Math.Min(1, road[k]), Math.Clamp(0.5f + g * 5, 0, 1), 0); });
    }

    /// <summary>A piece of city that repeats without a seam, 9 km wide: nothing but lamps, in rows along the streets of districts that lie at angles of their own. The brighter a lamp, the sooner it is lit where few people live:
    /// avenues burn everywhere, side streets only in the hearts. r a lamp, g the great squares and harbours, b the light that lies over a block.</summary>
    public static ImageTexture Lamps(int n)
    {
        const int D = 6; const float Wide = 9; var lamp = new float[n * n]; var great = new float[n * n]; float H(int x, int y, int k) => SpaceLook.Hash((x % D + D) % D, (y % D + D) % D, k); Vector2 Seat(int x, int y) => new Vector2(x + 0.15f + 0.7f * H(x, y, 31), y + 0.15f + 0.7f * H(x, y, 32)) * (Wide / D);
        (int X, int Y) Near(Vector2 p) { int X = (int)MathF.Floor(p.X / Wide * D), Y = (int)MathF.Floor(p.Y / Wide * D); (int, int) best = default; float far = 1e9f; for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) { float d = (Seat(X + i, Y + j) - p).LengthSquared(); if (d < far) { far = d; best = (X + i, Y + j); } } return best; }
        void Light(float[] to, Vector2 p, float bright, float wide)
        {
            float a = p.X / Wide * n, b = p.Y / Wide * n; int r = (int)(wide * 2.4f) + 1, i0 = (int)MathF.Floor(a), j0 = (int)MathF.Floor(b);
            for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++) { float dx = i0 + i + 0.5f - a, dy = j0 + j + 0.5f - b, v = bright * MathF.Exp(-(dx * dx + dy * dy) / (wide * wide)); int k = ((j0 + j) % n + n) % n * n + ((i0 + i) % n + n) % n; if (v > to[k]) to[k] = v; }
        }
        float fine = n / 2048f; for (int Y = 0; Y < D; Y++) for (int X = 0; X < D; X++)
        {
            var at = Seat(X, Y); float turn = H(X, Y, 33) * 1.57f, street = 0.115f + 0.10f * H(X, Y, 34), step = 0.044f + 0.026f * H(X, Y, 35); var r = SpaceLook.Rng(X * 91 + Y * 17 + 5); float F() => (float)r(); var u = new Vector2(MathF.Cos(turn), MathF.Sin(turn)); var w = new Vector2(-u.Y, u.X); bool round = H(X, Y, 36) < 0.12f; int m = (int)(1.9f / street);
            for (int way = 0; way < 2; way++) for (int j = -m; j <= m; j++)
            {
                bool avenue = (j + 40) % 5 == 0; float rank = avenue ? 0.84f : 0.36f + 0.44f * F(), shift = 0.25f * street * (F() - 0.5f);
                for (float s = -1.9f; s < 1.9f; s += avenue ? step * 0.8f : step * (way == 0 ? 1 : 1.25f))
                {
                    if (F() < (avenue ? 0.16f : 0.25f)) continue; float a = s + step * 0.8f * (F() - 0.5f), b = j * street + shift; var p = way == 0 ? at + u * a + w * b : at + w * a + u * b; if (round) { if (way == 0) { if (j < 0) continue; float turned = s / 1.9f * MathF.PI; p = at + (u * MathF.Cos(turned) + w * MathF.Sin(turned)) * (j * street * 1.3f + 0.05f); } else { if (j < -4 || j > 4) continue; float turned = j * 0.349f; p = at + (u * MathF.Cos(turned) + w * MathF.Sin(turned)) * a; } }
                    if (Near(p) != (X, Y)) continue; Light(lamp, p, Math.Clamp(rank + 0.30f * (F() - 0.5f), 0.05f, 1), (avenue ? 1.75f : 1.4f) * fine);
                }
            }
            for (int i = 0; i < 9; i++) { var p = at + new Vector2(F() - 0.5f, F() - 0.5f) * 1.5f; Light(great, p, 0.35f + 0.65f * F() * F(), (3.0f + 5 * F() * F()) * fine); }
        }
        return SkyNoise.Paint(n, n, false, (u, v) => { int k = Math.Min((int)(v * n), n - 1) * n + Math.Min((int)(u * n), n - 1); var (x, y) = Near(new Vector2(u, v) * Wide); return new(lamp[k], great[k], 0.25f + 0.75f * H(x, y, 37), 0); });
    }

    /// <summary>The weather of the world: r how thick the clouds are, g thin torn ones.</summary>
    public static ImageTexture Weather(int n) => SkyNoise.Paint(n, n, false, (u, v) =>
    {
        float x = (u * 2 - 1) * Reach, y = (v * 2 - 1) * Reach, dx = x + 34, dy = y - 22, far = MathF.Sqrt(dx * dx + dy * dy), turn = 3.2f * MathF.Exp(-far / 15), cx = MathF.Cos(turn), sx = MathF.Sin(turn); x = dx * cx - dy * sx - 34; y = dx * sx + dy * cx + 22;
        float wx = SkyNoise.Layers(x * 0.05f, y * 0.05f, 2.7f, 4) - 0.5f, wy = SkyNoise.Layers(x * 0.05f, y * 0.05f, 5.7f, 4) - 0.5f, k = SkyNoise.Layers(x * 0.036f + 1.6f * wx, y * 0.065f + 1.6f * wy, 9.1f, 7, 0.56f), storm = MathF.Exp(-far * far / 260); float cover = SkyNoise.Step(0.50f, 0.74f, k + 0.16f * storm); return new(cover, SkyNoise.Threads(x * 0.09f + wx, y * 0.16f + wy, 3.9f, 5) * SkyNoise.Step(0.42f, 0.6f, k), 0, 0);
    });
}
