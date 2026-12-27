using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space;

/// <summary>Shapes any place can use. The number picks the piece: the same number gives the same piece. All are about 1 in radius; fine: triangles to a radius (24 for a pebble's bigger brother, 90 for a rock of 3 km).</summary>
public static class SpaceForms
{
    /// <summary>A hard rock: a lump broken along flat faces, dented by a few craters, rough. carve: what somebody has cut out of it (a place, its distance to the rock there; gives the new distance). seen: false for what no player ever looks at.</summary>
    public static SpaceForm Rock(int seed, float fine = 44, Vector3? stretch = null, float sharp = 0.5f, Func<Vector3, float, float> carve = null, Func<Vector3, bool> seen = null)
    {
        var r = SpaceLook.Rng(seed); var long3 = stretch ?? new Vector3(1.12f, 0.80f, 0.92f); var cuts = Enumerable.Range(0, 22).Select(_ => (N: Toward(r), D: 0.62f + 0.34f * (float)r())).ToArray(); var pits = Enumerable.Range(0, 9).Select(_ => { float w = 0.10f + 0.42f * (float)Math.Pow(r(), 2.2); return (N: Toward(r), R: w); }).ToArray();
        float round = 0.07f * (1 - sharp) + 0.012f; int s = seed * 7;
        float F(Vector3 q)
        {
            var p = q / long3; var bent = p + new Vector3(Wave(p * 1.3f, s), Wave(p * 1.3f, s + 1), Wave(p * 1.3f, s + 2)) * 0.13f; float far = p.Length(), d = bent.Length() - 0.98f; if (d > 0.7f) return d * 0.75f;
            foreach (var (n, at) in cuts) d = Most(d, bent.Dot(n) - at, round);
            if (d < -0.45f) return d * 0.75f; var way = p / Math.Max(far, 1e-3f);
            foreach (var (n, w) in pits) { float a = (way - n).Length() / w; if (a < 1.5f) d += w * (a < 1 ? 0.30f * (1 - a * a) - 0.05f : -0.05f * Soft(1.5f, 1, a)); }
            var (first, second, who) = Cells(bent * 3.1f + Vector3.One * seed, s + 3); d += ((who & 255) / 255f - 0.5f) * 0.075f * Soft(0, 0.16f, second - first); // chunks that stand out or have fallen out
            d -= 0.075f * (Crests(bent * 2.3f, 5, s + 4) - 0.45f); return d * 0.75f;
        }
        return Make(carve == null ? F : q => carve(q, F(q)), long3 * 1.25f, 1 / fine, 0.42f, 0.1f, seen: seen);
    }

    /// <summary>Metal that was the heart of something bigger: long flat breaks, sharp edges, deep hollows with thin walls.</summary>
    public static SpaceForm Metal(int seed, float fine = 44, Vector3? stretch = null)
    {
        var r = SpaceLook.Rng(seed * 31 + 5); var long3 = stretch ?? new Vector3(1.25f, 0.72f, 0.85f); var cuts = Enumerable.Range(0, 15).Select(_ => (N: Toward(r), D: 0.52f + 0.40f * (float)r())).ToArray(); var holes = Enumerable.Range(0, 11).Select(_ => (At: Toward(r) * (0.80f + 0.25f * (float)r()), R: 0.10f + 0.26f * (float)(r() * r()))).ToArray(); int s = seed * 13;
        float F(Vector3 q)
        {
            var p = q / long3; float d = p.Length() - 1; if (d > 0.6f) return d * 0.7f; var bent = p + new Vector3(Wave(p * 2.1f, s), Wave(p * 2.1f, s + 1), Wave(p * 2.1f, s + 2)) * 0.05f;
            foreach (var (n, at) in cuts) d = Most(d, bent.Dot(n) - at, 0.006f); if (d < -0.5f) return d * 0.7f;
            foreach (var (at, w) in holes) d = Most(d, w - (bent - at).Length(), 0.035f); // thumb marks, as iron gets them
            var (first, second, who) = Cells(bent * new Vector3(4.6f, 2.1f, 4.6f) + Vector3.One * seed, s + 3); d += ((who & 255) / 255f - 0.5f) * 0.055f * Soft(0, 0.05f, second - first) + 0.018f * Soft(0.05f, 0, second - first);
            return (d - 0.018f * Wave(bent * 9, s + 5)) * 0.7f;
        }
        return Make(F, long3 * 1.15f, 1 / fine, 0.35f, 0.1f);
    }

    /// <summary>A pile of rubble that its own weight holds together: boulders of all sizes, lying in gravel.</summary>
    public static SpaceForm Rubble(int seed, float fine = 44, Vector3? stretch = null)
    {
        var long3 = stretch ?? new Vector3(1.15f, 0.78f, 0.9f); int s = seed * 17 + 3; var off = new Vector3(seed * 1.7f, seed * 0.9f, seed * 2.3f);
        float Body(Vector3 p) => p.Length() - 0.93f + 0.16f * Wave(p * 1.5f + off, s) + 0.07f * Wave(p * 3.1f + off, s + 1);
        float F(Vector3 q)
        {
            var p = q / long3; float d = Body(p); if (MathF.Abs(d) > 0.42f) return d * 0.7f; float body = d;
            void Boulders(float n, int k, float share)
            {
                var (near, _, who, at) = Points(p * n + off, s + k); if (near > 0.62f || (who & 255) / 255f > share || Body((at - off) / n) > 0.10f / n) return;
                var v = p * n + off - at; float r = 0.26f + 0.30f * (who >> 8 & 255) / 255f, b = v.Length() - r; // a ball with a few flat faces: a boulder
                for (int i = 0; i < 5; i++) { uint h = who * 2654435761u + (uint)i * 1640531527u; h ^= h >> 15; var face = new Vector3((h & 255) - 127.5f, (h >> 8 & 255) - 127.5f, (h >> 16 & 255) - 127.5f).Normalized(); b = Most(b, v.Dot(face) - r * (0.55f + 0.3f * (h >> 24) / 255f), 0.05f); }
                d = Math.Min(d, b / n);
            }
            Boulders(2.3f, 2, 0.6f); Boulders(4.7f, 3, 0.7f); Boulders(10, 4, 0.8f); return (d + 0.03f * Wave(p * 13, s + 6) * Soft(0.05f, 0, body - d)) * 0.7f;
        }
        return Make(F, long3 * 1.3f, 1 / fine, 0.30f, 0.1f);
    }
}
