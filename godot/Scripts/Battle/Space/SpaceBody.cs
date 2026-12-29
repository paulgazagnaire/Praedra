using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>One solid thing at the height of the ships: its shape, what it is made of, its middle (metres; the ships fly at height 0), how large (metres to a radius of the shape) and how it is turned (radians).</summary>
public sealed record SpaceBody(SpaceForm Form, BodyStuff Stuff, Vector3 At, float Size, Vector3 Turn)
{
    public Vector3 Stretch { get; init; } = Vector3.One;
    /// <summary>small, medium or large, as the ground file calls it.</summary>
    public string Kind { get; init; } = "medium";
    /// <summary>What it looks like; null: as all of its stuff in this place.</summary>
    public BodyLook Look { get; init; }
    /// <summary>A material of its own instead of a stuff's grain (things that somebody built); one for all bodies that share the same function.</summary>
    public Func<ShaderMaterial> Skin { get; init; }
    /// <summary>A thing with holes and rooms in it, no closed lump of stone: at the height of the ships it stops everything where its walls and ribs stand and in the rooms between them, but not in a bay wider than 150 m.</summary>
    public bool Hollow { get; init; }
    /// <summary>Where it stands in the wide field, when that is not simply farther out like everything else: the row `wide` of the ground file.</summary>
    public Vector3? InWide { get; init; }
    public Transform3D Place => new(Basis.FromEuler(Turn, EulerOrder.Xyz) * Basis.FromScale(Stretch * Size), At);
    /// <summary>The same body in the field of an Edict. It goes out as the rules move it: not the point it was built round, but the middle of what it cuts at the height of the ships goes 22/15 farther out, and round that it grows. For a half of
    /// the Broken Moon the two are a kilometre apart. rule: m7-space-battle §20.2</summary>
    public SpaceBody Wide()
    {
        const float P = SpaceMap.WidePlaces, S = SpaceMap.WideSizes; Vector3 to; if (InWide is { } own) to = own;
        else { var at = Place; var cuts = SpaceGroundFile.Cuts(Form.V.Select(v => at * v).ToArray(), Form.Ix); var mid = new Vector2(At.X, At.Z); if (cuts.Count > 0) { Vector2 low = cuts[0].A, high = low; foreach (var (a, b) in cuts) { low = low.Min(a).Min(b); high = high.Max(a).Max(b); } mid = (low + high) / 2; } to = new Vector3(mid.X * P + (At.X - mid.X) * S, At.Y * S, mid.Y * P + (At.Z - mid.Y) * S); }
        return this with { At = to, Size = Size * S, InWide = null };
    }
}

/// <summary>The colours of a stuff in a place, as light goes back from it (0 to 1, linear), and how rough it is.</summary>
public sealed record BodyLook
{
    /// <summary>The dark and the pale tone of it, and what lies on its flat tops (dust, frost): its colour and how much of it.</summary>
    public Vector3 Dark { get; init; } = new(0.055f, 0.055f, 0.052f); public Vector3 Pale { get; init; } = new(0.17f, 0.165f, 0.15f); public Vector3 Dust { get; init; } = new(0.13f, 0.125f, 0.115f); public float Dusty { get; init; } = 0.35f;
    /// <summary>How bright its worn edges are beside the rest; how deep its grain looks; how much it mirrors the sun (metal, ice).</summary>
    public float Edge { get; init; } = 0.7f; public float Bump { get; init; } = 1; public float Shine { get; init; }
    /// <summary>Metres before its grain repeats.</summary>
    public float Tile { get; init; } = 560;
    /// <summary>Light that comes out of it where the shape says so (alpha of its corners).</summary>
    public Vector3 Glow { get; init; }
    /// <summary>What glows lights the walls beside it: a line of light from A to B in the shape's own measure, its colour, and how far it reaches. Null: none.</summary>
    public (Vector3 A, Vector3 B, Vector3 Colour, float Reach)? Ember { get; init; }
    /// <summary>Ice: the colour light has once it has gone through it.</summary>
    public Vector3 Inside { get; init; } = new(0.10f, 0.42f, 0.44f);
    /// <summary>Ice that has burst: flat plates, hard edges, straight cracks. Without it: snow that the wind has combed.</summary>
    public bool Burst { get; init; }
    /// <summary>Black glass: smooth, no grain; what one sees of it is the light along the edge of the world that it mirrors, in this colour. Black: it is no glass.</summary>
    public Vector3 Mirrored { get; init; }
    /// <summary>What has fallen on it from the ring it stands in, there where its shape says so (the bed of its corners, 0 to 1): the colour. Zero: none.</summary>
    public Vector3 Silt { get; init; }
    /// <summary>Layers (crust): how many metres apart; 0: none.</summary>
    public float Layers { get; init; }

    public static BodyLook Of(BodyStuff s) => s switch
    {
        BodyStuff.Metal => new() { Dark = new(0.030f, 0.031f, 0.036f), Pale = new(0.15f, 0.145f, 0.14f), Dust = new(0.07f, 0.065f, 0.06f), Dusty = 0.15f, Edge = 1.6f, Shine = 0.9f, Bump = 0.9f },
        BodyStuff.Rubble => new() { Dark = new(0.10f, 0.092f, 0.082f), Pale = new(0.26f, 0.235f, 0.205f), Dust = new(0.20f, 0.18f, 0.155f), Dusty = 0.5f, Edge = 0.3f, Bump = 1.15f, Tile = 460 },
        BodyStuff.Ice => new() { Dark = new(0.16f, 0.22f, 0.24f), Pale = new(0.62f, 0.68f, 0.70f), Dust = new(0.72f, 0.76f, 0.78f), Dusty = 0.75f, Edge = 0.6f, Shine = 1, Bump = 0.8f, Tile = 900 },
        BodyStuff.Crust => new() { Dark = new(0.050f, 0.046f, 0.050f), Pale = new(0.17f, 0.155f, 0.15f), Dust = new(0.14f, 0.13f, 0.13f), Dusty = 0.4f, Edge = 0.8f, Layers = 90 },
        _ => new(),
    };
}

/// <summary>Many small things of one shape: stones, ice, dust. Below the ships, at their height only under 40 m, above them very few. They stop nothing and throw no shadow. Drift: metres a second, all alike.</summary>
public sealed record StrewnLook(SpaceForm Form, BodyStuff Stuff, Transform3D[] At)
{
    public Vector3 Drift { get; init; }
    /// <summary>It belongs to the sky (a belt towards the sun, a ring round the planet) and not to the field: it hangs where the player sees it, however the place is turned (<see cref="SpacePlace.Lies"/>).</summary>
    public bool InSky { get; init; }
    /// <summary>What it looks like; null: as all of its stuff in this place.</summary>
    public BodyLook Look { get; init; }
    /// <summary>Stones deeper than this many metres under the ships fade into the haze, all gone at the second number.</summary>
    public (float From, float Gone) Haze { get; init; } = (900, 9000);
    /// <summary>What they fade into (light, dark); null: the gas's own middle colour, darker.</summary>
    public Vector3? HazeInk { get; init; }
    /// <summary>Great ones beyond the edge of the field: they throw shadows on the ground like the solid ones beside them.</summary>
    public bool Shades { get; init; }
    /// <summary>Where one of them lies in the wide field, or null for one that is simply farther out like everything else.</summary>
    public Func<Vector3, Vector3?> InWide { get; init; }

    /// <summary>Places for many: draw gives one place (metres) and one size (metres to a radius); each is turned its own way.</summary>
    public static Transform3D[] Strew(int count, int seed, Func<Func<double>, (Vector3 At, float Size)> draw, float flat = 1)
    {
        var r = SpaceLook.Rng(seed); var all = new Transform3D[count];
        for (int i = 0; i < count; i++) { var (at, size) = draw(r); var b = Basis.FromEuler(new Vector3((float)(r() * 6.283), (float)(r() * 6.283), (float)(r() * 6.283))); all[i] = new Transform3D(new Basis(Vector3.Up, 0) * Basis.FromScale(new Vector3(1, flat, 1)) * b * Basis.FromScale(Vector3.One * size), at); }
        return all;
    }
}
