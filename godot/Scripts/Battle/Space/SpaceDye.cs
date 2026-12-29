using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>A place in the colours of the world it lies over (order 196). Three of its own lights are named, and what each becomes over that world; every other colour of the place is a mixture of the three and goes the same way, so the painting stays one painting.
/// Nothing is drawn anew and no picture is painted twice: a dye is nine numbers.</summary>
public static class SpaceDye
{
    const float Pale = 0.75f;
    /// <summary>The dye that turns the first light into the second, three times.</summary>
    public static Basis Of((Vector3 Was, Vector3 Is) a, (Vector3 Was, Vector3 Is) b, (Vector3 Was, Vector3 Is) c) => new Basis(a.Is, b.Is, c.Is) * new Basis(a.Was, b.Was, c.Was).Inverse();
    public static Vector3 Dyed(this Vector3 ink, Basis dye) => dye == Basis.Identity ? ink : (dye * ink).Max(Vector3.Zero);
    static Vector3? Dyed(this Vector3? ink, Basis dye) => ink is { } i ? i.Dyed(dye) : null;
    public static CloudLook Dyed(this CloudLook c, Basis dye, float sunny) => dye == Basis.Identity ? c : c with { Lit = c.Lit is { } lit ? Sunny(lit.Dyed(dye), sunny) : null, Edge = c.Edge.Dyed(dye), Body = c.Body.Dyed(dye), Deep = c.Deep.Dyed(dye), Pale = Pale, Stars = Array.ConvertAll(c.Stars, s => s with { Colour = s.Colour.Dyed(dye) }) };
    /// <summary>The same light with more colour in it (more 0 to 1), up to half as much again and never stronger than 0.64: a desert has to be one in the first picture (<see cref="SpaceMap.Sunny"/>).</summary>
    static Vector3 Sunny(Vector3 c, float more) { float strong = Strong(c); return Stronger(c, Mathf.Lerp(strong, Math.Max(strong, Math.Min(0.64f, strong * 1.5f)), more)); }
    /// <summary>The same light, as strong a colour as asked for; never weaker than it was.</summary>
    public static Vector3 Stronger(Vector3 c, float to)
    {
        float strong = Strong(c); if (to <= strong || strong < 1e-4f) return c; static float Light(Vector3 v) => v.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f));
        var full = Vector3.One * Most(c); full -= (full - c) * (to / strong); return full * (Light(c) / Light(full));
    }
    static float Most(Vector3 c) => Math.Max(c.X, Math.Max(c.Y, c.Z));
    /// <summary>How strong a colour is: 0 grey, 1 pure.</summary>
    public static float Strong(Vector3 c) => 1 - Math.Min(c.X, Math.Min(c.Y, c.Z)) / Math.Max(1e-5f, Most(c));
    /// <summary>An ink of a screen, not a light.</summary>
    public static Color Dyed(this Color c, Basis dye) { var l = c.SrgbToLinear(); var d = new Vector3(l.R, l.G, l.B).Dyed(dye); return new Color(d.X, d.Y, d.Z, l.A).LinearToSrgb(); }
    /// <summary>A finished picture of a few inks (a chart); kept: inks that mean something and stay, as blue and orange do.</summary>
    public static Image Dyed(this Image picture, Basis dye, params Color[] kept)
    {
        var px = picture.GetData(); var inks = new Dictionary<uint, uint>(); foreach (var c in kept) inks[c.ToAbgr32()] = c.ToAbgr32(); var all = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(px.AsSpan());
        for (int i = 0; i < all.Length; i++) { uint was = all[i]; if (was >> 24 == 0) continue; if (!inks.TryGetValue(was, out uint now)) inks[was] = now = new Color((was & 255) / 255f, (was >> 8 & 255) / 255f, (was >> 16 & 255) / 255f, (was >> 24) / 255f).Dyed(dye).ToAbgr32(); all[i] = now; }
        return Image.CreateFromData(picture.GetWidth(), picture.GetHeight(), false, Image.Format.Rgba8, px);
    }
    public static VeilInk Dyed(this VeilInk v, Basis dye) => v == null || dye == Basis.Identity ? v : v with { Lit = v.Lit.Dyed(dye), Other = v.Other.Dyed(dye), Shade = v.Shade.Dyed(dye), Pale = Pale };
    /// <summary>Rocks that have the colour of the cloud they stand in: over another world they are the colour that cloud has there. Those without colours of their own stay plain stone.</summary>
    public static SpaceBody Dyed(this SpaceBody b, Basis dye) => dye == Basis.Identity || b.Look is not { } l ? b : b with { Look = l with { Dark = l.Dark.Dyed(dye), Pale = l.Pale.Dyed(dye), Dust = l.Dust.Dyed(dye) } };
    /// <summary>The sun stays a sun: as bright as it was, and only half as coloured as the dust it shines through. What the gas throws back is dyed like the gas.</summary>
    public static SunLook Dyed(this SunLook s, Basis dye) => dye == Basis.Identity ? s : s with { Colour = SpaceHome.Tone(Vector3.One.Lerp(SpaceHome.Tone(s.Colour.Dyed(dye), 1), 0.5f), s.Colour.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f))), Above = s.Above.Dyed(dye), Below = s.Below.Dyed(dye), Fill = s.Fill.Dyed(dye) };
}
