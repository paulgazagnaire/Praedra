using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A hull's own relief (66-depth-and-detail points 3 and 4): what lies on its deck throws hard shadows there and the pits are black, whichever way the ship turns; and every edge of its plates is
/// known, so that it can catch a line of light. The big shadow of the scene covers the whole field and is far too coarse for a turret, so each class carries a map of its own, seen from above and
/// worked out once when it is loaded: how high the hull is, how much of the sky each spot sees, and for 24 directions how high the hull stands in the way there (a horizon map). A turret counts
/// with its house as it stands at rest, its barrels do not count.
/// </summary>
public static class SpaceRelief
{
    public const int Ways = 24; const int Layers = Ways / 4, Long = 768, Rim = 3;

    /// <summary>Height (metres, red) and open sky (0 to 1, green); the horizons, a quarter turn = 1, direction w in layer w % 6, channel w / 6; and where the map lies: its corner (x, z) and one over its size (metres).</summary>
    public sealed record Map(ImageTexture Ground, Texture2DArray Horizon, Vector4 Frame, float Step);

    /// <param name="grown">How many times life a fighter is drawn: its map is as much finer. 1 for ships.</param>
    public static Map Of(IReadOnlyList<(Vector3[] V, int[] Ix, byte[] Marks)> parts, Vector3 mid, Vector3 size, float grown = 1)
    {
        float step = Math.Max(0.5f / grown, Math.Max(size.Z, size.X) / Long); int w = (int)MathF.Ceiling(size.X / step) + 2 * Rim, l = (int)MathF.Ceiling(size.Z / step) + 2 * Rim;
        var from = new Vector2(-w * step / 2, -l * step / 2); var high = new float[w * l]; Array.Fill(high, float.NegativeInfinity);
        foreach (var (V, Ix, Marks) in parts)
            for (int t = 0; t < Ix.Length; t += 3)
            {
                if (Marks != null && Marks[Ix[t]] != 255 && (Marks[Ix[t]] & 1) == 1) continue; // a barrel
                Vector3 a = At(V[Ix[t]]), b = At(V[Ix[t + 1]]), c = At(V[Ix[t + 2]]); float area = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z); if (Math.Abs(area) < 1e-5f) continue;
                int x0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)))), x1 = Math.Min(w - 1, (int)MathF.Floor(Math.Max(a.X, Math.Max(b.X, c.X)))), z0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(a.Z, Math.Min(b.Z, c.Z)))), z1 = Math.Min(l - 1, (int)MathF.Floor(Math.Max(a.Z, Math.Max(b.Z, c.Z))));
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                {
                    float u = ((x - a.X) * (c.Z - a.Z) - (c.X - a.X) * (z - a.Z)) / area, v = ((b.X - a.X) * (z - a.Z) - (x - a.X) * (b.Z - a.Z)) / area; if (u < 0 || v < 0 || u + v > 1) continue;
                    float y = a.Y + u * (b.Y - a.Y) + v * (c.Y - a.Y); ref float h = ref high[z * w + x]; if (y > h) h = y;
                }
            }
        Vector3 At(Vector3 p) { p -= mid; return new((p.X - from.X) / step - 0.5f, p.Y, (p.Z - from.Y) / step - 0.5f); }

        var rises = new float[Ways][]; Parallel.For(0, Ways, k => rises[k] = Rises(high, w, l, step, k));
        var layers = new Godot.Collections.Array<Image>(); var sky = new float[w * l];
        for (int k = 0; k < Ways; k++) for (int i = 0; i < sky.Length; i++) { float r = rises[k][i]; sky[i] += 1 / (1 + r * r) / Ways; } // a flat spot's light from an even sky above that edge
        for (int n = 0; n < Layers; n++)
        {
            var d = new byte[w * l * 4]; for (int c = 0; c < 4; c++) { var r = rises[n + c * Layers]; for (int i = 0; i < r.Length; i++) d[i * 4 + c] = (byte)MathF.Round(MathF.Atan(r[i]) / (MathF.PI / 2) * 255); }
            layers.Add(Image.CreateFromData(w, l, false, Image.Format.Rgba8, d));
        }
        var ground = new byte[w * l * 4]; float floor = -size.Y / 2 - 100;
        for (int i = 0; i < high.Length; i++) { BitConverter.TryWriteBytes(ground.AsSpan(i * 4), (Half)Math.Max(high[i], floor)); BitConverter.TryWriteBytes(ground.AsSpan(i * 4 + 2), (Half)sky[i]); }
        var ways = new Texture2DArray(); ways.CreateFromImages(layers);
        return new(ImageTexture.CreateFromImage(Image.CreateFromData(w, l, false, Image.Format.Rgh, ground)), ways, new Vector4(from.X, from.Y, 1 / (w * step), 1 / (l * step)), step);
    }

    /// <summary>How steeply the hull rises above each spot when one looks along direction k (0 = starboard, a quarter turn on = astern). Along each line from the far end back, only the tops that a later spot can still see are kept.</summary>
    static float[] Rises(float[] high, int w, int l, float step, int k)
    {
        float turn = k * Mathf.Tau / Ways, dx = MathF.Cos(turn), dz = MathF.Sin(turn); bool across = Math.Abs(dx) >= Math.Abs(dz); int many = across ? w : l, wide = across ? l : w;
        float slope = across ? dz / dx : dx / dz, pace = step * MathF.Sqrt(1 + slope * slope); bool on = (across ? dx : dz) > 0; var rise = new float[w * l]; var top = new (float At, float Y)[many + 1]; int spread = (int)MathF.Ceiling(Math.Abs(slope) * many) + 1;
        for (int line = -spread; line < wide + spread; line++)
        {
            int n = 0;
            for (int s = 0; s < many; s++)
            {
                int m = on ? many - 1 - s : s, o = line + (int)MathF.Round(slope * m); if (o < 0 || o >= wide) continue; int i = across ? o * w + m : m * w + o; float y = high[i]; if (float.IsNegativeInfinity(y)) continue;
                float at = s * pace; while (n > 1 && (top[n - 1].Y - y) * (at - top[n - 2].At) <= (top[n - 2].Y - y) * (at - top[n - 1].At)) n--;
                if (n > 0) rise[i] = Math.Max(0, (top[n - 1].Y - y) / (at - top[n - 1].At));
                top[n++] = (at, y);
            }
        }
        return rise;
    }

    /// <summary>For each triangle and each of its corners the distance (metres) to the triangle's three sides where the side is a real, outward edge of the hull that does not look down, else far away: nine numbers a triangle. slim: which triangles belong to a face too small or too narrow for a window, such as the floor of the seam between two plates. grown: a fighter is measured as large as it is drawn.</summary>
    public static float[] Edges(Vector3[] v, int[] ix, out bool[] slim, float grown = 1)
    {
        if (grown != 1) { var big = new Vector3[v.Length]; for (int i = 0; i < v.Length; i++) big[i] = v[i] * grown; v = big; }
        const float None = 4000; int n = ix.Length / 3; var to = new float[ix.Length * 3]; Array.Fill(to, None);
        // corners that lie on one spot are one corner here; triangles that share a side hang on a chain
        const long Mix = unchecked((long)0x9E3779B97F4A7C15); long Round(float m) => (long)MathF.Round(m * 50) & 0x1FFFFF; // times an odd number: else neighbours share a place in the table and it crawls
        var spots = new Dictionary<long, int>(v.Length); var same = new int[v.Length]; for (int i = 0; i < v.Length; i++) { long key = unchecked((Round(v[i].X) << 42 | Round(v[i].Y) << 21 | Round(v[i].Z)) * Mix); if (!spots.TryGetValue(key, out same[i])) spots[key] = same[i] = spots.Count; }
        var flat = new Vector3[n]; var first = new Dictionary<long, int>(ix.Length); var next = new int[ix.Length]; long Side(int t, int s) { long a = same[ix[t * 3 + s]], b = same[ix[t * 3 + (s + 1) % 3]]; return unchecked((a < b ? a << 32 | b : b << 32 | a) * Mix); }
        for (int t = 0; t < n; t++)
        {
            Vector3 a = v[ix[t * 3]]; flat[t] = (v[ix[t * 3 + 1]] - a).Cross(v[ix[t * 3 + 2]] - a).Normalized();
            for (int s = 0; s < 3; s++) { ref int head = ref CollectionsMarshal.GetValueRefOrAddDefault(first, Side(t, s), out bool known); next[t * 3 + s] = known ? head : -1; head = t * 3 + s; }
        }
        for (int t = 0; t < n; t++)
            for (int s = 0; s < 3; s++)
            {
                Vector3 a = v[ix[t * 3 + s]], b = v[ix[t * 3 + (s + 1) % 3]], c = v[ix[t * 3 + (s + 2) % 3]]; float wide = (b - a).Length(); if (wide <= 3) continue; float tall = (b - a).Cross(c - a).Length() / wide; if (tall <= 1.2f) continue;
                int o = first[Side(t, s)]; bool edge = next[o] < 0;
                for (; o >= 0 && !edge; o = next[o]) { int q = o / 3; edge = q != t && flat[q].Dot(flat[t]) < 0.86f && flat[q].Y + flat[t].Y > -0.2f && flat[t].Dot(v[ix[q * 3 + (o % 3 + 2) % 3]] - a) < -0.05f; }
                if (edge) for (int q = 0; q < 3; q++) to[(t * 3 + q) * 3 + s] = q == (s + 2) % 3 ? tall : 0;
            }
        // a face is all triangles that hang together without a real bend; twice its size by the length of its rim is about how wide it is
        const float Room = 3.2f; var of = Enumerable.Range(0, n).ToArray(); int Root(int t) { while (of[t] != t) t = of[t] = of[of[t]]; return t; } var rim = new float[n]; var size = new float[n];
        for (int t = 0; t < n; t++)
        {
            size[t] = (v[ix[t * 3 + 1]] - v[ix[t * 3]]).Cross(v[ix[t * 3 + 2]] - v[ix[t * 3]]).Length() / 2;
            for (int s = 0; s < 3; s++) { bool bends = true; for (int o = first[Side(t, s)]; o >= 0; o = next[o]) if (o / 3 != t && flat[o / 3].Dot(flat[t]) >= 0.86f) { bends = false; of[Root(o / 3)] = Root(t); } if (bends) rim[t] += (v[ix[t * 3 + (s + 1) % 3]] - v[ix[t * 3 + s]]).Length(); }
        }
        for (int t = 0; t < n; t++) if (Root(t) is var r && r != t) { rim[r] += rim[t]; size[r] += size[t]; }
        slim = new bool[n]; for (int t = 0; t < n; t++) slim[t] = 2 * size[Root(t)] < Room * rim[Root(t)];
        return to;
    }
}
