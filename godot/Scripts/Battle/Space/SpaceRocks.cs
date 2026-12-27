using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Asteroids and specks (checks L7 and L8). A rock is a ball cut by random planes, then worn by noise and hit by a few craters: the target
/// pictures' own recipe with their own numbers, so the rocks of the first scene have the same shapes and places as in the pictures.</summary>
public static class SpaceRocks
{
    public enum Size { Small, Medium, Large }
    /// <summary>The colour of a rock: the bigger, the darker. The great ones are cover and stand near the camera; pale, they were the first thing one saw, before the planet and before the ships (order 180).</summary>
    public static Vector3 Tone(Size s) => new Vector3(0.115f, 0.125f, 0.118f) * (s switch { Size.Large => 0.30f, Size.Medium => 0.58f, _ => 0.8f });
    /// <summary>One rock: the number that gives its shape, its middle and radius in units, its stretch and its turn.</summary>
    public sealed record Rock(int Shape, Vector3 At, float R, Vector3 Stretch, Vector3 Turn, Size Size);

    static Rock One(int shape, float x, float y, float z, float r, Vector3 st, float a, float b, float c, Size s) => new(shape, new(x, y, z), r, st, new(a, b, c), s);

    /// <summary>The rocks of a 15 km field: 2 large (3 km), 7 medium (1 km), 12 small (0.3 km), 21 in all (check L8). Those in the middle stand where the target
    /// picture from playing distance has them; the rest fill the field around them.</summary>
    public static List<Rock> Field()
    {
        var l = new List<Rock>
        {
            One(211, -86, -9, -62, 34, new(1.2f, 0.8f, 0.95f), 0.3f, 0.7f, 0.1f, Size.Large), One(223, 62, -10, 128, 31, new(1.15f, 0.8f, 1), 0.5f, 1.9f, 0.2f, Size.Large),
            One(11, 54, -2.5f, 31, 11.5f, new(1.15f, 0.92f, 0.95f), 0.9f, 2.1f, 0.4f, Size.Medium), One(23, -54, -2.4f, -6, 9.5f, new(1.25f, 0.85f, 0.9f), 0.8f, 0.2f, 0.4f, Size.Medium), // the last one stood before the bows of the north fleet (6, -66), and stands there still in the first fight
        };
        // the small and the medium ones lie so high that the ships' height cuts them near their widest: a ship is stopped where it seems to be
        float[][] small = { new float[] { 37, -14, -0.7f, -34, 3.6f }, new float[] { 41, 62, -0.7f, -52, 4.0f }, new float[] { 53, 86, -0.7f, -12, 3.4f }, new float[] { 67, -70, -0.7f, 4, 3.3f }, new float[] { 71, -4, -0.7f, 46, 3.2f },
            new float[] { 73, 96, -0.7f, 14, 3.8f }, new float[] { 79, 28, -0.7f, -44, 2.9f }, new float[] { 37, 60, -0.7f, -130, 3.4f }, new float[] { 41, -24, -0.7f, -142, 3.6f }, new float[] { 53, -30, -0.7f, 104, 3.3f }, new float[] { 67, -138, -0.7f, 66, 3.7f }, new float[] { 71, 150, -0.7f, -22, 3.4f } };
        for (int i = 0; i < small.Length; i++) { var q = small[i]; l.Add(One((int)q[0], q[1], q[2], q[3], q[4], new(1.2f, 0.85f, 1), i * 0.9f, i * 1.7f, i * 0.5f, Size.Small)); }
        float[][] med = { new float[] { 81, -32, -3, -78, 9 }, new float[] { 183, 104, -3.4f, -74, 10 }, new float[] { 191, -128, -3, -14, 9 }, new float[] { 95, 124, -3, 40, 9 }, new float[] { 183, -112, -3.4f, 118, 10 } };
        for (int i = 0; i < med.Length; i++) { var q = med[i]; l.Add(One((int)q[0], q[1], q[2], q[3], q[4], new(1.15f, 0.85f, 0.95f), i * 0.7f, i * 1.3f, i * 0.4f, Size.Medium)); }
        return l;
    }

    /// <summary>The rocks of the zoomed-in target picture (another place, 4.2 km across); only the stills use them.</summary>
    public static List<Rock> CloseUp()
    {
        var l = new List<Rock>
        {
            One(11, -43, -3.0f, -27, 12.5f, new(1.15f, 0.92f, 0.95f), 0.3f, 0.7f, 0.1f, Size.Medium), One(23, -13.5f, -1.6f, -24, 3.9f, new(1.25f, 0.85f, 0.9f), 0.8f, 0.2f, 0.4f, Size.Medium),
            One(37, 47, -2.2f, 3, 3.4f, new(1, 0.8f, 1.2f), 0.2f, 1.3f, 0.5f, Size.Small), One(41, 3.5f, -3.4f, -37, 2.9f, new(1.2f, 0.8f, 1), 1.1f, 0.4f, 0.2f, Size.Small), One(53, -49, -2.6f, 12, 2.6f, new(1.1f, 0.8f, 1), 0.4f, 2.2f, 0.2f, Size.Small),
            One(67, 41, -3.6f, -33, 4.6f, new(1.3f, 0.8f, 1), 0.9f, 0.1f, 0.9f, Size.Small), One(71, 33, -3.0f, 22, 1.9f, new(1.1f, 0.9f, 1), 0.1f, 0.1f, 0.9f, Size.Small),
        };
        float[][] sunk = { new float[] { 81, -33, -9.0f, -35, 5.2f }, new float[] { 183, 17, -9.0f, -41, 5.0f }, new float[] { 191, 53, -8.2f, -14, 3.8f }, new float[] { 193, -48, -8.0f, -7, 3.6f }, new float[] { 195, 11, -9.5f, 25, 3.6f } };
        for (int i = 0; i < sunk.Length; i++) { var q = sunk[i]; l.Add(One((int)q[0], q[1], q[2], q[3], q[4], new(1.15f, 0.85f, 0.95f), i * 0.7f, i * 1.3f, i * 0.4f, Size.Small)); }
        return l;
    }

    // how finely a ball is cut into triangles: 20 x (n + 1) x (n + 1)
    static int Detail(Size s) => s switch { Size.Large => 58, Size.Medium => 36, _ => 20 };
    static readonly Dictionary<(int, Vector3, int, bool), ArrayMesh> _made = new();

    public static ArrayMesh Mesh(int shape, Vector3 stretch, int detail, bool flat = false)
    {
        var key = (shape, stretch, detail, flat);
        ArrayMesh m; lock (_made) if (_made.TryGetValue(key, out m)) return m;
        var (v, n, ix) = Build(shape, detail, stretch, flat);
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = v; arrays[(int)Godot.Mesh.ArrayType.Normal] = n; if (ix != null) arrays[(int)Godot.Mesh.ArrayType.Index] = ix;
        m = new ArrayMesh(); m.Fill(Godot.Mesh.PrimitiveType.Triangles, arrays);
        lock (_made) return _made[key] = m;
    }

    /// <summary>How far a rock of radius 1 really reaches to the side, turned as it lies.</summary>
    public static float Wide(Rock r) { var b = Basis.FromEuler(r.Turn, EulerOrder.Xyz); return ((Vector3[])Mesh(r).SurfaceGetArrays(0)[(int)Godot.Mesh.ArrayType.Vertex]).Max(v => { var p = b * v; return MathF.Sqrt(p.X * p.X + p.Z * p.Z); }); }

    /// <summary>And how high over its middle.</summary>
    public static float Tall(Rock r) { var b = Basis.FromEuler(r.Turn, EulerOrder.Xyz); return ((Vector3[])Mesh(r).SurfaceGetArrays(0)[(int)Godot.Mesh.ArrayType.Vertex]).Max(v => (b * v).Y); }

    /// <summary>Where a rock cuts the height at which the ships fly (or another one, metres): its reach from its middle in metres, all round in equal steps, starting to the right and going on away from the camera.
    /// 0: it does not reach that height there.</summary>
    public static float[] Outline(Rock r, int points = 32, float height = 0)
    {
        var place = Place(r); var arrays = Mesh(r).SurfaceGetArrays(0); var v = ((Vector3[])arrays[(int)Godot.Mesh.ArrayType.Vertex]).Select(p => place * p).ToArray(); var ix = (int[])arrays[(int)Godot.Mesh.ArrayType.Index]; var far = new float[points];
        Span<Vector2> cut = stackalloc Vector2[3];
        for (int t = 0; t < ix.Length; t += 3)
        {
            int n = 0; for (int i = 0; i < 3; i++) { Vector3 a = v[ix[t + i]], b = v[ix[t + (i + 1) % 3]]; if (a.Y > height != b.Y > height) { var p = a.Lerp(b, (height - a.Y) / (b.Y - a.Y)); cut[n++] = new Vector2(p.X - place.Origin.X, place.Origin.Z - p.Z); } }
            if (n < 2) continue;
            for (int k = 0; k < points; k++)
            {
                var d = Vector2.FromAngle(k * Mathf.Tau / points); var e = cut[1] - cut[0]; float across = d.Cross(e); if (Math.Abs(across) < 1e-9f) continue;
                float along = cut[0].Cross(e) / across, on = cut[0].Cross(d) / across; if (along > 0 && on >= -1e-4f && on <= 1 + 1e-4f) far[k] = Math.Max(far[k], along);
            }
        }
        return far;
    }

    public static ArrayMesh Mesh(Rock r) => Mesh(r.Shape, r.Stretch, Detail(r.Size));
    public static Transform3D Place(Rock r) => new(Basis.FromEuler(r.Turn, EulerOrder.Xyz).Scaled(Vector3.One * (r.R * SpaceLook.Unit)), r.At * SpaceLook.Unit);

    /// <summary>The rocks of The Shallows as a shell meets them (<see cref="SpaceScars"/>).</summary>
    public static IEnumerable<SpaceScars.Thing> Solid(IReadOnlyList<Rock> rocks)
    {
        foreach (var r in rocks) { var at = Place(r); var (v, _, ix) = Build(r.Shape, 20, r.Stretch, false); var all = ix ?? [.. Enumerable.Range(0, v.Length)]; yield return new(SolidKind.Stone, [.. all.Select(i => at * v[i])]); }
    }

    static readonly Vector3[] Ico;
    static readonly int[] IcoFaces = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
    static SpaceRocks()
    {
        float t = (1 + MathF.Sqrt(5)) / 2;
        Ico = new Vector3[] { new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1) };
    }

    static (Vector3[] v, Vector3[] n, int[] ix) Build(int seed, int detail, Vector3 stretch, bool flat)
    {
        // the ball: every side of the 20 is cut into a fine net; corners that fall together are one corner
        var pts = new List<Vector3>(); var ix = new List<int>(); var at = new Dictionary<(int, int, int), int>(); int cols = detail + 1;
        int Corner(Vector3 p) { p = p.Normalized(); var k = ((int)MathF.Round(p.X * 2e4f), (int)MathF.Round(p.Y * 2e4f), (int)MathF.Round(p.Z * 2e4f)); if (!at.TryGetValue(k, out int i)) { at[k] = i = pts.Count; pts.Add(p); } return i; }
        for (int f = 0; f < 60; f += 3)
        {
            Vector3 a = Ico[IcoFaces[f]], b = Ico[IcoFaces[f + 1]], c = Ico[IcoFaces[f + 2]]; var g = new int[cols + 1][];
            for (int i = 0; i <= cols; i++) { var aj = a.Lerp(c, i / (float)cols); var bj = b.Lerp(c, i / (float)cols); int rows = cols - i; g[i] = new int[rows + 1]; for (int j = 0; j <= rows; j++) g[i][j] = Corner(j == 0 && i == cols ? aj : aj.Lerp(bj, j / (float)Math.Max(1, rows))); }
            for (int i = 0; i < cols; i++) for (int j = 0; j < 2 * (cols - i) - 1; j++) { int k = j / 2; if (j % 2 == 0) { ix.Add(g[i][k + 1]); ix.Add(g[i + 1][k]); ix.Add(g[i][k]); } else { ix.Add(g[i][k + 1]); ix.Add(g[i + 1][k + 1]); ix.Add(g[i + 1][k]); } }
        }
        // its shape
        var r = SpaceLook.Rng(seed); var planes = new double[26, 4]; var craters = new double[9, 4];
        for (int i = 0; i < 26; i++) { double z = r() * 2 - 1, w = r() * 6.283, q = Math.Sqrt(1 - z * z); planes[i, 0] = q * Math.Cos(w); planes[i, 1] = z; planes[i, 2] = q * Math.Sin(w); planes[i, 3] = 0.62 + 0.36 * r(); }
        for (int i = 0; i < 9; i++) { double z = r() * 2 - 1, w = r() * 6.283, q = Math.Sqrt(1 - z * z); craters[i, 0] = q * Math.Cos(w); craters[i, 1] = z; craters[i, 2] = q * Math.Sin(w); craters[i, 3] = 0.12 + 0.26 * r() * r() + 0.05; }
        double Rnd(double x, double y, double z) { double n = Math.Sin(x * 127.1 + y * 311.7 + z * 74.7 + seed * 13.7) * 43758.5453; return n - Math.Floor(n); }
        double Vn(double x, double y, double z)
        {
            double X = Math.Floor(x), Y = Math.Floor(y), Z = Math.Floor(z), u = x - X, v = y - Y, w = z - Z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w);
            double L(double a, double b, double t) => a + (b - a) * t;
            return L(L(L(Rnd(X, Y, Z), Rnd(X + 1, Y, Z), u), L(Rnd(X, Y + 1, Z), Rnd(X + 1, Y + 1, Z), u), v), L(L(Rnd(X, Y, Z + 1), Rnd(X + 1, Y, Z + 1), u), L(Rnd(X, Y + 1, Z + 1), Rnd(X + 1, Y + 1, Z + 1), u), v), w);
        }
        var pos = new Vector3[pts.Count];
        Parallel.For(0, pts.Count, i =>
        {
            double x = pts[i].X, y = pts[i].Y, z = pts[i].Z, m = 1.25;
            for (int p = 0; p < 26; p++) { double d = x * planes[p, 0] + y * planes[p, 1] + z * planes[p, 2]; if (d > 0.05) { const double K = 0.04; double t = planes[p, 3] / d; m = t < m - K ? t : t < m + K ? Math.Min(m, t) - 0.25 * (K - Math.Abs(t - m)) * 0.5 : m; } }
            double a = 0.5, f = 2.2, s = 0; for (int o = 0; o < 6; o++) { double v = Vn(x * f + 9, y * f + 5, z * f + 3); s += a * (o < 3 ? 1 - Math.Abs(2 * v - 1) : v); f *= 2.07; a *= 0.5; }
            m *= 0.86 + 0.24 * s;
            for (int c = 0; c < 9; c++) { double d = Math.Acos(Math.Clamp(x * craters[c, 0] + y * craters[c, 1] + z * craters[c, 2], -1, 1)) / craters[c, 3]; if (d < 1.35) m *= d < 1 ? 1 - 0.09 * (1 - d * d) * Math.Min(1, craters[c, 3] * 5) : 1 + 0.02 * (1.35 - d) / 0.35; }
            pos[i] = new Vector3((float)(x * m), (float)(y * m), (float)(z * m)) * stretch;
        });
        var idx = ix.ToArray();
        if (flat)
        {
            var fv = new Vector3[idx.Length]; var fn = new Vector3[idx.Length];
            for (int t = 0; t < idx.Length; t += 3) { Vector3 a = pos[idx[t]], b = pos[idx[t + 1]], c = pos[idx[t + 2]], n = (c - a).Cross(b - a).Normalized(); if (n.Dot(a + b + c) < 0) { (b, c) = (c, b); n = -n; } fv[t] = a; fv[t + 1] = b; fv[t + 2] = c; fn[t] = fn[t + 1] = fn[t + 2] = n; }
            return (fv, fn, null);
        }
        var nor = new Vector3[pos.Length];
        for (int t = 0; t < idx.Length; t += 3)
        {
            Vector3 a = pos[idx[t]], b = pos[idx[t + 1]], c = pos[idx[t + 2]], n = (c - a).Cross(b - a); // Godot's front faces run clockwise
            if (n.Dot(a + b + c) < 0) { (idx[t + 1], idx[t + 2]) = (idx[t + 2], idx[t + 1]); n = -n; }
            nor[idx[t]] += n; nor[idx[t + 1]] += n; nor[idx[t + 2]] += n;
        }
        for (int i = 0; i < nor.Length; i++) nor[i] = nor[i].Normalized();
        return (pos, nor, idx);
    }

    /// <summary>Builds every shape a list of rocks needs at once, on all cores.</summary>
    public static void Prepare(IEnumerable<Rock> rocks)
    {
        foreach (var k in rocks.Select(r => (r.Shape, r.Stretch, Detail(r.Size))).Distinct()) Mesh(k.Shape, k.Stretch, k.Item3);
    }

    /// <summary>The small stones that hang high above the ships and before the thick clouds (order 107): 8 to 38 m wide, 450 to 1,100 m up, so many on a square kilometre, all over the field and a little beyond. No shell is stopped by anything under 40 m.
    /// They slide faster over the picture than the ground does. space_speck.gdshader (HIGH) lets none stand before a ship, a name or close to the camera.</summary>
    public static IEnumerable<Pebbles> High(Material mat, float radius, float dense, bool mixed = false)
    {
        const float From = 450, To = 1100, Beyond = 900, Broad = 1.9f, Plain = 17; // Broad: how wide a piece of the size 1 is; Plain: smaller ones (metres) have 20 triangles, the others 80
        var r = SpaceLook.Rng(107); var all = new List<(int, Transform3D)>(); float reach = radius + Beyond; int count = (int)(dense * (mixed ? 0.67f : 1) * Mathf.Pi * reach * reach / 1e6f);
        for (int i = 0; i < count; i++)
        {
            float a = (float)(r() * Math.Tau), d = reach * MathF.Sqrt((float)r()), up = From + (To - From) * (float)r(), wide = mixed ? 5 + 34 * MathF.Pow((float)r(), 4) : 8 + 30 * MathF.Pow((float)r(), 1.8f);
            all.Add((wide < Plain ? 0 : 1, new Transform3D(Basis.FromEuler(new Vector3((float)r(), (float)r(), (float)r()) * 6).Scaled(Vector3.One * wide / Broad), new Vector3(d * MathF.Cos(a), up, d * MathF.Sin(a)))));
        }
        return InSquares(mat, all, reach, Plain);
    }

    /// <summary>One square of small stones, cut finely for near and roughly for far.</summary>
    public sealed record Pebbles(MultiMeshInstance3D Node, Mesh Near, Mesh Far, float Tiny)
    {
        /// <summary>How many points of the picture a metre is now: stones of at most six points are drawn roughly, and a square whose stones are all too small to be seen is not drawn at all.</summary>
        public void See(float points)
        {
            const float Biggest = 40, Rough = 6, Unseen = 1.5f; // metres, points, points
            var mesh = Biggest * points < Rough ? Far : Near; if (Node.Multimesh.Mesh != mesh) Node.Multimesh.Mesh = mesh; bool seen = Tiny <= 0 || Tiny * points >= Unseen; if (Node.Visible != seen) Node.Visible = seen;
        }
    }

    /// <summary>Many small stones (how finely each is cut, and where it lies), laid out in five by five squares over the field: only the squares in the picture are drawn. One shape for a square; turned every way, nobody sees it.
    /// tiny: those cut most roughly are at most so wide (metres) and need not be drawn when that is too small to be seen.</summary>
    static IEnumerable<Pebbles> InSquares(Material mat, List<(int Detail, Transform3D At)> stones, float reach, float tiny = 0)
    {
        const int Side = 5; int Square(float at) => Math.Clamp((int)((at / reach + 1) / 2 * Side), 0, Side - 1);
        foreach (var g in stones.GroupBy(q => (Square: Square(q.At.Origin.X) * Side + Square(q.At.Origin.Z), q.Detail)).OrderBy(g => g.Key))
        {
            var set = g.ToArray(); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Cut(g.Key.Detail), InstanceCount = set.Length }; ArrayMesh Cut(int detail) => Mesh(101 + g.Key.Square % 3, new(1.2f, 0.8f, 0.95f), detail, true);
            for (int i = 0; i < set.Length; i++) mm.SetInstanceTransform(i, set[i].At);
            yield return new(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, mm.Mesh, Cut(g.Key.Detail / 2), g.Key.Detail == 0 ? tiny : 0);
        }
    }

    /// <summary>Specks and pebbles, 8 to 40 m, strewn over the whole field and a little beyond: as dense as in the target pictures up to "near" units from the middle (L7), thinner from there to the edge. Never inside a ship.
    /// The many small ones have 80 triangles, the few big ones 320.</summary>
    public static IEnumerable<Pebbles> Specks(Material mat, Func<Vector3, bool> taken, float gas, float near = 120f, float reach = 190f, float dense = 0.0566f, float upTo = 18f, float scale = 1f, bool mixed = false)
    {
        var r = SpaceLook.Rng(5); var all = new List<(int, Transform3D)>();
        if (mixed) dense *= 0.67f; int inner = (int)(dense * Mathf.Pi * near * near), count = inner + (int)(dense * 0.36f * Mathf.Pi * (reach * reach - near * near));
        for (int i = 0; i < count; i++)
        {
            Vector3 p = default;
            for (int k = 0; k < 20; k++)
            {
                double a = r() * Math.Tau, d = i < inner ? near * Math.Sqrt(r()) : near + (reach - near) * Math.Pow(r(), 1.25);
                p = new Vector3((float)(d * Math.Cos(a)), gas / SpaceLook.Unit - 1 + (float)Math.Pow(r(), 1.5) * upTo, (float)(d * Math.Sin(a)));
                if (!taken(p * SpaceLook.Unit)) break;
            }
            double q = r(); float size = mixed ? (float)(q < 0.88 ? 0.07 + 0.16 * Math.Pow(r(), 2) : q < 0.96 ? 0.26 + 0.24 * r() : 0.58 + 0.24 * r()) * scale : (float)(q < 0.88 ? 0.17 + 0.17 * r() : q < 0.98 ? 0.36 + 0.35 * r() : 0.55 + 0.20 * r()) * scale; // nothing over 40 m: what is larger is a rock of the rules
            var b = Basis.FromEuler(new Vector3((float)(r() * 6), (float)(r() * 6), (float)(r() * 6))).Scaled(Vector3.One * size * SpaceLook.Unit);
            all.Add((q < 0.88 ? 1 : 3, new Transform3D(b, p * SpaceLook.Unit)));
        }
        return InSquares(mat, all, reach * SpaceLook.Unit);
    }
}
