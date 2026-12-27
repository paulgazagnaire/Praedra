using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// One sheet of thin cloud or dust far under a battle, between the ships and the world below (order 160: the eye belongs to the ships). Deep: metres under the ships. Ways: its streams, all along one wind; how far each lies across it from the
/// middle of the field and half how wide it is, in kilometres, and how much of it there is (0 to 1).
/// </summary>
public sealed record StreamLook(float Deep, params (float Across, float Wide, float Much)[] Ways)
{
    public int Seed { get; init; }
    /// <summary>Its light in the sun and in its own shade (light, not picture colours), how much its heart may hide of what lies under it, and how fast the wind drives it (metres a second).</summary>
    public Vector3 Lit { get; init; } = new(0.090f, 0.143f, 0.245f); public Vector3 Shade { get; init; } = new(0.0040f, 0.0080f, 0.0180f); public float Most { get; init; } = 0.8f; public float Pace { get; init; } = 8;
    /// <summary>How far beside it its shadow falls, in kilometres.</summary>
    public float Shadow { get; init; } = 1.6f;
    /// <summary>Where the middle of the sheet lies, in kilometres east and south of the field's middle, as the player sees the place: whoever looks down aslant sees the ground far to the north of the ships.</summary>
    public Vector2 At { get; init; }
    /// <summary>How far it bows aside, in kilometres, 50 km before and behind its middle (0: straight along the wind), and how much of it holes and rents take away (0: a whole stream, 1: they go right through).</summary>
    public float Bow { get; init; } public float Holes { get; init; }
    /// <summary>Where it begins, in kilometres down the wind from its middle; it comes up torn, over some eight of them. Null: it runs in from the sheet's edge.</summary>
    public float? Begins { get; init; }
}

/// <summary>
/// Long soft streams of thin cloud that cross the whole picture along one wind, each at its own height, with wide clear gaps: the world stays to be seen, only it is no longer the main thing. They lie at a real place in the small picture of
/// what is behind the battle (<see cref="SpaceBehind"/>): whatever is built down there runs into them and comes out sharp, and they move against each other when the camera does. No outline anywhere: a stream thins out over a third of its width.
/// </summary>
public static class SpaceStreams
{
    const int N = 1536, M = 768; const float Long = 210, Broad = 130; // the sheet, in points and kilometres

    /// <summary>wind: which way they run (east, south), sun: where the light comes from (east, south), both as the player sees the place.</summary>
    public static void Under(Node3D root, SpaceSeen seen, Vector2 wind, Vector2 sun, params (StreamLook Look, ImageTexture Map)[] sheets) => Hang(root, seen, wind, sun, -87, sheets);
    /// <summary>The same behind every planet and moon of the place, right before its far sky: a sheet passes under a planet's edge and comes out on the other side.</summary>
    public static void Behind(Node3D root, SpaceSeen seen, Vector2 wind, Vector2 sun, params (StreamLook Look, ImageTexture Map)[] sheets) => Hang(root, seen, wind, sun, -99, sheets);
    static void Hang(Node3D root, SpaceSeen seen, Vector2 wind, Vector2 sun, int order, (StreamLook Look, ImageTexture Map)[] sheets)
    {
        wind = wind.Normalized(); var turn = seen.Sky * new Basis(Vector3.Up, -MathF.Atan2(wind.Y, wind.X)); var way = new Vector2(sun.Dot(wind), sun.Dot(new Vector2(-wind.Y, wind.X))).Normalized(); Array.Sort(sheets, (a, b) => b.Look.Deep.CompareTo(a.Look.Deep));
        foreach (var (l, map) in sheets)
        {
            var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_streams"), RenderPriority = order++ }); m.Put("stream_map", map); m.Put("grain", SpaceLook.Noise); m.Put("lit", l.Lit); m.Put("shade", l.Shade); m.Put("most", l.Most); m.Put("pace", l.Pace / 1000); m.Put("seed", l.Seed * 0.37f); m.Put("size", new Vector2(Long, Broad)); m.Put("from", way * l.Shadow);
            root.AddChild(seen.Behind(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(Long, Broad) * 1000, SubdivideWidth = 40, SubdivideDepth = 24 }, Transform = new Transform3D(turn, seen.Sky * new Vector3(l.At.X * 1000, -l.Deep, l.At.Y * 1000)), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true }));
        }
    }

    /// <summary>Paints a sheet, once, while the battle loads. r: how much there is, g: how much of the sun reaches it through the rest of the stream, less in the lanes of dust that lie in it.</summary>
    public static ImageTexture Paint(StreamLook l, Vector2 wind, Vector2 sun)
    {
        wind = wind.Normalized(); var side = new Vector2(-wind.Y, wind.X); var way = new Vector2(sun.Dot(wind), sun.Dot(side)).Normalized(); var much = new float[N * M]; var lanes = new float[N * M]; var bytes = new byte[N * M * 2]; float z = l.Seed * 11.7f, one = Long / N, high = Broad / M;
        static float Cloud(float x, float y, float z, int layers) => SpaceNoise.Cloud(new Vector3(x, y, z), layers);
        Parallel.For(0, M, j =>
        {
            for (int i = 0; i < N; i++)
            {
                float x = (i + 0.5f) * one - Long / 2, y = (j + 0.5f) * high - Broad / 2, bent = 22 * (Cloud(x * 0.013f, 0.3f, z, 2) - Cloud(0, 0.3f, z, 2)) + l.Bow * x * x / 2500, all = 0, dark = 0;
                foreach (var (across, wide, some) in l.Ways)
                {
                    float w = wide * (0.45f + 1.1f * Cloud(x * 0.026f, across, z + 3, 2)), q = (y - across - bent - 7 * (Cloud(x * 0.021f, across * 3, z + 1, 2) - 0.5f)) / w; if (Math.Abs(q) > 2.8f) continue; // it swells and thins, here and there it tears
                    q += 1.9f * (Cloud(x * 0.075f, y * 0.15f, z + 7, 4) - 0.5f); float here = some * SpaceNoise.Step(0.36f, 0.56f, Cloud(x * 0.030f, across + 5, z + 9, 2)), body = MathF.Exp(-1.15f * q * q) * here; if (body < 0.02f) continue;
                    float wisps = Math.Clamp(0.55f + 2.9f * (Cloud(x * 0.16f, y * 0.36f, z + 13, 6) - 0.5f), 0, 1.5f), lane = SpaceNoise.Ridge(new Vector3(x * 0.055f, y * 0.24f, z + 17), 4); all += body * (0.15f + 1.35f * wisps); dark = Math.Max(dark, body * SpaceNoise.Step(0.52f, 0.80f, lane));
                }
                if (l.Holes > 0 && all > 0) all *= 1 - l.Holes * SpaceNoise.Step(0.49f, 0.60f, Cloud(x * 0.13f + 0.09f * y, y * 0.20f, z + 23, 5));
                if (l.Begins is { } first && all > 0) all *= SpaceNoise.Step(first, first + 8, x + 9 * (Cloud(x * 0.08f, y * 0.22f, z + 29, 4) - 0.5f));
                float rim = SpaceNoise.Step(1, 0.35f, new Vector2(x / Long, y / Broad).Length() * 2); much[j * N + i] = SpaceNoise.Step(0, 1.25f, all) * rim; lanes[j * N + i] = 1 - 0.75f * dark;
            }
        });
        Parallel.For(0, M, j =>
        {
            for (int i = 0; i < N; i++)
            {
                float d = much[j * N + i], before = 0; if (d > 0.004f) for (int s = 1; s <= 7; s++) { float far = 0.42f * s * (1 + 0.22f * s); int a = Math.Clamp((int)(i + way.X * far / one), 0, N - 1), b = Math.Clamp((int)(j + way.Y * far / high), 0, M - 1); before += much[b * N + a]; }
                bytes[(j * N + i) * 2] = (byte)(d * 255 + 0.5f); bytes[(j * N + i) * 2 + 1] = (byte)(255 * lanes[j * N + i] * MathF.Exp(-0.55f * before) + 0.5f);
            }
        });
        var im = Image.CreateFromData(N, M, false, Image.Format.Rg8, bytes); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
    }
}
