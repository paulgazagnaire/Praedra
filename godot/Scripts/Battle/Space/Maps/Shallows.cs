using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The first place: two big rocks, open water between them, one cloud. Its ground is the first battle's, circle for circle.</summary>
public sealed class Shallows : SpaceMap
{
    public override string Id => First;
    public override string Title => "The Shallows";
    public override string Words => "Open space, two great rocks, one cloud to hide in.";
    public override IReadOnlyList<SpaceRocks.Rock> Rocks { get; } = SpaceRocks.Field();
    /// <summary>One stone stands elsewhere in the first fight, which has its own list: no pebble may lie under it there either (order 104).</summary>
    static readonly SpaceRocks.Rock InTheFirstFight = new(23, new Vector3(6, -2.4f, -66), 9.5f, Vector3.One, Vector3.Zero, SpaceRocks.Size.Medium);
    /// <summary>One cloud. The rules know its three big circles; it is drawn from twenty smaller heads that fill them (nowhere out of them, at most 95 m short of their rim), warm where the sun meets it, dark at its feet, torn by a wind that blows from the sun.</summary>
    public override IEnumerable<CloudLook> Clouds()
    {
        yield return new CloudLook((-4030, 1960, 1100), (-3030, 1560, 900), (-4630, 1160, 800))
        {
            Heads = [(-4139, 2099, 600), (-2902, 1379, 600), (-4667, 970, 600), (-3617, 2212, 600), (-3906, 1385, 480), (-4644, 2052, 480), (-2779, 1894, 480), (-4163, 2567, 480), (-4868, 1356, 480), (-3218, 1135, 430), (-2626, 1686, 480), (-4510, 2499, 380), (-3686, 2592, 380), (-4220, 924, 330), (-5097, 1124, 330), (-2537, 1385, 380), (-3000, 1038, 380), (-2711, 1088, 330), (-4998, 879, 330), (-4005, 2735, 330)],
            Form = CloudLook.Shape.Wisp, Seed = 11, Wind = new(0.56f, 0.27f), Coarse = 0.34f, Grain = 0.5f, High = 430, Uneven = 0.8f, Hard = 1.15f, Thick = 1,
            Lit = new(0.37f, 0.48f, 0.345f), Edge = new(0.075f, 0.205f, 0.175f), Body = new(0.0085f, 0.027f, 0.0245f), Deep = new(0.0012f, 0.0042f, 0.0048f),
        };
    }

    /// <summary>Gas on the side of the sun, where the big rock lies and the cloud; open water to the south-east, where the planet stands.</summary>
    public override GasLook Gas => new() { Deep = new(0.0036f, 0.0112f, 0.0106f), Bright = new(0.094f, 0.168f, 0.127f), VeilColour = new(0.0118f, 0.0310f, 0.0268f), Open = 0.38f, Shape = [(2500, 500, 4300, -0.34f), (1900, 3900, 3000, -0.30f), (-1500, 5000, 2600, -0.20f), (-3400, -3000, 4200, 0.12f), (-3800, 1500, 2600, 0.10f), (5200, -3600, 2200, 0.14f)] };

    /// <summary>Big pebbles under the ships, half sunk in the gas, a little darker and greener than the rocks one can hide behind. None reaches higher than 60 m below the ships, none lies within 300 m of a rock (order 66 point 1).</summary>
    public override IEnumerable<StrewnLook> Strewn()
    {
        const float U = SpaceLook.Unit; var r = SpaceLook.Rng(66); var all = new List<Transform3D>[4]; for (int i = 0; i < 4; i++) all[i] = new();
        for (int i = 0; i < 240; i++)
        {
            float a = (float)(r() * Math.Tau), far = 9200 * MathF.Sqrt((float)r()), size = 20 + 48 * MathF.Pow((float)r(), 1.7f), deep = 100 + 70 * (float)r(); var p = new Vector3(far * MathF.Cos(a), -Math.Max(deep, 62 + size * 1.25f), far * MathF.Sin(a)); var turn = new Vector3((float)r(), (float)r(), (float)r()) * 6.28f;
            if (Rocks.Append(InTheFirstFight).Any(q => new Vector2(p.X - q.At.X * U, p.Z - q.At.Z * U).Length() < q.R * U + size + 300)) continue; all[i % 4].Add(new Transform3D(Basis.FromEuler(turn) * Basis.FromScale(Vector3.One * size), p));
        }
        for (int i = 0; i < 4; i++) yield return new StrewnLook(SpaceForms.Rock(61 + i, 7), BodyStuff.Stone, all[i].ToArray()) { Look = Pebble };
    }
    public override float Dust => 1;
    public override Color ChartGas => new("#5f9079"); public override Color ChartSolid => new("#b5a493");
    static readonly BodyLook Pebble = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.030f, 0.040f, 0.036f), Pale = new(0.100f, 0.118f, 0.104f), Dust = new(0.085f, 0.105f, 0.092f), Tile = 210 };

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            Home = true, At = new Vector3(19000, -60000, -41000), Radius = 22500, Kind = PlanetKind.Dry, Seed = 11, Scale = 1.5f, Mountains = 0.8f, Clouds = 0.42f, Craters = 0.2f,
            Colours = [Ink.Of("#33272b"), Ink.Of("#694a42"), Ink.Of("#957364"), Ink.Of("#bca796"), Ink.Of("#ddd4cb")], CloudColour = Ink.Of("#d2c8c0"), Air = Ink.Of("#e2b8b0", 1.5f), Dusk = Ink.Of("#76434e"), Bright = 0.66f, NightLost = 1, // ground under a fight: calm and dark, only its edge is bright
        });
        sky.Add(new SpaceMoon { At = new Vector3(-52000, -78000, 40000), Radius = 5200, Seed = 5, Colours = [Ink.Of("#3b3a40"), Ink.Of("#75706c"), Ink.Of("#a8a094")] });
        sky.Add(new SpaceMoon { At = new Vector3(118000, -128000, 34000), Radius = 5000, Seed = 9, Colours = [Ink.Of("#54404a"), Ink.Of("#8f7476"), Ink.Of("#c7b2a4")] });
        // across from the planet, to the south-east: a warm cloud far away with dark lanes in it, so that the other sides have a second colour too
        var (plain, seen) = SpaceSky.Plain(Gas.Middle * 0.55f, new Vector3(0.020f, 0.012f, 0.017f), 3, 0.5f); var heart = new Vector3(0.40f, -0.80f, 0.45f).Normalized(); Vector3 deep = Ink.Of("#5a2c46"), pale = Ink.Of("#dcb8b4");
        float Dark(Vector3 d) => SpaceNoise.Step(0.50f, 0.66f, SpaceNoise.Cloud(d * 5.2f + Vector3.One * 71, 5)); // the lanes
        sky.Far = d =>
        {
            var c = plain(d); float off = 1 - d.Dot(heart); if (off > 0.30f) return c; float bent = SpaceNoise.Cloud(d * 2.6f + Vector3.One * 51, 4) - 0.5f, body = SpaceNoise.Step(0.17f, 0.0f, off + 0.32f * bent); if (body <= 0) return c;
            float folds = SpaceNoise.Cloud(d * 7.5f + Vector3.One * (61 + 2 * bent), 6), bright = body * (0.20f + 1.5f * SpaceNoise.Step(0.40f, 0.72f, folds)); return c * (1 - 0.6f * body) + deep.Lerp(pale, SpaceNoise.Step(0.25f, 1.1f, bright)) * (0.16f * bright * (1 - 0.88f * Dark(d)));
        };
        sky.StarsSeen = d => seen(d) * (1 - 0.8f * (1 - d.Dot(heart) < 0.16f ? Dark(d) : 0));
    }
}
