using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>A colour as people write it ("#c99b72") as light.</summary>
public static class Ink { public static Vector3 Of(string hex, float strong = 1) { var c = new Color(hex).SrgbToLinear(); return new Vector3(c.R, c.G, c.B) * strong; } }

/// <summary>Bare stone and dust; seas, land and ice at its poles; ice with cracks; bands and storms; black crust with glowing cracks (pale yellow, never orange).</summary>
public enum PlanetKind { Dry, Sea, Ice, Gas, Lava }

/// <summary>
/// A planet far below: a real ball, lit by the place's sun. Where it stands decides how fast it seems to move: at 80 km from the camera an eighth as fast as the field. The camera always looks 37 to 67 degrees down,
/// so a planet that is to be in the picture at 0 degrees stands about as far north (-z) as it is deep, or nearer to the middle.
/// </summary>
public sealed record SpacePlanet
{
    /// <summary>Its middle and its radius in metres.</summary>
    public Vector3 At { get; init; } = new(24000, -62000, -36000); public float Radius { get; init; } = 27000;
    public PlanetKind Kind { get; init; } = PlanetKind.Dry; public int Seed { get; init; } = 1;
    /// <summary>Five colours from low to high (sea, shore, land, high land, snow); of a gas planet from the dark belts to the light ones, the last for its storms.</summary>
    public Vector3[] Colours { get; init; } = [Ink.Of("#4a2a26"), Ink.Of("#8f5a45"), Ink.Of("#c99b72"), Ink.Of("#e6cfa6"), Ink.Of("#f3e9d8")];
    /// <summary>How fine its continents are (1 is one or two), how much lies under water, how steep the land is, ice at the poles, craters: all but the first 0 to 1.</summary>
    public float Scale { get; init; } = 1; public float Sea { get; init; } public float Mountains { get; init; } = 0.6f; public float Ice { get; init; } public float Craters { get; init; }
    /// <summary>A gas planet: how many belts, how much they are stirred, how many storms.</summary>
    public float Belts { get; init; } = 9; public float Stirred { get; init; } = 0.6f; public int Storms { get; init; } = 2;
    /// <summary>One long pale storm at a chosen spot instead of those by lot, in <see cref="Colours"/>' last colour: how high (-1 to 1, along the axis), where round it (radians), half its height, how many times as long. It bends the belts round itself and winds nothing up: a round dark eye with a bright rim looks like a black hole.</summary>
    public (float Up, float Round, float Size, float Long)? Oval { get; init; }
    /// <summary>A dry world of large quiet sands with one long dust storm across it, in <see cref="Colours"/> (dark sand 1, light sand 2, bone 3, the storm 4): how high its middle lies (-1 to 1, along the axis), where round it (radians), half its length (radians), how deep it is, how much it climbs on the way.</summary>
    public (float Up, float Round, float Long, float High, float Steep)? Blown { get; init; }
    /// <summary>How much of it lies under clouds (0 to 1), and their colour.</summary>
    public float Clouds { get; init; } = 0.4f; public Vector3 CloudColour { get; init; } = Ink.Of("#efe6dc");
    /// <summary>The thin line of air round it; black: it has none.</summary>
    public Vector3 Air { get; init; } = Ink.Of("#a9c4c0"); public float AirWide { get; init; } = 1;
    /// <summary>The colour of its dusk; how bright it is in the sun (1 is a fair amount for a planet behind ships).</summary>
    public Vector3 Dusk { get; init; } = Ink.Of("#a4443c"); public float Bright { get; init; } = 1;
    /// <summary>How far its dusk reaches into the day: 0.32 soft, 0.1 a clean edge.</summary>
    public float DuskWide { get; init; } = 0.32f;
    /// <summary>Degrees its axis leans, as one sees it.</summary>
    public float Lean { get; init; } = 18;
    /// <summary>How far the planet's north pole leans towards the field, in degrees, where it has no ring drawn with it.</summary>
    public float Tip { get; init; } = 24;
    /// <summary>Lights of towns on its night side, 0 to 1.</summary>
    public float Towns { get; init; }
    /// <summary>0 to 1: how far its night side runs out into the sky towards the edge. With a clean edge the dark half reads as a circle drawn round the field, seen from far up.</summary>
    public float NightLost { get; init; }
    public RingLook Ring { get; init; }
    /// <summary>It is the planet (or a moon) of the system one fights at: over a system it keeps its place, its size and how bright it is, everything else is the system's (<see cref="SpaceHome"/>).</summary>
    public bool Home { get; init; } internal bool IsMoon { get; init; } internal bool Relief { get; init; } internal float Fullest { get; init; } = 1; internal PlanetLook Look { get; init; }
    /// <summary>How bright a system's planet is here if it is neither light nor dark by itself (a dark one comes out darker, a white one lighter, but not by much); 0: as <see cref="Bright"/>.</summary>
    public float HomeBright { get; init; }
    /// <summary>Where its day comes from if not from the place's sun: a world close below may have its night under the field while the ships are still in the sun.</summary>
    public Vector3? Day { get; init; }
    /// <summary>Light that something wide and bright beside it throws onto its night side (a ring under the ships), and where that light comes from: with it one sees that it is a ball, also where no sun is. Black: none.</summary>
    public Vector3 Shone { get; init; } public Vector3 ShoneFrom { get; init; } = Vector3.Up;
    /// <summary>Something huge has fallen on it: straight up from the middle of the bruise, and how many radians it is to its outermost ring.</summary>
    public (Vector3 At, float Wide)? Struck { get; init; }
    /// <summary>How much of the place's own sky drifts in front of it, 0 to 1: a planet inside a nebula.</summary>
    public float Drowned { get; init; }
    /// <summary>How shallow the seas of a system's own planet are under this place (0: as the Planet Maker has them, dark to the shore): banks of sand and reefs far out from the coasts, and the sun lies on the water. For The Shallows.</summary>
    public float Shoals { get; init; }
    /// <summary>How far a system's clouds are torn open here, 0 to 1: a world that fills the ground under a fight must not be one white sheet.</summary>
    public float Torn { get; init; }
    /// <summary>The place has a ring of its own under the ships: the planet comes without its rings.</summary>
    public bool NoRing { get; init; }

    /// <summary>A planet of our galaxy as the Planet Maker has it, in its own colours ("Consolatio"); null: it knows none of that name.</summary>
    public static SpacePlanet Of(string system)
    {
        var p = PlanetLook.Of(system); if (p == null) return null; Vector3 C(string h) => Ink.Of(h);
        var kind = p.Kind switch { "gas" => PlanetKind.Gas, "lava" => PlanetKind.Lava, "ice" => PlanetKind.Ice, "terran" or "ocean" or "swamp" or "city" or "locked" => PlanetKind.Sea, _ => PlanetKind.Dry };
        return new()
        {
            Kind = kind, Seed = (int)(p.Seed % 100000), Colours = p.Pal.Select(C).ToArray(), Scale = (float)p.Scale, Sea = kind == PlanetKind.Sea ? (float)p.Sea : 0, Mountains = (float)p.Mount, Ice = (float)p.Ice, Craters = (float)p.Craters, Belts = (float)p.Bands, Stirred = (float)p.Turb,
            Storms = (int)p.Storms, Clouds = p.Kind is "rock" or "gas" ? 0 : (float)p.Clouds, Air = p.Haze > 0.01 ? C(p.HazeCol) : Vector3.Zero, Lean = (float)p.Roll, Towns = (float)Math.Max(0, p.Cities - 0.4),
            Ring = p.R.On ? new RingLook { From = (float)p.R.Inner, To = (float)(p.R.Inner + p.R.Width), Light = C(p.R.C1), Dark = C(p.R.C2), Thick = (float)p.R.Op, Seed = (int)p.R.Seed } : null,
        };
    }
}

/// <summary>Rings round a planet, in radii of the planet. They lie across its axis.</summary>
public sealed record RingLook
{
    public float From { get; init; } = 1.3f; public float To { get; init; } = 2.2f; public Vector3 Light { get; init; } = Ink.Of("#d8c8a4"); public Vector3 Dark { get; init; } = Ink.Of("#7a6a55"); public float Thick { get; init; } = 0.8f; public int Seed { get; init; } = 1;
    /// <summary>Degrees it is tipped towards the camera: 0 on edge, 90 seen from above.</summary>
    public float Tip { get; init; } = 25;
}

/// <summary>A moon: a small ball without air. Three colours from its low plains to its heights.</summary>
public sealed record SpaceMoon
{
    public Vector3 At { get; init; } = new(-40000, -70000, 20000); public float Radius { get; init; } = 5000; public int Seed { get; init; } = 1; public Vector3[] Colours { get; init; } = [Ink.Of("#3b3a40"), Ink.Of("#75706c"), Ink.Of("#a8a094")]; public float Craters { get; init; } = 0.8f; public float Bright { get; init; } = 1; public bool Home { get; init; } = true;
    /// <summary>It is looked at from near enough to have craters with rims and shadows (<see cref="SpaceMoonSkin"/>); the first colour is then that of its dark plains, the other two its high ground.</summary>
    public bool Relief { get; init; }
    /// <summary>How far the sun may stand behind the camera when one looks at it, -1 to 1: with 0.1 at most a little over half of it is day, and its night lies on the side away from the sun, wherever it hangs. 1: the sun stands where it stands, and a moon opposite to it is a flat bright disc. Only with <see cref="Relief"/>.</summary>
    public float Fullest { get; init; } = 1;
    internal SpacePlanet Ball => new() { Home = Home, IsMoon = true, Relief = Relief, Fullest = Fullest, At = At, Radius = Radius, Seed = Seed, Kind = PlanetKind.Dry, Colours = [Colours[0], Colours[0].Lerp(Colours[1], 0.5f), Colours[1], Colours[1].Lerp(Colours[2], 0.5f), Colours[2]], Scale = 1.6f, Mountains = 0.7f, Craters = Craters, Clouds = 0, Air = Vector3.Zero, Bright = Bright, Dusk = Colours[1] };
}

/// <summary>Another sun, or a thing that shines, far below the field: a disc with a glow round it. Way: the direction one looks to see it (y below 0). Size in degrees across.</summary>
public sealed record SpaceShine { public Vector3 Way { get; init; } = new(0.3f, -1, -0.8f); public float Size { get; init; } = 1.2f; public Vector3 Colour { get; init; } = new(1.4f, 1.25f, 1.0f); /* the glow reaches so many of its own widths, and how strong it is */ public float Reach { get; init; } = 12; public float Glow { get; init; } = 0.5f; /* thin beams of light, 0 to 1 */ public float Beams { get; init; } }

/// <summary>The stars: how many in the part of the sky a camera can ever see (a picture shows about a fifth of them), how bright, and the band most of them lie in.</summary>
public sealed record StarsLook { public int Many { get; init; } = 36000; public float Bright { get; init; } = 1; /* the band's pole: the band runs across it; and how much of them lies in it */ public Vector3 Pole { get; init; } = new(0.55f, 0.62f, 0.30f); public float Band { get; init; } = 0.55f; public int Seed { get; init; } = 7; }

/// <summary>
/// The sky of a place: what lies behind everything. The camera always looks down (37 to 67 degrees), so the sky one sees is the lower half: a direction's y is never above 0. It only turns with the camera, it never slides.
/// </summary>
public sealed class SpaceSky
{
    /// <summary>The place's sun and gas, for whoever wants to match them.</summary>
    public SunLook Sun { get; private set; } = new(); public GasLook Gas { get; init; }
    public StarsLook Stars { get; set; } = new();
    /// <summary>One sees the horizon of this place and the sky above it (the ring places): far sky and stars go on up there.</summary>
    public bool Horizon { get; set; }
    /// <summary>The place draws its whole sky itself (<see cref="SkyPlace"/>): no far sky, no stars, no planets of the common kind.</summary>
    public bool Own { get; set; }
    /// <summary>The system one fights at, as the map calls it; null: just this place, with the planet its class gave it.</summary>
    public string Over { get; init; }
    /// <summary>The colour of the far sky in a direction (normalised, y below 0), as light: 0.002 is nearly black, 0.02 a faint cloud, 0.1 a bright one. Null: faint clouds in the gas's colours with dark lanes. It is asked four
    /// million times on several threads: it may use nothing but its argument and <see cref="SpaceNoise"/>.</summary>
    public Func<Vector3, Vector3> Far { get; set; }
    /// <summary>How much of the stars shows through the far sky in a direction, 0 to 1 (null: fewer in the dark lanes of the default sky).</summary>
    public Func<Vector3, float> StarsSeen { get; set; }
    public readonly List<SpacePlanet> Planets = new(); public readonly List<SpaceShine> Shines = new();
    public void Add(SpacePlanet p) => Planets.Add(p);
    public void Add(SpaceMoon m) => Planets.Add(m.Ball);
    public void Add(SpaceShine s) => Shines.Add(s);
    public SpaceSky(SunLook sun) => Sun = sun;
    /// <summary>All of it as a player sees it who comes from another side (<see cref="SpacePlace.Lies"/>): planets, moons, suns and far clouds go round with him, the many small stars stay.</summary>
    public void Turn(int lies)
    {
        if (lies == 0) return; var on = new Basis(Vector3.Up, Mathf.DegToRad(lies)); var back = on.Transposed(); Sun = Sun.Over(lies);
        for (int i = 0; i < Planets.Count; i++) Planets[i] = Planets[i] with { At = on * Planets[i].At, Day = Planets[i].Day is { } day ? on * day : null, ShoneFrom = on * Planets[i].ShoneFrom, Struck = Planets[i].Struck is { } hit ? (on * hit.At, hit.Wide) : null }; for (int i = 0; i < Shines.Count; i++) Shines[i] = Shines[i] with { Way = on * Shines[i].Way };
        if (Far is { } far) Far = d => far(back * d); if (StarsSeen is { } seen) StarsSeen = d => seen(back * d);
    }

    /// <summary>The sky a place gets when it says nothing: two families of faint clouds, one the gas's own colour and one across from it, and lanes of dust that nothing shines through.</summary>
    public static (Func<Vector3, Vector3> Far, Func<Vector3, float> Seen) Plain(Vector3 near, Vector3 far, int seed, float strong = 1)
    {
        var off = new Vector3(seed * 3.7f, seed * 1.9f, seed * 5.3f);
        float Lane(Vector3 d) { var p = d * 2.1f + off; var w = new Vector3(SpaceNoise.Cloud(p * 1.3f, 3), SpaceNoise.Cloud(p * 1.3f + Vector3.One * 9, 3), SpaceNoise.Cloud(p * 1.3f + Vector3.One * 17, 3)); return SpaceNoise.Step(0.50f, 0.70f, SpaceNoise.Cloud(p + w * 1.7f, 5)); }
        return (d =>
        {
            var p = d * 1.6f + off; var w = new Vector3(SpaceNoise.Cloud(p * 1.7f + Vector3.One * 5, 4), SpaceNoise.Cloud(p * 1.7f + Vector3.One * 13, 4), SpaceNoise.Cloud(p * 1.7f + Vector3.One * 23, 4)) - Vector3.One * 0.5f;
            float a = SpaceNoise.Step(0.50f, 0.78f, SpaceNoise.Cloud(p * 1.4f + w * 1.1f, 6)), b = SpaceNoise.Step(0.52f, 0.80f, SpaceNoise.Cloud(p * 1.1f + w * 0.9f + Vector3.One * 31, 6)), t = SpaceNoise.Ridge(p * 2.4f + w * 1.2f, 5);
            var c = near * (0.06f + a * (0.95f + 0.45f * t * t)) + far * (b * (0.85f + 0.4f * t * t)); return c * (strong * (1 - 0.92f * Lane(d)));
        }, d => 1 - 0.9f * Lane(d));
    }
}

/// <summary>Smooth noise for skies, planets and stones, the same on every computer. Values 0 to 1, their middle 0.5.</summary>
public static class SpaceNoise
{
    /// <summary>Layers of noise, each turned and 2.13 times as fine as the one before.</summary>
    public static float Cloud(Vector3 p, int layers, float fade = 0.55f) { float a = 0.5f, s = 0, w = 0; for (int i = 0; i < layers; i++) { s += a * SpaceBake.Noise(p.X, p.Y, p.Z); w += a; a *= fade; p = Finer(p); } return s / w; }
    /// <summary>The same as sharp crests: threads, mountains, folds.</summary>
    public static float Ridge(Vector3 p, int layers, float fade = 0.55f) { float a = 0.5f, s = 0, w = 0; for (int i = 0; i < layers; i++) { float v = 1 - MathF.Abs(2 * SpaceBake.Noise(p.X, p.Y, p.Z) - 1); s += a * v * v; w += a; a *= fade; p = Finer(p); } return s / w; }
    static Vector3 Finer(Vector3 p) => new((0.80f * p.Y + 0.60f * p.Z) * 2.13f + 5.1f, (-0.80f * p.X + 0.36f * p.Y - 0.48f * p.Z) * 2.13f + 9.7f, (-0.60f * p.X - 0.48f * p.Y + 0.64f * p.Z) * 2.13f + 3.3f);
    /// <summary>0 below a, 1 above b, soft between.</summary>
    public static float Step(float a, float b, float v) { v = Math.Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }
}
