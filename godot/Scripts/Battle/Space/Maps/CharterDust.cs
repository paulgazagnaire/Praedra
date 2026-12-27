using System;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Charter's dust: layers of gold and light brown dust, one above the other, between the ships and the city (Paul, 2026-12-26: the planet stays visible, several layers lie in between, "not just a few clouds"). Like the bands of The Rings: long
/// streams that run on across the whole picture, one behind the other, with dark gaps in which the city lies. A stream has a lit edge towards the sun and a torn one behind; threads run along it.
/// Painted here is only how the streams of a layer lie (how far a place is from both edges, how thick it is, its light); the edges themselves are torn by the shader, so they stay sharp from near as well (charter_dust.gdshaderinc).
/// </summary>
public static class CharterDust
{
    /// <summary>Kilometres on the ground from the middle of the picture to its edge.</summary>
    public const float Reach = 90;
    /// <summary>What the red and the alpha channel mean: kilometres behind the lit edge and before the other one, from -Ahead to Behind.</summary>
    public const float Ahead = 5, Behind = 27;
    static readonly Vector2 Wind = new(0.945f, -0.327f), Across = new(0.327f, 0.945f); // x east, y south
    // three pictures, two of them laid out twice at two heights. A stream: how far across the wind its lit edge lies, and how broad it is, kilometres
    static readonly (float V, float Broad)[][] Streams =
    [
        [(-84, 6), (-68, 2.6f), (-44, 6), (-10, 7), (8, 2.6f), (31, 5), (64, 7), (82, 2.6f)],
        [(-73, 5), (-38, 7), (-20, 2.6f), (4, 6), (38, 7), (56, 2.6f), (80, 6)],
        [(-91, 6), (-55, 8), (-36, 2.6f), (-18, 7), (18, 8), (37, 2.6f), (54, 7), (89, 6)], // the one the ring dives into
    ];

    /// <summary>r: how far behind the lit edge; g: how thick; b: its light, 0.5 is flat; alpha: how far before the other edge. sun: the way to it on the map.</summary>
    public static ImageTexture Sheet(int which, int n, Vector2 sun)
    {
        float to = Math.Sign(sun.Dot(Across)); var streams = Streams[which]; int seed = 11 + 23 * which; float Wave(float x, float y, float z) => SpaceNoise.Cloud(new Vector3(x, y, z + seed), 3) - 0.5f;
        var row = new (float Broad, float Thick)[n, streams.Length]; for (int k = 0; k < n; k++) for (int i = 0; i < streams.Length; i++) // how broad and how thick each stream is on its way: the same all across the wind, so worked out once
        {
            float u = ((k + 0.5f) / n * 2 - 1) * Reach; row[k, i] = (streams[i].Broad * (1 + 0.9f * Wave(u / 31, i * 7.3f, 9)), 0.35f + 0.65f * SpaceNoise.Step(0.25f, 0.55f, 0.5f + Wave(u / 40, i * 5.1f, 3)));
        }
        return SpaceWorld.Paint(n, (x, y) =>
        {
            float u = (x * 2 - 1) * Reach, v = (y * 2 - 1) * Reach, rim = SpaceNoise.Step(Reach, Reach * 0.86f, Math.Max(Math.Abs(u), Math.Abs(v)));
            float way = v + 30 * Wave(u / 74, v / 120, 0) + 5 * Wave(u / 34, v / 60, 5); // they swing together, so none crosses its neighbour
            int k = (int)(x * n); float off = -Ahead, left = -Ahead, thick = 0, deep = -999, next = -999; for (int i = 0; i < streams.Length; i++)
            {
                float here = way - streams[i].V, rest = row[k, i].Broad - here, inside = Math.Min(here, rest); if (inside <= deep) { next = Math.Max(next, inside); continue; }
                next = deep; deep = inside; off = here; left = rest; thick = row[k, i].Thick; // the nearest one; half way to the next it is gone, or the change would show as a seam
            }
            thick *= SpaceNoise.Step(-3.6f, -2.6f, deep) * SpaceNoise.Step(0, 1.5f, deep - next); if (thick <= 0) return new Color((off + Ahead) / (Ahead + Behind), 0, 0.5f, (left + Ahead) / (Ahead + Behind));
            float a = (u + 5 * Wave(u / 9, v / 9, 21)) / 15, b = 2.2f * Wave(u / 12, v / 7, 17), c = (u + 7 * Wave(u / 8, v / 5, 27)) / 9;
            float Thread(float o) => 0.62f * SpaceNoise.Cloud(new Vector3(a, (o + b) / 2.6f, seed + 40), 4, 0.58f) // threads run along with the stream and bend with it ...
                + 0.38f * SpaceNoise.Cloud(new Vector3(c, o / 4.2f, seed + 60), 4, 0.62f); // ... and heaps across them, or it looks like wood
            float thread = Thread(off), lit = Thread(off + 0.35f * to) - Thread(off - 0.35f * to);
            return new Color((off + Ahead) / (Ahead + Behind), rim * thick * (0.30f + 0.70f * SpaceNoise.Step(0.36f, 0.62f, thread)), 0.5f - 1.6f * lit, (left + Ahead) / (Ahead + Behind));
        });
    }
}
