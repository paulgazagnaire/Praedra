using System;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// One cloud of the thick kind, the one that hides ships (check L3): it stands up out of the gas sheet, billowing, with a bright sunny edge. Its shape and how much
/// sunlight reaches every spot in it are worked out once, at the start; the sun never moves in a battle. The picture then only walks through the finished block.
/// </summary>
public partial class SpaceCloud : MeshInstance3D
{
    const int Nx = 160, Ny = 60, Nz = 120; const float Room = 1.5f; // the block reaches this many radii out
    readonly ShaderMaterial _mat;

    /// <summary>What it covers: x, z and the two radii (units).</summary>
    public Vector4 Over { get; }

    /// <summary>balls: middles and radii in units, running into one another (scene.js has one: a soft ball, three radii); coarse: 0.62 for the big one of the wide picture.</summary>
    public SpaceCloud((Vector3 at, Vector3 radii)[] balls, float coarse, float hard)
    {
        Vector3 low = balls[0].at - balls[0].radii, high = balls[0].at + balls[0].radii; foreach (var (a, r) in balls) { low = low.Min(a - r); high = high.Max(a + r); }
        Vector3 at = (low + high) / 2, radii = (high - low) / 2; Over = new Vector4(at.X, at.Z, radii.X, radii.Z);
        var den = new float[Nx * Ny * Nz]; var q = radii * Room;
        Parallel.For(0, Nz, z => { for (int y = 0; y < Ny; y++) for (int x = 0; x < Nx; x++) den[(z * Ny + y) * Nx + x] = Thick(at + new Vector3((x + 0.5f) / Nx * 2 - 1, (y + 0.5f) / Ny * 2 - 1, (z + 0.5f) / Nz * 2 - 1) * q, balls, coarse); });
        float Read(Vector3 p)
        {
            var u = ((p - at) / q + Vector3.One) * 0.5f; int x = (int)(u.X * Nx), y = (int)(u.Y * Ny), z = (int)(u.Z * Nz);
            return x < 0 || y < 0 || z < 0 || x >= Nx || y >= Ny || z >= Nz ? 0 : Math.Clamp(den[(z * Ny + y) * Nx + x] * hard, 0, 1);
        }
        var slices = new Godot.Collections.Array<Image>(); var bytes = new byte[Nz][];
        Parallel.For(0, Nz, z =>
        {
            var b = bytes[z] = new byte[Nx * Ny * 2];
            for (int y = 0; y < Ny; y++) for (int x = 0; x < Nx; x++)
            {
                int i = (z * Ny + y) * Nx + x, o = (y * Nx + x) * 2; var p = at + new Vector3((x + 0.5f) / Nx * 2 - 1, (y + 0.5f) / Ny * 2 - 1, (z + 0.5f) / Nz * 2 - 1) * q; float od = 0;
                for (int k = 0; k < 8; k++) od += Read(p + SpaceLook.Sun * (0.4f + 0.86f * k)) * 0.86f;
                b[o] = (byte)Math.Clamp((den[i] * 0.4f + 0.5f) * 255, 0, 255); b[o + 1] = (byte)Math.Clamp((MathF.Exp(-od * 0.95f) * 0.80f + MathF.Exp(-od * 0.24f) * 0.20f) * 255, 0, 255);
            }
        });
        for (int z = 0; z < Nz; z++) slices.Add(Image.CreateFromData(Nx, Ny, false, Image.Format.Rg8, bytes[z]));
        var block = new ImageTexture3D(); block.Create(Image.Format.Rg8, Nx, Ny, Nz, false, slices);
        _mat = new ShaderMaterial { Shader = SpaceLook.Shader("space_cloud"), RenderPriority = 1 }; SpaceLook.Common(_mat);
        _mat.SetShaderParameter("block", block); _mat.SetShaderParameter("noise", SpaceLook.Noise); _mat.SetShaderParameter("at", at); _mat.SetShaderParameter("half_size", q); _mat.SetShaderParameter("hard", hard);
        Mesh = new BoxMesh { Size = q * 2 * SpaceLook.Unit, Material = _mat }; Position = at * SpaceLook.Unit; CastShadow = ShadowCastingSetting.Off;
    }

    public ShaderMaterial Mat => _mat;

    static float Hash(int x, int y, int z) { uint h = unchecked((uint)(x * 374761393 + y * 668265263 + z * 2147483647 + z * 1274126177)); h = unchecked((h ^ (h >> 13)) * 1274126177u); h ^= h >> 16; return (h & 0xffffff) / 16777216f; }
    static float N3(Vector3 p)
    {
        int X = (int)MathF.Floor(p.X), Y = (int)MathF.Floor(p.Y), Z = (int)MathF.Floor(p.Z); float u = p.X - X, v = p.Y - Y, w = p.Z - Z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w);
        float L(float a, float b, float t) => a + (b - a) * t;
        return L(L(L(Hash(X, Y, Z), Hash(X + 1, Y, Z), u), L(Hash(X, Y + 1, Z), Hash(X + 1, Y + 1, Z), u), v), L(L(Hash(X, Y, Z + 1), Hash(X + 1, Y, Z + 1), u), L(Hash(X, Y + 1, Z + 1), Hash(X + 1, Y + 1, Z + 1), u), v), w);
    }
    static float Puffs(Vector3 p) => Math.Min(MathF.Abs(2 * N3(p) - 1) * 1.75f, 1);

    /// <summary>How thick the cloud is at a place, before it is cut off at 0: a flattened ball with cauliflower bulges on it.</summary>
    static float Thick(Vector3 p, (Vector3 at, Vector3 radii)[] balls, float coarse)
    {
        float r = 9; foreach (var (at, radii) in balls) { var q = (p - at) / radii; r = Math.Min(r, new Vector3(q.X, q.Y > 0 ? q.Y : q.Y * 0.6f, q.Z).Length()); }
        if (r > 1.6f) return -1.2f;
        p *= coarse; var w = p * 0.15f + 0.5f * new Vector3(N3(p * 0.21f), N3(p * 0.21f + Vector3.One * 3), N3(p * 0.21f + Vector3.One * 7));
        float n = N3(w * 0.8f + Vector3.One * 11) * 0.34f + Puffs(w * 1.35f) * 0.30f + Puffs(w * 2.9f + Vector3.One * 4) * 0.19f + Puffs(w * 6 + Vector3.One * 9) * 0.10f + Puffs(w * 12.3f + Vector3.One * 2) * 0.05f;
        return 0.92f - r + (n - 0.50f) * 1.75f;
    }
}
