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
        var look = PlanetLook.Of(system); if (look == null) return; var moons = look.MoonList.OrderByDescending(m => m.Size).ToList(); int nth = 0;
        for (int i = 0; i < sky.Planets.Count; i++)
        {
            var p = sky.Planets[i]; if (!p.Home) continue; if (!p.IsMoon) { sky.Planets[i] = Like(p, look, system); continue; }
            if (nth >= moons.Count) { sky.Planets.RemoveAt(i--); continue; } var m = moons[nth++]; Vector3 a = Stone(Ink.Of(m.C2)), b = Stone(Ink.Of(m.C1)), c = Stone(Ink.Of(m.C3)); Vector3 Stone(Vector3 ink) { ink = Calm(ink); return p.Relief ? ink.Lerp(Vector3.One * ink.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f)), 0.65f) : ink; } // one with craters is grey stone with a breath of its colour
            sky.Planets[i] = p with { Seed = (int)(m.Seed % 100000), Colours = [a * 0.7f, a, a.Lerp(b, 0.5f), b, b.Lerp(c, 0.4f)], Radius = p.Radius * (float)Math.Clamp(0.7 + m.Size * 2, 0.75, 1.3) };
        }
    }
    /// <summary>A ring world or a shell: no ball, it hangs there as one flat picture that looks at the field (space_whole.gdshader).</summary>
    public static bool Whole(PlanetLook look) => look.Kind is "ring" or "shell";

    /// <summary>For a place that belongs to one system: p, but it is the planet of that system.</summary>
    public static SpacePlanet Over(string system, SpacePlanet p) => PlanetLook.Of(system) is { } look ? Like(p, look, system) : p;

    static Dictionary<string, float> _seas; static readonly object Reading = new(); // a battle is built beside the window
    /// <summary>How much of a system's sea is shallow, 0 to 1: data/design/space-seas.csv names the worlds whose lore calls the sea deep, every other sea has its banks (order 221).</summary>
    static float Shallow(string system)
    {
        lock (Reading) if (_seas == null) { var t = Praedra.Core.Data.CsvTable.Load(System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data", "design", "space-seas.csv")); t.Require("system", "shoals_pct", "lore", "tag", "source"); _seas = Enumerable.Range(0, t.RowCount).ToDictionary(r => t.Get(r, "system").Trim(), r => Math.Max(0.01f, t.GetInt(r, "shoals_pct") / 100f), StringComparer.Ordinal); }
        return _seas.GetValueOrDefault(system, 1);
    }

    /// <summary>A world close below the field fills half the picture; a ring world there would only be a piece of its rim, so it stands farther north and smaller, whole.</summary>
    static bool Off(SpacePlanet p, PlanetLook l) => Whole(l) && p.At.Length() < 1.6f * p.Radius;
    static SpacePlanet Like(SpacePlanet p, PlanetLook l, string system) => p with
    {
        Look = l, Shoals = p.Shoals * Shallow(system), At = Off(p, l) ? p.At + new Vector3(9000, 0, -36000) : p.At, Radius = p.Radius * (Off(p, l) ? 0.62f : l.R.On && !p.NoRing ? 0.72f : 1), /* rings need room */ Air = l.Haze > 0.01 ? Calm(Ink.Of(l.HazeCol), 0.32f) * (float)(0.45 + 0.75 * l.Haze) : Vector3.Zero, AirWide = (float)(0.6 + 0.7 * l.Haze), Clouds = l.Kind is "rock" or "gas" ? 0 : (float)l.Clouds,
        Bright = p.HomeBright > 0 ? p.HomeBright : p.Bright, Ring = l.R.On && !p.NoRing ? new RingLook { From = (float)l.R.Inner, To = (float)(l.R.Inner + l.R.Width), Light = Quiet(Ink.Of(l.R.C1), 0.40f), Dark = Quiet(Ink.Of(l.R.C2), 0.16f) } : null,
    };

    /// <summary>Orange belongs to the enemy, so a planet never shows a strong one: a colour between red and yellow loses what is too much of it and keeps its lightness.</summary>
    public static Vector3 Calm(Vector3 c, float top = 0.62f)
    {
        float most = Math.Max(c.X, Math.Max(c.Y, c.Z)), least = Math.Min(c.X, Math.Min(c.Y, c.Z)); if (most < 1e-4f || c.X < most || c.Y < c.Z) return c; float strong = (most - least) / most, light = c.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f)), keep = strong <= top ? 1 : top / strong;
        return (new Vector3(light, light, light) * (1 - keep) + c * keep);
    }

    /// <summary>Not lighter than so much.</summary>
    static Vector3 Quiet(Vector3 c, float most) { c = Calm(c); return c * Math.Min(1, most / Math.Max(1e-4f, c.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f)))); }
    /// <summary>One of a system's colours as a place needs it that draws its world itself: as light as the place says (luminance), its colour from the system, no stronger than top.</summary>
    internal static Vector3 Tone(Vector3 ink, float light, float top = 0.62f)
    {
        ink = Calm(ink, Math.Min(top, 0.5f)); float most = Math.Max(ink.X, Math.Max(ink.Y, ink.Z)), least = Math.Min(ink.X, Math.Min(ink.Y, ink.Z)); if (most < 1e-4f) return Vector3.One * light; float strong = (most - least) / most;
        if (strong > top) ink = (Vector3.One * most).Lerp(ink, top / strong); return ink * (light / Math.Max(1e-5f, ink.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f))));
    }
    internal static Vector3 Tone(string ink, float light, float top = 0.62f) => Tone(Ink.Of(ink), light, top);

    // ---------------------------------------------------------------- the picture

    sealed record Kept(ImageTexture Ground, ImageTexture Cover, ImageTexture Ring, float Mean);
    static readonly List<(string Key, Kept Is)> _kept = new(); // this one and the one before it, up to 47 MB each: "Again" and the same system once more paint nothing
    readonly ShaderMaterial _mat; readonly SpacePlanet _planet; readonly string _key; readonly SpaceSkin _ground, _cover, _ring, _whole; int _frames;

    /// <summary>map: how the skin's map lies, z towards the field; sun: the way to the place's sun; span: radii across the map.</summary>
    public SpaceHome(ShaderMaterial mat, SpacePlanet planet, Basis seen, Vector3 sun, float span)
    {
        _mat = mat; _planet = planet; var look = planet.Look; float big = planet.Radius / planet.At.Length(); int n = big > 0.12f ? 2048 : 1024; /* the nearest world is about 1240 dots across on a screen of 2880 x 1800: more is only memory */ _key = $"{look.Seed}|{look.Kind}|{seen}|{sun}|{n}|{span}|{planet.Ring != null}|{planet.Shoals}";
        var own = new PlanetLive(look, false, 8); var numbers = own.Paint; own.Free(); // PlanetLive works out every number of the Planet Maker's own page
        if (Whole(look))
        {
            mat.Put("reach", 1 / (float)numbers.GetShaderParameter("uZoom")); mat.Put("bright", planet.Bright);
            if (_kept.Find(k => k.Key == _key).Is is { } had) { mat.Put("picture", had.Ground); SetProcess(false); return; } AddChild(_whole = new SpaceSkin(look, numbers, SpaceSkin.Part.Whole, seen, sun, span, Vector2I.One * Math.Min(n, 2048))); mat.Put("picture", _whole.GetTexture()); return;
        }
        var (u, axis, w) = SpaceSkin.Lies(look, seen); mat.Put("axis", axis); mat.Put("turn_u", u); mat.Put("turn_w", w); mat.Put("lamp", Lamp(look)); mat.Put("lamp_weak", look.Kind == "city" ? new Vector3(0.72f, 0.80f, 1.0f) : Lamp(look)); mat.Put("lava", look.Kind == "lava" ? 1f : 0f); mat.Put("cloud_ink", CloudInk(look.Kind) * 0.76f); /* white clouds would be lighter than the ships */
        if (look.OOn || look.EOn)
        {
            var a = (Vector4)numbers.GetShaderParameter("uOrbA"); var b = (Vector4)numbers.GetShaderParameter("uOrbB"); if (a.X < 0.5f) a = new Vector4(0, 0, 0.0001f, 0); mat.Put("band", new Vector4(a.Y, a.Z, b.X, b.Y)); mat.Put("cables", new Vector2(b.Z, b.W));
            mat.Put("band_hull", Ink.Of(look.OHull)); mat.Put("band_light", Lamp(look)); mat.Put("turn_u", u); mat.Put("turn_w", w);
        }
        if (_kept.Find(k => k.Key == _key).Is is { } kept) { Show(kept); SetProcess(false); return; }
        AddChild(_ground = new SpaceSkin(look, numbers, SpaceSkin.Part.Ground, seen, sun, span, Vector2I.One * n, planet.Shoals)); AddChild(_cover = new SpaceSkin(look, numbers, SpaceSkin.Part.Cover, seen, sun, span, Vector2I.One * n)); if (planet.Ring != null) AddChild(_ring = new SpaceSkin(look, numbers, SpaceSkin.Part.Ring, seen, sun, span, new Vector2I(1024, 512)));
        _mat.Put("ground", _ground.GetTexture()); _mat.Put("cover", _cover.GetTexture()); if (_ring != null) _mat.Put("ring_map", _ring.GetTexture());
    }
    static Vector3 CloudInk(string kind) { var c = PlanetLive.CloudCol(kind); var l = new Color(c.X, c.Y, c.Z).SrgbToLinear(); return new Vector3(l.R, l.G, l.B); }
    /// <summary>The light of its towns: pale gold, whatever the Planet Maker says between that and white. Another colour (a green or a blue one) stays.</summary>
    internal static Vector3 Lamp(PlanetLook l) { var c = Ink.Of(l.Kind == "lava" ? l.Pal[4] : l.LCol.StartsWith('#') ? l.LCol : "#ff9e47"); c /= Math.Max(c.X, Math.Max(c.Y, c.Z)); return c.X > c.Y && c.Y > c.Z ? c.Lerp(new Vector3(1, 0.80f, 0.50f), 0.75f) : c; }

    public override void _Process(double delta)
    {
        if (++_frames < 3) return; SetProcess(false); if (_whole == null && _ground == null) return; // painted in the first picture after it came, read once it is certain; one that was kept has nothing to read
        if (_whole != null) { if (_whole.Take() is { } all) { var one = new Kept(ImageTexture.CreateFromImage(all), null, null, Light(all)); Keep(one); _mat.Put("picture", one.Ground); _whole.QueueFree(); } return; }
        var ground = _ground.Take(); var cover = _cover.Take(); var ring = _ring?.Take(); if (ground == null || cover == null) return; // no screen: nobody sees it
        var kept = new Kept(ImageTexture.CreateFromImage(ground), ImageTexture.CreateFromImage(cover), ring == null ? null : ImageTexture.CreateFromImage(ring), Mean(ground, cover)); Keep(kept); Show(kept);
        foreach (var s in new[] { _ground, _cover, _ring }) s?.QueueFree();
    }

    /// <summary>How light a finished picture is, from a very small copy.</summary>
    static float Light(Image all) { var s = (Image)all.Duplicate(); const int N = 32; s.Resize(N, N, Image.Interpolation.Trilinear); float sum = 0; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { var c = s.GetPixel(x, y); sum += c.Luminance * c.A; } return sum / (N * N); }
    void Keep(Kept k) { _kept.Add((_key, k)); if (_kept.Count > 2) _kept.RemoveAt(0); GD.Print($"world {_planet.Look.Kind} {_planet.Look.Seed} painted, light {k.Mean:0.000}"); /* check-places.sh reads this */ }
    void Show(Kept k)
    {
        _mat.Put("ground", k.Ground); _mat.Put("cover", k.Cover); if (k.Ring != null) _mat.Put("ring_map", k.Ring);
        float own = MathF.Pow(0.20f / Math.Clamp(k.Mean, 0.02f, 1), 0.75f); _mat.Put("bright", _planet.Bright * own); if (_planet.Blown != null) _mat.Put("sand_light", 1 / own); /* the place's dust is as light over one world as over another */ // a world of ice may be lighter than one of soot, but not ten times
    }
    /// <summary>How light its day side is on the whole, from a very small copy of its pictures.</summary>
    float Mean(Image ground, Image cover)
    {
        var g = (Image)ground.Duplicate(); var c = (Image)cover.Duplicate(); const int N = 32; g.Resize(N, N, Image.Interpolation.Trilinear); c.Resize(N, N, Image.Interpolation.Trilinear); float cloud = CloudInk(_planet.Look.Kind).Dot(new Vector3(0.2126f, 0.7152f, 0.0722f)), all = 0; int n = 0;
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1; if (u * u + v * v > 0.8f) continue; var q = g.GetPixel(x, y); var k = c.GetPixel(x, y); all += Mathf.Lerp(new Color(q.R * q.R, q.G * q.G, q.B * q.B).Luminance, cloud * k.G * 2, k.R); n++; }
        return all / Math.Max(1, n);
    }
}
