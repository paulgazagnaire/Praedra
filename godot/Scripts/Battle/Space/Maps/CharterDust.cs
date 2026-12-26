using System;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Charter's dust: sheets of gold and light brown dust, one above the other, between the ships and the city (Paul, 2026-12-26: the planet stays visible, several layers lie in between, "not just a few clouds"). A sheet has one torn edge towards the sun, lit, and
/// thins out behind it until the next one below shows through: so every layer is told from the one under it, and the city lies at the bottom of the gaps.
/// Painted here is only how a sheet lies (how far a place is behind its edge, how thick it is, its light); the edge itself is torn by the shader, sharp from near as well (charter_dust.gdshaderinc).
/// </summary>
public static class CharterDust
{
    /// <summary>Kilometres on the ground from the middle of the picture to its edge.</summary>
    public const float Reach = 90;
    /// <summary>What the red channel means: kilometres behind the edge, from -Ahead to Behind.</summary>
    public const float Ahead = 5, Behind = 27;
    static readonly Vector2 Wind = new(0.945f, -0.327f), Across = new(0.327f, 0.945f); // x east, y south
    // three pictures, each laid out twice at two heights. A sheet: how far across the wind its edge lies, the middle and half the length of it along the wind, kilometres
    static readonly (float V, float U, float Half)[][] Sheets =
    [
        [(-76, -26, 62), (-43, 24, 66), (-9, -30, 58), (26, 28, 60), (61, -18, 66)],
        [(-62, 30, 60), (-27, -24, 64), (7, 26, 56), (43, -28, 62), (78, 16, 60)],
        [(-54, 0, 62), (-18, 6, 66), (18, 34, 66), (54, 14, 64), (88, -8, 60)],
    ];

    /// <summary>r: how far behind the edge; g: how thick; b: its light, 0.5 is flat; alpha: grey brown (0) to gold (1). sun: the way to it on the map.</summary>
    public static ImageTexture Sheet(int which, int n, Vector2 sun)
    {
        var s = new Vector2(sun.Dot(Wind), sun.Dot(Across)).Normalized(); var sheets = Sheets[which]; int seed = 11 + 23 * which; var o = Vector3.One * seed;
        return SpaceWorld.Paint(n, (x, y) =>
        {
            float u = (x * 2 - 1) * Reach, v = (y * 2 - 1) * Reach, rim = SpaceNoise.Step(Reach, Reach * 0.86f, Math.Max(Math.Abs(u), Math.Abs(v)));
            var q = new Vector3(u / 1.7f, v, 0) / 13 + o; float du = SpaceNoise.Cloud(q, 3) - 0.5f, dv = SpaceNoise.Cloud(q + Vector3.One * 31, 3) - 0.5f; // the edge curls over
            float off = -Ahead, thick = 0; for (int i = 0; i < sheets.Length; i++)
            {
                var (at, mid, half) = sheets[i]; float along = (u - mid) / half, wind = SpaceNoise.Cloud(new Vector3((u + 11 * du) / 33, i * 7.3f, seed), 3) - 0.5f, here = v + 13 * dv - at - 26 * wind; if (here < -Ahead) { thick *= SpaceNoise.Step(-Ahead, -Ahead - 5, here); break; } // the one before is gone where the next begins: a dark gap
                off = here; thick = SpaceNoise.Step(1.05f, 0.45f, Math.Abs(along) + 0.5f * du) * SpaceNoise.Step(which == 2 ? 0.10f : 0.24f, which == 2 ? 0.40f : 0.52f, SpaceNoise.Cloud(new Vector3(u / 26, v / 60 + i * 5.1f, seed + 3), 2));
            }
            var h = new Vector3((u + 16 * du) / 2.3f, v + 11 * dv, 0) / 6.5f + o; float Heap(Vector3 p) => SpaceNoise.Cloud(p, 4, 0.60f); float heap = Heap(h), lit = Heap(h - new Vector3(s.X / 2.3f, s.Y, 0) * 0.20f) - Heap(h + new Vector3(s.X / 2.3f, s.Y, 0) * 0.20f);
            return new Color((off + Ahead) / (Ahead + Behind), rim * thick * (0.45f + 0.80f * SpaceNoise.Step(0.34f, 0.66f, heap)), 0.5f + 1.5f * lit, SpaceNoise.Step(0.30f, 0.70f, SpaceNoise.Cloud(new Vector3(u / 40, v / 22, seed + 9), 3)));
        });
    }
}
