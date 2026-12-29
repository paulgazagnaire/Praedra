// The ice world far below The Ice Field (IceWorld): old blue ice full of fine cracks, the broken wall of its shell, black water under it. Drawn in the small picture of what lies behind the battle, where no lamp shines: its sun is worked out here, its own
// shadows come finished with the shape.
shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
uniform sampler2D grain : repeat_enable, filter_linear_mipmap; // SpaceGrain: slopes, depth, tone
uniform vec3 ice_dark = vec3(0.020, 0.040, 0.058);
uniform vec3 ice_pale = vec3(0.078, 0.130, 0.168);
uniform vec3 crack = vec3(0.010, 0.020, 0.028);
uniform vec3 wall_dark = vec3(0.030, 0.085, 0.105);
uniform vec3 wall_pale = vec3(0.190, 0.300, 0.330);
uniform vec3 water = vec3(0.0015, 0.0045, 0.0065);
uniform vec3 floor_ice = vec3(0.022, 0.050, 0.062);
uniform vec3 fill = vec3(0.10, 0.17, 0.23);
uniform vec3 edge = vec3(0.050, 0.105, 0.150);
uniform float strength = 4.2;
uniform vec3 day = vec3(0.0, 1.0, 0.0);
uniform float dot_size = 2.0;

varying vec3 v_own;  // in its own measure
varying vec3 v_out;  // straight up from its middle
varying float v_lit; // how much sun it gets past itself

void vertex() { v_own = VERTEX; v_out = mat3(MODEL_MATRIX) * VERTEX; v_lit = UV.x; }

void side(vec2 p, float w, vec3 a, vec3 b, inout vec3 slope, inout vec2 deep, inout vec2 lines) {
	vec4 g = texture(grain, p), m = texture(gas_map, p * 0.55), f = texture(gas_map, p * 1.7 + m.xy * 0.07); vec2 s = (g.rg - 0.502) * 2.0 * w; slope += a * s.x + b * s.y; deep += vec2(g.a, m.x) * w; lines += vec2(m.z, f.w) * w;
}

void fragment() {
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), w = abs(wn); w *= w; w *= w; w /= w.x + w.y + w.z; vec3 slope = vec3(0.0); vec2 deep = vec2(0.0), lines = vec2(0.0);
	side(v_own.zy, w.x, vec3(0, 0, 1), vec3(0, 1, 0), slope, deep, lines); side(v_own.xz + 0.37, w.y, vec3(1, 0, 0), vec3(0, 0, 1), slope, deep, lines); side(v_own.xy + 0.71, w.z, vec3(1, 0, 0), vec3(0, 1, 0), slope, deep, lines);
	wn = normalize(wn - 1.7 * (slope - wn * dot(slope, wn)));
	float bed = COLOR.a / 0.95, shell = smoothstep(0.955, 0.985, bed), wet = 1.0 - smoothstep(0.02, 0.10, bed), to_sun = dot(wn, day), sun = max(to_sun, 0.0) * v_lit;
	vec3 c = mix(ice_dark, ice_pale, smoothstep(0.25, 0.80, 0.5 * deep.x + 0.6 * deep.y - 0.05)); c = mix(c, crack, 0.8 * max(smoothstep(0.56, 0.74, lines.x), 0.6 * smoothstep(0.60, 0.80, lines.y)));
	vec3 wall = mix(wall_dark, wall_pale, smoothstep(0.1, 1.0, bed)) * (0.7 + 0.5 * deep.x);
	float ice = smoothstep(0.34, 0.46, texture(gas_map, v_own.xz * 1.35 + v_own.y * 0.6).x + 0.25 * (deep.x - 0.5)) * (1.0 - 0.85 * smoothstep(0.50, 0.62, lines.x)) * wet; // new ice on the black water, broken into sheets: else the hole has no floor and one looks right through the world
	c = mix(mix(wall, mix(water, floor_ice * (0.32 + 0.55 * deep.x) * mix(0.30, 1.0, smoothstep(0.55, 0.95, COLOR.r)), ice), wet), c, shell);
	vec3 seen = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz); float turned = 1.0 - max(dot(wn, seen), 0.0);
	vec3 light = c * (sun_colour * strength * sun + fill * COLOR.r * COLOR.r * (0.6 + 0.4 * wn.y) * (1.0 - 0.9 * wet * (1.0 - ice))); light += sun_colour * v_lit * smoothstep(-0.05, 0.4, to_sun) * (ice_pale * 0.7 * COLOR.g * (1.0 - wet) + vec3(0.050, 0.076, 0.092) * turned * turned);
	vec3 plain = normalize(v_out); float rim = 1.0 - max(dot(plain, seen), 0.0), night = smoothstep(0.25, -0.15, dot(plain, day));
	light += edge * shell * (pow(rim, 12.0) + 0.10 * pow(rim, 3.0)) * mix(0.35, 1.0, night); // a thin cold line all round it: also its night is round
	light += c * shell * night * vec3(0.38, 0.42, 0.46) * (0.03 + 0.34 * pow(max(dot(wn, normalize(seen * 0.75 - day)), 0.0), 2.2)) * (1.0 - 0.75 * smoothstep(0.45, 0.85, rim)); // a weak light from the far side: one sees craters and cracks on its night too, and no flat film. It leaves the outermost edge dark, so that the thin cold line stands out
	light += wall_dark * 0.06 * (1.0 - shell) * (1.0 - wet); // the wall is ice: a little light comes through it
	ALBEDO = light;
}
