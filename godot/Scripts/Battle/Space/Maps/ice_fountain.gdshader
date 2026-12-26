// The fountain out of the ice world (IceWorld): one column of vapour that stands out of the hole, comes into the sun, freezes and streams off. A band that turns to the eye; in it three layers of threads that run along it.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
uniform vec3 ink = vec3(0.250, 0.375, 0.420);  // in the sun
uniform vec3 dim = vec3(0.012, 0.040, 0.052);  // where it is thin
uniform float strong = 1.6;
uniform float dot_size = 2.0;

varying float v_sun; // which side of it the sun is on, and how much

void vertex() {
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, on = normalize(mat3(MODEL_MATRIX) * NORMAL), a = normalize(cross(on, CAMERA_POSITION_WORLD - p));
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(p + a * UV2.y * UV.y, 1.0); v_sun = dot(a, sun_dir);
}

void fragment() {
	float t = UV.x, along = UV2.x, x = UV.y, all = 0.0, young = 1.0 - smoothstep(0.035, 0.13, t), loose = smoothstep(0.035, 0.15, t); vec4 slow = textureLod(gas_map, vec2(along * 0.021 - drift * 0.0012, x * 0.05), 1.0); // it wanders and curls, more and more
	for (int i = 0; i < 3; i++) {
		float n = float(i), y = (x + (slow.x - 0.5) * (0.12 + 0.55 * loose + 0.7 * t) + 0.10 * (n - 1.0)) * (1.10 + 0.40 * n); vec2 q = vec2(along * 0.034 - drift * (0.0026 + 0.0006 * n), y * (0.070 + 0.03 * n) + 0.31 * n);
		vec4 m = texture(gas_map, q), f = texture(gas_map, vec2(q.x * 2.7, q.y * 3.9) + (m.xy - 0.5) * 0.10), g = texture(gas_map, vec2(q.x * 7.1, q.y * 9.3) + (f.xy - 0.5) * 0.06); y += (m.x - 0.5) * (0.5 + 1.1 * loose) + (f.x - 0.5) * (0.25 + 0.55 * loose); // its edge is lumps, no line
		float edge = exp(-y * y * mix(5.0, 2.9, loose)) * smoothstep(1.0, mix(0.70, 0.35, loose), abs(x)), lump = smoothstep(0.30, 0.66, 0.50 * m.x + 0.30 * slow.y + 0.20 * f.x);
		all += edge * mix(0.12 + 1.1 * lump, 0.07 * lump * lump, young) * (0.25 + 1.2 * f.x * f.x + 0.9 * g.x * g.x) * (1.0 + 0.8 * v_sun * y);
	}
	if (young > 0.0) for (int i = 0; i < 7; i++) { // where it leaves the hole it is no pipe: thin jets out of one long crack that lean apart, each begins, sways and runs out at a place of its own, and in each the vapour comes in puffs
		vec3 h = fract(sin(float(i) * vec3(12.99, 78.23, 37.72) + 1.7) * 43758.5); float up = max(t - 0.045 * h.x * h.x, 0.0), from = (float(i) - 3.0) * 0.22 + 0.26 * (h.y - 0.5);
		float puff = texture(gas_map, vec2(along * 0.090 - drift * (0.010 + 0.006 * h.z), 0.13 + 0.17 * float(i))).x, sway = texture(gas_map, vec2(along * 0.024 - drift * 0.004, 0.57 + 0.11 * float(i))).y - 0.5;
		float wide = 0.016 + 0.022 * h.y + 0.75 * up, off = (x - from * (0.50 + 5.0 * t) - sway * 10.0 * up) / wide;
		all += young * exp(-off * off) * smoothstep(0.0, 0.035, up) * exp(-up * (14.0 + 34.0 * h.z)) * (0.02 + 0.85 * smoothstep(0.36, 0.70, puff)) * (0.20 + 0.75 * h.x) * smoothstep(1.0, 0.75, abs(x));
	}
	all *= (1.0 + 0.5 * exp(-t * 16.0)) * smoothstep(0.0, 0.050, t) * smoothstep(1.0, 0.55, t) * mix(1.0, 0.50, smoothstep(0.10, 0.60, t)); all = 1.0 - exp(-max(all, 0.0) * strong);
	ALBEDO = sun_colour * mix(dim, ink * (1.0 + 0.7 * young), all) * all; ALPHA = 1.0;
}
