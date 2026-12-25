using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The planet of the system one fights at, behind the field (order 97). A place says where its planet hangs, how big and how bright it is and where the light comes from (<see cref="SpacePlanet.Home"/>); everything else is the
/// system's: its skin (<see cref="SpaceSkin"/>), its clouds, air, towns, rings and moons. This node paints the skin while the battle loads, takes the finished pictures over and goes to sleep.
/// </summary>
public sealed partial class SpaceHome : Node
{
    /// <summary>What a place's sky becomes over a system: its own planet and moons change into the system's. A name nobody knows changes nothing.</summary>
    public static void Dress(SpaceSky sky, string system)
    {
        var look = PlanetLook.Of(system); if (look == null || Whole(look)) return; var moons = look.MoonList.OrderByDescending(m => m.Size).ToList(); int nth = 0;
        for (int i = 0; i < sky.Planets.Count; i++)
        {
            var p = sky.Planets[i]; if (!p.Home) continue; if (!p.IsMoon) { sky.Planets[i] = Like(p, look); continue; }
            if (nth >= moons.Count) { sky.Planets.RemoveAt(i--); continue; } var m = moons[nth++]; Vector3 a = Calm(Ink.Of(m.C2)), b = Calm(Ink.Of(m.C1)), c = Calm(Ink.Of(m.C3));
            sky.Planets[i] = p with { Seed = (int)(m.Seed % 100000), Colours = [a * 0.7f, a, a.Lerp(b, 0.5f), b, b.Lerp(c, 0.4f)], Radius = p.Radius * (float)Math.Clamp(0.7 + m.Size * 2, 0.75, 1.3) };
        }
    }
    /// <summary>A ring world or a shell: no ball, it needs a picture of its own.</summary>
    public static bool Whole(PlanetLook look) => look.Kind is "ring" or "shell";

    /// <summary>For a place that belongs to one system: p, but it is the planet of that system.</summary>
    public static SpacePlanet Over(string system, SpacePlanet p) => PlanetLook.Of(system) is { } look && !Whole(look) ? Like(p, look) : p;

    static SpacePlanet Like(SpacePlanet p, PlanetLook l) => p with
    {
        Look = l, Air = l.Haze > 0.01 ? Calm(Ink.Of(l.HazeCol), 0.32f) * (float)(0.45 + 0.75 * l.Haze) : Vector3.Zero, AirWide = (float)(0.6 + 0.7 * l.Haze), Clouds = l.Kind is "rock" or "gas" ? 0 : (float)l.Clouds,
        Bright = p.HomeBright > 0 ? p.HomeBright : p.Bright, Ring = l.R.On && !p.NoRing ? new RingLook { From = (float)l.R.Inner, To = (float)(l.R.Inner + l.R.Width), Light = Calm(Ink.Of(l.R.C1)), Dark = Calm(Ink.Of(l.R.C2)) } : null,
    };

    /// <summary>Orange belongs to the enemy, so a planet never shows a strong one: a colour between red and yellow loses what is too much of it and keeps its lightness.</summary>
    public static Vector3 Calm(Vector3 c, float top = 0.62f)
    {
        float most = Math.Max(c.X, Math.Max(c.Y, c.Z)), least = Math.Min(c.X, Math.Min(c.Y, c.Z)); if (most < 1e-4f || c.X < most || c.Y < c.Z) return c; float strong = (most - least) / most, light = c.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f)), keep = strong <= top ? 1 : top / strong;
        return (new Vector3(light, light, light) * (1 - keep) + c * keep);
    }

    // ---------------------------------------------------------------- the picture

    sealed record Kept(ImageTexture Ground, ImageTexture Cover, ImageTexture Ring, float Mean);
    static readonly List<(string Key, Kept Is)> _kept = new(); // the last ones: "Again" and the same system once more paint nothing
    readonly ShaderMaterial _mat; readonly SpacePlanet _planet; readonly string _key; readonly SpaceSkin _ground, _cover, _ring; int _frames;

    /// <summary>map: how the skin's map lies, z towards the field; sun: the way to the place's sun; span: radii across the map.</summary>
    public SpaceHome(ShaderMaterial mat, SpacePlanet planet, Basis seen, Vector3 sun, float span)
    {
        _mat = mat; _planet = planet; var look = planet.Look; float big = planet.Radius / planet.At.Length(); int n = big > 0.22f ? 3072 : big > 0.12f ? 2048 : 1024; if (RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.Cpu) n = Math.Min(n, 2048); _key = $"{look.Seed}|{look.Kind}|{seen}|{sun}|{n}|{span}|{planet.Ring != null}";
        var (u, axis, w) = SpaceSkin.Lies(look, seen); mat.Put("axis", axis); mat.Put("turn_u", u); mat.Put("turn_w", w); mat.Put("lamp", Lamp(look)); mat.Put("lava", look.Kind == "lava" ? 1f : 0f); mat.Put("cloud_ink", CloudInk(look.Kind));
        if (_kept.Find(k => k.Key == _key).Is is { } kept) { Show(kept); SetProcess(false); return; }
        AddChild(_ground = new SpaceSkin(look, SpaceSkin.Part.Ground, seen, sun, span, Vector2I.One * n)); AddChild(_cover = new SpaceSkin(look, SpaceSkin.Part.Cover, seen, sun, span, Vector2I.One * n)); if (planet.Ring != null) AddChild(_ring = new SpaceSkin(look, SpaceSkin.Part.Ring, seen, sun, span, new Vector2I(1024, 512)));
        _mat.Put("ground", _ground.GetTexture()); _mat.Put("cover", _cover.GetTexture()); if (_ring != null) _mat.Put("ring_map", _ring.GetTexture());
    }
    static Vector3 CloudInk(string kind) { var c = PlanetLive.CloudCol(kind); var l = new Color(c.X, c.Y, c.Z).SrgbToLinear(); return new Vector3(l.R, l.G, l.B); }
    /// <summary>The light of its towns: pale gold, whatever the Planet Maker says between that and white. Another colour (a green or a blue one) stays.</summary>
    static Vector3 Lamp(PlanetLook l) { var c = Ink.Of(l.Kind == "lava" ? l.Pal[4] : l.LCol.StartsWith('#') ? l.LCol : "#ff9e47"); c /= Math.Max(c.X, Math.Max(c.Y, c.Z)); return c.X > c.Y && c.Y > c.Z ? c.Lerp(new Vector3(1, 0.80f, 0.50f), 0.75f) : c; }

    public override void _Process(double delta)
    {
        if (++_frames < 3) return; SetProcess(false); // painted in the first picture after it came, read once it is certain
        var ground = _ground.Take(); var cover = _cover.Take(); var ring = _ring?.Take(); if (ground == null || cover == null) return; // no screen: nobody sees it
        var kept = new Kept(ImageTexture.CreateFromImage(ground), ImageTexture.CreateFromImage(cover), ring == null ? null : ImageTexture.CreateFromImage(ring), Mean(ground, cover)); _kept.Add((_key, kept)); if (_kept.Count > 3) _kept.RemoveAt(0); Show(kept);
        foreach (var s in new[] { _ground, _cover, _ring }) s?.QueueFree();
    }

    void Show(Kept k)
    {
        _mat.Put("ground", k.Ground); _mat.Put("cover", k.Cover); if (k.Ring != null) _mat.Put("ring_map", k.Ring);
        _mat.Put("bright", _planet.Bright * MathF.Pow(0.20f / Math.Clamp(k.Mean, 0.02f, 1), 0.75f)); // a world of ice may be lighter than one of soot, but not ten times
    }
    /// <summary>How light its day side is on the whole, from a very small copy of its pictures.</summary>
    float Mean(Image ground, Image cover)
    {
        var g = (Image)ground.Duplicate(); var c = (Image)cover.Duplicate(); const int N = 32; g.Resize(N, N, Image.Interpolation.Trilinear); c.Resize(N, N, Image.Interpolation.Trilinear); float cloud = CloudInk(_planet.Look.Kind).Dot(new Vector3(0.2126f, 0.7152f, 0.0722f)), all = 0; int n = 0;
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1; if (u * u + v * v > 0.8f) continue; var q = g.GetPixel(x, y); var k = c.GetPixel(x, y); all += Mathf.Lerp(new Color(q.R * q.R, q.G * q.G, q.B * q.B).Luminance, cloud * k.G * 2, k.R); n++; }
        return all / Math.Max(1, n);
    }
}
