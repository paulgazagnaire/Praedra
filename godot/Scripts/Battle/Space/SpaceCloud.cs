using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// One cloud of the thick kind, the one that hides ships (check L3): it stands up out of the gas sheet, billowing, with a bright sunny edge. Its shape and how much
/// sunlight reaches every spot in it are worked out once, at the start; the sun never moves in a battle. The picture then only walks through the finished block.
/// </summary>
public partial class SpaceCloud : MeshInstance3D
{
    const int Nx = 160, Ny = 54, Nz = 120;
    readonly ShaderMaterial _mat;

    /// <summary>What it covers: x, z and the two radii (units).</summary>
    public Vector4 Over { get; }

    /// <summary>The finished block: how thick the cloud is at every spot and how much sun gets there; its middle and half its size (units), the height of the cloud's own middle.</summary>
    public sealed record Block(ImageTexture3D Fog, Vector3 At, Vector3 Half, float Foot, float Hard, Vector4 Over, Vector3? Colour);

    /// <summary>The cloud of a place, worked out.</summary>
    public static Block Make(CloudLook l) { const float U = SpaceLook.Unit; float foot = SpaceLook.GasY / U + 0.6f; /* where its middle stands */ return Make(l.Rounds.Select(r => (new Vector3(r.X / U, foot, r.Z / U), new Vector3(r.R / U, l.High / U, r.R / U))).ToArray(), l.Coarse, l.Hard) with { Colour = l.Colour }; }

    /// <summary>balls: middles and radii in units, running into one another; they stand at the same height; coarse: 0.62 for the big one of the wide picture.</summary>
    public static Block Make((Vector3 at, Vector3 radii)[] balls, float coarse, float hard)
    {
        Vector3 low = balls[0].at - balls[0].radii, high = balls[0].at + balls[0].radii; foreach (var (a, r) in balls) { low = low.Min(a - r); high = high.Max(a + r); }
        const float Room = 7, Under = 6.5f; float foot = balls[0].at.Y; // it reaches this far out round its circles and down into the gas; what lies deeper is never seen
        var over = new Vector4((low.X + high.X) / 2, (low.Z + high.Z) / 2, (high.X - low.X) / 2, (high.Z - low.Z) / 2); low = new Vector3(low.X - Room, foot - Under, low.Z - Room); high = new Vector3(high.X + Room, high.Y + Room * 0.6f, high.Z + Room);
        Vector3 at = (low + high) / 2, q = (high - low) / 2; var den = new float[Nx * Ny * Nz];
        Parallel.For(0, Nz, z => { for (int y = 0; y < Ny; y++) for (int x = 0; x < Nx; x++) den[(z * Ny + y) * Nx + x] = Thick(at + new Vector3((x + 0.5f) / Nx * 2 - 1, (y + 0.5f) / Ny * 2 - 1, (z + 0.5f) / Nz * 2 - 1) * q, balls, coarse); });
        float Read(Vector3 p)
        {
            var u = ((p - at) / q + Vector3.One) * 0.5f; int x = (int)(u.X * Nx), y = (int)(u.Y * Ny), z = (int)(u.Z * Nz);
            return u.X < 0 || u.Y < 0 || u.Z < 0 || x >= Nx || y >= Ny || z >= Nz ? 0 : Math.Clamp(den[(z * Ny + y) * Nx + x] * hard, 0, 1);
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
        var fog = new ImageTexture3D(); fog.Create(Image.Format.Rg8, Nx, Ny, Nz, false, slices); return new Block(fog, at, q, foot, hard, over, null);
    }

    /// <summary>One cloud of this battle.</summary>
    public SpaceCloud(Block b)
    {
        _mat = new ShaderMaterial { Shader = SpaceLook.Shader("space_cloud"), RenderPriority = 1 }; Over = b.Over; if (b.Colour is Vector3 own) _mat.SetShaderParameter("cloud_colour", own);
        _mat.SetShaderParameter("block", b.Fog); _mat.SetShaderParameter("noise", SpaceLook.Noise); _mat.SetShaderParameter("at", b.At); _mat.SetShaderParameter("half_size", b.Half); _mat.SetShaderParameter("foot", b.Foot); _mat.SetShaderParameter("hard", b.Hard);
        Mesh = new BoxMesh { Size = b.Half * 2 * SpaceLook.Unit, Material = _mat }; Position = b.At * SpaceLook.Unit; CastShadow = ShadowCastingSetting.Off;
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

    /// <summary>Every layer of the noise lies at an angle of its own. On one lattice the bulges line up in rows, and from above the cloud looks like a box.</summary>
    static readonly Basis[] Turned = Enumerable.Range(0, 7).Select(i => new Basis(new Vector3(SpaceLook.Hash(i, 1, 640) - 0.5f, 0.8f, SpaceLook.Hash(i, 2, 640) - 0.5f).Normalized(), 0.4f + i * 2.4f) * new Basis(Vector3.Right, 0.5f + i * 1.3f)).ToArray();

    const float Rim = 4.9f; // how wide the cloud's rounded edge is; its bulges reach a third of that over its circles and as far into them (units)

    /// <summary>How thick the cloud is at a place, before it is cut off at 0: a body as wide as its circles, flat below and domed above, with cauliflower bulges on it. The bulges move its edge by no more than about 100 m, so that a player sees whether a ship is hidden.</summary>
    static float Thick(Vector3 p, (Vector3 at, Vector3 radii)[] balls, float coarse)
    {
        float sum = 0, mid = 9; foreach (var (at, radii) in balls) { float u = new Vector2((p.X - at.X) / radii.X, (p.Z - at.Z) / radii.Z).Length(); mid = Math.Min(mid, u); sum += MathF.Exp((1 - u) * Math.Min(radii.X, radii.Z)); }
        float outside = -MathF.Log(sum + 1e-30f), edge = Math.Max(0, 1 + outside / Rim), y = (p.Y - balls[0].at.Y) / balls[0].radii.Y; if (y < 0) y *= 0.6f;
        float r = MathF.Sqrt(edge * edge + 0.12f * mid * mid + y * y); if (r > 1.9f) return -1.2f;
        p *= coarse * 0.15f; Vector3 T(int i) => Turned[i] * p; var w = 0.5f * new Vector3(N3(T(0) * 1.4f), N3(T(1) * 1.4f + Vector3.One * 3), N3(T(2) * 1.4f + Vector3.One * 7)); p += w;
        float k = Math.Min(edge, 1); float W(float inside, float rim) => inside + (rim - inside) * k; // large round domes on the body, smaller bulges round its edge: the same bulges on the body would stand up like fingers
        float n = N3(T(0) * 0.8f + Vector3.One * 11) * W(0.34f, 0.18f) + Puffs(T(3) * 1.5f) * W(0.30f, 0.24f) + Puffs(T(4) * 3.4f + Vector3.One * 4) * W(0.13f, 0.34f) + Puffs(T(5) * 7 + Vector3.One * 9) * W(0.06f, 0.18f) + Puffs(T(6) * 12.3f + Vector3.One * 2) * W(0.03f, 0.05f) + W(0.06f, 0);
        float bulge = (n - 0.50f) * 1.75f; return 1.14f - r + W(bulge, Math.Clamp(bulge, -0.34f, 0.42f));
    }
}
