using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A rib of a harvested world: a long slice of its crust. On top lies the old ground, with whatever stood on it; one long side is cut clean by the machine, with the grooves of its teeth; the other side
/// is torn, layer by layer. It lies along Z, the cut side towards +X, its ground up; metres from its middle at the height of the ships; screens only.
/// </summary>
public sealed class SpaceCrust
{
    public int Seed = 1; public float Length = 2500, Wide = 350, Top = 150, Deep = 900;
    /// <summary>How far its middle line bends to the side at its ends, like a rib.</summary>
    public float Bow = 120;
    /// <summary>What stood on it: 0 fields and farms, 1 the edge of a town, 2 bare hills.</summary>
    public int Ground = 1;

    float N(float x, float y, float z, float wide) => SpaceHulk.Noise(new Vector3(x, y, z) / wide + Vector3.One * (Seed * 17.3f + 40)) - 0.5f;
    float Line(float z) { float f = z / (Length / 2); return Bow * f * f; }
    /// <summary>How high the old ground lies there, over the height of the ships.</summary>
    public float Height(float x, float z) => Top + N(x, 0, z, 420) * 70 + N(x, 9, z, 130) * (Ground == 2 ? 46 : 14) + N(x, 5, z, 45) * (Ground == 2 ? 16 : 3);

    /// <summary>A layer's edge on the torn side: hard layers stand out, soft ones have crumbled away.</summary>
    float Ledge(float y, float z) { float w = y + N(0, 0, z, 500) * 60 + N(0, 3, z, 90) * 12, l = w / 46, f = l - MathF.Floor(l); int id = (int)MathF.Floor(l); float hard = SpaceLook.Hash(id, Seed, 77); return (hard - 0.35f) * 46 * Mathf.SmoothStep(0, 0.12f, f) * Mathf.SmoothStep(1, 0.88f, f); }

    /// <summary>How far to each side it reaches at a height, metres from its middle line; the ends run out torn.</summary>
    (float Cut, float Torn) Sides(float y, float z)
    {
        float end = Math.Max(0, (Math.Abs(z) - Length / 2 + 170 + N(3, y * 0.6f, z > 0 ? 900 : 0, 130) * 190) / 170), taper = MathF.Sqrt(Math.Max(0, 1 - end * end)), down = Math.Max(0, Top - y) / Deep;
        float cut = Wide / 2, groove = MathF.Abs(MathF.Sin((z + y * 0.35f) / 27)); cut -= groove * 5 + (MathF.Abs(Mathf.PosMod(y + 1000, 118) - 59) < 5 ? 9 : 0); float chip = N(40, y, z, 75); if (chip > 0.24f) cut -= (chip - 0.24f) * 260;
        float torn = Wide / 2 + N(7, y, z, 260) * 170 + N(8, y, z, 80) * 70 + N(9, y, z, 28) * 26 + Ledge(y, z) - down * 90; return (cut * taper, Math.Max(20, torn) * taper);
    }

    /// <summary>The slice itself. Colour: red how deep under the old ground (0 the ground, 1 the very bottom), green 1 on the cut side, blue how much of the ground's cover lies there, alpha how open the place is. Green on the ground: 0.6 fields, 0.4 none.</summary>
    public SpaceForm Form()
    {
        const int Across = 26, Down = 44; int along = (int)(Length / 13), ring = Across + 2 * Down; var v = new Vector3[(along + 1) * (ring + 1)]; var col = new Color[v.Length];
        Parallel.For(0, along + 1, i =>
        {
            float z = (i / (float)along - 0.5f) * Length, line = Line(z), out2 = MathF.Pow(z / (Length / 2), 2), keel = Deep * (0.25f + 0.75f * (1 - out2 * out2)) * (0.72f + 0.9f * (N(60, 0, z, 340) + 0.5f) * 0.6f + N(61, 0, z, 90) * 0.35f);
            for (int j = 0; j <= ring; j++)
            {
                Vector3 p; bool cut = j > Down + Across; float deep = 0;
                if (j < Down || cut) // a side: closely cut near the ground, wider apart far down
                {
                    float f = cut ? (j - Down - Across) / (float)Down : (Down - j) / (float)Down; f = f * (0.45f + 0.55f * f); float edge = cut ? Sides(Top, z).Cut : -Sides(Top, z).Torn, ground = Height(edge, z), y = ground - f * (keel + ground - Top); var (c, t) = Sides(y, z); float thin = 1 - 0.72f * f * f; c *= thin; t *= thin; p = new Vector3(line + (cut ? c : -t), y, z); deep = f;
                }
                else { float f = (j - Down) / (float)Across; var (c, t) = Sides(Top, z); float x = Mathf.Lerp(-t, c, f); p = new Vector3(line + x, Height(x, z), z); }
                v[i * (ring + 1) + j] = p; col[i * (ring + 1) + j] = new Color(deep, cut ? 1 : j < Down ? 0 : Ground == 0 ? 0.6f : 0.4f, j >= Down && !cut ? 1 : 0, 1);
            }
        });
        var ix = new int[along * (ring + 1) * 6]; var n = new Vector3[v.Length]; int q = 0;
        for (int i = 0; i < along; i++) for (int j = 0; j <= ring; j++) { int a = i * (ring + 1) + j, b = j == ring ? i * (ring + 1) : a + 1, c = a + ring + 1, d = b + ring + 1; // the last strip closes it underneath
            ix[q++] = a; ix[q++] = b; ix[q++] = c; ix[q++] = b; ix[q++] = d; ix[q++] = c; }
        for (int t = 0; t < q; t += 3) { var o = (v[ix[t + 2]] - v[ix[t]]).Cross(v[ix[t + 1]] - v[ix[t]]); n[ix[t]] += o; n[ix[t + 1]] += o; n[ix[t + 2]] += o; }
        Parallel.For(0, n.Length, i => { n[i] = n[i].Normalized(); });
        Parallel.For(0, along + 1, i => // how open: hollows between the ledges are dark
        {
            for (int j = 0; j <= ring; j++) { int me = i * (ring + 1) + j; float sum = 0; int c = 0; foreach (var (di, dj) in Round) { int a = i + di, b = j + dj; if (a < 0 || b < 0 || a > along || b > ring) continue; var d = v[a * (ring + 1) + b] - v[me]; sum += Math.Clamp(d.Normalized().Dot(n[me]) * 1.7f, 0, 1); c++; } col[me].A = Math.Clamp(1.05f - 1.35f * sum / Math.Max(1, c), 0.12f, 1); }
        });
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Godot.Mesh.ArrayType.Max); arrays[(int)Godot.Mesh.ArrayType.Vertex] = v; arrays[(int)Godot.Mesh.ArrayType.Normal] = n; arrays[(int)Godot.Mesh.ArrayType.Color] = col; arrays[(int)Godot.Mesh.ArrayType.Index] = ix; var m = new ArrayMesh(); m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays); return SpaceForm.Of(m, v, ix);
    }
    static readonly (int, int)[] Round = [(-1, 0), (1, 0), (0, -1), (0, 1), (-3, 0), (3, 0), (0, -3), (0, 3), (-3, -3), (3, 3), (-3, 3), (3, -3), (-7, 0), (7, 0), (0, -6), (0, 6)];

    /// <summary>What still stands on the old ground: walls without roofs, a road that ends at the cut, pylons, silos. Built with the kit, at the kit's place.</summary>
    public void Ruins(SpaceKit k)
    {
        if (Ground == 2) return; var wall = new SpaceKit.Paint(0.30f, 0.29f, 0.27f, 0.1f) { Plate = 0, Burnt = 0.25f }; var iron = new SpaceKit.Paint(0.10f, 0.09f, 0.085f, 0.6f) { Plate = 0 }; float road = -0.12f * Wide; bool On(float x, float z, float room) { var (c, t) = Sides(Top, z); return x < c - room && x > -t + room && Math.Abs(z) < Length / 2 - 90; }
        Vector3 G(float x, float z) => new(Line(z) + x, Height(x, z), z);
        for (float z = -Length / 2; z < Length / 2; z += 24) if (On(road, z, 10) && On(road, z + 24, 10)) k.Beam(G(road + 14 * MathF.Sin(z / 240), z) + Vector3.Up, G(road + 14 * MathF.Sin((z + 24) / 240), z + 24) + Vector3.Up, 13, 2.4f, Vector3.Up, iron, false);
        foreach (float at in new[] { -0.27f, 0.13f }) { float z = at * Length + k.R(-60, 60); var (c, t) = Sides(Top, z); for (float x = -t + 6; x < c - 2; x += 22) k.Beam(G(x, z) + Vector3.Up, G(Math.Min(x + 22, c), z) + Vector3.Up, 10, 2.4f, Vector3.Up, iron, x + 22 >= c); } // roads that end in the air
        for (int i = 0; i < 16; i++) { float z = k.R(-0.42f, 0.42f) * Length, y = Top - k.R(22, 60), c = Sides(y, z).Cut; k.Pipe(new Vector3(Line(z) + c - 20, y, z), new Vector3(Line(z) + c + k.R(4, 26), y - k.R(0, 5), z + k.R(-4, 4)), k.R(1.5f, 4.5f), iron, 8); } // mains, cut through
        if (Ground == 1) for (float z = -Length * 0.42f; z < Length * 0.42f; z += 33) for (float x = -Wide * 0.7f; x < Wide * 0.5f; x += 31)
        {
            float town = N(x, 30, z, 620) + 0.24f - Math.Abs(z) / Length * 0.5f; if (Math.Abs(x - road) < 20 || !On(x, z, 4) || k.R() > 0.35f + town * 2.4f) continue; float w = k.R(9, 13), d = k.R(9, 14), h = k.R(4, 11) + Math.Max(0, town) * k.R(0, 190) * k.R(), y = Height(x, z); // houses are shells: four walls, some fallen
            var at = new Vector3(Line(z) + x + k.R(-4, 4), y - 2, z + k.R(-4, 4)); bool stands = h > 24; if (stands) { k.Block(at + new Vector3(0, h / 2, 0), new Vector3(w * 1.5f, h, d * 1.5f), wall with { Colour = wall.Colour * k.R(0.6f, 1) }); for (int q = 1; q < h / 12; q++) k.Block(at + new Vector3(0, q * 12, 0), new Vector3(w * 1.55f, 2.4f, d * 1.55f), iron); continue; }
            foreach (int s in new[] { -1, 1 }) { if (k.Chance(0.8f)) k.Block(at + new Vector3(s * w, h / 2, 0), new Vector3(2, h * k.R(0.5f, 1.1f), d * 2), wall); if (k.Chance(0.8f)) k.Block(at + new Vector3(0, h / 2, s * d), new Vector3(w * 2, h * k.R(0.5f, 1.1f), 2), wall); }
        }
        else for (int i = 0; i < 9; i++)
        {
            float z = (i / 8f - 0.5f) * Length * 0.8f + k.R(-40, 40), x = road + (i % 2 * 2 - 1) * k.R(40, 85); if (!On(x, z, 24)) continue; var at = G(x, z); foreach (int s in new[] { -1, 1 }) { k.Block(at + new Vector3(s * 13, 4, 0), new Vector3(2, 10, 44), wall); k.Block(at + new Vector3(0, 4, s * 22), new Vector3(26, 9, 2), wall); } k.Pipe(at + new Vector3(30, -2, 6), at + new Vector3(30, 26, 6), 8, wall, 12); k.Pipe(at + new Vector3(30, -2, 25), at + new Vector3(30, k.R(8, 26), 25), 8, wall, 12);
        }
        Vector3? was = null; for (float z = -Length * 0.44f; z < Length * 0.45f; z += 150) // the pylons of a power line, its wires torn
        {
            float x = Wide * 0.26f; if (!On(x, z, 16)) { was = null; continue; } var at = G(x, z); bool fell = k.Chance(0.3f); var up = fell ? new Vector3(k.R(-1, 1), 0.25f, k.R(-1, 1)).Normalized() : Vector3.Up; k.Beam(at, at + up * 44, 2.6f, 2.6f, Vector3.Back, iron); k.Beam(at + up * 38 - Vector3.Right * 13, at + up * 38 + Vector3.Right * 13, 1.8f, 1.8f, Vector3.Up, iron); k.Beam(at + up * 30 - Vector3.Right * 9, at + up * 30 + Vector3.Right * 9, 1.8f, 1.8f, Vector3.Up, iron);
            if (!fell && was is { } w) k.Cable(w, at + up * 38, new Vector3(0, -12, 0), 0.6f, iron, 6); was = fell ? null : at + up * 38;
        }
    }
}
