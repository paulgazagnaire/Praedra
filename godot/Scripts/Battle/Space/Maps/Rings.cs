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
    public override SunLook Sun => new() { From = 236, Up = 19, Colour = new(1.0f, 0.955f, 0.88f), Strength = 1.05f, Above = new(0.080f, 0.082f, 0.105f), Below = new(0.115f, 0.092f, 0.078f) };
    public override GasLook Gas => null;

    // the giant, in kilometres: where it stands, how large it is; the ring lies in one plane with its middle
    static readonly float Side = Mathf.DegToRad(-9), Down = Mathf.DegToRad(27); const float Far = 92, Wide = 31.5f;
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
        sky.Far = SpaceSky.Plain(new Vector3(0.008f, 0.008f, 0.016f), new Vector3(0.024f, 0.014f, 0.018f), 21, 1.2f).Far; sky.Stars = new StarsLook { Bright = 1.4f, Many = 18000 };
    }

    // ---------------------------------------------------------------- the ring

    const float From = 44, Till = 116;
    /// <summary>The ring from the giant outward: red how much there is, green how light, blue how warm, alpha how clumped.</summary>
    static ImageTexture Bands()
    {
        const int N = 4096; var d = new byte[N * 4];
        float Line(float r, float each, int seed) { float x = r / each; int i = (int)MathF.Floor(x); float f = x - i; f = f * f * (3 - 2 * f); return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed), SpaceForm.Hash(i + 1, 0, 0, seed), f); }
        float S(float a, float b, float v) => SpaceForm.Soft(a, b, v);
        for (int i = 0; i < N; i++)
        {
            float r = From + (Till - From) * (i + 0.5f) / N, broad = Line(r, 2.3f, 1), mid = Line(r, 0.62f, 2), fine = Line(r, 0.17f, 3), hair = Line(r, 0.052f, 4), all = 0.30f * broad + 0.30f * mid + 0.24f * fine + 0.16f * hair, much, light = all, clump = 0.25f, warm = 0.15f + 0.7f * Line(r, 3.7f, 7) + 0.3f * (fine - 0.5f);
            if (r > 93.3f) { much = 0.12f * MathF.Exp(-(r - 93.3f) / 1.1f) * S(0.35f, 0.75f, mid * 0.5f + fine * 0.5f) + S(115.5f, 97, r) * (0.012f + 0.21f * S(0.42f, 0.74f, 0.45f * broad + 0.35f * mid + 0.2f * fine)); clump = 0.55f; light = 0.06f + 0.55f * all; warm = 0.0f; } // a thin cool veil of dust outside the shore
            else if (r > 90.75f) { float shore = S(90.70f, 90.95f, r) * S(93.4f, 92.9f, r); much = shore * (0.20f + 0.45f * all); clump = 0.9f; light = 0.2f + 0.8f * all; } // the river
            else if (r > 89.65f) much = 0.35f; // the moon's gap is cut out in the shader
            else if (r > 83.2f) { much = 0.75f + 0.85f * S(0.25f, 0.55f, all); float thin(float at, float half) => S(half, half * 0.55f, MathF.Abs(r - at)); much *= 1 - 0.95f * Math.Max(thin(86.1f, 0.16f), Math.Max(thin(84.4f, 0.06f), thin(88.3f, 0.05f))); light = S(0.30f, 0.70f, 0.42f * mid + 0.34f * fine + 0.24f * hair) * (0.55f + 0.75f * broad); }
            else if (r > 81.7f) { much = 0.02f + 0.50f * S(0.09f, 0.03f, MathF.Abs(r - 82.3f)); light = 0.8f; } // the great division, with one thin ring in it
            else if (r > 62) { much = 0.05f + 0.34f * S(0.42f, 0.78f, 0.25f * broad + 0.35f * mid + 0.4f * fine); light = 0.25f + 0.6f * all; }
            else much = 0.09f * S(47, 60, r) * S(0.40f, 0.8f, 0.5f * mid + 0.5f * fine);
            d[i * 4] = B(much / 1.6f); d[i * 4 + 1] = B(light); d[i * 4 + 2] = B(warm); d[i * 4 + 3] = B(clump);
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

    static readonly BodyLook Stone = BodyLook.Of(BodyStuff.Rubble) with { Dark = new(0.080f, 0.070f, 0.070f), Pale = new(0.230f, 0.198f, 0.172f), Dust = new(0.26f, 0.23f, 0.20f), Dusty = 0.5f, Bump = 0.9f, Tile = 330 }, Hard = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.052f, 0.047f, 0.050f), Pale = new(0.185f, 0.160f, 0.150f), Dust = new(0.26f, 0.23f, 0.20f), Dusty = 0.45f }, Old = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.042f, 0.037f, 0.041f), Pale = new(0.165f, 0.142f, 0.133f), Dust = new(0.235f, 0.205f, 0.180f), Dusty = 0.75f, Bump = 1.25f, Tile = 760 };
    /// <summary>The middle of the river at so many metres along it.</summary>
    static Vector3 River(float s, float off) { float sag = s * s / (2 * Far * 1000); return Along * s + new Vector3(Along.Z, 0, -Along.X) * (sag - off); }

    // two fords, so many metres along the river
    const float West = -3150, East = 1900, Ford = 600;
    static bool Open(float s, float room) => MathF.Abs(s - West) < Ford + room || MathF.Abs(s - East) < Ford + room;

    public override IEnumerable<SpaceBody> Bodies()
    {
        SpaceForm moon = null; var few = new SpaceForm[8]; System.Threading.Tasks.Parallel.For(0, 9, i => { if (i == 8) moon = RingForms.Shepherd(2, 72); else few[i] = i switch { 0 => SpaceForms.Rubble(50, 20, new Vector3(1.35f, 0.6f, 0.8f)), 3 => SpaceForms.Metal(53, 18, new Vector3(1.2f, 0.7f, 0.8f)), 5 => IceForms.Berg(55, 18, new Vector3(1.4f, 0.55f, 0.7f)), _ => SpaceForms.Rock(50 + i, 17, new Vector3(1.05f + 0.35f * MathF.Sin(i * 2.4f), 0.62f + 0.18f * MathF.Cos(i * 1.7f), 0.85f), 0.8f) }; });
        yield return new SpaceBody(moon, BodyStuff.Stone, Moon, MoonSize, new Vector3(0.10f, 0.4f, -0.08f)) { Kind = "large", Look = Old };
        // stones from side to side, thick in the middle of the river, and two fords without any
        var r = SpaceLook.Rng(2027); var taken = new List<(Vector2 At, float R)> { (new(Moon.X, Moon.Z), MoonSize * 1.15f) }; int k = 0;
        foreach (var (many, low, high, room) in new[] { (11, 200f, 330f, 330f), (22, 95f, 170f, 210f), (36, 36f, 75f, 160f) })
            for (int i = 0; i < many; i++) for (int tries = 0; tries < 600; tries++)
            {
                float s = (float)(r() * 2 - 1) * 7100, off = (float)(r() + r() - 1) * 1150, size = Mathf.Lerp(low, high, (float)Math.Pow(r(), 1.5)); if (Open(s, size)) continue; var p = River(s, off); var q = new Vector2(p.X, p.Z);
                if (q.Length() > 7200 || taken.Any(t => (t.At - q).Length() < t.R + size + room)) continue; taken.Add((q, size)); int f = (k * 3 + i) % 8; bool pale = f is 0 or 3 or 5;
                yield return new SpaceBody(few[f], pale ? BodyStuff.Rubble : BodyStuff.Stone, new Vector3(p.X, -0.1f * size, p.Z), size, new Vector3(k * 1.1f, k * 2.3f, k * 0.8f)) { Kind = size > 180 ? "medium" : "small", Look = pale ? Stone : Hard }; k++; break;
            }
    }

    public override IEnumerable<StrewnLook> Strewn()
    {
        BodyLook Dim(BodyLook l, float by) => l with { Dark = l.Dark * by, Pale = l.Pale * by, Dust = l.Dust * by }; var drift = -Along * 6; SpaceForm a = SpaceForms.Rubble(61, 4.5f), b = SpaceForms.Rock(62, 4, null, 0.8f), c = SpaceForms.Rock(63, 1.8f), d = SpaceForms.Rock(64, 1.8f);
        (Vector3, float) In(Func<double> r, float deep, float low, float high, float spread) { float s, off; do { s = (float)(r() * 2 - 1) * 17000 + 1500; off = (float)(r() + r() + r() - 1.5) / 1.5f * spread; } while (Open(s, 0) && r() < 0.88); var p = River(s, off); float size = low + (high - low) * (float)Math.Pow(r(), 3.4); return (new Vector3(p.X, -deep - size * 0.8f - (float)(r() * r()) * 260, p.Z), size); }
        yield return new StrewnLook(a, BodyStuff.Rubble, StrewnLook.Strew(300, 71, r => In(r, 100, 20, 110, 1500))) { Look = Dim(Stone, 0.6f), Drift = drift, Haze = (900, 9000) };
        yield return new StrewnLook(b, BodyStuff.Stone, StrewnLook.Strew(420, 72, r => In(r, 100, 16, 95, 1600))) { Look = Dim(Hard, 0.7f), Drift = drift, Haze = (900, 9000) };
        yield return new StrewnLook(c, BodyStuff.Rubble, StrewnLook.Strew(3000, 73, r => In(r, 60, 4, 22, 1900))) { Look = Dim(Stone, 0.8f), Drift = drift, Haze = (900, 9000) };
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(1400, 74, r => { var (p, size) = In(r, 0, 3, 14, 1800); return (p with { Y = (float)(r() * 2 - 1) * 60 }, size); })) { Look = Stone, Drift = drift, Haze = (900, 9000) };
        // farther out: single stones in the slope of the ring and in the veil south of the river
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(1500, 75, r => { float s = (float)(r() * 2 - 1) * 16000, off = -(float)(r() * 13000) - 1500; var p = River(s, off); return (new Vector3(p.X, -170 - 500 * (float)(r() * r()), p.Z), 5 + 45 * (float)Math.Pow(r(), 6)); })) { Look = Dim(Hard, 0.8f), Drift = drift, Haze = (900, 9000) };
    }
}
