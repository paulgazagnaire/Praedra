using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Night Side: low over a world of cities, at night. Webs of light, dark seas, a storm that flickers, an aurora, and along the edge of the world the line of dawn that comes up slowly.</summary>
public sealed class Night : SkyPlace
{
    public override string Id => "night";
    public override string Title => "Night Side";
    public override string Words => "A city world asleep. Old satellites still blink above it.";
    /// <summary>The light of a moon, and of the cities below.</summary>
    public override SunLook Sun => new() { From = 52, Up = 25, Colour = new(0.68f, 0.76f, 0.80f), Above = new(0.030f, 0.044f, 0.056f), Below = new(0.080f, 0.074f, 0.070f), Fill = new(0.016f, 0.105f, 0.092f) }; // the breath of teal on the side away from the moon is the aurora
    public override GasLook Gas => null; // the sky under it says it all; the sheet cost a third of the picture
    public override bool Pebbles => false;

    SpaceBody[] _solid; public override IEnumerable<SpaceBody> Bodies() => _solid ??= [.. Rocks(), .. Satellites()];
    /// <summary>One big rock and the children that came off it, all in one group; whoever goes round it does not see who waits on the other side.</summary>
    static IEnumerable<SpaceBody> Rocks()
    {
        var look = new BodyLook { Dark = new(0.045f, 0.047f, 0.050f), Pale = new(0.165f, 0.165f, 0.160f), Dust = new(0.125f, 0.125f, 0.120f), Dusty = 0.3f, Edge = 1.0f, Bump = 1.1f };
        yield return new SpaceBody(SpaceForms.Rock(23, 70, new(1.25f, 0.70f, 0.80f)), BodyStuff.Stone, new Vector3(-420, -120, -60), 900, new Vector3(0.12f, 0.55f, 0.16f)) { Kind = "medium", Look = look };
        yield return new SpaceBody(SpaceForms.Rock(95, 44, new Vector3(0.75f, 0.7f, 1.35f)), BodyStuff.Stone, new Vector3(1230, -60, 520), 460, new Vector3(-0.2f, 1.1f, 0.3f)) { Look = look };
        yield return new SpaceBody(SpaceForms.Metal(17, 44), BodyStuff.Metal, new Vector3(900, -50, -1050), 350, new Vector3(0.3f, 2.3f, -0.2f));
        yield return new SpaceBody(SpaceForms.Rubble(41, 40), BodyStuff.Rubble, new Vector3(-350, -30, 1330), 300, new Vector3(0.1f, 3.6f, 0.1f));
        yield return new SpaceBody(SpaceForms.Rock(183, 36), BodyStuff.Stone, new Vector3(-1850, -40, -1180), 230, new Vector3(0.5f, 5.2f, 0.2f)) { Kind = "small", Look = look };
    }
    static readonly (float X, float Z, float Size, int Form, Vector3 Turn)[] Dead =
    [
        (-4350, 2250, 200, 0, new(0.25f, 0.5f, 0.35f)), (4500, -2150, 185, 1, new(-0.5f, 2.2f, 0.2f)), (-2850, -3950, 230, 2, new(0.15f, 1.1f, 0.25f)), (2950, 3850, 210, 0, new(-0.35f, 2.6f, -0.2f)),
        (5700, 1150, 165, 2, new(0.4f, 2.9f, 0.1f)), (-5650, -950, 175, 1, new(-0.7f, 5.6f, 0.1f)), (1650, -4500, 160, 0, new(0.6f, 4.2f, 0.4f)), (-1500, 4650, 190, 2, new(-0.2f, 0.3f, 0.5f)),
    ];
    static IEnumerable<SpaceBody> Satellites()
    {
        var forms = new SpaceForm[3]; Parallel.For(0, 3, i => forms[i] = NightForms.Satellite(i)); var hull = new BodyLook { Dark = new(0.10f, 0.105f, 0.11f), Pale = new(0.36f, 0.36f, 0.34f), Dust = new(0.30f, 0.30f, 0.28f), Dusty = 0.1f, Edge = 0.8f, Shine = 0.8f, Bump = 0.45f, Tile = 130 };
        foreach (var s in Dead) yield return new SpaceBody(forms[s.Form], BodyStuff.Metal, new Vector3(s.X, 0, s.Z), s.Size, s.Turn) { Kind = "small", Look = hull };
    }
    /// <summary>Chips round the rocks: none so big that it would stop a ship.</summary>
    public override IEnumerable<StrewnLook> Strewn()
    {
        yield return new StrewnLook(SpaceForms.Rock(52, 5, sharp: 0.9f), BodyStuff.Stone, StrewnLook.Strew(700, 91, r => { float a = (float)(r() * 6.283), far = 350 + 2300 * (float)Math.Pow(r(), 1.6), up = -(float)(r() * r()) * 700 + 12; return (new Vector3(-150 + far * MathF.Cos(a) * 1.25f, up, 50 + far * MathF.Sin(a) * 0.8f), up > -45 ? 3 + 11 * (float)Math.Pow(r(), 4) : 4 + 24 * (float)Math.Pow(r(), 5)); })) { Drift = new(1.5f, 0, 0.7f) };
    }

    // ---------------------------------------------------------------- the world: kilometres. It is a small world and near, so that it slides under the field
    const float R = 168, High = 26, Lean = 18, Reach = NightLights.Reach; // its middle lies towards a camera at 0 degrees: there one sees over its edge
    static readonly Vector3 Middle = new Vector3(0, -Mathf.Cos(Mathf.DegToRad(Lean)), Mathf.Sin(Mathf.DegToRad(Lean))) * (R + High);

    Vector3[] _fires;
    protected override ImageTexture[] Paint() { (var world, var chains, _fires) = NightLights.World(2560); return [world, NightLights.Lamps(2048), NightLights.Weather(1280), NightLights.Cuts(1280), chains]; }
    /// <summary>The night of a system's own world: its lamps and how many of them, how much of it is sea, its ground in the light of the moon (easier to see where few lamps burn), its clouds, its air in the dawn. How dark all this is, the dawn's place, the moon and the aurora stay as they are.</summary>
    static void World(ShaderMaterial sky, PlanetLook l)
    {
        bool frozen = l.Kind == "ice" && l.Ice > 0.45; bool gas = l.Kind == "gas", city = l.Kind == "city", lava = l.Kind == "lava"; var lamp = SpaceHome.Lamp(l); float people = l.Cities <= 0 ? 0 : (float)Math.Clamp(0.38 + 1.55 * (l.Cities - 0.32), 0.30, 1.0), dark = Math.Clamp(1 - people, 0, 1), haze = (float)Math.Min(1, l.Haze);
        sky.Put("gold", city ? new Vector3(0.72f, 0.80f, 1.0f) : lamp); sky.Put("cream", city ? new Vector3(1.0f, 0.86f, 0.64f) : lamp.Lerp(new Vector3(1.0f, 0.95f, 0.86f), 0.7f)); sky.Put("people", people); sky.Put("every", city ? 0.20f : 0.001f); sky.Put("hilly", 1f); sky.Put("frozen", frozen ? 1f : 0f); sky.Put("floats", gas ? 1f : 0f);
        float ground = 0.0064f * (1 + 2.6f * dark) * (1 + 1.2f * (float)l.Ice);  sky.Put("sea_ink", gas ? SpaceHome.Tone(l.Pal[2], 0.008f) : frozen ? SpaceHome.Tone(Ink.Of(l.HazeCol).Lerp(Ink.Of(l.Pal[4]), 0.4f), ground * 0.9f) : SpaceHome.Tone(l.Pal[0], 0.0040f * (1 + 1.5f * dark), 0.8f)); sky.Put("soil_ink", SpaceHome.Tone(l.Pal[1], ground, 0.55f)); sky.Put("high_ink", SpaceHome.Tone(l.Pal[l.Ice > 0.3 ? 3 : 2], ground * 1.5f, 0.55f));
        sky.Put("shore", gas ? 2f : l.Sea <= 0.01 ? -1f : 0.5025f + 0.55f * ((float)l.Sea - 0.42f)); sky.Put("weather", gas ? 1.6f : l.Kind == "rock" ? 0f : (float)Math.Clamp(l.Clouds / 0.42, 0, 1.6)); sky.Put("cloud_ink", SpaceHome.Tone(gas ? l.Pal[1] : l.HazeCol, 0.0125f * (1 + 0.8f * dark), 0.5f)); if (lava) sky.Put("veins", new Vector3(0.9f, 0.22f, 0.07f) * 0.5f);
        var air = l.HazeCol; sky.Put("dawn_1", new Vector3(1.15f, 0.42f, 0.40f).Lerp(SpaceHome.Tone(air, 0.62f, 0.7f), 0.55f) * (0.35f + 0.65f * haze)); sky.Put("dawn_2", new Vector3(0.16f, 0.13f, 0.30f).Lerp(SpaceHome.Tone(air, 0.16f, 0.8f), 0.6f) * (0.3f + 0.9f * haze)); sky.Put("dawn_0", new Vector3(3.6f, 2.7f, 2.0f).Lerp(SpaceHome.Tone(air, 2.8f, 0.5f), 0.4f)); sky.Put("air_ink", new Vector3(0.030f, 0.085f, 0.085f).Lerp(SpaceHome.Tone(air, 0.07f, 0.75f), 0.6f) * (0.3f + 0.9f * haze));
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var sky = Whole(root, seen, "Maps/night_sky"); sky.Put("world_map", Pictures[0]); sky.Put("city_map", Pictures[1]); sky.Put("weather_map", Pictures[2]); sky.Put("cut_map", Pictures[3]); sky.Put("chain_map", Pictures[4]); sky.Put("chain_at", NightLights.Mid); sky.Put("chain_reach", NightLights.Near); sky.Put("fires", _fires); sky.Put("middle", Middle); sky.Put("radius", R); sky.Put("reach", Reach); sky.Put("dawn_at", Towards(-24, 0)); Flashes(sky, seen, Flash); if (seen.Over is { } world) World(sky, world);
        // the one lamp of every satellite: two short flashes, then dark
        var dead = Satellites().ToArray(); for (int i = 0; i < Dead.Length; i++)
        {
            var s = Dead[i]; var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_cloud_star"), RenderPriority = 2 }; float wide = 230 * (seen.Wide ? WideSizes : 1);
            root.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * wide * 2 }, Position = SpaceGlow.Place(dead[i], seen) * NightForms.LampAt[s.Form], MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 2, ExtraCullMargin = wide }); float shift = 0.83f * i, every = 2.7f + 0.13f * i;
            seen.Each += q => { float t = Mathf.PosMod(q.Now + shift, every), b = MathF.Exp(-t * 9) + (t > 0.28f ? MathF.Exp(-(t - 0.28f) * 9) : 0); m.Put("colour", new Vector3(1.0f, 0.93f, 0.80f) * (0.05f + 1.6f * b)); };
        }
        // the aurora: long folded curtains of light, standing between the world and the field
        (Vector2[] Path, float Low, float Tall, float Bright, Vector3 Foot, Vector3 Top)[] all =
        [
            ([new(-26, -7), new(-15, -11), new(-6, -7.5f), new(3, -11.5f), new(12, -8.5f), new(26, -14)], -10.5f, 5.2f, 1.0f, new(0.10f, 0.80f, 0.62f), new(0.34f, 0.16f, 0.62f)),
            ([new(-24, -13), new(-12, -16), new(-1, -14.5f), new(9, -18.5f), new(22, -18)], -12f, 5.5f, 0.6f, new(0.08f, 0.62f, 0.60f), new(0.42f, 0.14f, 0.46f)),
            ([new(9, 22), new(12, 12), new(8.5f, 4), new(13, -3), new(19, -9)], -11f, 4.6f, 0.7f, new(0.10f, 0.74f, 0.64f), new(0.30f, 0.16f, 0.60f)),
        ];
        int seed = 0; foreach (var a in all) { var m = Told(seen, new ShaderMaterial { Shader = SpaceLook.Shader("Maps/night_aurora"), RenderPriority = -90 }); m.Put("gas_map", SpaceLook.GasMap); m.Put("bright", a.Bright); m.Put("foot", a.Foot); m.Put("top", a.Top); m.Put("seed", 3.7f * seed++); root.AddChild(new MeshInstance3D { Mesh = Curtain(a.Path, a.Low, a.Tall), Basis = seen.Sky, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 2, ExtraCullMargin = 4000 }); }
    }

    /// <summary>A curtain along a path (kilometres, x right, z towards the camera): a strip of quads; how it folds and moves is the shader's work.</summary>
    static ArrayMesh Curtain(Vector2[] path, float low, float tall)
    {
        const int Along = 420, Up = 5; var v = new Vector3[(Along + 1) * (Up + 1)]; var nn = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var ix = new int[Along * Up * 6]; float walked = 0; Vector2 last = default;
        Vector2 On(float t) { float s = t * (path.Length - 1); int i = Math.Clamp((int)s, 0, path.Length - 2); s -= i; Vector2 a = path[Math.Max(i - 1, 0)], b = path[i], c = path[i + 1], d = path[Math.Min(i + 2, path.Length - 1)]; return 0.5f * (2 * b + (c - a) * s + (2 * a - 5 * b + 4 * c - d) * s * s + (3 * b - a - 3 * c + d) * s * s * s); }
        for (int i = 0; i <= Along; i++) { var p = On((float)i / Along); if (i > 0) walked += (p - last).Length(); last = p; var side = (On(Math.Min(1, (i + 0.5f) / Along)) - On(Math.Max(0, (i - 0.5f) / Along))).Normalized(); for (int k = 0; k <= Up; k++) { int o = i * (Up + 1) + k; v[o] = new Vector3(p.X, low + tall * k / Up, p.Y) * 1000; nn[o] = new Vector3(-side.Y, 0, side.X); uv[o] = new Vector2(walked, (float)k / Up); } }
        for (int i = 0, o = 0; i < Along; i++) for (int k = 0; k < Up; k++) { int a = i * (Up + 1) + k, b = a + Up + 1; ix[o++] = a; ix[o++] = b; ix[o++] = a + 1; ix[o++] = a + 1; ix[o++] = b; ix[o++] = b + 1; }
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Normal] = nn; arr[(int)Mesh.ArrayType.TexUV] = uv; arr[(int)Mesh.ArrayType.TexUV2] = uv.Select(q => new Vector2(q.X / walked, 0)).ToArray(); arr[(int)Mesh.ArrayType.Index] = ix; var mesh = new ArrayMesh(); mesh.Fill(Mesh.PrimitiveType.Triangles, arr); return mesh;
    }

    /// <summary>Lightning over the world: places on its map (kilometres) and how bright.</summary>
    static Vector3 Flash(int k, float t)
    {
        float every = 2.3f + 1.7f * k; int n = (int)MathF.Floor(t / every); float F(int i) => SpaceLook.Hash(n, i, 760 + k); float age = t - (n + 0.7f * F(1)) * every; if (age < 0 || age > 0.9f) return default; float b = Strokes(age, F);
        float w = F(20) * Mathf.Tau, r = 11 * MathF.Sqrt(F(21)); return new(-34 + r * MathF.Cos(w), 22 + r * MathF.Sin(w), b);
    }
}
