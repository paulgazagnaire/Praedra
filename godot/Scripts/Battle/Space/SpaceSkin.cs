using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The skin of a system's own planet, painted large: the same continents, clouds, bands and towns as in the sector window, because the same drawing paints them (Ui/PlanetLive.gdshader, the Planet Maker's own code; order 97).
/// That code draws a finished ball; here it gives away what it knows of a spot before any light falls on it, and space_planet.gdshader lights it like everything else of a place. Painted once by the graphics chip while the battle
/// loads, then it is an ordinary picture.
/// </summary>
sealed partial class SpaceSkin : SubViewport
{
    public enum Part { Ground, Cover, Ring, /* a ring world or a shell: no ball, the finished picture as the map has it */ Whole }

    const string Shade = "vec3 shadePlanet(vec3 p, out float shine, vec3 gL, float gFlat) {", Known = "  float diffS = max(dot(n, gL), 0.0);\n", Step = "  float e = 0.009;\n", Layers = "int OCT(int n) { return (uQ > 0.5) ? n : max(n - 2, 2); }", Ridges = "    for (int i = 0; i < 6 * uOne; i++) {\n      if (i >= oct - 1) break;", Main = "vec4 pmMain(vec2 fc) {", Sea = "    vec3 seaC = mix(uPal[0] * 1.7 + vec3(0.03, 0.12, 0.12), uPal[0] * 0.55, smoothstep(0.0, 0.35, depth));\n", Plans = "  float gg = smoothstep(2.9, 3.9, dl + (uPlan - 0.5) * 1.6);\n";
    static string _code, _whole;
    /// <summary>The Planet Maker's code with its last step taken off and ours put on. The places where it is cut are looked for by their text: when the tool changes them, this says so instead of painting nonsense.</summary>
    static string Code()
    {
        if (_code != null) return _code; string c = PlanetLive.Code;
        void Swap(string was, string now) { int at = c.IndexOf(was, StringComparison.Ordinal); if (at < 0 || c.IndexOf(was, at + 1, StringComparison.Ordinal) >= 0) throw new InvalidOperationException("PlanetLive.gdshader has changed, SpaceSkin does not find this any more: " + was); c = c[..at] + now + c[(at + was.Length)..]; }
        Swap(Shade, Shade.Replace("float gFlat)", "float gFlat, out vec3 skin, out vec3 slope, out vec3 shines, out vec4 sky, out float deep, out float steep_sea)") + "\n  deep = -1.0; steep_sea = 0.0;"); Swap(Known, "  skin = albedo; slope = n; shines = emis; sky = vec4(cloudD, cloudS, cirD, shine);\n" + Known);
        Swap(Step, "  float e = finer;\n"); Swap(Sea, Sea + "    deep = sea > 0.0 && snow < 0.5 ? max(t - h0, 0.0) : -1.0; steep_sea = length(g);\n"); Swap(Plans, "  float gg = 0.0;\n"); /* no street plans: from here a planned city is a chessboard */ Swap(Layers, "int OCT(int n) { return n + 2; }"); Swap(Ridges, Ridges.Replace("i < 6", "i < 8")); int end = c.IndexOf(Main, StringComparison.Ordinal); if (end < 0) throw new InvalidOperationException("PlanetLive.gdshader has changed: no " + Main);
        c = c[..end] + GD.Load<ShaderInclude>("res://Scripts/Battle/Space/space_skin.gdshaderinc").Code.Split("// ---- from here\n")[1]; const string mark = "uniform vec2 uRes;\n"; return _code = c.Replace(mark, mark + "uniform float finer;\n");
    }

    /// <summary>The Planet Maker's own picture, with this place's sun, without the dots of the map's windows.</summary>
    static string WholeCode() { if (_whole != null) return _whole; string c = PlanetLive.Code; int end = c.LastIndexOf("void fragment() {", StringComparison.Ordinal); const string sky = "vec4 seeThrough(vec3 col, float tr, vec2 fragc) {\n"; int see = c.IndexOf(sky, StringComparison.Ordinal) + sky.Length; if (see < sky.Length) throw new InvalidOperationException("PlanetLive.gdshader has changed: no " + sky);
        c = c[..see] + "  vec3 f = finish(col, fragc); f = mix(f, max(f - 0.30, 0.0) / 0.70, tr); float most = max(f.r, max(f.g, f.b)), much = clamp(max(1.0 - tr, most * most), 0.0, 1.0); return vec4(f / max(sqrt(much), 1e-2), much);\n" /* the glow of its star is light and hides nothing; the wide faint part of it would lie there as a grey disc */ + c[see..end]; return _whole = c + "void fragment() { COLOR = pmMain(vec2(UV.x, 1.0 - UV.y) * uRes); }\n"; }

    readonly ShaderMaterial _mat; readonly ColorRect _canvas;

    /// <summary>How the planet lies in the world, as the Planet Maker's page leans it towards whoever looks: U to the right, its axis, and W = U x axis. seen: x to the right, y up, z towards the one who looks.</summary>
    public static (Vector3 U, Vector3 Axis, Vector3 W) Lies(PlanetLook look, Basis seen)
    {
        float tip = (float)Mathf.DegToRad(look.Tilt), lean = (float)Mathf.DegToRad(look.Roll); var u = seen.X * MathF.Cos(lean) + seen.Y * MathF.Sin(lean); var axis = (seen.Y * MathF.Cos(lean) - seen.X * MathF.Sin(lean)) * MathF.Cos(tip) + seen.Z * MathF.Sin(tip); return (u, axis, u.Cross(axis));
    }

    /// <summary>numbers: the planet's material as the map's windows have it; seen: the map's axes (z looks at the field), as SpaceBackdrop lays it; sun: the way to the place's sun; span: radii across the map.</summary>
    public SpaceSkin(PlanetLook look, ShaderMaterial numbers, Part part, Basis seen, Vector3 sun, float span, Vector2I size, float shoals = 0)
    {
        _mat = (ShaderMaterial)numbers.Duplicate(); Size = size; TransparentBg = true; Disable3D = true; RenderTargetUpdateMode = UpdateMode.Once; var (u, axis, w) = Lies(look, seen);
        bool whole = part == Part.Whole; string defs = Defs(part, look.Kind is not ("rock" or "gas") && look.Clouds > 0.01, PlanetLive.IsGas(look.Kind), shoals > 0 && part == Part.Ground); _mat.Shader = Compiled(defs, whole);
        if (whole) { _mat.Put("uL", new Vector3(sun.Dot(seen.X), sun.Dot(seen.Y), sun.Dot(seen.Z))); _mat.Put("uRes", (Vector2)size); AddChild(_canvas = new ColorRect { Material = _mat, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore }); return; }
        _mat.Put("uAxis", axis); _mat.Put("uU", u); _mat.Put("uW", w); _mat.Put("uL", sun); _mat.Put("uRes", (Vector2)size); _mat.Put("uZoom", 2 / span); _mat.Put("finer", Math.Max(0.0022f, 1.4f * span / size.X));
        _mat.Put("map_x", seen.X); _mat.Put("map_y", seen.Y); _mat.Put("map_z", seen.Z); _mat.Put("map_span", span); _mat.Put("part", (int)part); if (shoals > 0) _mat.Put("shoals", shoals);
        AddChild(_canvas = new ColorRect { Material = _mat, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore });
    }
    static readonly Dictionary<string, Shader> _compiled = new(StringComparer.Ordinal);
    static Shader Compiled(string defs, bool whole) => _compiled.TryGetValue(defs + whole, out var s) ? s : _compiled[defs + whole] = Put(defs, whole);
    static Shader Put(string defs, bool whole) { string code = whole ? WholeCode() : Code(); const string mark = "render_mode unshaded, blend_disabled;\n"; int at = code.IndexOf(mark, StringComparison.Ordinal) + mark.Length; return new Shader { Code = code.Insert(at, defs) }; }
    static string Defs(Part part, bool clouds, bool gas, bool shoals = false) => "#define PM_HIQ\n" + (part == Part.Whole ? "#define PM_MEGA\n" : "") + (gas ? "#define PM_GAS\n" : "") + (clouds ? "#define PM_CLOUDS\n" : "") + (part == Part.Ring ? "#define PM_RINGS\n" : "") + (shoals ? "#define PM_SHOALS\n" : "");
    /// <summary>Every shader this can put together, for ShaderCheck.</summary>
    internal static IEnumerable<(string Name, Shader Shader)> Ways() { foreach (Part part in new[] { Part.Ground, Part.Ring, Part.Whole }) foreach (var (clouds, gas) in new[] { (false, false), (true, false), (false, true) }) foreach (bool shoals in part == Part.Ground && !gas ? new[] { false, true } : [false]) yield return ($"{part}{(clouds ? " with clouds" : gas ? " of gas" : "")}{(shoals ? " and shoals" : "")}", Put(Defs(part, clouds, gas, shoals), part == Part.Whole)); }

    /// <summary>The finished picture with its smaller copies; null when nothing is drawn here (no screen).</summary>
    public Image Take() { if (DisplayServer.GetName() == "headless") return null; var im = GetTexture()?.GetImage(); if (im == null || im.IsEmpty()) return null; im.GenerateMipmaps(); return im; }
}
