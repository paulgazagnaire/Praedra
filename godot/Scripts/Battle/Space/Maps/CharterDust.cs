using System;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Charter's dust: gold and light brown streams between the ships and the city, one wind for all of them (Paul, 2026-12-26: the planet stays visible, a few layers of dust lie in between). Drawn as the far dust behind its ring is (Charter.Arm): soft heaps, dark
/// lanes, no outline anywhere. Painted once when the place is made, light and all, so that a layer costs a single look into a picture (charter_dust.gdshaderinc).
/// </summary>
public static class CharterDust
{
    /// <summary>Kilometres on the ground from the middle of the picture to its edge.</summary>
    public const float Reach = 90;
    static readonly Vector2 Wind = new(0.945f, -0.327f), Across = new(0.327f, 0.945f); // x east, y south
    // each stream: how far across the wind it lies and where along the wind it is thickest, kilometres. Two of the high ones cross the ring where the player looks
    static readonly (float V, float U)[] Low = [(-55, -8), (-23, -14), (7, 14), (37, -22), (66, 10)], High = [(-33, 10), (-9, 29), (22, -4), (53, -24), (-70, -20)];

    /// <summary>Two layers in one picture, the wind along its x. r, g: the low one, how much sun it gets (0 dark brown, 1 gold) and how thick it is; b, alpha: the same of the high one. sun: the way to it on the map.</summary>
    public static ImageTexture Streams(int n, Vector2 sun)
    {
        var s = new Vector2(sun.Dot(Wind), sun.Dot(Across)).Normalized(); var low = Layer(n, Low, 2.9f, 3.4f, 5, s); var high = Layer(n, High, 3.5f, 4.4f, 47, s);
        return SpaceWorld.Paint(n, (u, v) => { int i = (int)(v * n) * n + (int)(u * n); return new Color(low.Sun[i], low.Thick[i], high.Sun[i], high.Thick[i]); });
    }

    // wide: half as wide as a stream is; heap: how large its heaps are, kilometres
    static (float[] Sun, float[] Thick) Layer(int n, (float V, float U)[] streams, float wide, float heap, int seed, Vector2 sun)
    {
        const int Coarse = 8; int m = n / Coarse; float px = 2 * Reach / n; var body = new float[n * n]; var lane = new float[n * n]; var broad = new float[m * m]; var o = Vector3.One * seed;
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) * px - Reach, v = (y + 0.5f) * px - Reach, rim = SpaceNoise.Step(Reach, Reach * 0.85f, Math.Max(Math.Abs(u), Math.Abs(v))), lies = 0, middle = 9; if (rim <= 0) continue;
                for (int i = 0; i < streams.Length; i++)
                {
                    float off = v - streams[i].V; if (Math.Abs(off) > 4 * wide + 7) continue; var along = new Vector3(u / 34, i * 7.3f, seed); off += 14 * (SpaceNoise.Cloud(along, 3) - 0.5f); // it winds,
                    float heart = (u - streams[i].U) / 17, much = Math.Max(0.06f + 0.70f * SpaceNoise.Step(0.44f, 0.66f, SpaceNoise.Cloud(along * 1.9f + o, 2)), MathF.Exp(-heart * heart)), w = wide * (0.55f + 0.65f * much), here = much * MathF.Exp(-off * off / (w * w)); if (here > lies) { lies = here; middle = off / w; } // thins out and thickens again
                }
                if (lies < 0.012f) continue;
                var q = new Vector3(u / 2.1f, v, 0) / heap + o; var bent = new Vector3(SpaceNoise.Cloud(q * 0.9f + Vector3.One * 7, 3), SpaceNoise.Cloud(q * 0.9f + Vector3.One * 19, 3), SpaceNoise.Cloud(q * 0.9f + Vector3.One * 37, 3)) - Vector3.One * 0.5f; q += bent * 1.5f;
                float cloud = SpaceNoise.Cloud(q * 1.7f + Vector3.One * 17, 6, 0.64f), dark = SpaceNoise.Cloud(q * 1.2f + Vector3.One * 71, 6, 0.60f);
                body[y * n + x] = rim * lies * (0.10f + 1.50f * SpaceNoise.Step(0.40f, 0.70f, cloud)); middle += 1.6f * bent.Y + 0.15f; lane[y * n + x] = Math.Max(SpaceNoise.Step(0.48f, 0.62f, dark), MathF.Exp(-middle * middle / 0.07f) * SpaceNoise.Step(0.36f, 0.50f, dark)); // and one dark lane in shreds down its middle, as in the galaxy
            }
        });
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) broad[y / Coarse * m + x / Coarse] += body[y * n + x] / (Coarse * Coarse);
        float Broad(float x, float y) { x = Math.Clamp(x / Coarse - 0.5f, 0, m - 1.001f); y = Math.Clamp(y / Coarse - 0.5f, 0, m - 1.001f); int i = (int)x, j = (int)y; return Mathf.Lerp(Mathf.Lerp(broad[j * m + i], broad[j * m + i + 1], x - i), Mathf.Lerp(broad[j * m + m + i], broad[j * m + m + i + 1], x - i), y - j); }
        // one bright side and one dark side for a whole stream: what lies a third of its width nearer to the sun decides, not the next heap
        var lit = new float[n * n]; float step = 0.55f * wide / px; Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x; float before = Broad(x + sun.X * step, y + sun.Y * step), after = Broad(x - sun.X * step, y - sun.Y * step), a = 1 - MathF.Exp(-1.55f * body[i]);
                lit[i] = Math.Clamp((0.50f + 1.35f * (after - before) + 0.22f * (body[i] - Broad(x, y))) * (1 - 0.80f * lane[i]), 0, 1); body[i] = Math.Clamp(a, 0, 1);
            }
        });
        return (lit, body);
    }
}
