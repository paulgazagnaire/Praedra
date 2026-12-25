using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The clouds of a chart. The rules know a cloud as a handful of circles; a chart shows it as ONE torn mass with a few heads, as the battle does: light where it meets the sun, dark behind, crisp against the wind and dissolved in dots at its lee.
/// Every circle is still a head of its own, so that one sees at a glance where a ship is hidden.
/// </summary>
public static partial class SpaceChart
{
    /// <summary>What the clouds do to each dot of a chart: how much of it they cover, how bright they are there, and how much of the light on the ground they keep off.</summary>
    readonly record struct Mass(float[] Body, float[] Tone, float[] Under);
    /// <summary>One wind for all places with clouds, as in the battle (The Veil, The Shallows): it blows away from the sun of the charts.</summary>
    static readonly Vector2 Lee = new Vector2(0.72f, 0.37f).Normalized();

    /// <summary>How readily heads flow into each other: the higher, the more each stays a ball of its own.</summary>
    const float Merge = 4.2f;

    /// <summary>w, h: the chart in dots; mid: its middle and k: dots for a metre.</summary>
    static Mass Clouds(IEnumerable<Rules.SpaceShape> gas, int w, int h, Vector2 mid, float k)
    {
        var body = new float[w * h]; var tone = new float[w * h]; var under = new float[w * h]; var side = Lee.Orthogonal(); var sun = new Vector3(SunX * 0.80f, SunY * 0.80f, 0.60f).Normalized(); var way = new Vector2(SunX, SunY).Normalized();
        foreach (var cloud in gas)
        {
            var heads = cloud.Circles.Select(c => (At: mid + new Vector2(c.X, -c.Y) / 1000f * k, R: Math.Max(1.1f, c.R / 1000f * k))).ToArray(); if (heads.Length == 0) continue; var necks = Necks(heads);
            float wide = heads.Sum(c => c.R * c.R) / heads.Sum(c => c.R), much = Step(3.5f, 7.5f, wide), most = heads.Max(c => c.R), room = most * 0.7f + 3; // on a small chart a head is a few dots wide: it keeps its light and its dark side, not its curls
            int x0 = Math.Max(0, (int)(heads.Min(c => c.At.X - c.R) - room)), x1 = Math.Min(w - 1, (int)(heads.Max(c => c.At.X + c.R) + room)), y0 = Math.Max(0, (int)(heads.Min(c => c.At.Y - c.R) - room)), y1 = Math.Min(h - 1, (int)(heads.Max(c => c.At.Y + c.R) + room)), n = x1 - x0 + 1, m = y1 - y0 + 1; if (n < 3 || m < 3) continue;
            var high = new float[n * m]; var here = new float[n * m]; var broad = new float[n * m];
            for (int y = 0; y < m; y++) for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + x0 + 0.5f, y + y0 + 0.5f); float a = (p - mid).Dot(Lee) / wide, b = (p - mid).Dot(side) / wide;
                var q = p + side * ((Fbm(a * 0.7f + 41, b * 1.3f + 7, 3) - 0.5f) * 0.95f * wide * much) + Lee * ((Fbm(a * 0.8f + 3, b * 1.9f + 23, 3) - 0.5f) * 1.25f * wide * much);
                // how deep inside the cloud: 1 in the middle of a head, 0 at its rim; heads and the necks between them flow into each other
                float sum = 0, size = 0, lee = 0, sunny = 0; void Add(Vector2 at, float r, float less) { var d = q - at; float t = 1 - d.Length() / r - less; if (t < -1.2f) return; float e = MathF.Exp(Merge * t); sum += e; size += e * r; lee += e * d.Dot(Lee) / r; sunny += e * d.Dot(way) / r; }
                foreach (var (at, r) in heads) Add(at, r, 0); foreach (var (from, to) in necks) { var d = to.At - from.At; float s = Math.Clamp((q - from.At).Dot(d) / Math.Max(0.01f, d.LengthSquared()), 0, 1); Add(from.At + d * s, Mathf.Lerp(from.R, to.R, s) * 0.86f, 0.10f); }
                if (sum <= 0) continue; float deep = MathF.Log(sum) / Merge; size /= sum; lee = Step(-0.35f, 0.95f, lee / sum);
                deep += 0.02f; float torn = deep - Mathf.Lerp(0.04f, 0.55f, lee) * much * MathF.Pow(Ridge(a * 0.7f + 13, b * 2.4f + 5, 3), 2); float shreds = 0.75f * lee * much * Step(0.50f, 0.80f, Ridge(a * 0.45f + 61, b * 2.1f + 15, 3)); if (torn <= -shreds) continue; int i = y * n + x; deep = Math.Max(0, deep);
                float dome = MathF.Sqrt(Math.Clamp(1 - (1 - deep) * (1 - deep), 0, 1)), curls = 0.72f * Puff(a * 1.05f + 40, b * 1.35f + 18) + 0.28f * Puff(a * 2.4f + 9, b * 3.0f + 4);
                high[i] = size * (0.9f * dome + 0.40f * much * curls); here[i] = Step(-shreds, Mathf.Lerp(0.07f, 0.62f, lee * much), torn); broad[i] = Step(-0.95f, 0.85f, sunny / sum);
            }
            if (much > 0) high = Smooth(high, n, m, 1);
            for (int y = 0; y < m; y++) for (int x = 0; x < n; x++)
            {
                int i = y * n + x, to = (y + y0) * w + x + x0; float High(int qx, int qy) => qx < 0 || qy < 0 || qx >= n || qy >= m ? 0 : high[qy * n + qx];
                if (here[i] > 0)
                {
                    float l = High(x - 1, y), u = High(x, y - 1), o = high[i]; if (l <= 0) l = o - 0.7f; if (u <= 0) u = o - 0.7f; float e = High(x + 1, y), d = High(x, y + 1); if (e <= 0) e = o - 0.7f; if (d <= 0) d = o - 0.7f; // the rim is no cliff
                    float lit = Math.Max(0, new Vector3(l - e, u - d, 2.2f).Normalized().Dot(sun)), dark = 0, through = 0; // how much cloud the sun has come through
                    for (float s = 1; s < wide * 4; s += 1) { int qx = (int)(x + 0.5f + way.X * s), qy = (int)(y + 0.5f + way.Y * s); if (qx < 0 || qy < 0) break; through += here[qy * n + qx]; }
                    for (float s = 1; s < wide * 1.8f; s += 1) dark = Math.Max(dark, (High((int)(x + 0.5f + way.X * s), (int)(y + 0.5f + way.Y * s)) - o - s * 0.62f) / (0.5f * wide)); float all = Mathf.Lerp(MathF.Exp(-Mathf.Lerp(0.26f, 0.52f, much) * through / wide), broad[i], 0.38f * much), light = Mathf.Lerp(0.36f, 0.15f, much) + (Mathf.Lerp(0.52f, 0.64f, much) * all + (0.25f + 0.65f * much) * Math.Max(-0.22f, lit - sun.Z) + 0.12f) * (1 - 0.34f * Math.Min(1, dark)); light = Math.Max(light, 0.78f * all); // no black hole in the sunny side
                    if (here[i] >= body[to]) { body[to] = here[i]; tone[to] = light; }
                }
                float off = 0, far = 1.1f * wide + 1; for (float s = 0; s < far; s += 1) { int qx = (int)(x + 0.5f + way.X * s), qy = (int)(y + 0.5f + way.Y * s); if (qx >= 0 && qy >= 0) off = Math.Max(off, here[qy * n + qx] * (1 - s / far)); } under[to] = Math.Max(under[to], off);
            }
        }
        return new Mass(body, tone, under);
    }

    /// <summary>What holds a cloud together: every head is tied to the nearest one that already hangs on it, unless a ship would see daylight between them.</summary>
    static List<((Vector2 At, float R) From, (Vector2 At, float R) To)> Necks((Vector2 At, float R)[] heads)
    {
        var necks = new List<((Vector2, float), (Vector2, float))>(); var on = new List<int> { 0 }; var off = Enumerable.Range(1, heads.Length - 1).ToList();
        while (off.Count > 0) { float Gap((int I, int J) p) => heads[p.I].At.DistanceTo(heads[p.J].At) - heads[p.I].R - heads[p.J].R; var (a, b) = on.SelectMany(i => off.Select(j => (i, j))).MinBy(Gap); if (Gap((a, b)) < 1.2f * (heads[a].R + heads[b].R)) necks.Add((heads[a], heads[b])); on.Add(b); off.Remove(b); }
        return necks;
    }

    /// <summary>Round heads close beside each other with creases between them, 0.5 to 1.</summary>
    static float Puff(float x, float y)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y); float best = 0.25f; for (int j = iy - 1; j <= iy + 1; j++) for (int i = ix - 1; i <= ix + 1; i++) { float dx = i + 0.15f + 0.7f * Some(i, j + 71) - x, dy = j + 0.15f + 0.7f * Some(i + 37, j) - y, r = 0.75f + 0.35f * Some(i + 5, j + 11); best = Math.Max(best, 1 - (dx * dx + dy * dy) / (r * r)); }
        return MathF.Sqrt(best);
    }
}
