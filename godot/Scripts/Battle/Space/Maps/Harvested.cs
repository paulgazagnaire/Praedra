using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>A world the Hand has eaten. Five slices of its crust stand side by side like ribs, with what was built on them; a ship sees along its own lane only, and changes it through a gap under fire. Under them the planet, cut open across half its face.</summary>
public sealed class Harvested : SpaceMap
{
    public override string Id => "harvested";
    public override string Title => "The Harvested World";
    public override string Words => "Ribs of a dead world make long lanes. You see along your own; every gap to the next lies under fire.";

    /// <summary>Low, through sulphur dust.</summary>
    public override SunLook Sun { get; } = new() { From = 62, Up = 20, Colour = new(1.0f, 0.90f, 0.62f), Strength = 1.25f, Above = new(0.060f, 0.058f, 0.050f), Below = new(0.105f, 0.082f, 0.034f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0060f, 0.0052f, 0.0034f), Middle = new(0.0300f, 0.0250f, 0.0105f), Bright = new(0.160f, 0.128f, 0.042f), Amount = 0.35f, Open = 0.84f, Banks = 0.75f, Shore = 0.18f, Seed = 47, Veils = 0 };

    static readonly Vector3 World = new(-5000, -62000, -3000); const float Radius = 46000; static readonly Vector2 Across = new Vector2(0.86f, -0.51f).Normalized(); // on the world's map: from one cut to the next
    /// <summary>The cuts: middle (kilometres across), half the width, from and to (kilometres along). They lie side by side, right under the battle; the last is where the machine still works.</summary>
    static readonly Vector4[] Cuts = Many();
    static Vector4[] Many() { var all = new List<Vector4>(); var r = SpaceLook.Rng(19); float R() => (float)r(); float at = -24; while (at < 22 && all.Count < 12) { float half = 1.25f + 0.85f * R(); at += half; all.Add(new Vector4(at, half, -34 + 12 * R() * R(), 34 - 26 * R() * R())); at += half + 0.7f + 1.1f * R(); } return all.ToArray(); }

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.030f, 0.024f, 0.008f), new Vector3(0.022f, 0.012f, 0.007f), 53, 0.8f); sky.Far = far; sky.StarsSeen = seen; sky.Stars = new StarsLook { Many = 7000, Bright = 0.7f };
    }

    static readonly BuiltLook Ruin = new() { Mix = 1, RustB = new(0.09f, 0.062f, 0.050f), Dust = new(0.27f, 0.26f, 0.25f), Dusty = 0.8f, Fill = 0.1f, Sun = 4.6f }; static readonly Func<ShaderMaterial> Walls = Ruin.Material, Ground = SpaceBuilt.Crust;

    static readonly SpaceCrust[] Slices =
    [
        new() { Seed = 1, Ground = 1, Length = 2700, Wide = 370, Bow = 90 }, new() { Seed = 2, Ground = 0, Length = 1500, Wide = 340, Bow = -40 }, new() { Seed = 3, Ground = 1, Length = 900, Wide = 330, Bow = 20 }, new() { Seed = 4, Ground = 2, Length = 2500, Wide = 350, Bow = -120 }, new() { Seed = 5, Ground = 0, Length = 760, Wide = 280, Bow = 30, Deep = 500 }, new() { Seed = 6, Ground = 1, Length = 620, Wide = 300, Bow = -20, Deep = 620 },
    ];
    static readonly Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(Slices.SelectMany(s => new Func<SpaceForm>[] { s.Form, () => SpaceBuilt.Form(s.Seed, s.Ruins) }).ToArray()));
    /// <summary>Which slice, east, north, heading. The upper half of the place is the lower one turned round.</summary>
    static readonly (int Which, float East, float North, float Heading)[] Ribs = [(0, 0, 0, 3), (1, -1850, 1150, 2), (1, 1850, -1150, 182), (2, -1800, -720, 356), (2, 1800, 720, 176), (3, -3700, -500, 5), (3, 3700, 500, 185), (4, -2750, 3350, 24), (4, 2750, -3350, 204), (5, 4900, 3000, 338), (5, -4900, -3000, 158)];

    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; foreach (var (w, e, n, h) in Ribs) { yield return SpaceBuilt.Body(f[w * 2], Ground, e, n, h, 0, 0, 0, false); if (Slices[w].Ground != 2) yield return SpaceBuilt.Body(f[w * 2 + 1], Walls, e, n, h); }
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var world = SpaceWorld.Under(root, seen, "Maps/harvested_world", World, Radius, SpaceWorld.Way(Sun.From, 24)); world.SetShaderParameter("across", Across); world.SetShaderParameter("cuts", Cuts); world.SetShaderParameter("cut_n", Cuts.Length);
        root.AddChild(new SpaceShafts(seen, new Vector3(0.150f, 0.118f, 0.036f), 0.40f));
        SpaceBuilt.Motes(root, seen, 6500, 6, new Vector3(0.27f, 0.235f, 0.15f), new Vector3(3, 26, 2), (-1300, 420), (2, 11), new Vector3(1.6f, 0.16f, 0.06f), 0.05f); // the ash falls upwards
        var f = Shapes.Value; var haze = new Vector3(0.085f, 0.068f, 0.024f); float P = seen.Wide ? WidePlaces : 1;
        foreach (var (w, e, n, deep, size, h, roll) in new[] { (3, -7200f, 4600f, 2600f, 1.5f, 50f, 20f), (0, 7000f, -5600f, 2200f, 1.4f, 230f, -26f), (1, 6200f, 5200f, 3400f, 1.9f, 320f, 34f), (4, -4700f, -4800f, 1700f, 1.4f, 110f, 14f), (3, -2600f, 5200f, 4700f, 2.2f, 75f, -30f), (4, 900f, -5200f, 2400f, 1.8f, 200f, 30f), (2, 3000f, 3900f, 1900f, 1.3f, 15f, -34f), (0, -9500f, -1500f, 5200f, 2.4f, 5f, 38f) })
            SpaceBuilt.Below(root, seen, f[w * 2], Ground(), haze, 0.5f, 500, 6500, SpaceBuilt.Under(e * P, n * P, deep, size, h, roll));
    }

    static readonly BodyLook Crumbs = new() { Dark = new(0.045f, 0.041f, 0.040f), Pale = new(0.16f, 0.145f, 0.135f), Dust = new(0.20f, 0.19f, 0.185f), Dusty = 0.7f, Edge = 0.35f };
    public override IEnumerable<StrewnLook> Strewn()
    {
        yield return new StrewnLook(SpaceForms.Rock(90, 7), BodyStuff.Stone, StrewnLook.Strew(420, 77, r => { float a = (float)(r() * 6.2832), far = 9000 * Mathf.Sqrt((float)r()); return (new Vector3(far * Mathf.Cos(a), -120 - 1500 * (float)(r() * r()), far * Mathf.Sin(a)), 6 + 60 * (float)(r() * r() * r() * r())); })) { Look = Crumbs, Drift = new Vector3(0.3f, 0, 0.4f) };
        yield return new StrewnLook(SpaceForms.Rock(91, 5), BodyStuff.Stone, StrewnLook.Strew(700, 78, r => { var (w, e, n, h) = Ribs[(int)(r() * Ribs.Length)]; float along = (float)(r() - 0.5) * Slices[w].Length, off = (Slices[w].Wide / 2 + 20 + 320 * (float)(r() * r())) * (r() < 0.75 ? -1 : 1), t = Mathf.DegToRad(h); return (new Vector3(e + along * Mathf.Sin(t) + off * Mathf.Cos(t), 130 * (float)(r() - 0.6), -(n + along * Mathf.Cos(t) - off * Mathf.Sin(t))), 1.5f + 12 * (float)(r() * r() * r())); })) { Look = Crumbs };
    }
}
