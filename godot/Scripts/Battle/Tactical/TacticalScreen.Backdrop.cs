using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

// Feel pass C (Admiral's ranked list, items 6 and 7): drives that light up with speed, and a dim backdrop. Drawing only.
// - drives: a glow at each ship's stern, small and dim at rest, larger and brighter with a short trail as the drawn speed rises;
// - backdrop: stars, and the system's planet far below the battle plane, drawn by the Planet Maker's own live shader (PlanetLive; no
//   baked planet pictures, Paul 2026-11-18), dimmed so it never competes with the grid.
public partial class TacticalScreen
{
    MultiMeshInstance3D _driveMesh;
    float[] _driveBuf;
    const int DrivePool = 1200;
    static readonly Color DriveCold = new("8fb8ff"), DriveHot = new("e8f2ff");

    /// <summary>How bright the backdrop is drawn (stars and planet), 0..1. A drawing setting, DEFAULT 1 (already dim by design).</summary>
    public static float BackdropLevel = 1f;
    PlanetLive _planet;
    ShaderMaterial _sky;
    Godot.Environment _env;
    static readonly Color Black = new("06070a");

    /// <summary>What the backdrop draws now: "planet", "stars" or "off".</summary>
    public string BackdropMode { get; private set; } = "planet";

    /// <summary>The system whose planet lies under the battle (the test mode's setting, else one picked by the field number).</summary>
    public string BackdropSystem { get; private set; }

    void BuildDrives()
    {
        _driveMesh = Instances(PuffMesh(true), DrivePool);
        _driveBuf = new float[DrivePool * 16];
    }

    void DrivesProcess()
    {
        int n = 0;
        var cam = _cam.GlobalTransform.Basis;
        foreach (var d in _draw.Values)
        {
            if (!d.Visible || d.Gone || d.Squad || n + 5 > DrivePool) continue;
            var u = Unit(d.Id);
            if (u != null && u.HullMax > 0 && u.Hull * 10 < u.HullMax && (_fx.Randf() < 0.5f)) continue; // a dying ship's drives sputter
            float L = Math.Max(d.Length, 80);
            var fwd = new Basis(Vector3.Up, TacticalLook.Yaw(d.ShownF)) * Vector3.Forward;
            var stern = Out(d.Shown - fwd * (L * 0.5f), L * 0.04f);
            float k = d.Drive;
            var core = DriveCold.Lerp(DriveHot, k);
            float s = L * (0.06f + 0.10f * k);
            Put(_driveBuf, n++, new Transform3D(cam.Scaled(new Vector3(s, s, s)), stern), new Color(core, 0.25f + 0.6f * k));
            // the trail: up to four fading glows behind the stern, longer the faster it goes
            for (int i = 1; i <= 4 && k > 0.15f; i++)
            {
                var at = stern - fwd * (L * 0.08f * i * k);
                float ts = s * (1 - 0.16f * i);
                Put(_driveBuf, n++, new Transform3D(cam.Scaled(new Vector3(ts, ts, ts)), at), new Color(DriveCold, (0.42f - 0.09f * i) * k));
            }
        }
        Push(_driveMesh, _driveBuf, n);
    }

    // ---------------------------------------------------------------- backdrop

    void BuildBackdrop(Godot.Environment env)
    {
        _env = env;
        BackdropSystem = string.IsNullOrEmpty(Setup.System) ? PickSystem(Setup.FieldNumber) : Setup.System;
        var look = BackdropSystem == null ? null : PlanetLook.Of(BackdropSystem);
        if (look != null)
        {
            _planet = new PlanetLive(look, false, PlanetLive.Dots);
            AddChild(_planet);
        }
        _sky = new ShaderMaterial { Shader = SkyShader() };
        _sky.SetShaderParameter("level", BackdropLevel);
        if (_planet != null) _sky.SetShaderParameter("planet", _planet.GetTexture());
        env.Sky = new Sky { SkyMaterial = _sky, ProcessMode = Sky.ProcessModeEnum.Realtime };
        env.AmbientLightSource = Godot.Environment.AmbientSource.Disabled;
        env.ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled;
        SetBackdrop(Setup.Backdrop);
    }

    /// <summary>Switches the backdrop: "planet" (stars and the planet), "stars", or "off" (the plain near-black, no sky drawn at all).</summary>
    public void SetBackdrop(string mode)
    {
        BackdropMode = mode is "stars" or "off" ? mode : "planet";
        if (BackdropMode == "off") { _env.BackgroundMode = Godot.Environment.BGMode.Color; _env.BackgroundColor = Black; }
        else _env.BackgroundMode = Godot.Environment.BGMode.Sky;
        _sky.SetShaderParameter("has_planet", _planet != null && BackdropMode == "planet");
    }

    /// <summary>A system with a live planet, picked by the field number (the same field shows the same planet).</summary>
    static string PickSystem(int field)
    {
        var names = PlanetLook.Names();
        return names.Count == 0 ? null : names[(int)((uint)(field * 7919 + 13) % (uint)names.Count)];
    }

    void BackdropProcess(float dt)
    {
        if (BackdropMode != "planet" || _planet == null) return;
        _planet.Advance(dt * 0.25f); // the planet turns, slowly
        // Admiral: at close zoom the ships always win: the planet fades from full at 16 km out to nothing at 7 km
        _sky.SetShaderParameter("planet_level", Mathf.Clamp((_dist - 7000f) / 9000f, 0f, 1f));
    }

    // Stars: one possible star per cell of a 3D grid laid over the view directions (so they stay put on the sky, whatever the zoom), most
    // cells empty; a few brighter ones. The planet: the Planet Maker's live picture on a disc below the plane, off toward the
    // upper left of the opening view (Admiral: never under the field's centre), 16 degrees across, softened and at a sixth of its
    // brightness with a thin lit rim, and fading out as the camera closes in, so the grid and the ships always win. Background stays the screen's near-black.
    internal static Shader SkyShader() => new() { Code = SkyCode };
    const string SkyCode = @"shader_type sky;
uniform float level = 1.0;
uniform bool has_planet = false;
uniform sampler2D planet : filter_linear, source_color;
uniform float planet_level = 1.0;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
vec3 to_lin(vec3 c) { return c; }
#else // Mobile and Forward+ draw in linear light; without this the near-black came out grey. Compatibility's own quick formula, as in ship_hull.gdshader
vec3 to_lin(vec3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
#endif
float h3(vec3 p) { p = fract(p * 0.3183099 + 0.1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
void sky() {
	vec3 d = normalize(EYEDIR);
	vec3 col = vec3(0.0235, 0.0275, 0.039);
	for (int layer = 0; layer < 2; layer++) {
		float sc = layer == 0 ? 140.0 : 260.0;
		vec3 g = d * sc;
		vec3 c = floor(g);
		float h = h3(c + float(layer) * 31.0);
		if (h > (layer == 0 ? 0.95 : 0.91)) {
			vec3 starp = c + vec3(h3(c + 1.7), h3(c + 4.1), h3(c + 9.3)) * 0.8 + 0.1;
			float r = length(g - starp);
			float b = smoothstep(layer == 0 ? 0.09 : 0.06, 0.0, r) * (layer == 0 ? 0.55 : 0.3) * (0.5 + 0.5 * h3(c + 2.9));
			vec3 tint = mix(vec3(0.75, 0.82, 1.0), vec3(1.0, 0.88, 0.75), h3(c + 5.5));
			col += tint * b;
		}
	}
	if (has_planet && planet_level > 0.0) {
		vec3 axis = normalize(vec3(-0.32, -0.68, -0.66));
		vec3 right = normalize(cross(axis, vec3(0.0, 1.0, 0.0)));
		vec3 up = cross(right, axis);
		float cosr = dot(d, axis);
		float rad = radians(8.0);
		if (cosr > 0.0) {
			vec2 q = vec2(dot(d, right), dot(d, up)) / cosr / tan(rad); // -1..1 over the disc
			float r = length(q);
			if (r < 1.06) {
				vec2 uv = q * 0.5 + 0.5;
				// softened: a small blur and half the contrast, so the Planet Maker's dither dots never read as things on the plane
				vec2 o = vec2(1.6 / 96.0);
				vec4 p = (texture(planet, uv) * 2.0 + texture(planet, uv + vec2(o.x, 0.0)) + texture(planet, uv - vec2(o.x, 0.0))
					+ texture(planet, uv + vec2(0.0, o.y)) + texture(planet, uv - vec2(0.0, o.y))) / 6.0;
				vec3 lum = vec3(dot(p.rgb, vec3(0.3, 0.55, 0.15)));
				vec3 pc = mix(lum, p.rgb, 0.6);
				pc = mix(vec3(0.09), pc, 0.5);
				col = mix(col, pc * 0.16, p.a * planet_level);
				// a thin lit rim of air on the sunward side
				float rim = smoothstep(0.86, 0.99, r) * smoothstep(1.06, 0.99, r) * clamp(0.5 + 0.5 * q.x, 0.0, 1.0);
				col += vec3(0.20, 0.30, 0.45) * rim * 0.22 * planet_level;
			}
		}
	}
	COLOR = to_lin(col * level);
}
";
}
