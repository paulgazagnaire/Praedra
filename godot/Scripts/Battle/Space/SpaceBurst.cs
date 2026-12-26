using System;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Every ball of fire and every cloud of smoke with depth (space_burst.gdshader), in one draw. Filled anew every frame. Lengths in metres.</summary>
public partial class SpaceBurst : MultiMeshInstance3D
{
    const int Most = 700, Stride = 20;
    readonly float[] _buf = new float[Most * Stride]; int _n;
    public int Count => _n;

    public SpaceBurst(SunLook sun)
    {
        var mat = new ShaderMaterial { Shader = SpaceLook.Shader("space_burst"), RenderPriority = 9 }; mat.Put("billows", Billows); mat.Put("sun_dir", sun.Way); mat.Put("sun_colour", sun.Colour * sun.Strength);
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = new Vector2(2, 2), Material = mat }, InstanceCount = Most, VisibleInstanceCount = 0 };
        CustomAabb = new Aabb(new Vector3(-60000, -5000, -60000), new Vector3(120000, 10000, 120000)); CastShadow = ShadowCastingSetting.Off;
    }

    /// <summary>Everything drawn from now on is only so much there (1: all of it).</summary>
    public float Fade = 1;
    /// <summary>How much cloud lies before a spot, 0 to 1 (<see cref="SpaceClouds.Deep"/>). Clouds are drawn before the smoke: without this, the smoke of a ship inside or behind one lies on its top as a black blot.</summary>
    public Func<Vector3, float> Deep; public const float Swallowed = 0.94f; // nearly all of it: ten balls lie over one another, and a fifth of each was still a black heap
    /// <summary>When a battle gets slow (<see cref="SpacePace"/>), 0 to 1: at 1 every second puff of lasting smoke is gone and the others are thicker for it, and all are looked through more coarsely.</summary>
    public float Fewer; public float Puff(int n, float thick) => Fewer <= 0 ? thick : n % 2 != 0 ? thick * (1 - Fewer) : 1 - MathF.Pow(1 - Math.Min(thick, 0.98f), 1 + 0.8f * Fewer);
    public void Begin() { _n = 0; Fade = 1; }
    /// <summary>How finely each one is looked through: a large, fresh one in 15 steps, a small one or one that is only smoke in fewer; and when fire fills the picture, all in fewer (the budget: steps times points of the picture, at 1080 lines).
    /// camera: where it stands; tall: how many of its lengths away a thing of 1 m is one point high.</summary>
    public void End(Vector3 camera, float tall)
    {
        const float Full = 15, Least = 6; float Budget = 9e6f * (1 - 0.4f * Fewer); float all = 0; Span<float> steps = stackalloc float[_n];
        for (int i = 0; i < _n; i++)
        {
            int k = i * Stride; float points = _buf[k] * tall / Math.Max(1, camera.DistanceTo(new Vector3(_buf[k + 3], _buf[k + 7], _buf[k + 11]))), gone = _buf[k + 18], reach = Math.Clamp(1.5f - 1.35f * gone, 0.05f, 1.45f) * points;
            steps[i] = Mathf.Lerp(Least, Full, Mathf.SmoothStep(8, 90, points)) * (_buf[k + 16] > 0.05f ? 1 : 0.8f); all += steps[i] * Math.Min(MathF.PI * reach * reach, 1080 * 1920);
        }
        float less = Math.Max(Math.Clamp(0.68f - 0.065f * all / Budget, 0.42f, 0.55f), Budget / Math.Max(Budget, all)); /* the greatest blasts, close by, more than four times the budget: coarser still */ for (int i = 0; i < _n; i++) _buf[i * Stride + 17] = MathF.Floor(Math.Max(Least, steps[i] * less)) + Math.Clamp(_buf[i * Stride + 17], 0, 0.999f);
        Cost = all; Multimesh.Buffer = _buf; Multimesh.VisibleInstanceCount = _n;
    }
    /// <summary>Steps times points of the last picture, before the budget.</summary>
    public float Cost { get; private set; }

    /// <summary>r: its radius. smoke: the colour of what does not burn, in the light of the sun. thick: 1 as dense as fire, 0 nothing. heat: 1.6 white all through, 1 a white heart, 0.5 yellow in the folds, 0 smoke only.
    /// shape: 0 to 1, no two look alike. gone: 0 whole, 1 all in tatters.</summary>
    public void Ball(Vector3 at, float r, Vector3 smoke, float thick, float heat, float shape, float gone = 0, float turn = 0)
    {
        thick *= Fade; if (Deep != null && heat < 0.9f) thick *= 1 - Swallowed * Deep(at) * (1 - Math.Max(0, heat) / 0.9f); if (_n >= Most || thick <= 0.004f || r <= 0) return; int k = _n++ * Stride; var b = _buf; Array.Clear(b, k, 12);
        b[k] = r; b[k + 5] = r; b[k + 10] = r; b[k + 3] = at.X; b[k + 7] = at.Y; b[k + 11] = at.Z;
        b[k + 12] = smoke.X; b[k + 13] = smoke.Y; b[k + 14] = smoke.Z; b[k + 15] = thick; b[k + 16] = heat; b[k + 17] = shape; b[k + 18] = gone; b[k + 19] = turn;
    }

    static readonly Lazy<ImageTexture3D> _billows = new(MakeBillows);
    /// <summary>What a fire is made of, a block that repeats on every side. Red: round billows with sharp creases between them. Green: fine tatters.</summary>
    public static ImageTexture3D Billows => _billows.Value;

    static ImageTexture3D MakeBillows()
    {
        const int N = 64; var slices = new Image[N];
        static float Hash(int x, int y, int z, int s) => SpaceLook.Hash(x + z * 57, y + s * 131, z * 7 + s);
        // distance to the nearest of scattered points, one in each of n cells a side
        static float Near(Vector3 p, int n, int s)
        {
            p *= n; int xi = (int)p.X, yi = (int)p.Y, zi = (int)p.Z; float best = 9;
            for (int z = -1; z <= 1; z++) for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
            {
                int cx = Mathf.PosMod(xi + x, n), cy = Mathf.PosMod(yi + y, n), cz = Mathf.PosMod(zi + z, n);
                var q = new Vector3(xi + x + Hash(cx, cy, cz, s), yi + y + Hash(cx, cy, cz, s + 1), zi + z + Hash(cx, cy, cz, s + 2)); best = Math.Min(best, q.DistanceSquaredTo(p));
            }
            return MathF.Sqrt(best);
        }
        static float Smooth(Vector3 p, int n, int s)
        {
            p *= n; int x = (int)p.X, y = (int)p.Y, z = (int)p.Z; float u = p.X - x, v = p.Y - y, w = p.Z - z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w);
            float C(int a, int b, int c) => Hash((x + a) % n, (y + b) % n, (z + c) % n, s); static float L(float a, float b, float t) => a + (b - a) * t;
            return L(L(L(C(0, 0, 0), C(1, 0, 0), u), L(C(0, 1, 0), C(1, 1, 0), u), v), L(L(C(0, 0, 1), C(1, 0, 1), u), L(C(0, 1, 1), C(1, 1, 1), u), v), w);
        }
        Parallel.For(0, N, z =>
        {
            var d = new byte[N * N * 2];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                var p = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) / N;
                float round = 1 - (0.60f * Near(p, 4, 11) + 0.27f * Near(p, 9, 23) + 0.13f * Near(p, 18, 37)), fine = 0.42f * Smooth(p, 6, 51) + 0.27f * Smooth(p, 13, 61) + 0.19f * Smooth(p, 27, 71) + 0.12f * Hash(x, y, z, 81);
                int i = (y * N + x) * 2; d[i] = (byte)Math.Clamp(round * 255, 0, 255); d[i + 1] = (byte)Math.Clamp(((fine - 0.5f) * 1.7f + 0.5f) * 255, 0, 255);
            }
            slices[z] = Image.CreateFromData(N, N, false, Image.Format.Rg8, d);
        });
        var t = new ImageTexture3D(); t.Create(Image.Format.Rg8, N, N, N, false, new Godot.Collections.Array<Image>(slices)); return t;
    }
}
