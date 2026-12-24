using System;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The edge of the field (check L9): a wall of haze. The field is a clearing; around it the gas piles up into a bank of clouds 600 m high and goes on as far as one can see.
/// Its heights, its billows and the sunlight on them are worked out once, at the start; the picture only looks them up. It starts outside the field and rises no steeper than
/// the camera looks down, so it never hides a ship. Lengths in units of 45 m.
/// </summary>
public partial class SpaceEdge : Node3D
{
    public const float Foot = SpaceLook.FieldRadius / SpaceLook.Unit - 4, High = 13f, Tile = 230f; // where it starts, how high it gets over the gas, how far its billows go before they repeat
    const int N = 1024; const float Cell = Tile / N, Deep = 6.2f, Bold = 3f;                                    // the billows' own relief, from the deepest crease to the highest dome
    public ShaderMaterial Mat { get; } = new() { RenderPriority = 1 };
    public ShaderMaterial Far { get; } = new();

    static float[] _relief; static ImageTexture _deck;

    /// <summary>Slow noise that never repeats inside the picture.</summary>
    static float Slow(float x, float z, float wide, int seed) => SpaceLook.Value(x / wide + 500, z / wide + 500, 4096, 4096, seed) - 0.5f;

    /// <summary>How high the bank stands at a place, without its billows, as a share of its full height. The foot runs in bays and headlands, not in a circle.</summary>
    static float Rise(float x, float z)
    {
        float r = MathF.Sqrt(x * x + z * z); if (r < Foot) return 0;
        float bay = 15 + 22 * Slow(x, z, 46, 71) + 12 * Slow(x, z, 19, 72); float t = Math.Clamp((r - Foot - Math.Max(0, bay) * 0.8f) / 26, 0, 1); t = t * t * (3 - 2 * t);
        return t * (0.82f + 0.36f * Slow(x, z, 60, 73) + 0.30f * Slow(x, z, 120, 74));
    }

    static float Relief(float x, float z) // 0..1, between the four nearest spots of the tile
    {
        x = x / Cell - 0.5f; z = z / Cell - 0.5f; int xi = (int)MathF.Floor(x), zi = (int)MathF.Floor(z); float u = x - xi, v = z - zi; int x0 = xi & (N - 1), x1 = (xi + 1) & (N - 1), z0 = (zi & (N - 1)) * N, z1 = ((zi + 1) & (N - 1)) * N; var h = _relief;
        float a = h[z0 + x0], b = h[z0 + x1], c = h[z1 + x0], d = h[z1 + x1]; return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
    }

    /// <summary>The billows, seen from above: how high each spot stands and how much sun reaches it, with the shadows of the domes in front. Repeats without a seam. Softer than the thick clouds that hide ships.</summary>
    static void MakeDeck()
    {
        var h = _relief = new float[N * N]; static float V(float x, float y, int n, int seed) => SpaceLook.Value(x * n, y * n, n, n, seed); 
        static float Dome(float x, float y, int n, int seed) // round tops side by side, one to a cell, softly run together: with sharp creases the haze looks like moss
        {
            x *= n; y *= n; int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y); float near = 0;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { int cx = Mathf.PosMod(xi + i, n), cy = Mathf.PosMod(yi + j, n); float dx = xi + i + 0.1f + 0.8f * SpaceLook.Hash(cx, cy, seed) - x, dy = yi + j + 0.1f + 0.8f * SpaceLook.Hash(cx, cy, seed + 1) - y; near += MathF.Exp(-5 * (dx * dx + dy * dy)); }
            return Math.Clamp(1 + MathF.Log(near + 1e-9f) / 5, 0, 1.2f);
        }
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, v = (y + 0.5f) / N, wx = (V(u, v, 11, 81) - 0.5f) * 0.055f, wy = (V(u, v, 11, 82) - 0.5f) * 0.055f; u += wx; v += wy;
                h[y * N + x] = Math.Clamp((V(u, v, 5, 83) * 0.42f + Dome(u, v, 7, 84) * 0.36f + Dome(u, v, 14, 86) * 0.17f + Dome(u, v, 29, 88) * 0.05f - 0.34f) * 1.75f, 0, 1);
            }
        });
        var s = SpaceLook.Sun; float flat = MathF.Sqrt(s.X * s.X + s.Z * s.Z); var d = new byte[N * N * 2];
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                float me = h[y * N + x] * Deep, px = (x + 0.5f) * Cell, pz = (y + 0.5f) * Cell, od = 0, sky = 0;
                for (int k = 0; k < 16; k++) { float t = 0.35f + 0.8f * k; float over = Relief(px + s.X * t, pz + s.Z * t) * Deep - (me - 0.25f + s.Y * t); od += Math.Clamp(over * 0.75f, 0, 1) * 0.8f; }
                for (int k = 0; k < 8; k++) { float a = k * Mathf.Pi / 4; sky += Math.Clamp((Relief(px + 3 * MathF.Cos(a), pz + 3 * MathF.Sin(a)) * Deep - me) * 0.30f, 0, 1); }
                float gx = (h[y * N + ((x + 1) & (N - 1))] - h[y * N + ((x - 1) & (N - 1))]) * Deep / (2 * Cell), gz = (h[((y + 1) & (N - 1)) * N + x] - h[((y - 1) & (N - 1)) * N + x]) * Deep / (2 * Cell);
                gx *= Bold; gz *= Bold; float face = Math.Clamp((s.Y - gx * s.X - gz * s.Z) / MathF.Sqrt(1 + gx * gx + gz * gz) * 0.62f + 0.38f, 0, 1); // fog glows a little on the side it turns away
                float light = (MathF.Exp(-od * 0.85f) * 0.78f + MathF.Exp(-od * 0.20f) * 0.22f) * (0.30f + 0.70f * face) * (1 - 0.45f * sky / 8);
                int i = (y * N + x) * 2; d[i] = (byte)Math.Clamp(light * 255 + 0.5f, 0, 255); d[i + 1] = (byte)Math.Clamp(h[y * N + x] * 255 + 0.5f, 0, 255);
            }
        });
        var im = Image.CreateFromData(N, N, false, Image.Format.Rg8, d); im.GenerateMipmaps(); _deck = ImageTexture.CreateFromImage(im);
    }

    /// <summary>The shadow of the bank on the gas inside the clearing: soft, and never quite dark, because haze lets light through. Fills the picture SpaceBake then adds the rocks to.</summary>
    public static void Shadow(byte[] light, int n, float span)
    {
        const int M = 257; var rough = new float[M * M]; var s = SpaceLook.Sun; float step = span / (M - 1);
        Parallel.For(0, M, y =>
        {
            for (int x = 0; x < M; x++)
            {
                float px = x * step - span / 2, pz = y * step - span / 2, od = 0; if (px * px + pz * pz < 95 * 95) { rough[y * M + x] = 1; continue; }
                for (float t = 2; t < 44; t += 3) od += Math.Clamp((Rise(px + s.X * t, pz + s.Z * t) * (High + Deep * 0.5f) - s.Y * t) * 0.22f, 0, 1);
                rough[y * M + x] = 0.42f + 0.58f * MathF.Exp(-od * 0.8f);
            }
        });
        Parallel.For(0, n, y =>
        {
            float v = (y + 0.5f) / n * (M - 1); int yi = Math.Min(M - 2, (int)v); v -= yi;
            for (int x = 0; x < n; x++) { float u = (x + 0.5f) / n * (M - 1); int xi = Math.Min(M - 2, (int)u), i = yi * M + xi; u -= xi; float a = rough[i] + (rough[i + 1] - rough[i]) * u, b = rough[i + M] + (rough[i + M + 1] - rough[i + M]) * u; light[y * n + x] = (byte)((a + (b - a) * v) * 255 + 0.5f); }
        });
    }

    static readonly System.Collections.Generic.List<(ArrayMesh Mesh, bool Solid)> _parts = new();

    public SpaceEdge()
    {
        Prepare(); foreach (var (mesh, solid) in _parts) AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = solid ? Far : Mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// <summary>Works the bank out, once for all battles.</summary>
    public static void Prepare() { lock (_parts) if (_parts.Count == 0) Make(); }
    static void Make()
    {
        MakeDeck();
        // rings of corners: close together on the slope, wide apart far out; sixteen pieces, so that only those in the picture are drawn
        const int Around = 768, Pieces = 16, Wide = Around / Pieces; const float Solid = Foot + 62; var rings = new System.Collections.Generic.List<float>(); int slope = 0;
        for (float r = Foot; r < 1500;) { rings.Add(r); if (r >= Solid && slope == 0) slope = rings.Count - 1; r += r < Foot + 60 ? 1.8f : Math.Max(1.8f, (r - Foot - 57) * 0.55f); }
        int m = rings.Count; var at = new Vector3[Around * m]; var up = new Vector3[Around * m]; const float Gas = SpaceLook.GasY / SpaceLook.Unit;
        float Top(float x, float z) { float k = Rise(x, z); return k * High + (Relief(x, z) - 0.35f) * Deep * Math.Min(1, k * 1.6f) * (0.55f + 0.45f * k); }
        Parallel.For(0, Around, i =>
        {
            float a = i * Mathf.Tau / Around, c = MathF.Cos(a), s = MathF.Sin(a);
            for (int j = 0; j < m; j++)
            {
                float x = c * rings[j], z = s * rings[j]; at[i * m + j] = new Vector3(x, Gas + Math.Max(0, Top(x, z)), z) * SpaceLook.Unit;
                const float E = 5; up[i * m + j] = new Vector3((Rise(x - E, z) - Rise(x + E, z)) * High, 2 * E, (Rise(x, z - E) - Rise(x, z + E)) * High).Normalized(); // of the bank, not of its billows: those have their light in the picture
            }
        });
        for (int p = 0; p < Pieces; p++) for (int part = 0; part < 2; part++) // the slope is see-through at its foot; the rest is solid and saves the gas under it
        {
            int j0 = part == 0 ? 0 : slope, j1 = part == 0 ? slope : m - 1, n = j1 - j0 + 1; var v = new Vector3[(Wide + 1) * n]; var nor = new Vector3[v.Length]; var ix = new int[Wide * (n - 1) * 6]; int q = 0;
            for (int i = 0; i <= Wide; i++) for (int j = 0; j < n; j++) { int from = (p * Wide + i) % Around * m + j0 + j; v[i * n + j] = at[from]; nor[i * n + j] = up[from]; }
            for (int i = 0; i < Wide; i++) for (int j = 0; j < n - 1; j++) { int a = i * n + j, b = a + n; ix[q++] = a; ix[q++] = a + 1; ix[q++] = b; ix[q++] = b; ix[q++] = a + 1; ix[q++] = b + 1; }
            var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.Normal] = nor; arrays[(int)Mesh.ArrayType.Index] = ix;
            var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            _parts.Add((mesh, part == 1));
        }
    }

    /// <summary>The gas under the clearing: a disc that ends where the bank hides it for good.</summary>
    public static ArrayMesh Floor()
    {
        const int Around = 64, Rings = 8; const float Out = (Foot + 74) * SpaceLook.Unit; var v = new Vector3[Around * Rings + 1]; var up = new Vector3[v.Length]; Array.Fill(up, Vector3.Up); var ix = new System.Collections.Generic.List<int>();
        for (int j = 0; j < Rings; j++) for (int i = 0; i < Around; i++)
        {
            float a = i * Mathf.Tau / Around, r = Out * (j + 1) / Rings; v[1 + j * Around + i] = new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r); int n = (i + 1) % Around, me = 1 + j * Around;
            if (j == 0) ix.AddRange([0, me + i, me + n]); else ix.AddRange([me - Around + i, me + i, me + n, me - Around + i, me + n, me - Around + n]);
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.Normal] = up; arrays[(int)Mesh.ArrayType.Index] = ix.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays); return mesh;
    }

    /// <summary>The shaders for what is on.</summary>
    public void Set(params string[] off)
    {
        Mat.Shader = SpaceLook.Shader("space_edge", off); Far.Shader = SpaceLook.Shader("space_edge", [.. off, "SOLID"]);
        foreach (var m in new[] { Mat, Far }) { SpaceLook.Common(m); m.SetShaderParameter("deck_map", _deck); m.SetShaderParameter("noise", SpaceLook.Noise); }
    }
}
