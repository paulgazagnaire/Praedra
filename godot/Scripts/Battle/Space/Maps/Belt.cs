using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>The thick of an asteroid belt: umber dust, long shafts of light, three great rocks and sixty small ones of stone, metal and rubble.</summary>
public sealed class Belt : SpaceMap
{
    public override string Id => "belt";
    public override string Title => "The Belt";
    public override string Words => "Cover everywhere, never more than a mile away, and three wide lanes for the big ships.";
    public override SunLook Sun => new() { From = 304, Up = 18, Colour = new(1.0f, 0.90f, 0.74f), Strength = 1.2f, Above = new(0.090f, 0.075f, 0.098f), Below = new(0.095f, 0.066f, 0.052f) };
    public override GasLook Gas => new() { Deep = new(0.0120f, 0.0078f, 0.0096f), Middle = new(0.052f, 0.034f, 0.026f), Bright = new(0.200f, 0.142f, 0.092f), Open = 0.60f, Banks = 0.9f, Shore = 0.13f, Low = 260, Amount = 0.95f, Seed = 8, Veils = 0.75f, VeilColour = new(0.034f, 0.019f, 0.050f), Fade = 0.0050f };

    public override void Sky(SpaceSky sky)
    {
        sky.Far = SpaceSky.Plain(new Vector3(0.040f, 0.024f, 0.017f), new Vector3(0.024f, 0.012f, 0.044f), 14, 1.2f).Far;
        sky.Add(new SpaceMoon { At = new Vector3(30000, -60000, -34000), Radius = 5200, Seed = 8, Colours = [Ink.Of("#3a2c2c"), Ink.Of("#7a6152"), Ink.Of("#b79c7c")] });
    }

    static readonly BodyLook Stone = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.060f, 0.050f, 0.043f), Pale = new(0.20f, 0.165f, 0.13f), Dust = new(0.17f, 0.135f, 0.10f) }, Metal = BodyLook.Of(BodyStuff.Metal), Rubble = BodyLook.Of(BodyStuff.Rubble) with { Dark = new(0.115f, 0.100f, 0.085f), Pale = new(0.31f, 0.27f, 0.22f), Dust = new(0.25f, 0.21f, 0.165f) };

    public override IEnumerable<SpaceBody> Bodies()
    {
        SpaceForm twins = null, gate = null, mountain = null; var few = new SpaceForm[9]; System.Threading.Tasks.Parallel.For(0, 12, i => { if (i == 0) twins = BeltForms.Twins(1, 66); else if (i == 1) gate = BeltForms.Gate(1, 66); else if (i == 2) mountain = SpaceForms.Rock(7, 70, new Vector3(1.15f, 0.72f, 0.80f)); else { int k = i - 3; few[k] = (k % 3) switch { 0 => SpaceForms.Rock(20 + k, 26), 1 => SpaceForms.Metal(20 + k, 26), _ => SpaceForms.Rubble(20 + k, 28) }; } });
        BodyStuff Stuff(int k) => (k % 3) switch { 0 => BodyStuff.Stone, 1 => BodyStuff.Metal, _ => BodyStuff.Rubble }; BodyLook Look(int k) => (k % 3) switch { 0 => Stone, 1 => Metal, _ => Rubble };
        var big = new[] { new SpaceBody(twins, BodyStuff.Rubble, new(-2900, -90, 100), 1450, new(0.1f, 1.15f, 0.08f)) { Kind = "large", Look = Rubble }, new SpaceBody(gate, BodyStuff.Metal, new(2150, -60, -2050), 1250, new(0.05f, 0.35f, 0)) { Kind = "large", Look = Metal }, new SpaceBody(mountain, BodyStuff.Stone, new(1950, -120, 2300), 1200, new(0.15f, -0.5f, 0.1f)) { Kind = "large", Look = Stone } };
        foreach (var b in big) yield return b;
        // the rest: thrown in pairs, one north and one south, never into a lane
        var taken = big.Select(b => (At: new Vector2(b.At.X, b.At.Z), R: b.Size)).ToList(); var r = SpaceLook.Rng(77); int k2 = 0;
        foreach (var (many, low, high, room, kind) in new[] { (9, 330f, 620f, 900f, "medium"), (20, 90f, 190f, 420f, "small") })
            for (int i = 0; i < many; i++) for (int tries = 0; tries < 900; tries++)
            {
                float x = (float)(r() * 2 - 1) * 6900, z = -(float)r() * 6300, size = low + (high - low) * (float)Math.Pow(r(), 1.6), e = 0.88f + 0.24f * (float)r(); var a = new Vector2(x, z); var b = new Vector2(x + ((float)r() - 0.5f) * 500, -z + ((float)r() - 0.5f) * 500);
                bool Free(Vector2 p) => p.Length() < 7000 && taken.All(t => (t.At - p).Length() > t.R + size + room) && !Lane(p, size); if (!Free(a) || !Free(b) || (a - b).Length() < size * 2 + room) continue;
                foreach (var (p, s) in new[] { (a, size), (b, size * e) }) { taken.Add((p, s)); int f = (k2 * 5 + 1) % 9; yield return new SpaceBody(few[f], Stuff(f), new Vector3(p.X, -0.12f * s + 20 * MathF.Sin(k2), p.Y), s, new Vector3(k2 * 1.3f, k2 * 2.1f, k2 * 0.7f)) { Kind = kind, Look = Look(f) }; k2++; } break;
            }
    }
    /// <summary>Three lanes for big ships, 1.5 km wide: straight through the middle, and one round each side.</summary>
    static bool Lane(Vector2 p, float size)
    {
        float room = 750 + size; if (MathF.Abs(p.X - 250 * MathF.Sin(p.Y / 1800)) < room) return true; if (new Vector2(p.X, MathF.Max(0, MathF.Abs(p.Y) - 5600)).Length() < 1500 + size && MathF.Abs(p.Y) > 5000) return true;
        return MathF.Abs(new Vector2(p.X / 5100, p.Y / 5200).Length() - 1) * 5150 < room;
    }

    public override IEnumerable<StrewnLook> Strewn()
    {
        BodyLook Dim(BodyLook l, float k) => l with { Dark = l.Dark * k, Pale = l.Pale * k, Dust = l.Dust * k }; SpaceForm a = SpaceForms.Rock(41, 6), b = SpaceForms.Rubble(42, 6), c = SpaceForms.Metal(43, 6), d = SpaceForms.Rock(44, 1.8f);
        // nothing down there may look as if it stood in a ship's way: pebbles close under the ships, big rocks only where they are already half gone in the dust
        (Vector3, float) Deep(Func<double> r, float big) { float down = 700 + 7000 * (float)Math.Pow(r(), 1.3), most = big * Mathf.Clamp((down - 400) / 2600, 0.15f, 1); return (new Vector3((float)(r() * 2 - 1) * (11000 + down * 0.9f), -down, (float)(r() * 2 - 1) * (11000 + down * 0.9f)), 30 + most * (float)Math.Pow(r(), 2.2)); }
        var ink = new Vector3(0.020f, 0.0125f, 0.021f); var haze = (200f, 6500f);
        yield return new StrewnLook(a, BodyStuff.Stone, StrewnLook.Strew(170, 61, r => Deep(r, 480))) { Look = Dim(Stone, 0.45f), Haze = haze, HazeInk = ink };
        yield return new StrewnLook(b, BodyStuff.Rubble, StrewnLook.Strew(110, 62, r => Deep(r, 480))) { Look = Dim(Rubble, 0.35f), Haze = haze, HazeInk = ink };
        yield return new StrewnLook(c, BodyStuff.Metal, StrewnLook.Strew(70, 63, r => Deep(r, 420))) { Look = Dim(Metal, 0.5f), Haze = haze, HazeInk = ink };
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(1500, 64, r => (new Vector3((float)(r() * 2 - 1) * 12000, -110 - 600 * (float)(r() * r()), (float)(r() * 2 - 1) * 12000), 4 + 24 * (float)Math.Pow(r(), 3)))) { Look = Dim(Stone, 0.55f), Haze = haze, HazeInk = ink };
    }

    public override void More(Node3D root, SpaceSeen seen) => root.AddChild(new SpaceShafts(seen, new Vector3(0.150f, 0.104f, 0.066f), 0.6f, 160, 1, 2400));
}
