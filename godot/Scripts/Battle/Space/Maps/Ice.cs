using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>A comet that broke like a plate: six great floes that would still fit into each other, streets between them, an open square in the middle. A small hard white sun drives long streams of vapour off all of them, the same way.</summary>
public sealed class Ice : SpaceMap
{
    public override string Id => "ice";
    public override string Title => "The Ice Field";
    public override string Words => "Streets of ice meet in one open square.";
    public override SunLook Sun => new() { From = 318, Up = 23, Colour = new(1.0f, 0.965f, 0.915f), Strength = 1.30f, Above = new(0.080f, 0.105f, 0.125f), Below = new(0.050f, 0.105f, 0.115f) };
    public override GasLook Gas => new() { Deep = new(0.0006f, 0.0070f, 0.0092f), Middle = new(0.0050f, 0.0470f, 0.0560f), Bright = new(0.245f, 0.430f, 0.450f), Open = 0.90f, Banks = 0.70f, Shore = 0.16f, Low = 520, Amount = 0.50f, Seed = 3, Veils = 0.30f, VeilColour = new(0.050f, 0.040f, 0.034f), Fade = 0.0050f };

    static readonly BodyLook Look = BodyLook.Of(BodyStuff.Ice) with { Glow = new Vector3(0.03f, 0.27f, 0.29f) };

    public override void Sky(SpaceSky sky)
    {
        // the comet's two tails: one of dust, cream, broad and bent, and one of light gas, thin and straight; both stream away from the sun
        var away = -new Vector3(sky.Sun.Way.X, 0, sky.Sun.Way.Z).Normalized(); var side = away.Cross(Vector3.Up);
        sky.Far = d =>
        {
            var p = new Vector2(d.X, d.Z) / -d.Y; float along = p.X * away.X + p.Y * away.Z, across = p.X * side.X + p.Y * side.Z; var q = new Vector3(along * 0.5f, across * 2.6f, 3);
            float bent = across + 0.22f * along * Math.Abs(along), from = Mathf.SmoothStep(-0.5f, 0.5f, along), threads = SpaceNoise.Ridge(new Vector3(along * 0.5f, bent * 4.2f, 5), 5), dust = from * MathF.Exp(-MathF.Pow((bent - 0.50f) / (0.20f + 0.10f * Math.Max(0, along)), 2)) * (0.05f + 1.5f * MathF.Pow(SpaceNoise.Cloud(q * 2.2f, 6), 2.6f) + 1.1f * threads * threads * threads), thread = SpaceNoise.Ridge(new Vector3(along * 0.35f, across * 5.5f, 9), 5), gas = from * MathF.Exp(-MathF.Pow((across + 0.55f) / 0.24f, 2)) * (0.1f + 1.7f * thread * thread);
            return new Vector3(0.0004f, 0.0007f, 0.0011f) + new Vector3(0.090f, 0.066f, 0.049f) * dust + new Vector3(0.006f, 0.034f, 0.038f) * gas;
        };
        sky.Stars = new StarsLook { Bright = 1.3f }; sky.StarsSeen = _ => 1;
        if (sky.Over != null) { sky.Add(new SpacePlanet { Home = true, At = new Vector3(-27000, -78000, -34000), Radius = 13500, HomeBright = 0.60f, NightLost = 0.8f }); sky.Add(new SpaceMoon { At = new Vector3(-9500, -74000, -26000), Radius = 1700 }); } // across from the tails
    }

    // ---------------------------------------------------------------- the plate

    /// <summary>A piece lies between two cracks (degrees from the east over the north). Peaks: towers of ice pushed up on it, kilometres high. Shift: how far it has gone from its place, kilometres east and north; Turn: degrees; Snow: 1 all under snow, -1 swept bare; Lean: degrees it is tilted, about which side.</summary>
    sealed record Piece(float From, float To, float East, float North, float Turn = 0, float Lean = 0, float About = 0, float Peaks = 0, float Snow = 0);
    // An Edict (2,964 m) turns only where 1.6 km are free on each side of its middle. In its 22 km field the street from start to start and one branch to each side, south of the west and of the east floe, have that: nothing may stand in the square. In the 15 km field every street is at least 1.3 km wide: at 1.02 km a Mandate (900 m) went in and could not turn any more.
    static readonly Piece[] Pieces = [new(0, 90, 1.15f, 0.90f, -2, Peaks: 0.13f), new(90, 150, -1.15f, 1.49f, 3, Snow: 1), new(150, 210, -1.54f, 0, -1.5f, Peaks: 0.20f), new(210, 270, -1.13f, -1.40f, -3, 6.5f, 200, Snow: -1), new(270, 318, 1.18f, -1.26f, 2), new(318, 360, 1.56f, -0.50f, -1)];

    static float Shore(Vector2 whole, Piece k)
    {
        float r = whole.Length(), a = MathF.Atan2(whole.Y, whole.X); var ring = new Vector3(MathF.Cos(a), MathF.Sin(a), 0);
        float outer = 4.05f + 0.55f * MathF.Cos(a * 2) + 0.45f * SpaceForm.Wave(ring * 1.6f + Vector3.One * 5, 411) + 0.10f * SpaceForm.Wave(ring * 5 + Vector3.One * 5, 412), inner = 1.35f + 0.30f * SpaceForm.Wave(ring * 1.9f + Vector3.One * 9, 413); // the plate's rim, and the middle that went to pieces
        return Math.Max(Math.Max(r - outer, inner - r), Math.Max(-IceForms.Crack(whole, k.From, (int)k.From), IceForms.Crack(whole, k.To, (int)k.To % 360)));
    }

    public override IEnumerable<SpaceBody> Bodies()
    {
        var floes = new SpaceBody[Pieces.Length]; var bergs = new SpaceForm[8];
        Parallel.For(0, Pieces.Length + bergs.Length, i =>
        {
            if (i >= Pieces.Length) { int b = i - Pieces.Length; bergs[b] = IceForms.Berg(b % 4 + 1, b < 4 ? 22 : 10, b % 4 == 3 ? new Vector3(1.35f, 0.45f, 0.8f) : null); return; }
            var k = Pieces[i]; Vector2 low = new(9, 9), high = new(-9, -9); for (float y = -5.6f; y < 5.6f; y += 0.05f) for (float x = -5.6f; x < 5.6f; x += 0.05f) { var q = new Vector2(x, y); if (Shore(q, k) < 0.05f) { low = low.Min(q); high = high.Max(q); } }
            var middle = (low + high) / 2; var form = IceForms.Floe(i + 1, q => Shore(q, k), middle, (high - low) / 2 + Vector2.One * 0.1f, 0.095f, -0.42f, 46, k.Peaks, k.Snow); float about = Mathf.DegToRad(k.About), lean = Mathf.DegToRad(k.Lean);
            floes[i] = new SpaceBody(form, BodyStuff.Ice, new Vector3(middle.X + k.East, k.Lean > 0 ? -0.015f : -0.008f, -middle.Y - k.North) * 1000, 1000, new Vector3(lean * MathF.Sin(about), Mathf.DegToRad(k.Turn), -lean * MathF.Cos(about))) { Kind = "large", Look = Look };
        });
        foreach (var f in floes) yield return f;
        (float x, float z, float size, int f)[] few = [(-6500, -2900, 380, 0), (-6400, 3100, 340, 1), (6700, -2300, 330, 2), (6650, 2100, 360, 0), (-4500, -5500, 300, 3), (-4600, 5300, 320, 2), (4700, -5400, 340, 1), (5600, 4750, 300, 3), (-2300, -6000, 130, 1), (-2500, 5900, 130, 0), (2900, -6100, 120, 2), (2800, 6200, 130, 1), (-6050, -3500, 95, 2), (6250, -2900, 110, 0), (-6000, 3750, 70, 1)]; int n = 0;
        foreach (var (x, z, size, f) in few) { yield return new SpaceBody(bergs[size > 180 ? f : f + 4], BodyStuff.Ice, new Vector3(x, -0.1f * size, z), size, new Vector3(0.25f * MathF.Sin(n * 1.7f), n * 2.1f, 0.25f * MathF.Cos(n * 2.3f))) { Kind = size > 180 ? "medium" : "small", Look = Look }; n++; }
    }

    public override (Vector3 Colour, float Dense)? High => (new(0.075f, 0.100f, 0.106f), 22);
    public override IEnumerable<StrewnLook> Strewn()
    {
        var chip = IceForms.Berg(11, 1.7f); var plate = IceForms.Berg(12, 4, new Vector3(1.25f, 0.26f, 0.9f)); var heart = RingForms.Shepherd(5, 28); var deep = Look with { Glow = Vector3.Zero, Dark = Look.Dark * 0.5f, Pale = Look.Pale * 0.5f, Dust = Look.Dust * 0.5f, Inside = Look.Inside * 0.45f }; var ink = new Vector3(0.0035f, 0.013f, 0.016f);
        // far below, half gone in the dark: the heart of the comet, and all that came off it
        yield return new StrewnLook(heart, BodyStuff.Stone, [new Transform3D(Basis.FromEuler(new Vector3(0.5f, 0.9f, 0.35f)) * Basis.FromScale(Vector3.One * 5600), new Vector3(10800, -24000, -11500))]) { Look = BodyLook.Of(BodyStuff.Stone) with { Tile = 4200, Dark = new(0.007f, 0.0075f, 0.009f), Pale = new(0.040f, 0.041f, 0.046f), Dust = new(0.058f, 0.060f, 0.066f), Dusty = 0.6f }, Haze = (9000, 70000), HazeInk = new Vector3(0.0060f, 0.0080f, 0.0085f) };
        yield return new StrewnLook(plate, BodyStuff.Ice, StrewnLook.Strew(420, 51, r => { float down = 800 + 9000 * (float)Math.Pow(r(), 1.4); return (new Vector3((float)(r() * 2 - 1) * (11000 + down), -down, (float)(r() * 2 - 1) * (11000 + down)), 40 + 420 * (float)Math.Pow(r(), 3) * Mathf.Clamp(down / 3000, 0.2f, 1)); }, 0.8f)) { Look = deep, Haze = (500, 9000), HazeInk = ink };
        yield return new StrewnLook(chip, BodyStuff.Ice, StrewnLook.Strew(1500, 52, r => (new Vector3((float)(r() * 2 - 1) * 12000, -120 - 900 * (float)(r() * r()), (float)(r() * 2 - 1) * 12000), 4 + 20 * (float)Math.Pow(r(), 3)))) { Look = deep, Haze = (500, 6000), HazeInk = ink };
    }

    // ---------------------------------------------------------------- the vapour

    const float Laid = 32000; const int Px = 512;
    /// <summary>How much vapour there is where: it leaves the ice, thins out and spreads. The picture lies along the wind, so one sweep along its rows is enough.</summary>
    static ImageTexture Streams(IEnumerable<SpaceBody> bodies, Vector3 sun)
    {
        var wind = -new Vector2(sun.X, sun.Z).Normalized(); var side = new Vector2(-wind.Y, wind.X); var ice = new float[Px * Px]; float cell = Laid / Px;
        foreach (var b in bodies) { var place = b.Place; foreach (var v in b.Form.V) { var p = place * v; if (p.Y < -200) continue; var q = new Vector2(p.X, p.Z); int x = (int)((q.Dot(wind) / Laid + 0.5f) * Px), y = (int)((q.Dot(side) / Laid + 0.5f) * Px); if (x >= 0 && y >= 0 && x < Px && y < Px) ice[y * Px + x] = 1; } }
        var row = new float[Px]; var next = new float[Px]; var all = new byte[Px * Px]; float keeps = MathF.Exp(-cell / 3600);
        for (int x = 0; x < Px; x++)
        {
            for (int y = 0; y < Px; y++) { float near = (row[Math.Max(y - 1, 0)] + row[Math.Min(y + 1, Px - 1)]) / 2, on = ice[y * Px + x]; next[y] = Math.Min(1, (row[y] * 0.86f + near * 0.14f) * keeps + on * 0.055f); all[y * Px + x] = (byte)(255 * next[y] * (1 - 0.75f * on)); }
            (row, next) = (next, row);
        }
        return ImageTexture.CreateFromImage(Image.CreateFromData(Px, Px, false, Image.Format.R8, all));
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/ice_vapour") }; seen.Dress(m); m.Put("streams", Streams(seen.Bodies, seen.Sun.Way)); m.Put("wide", Laid / SpaceLook.Unit);
        var sheet = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(Laid, Laid), SubdivideDepth = 8, SubdivideWidth = 8 }, Position = new Vector3(0, -75, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; sheet.MaterialOverride = SpaceDots.Lay(sheet, seen, m, -55); root.AddChild(sheet);
        root.AddChild(new SpaceShafts(seen, new Vector3(0.060f, 0.100f, 0.105f), 0.16f, 110, 1, 2800));
    }
}
