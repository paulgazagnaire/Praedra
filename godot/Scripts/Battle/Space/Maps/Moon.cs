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
    public override string Words => "Through the canyon is the short way, and a trap. Round the outside costs a big ship a minute and a half.";
    public override SunLook Sun => new() { From = 312, Up = 24, Colour = new(1.0f, 0.955f, 0.90f), Strength = 1.1f, Above = new(0.085f, 0.082f, 0.100f), Below = new(0.075f, 0.058f, 0.066f) };
    public override GasLook Gas => new() { Deep = new(0.0085f, 0.0068f, 0.0092f), Middle = new(0.034f, 0.027f, 0.033f), Bright = new(0.150f, 0.120f, 0.118f), Open = 0.70f, Banks = 0.75f, Shore = 0.14f, Fade = 0.0052f, Low = 420, Amount = 0.9f, Seed = 5, Veils = 0.35f, VeilColour = new(0.050f, 0.030f, 0.036f) };

    static readonly BodyLook Crust = BodyLook.Of(BodyStuff.Crust) with { Glow = new Vector3(1.7f, 0.12f, 0.055f), Dark = new(0.058f, 0.052f, 0.056f), Pale = new(0.20f, 0.18f, 0.172f), Dust = new(0.17f, 0.155f, 0.15f) };

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            At = new Vector3(-14000, -66000, -30000), Radius = 33000, Kind = PlanetKind.Dry, Seed = 23, Scale = 1.8f, Mountains = 0.9f, Clouds = 0.12f, Craters = 0.9f, Lean = 30,
            Colours = [Ink.Of("#1f1b26"), Ink.Of("#4a4352"), Ink.Of("#766d7c"), Ink.Of("#a89ea6"), Ink.Of("#f0e6e0")], CloudColour = Ink.Of("#cfc4c8"), Air = Ink.Of("#b59bb4"), AirWide = 0.7f,
        });
        sky.Far = SpaceSky.Plain(new Vector3(0.010f, 0.007f, 0.012f), new Vector3(0.022f, 0.012f, 0.012f), 9).Far;
    }

    public override IEnumerable<SpaceBody> Bodies()
    {
        SpaceForm west = null, east = null; var slabs = new SpaceForm[4]; System.Threading.Tasks.Parallel.Invoke(() => west = MoonForms.Half(1, false, 72), () => east = MoonForms.Half(2, true, 64), () => { for (int i = 0; i < slabs.Length; i++) slabs[i] = MoonForms.Slab(i + 1, 44); });
        SpaceBody B(SpaceForm f, float x, float z, float size, float rx, float ry, float rz, string kind, float y = -40) => new(f, BodyStuff.Crust, new Vector3(x, y, z), size, new Vector3(rx, ry, rz)) { Look = Crust, Kind = kind };
        yield return B(west, -1050, 0, 1750, 0, 0.05f, 0.50f, "large", -380); yield return B(east, 1000, 60, 1400, 0, Mathf.Pi - 0.12f, 0.55f, "large", -330);
        // two arms, the same way round: each begins at a half and swings out past the front of the other
        (float x, float z, float size, int f)[] arm = [(-3150, -1500, 640, 0), (-2850, -3050, 520, 1), (-1500, -3850, 430, 2), (150, -3700, 330, 3)]; int k = 0;
        foreach (var (x, z, size, f) in arm) { yield return B(slabs[f], x, z, size, 0.38f + 0.22f * MathF.Sin(k * 2.1f + 1), k * 1.9f, 0.30f * MathF.Cos(k * 1.7f), "medium"); k++; }
        foreach (var (x, z, size, f) in arm) { yield return B(slabs[(f + 2) % 4], -x * 0.97f, -z * 1.03f, size * (f % 2 == 0 ? 0.92f : 1.08f), 0.35f * MathF.Sin(k * 2.1f + 1), k * 1.9f, 0.40f * MathF.Cos(k * 1.7f), "medium"); k++; }
        (float x, float z, float size, int f)[] far = [(-5400, 1100, 420, 1), (5300, -1300, 460, 0), (-4300, 3400, 260, 3), (4200, -3500, 250, 2), (3300, -5000, 150, 1), (-3400, 5100, 160, 2), (-5300, -3300, 190, 0), (5200, 3400, 180, 3)];
        foreach (var (x, z, size, f) in far) { yield return B(slabs[f], x, z, size, 0.5f * MathF.Sin(k * 1.3f), k * 2.3f, 0.5f * MathF.Cos(k * 1.1f), size > 250 ? "medium" : "small", -10); k++; }
    }

    public override IEnumerable<StrewnLook> Strewn()
    {
        var chip = MoonForms.Slab(9, 5); var stone = SpaceForms.Rock(31, 1.8f); var look = Crust with { Glow = Vector3.Zero, Layers = 0, Dark = Crust.Dark * 0.6f, Pale = Crust.Pale * 0.6f, Dust = Crust.Dust * 0.6f };
        yield return new StrewnLook(chip, BodyStuff.Crust, StrewnLook.Strew(260, 41, r => { float a = (float)(r() * Math.Tau), d = 1500 + 11000 * (float)r(); return (new Vector3(MathF.Cos(a) * d, -190 - 900 * (float)(r() * r()), MathF.Sin(a) * d), 40 + 110 * (float)Math.Pow(r(), 3)); })) { Look = look };
        yield return new StrewnLook(stone, BodyStuff.Crust, StrewnLook.Strew(900, 42, r => { float a = (float)(r() * Math.Tau), d = 900 + 13000 * (float)r(); return (new Vector3(MathF.Cos(a) * d, -130 - 700 * (float)(r() * r()), MathF.Sin(a) * d), 8 + 30 * (float)Math.Pow(r(), 3)); })) { Look = look };
    }

    public override void More(Node3D root, SpaceSeen seen) => root.AddChild(new SpaceShafts(seen, new Vector3(0.095f, 0.070f, 0.072f), 0.55f, 140, 1, 2600));
}
