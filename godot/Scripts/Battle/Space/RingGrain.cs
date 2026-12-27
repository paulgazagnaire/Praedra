using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What a ring is made of, close up: pieces by the thousand, from a hall to a mountain, thrown on one another, each with a sunny side, a dark one and its shadow on whatever lies under it. One picture without seams, laid over the ring in three sizes (ring_ground.gdshaderinc); its coarser copies are the ring from far off, so there is no step from single stones to the sheet.
/// Red: something solid lies here. Green: how light it is. Blue: a shadow falls here. Alpha: which pieces are there first when the ring is thin and which only where it is thick.
/// </summary>
public static class RingGrain
{
    const int N = 1024;
    static ImageTexture _ice;
    /// <summary>Splinters and slabs of ice with flat faces.</summary>
    public static ImageTexture Ice => _ice ??= Draw(7, 5200, 2.1f);

    /// <summary>The sun stands towards the smaller x and the smaller y. longer: how much longer than broad the longest pieces are.</summary>
    static ImageTexture Draw(int seed, int many, float longer)
    {
        const int B = N * 2; var r = SpaceLook.Rng(seed); var solid = new float[B * B]; var light = new float[B * B]; var dark = new float[B * B]; var rank = new float[B * B]; Array.Fill(light, 0.45f); Array.Fill(rank, 0.5f);
        var sizes = new float[many]; for (int i = 0; i < many; i++) sizes[i] = Math.Min(3.2f * MathF.Pow(1 - (float)r() * 0.9995f, -0.62f), 84); Array.Sort(sizes); // the small ones first: the great ones lie on top
        var sun = new Vector2(-1, -1).Normalized();
        foreach (float size in sizes)
        {
            var at = new Vector2((float)r(), (float)r()) * B; float turn = (float)r() * MathF.Tau, thin = 1 / (1 + (longer - 1) * (float)r()), c = MathF.Cos(turn), s = MathF.Sin(turn); int corners = 4 + (int)(r() * 4); var edge = new Vector2[corners]; float a0 = (float)r() * MathF.Tau;
            for (int i = 0; i < corners; i++) { float a = a0 + MathF.Tau * (i + 0.75f * ((float)r() - 0.5f)) / corners; var e = new Vector2(MathF.Cos(a), MathF.Sin(a) * thin) * size; edge[i] = new(e.X * c - e.Y * s, e.X * s + e.Y * c); }
            // it is a slab: a flat top, and from every edge a face that leans its own way to the sun
            float first = 0.04f + 0.92f * (float)r() * Math.Min(1, 0.45f + size / 60), throws = 0.35f + 0.5f * (float)r(), top = size * thin * (0.12f + 0.40f * (float)r()), own = 0.82f + 0.30f * (float)r(); var steep = new float[corners]; var lit = new float[corners + 1]; lit[corners] = own * (0.50f + 0.20f * (float)r());
            for (int i = 0; i < corners; i++) { var way = (edge[(i + 1) % corners] - edge[i]).Normalized(); steep[i] = 0.35f + 1.3f * (float)(r() * r()); lit[i] = own * Lit(new Vector2(way.Y, -way.X) * Math.Min(1, 0.55f + 0.45f * steep[i])); }
            int reach = (int)(size * (1 + throws * 1.5f)) + 2;
            for (int y = -reach; y <= reach; y++) for (int x = -reach; x <= reach; x++)
            {
                var p = new Vector2(x, y); int k = Wrap((int)at.Y + y) * B + Wrap((int)at.X + x); float into = Inside(p, edge);
                if (into > 0) { float low = top, next = float.MaxValue; int face = corners; for (int i = 0; i < corners; i++) { var way = edge[(i + 1) % corners] - edge[i]; float h = steep[i] * way.Cross(p - edge[i]) / Math.Max(way.Length(), 1e-3f); if (h < low) { next = low; low = h; face = i; } else if (h < next) next = h; } float l = lit[face]; if (size > 9) { l *= 0.86f + 0.28f * SpaceLook.Value(p.X * 0.09f + size * 7, p.Y * 0.09f, 64, 64, seed); if (next - low < 0.9f) l = l * 0.75f + 0.25f; } solid[k] = 1; light[k] = l; dark[k] = 0; rank[k] = first; }
                else if (size > 5) for (int t = 1; t <= 5; t++) if (Inside(p + sun * (size * throws * t / 3), edge) > 0) { dark[k] = 1; break; }
            }
        }
        var d = new byte[N * N * 4];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { int o = (y * N + x) * 4; d[o] = Mean(solid, x, y); d[o + 1] = Mean(light, x, y); d[o + 2] = Mean(dark, x, y); d[o + 3] = Mean(rank, x, y); }
        var im = Image.CreateFromData(N, N, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);

        static int Wrap(int v) => v & (B - 1);
        static float Lit(Vector2 lean) => Math.Clamp(0.42f - 0.62f * (lean.X + lean.Y) * 0.7071f, 0.05f, 1);
        static byte Mean(float[] of, int x, int y) => (byte)Math.Clamp((int)((of[y * 2 * B + x * 2] + of[y * 2 * B + x * 2 + 1] + of[(y * 2 + 1) * B + x * 2] + of[(y * 2 + 1) * B + x * 2 + 1]) * 63.75f + 0.5f), 0, 255);
    }
    /// <summary>How deep a point lies inside a shape without dents whose corners run round it; below 0: outside.</summary>
    static float Inside(Vector2 p, Vector2[] edge) { float least = float.MaxValue; for (int i = 0; i < edge.Length; i++) { var a = edge[i]; var way = edge[(i + 1) % edge.Length] - a; least = Math.Min(least, way.Cross(p - a) / Math.Max(way.Length(), 1e-3f)); if (least < 0) return least; } return least; }
}
