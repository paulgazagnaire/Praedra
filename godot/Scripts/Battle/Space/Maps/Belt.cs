using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>The thick of an asteroid belt: violet dark, a stream of gold dust on one side, and far below the small world the belt was made of, broken to its core (order 134). Three great rocks and sixty small ones of stone, metal and rubble.</summary>
public sealed class Belt : SpaceMap
{
    public override string Id => "belt";
    public override string Title => "The Belt";
    public override string Words => "Three open lanes between the rocks. Everywhere else, cover.";
    public override SunLook Sun => new() { From = 304, Up = 17, Colour = new(1.0f, 0.80f, 0.50f), Strength = 3.0f, Above = new(0.060f, 0.064f, 0.080f), Below = new(0.075f, 0.055f, 0.032f) };
    public override GasLook Gas => new() { Deep = new(0.0046f, 0.0036f, 0.0086f), Middle = new(0.0170f, 0.0115f, 0.0290f), Bright = new(0.105f, 0.078f, 0.125f), Open = 0.86f, Banks = 0.8f, Shore = 0.18f, Low = 420, Amount = 0.30f, Seed = 8, Shape = [(-6000, 5500, 7000, -0.25f), (8500, -7500, 6500, -0.25f)], Veils = 0.14f, VeilColour = new(0.018f, 0.013f, 0.034f), Fade = 0.0050f };

    /// <summary>The broken world is the picture of the first two seconds; then it steps back behind the ships.</summary>
    public override float Quieter => 0.60f;

    /// <summary>How far beside the middle the stream of dust runs, seen from the field, and how far the stones in it (1: at 45 degrees). With these the middle of the picture is dark from all four sides.</summary>
    const float Stream = 0.04f, Stones = 0.22f;

    public override void Sky(SpaceSky sky)
    {
        // the belt itself, seen from inside: a band of dust and countless rocks that runs towards the sun and gets denser and brighter there; violet dark on both sides of it, so that the rocks one hides behind are the only pale things under the ships
        var on = new Vector3(sky.Sun.Way.X, 0, sky.Sun.Way.Z).Normalized(); var side = on.Cross(Vector3.Up);
        sky.Far = d =>
        {
            var p = new Vector2(d.X, d.Z) / -d.Y; float along = p.X * on.X + p.Y * on.Z, across = p.X * side.X + p.Y * side.Z + 0.10f * MathF.Sin(along * 1.7f) + Stream, wide = 0.25f + 0.05f * along, band = MathF.Exp(-MathF.Pow(across / wide, 2)), sunward = Mathf.SmoothStep(-1.3f, 1.3f, along); var q = new Vector3(along * 0.8f, across * 2.4f, 7);
            float cloud = SpaceNoise.Cloud(q * 1.7f, 6), dark = Mathf.SmoothStep(0.50f, 0.72f, SpaceNoise.Ridge(q * 1.3f + Vector3.One * 4, 5)); var lit = new Vector3(0.545f, 0.368f, 0.098f) * (0.015f + 2.0f * sunward * sunward * sunward);
            return new Vector3(0.0013f, 0.0010f, 0.0024f) + new Vector3(0.0075f, 0.0048f, 0.0150f) * MathF.Pow(SpaceNoise.Cloud(q * 0.9f + Vector3.One * 11, 5), 2) * 2 + lit * band * MathF.Pow(cloud, 3.0f) * 1.6f * (1 - 0.8f * dark);
        };
        sky.Stars = new StarsLook { Bright = 1.1f };
        if (sky.Over != null) sky.Add(new SpacePlanet { Home = true, At = new Vector3(48000, -86000, -25000), Radius = 11500, HomeBright = 0.55f, NightLost = 0.6f }); // small and far, where the lone moon hangs otherwise
        sky.Add(sky.Over != null ? new SpaceMoon { At = new Vector3(20500, -64000, -14000), Radius = 1900, Seed = 8, Relief = true } : new SpaceMoon { At = new Vector3(33500, -60000, -19000), Radius = 4950, Seed = 3, Relief = true, Bright = 0.74f, Colours = [Ink.Of("#30323e"), Ink.Of("#806a55"), Ink.Of("#b8aa94")] });
    }

    static readonly BodyLook Stone = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.034f, 0.033f, 0.035f), Pale = new(0.150f, 0.143f, 0.138f), Dust = new(0.115f, 0.108f, 0.100f) }, Metal = BodyLook.Of(BodyStuff.Metal) with { Dark = new(0.014f, 0.0145f, 0.017f), Pale = new(0.092f, 0.089f, 0.088f), Dust = new(0.050f, 0.047f, 0.044f), Shine = 0.42f, Edge = 1.1f }, Rubble = BodyLook.Of(BodyStuff.Rubble) with { Dark = new(0.068f, 0.064f, 0.062f), Pale = new(0.225f, 0.210f, 0.192f), Dust = new(0.175f, 0.160f, 0.142f) };

    public override IEnumerable<SpaceBody> Bodies()
    {
        SpaceForm twins = null, gate = null, mountain = null; var few = new SpaceForm[9]; var little = new SpaceForm[9]; System.Threading.Tasks.Parallel.For(0, 22, i => { if (i == 21) _ = World.Value; else if (i == 0) twins = BeltForms.Twins(1, 66); else if (i == 1) gate = BeltForms.Gate(1, 66); else if (i == 2) mountain = SpaceForms.Rock(7, 70, new Vector3(1.15f, 0.72f, 0.80f)); else { int k = (i - 3) % 9; float fine = i < 12 ? 23 : 9; (i < 12 ? few : little)[k] = (k % 3) switch { 0 => SpaceForms.Rock(20 + k, fine), 1 => SpaceForms.Metal(20 + k, fine), _ => SpaceForms.Rubble(20 + k, fine) }; } });
        BodyStuff Stuff(int k) => (k % 3) switch { 0 => BodyStuff.Stone, 1 => BodyStuff.Metal, _ => BodyStuff.Rubble }; BodyLook Look(int k) => (k % 3) switch { 0 => Stone, 1 => Metal, _ => Rubble };
        var big = new[] { new SpaceBody(twins, BodyStuff.Rubble, new(-2900, -90, 100), 1450, new(0.1f, 1.15f, 0.08f)) { Kind = "large", Look = Rubble }, new SpaceBody(gate, BodyStuff.Metal, new(2150, -60, -2050), 1250, new(0.05f, 0.35f, 0)) { Kind = "large", Look = Metal }, new SpaceBody(mountain, BodyStuff.Stone, new(1950, -120, 2300), 1200, new(0.15f, -0.5f, 0.1f)) { Kind = "large", Look = Stone } };
        foreach (var b in big) yield return b;
        // the rest: thrown in pairs, one north and one south, never into a lane
        var taken = big.Select(b => (At: new Vector2(b.At.X, b.At.Z), R: b.Size)).ToList(); var r = SpaceLook.Rng(77); int k2 = 0;
        foreach (var (many, low, high, room, kind) in new[] { (9, 330f, 620f, 900f, "medium"), (19, 70f, 150f, 420f, "small") })
            for (int i = 0; i < many; i++) for (int tries = 0; tries < 900; tries++)
            {
                float x = (float)(r() * 2 - 1) * 6900, z = -(float)r() * 6300, size = low + (high - low) * (float)Math.Pow(r(), 1.6), e = 0.88f + 0.24f * (float)r(); var a = new Vector2(x, z); var b = new Vector2(x + ((float)r() - 0.5f) * 500, -z + ((float)r() - 0.5f) * 500);
                bool Free(Vector2 p) => p.Length() < 7000 && taken.All(t => (t.At - p).Length() > t.R + size + room) && !Lane(p, size); if (!Free(a) || !Free(b) || (a - b).Length() < size * 2 + room) continue;
                foreach (var (p, s) in new[] { (a, size), (b, size * e) }) { taken.Add((p, s)); int f = (k2 * 5 + 1) % 9; yield return new SpaceBody((s > 250 ? few : little)[f], Stuff(f), At(Aside(p, s), s, k2), s, new Vector3(k2 * 1.3f, k2 * 2.1f, k2 * 0.7f)) { Kind = kind, Look = Look(f) }; k2++; } break;
            }
    }
    static Vector3 At(Vector2 p, float size, int n) => new(p.X, -0.12f * size + 20 * MathF.Sin(n), p.Y);

    /// <summary>
    /// A rock that was thrown beside a lane, but too near for an Edict (2,964 m: in its 22 km field it wants 1.7 km free on each side of its middle), goes straight away from the lane. In that field places lie 22/15 as far out and rocks are 1.2 times as big.
    /// </summary>
    static Vector2 Aside(Vector2 p, float size)
    {
        float room = (1700 + 1.2f * size) * 15 / 22;
        for (int i = 0; i < 6; i++)
        {
            float round = new Vector2(p.X / 5100, p.Y / 5200).Length(), off = (round - 1) * 5150; if (MathF.Abs(off) < room) p *= (1 + MathF.CopySign(room, off) / 5150) / round;
            float middle = 250 * MathF.Sin(p.Y / 1800), aside = p.X - middle; if (MathF.Abs(aside) < room) p.X = middle + MathF.CopySign(room, aside);
        }
        return p;
    }

    /// <summary>Three lanes for big ships, 1.5 km wide: straight through the middle, and one round each side. No rock is thrown into one.</summary>
    static bool Lane(Vector2 p, float size)
    {
        float room = 750 + size; if (MathF.Abs(p.X - 250 * MathF.Sin(p.Y / 1800)) < room) return true; if (new Vector2(p.X, MathF.Max(0, MathF.Abs(p.Y) - 5600)).Length() < 1500 + size && MathF.Abs(p.Y) > 5000) return true;
        return MathF.Abs(new Vector2(p.X / 5100, p.Y / 5200).Length() - 1) * 5150 < room;
    }

    public override (Vector3 Colour, float Dense)? High => (new(0.074f, 0.060f, 0.045f), 28);
    public override IEnumerable<StrewnLook> Strewn()
    {
        BodyLook Dim(BodyLook l, float k) => l with { Dark = l.Dark * k, Pale = l.Pale * k, Dust = l.Dust * k }; SpaceForm a = SpaceForms.Rock(41, 5.5f), b = SpaceForms.Rubble(42, 5.5f), c = SpaceForms.Metal(43, 5.5f), d = SpaceForms.Rock(44, 1.8f);
        // nothing down there may look as if it stood in a ship's way: pebbles close under the ships, and what is larger lies deep, dark and half gone, most of it in the stream of dust
        var on = new Vector2(Sun.Way.X, Sun.Way.Z).Normalized(); var side = new Vector2(-on.Y, on.X);
        Vector3 Clear(Vector3 p) => BeltWorld.Before(p) ? new(-p.X, p.Y, -p.Z) : p; // whatever would hang before the hollow world hangs on the other side, in the dust
        (Vector3, float) Deep(Func<double> r, float big) { float down = 2200 + 6200 * (float)Math.Pow(r(), 1.2), most = big * Mathf.Clamp((down - 400) / 2600, 0.15f, 1), wide = 11000 + down * 0.9f; var p = on * (float)(r() * 2 - 1) * wide + side * (r() < 0.75 ? -(0.20f + 0.75f * (float)r()) : (float)r()) * wide; return (Clear(new Vector3(p.X, -down, p.Y)), 26 + most * (float)Math.Pow(r(), 2.6)); }
        var ink = new Vector3(0.0040f, 0.0026f, 0.0064f); var haze = (-2200f, 6500f);
        yield return new StrewnLook(a, BodyStuff.Stone, StrewnLook.Strew(52, 61, r => Deep(r, 170))) { InSky = true, Look = Dim(Stone, 0.22f), Haze = haze, HazeInk = ink };
        yield return new StrewnLook(b, BodyStuff.Rubble, StrewnLook.Strew(36, 62, r => Deep(r, 170))) { InSky = true, Look = Dim(Rubble, 0.15f), Haze = haze, HazeInk = ink };
        yield return new StrewnLook(c, BodyStuff.Metal, StrewnLook.Strew(24, 63, r => Deep(r, 150))) { InSky = true, Look = Dim(Metal, 0.26f), Haze = haze, HazeInk = ink };
        // the belt goes on for ever: thousands of them, a band towards the sun, denser and paler there, till they are grains in the light
        SpaceForm[] far = [SpaceForms.Rock(45, 1.5f, new Vector3(1.35f, 0.70f, 0.85f), 1), SpaceForms.Rubble(46, 1.5f), SpaceForms.Metal(47, 1.6f)], large = [SpaceForms.Rock(48, 5.5f, sharp: 1), SpaceForms.Rubble(49, 5), SpaceForms.Metal(50, 5)];
        for (int part = 0; part < 5; part++)
        {
            float t = part / 4f; int many = 520 + 400 * part; var dust = new Vector3(0.0022f, 0.0020f, 0.0024f).Lerp(new Vector3(0.060f, 0.042f, 0.014f), t * t);
            foreach (bool great in new[] { false, true })
                yield return new StrewnLook((great ? large : far)[part % 3], part % 3 == 2 ? BodyStuff.Metal : BodyStuff.Stone, StrewnLook.Strew(great ? many / 32 : many, 70 + part + (great ? 9 : 0), r =>
                {
                    float down = great ? 9000 + 26000 * (float)r() : 5000 + 34000 * (float)Math.Pow(r(), 0.8), along = -1.5f + 0.62f * (part + (float)r()), across = (0.24f + 0.05f * part) * (float)(r() + r() + r() - 1.5) * 1.5f - 0.10f * MathF.Sin(along * 1.7f) - Stones; var p = on * along + side * across;
                    return (Clear(new Vector3(p.X * down, -down, p.Y * down)), (great ? 90 + 260 * (float)Math.Pow(r(), 3) : 16 + 70 * (float)Math.Pow(r(), 2)) * (0.35f + down / 15000));
                }, 0.8f)) { InSky = true, Look = Dim(part % 3 == 2 ? Metal : Stone, 0.24f + 0.10f * t), Haze = great ? (0, 100000) : (0, 66000), HazeInk = dust };
        }
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(900, 64, r => (new Vector3((float)(r() * 2 - 1) * 12000, -110 - 600 * (float)(r() * r()), (float)(r() * 2 - 1) * 12000), 4 + 24 * (float)Math.Pow(r(), 3)))) { Look = Dim(Stone, 0.42f), Haze = haze, HazeInk = ink };
    }

    public override void More(Node3D root, SpaceSeen seen) { BeltWorld.Lie(root, seen, World.Value); root.AddChild(new SpaceShafts(seen, new Vector3(0.315f, 0.236f, 0.066f), 0.13f, 160, 1, 1700, bank: (-5400, -900), feet: 1300)); }
    /// <summary>What the belt was, once.</summary>
    static readonly Lazy<(SpaceForm Stone, Mesh Gems, (Vector3 At, float Wide)[] Hides)> World = new(() => BeltWorld.Form(3, 52));
}
