using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Fine dust between the ships, each grain with a brightness of its own, and a few flecks far over them that slide past faster than everything else (order 72 C, layer 8; order 66 point 1). One mesh, one draw. Nothing in it is wider than 14 m at the height of the ships.</summary>
public partial class SpaceDust : MeshInstance3D
{
    /// <param name="radius">The field's radius in metres.</param>
    /// <param name="much">How much of it: 1 is about eight grains on a square kilometre, as in the target pictures.</param>
    public SpaceDust(Material mat, float radius, float much, int seed = 3)
    {
        var r = SpaceLook.Rng(seed * 613 + 5); float reach = radius * 1.25f; int grains = (int)(8 * much * Mathf.Pi * reach * reach / 1e6f), flecks = (int)(0.32f * MathF.Min(much, 1.5f) * Mathf.Pi * radius * radius / 1e6f), n = grains + flecks; if (n == 0) return;
        var v = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var c = new float[n * 16]; var ix = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            bool fleck = i >= grains; double a = r() * Math.Tau, d = (fleck ? radius : reach) * Math.Sqrt(r()), high = r(), light = r(), size = r(); var at = new Vector3((float)(d * Math.Cos(a)), fleck ? 350 + 2600 * (float)high : -110 + 190 * (float)high, (float)(d * Math.Sin(a)));
            float bright = fleck ? 0.030f + 0.075f * (float)light : 0.05f + 0.75f * MathF.Pow((float)light, 3.2f), points = fleck ? 0 : light > 0.90 ? 2 : 1;
            for (int q = 0; q < 4; q++) { v[i * 4 + q] = at; uv[i * 4 + q] = new Vector2(q & 1, q >> 1); int k = (i * 4 + q) * 4; c[k] = bright; c[k + 1] = points; c[k + 2] = 9 + 22 * (float)size; c[k + 3] = i; }
            int o = i * 4; ix[i * 6] = o; ix[i * 6 + 1] = o + 1; ix[i * 6 + 2] = o + 2; ix[i * 6 + 3] = o + 1; ix[i * 6 + 4] = o + 3; ix[i * 6 + 5] = o + 2;
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.TexUV] = uv; arrays[(int)Mesh.ArrayType.Custom0] = c; arrays[(int)Mesh.ArrayType.Index] = ix;
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
        Mesh = m; MaterialOverride = mat; CastShadow = ShadowCastingSetting.Off; CustomAabb = new Aabb(new Vector3(-reach, -400, -reach), new Vector3(reach * 2, 4000, reach * 2));
    }
}
