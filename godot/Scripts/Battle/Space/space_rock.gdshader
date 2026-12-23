// An asteroid (check L8): smooth, bright on the sunny side, dark on ours. The part that stands in the gas fades into the gas behind it.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
uniform sampler2D rough : repeat_enable, filter_linear_mipmap_anisotropic; // SpaceLook.RockSkin: slope x, slope y, height, mottling
uniform vec3 stone = vec3(0.115, 0.125, 0.118);
uniform float sun_strength = 4.8;
uniform vec3 sky_light = vec3(0.08, 0.108, 0.12);
uniform vec3 gas_light = vec3(0.056, 0.136, 0.116);
uniform float grain = 1.0;      // how many times the skin repeats: more on a bigger rock
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform float fog_far = 0.0018;
uniform float fog_from = 160.0;

varying vec3 v_p;
varying vec3 v_n;
varying vec3 v_world;
varying vec3 v_albedo;
varying vec3 v_sky;
varying vec3 v_gas_dark;
varying vec3 v_gas_lit;
varying float v_sunk;
varying vec3 v_wn;

void vertex() {
	v_p = VERTEX; v_n = NORMAL;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT;
}

void skin(vec3 p, vec3 w, out vec3 slope, out vec2 tone_h) {
	vec4 x = texture(rough, p.zy), y = texture(rough, p.xz + 0.31), z = texture(rough, p.xy + 0.67);
	vec2 sx = x.xy * 2.0 - 1.0, sy = y.xy * 2.0 - 1.0, sz = z.xy * 2.0 - 1.0;
	slope = vec3(0.0, sx.y, sx.x) * w.x + vec3(sy.x, 0.0, sy.y) * w.y + vec3(sz.x, sz.y, 0.0) * w.z;
	tone_h = x.zw * w.x + y.zw * w.y + z.zw * w.z;
}

void fragment() {
	vec3 n = normalize(v_n), w = pow(abs(n), vec3(4.0));
	w /= w.x + w.y + w.z;
	vec3 s1, s2; vec2 t1, t2;
	skin(v_p * 0.42 * grain, w, s1, t1);
	skin(v_p * 1.9 * grain + 0.2, w, s2, t2);
	v_wn = normalize((MODEL_MATRIX * vec4(n, 0.0)).xyz);
	vec3 slope = s1 * 1.15 + s2 * 1.6;
	n = normalize(n - (slope - dot(slope, n) * n));
	vec3 wn = normalize((MODEL_MATRIX * vec4(n, 0.0)).xyz);
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
	v_albedo = stone * (0.50 + 1.25 * t1.x * t1.x) * (0.72 + 0.55 * t2.y) * (0.80 + 0.40 * t1.y);
	v_sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) * (0.55 + 0.6 * t1.x);
#ifndef NO_FIRE_LIGHT
	v_sky += field_light(v_world.xz + wn.xz * 4.0).rgb * 0.32 * clamp(0.75 - 0.5 * wn.y, 0.0, 1.0);
#endif
	float sunk = 1.0 - exp(-max(GAS_Y + 1.7 - v_world.y, 0.0) * 0.20);
	v_sunk = max(sunk, clamp(0.05 + (length(VERTEX) / UNIT - fog_from) * fog_far, 0.0, 0.42));
	vec3 eye = CAMERA_POSITION_WORLD / UNIT;
	vec3 dark, lit;
	gas_colour(eye, normalize(v_world - eye), dark, lit);
	v_gas_dark = dark; v_gas_lit = lit;
	ALBEDO = vec3(1.0);
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
		vec3 c = v_albedo * (sun_colour * sun_strength * nl * ATTENUATION + v_sky);
		vec3 g = mix(v_gas_dark, v_gas_lit, ATTENUATION * smoothstep(-0.05, 0.25, dot(v_wn, sun_dir))); // the gas around it lies in its shadow or in the sun, like the side we see
#ifndef NO_DOTS
		if (v_sunk > 0.45) g = dots(g, FRAGCOORD.xy, dot_size, dot_levels);
#endif
		DIFFUSE_LIGHT += mix(c, g, v_sunk);
	} else {
		DIFFUSE_LIGHT += added(v_albedo * LIGHT_COLOR * (ATTENUATION * clamp(dot(NORMAL, LIGHT), 0.0, 1.0) / PI), 1.0);
	}
}
