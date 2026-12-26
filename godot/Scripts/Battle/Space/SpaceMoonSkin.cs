using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The skin of a moon without air, for one that is seen near enough to look at (<see cref="SpaceMoon.Relief"/>): craters of all sizes with rims, flat floors and peaks in their middle, dark plains of old lava in a second colour, bright rays round the young ones.
/// The light is painted with it, shadows included: no air softens the edge of its night, so rims catch the sun there while the floors behind them are black.
/// </summary>
static class SpaceMoonSkin
{
    readonly record struct Crater(Vector3 At, float R, float Deep, float Young);

    /// <summary>way: the direction of every point of the map from the moon's middle (nothing: outside of it); on: where a direction lies on the map. Red, green, blue as roots, and the root of the light.</summary>
    public static byte[] Paint(SpacePlanet p, Vector3 sun, Vector3[] way, int n, Func<Vector3, Vector2> on)
    {
        var craters = Craters(p.Seed, p.Craters / 0.8f); var off = new Vector3(p.Seed * 1.7f, p.Seed * 0.9f, p.Seed * 2.3f); var high = new float[n * n]; var plain = new float[n * n]; var rays = new float[n * n]; var skin = new byte[n * n * 4]; const float Night = -0.30f; // so far beyond the edge of night nothing stands high enough to see the sun
        Parallel.For(0, n * n, i => { var d = way[i]; if (d != default && d.Dot(sun) > Night - 0.25f) (high[i], plain[i], rays[i]) = Ground(d, craters, off, p.Mountains); });
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x; var d = way[i]; if (d == default) continue; float fine = SpaceNoise.Cloud(d * 34 + off, 4), broad = SpaceNoise.Cloud(d * 3.1f + off * 1.3f, 4), light = 0; var c = p.Colours;
                if (d.Dot(sun) > Night)
                {
                    int x0 = Math.Max(x - 1, 0), x1 = Math.Min(x + 1, n - 1), y0 = Math.Max(y - 1, 0), y1 = Math.Min(y + 1, n - 1); Vector3 P(int k) => way[k] * (1 + high[k]); var m = (P(y * n + x1) - P(y * n + x0)).Cross(P(y0 * n + x) - P(y1 * n + x));
                    light = m.LengthSquared() < 1e-16f ? 0 : Math.Max(0, m.Normalized().Dot(sun)); var from = d * (1 + high[i]);
                    for (float s = 0.012f; light > 0 && s < 0.42f; s *= 1.17f) // is there something higher on the way to the sun? The further away, the softer the edge of its shadow
                    {
                        var q = from + sun * s; float far = q.Length(); if (far > 1.075f) break; var at = on(q / far); int qx = (int)(at.X * n), qy = (int)(at.Y * n); if (qx < 0 || qy < 0 || qx >= n || qy >= n) break; float over = 1 + high[qy * n + qx] - far; if (over > 0) light *= Math.Clamp(1 - over / (0.004f + 0.035f * s), 0, 1);
                    }
                }
                var col = c[2].Lerp(c[3], SpaceNoise.Step(0.38f, 0.66f, broad)); col = col.Lerp(c[0].Lerp(c[1], 0.7f * SpaceNoise.Step(0.45f, 0.70f, broad)), plain[i]); col *= 0.74f + 0.52f * fine; col = col.Lerp(c[4], Math.Clamp(rays[i], 0, 0.75f));
                skin[i * 4] = Root(col.X); skin[i * 4 + 1] = Root(col.Y); skin[i * 4 + 2] = Root(col.Z); skin[i * 4 + 3] = Root(light);
            }
        });
        return skin; static byte Root(float v) => (byte)(MathF.Sqrt(Math.Clamp(v, 0, 1)) * 255);
    }

    /// <summary>Few great ones, many small ones: twice as small, nearly four times as many. The great ones are old: their floors are full of lava. much: 1 as on a moon seen from near; more: wider and deeper, for one that is small in the picture.</summary>
    static Crater[] Craters(int seed, float much)
    {
        var r = SpaceLook.Rng(seed * 57 + 3); float R() => (float)r(); Vector3 Any() { float y = R() * 2 - 1, a = R() * Mathf.Tau, s = MathF.Sqrt(1 - y * y); return new Vector3(s * MathF.Cos(a), y, s * MathF.Sin(a)); }
        return Enumerable.Range(0, 520).Select(i => { float size = 0.34f / MathF.Pow(i + 1, 0.52f); return new Crater(Any(), size * (0.85f + 0.3f * R()) * MathF.Sqrt(much), (0.55f + 0.45f * R()) * much, i > 7 && R() > 0.90f ? 0.5f + 0.5f * R() : 0); }).ToArray();
    }

    /// <summary>How high the ground is (in radii), how much of it is a dark plain, and how much bright dust lies on it.</summary>
    static (float High, float Plain, float Rays) Ground(Vector3 d, Crater[] craters, Vector3 off, float rough)
    {
        var bent = d + (new Vector3(SpaceNoise.Cloud(d * 6 + off, 3), SpaceNoise.Cloud(d * 6 + off + Vector3.One * 9, 3), SpaceNoise.Cloud(d * 6 + off + Vector3.One * 21, 3)) - Vector3.One * 0.5f) * 0.045f; // no crater is a perfect circle
        float sea = SpaceNoise.Step(0.52f, 0.62f, SpaceNoise.Cloud(d * 1.5f + off * 0.7f, 5)), high = (SpaceNoise.Cloud(d * 4.2f + off, 6) - 0.5f) * 0.050f * rough * (1 - 0.75f * sea) - 0.010f * sea + (SpaceNoise.Cloud(d * 26 + off, 3) - 0.5f) * 0.007f * rough, rays = 0;
        foreach (var c in craters)
        {
            float d2 = (bent - c.At).LengthSquared(), reach = c.Young > 0 ? 6 : 1.9f; if (d2 > c.R * c.R * reach * reach) continue; float t = MathF.Sqrt(d2) / c.R, big = SpaceNoise.Step(0.05f, 0.14f, c.R), tall = c.R * Math.Min(1, 0.45f + 0.03f / c.R) * c.Deep;
            if (t < 1) { float bowl = -(1 - t * t) * 0.55f, floor = -0.27f; high += tall * (Mathf.Lerp(bowl, Math.Max(bowl, floor), big) + 0.24f * t * t * t * t + 0.20f * big * MathF.Exp(-t * t * 60)); if (c.R > 0.13f) sea = Math.Max(sea, 0.85f * SpaceNoise.Step(0.86f, 0.62f, t)); }
            else if (t < 1.9f) { float out_ = (1.9f - t) / 0.9f; high += tall * 0.24f * out_ * out_ * out_; if (c.R > 0.05f) sea *= 1 - 0.8f * out_; }
            if (c.Young > 0) { var side = (bent - c.At).Cross(c.At); float round = MathF.Atan2(side.Dot(Math.Abs(c.At.Y) < 0.9f ? c.At.Cross(Vector3.Up).Normalized() : c.At.Cross(Vector3.Right).Normalized()), (bent - c.At).Dot(Math.Abs(c.At.Y) < 0.9f ? c.At.Cross(Vector3.Up).Normalized() : c.At.Cross(Vector3.Right).Normalized())), beam = SpaceNoise.Cloud(new Vector3(MathF.Cos(round) * 5, MathF.Sin(round) * 5, c.R * 90), 3); rays += c.Young * MathF.Pow(1 - t / reach, 2) * (t < 1.4f ? 0.8f : 1.5f * SpaceNoise.Step(0.48f, 0.70f, beam)); }
        }
        return (high, sea, rays);
    }
}
