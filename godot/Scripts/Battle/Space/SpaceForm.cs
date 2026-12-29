using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The shape of something solid, worked out once and used many times in other sizes and turns. Most shapes are given as a rule that says how far a place is from the surface (below 0: inside); from it come
/// the triangles and what never changes about each corner: how open it lies to the sky, how worn its edge is, how thin the thing is there. Any mesh can be a shape too (<see cref="Of(ArrayMesh)"/>).
/// </summary>
public sealed class SpaceForm
{
    /// <summary>Colour of a corner: red how open it lies (0 deep in a crack, 1 free), green how much of an edge it is, blue how thin the thing is there (light passes), alpha and the first texture place for the shape's own use: which bed of stone it lies in, and how much it glows (0 to 1).</summary>
    public ArrayMesh Mesh { get; private init; }
    public Vector3[] V { get; private init; } public int[] Ix { get; private init; }
    /// <summary>What else its corners know, for a piece that is cut out of it later (<see cref="SpaceScars"/>): the way they look, their colour, and how much they glow (null: not at all). Null for a mesh that came from elsewhere.</summary>
    public Vector3[] N { get; private init; } public Color[] C { get; private init; } public Vector2[] Hot { get; private init; }

    public static SpaceForm Of(ArrayMesh mesh)
    {
        var v = new List<Vector3>(); var ix = new List<int>();
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            var a = mesh.SurfaceGetArrays(s); var own = a[(int)Godot.Mesh.ArrayType.Vertex].AsVector3Array(); var i = a[(int)Godot.Mesh.ArrayType.Index]; int from = v.Count; v.AddRange(own);
            ix.AddRange(i.VariantType == Variant.Type.Nil ? Enumerable.Range(from, own.Length) : i.AsInt32Array().Select(k => k + from));
        }
        return new SpaceForm { Mesh = mesh, V = v.ToArray(), Ix = ix.ToArray() };
    }

    /// <summary>A mesh whose corners and faces are at hand already (SpaceKit, SpacePlate).</summary>
    public static SpaceForm Of(ArrayMesh mesh, Vector3[] v, int[] ix) => new() { Mesh = mesh, V = v, Ix = ix };
    float _radius = -1;
    /// <summary>How far it reaches from its middle, seen from above.</summary>
    public float Radius { get { if (_radius < 0) { float r = 0; foreach (var p in V) r = Math.Max(r, p.X * p.X + p.Z * p.Z); _radius = MathF.Sqrt(r); } return _radius; } }

    /// <summary>Distance to the surface, below 0 inside. It may be off by a third, not more.</summary>
    public delegate float Rule(Vector3 p);

    /// <summary>
    /// Triangles for a rule. half: the box it lies in; cell: how fine; wide: over what length a corner looks about to see how open it lies; thin: how thick a thing may be for light to pass it. own: the bed
    /// of stone a corner lies in and how much it glows. seen: false for what no player ever looks at, it is left away. Blocks of 8 x 8 x 8 places far from the surface are left out, so the cost goes with the surface, not with the box.
    /// The mesh has simpler versions of itself for far away. Whoever draws many of it at once (MultiMesh) has to say in LodBias how much bigger than the shape they are (SpaceBodies.Bias).
    /// </summary>
    public static SpaceForm Make(Rule f, Vector3 half, float cell, float wide = 0.25f, float thin = 0.15f, Func<Vector3, Vector3, (float Bed, float Glow)> own = null, Func<Vector3, bool> seen = null)
    {
        const int B = 8; int bx = (int)MathF.Ceiling(half.X * 2 / cell / B) + 1, by = (int)MathF.Ceiling(half.Y * 2 / cell / B) + 1, bz = (int)MathF.Ceiling(half.Z * 2 / cell / B) + 1, nx = bx * B, ny = by * B, nz = bz * B;
        var low = -new Vector3(nx - 1, ny - 1, nz - 1) * cell / 2; var g = new float[nx * ny * nz]; var near = new bool[bx * by * bz]; float reach = B * cell * 0.87f * 1.5f;
        Parallel.For(0, near.Length, b =>
        {
            SpaceWork.GoesOn(); int x0 = b % bx * B, y0 = b / bx % by * B, z0 = b / bx / by * B; float mid = f(low + new Vector3(x0 + 3.5f, y0 + 3.5f, z0 + 3.5f) * cell); near[b] = MathF.Abs(mid) < reach;
            for (int z = z0; z < z0 + B; z++) for (int y = y0; y < y0 + B; y++) for (int x = x0; x < x0 + B; x++)
                g[(z * ny + y) * nx + x] = x == 0 || y == 0 || z == 0 || x == nx - 1 || y == ny - 1 || z == nz - 1 ? cell : near[b] ? f(low + new Vector3(x, y, z) * cell) : mid;
        });
        var also = new bool[near.Length]; for (int b = 0; b < near.Length; b++) for (int k = 0; k < 8 && !also[b]; k++) { int x = b % bx + (k & 1), y = b / bx % by + (k >> 1 & 1), z = b / bx / by + (k >> 2); also[b] = x < bx && y < by && z < bz && near[(z * by + y) * bx + x]; } // a cell reaches into the next block
        // one corner in every cell the surface runs through, in the middle of where it cuts the cell's edges
        var at = new int[g.Length]; var found = new List<Vector3>[bz];
        Parallel.For(0, bz, zb =>
        {
            SpaceWork.GoesOn(); var l = found[zb] = new(); Span<float> c = stackalloc float[8];
            for (int z = zb * B; z < Math.Min(zb * B + B, nz - 1); z++) for (int y = 0; y < ny - 1; y++) for (int xb = 0; xb < bx; xb++)
            {
                if (!also[(zb * by + y / B) * bx + xb]) continue;
                for (int x = xb * B; x < Math.Min(xb * B + B, nx - 1); x++)
                {
                    int i = (z * ny + y) * nx + x, inside = 0; for (int k = 0; k < 8; k++) { c[k] = g[i + (k & 1) + (k >> 1 & 1) * nx + (k >> 2) * nx * ny]; if (c[k] < 0) inside++; }
                    if (inside is 0 or 8) continue; var sum = Vector3.Zero; int n = 0;
                    for (int k = 0; k < 8; k++) for (int a = 1; a < 8; a <<= 1) { int o = k | a; if (o == k || c[k] < 0 == c[o] < 0) continue; float t = c[k] / (c[k] - c[o]); var p = new Vector3(k & 1, k >> 1 & 1, k >> 2); if (a == 1) p.X += t; else if (a == 2) p.Y += t; else p.Z += t; sum += p; n++; }
                    l.Add(low + (new Vector3(x, y, z) + sum / n) * cell); at[i] = l.Count;
                }
            }
        });
        var start = new int[bz + 1]; for (int i = 0; i < bz; i++) start[i + 1] = start[i] + found[i].Count; var v = found.SelectMany(l => l).ToArray(); var sides = new List<int>[bz];
        Parallel.For(0, bz, zb =>
        {
            SpaceWork.GoesOn(); var l = sides[zb] = new(); int At(int i) => start[i / (nx * ny) / B] + at[i] - 1; int sx = 1, sy = nx, sz = nx * ny;
            for (int z = Math.Max(1, zb * B); z < Math.Min(zb * B + B, nz - 1); z++) for (int y = 1; y < ny - 1; y++) for (int xb = 0; xb < bx; xb++)
            {
                if (!also[(zb * by + y / B) * bx + xb]) continue;
                for (int x = Math.Max(1, xb * B); x < Math.Min(xb * B + B, nx - 1); x++)
                {
                    int i = (z * ny + y) * nx + x; bool me = g[i] < 0;
                    for (int a = 0; a < 3; a++)
                    {
                        var (s, u, w) = a == 0 ? (sx, sy, sz) : a == 1 ? (sy, sz, sx) : (sz, sx, sy); if (me == g[i + s] < 0) continue;
                        int p = At(i - u - w), q = At(i - w), r = At(i), t = At(i - u); if (!me) (q, t) = (t, q); l.Add(p); l.Add(r); l.Add(q); l.Add(p); l.Add(t); l.Add(r); // Godot's front faces run clockwise
                    }
                }
            }
        });
        var ix = sides.SelectMany(l => l).ToArray(); if (seen != null) { var kept = v.Select(seen).ToArray(); ix = Enumerable.Range(0, ix.Length / 3).Where(i => kept[ix[i * 3]] || kept[ix[i * 3 + 1]] || kept[ix[i * 3 + 2]]).SelectMany(i => new[] { ix[i * 3], ix[i * 3 + 1], ix[i * 3 + 2] }).ToArray(); }
        var nor = new Vector3[v.Length]; var col = new Color[v.Length]; var hot = own == null ? null : new Vector2[v.Length]; float e = cell * 0.6f;
        Parallel.For(0, (v.Length + 255) / 256, part =>
        {
            SpaceWork.GoesOn(); for (int i = part * 256; i < Math.Min(v.Length, part * 256 + 256); i++)
            {
                var p = v[i]; Vector3 Slope(Vector3 q) { float a = f(q + new Vector3(e, -e, -e)), b = f(q + new Vector3(-e, -e, e)), c = f(q + new Vector3(-e, e, -e)), d = f(q + new Vector3(e, e, e)); return new Vector3(a - b - c + d, -a - b + c + d, -a + b - c + d) / (4 * e); }
                var s = Slope(p); float steep = Math.Max(s.Length(), 0.2f); p -= s / (steep * steep) * Math.Clamp(f(p), -cell * 0.5f, cell * 0.5f); v[i] = p; var n = nor[i] = s / steep; if (n.LengthSquared() < 0.5f) n = nor[i] = n.Normalized();
                float shut = 0, w = 0, worn = Math.Clamp((f(p - n * wide * 0.12f) / steep + wide * 0.12f) / (wide * 0.12f) * 1.4f, 0, 1); for (int k = 0; k < 5; k++) { float d = wide * (0.06f + 0.94f * k * k / 16), g1 = 1 / (1 + k * 0.6f); shut += g1 * Math.Clamp((d - f(p + n * d) / steep) / d, 0, 1); w += g1; }
                float light = 0; for (int k = 1; k <= 4; k++) if (f(p - n * thin * k / 4) > 0) { light = 1 - (k - 1) / 4f; break; }
                var (bed, glows) = own?.Invoke(p, n) ?? (0, 0); col[i] = new Color(1 - shut / w, worn, light, bed); if (hot != null) hot[i] = new Vector2(glows, 0);
            }
        });
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Godot.Mesh.ArrayType.Max); arrays[(int)Godot.Mesh.ArrayType.Vertex] = v; arrays[(int)Godot.Mesh.ArrayType.Normal] = nor; arrays[(int)Godot.Mesh.ArrayType.Color] = col; if (hot != null) arrays[(int)Godot.Mesh.ArrayType.TexUV] = hot; arrays[(int)Godot.Mesh.ArrayType.Index] = ix;
        if (ix.Length == 0) // it falls through its own grid: nothing breaks, but nobody sees it. check-places.sh looks for this line
        {
            string who = string.Join(" < ", new System.Diagnostics.StackTrace().GetFrames().Skip(1).Take(3).Select(f => $"{f.GetMethod()?.DeclaringType?.Name}.{f.GetMethod()?.Name}"));
            GD.Print($"no  a shape has no surface, its cells of {cell:0.00} are too coarse for it: {who}"); return new SpaceForm { Mesh = new ArrayMesh(), V = v, Ix = ix, N = nor, C = col, Hot = hot };
        }
        var mesh = new ArrayMesh(); mesh.FillWithFar(arrays); return new SpaceForm { Mesh = mesh, V = v, Ix = ix, N = nor, C = col, Hot = hot };
    }

    // ---------------------------------------------------------------- noise and pieces to build rules from

    static uint Mix(int x, int y, int z, int seed) { uint h = unchecked((uint)(x * 374761393 + y * 668265263 + z * 1440662683 + seed * 1274126177)); h = unchecked((h ^ (h >> 13)) * 1274126177u); h = unchecked((h ^ (h >> 16)) * 2246822519u); return h ^ (h >> 13); }
    public static float Hash(int x, int y, int z, int seed) => (Mix(x, y, z, seed) & 0xffffff) / 16777216f;

    /// <summary>Smooth noise, about -1 to 1, one wave to a unit.</summary>
    public static float Wave(Vector3 p, int seed)
    {
        int X = (int)MathF.Floor(p.X), Y = (int)MathF.Floor(p.Y), Z = (int)MathF.Floor(p.Z); float x = p.X - X, y = p.Y - Y, z = p.Z - Z, u = x * x * x * (x * (x * 6 - 15) + 10), v = y * y * y * (y * (y * 6 - 15) + 10), w = z * z * z * (z * (z * 6 - 15) + 10);
        static float G(uint h, float x, float y, float z) { h &= 15; float a = h < 8 ? x : y, b = h < 4 ? y : h is 12 or 14 ? x : z; return ((h & 1) == 0 ? a : -a) + ((h & 2) == 0 ? b : -b); }
        float a0 = G(Mix(X, Y, Z, seed), x, y, z), b0 = G(Mix(X + 1, Y, Z, seed), x - 1, y, z), c0 = G(Mix(X, Y + 1, Z, seed), x, y - 1, z), d0 = G(Mix(X + 1, Y + 1, Z, seed), x - 1, y - 1, z);
        float a1 = G(Mix(X, Y, Z + 1, seed), x, y, z - 1), b1 = G(Mix(X + 1, Y, Z + 1, seed), x - 1, y, z - 1), c1 = G(Mix(X, Y + 1, Z + 1, seed), x, y - 1, z - 1), d1 = G(Mix(X + 1, Y + 1, Z + 1, seed), x - 1, y - 1, z - 1);
        float p0 = a0 + (b0 - a0) * u, q0 = c0 + (d0 - c0) * u, p1 = a1 + (b1 - a1) * u, q1 = c1 + (d1 - c1) * u, r0 = p0 + (q0 - p0) * v, r1 = p1 + (q1 - p1) * v; return r0 + (r1 - r0) * w;
    }
    public static float Waves(Vector3 p, int n, int seed) { float a = 1, s = 0; for (int i = 0; i < n; i++) { s += a * Wave(p, seed + i); p = new Vector3(p.X * 1.6f + p.Z * 1.2f, p.Y * 2 + 3.7f, p.Z * 1.6f - p.X * 1.2f); a *= 0.5f; } return s; }
    /// <summary>Sharp crests with round valleys, 0 to about 1.</summary>
    public static float Crests(Vector3 p, int n, int seed) { float a = 0.5f, s = 0, k = 1; for (int i = 0; i < n; i++) { float r = 1 - MathF.Abs(Wave(p, seed + i)) * 1.5f; r *= r; s += a * r * k; k = Math.Clamp(r, 0, 1); p = new Vector3(p.X * 1.6f + p.Z * 1.2f, p.Y * 2 + 3.7f, p.Z * 1.6f - p.X * 1.2f); a *= 0.5f; } return s; }

    /// <summary>Space cut into cells round scattered points: how far the nearest point is, how far the second nearest, and the number of the nearest one's cell.</summary>
    public static (float First, float Second, uint Who) Cells(Vector3 p, int seed) { var (a, b, who, _) = Points(p, seed); return (a, b, who); }
    /// <summary>The same, and where the nearest point lies.</summary>
    public static (float First, float Second, uint Who, Vector3 At) Points(Vector3 p, int seed)
    {
        int X = (int)MathF.Floor(p.X), Y = (int)MathF.Floor(p.Y), Z = (int)MathF.Floor(p.Z); float a = 9, b = 9; uint who = 0; Vector3 at = default;
        for (int z = Z - 1; z <= Z + 1; z++) for (int y = Y - 1; y <= Y + 1; y++) for (int x = X - 1; x <= X + 1; x++)
        {
            uint h = Mix(x, y, z, seed); float dx = x + (h & 1023) / 1024f - p.X, dy = y + (h >> 10 & 1023) / 1024f - p.Y, dz = z + (h >> 20 & 1023) / 1024f - p.Z, d = dx * dx + dy * dy + dz * dz;
            if (d < a) { b = a; a = d; who = h; at = p + new Vector3(dx, dy, dz); } else if (d < b) b = d;
        }
        return (MathF.Sqrt(a), MathF.Sqrt(b), who, at);
    }

    /// <summary>The larger or the smaller of two, with the crease between them rounded over the length k.</summary>
    public static float Most(float a, float b, float k) { float h = Math.Max(k - MathF.Abs(a - b), 0); return Math.Max(a, b) + h * h / (4 * k); }
    public static float Least(float a, float b, float k) { float h = Math.Max(k - MathF.Abs(a - b), 0); return Math.Min(a, b) - h * h / (4 * k); }
    public static float Soft(float a, float b, float v) { v = Math.Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }
    public static float Box(Vector3 p, Vector3 half) { var q = p.Abs() - half; return new Vector3(Math.Max(q.X, 0), Math.Max(q.Y, 0), Math.Max(q.Z, 0)).Length() + Math.Min(Math.Max(q.X, Math.Max(q.Y, q.Z)), 0); }
    public static Vector3 Toward(Func<double> r) { double z = r() * 2 - 1, w = r() * Math.Tau, q = Math.Sqrt(1 - z * z); return new((float)(q * Math.Cos(w)), (float)z, (float)(q * Math.Sin(w))); }
}
