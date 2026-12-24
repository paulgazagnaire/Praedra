using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>A comet that broke like a plate: five great floes round an open square, frozen fog under them, a small hard white sun.</summary>
public sealed class Ice : SpaceMap
{
    public override string Id => "ice";
    public override string Title => "The Ice Field";
    public override string Words => "Five streets of ice meet in one open square. Whoever comes out of a street first is shot at from all sides.";
    public override SunLook Sun => new() { From = 318, Up = 23, Colour = new(1.0f, 0.99f, 0.97f), Strength = 1.25f, Above = new(0.080f, 0.105f, 0.125f), Below = new(0.055f, 0.105f, 0.115f) };
    public override GasLook Gas => new() { Deep = new(0.0035f, 0.0105f, 0.0130f), Middle = new(0.0140f, 0.0370f, 0.0420f), Bright = new(0.120f, 0.175f, 0.185f), Open = 0.45f, Banks = 0.9f, Shore = 0.18f, Low = 330, Amount = 0.85f, Seed = 3, Veils = 0.5f, VeilColour = new(0.030f, 0.036f, 0.042f) };

    static readonly BodyLook Look = BodyLook.Of(BodyStuff.Ice) with { Glow = new Vector3(0.03f, 0.27f, 0.29f) };

    public override void Sky(SpaceSky sky)
    {
        // the comet's two tails: one of dust, cream, broad and bent, and one of light gas, thin and straight; both stream away from the sun
        var away = -new Vector3(sky.Sun.Way.X, 0, sky.Sun.Way.Z).Normalized(); var side = away.Cross(Vector3.Up);
        sky.Far = d =>
        {
            var p = new Vector2(d.X, d.Z) / -d.Y; float along = p.X * away.X + p.Y * away.Z, across = p.X * side.X + p.Y * side.Z; var q = new Vector3(along * 0.5f, across * 2.6f, 3);
            float bent = across + 0.22f * along * along, dust = MathF.Exp(-MathF.Pow((bent - 0.55f) / (0.42f + 0.18f * along), 2)) * (0.35f + 1.1f * SpaceNoise.Cloud(q * 1.6f, 6)), thread = SpaceNoise.Ridge(new Vector3(along * 0.35f, across * 5.5f, 9), 5), gas = MathF.Exp(-MathF.Pow((across + 0.65f) / 0.30f, 2)) * (0.25f + 1.6f * thread * thread);
            return new Vector3(0.0010f, 0.0014f, 0.0020f) + new Vector3(0.044f, 0.036f, 0.027f) * dust + new Vector3(0.006f, 0.026f, 0.030f) * gas;
        };
        sky.StarsSeen = _ => 1;
    }

    static Vector2[] Outline(float length, float wide, int seed)
    {
        var r = SpaceLook.Rng(seed); float J(float a) => ((float)r() * 2 - 1) * a; float l = length / 2, w = wide / 2; // a shard: long sides that are not quite even, ends cut slantwise
        return [new(-l + J(0.16f), -w * 0.7f + J(0.06f)), new(-l * 0.25f + J(0.2f), -w * 1.1f + J(0.06f)), new(l * 0.55f + J(0.2f), -w + J(0.06f)), new(l + J(0.16f), -w * 0.3f + J(0.12f)), new(l * 0.85f + J(0.1f), w * 0.8f + J(0.06f)), new(J(0.3f), w * 1.15f + J(0.06f)), new(-l * 0.9f + J(0.1f), w * 0.75f + J(0.06f))];
    }

    public override IEnumerable<SpaceBody> Bodies()
    {
        // a ring of five, one to the west; the two fleets look at each other across it
        (float angle, float far, float length, float wide, float lean)[] plates = [(180, 2550, 2.5f, 0.66f, 0.06f), (108, 2650, 2.3f, 0.60f, -0.09f), (252, 2650, 2.35f, 0.62f, 0.10f), (36, 2600, 2.6f, 0.70f, -0.05f), (324, 2620, 2.55f, 0.64f, 0.08f)];
        var forms = new SpaceForm[5]; var bergs = new SpaceForm[3]; System.Threading.Tasks.Parallel.For(0, 8, i => { if (i < 5) forms[i] = IceForms.Floe(i + 1, Outline(plates[i].length, plates[i].wide, 60 + i), 0.085f, -0.40f, 64); else bergs[i - 5] = IceForms.Berg(i - 4, 34); });
        for (int i = 0; i < 5; i++)
        {
            var (angle, far, _, _, lean) = plates[i]; float a = Mathf.DegToRad(angle); // from the east over the north
            yield return new SpaceBody(forms[i], BodyStuff.Ice, new Vector3(MathF.Cos(a) * far, -8, -MathF.Sin(a) * far), 1000, new Vector3(0.035f * MathF.Sin(i * 2.3f), a - Mathf.Pi / 2 + lean, 0.03f * MathF.Cos(i * 1.9f))) { Kind = "large", Look = Look };
        }
        (float x, float z, float size, int f)[] few = [(-5300, -2500, 330, 0), (-5500, 2300, 300, 1), (5300, -2200, 340, 2), (5200, 2500, 310, 0), (-3000, -4900, 210, 1), (-2900, 5100, 230, 2), (3300, -4700, 190, 0), (3500, 4600, 200, 1), (6100, 100, 240, 1), (-900, -4300, 120, 2), (-800, 4500, 130, 0), (1500, 500, 90, 1), (-500, -700, 80, 2)]; int k = 0;
        foreach (var (x, z, size, f) in few) { yield return new SpaceBody(bergs[f], BodyStuff.Ice, new Vector3(x, -0.1f * size, z), size, new Vector3(0.25f * MathF.Sin(k * 1.7f), k * 2.1f, 0.25f * MathF.Cos(k * 2.3f))) { Kind = size > 180 ? "medium" : "small", Look = Look }; k++; }
    }

    public override IEnumerable<StrewnLook> Strewn()
    {
        var chip = IceForms.Berg(11, 6); var plate = IceForms.Berg(12, 9, new Vector3(1.2f, 0.28f, 0.9f)); var deep = Look with { Glow = Vector3.Zero, Dark = Look.Dark * 0.5f, Pale = Look.Pale * 0.5f, Dust = Look.Dust * 0.5f, Inside = Look.Inside * 0.7f };
        yield return new StrewnLook(plate, BodyStuff.Ice, StrewnLook.Strew(240, 51, r => (new Vector3((float)(r() * 2 - 1) * 13000, -230 - 2600 * (float)(r() * r()), (float)(r() * 2 - 1) * 13000), 50 + 190 * (float)Math.Pow(r(), 3)))) { Look = deep, Haze = (500, 4200) };
        yield return new StrewnLook(chip, BodyStuff.Ice, StrewnLook.Strew(1300, 52, r => (new Vector3((float)(r() * 2 - 1) * 12000, -120 - 900 * (float)(r() * r()), (float)(r() * 2 - 1) * 12000), 6 + 26 * (float)Math.Pow(r(), 3)))) { Look = deep, Haze = (500, 4200) };
    }
}
