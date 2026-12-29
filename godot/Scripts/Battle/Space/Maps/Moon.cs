using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>A moon that burst in two: the halves face each other across a canyon, its core still glows in the cracks, slabs of its crust fly out in two arms. Below lies the planet it went round, with the scars of what fell.</summary>
public sealed class Moon : SpaceMap
{
    public override string Id => "moon";
    public override string Title => "The Broken Moon";
    public override string Words => "Through the canyon is short, and a trap.";
    public override SunLook Sun => new() { From = 312, Up = 24, Colour = new(1.0f, 0.955f, 0.90f), Strength = 1.6f, Above = new(0.034f, 0.033f, 0.038f), Below = new(0.022f, 0.019f, 0.023f), Fill = new(0.20f, 0.195f, 0.235f), FillUp = -0.80f }; // Fill: the planet's lit land, from below: it draws the lower edge and the folds of the dark sides, which were flat grey discs
    public override GasLook Gas => new() { Deep = new(0.0030f, 0.0030f, 0.0044f), Middle = new(0.022f, 0.022f, 0.029f), Bright = new(0.120f, 0.112f, 0.128f), Open = 0.93f, Banks = 0.70f, Shore = 0.20f, Fade = 0.0052f, Low = 420, Amount = 0.26f, Seed = 5, Veils = 0.12f, VeilColour = new(0.032f, 0.026f, 0.040f) };

    static readonly BodyLook Crust = BodyLook.Of(BodyStuff.Crust) with { Glow = new Vector3(2.4f, 0.17f, 0.070f), Dark = new(0.058f, 0.052f, 0.056f), Pale = new(0.20f, 0.18f, 0.172f), Dust = new(0.17f, 0.155f, 0.15f) };
    static readonly BodyLook Burst = Crust with { Ember = (new Vector3(0.20f, -0.10f, -0.75f), new Vector3(0.20f, -0.10f, 0.75f), new Vector3(28, 2.1f, 1.05f), 0.36f) };

    public override (Vector3 Ink, Vector3 From) Faint => (new(0.20f, 0.25f, 0.30f), new(-0.3f, -0.5f, 0.8f)); // from the planet's lit land under the field, towards the player

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            Home = true, HomeBright = 0.44f, At = Planet, Radius = 33000, Kind = PlanetKind.Dry, Seed = 23, Scale = 1.8f, Mountains = 0.9f, Clouds = 0.12f, Craters = 0.9f, Lean = 30,
            Colours = [Ink.Of("#1f1b26"), Ink.Of("#4a4352"), Ink.Of("#766d7c"), Ink.Of("#a89ea6"), Ink.Of("#f0e6e0")], CloudColour = Ink.Of("#cfc4c8"), Air = Ink.Of("#b59bb4"), AirWide = 0.7f, Struck = (new Vector3(0.28f, 0.955f, 0.09f).Normalized(), 0.62f), // what the moon lacks fell there, right under it
        });
        sky.Far = SpaceSky.Plain(new Vector3(0.0016f, 0.0012f, 0.0024f), new Vector3(0.0060f, 0.0032f, 0.0040f), 9).Far;
    }

    public override IEnumerable<SpaceBody> Bodies()
    {
        SpaceForm west = null, east = null; var slabs = new SpaceForm[4]; System.Threading.Tasks.Parallel.Invoke(() => west = MoonForms.Half(1, false, 66), () => east = MoonForms.Half(2, true, 58), () => { for (int i = 0; i < slabs.Length; i++) slabs[i] = MoonForms.Slab(i + 1, 32); });
        SpaceBody B(SpaceForm f, float x, float z, float size, float rx, float ry, float rz, string kind, float y = -40) => new(f, BodyStuff.Crust, new Vector3(x, y, z), size, new Vector3(rx, ry, rz)) { Look = Crust, Kind = kind };
        yield return B(west, -1050, 0, 1750, 0, 0.05f, 0.50f, "large", -380) with { Look = Burst }; yield return B(east, 1000, 60, 1400, 0, Mathf.Pi - 0.12f, 0.55f, "large", -330) with { Look = Burst };
        // two arms, the same way round: each begins at a half and swings out past the front of the other
        (float x, float z, float size, int f)[] arm = [(-3500, -1500, 820, 0), (-4000, -3300, 640, 1), (-3150, -4900, 500, 2), (-1750, -3650, 330, 3)]; int k = 0;
        foreach (var (x, z, size, f) in arm) { yield return B(slabs[f], x, z, size, 0.38f + 0.22f * MathF.Sin(k * 2.1f + 1), k * 1.9f, 0.30f * MathF.Cos(k * 1.7f), "medium"); k++; }
        foreach (var (x, z, size, f) in arm) { yield return B(slabs[(f + 2) % 4], -x * 0.97f, -z * 1.03f, size * (f % 2 == 0 ? 0.92f : 1.08f), 0.35f * MathF.Sin(k * 2.1f + 1), k * 1.9f, 0.40f * MathF.Cos(k * 1.7f), "medium"); k++; }
        (float x, float z, float size, int f)[] far = [(-6100, 900, 420, 1), (6000, -1000, 460, 0), (-4700, 3900, 270, 3), (4600, -4000, 260, 2), (2900, -5700, 140, 1), (-3000, 5800, 150, 2), (-6300, -3000, 200, 0), (6200, 3200, 190, 3)];
        foreach (var (x, z, size, f) in far) { yield return B(slabs[f], x, z, size, 0.5f * MathF.Sin(k * 1.3f), k * 2.3f, 0.5f * MathF.Cos(k * 1.1f), size > 250 ? "medium" : "small", -10); k++; }
    }

    // ---------------------------------------------------------------- the bow: what the moon lost goes on round the planet, where the moon went

    static readonly Vector3 Planet = new(-14000, -66000, -30000);
    /// <summary>A place on the moon's old way, so many radians on; and the way across it.</summary>
    static Vector3 Bow(float on, out Vector3 up, out Vector3 across)
    {
        var u = -Planet.Normalized(); var t = new Vector3(-0.62f, -(u.X * -0.62f + u.Z) / u.Y, 1).Normalized(); up = u * MathF.Cos(on) + t * MathF.Sin(on); across = u.Cross(t); return Planet + up * Planet.Length();
    }
    const float BowEnd = 2.16f; // there it goes behind the planet

    public override bool Mixed => true;
    public override (Vector3 Colour, float Dense)? High => (new(0.050f, 0.045f, 0.048f), 26);
    public override IEnumerable<StrewnLook> Strewn()
    {
        var chip = MoonForms.Slab(9, 3.5f); var stone = SpaceForms.Rock(31, 1.8f); var look = Crust with { Glow = Vector3.Zero, Layers = 0, Dark = Crust.Dark * 0.6f, Pale = Crust.Pale * 0.6f, Dust = Crust.Dust * 0.6f };
        yield return new StrewnLook(chip, BodyStuff.Crust, StrewnLook.Strew(260, 41, r => { float a = (float)(r() * Math.Tau), d = 1500 + 11000 * (float)r(); return (new Vector3(MathF.Cos(a) * d, -190 - 900 * (float)(r() * r()), MathF.Sin(a) * d), 40 + 110 * (float)Math.Pow(r(), 3)); })) { Look = look };
        yield return new StrewnLook(stone, BodyStuff.Crust, StrewnLook.Strew(900, 42, r => { float a = (float)(r() * Math.Tau), d = 900 + 13000 * (float)r(); return (new Vector3(MathF.Cos(a) * d, -130 - 700 * (float)(r() * r()), MathF.Sin(a) * d), 8 + 30 * (float)Math.Pow(r(), 3)); })) { Look = look };
        // between the halves the shell of the moon goes on in crumbs, at both mouths of the canyon: from far the eye closes the circle and sees one moon that burst, not two rocks
        (Vector3, float) Between(Func<double> r, float small, float big, int rare, float wide, float deep)
        {
            float on = ((float)(r() + r()) - 1) * 0.66f, off = ((float)(r() + r() + r()) - 1.5f) * wide, size = small + (big - small) * (float)Math.Pow(r(), rare), low = Math.Max(150 + deep * (float)r(), 62 + size * 1.25f); int mouth = r() < 0.5 ? 1 : -1;
            return (new Vector3(-20 + (1760 + off) * MathF.Sin(on), -low, mouth * (1760 + off) * MathF.Cos(on)), size);
        }
        var shell = Crust with { Glow = Vector3.Zero, Layers = 0, Pale = Crust.Pale * 0.8f, Dust = Crust.Dust * 0.7f };
        yield return new StrewnLook(stone, BodyStuff.Crust, StrewnLook.Strew(320, 47, r => Between(r, 6, 34, 3, 260, 700))) { Look = shell };
        yield return new StrewnLook(MoonForms.Slab(8, 4.5f), BodyStuff.Crust, StrewnLook.Strew(30, 48, r => Between(r, 45, 150, 2, 200, 650))) { Look = shell };
        // ahead of the moon it is thick and new, behind it, where it comes up over the planet's rim, already thin
        var grain = SpaceForms.Rock(35, 1.1f); var pale = Crust with { Glow = Vector3.Zero, Layers = 0, Pale = Crust.Pale * 2.2f, Dust = Crust.Dust * 2.4f };
        (Vector3, float) OnBow(Func<double> r, float small, float big, float wide)
        {
            bool ahead = r() < 0.70; float on = ahead ? 0.10f + (BowEnd - 0.10f) * (float)Math.Pow(r(), 1.15) : -(1.15f + (BowEnd - 1.15f) * (float)r()), k = wide * (0.25f + MathF.Abs(on)); float Spread() => (float)(r() + r() + r() + r() - 2);
            var at = Bow(on, out var up, out var across) + up * Spread() * 1700 * k + across * Spread() * 900 * k; return (at, (small + (big - small) * (float)Math.Pow(r(), 5)) * Mathf.Clamp(at.Length() / 45000, 0.25f, 2.2f));
        }
        yield return new StrewnLook(grain, BodyStuff.Crust, StrewnLook.Strew(5200, 44, r => OnBow(r, 34, 260, 1))) { InSky = true, Look = pale, Haze = (90000, 260000), HazeInk = new Vector3(0.004f, 0.003f, 0.005f) };
        yield return new StrewnLook(MoonForms.Slab(10, 6), BodyStuff.Crust, StrewnLook.Strew(70, 45, r => OnBow(r, 180, 620, 0.7f))) { InSky = true, Look = pale, Haze = (90000, 260000), HazeInk = new Vector3(0.004f, 0.003f, 0.005f) };
    }

    /// <summary>The fine dust of the bow: a ribbon along it.</summary>
    static ArrayMesh Ribbon()
    {
        const int N = 160; var v = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>();
        foreach (var (from, to) in new[] { (0.05f, BowEnd), (-1.10f, -BowEnd) })
        {
            int first = v.Count; for (int i = 0; i <= N; i++) { float on = Mathf.Lerp(from, to, i / (float)N); var at = Bow(on, out var up, out _); float half = 1900 * (0.25f + MathF.Abs(on)); v.Add(at - up * half); v.Add(at + up * half); uv.Add(new Vector2(on, 0)); uv.Add(new Vector2(on, 1)); }
            for (int i = 0; i < N; i++) { int a = first + i * 2; ix.AddRange([a, a + 1, a + 2, a + 1, a + 3, a + 2]); }
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arrays[(int)Mesh.ArrayType.Index] = ix.ToArray(); var mesh = new ArrayMesh(); mesh.Fill(Mesh.PrimitiveType.Triangles, arrays); return mesh;
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        float k = seen.Wide ? SpaceMap.WidePlaces : 1; var m = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/moon_canyon") }; seen.Dress(m); m.Put("half_size", new Vector2(1500, 3400) * k / SpaceLook.Unit);
        var dust = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(7600, 11000) * k }, Position = new Vector3(0, -95, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; dust.MaterialOverride = SpaceDots.Lay(dust, seen, m, -55, 2200); root.AddChild(dust);
        var bow = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/moon_bow"), RenderPriority = -69 }); root.AddChild(new MeshInstance3D { Mesh = Ribbon(), Basis = seen.Sky, MaterialOverride = bow, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
        // embers: sparks of the core, thrown out of the canyon, slowly on their way
        var spark = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/moon_ember") }; seen.Dress(spark); var r = SpaceLook.Rng(88); const int Many = 520; var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = SpaceForms.Rock(33, 1.4f).Mesh, InstanceCount = Many };
        for (int i = 0; i < Many; i++)
        {
            float a = (float)(r() * Math.Tau), far = (float)Math.Pow(r(), 1.7), z = (r() < 0.5 ? -1 : 1) * (200 + 3600 * far), x = ((float)(r() + r() + r()) - 1.5f) * (300 + 1500 * far), size = 3.5f + 11 * (float)Math.Pow(r(), 4);
            mm.SetInstanceTransform(i, new Transform3D(Basis.FromEuler(new Vector3(a, a * 2, a * 3)) * Basis.FromScale(Vector3.One * size), new Vector3(x * k, -110 - 520 * (float)(r() * r()), z * k))); mm.SetInstanceCustomData(i, new Color((float)r(), far, 0, 0));
        }
        root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = spark, LodBias = 8 * 14.5f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        root.AddChild(new SpaceShafts(seen, new Vector3(0.080f, 0.072f, 0.088f), 0.09f, 140, 1, 2600, feet: 2600));
    }
}
