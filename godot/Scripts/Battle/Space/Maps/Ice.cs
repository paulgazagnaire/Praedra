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
    public override string Words => "Streets of ice that meet in one open square. Whoever comes out of a street first is shot at from all sides.";
    public override SunLook Sun => new() { From = 318, Up = 23, Colour = new(1.0f, 0.99f, 0.97f), Strength = 1.25f, Above = new(0.080f, 0.105f, 0.125f), Below = new(0.050f, 0.105f, 0.115f) };
    public override GasLook Gas => new() { Deep = new(0.0012f, 0.0105f, 0.0135f), Middle = new(0.0075f, 0.0440f, 0.0500f), Bright = new(0.300f, 0.400f, 0.405f), Open = 0.70f, Banks = 0.85f, Shore = 0.10f, Low = 360, Amount = 0.75f, Seed = 3, Veils = 0.45f, VeilColour = new(0.040f, 0.034f, 0.034f), Fade = 0.0050f };

    static readonly BodyLook Look = BodyLook.Of(BodyStuff.Ice) with { Glow = new Vector3(0.03f, 0.27f, 0.29f) };

    public override void Sky(SpaceSky sky)
    {
        // the comet's two tails: one of dust, cream, broad and bent, and one of light gas, thin and straight; both stream away from the sun
        var away = -new Vector3(sky.Sun.Way.X, 0, sky.Sun.Way.Z).Normalized(); var side = away.Cross(Vector3.Up);
        sky.Far = d =>
        {
            var p = new Vector2(d.X, d.Z) / -d.Y; float along = p.X * away.X + p.Y * away.Z, across = p.X * side.X + p.Y * side.Z; var q = new Vector3(along * 0.5f, across * 2.6f, 3);
            float bent = across + 0.22f * along * along, dust = MathF.Exp(-MathF.Pow((bent - 0.55f) / (0.42f + 0.18f * along), 2)) * (0.35f + 1.1f * SpaceNoise.Cloud(q * 1.6f, 6)), thread = SpaceNoise.Ridge(new Vector3(along * 0.35f, across * 5.5f, 9), 5), gas = MathF.Exp(-MathF.Pow((across + 0.65f) / 0.30f, 2)) * (0.25f + 1.6f * thread * thread);
            return new Vector3(0.0010f, 0.0014f, 0.0020f) + new Vector3(0.080f, 0.060f, 0.046f) * dust + new Vector3(0.006f, 0.030f, 0.034f) * gas;
        };
        sky.Stars = new StarsLook { Bright = 1.3f }; sky.StarsSeen = _ => 1;
    }

    // ---------------------------------------------------------------- the plate

    /// <summary>A piece lies between two cracks (degrees from the east over the north). Shift: how far it has gone from its place, kilometres east and north; Turn: degrees; Lean: degrees it is tilted, about which side.</summary>
    sealed record Piece(float From, float To, float East, float North, float Turn = 0, float Lean = 0, float About = 0);
    static readonly Piece[] Pieces = [new(0, 90, 1.10f, 0.62f, -2), new(90, 150, -1.10f, 1.02f, 3), new(150, 210, -1.42f, 0, -1.5f), new(210, 270, -1.08f, -1.00f, -3, 6.5f, 200), new(270, 318, 1.08f, -0.86f, 2), new(318, 360, 1.36f, -0.60f, -1)];

    static float Shore(Vector2 whole, Piece k)
    {
        float r = whole.Length(), a = MathF.Atan2(whole.Y, whole.X); var ring = new Vector3(MathF.Cos(a), MathF.Sin(a), 0);
        float outer = 3.45f + 0.35f * MathF.Cos(a * 2) + 0.40f * SpaceForm.Wave(ring * 1.6f + Vector3.One * 5, 411) + 0.16f * SpaceForm.Wave(ring * 5 + Vector3.One * 5, 412), inner = 1.12f + 0.25f * SpaceForm.Wave(ring * 1.9f + Vector3.One * 9, 413); // the plate's rim, and the middle that went to pieces
        return Math.Max(Math.Max(r - outer, inner - r), Math.Max(-IceForms.Crack(whole, k.From, (int)k.From), IceForms.Crack(whole, k.To, (int)k.To % 360)));
    }

    public override IEnumerable<SpaceBody> Bodies()
    {
        var floes = new SpaceBody[Pieces.Length]; var bergs = new SpaceForm[4];
        Parallel.For(0, Pieces.Length + bergs.Length, i =>
        {
            if (i >= Pieces.Length) { int b = i - Pieces.Length; bergs[b] = IceForms.Berg(b + 1, 30, b == 3 ? new Vector3(1.35f, 0.45f, 0.8f) : null); return; }
            var k = Pieces[i]; Vector2 low = new(9, 9), high = new(-9, -9); for (float y = -4.6f; y < 4.6f; y += 0.05f) for (float x = -4.6f; x < 4.6f; x += 0.05f) { var q = new Vector2(x, y); if (Shore(q, k) < 0.05f) { low = low.Min(q); high = high.Max(q); } }
            var middle = (low + high) / 2; var form = IceForms.Floe(i + 1, q => Shore(q, k), middle, (high - low) / 2 + Vector2.One * 0.1f, 0.095f, -0.42f, 46); float about = Mathf.DegToRad(k.About), lean = Mathf.DegToRad(k.Lean);
            floes[i] = new SpaceBody(form, BodyStuff.Ice, new Vector3(middle.X + k.East, k.Lean > 0 ? -0.015f : -0.008f, -middle.Y - k.North) * 1000, 1000, new Vector3(lean * MathF.Sin(about), Mathf.DegToRad(k.Turn), -lean * MathF.Cos(about))) { Kind = "large", Look = Look };
        });
        foreach (var f in floes) yield return f;
        (float x, float z, float size, int f)[] few = [(-6000, -2300, 420, 0), (-5900, 2600, 360, 1), (6300, -1500, 400, 2), (6250, 1700, 430, 0), (-4300, -5000, 330, 3), (-4100, 5100, 350, 2), (4300, -4900, 380, 1), (4400, 4800, 340, 3), (-2300, -5600, 150, 1), (-2500, 5500, 140, 0), (2700, -5700, 130, 2), (2600, 5800, 150, 1), (-650, -600, 95, 2), (800, 500, 110, 0), (-300, 900, 70, 1)]; int n = 0;
        foreach (var (x, z, size, f) in few) { yield return new SpaceBody(bergs[f], BodyStuff.Ice, new Vector3(x, -0.1f * size, z), size, new Vector3(0.25f * MathF.Sin(n * 1.7f), n * 2.1f, 0.25f * MathF.Cos(n * 2.3f))) { Kind = size > 180 ? "medium" : "small", Look = Look }; n++; }
    }

    public override IEnumerable<StrewnLook> Strewn()
    {
        var chip = IceForms.Berg(11, 2.2f); var plate = IceForms.Berg(12, 6, new Vector3(1.25f, 0.26f, 0.9f)); var heart = IceForms.Berg(13, 44, new Vector3(1.3f, 0.7f, 0.9f)); var deep = Look with { Glow = Vector3.Zero, Dark = Look.Dark * 0.5f, Pale = Look.Pale * 0.5f, Dust = Look.Dust * 0.5f, Inside = Look.Inside * 0.7f }; var ink = new Vector3(0.0035f, 0.013f, 0.016f);
        // far below, half gone in the dark: the heart of the comet, and all that came off it
        yield return new StrewnLook(heart, BodyStuff.Ice, [new Transform3D(Basis.FromEuler(new Vector3(0.3f, 0.7f, 0.25f)) * Basis.FromScale(Vector3.One * 6200), new Vector3(9500, -21000, -7000))]) { Look = deep with { Tile = 5200 }, Haze = (3000, 34000), HazeInk = ink };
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
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/ice_vapour"), RenderPriority = -55 }; seen.Dress(m); m.SetShaderParameter("streams", Streams(seen.Bodies, seen.Sun.Way)); m.SetShaderParameter("wide", Laid / SpaceLook.Unit);
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(Laid, Laid), SubdivideDepth = 8, SubdivideWidth = 8 }, Position = new Vector3(0, -75, 0), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        root.AddChild(new SpaceShafts(seen, new Vector3(0.060f, 0.100f, 0.105f), 0.4f, 110, 1, 2800));
    }
}
