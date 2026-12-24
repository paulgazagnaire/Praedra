using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>At the outer shore of a pale giant's ring: a river of stones from side to side, two fords, and the small moon that keeps the shore clean.</summary>
public sealed class Rings : SpaceMap
{
    public override string Id => "rings";
    public override string Title => "The Rings";
    public override string Words => "A river of stones lies between the fleets. Small ships slip through anywhere, big ones need one of the two fords.";
    public override SunLook Sun => new() { From = 236, Up = 19, Colour = new(1.0f, 0.955f, 0.88f), Strength = 1.15f, Above = new(0.080f, 0.082f, 0.105f), Below = new(0.115f, 0.092f, 0.078f) };
    public override GasLook Gas => null;

    // the giant, in kilometres: where it stands, how large it is; the ring lies in one plane with its middle
    static readonly float Side = Mathf.DegToRad(-9), Down = Mathf.DegToRad(27); const float Far = 92, Wide = 40;
    static readonly Vector3 To = new(Mathf.Sin(Side) * Mathf.Cos(Down), -Mathf.Sin(Down), -Mathf.Cos(Side) * Mathf.Cos(Down)), Along = new(Mathf.Cos(Side), 0, Mathf.Sin(Side));
    static readonly Vector3 Moon = new(5750, -60, -650); const float MoonSize = 1250;

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            At = To * Far * 1000, Radius = Wide * 1000, Kind = PlanetKind.Gas, Seed = 31, Belts = 13, Stirred = 0.75f, Storms = 3, Clouds = 0, Lean = -9, Bright = 1.05f, AirWide = 0.8f,
            Colours = [Ink.Of("#8d6f6a"), Ink.Of("#b8977f"), Ink.Of("#d9c3a4"), Ink.Of("#efe2c9"), Ink.Of("#c98f86")], Air = Ink.Of("#f0cdb8"), Dusk = Ink.Of("#a4554c"),
        });
        sky.Add(new SpaceMoon { At = new Vector3(-26000, -70000, 46000), Radius = 4200, Seed = 12, Colours = [Ink.Of("#4a4650"), Ink.Of("#8a8288"), Ink.Of("#c2b6ae")] });
        sky.Far = SpaceSky.Plain(new Vector3(0.007f, 0.006f, 0.011f), new Vector3(0.020f, 0.012f, 0.014f), 21).Far;
    }

    // ---------------------------------------------------------------- the ring

    const float From = 44, Till = 98;
    /// <summary>The ring from the giant outward: red how much there is, green how light, blue how warm, alpha how clumped.</summary>
    static ImageTexture Bands()
    {
        const int N = 4096; var d = new byte[N * 4];
        float Line(float r, float each, int seed) { float x = r / each; int i = (int)MathF.Floor(x); float f = x - i; f = f * f * (3 - 2 * f); return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed), SpaceForm.Hash(i + 1, 0, 0, seed), f); }
        float S(float a, float b, float v) => SpaceForm.Soft(a, b, v);
        for (int i = 0; i < N; i++)
        {
            float r = From + (Till - From) * (i + 0.5f) / N, broad = Line(r, 2.3f, 1), mid = Line(r, 0.62f, 2), fine = Line(r, 0.17f, 3), hair = Line(r, 0.052f, 4), all = 0.30f * broad + 0.30f * mid + 0.24f * fine + 0.16f * hair, much, light = all, clump = 0.25f;
            if (r > 93.3f) much = 0.10f * MathF.Exp(-(r - 93.3f) / 1.1f) * S(0.35f, 0.75f, mid * 0.5f + fine * 0.5f) + 0.02f * S(97.5f, 93, r); // what strays outside the shore
            else if (r > 90.75f) { float shore = S(90.70f, 90.95f, r) * S(93.4f, 92.9f, r); much = shore * (0.20f + 0.45f * all); clump = 0.9f; light = 0.2f + 0.8f * all; } // the river
            else if (r > 89.65f) much = 0.35f; // the moon's gap is cut out in the shader
            else if (r > 78.4f) { much = 0.30f + 1.25f * S(0.30f, 0.70f, all); much *= 1 - 0.85f * S(0.10f, 0.0f, MathF.Abs(r - 86.1f)) - 0.7f * S(0.05f, 0, MathF.Abs(r - 82.7f)); light = 0.05f + 1.15f * S(0.25f, 0.75f, all); }
            else if (r > 76.6f) much = 0.02f + 0.18f * S(0.10f, 0.03f, MathF.Abs(r - 77.3f)); // the great division, with one thin ring in it
            else if (r > 62) { much = 0.05f + 0.34f * S(0.42f, 0.78f, 0.25f * broad + 0.35f * mid + 0.4f * fine); light = 0.25f + 0.6f * all; }
            else much = 0.09f * S(47, 60, r) * S(0.40f, 0.8f, 0.5f * mid + 0.5f * fine);
            d[i * 4] = B(much / 1.6f); d[i * 4 + 1] = B(light); d[i * 4 + 2] = B(0.15f + 0.7f * Line(r, 3.7f, 7) + 0.3f * (fine - 0.5f)); d[i * 4 + 3] = B(clump);
        }
        var im = Image.CreateFromData(N, 1, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
        static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255);
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_sheet"), RenderPriority = -70 }; const float Turned = 31; float a = Mathf.DegToRad(Turned);
        m.SetShaderParameter("bands", Bands()); m.SetShaderParameter("bands_from", new Vector2(From, Till)); m.SetShaderParameter("giant", To * Far); m.SetShaderParameter("giant_wide", Wide); m.SetShaderParameter("along", Along); m.SetShaderParameter("moon", new Vector4(Moon.X, 0, Moon.Z, MoonSize) / 1000);
        m.SetShaderParameter("falls", -To * Mathf.Cos(a) + Along * Mathf.Sin(a)); seen.Dress(m);
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(240000, 240000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = m, Position = new Vector3(0, -160, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
    }

    // ---------------------------------------------------------------- the river

    static readonly BodyLook Stone = BodyLook.Of(BodyStuff.Rubble) with { Dark = new(0.125f, 0.112f, 0.108f), Pale = new(0.38f, 0.335f, 0.285f), Dust = new(0.40f, 0.36f, 0.31f), Dusty = 0.6f }, Hard = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.075f, 0.068f, 0.070f), Pale = new(0.24f, 0.21f, 0.195f), Dust = new(0.34f, 0.30f, 0.26f), Dusty = 0.55f };
    /// <summary>The middle of the river at so many metres along it.</summary>
    static Vector3 River(float s, float off) { float sag = s * s / (2 * Far * 1000); return Along * s + new Vector3(Along.Z, 0, -Along.X) * (sag - off); }

    public override IEnumerable<SpaceBody> Bodies()
    {
        SpaceForm moon = null; var few = new SpaceForm[7]; System.Threading.Tasks.Parallel.For(0, 8, i => { if (i == 7) moon = RingForms.Shepherd(2, 72); else few[i] = i % 2 == 0 ? SpaceForms.Rubble(50 + i, 22, new Vector3(1.2f, 0.7f, 0.9f)) : SpaceForms.Rock(50 + i, 22); });
        yield return new SpaceBody(moon, BodyStuff.Rubble, Moon, MoonSize, new Vector3(0.10f, 0.4f, -0.08f)) { Kind = "large", Look = Stone };
        // stones from side to side, thick in the middle of the river, and two fords without any
        var r = SpaceLook.Rng(2027); var taken = new List<(Vector2 At, float R)> { (new(Moon.X, Moon.Z), MoonSize * 1.15f) }; int k = 0;
        foreach (var (many, low, high, room) in new[] { (12, 210f, 300f, 330f), (24, 110f, 190f, 210f), (34, 50f, 95f, 170f) })
            for (int i = 0; i < many; i++) for (int tries = 0; tries < 600; tries++)
            {
                float s = (float)(r() * 2 - 1) * 7100, off = (float)(r() + r() - 1) * 1150, size = Mathf.Lerp(low, high, (float)r()); if (MathF.Abs(s + 3150) < 600 + size || MathF.Abs(s - 1900) < 600 + size) continue; var p = River(s, off); var q = new Vector2(p.X, p.Z);
                if (q.Length() > 7200 || taken.Any(t => (t.At - q).Length() < t.R + size + room)) continue; taken.Add((q, size)); int f = (k * 3 + i) % 7;
                yield return new SpaceBody(few[f], f % 2 == 0 ? BodyStuff.Rubble : BodyStuff.Stone, new Vector3(p.X, -0.1f * size, p.Z), size, new Vector3(k * 1.1f, k * 2.3f, k * 0.8f)) { Kind = size > 200 ? "medium" : "small", Look = f % 2 == 0 ? Stone : Hard }; k++; break;
            }
    }

    public override IEnumerable<StrewnLook> Strewn()
    {
        BodyLook Dim(BodyLook l, float by) => l with { Dark = l.Dark * by, Pale = l.Pale * by, Dust = l.Dust * by }; var drift = -Along * 6; SpaceForm a = SpaceForms.Rubble(61, 7), b = SpaceForms.Rock(62, 7), c = SpaceForms.Rock(63, 3.4f), d = SpaceForms.Rock(64, 3.4f);
        (Vector3, float) In(Func<double> r, float deep, float low, float high, float spread) { float s = (float)(r() * 2 - 1) * 17000 + 1500, off = (float)(r() + r() + r() - 1.5) / 1.5f * spread; var p = River(s, off); float size = low + (high - low) * (float)Math.Pow(r(), 3); return (new Vector3(p.X, -deep - size * 0.8f - (float)(r() * r()) * 260, p.Z), size); }
        yield return new StrewnLook(a, BodyStuff.Rubble, StrewnLook.Strew(420, 71, r => In(r, 100, 22, 120, 1500))) { Look = Dim(Stone, 0.55f), Drift = drift, Haze = (900, 9000) };
        yield return new StrewnLook(b, BodyStuff.Stone, StrewnLook.Strew(420, 72, r => In(r, 100, 18, 100, 1600))) { Look = Dim(Hard, 0.6f), Drift = drift, Haze = (900, 9000) };
        yield return new StrewnLook(c, BodyStuff.Rubble, StrewnLook.Strew(2600, 73, r => In(r, 60, 5, 26, 1900))) { Look = Dim(Stone, 0.7f), Drift = drift, Haze = (900, 9000) };
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(1500, 74, r => { var (p, size) = In(r, 0, 3, 16, 1800); return (p with { Y = (float)(r() * 2 - 1) * 60 }, size); })) { Look = Stone, Drift = drift, Haze = (900, 9000) };
    }
}
