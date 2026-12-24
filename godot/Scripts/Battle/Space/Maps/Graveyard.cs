using System.Collections.Generic;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceHulk;
using Paint = PraedraViewer.Battle.Space.SpaceKit.Paint;

namespace PraedraViewer.Battle.Space;

/// <summary>An old battle that nobody cleaned up: three great wrecks and eight pieces of others stand like walls at angles and make rooms with doors; the door in the middle is where the largest of them broke in two.</summary>
public sealed class Graveyard : SpaceMap
{
    public override string Id => "graveyard";
    public override string Title => "The Graveyard";
    public override string Words => "Dead ships stand like walls and make rooms. Hold a door, or go round and take them from behind.";

    public override SunLook Sun { get; } = new() { From = 305, Up = 24, Colour = new(0.90f, 0.97f, 1.0f), Strength = 1.12f, Above = new(0.085f, 0.105f, 0.115f), Below = new(0.075f, 0.078f, 0.058f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0090f, 0.0105f, 0.0085f), Middle = new(0.0330f, 0.0350f, 0.0265f), Bright = new(0.140f, 0.138f, 0.104f), Amount = 0.9f, Open = 0.42f, Banks = 0.8f, Shore = 0.12f, Seed = 21, Veils = 0.7f, VeilColour = new(0.020f, 0.030f, 0.028f) };

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.020f, 0.024f, 0.020f), new Vector3(0.034f, 0.020f, 0.014f), 17); sky.Far = far; sky.StarsSeen = seen;
        sky.Add(new SpacePlanet { At = new Vector3(-30000, -66000, -46000), Radius = 30000, Kind = PlanetKind.Dry, Seed = 23, Scale = 1.9f, Mountains = 1, Craters = 0.8f, Clouds = 0, Air = Vector3.Zero, Bright = 0.8f, Colours = [Ink.Of("#1c1512"), Ink.Of("#3f2d22"), Ink.Of("#6b4c36"), Ink.Of("#8d6c4e"), Ink.Of("#b49a78")], Dusk = Ink.Of("#4a2f24") });
        sky.Add(new SpaceMoon { At = new Vector3(46000, -70000, 30000), Radius = 4200, Seed = 9, Colours = [Ink.Of("#2f302c"), Ink.Of("#6a675a"), Ink.Of("#a19a84")] });
    }

    static readonly BuiltLook Old = new() { Mix = 0.42f }; static readonly System.Func<ShaderMaterial> Skin = Old.Material;
    static readonly Paint Grey = new(0.105f, 0.112f, 0.115f, 0.55f), Dark = new(0.058f, 0.063f, 0.066f, 0.45f), Ribs = new(0.115f, 0.105f, 0.088f, 0.75f), Pale = new(0.27f, 0.255f, 0.215f, 0.45f), Ochre = new(0.24f, 0.165f, 0.075f, 0.55f);

    /// <summary>The flagship: 2.7 km, broken in two. Both halves are the same hull.</summary>
    static SpaceHulk Flagship() => new()
    {
        Seed = 3, Shape = [new(0, 70, 46), new(220, 130, 86), new(560, 178, 118), new(575, 200, 132), new(1700, 218, 142), new(1715, 186, 130), new(2200, 200, 150), new(2215, 226, 162), new(2700, 212, 150)], Skin = Grey, Second = Dark, Bone = Ribs, Sound = 0.80f, Guns = 9, Ragged = 210,
        Blasts = [new(new(130, 90, -930), 150), new(new(-170, 40, -420), 190), new(new(60, 130, 420), 170), new(new(-190, 0, 900), 160)], Bare = [(930, 1230, 0.16f), (1480, 1720, 0.12f)], Alive = [new(new(-120, 30, -430), 190), new(new(70, 60, 430), 170)],
    };

    /// <summary>All shapes, worked out once for as long as the game runs.</summary>
    static readonly System.Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(
        () => SpaceBuilt.Form(5, k => { var h = Flagship(); h.To = 1230; h.Build(k); }),
        () => SpaceBuilt.Form(6, k => { var h = Flagship(); h.From = 1480; h.Build(k); }),
        () => SpaceBuilt.Form(7, k => new SpaceHulk { Seed = 12, Shape = [new(0, 40, 36), new(160, 96, 80), new(420, 140, 110), new(1500, 150, 118), new(1512, 120, 100), new(1900, 150, 124), new(2100, 140, 116)], Ring = Keel, Skin = Grey with { Colour = Grey.Colour * 0.9f, Rust = 0.7f }, Second = Dark, Bone = Ribs, Sound = 0.62f, Bare = [(380, 1120, 0.10f), (1240, 1400, 0.2f)], Blasts = [new(new(0, 80, 640), 130)], Guns = 5, Alive = [new(new(0, 0, 520), 150)] }.Build(k)),
        () => SpaceBuilt.Form(8, k => new SpaceHulk { Seed = 8, Shape = [new(0, 84, 84), new(90, 150, 150), new(700, 160, 160), new(712, 134, 134), new(1000, 134, 134), new(1012, 158, 158), new(1700, 150, 150), new(1900, 96, 96)], Ring = Round, Skin = Pale, Second = Ochre, Bone = Ribs, Mark = Ochre, Sound = 0.66f, Bare = [(660, 1050, 0.12f), (1500, 1650, 0.3f)], Blasts = [new(new(90, 100, -500), 150), new(new(-110, 60, 420), 170)], Guns = 0, Towers = false, Alive = [new(new(0, 20, -420), 140)] }.Build(k)),
        () => SpaceBuilt.Form(9, k => new SpaceHulk { Seed = 31, Shape = [new(0, 50, 34), new(240, 130, 84), new(620, 168, 110), new(900, 170, 112)], Skin = Grey, Second = Dark, Bone = Ribs, Sound = 0.72f, To = 690, Bare = [(480, 700, 0.12f)], Guns = 3, Towers = false, Engines = false }.Build(k)),
        () => SpaceBuilt.Form(10, k => new SpaceHulk { Seed = 44, Shape = [new(0, 170, 120), new(500, 186, 130), new(512, 210, 150), new(900, 196, 140)], Skin = Dark with { Colour = Dark.Colour * 1.4f }, Second = Grey, Bone = Ribs, Sound = 0.72f, From = 300, Bare = [(300, 460, 0.1f)], Guns = 1, Towers = false, Alive = [new(new(0, 0, 60), 120)] }.Build(k)),
        () => SpaceBuilt.Form(11, k => new SpaceHulk { Seed = 57, Shape = [new(0, 120, 120), new(700, 130, 130)], Ring = Round, Skin = Pale with { Rust = 0.6f }, Second = Ochre, Bone = Ribs, Sound = 0.42f, From = 90, To = 600, Guns = 0, Towers = false, Engines = false }.Build(k)),
        () => SpaceBuilt.Form(12, k => new SpaceHulk { Seed = 68, Shape = [new(0, 190, 60), new(620, 210, 64)], Skin = Grey with { Rust = 0.7f }, Second = Dark, Bone = Ribs, Sound = 0.52f, From = 40, To = 580, Ragged = 220, Guns = 2, Towers = false, Engines = false }.Build(k))));

    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; SpaceBody Put(int which, float east, float north, float heading, float lift, float roll, float tip, string kind = "medium") => SpaceBuilt.Body(f[which], Skin, east, north, heading, lift, roll, tip, true, kind);
        yield return Put(0, 98, 24, 76, -26, 9, 2, "large"); yield return Put(1, -98, -24, 80, -34, -13, -3, "large");
        yield return Put(2, -3350, 1500, 22, -20, 74, 0, "large"); yield return Put(3, 3350, -1500, 200, -24, 20, 1, "large");
        yield return Put(4, 1000, 2950, 118, -12, -24, 5); yield return Put(5, -1000, -2950, 300, -16, 18, -4);
        yield return Put(5, 4500, 2050, 160, -20, 31, 3); yield return Put(4, -4500, -2050, 342, -14, 40, -3);
        yield return Put(6, -1900, 4300, 60, -10, 12, 6); yield return Put(6, 1900, -4300, 236, -8, 130, -4);
        yield return Put(7, 6050, 100, 14, -6, 28, 0); yield return Put(7, -6050, -100, 196, -10, -22, 2);
    }

    static readonly BodyLook Bits = new() { Dark = new(0.032f, 0.034f, 0.034f), Pale = new(0.17f, 0.17f, 0.155f), Dust = new(0.14f, 0.15f, 0.12f), Dusty = 0.3f, Edge = 0.9f, Bump = 0.6f, Shine = 0.5f };
    public override IEnumerable<StrewnLook> Strewn()
    {
        for (int i = 0; i < 4; i++)
        {
            yield return new StrewnLook(SpaceBuilt.Scrap(i, 70 + i), BodyStuff.Metal, StrewnLook.Strew(150, 500 + i, r => { float a = (float)(r() * 6.2832), far = 9500 * Mathf.Sqrt((float)r()); return (new Vector3(far * Mathf.Cos(a), -130 - 900 * (float)(r() * r()), far * Mathf.Sin(a)), (12 + 60 * (float)(r() * r() * r())) / 100); })) { Look = Bits, Drift = new Vector3(0.6f, 0, 0.3f) };
            yield return new StrewnLook(SpaceBuilt.Scrap(i, 80 + i), BodyStuff.Metal, StrewnLook.Strew(170, 600 + i, r => { var b = Near[(int)(r() * Near.Length)]; float a = (float)(r() * 6.2832), far = 200 + 700 * (float)(r() * r()); return (new Vector3(b.X + far * Mathf.Cos(a), 60 * (float)(r() - 0.6), b.Y + far * Mathf.Sin(a)), (3 + 14 * (float)(r() * r())) / 100); })) { Look = Bits };
        }
    }
    static readonly Vector2[] Near = [new(700, -180), new(-700, 180), new(-3350, -1500), new(3350, 1500), new(1000, -2950), new(-1000, 2950), new(4500, -2050), new(-4500, 2050)]; // the wrecks' places, x and z
}
