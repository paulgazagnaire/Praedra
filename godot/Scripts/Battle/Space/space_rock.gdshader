// An asteroid (check L8): smooth, bright on the sunny side, dark on ours. Its skin and the shadows on it come finished from SpaceBake; only ships still throw live ones on it. The part that stands in the gas fades into the gas behind it.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform sampler2D stone_map : repeat_disable, filter_linear_mipmap;   // SpaceBake.Skin.Stone: fine slopes (world), colour
uniform sampler2D stone_light : repeat_disable, filter_linear_mipmap; // SpaceBake.Skin.Light: how much of the sun each spot sees past this rock and the others
uniform float stone_px = 1024.0;                                      // pixels across stone_map
uniform vec3 middle;                                                  // of the rock, units
uniform vec3 stone = vec3(0.115, 0.125, 0.118);
uniform float sun_strength = 4.8;
uniform vec3 sky_light = vec3(0.08, 0.108, 0.12);
uniform vec3 gas_light = vec3(0.056, 0.136, 0.116);
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform float fog_far = 0.0018;
uniform float fog_from = 160.0;

varying vec3 v_n;
varying vec3 v_world;
varying vec3 v_albedo;
varying vec3 v_sky;
varying vec3 v_gas_dark;
varying vec3 v_gas_lit;
varying float v_sunk;
varying float v_shade;

void vertex() {
	v_n = (MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT;
}

// the ball of directions around the rock's middle, unrolled into a square (SpaceBake.Unroll)
vec2 unrolled(vec3 d) {
	d /= abs(d.x) + abs(d.y) + abs(d.z);
	vec2 q = d.y >= 0.0 ? d.xz : (1.0 - abs(d.zx)) * vec2(d.x < 0.0 ? -1.0 : 1.0, d.z < 0.0 ? -1.0 : 1.0);
	return q * 0.5 + 0.5;
}

void fragment() {
	vec3 way = normalize(v_world - middle);
	vec2 at = unrolled(way);
	float lod = max(log2(sqrt(length(dFdx(way)) * length(dFdy(way))) * stone_px * 0.27), 0.0);
	vec4 st = textureLod(stone_map, at, lod);
	v_shade = textureLod(stone_light, at, max(lod - 1.0, 0.0)).r;
#ifdef NO_SHADE
	v_shade = 1.0;
#endif
	vec3 n = normalize(v_n);
	vec3 slope = (st.rgb * 255.0 - 128.0) / 127.0 * 2.0; // SpaceBake.SlopeMost
	vec3 wn = normalize(n - (slope - dot(slope, n) * n));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
	v_albedo = stone * st.a * 2.5;
	v_sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) * clamp(1.0 + 1.6 * dot(wn - n, sun_dir), 0.4, 2.2); // the haze on the sun's side glows a little: it draws the folds of the dark side
#ifndef NO_FIRE_LIGHT
	v_sky += fire_on_stone(field_light(v_world.xz + wn.xz * 4.0).rgb) * 0.32 * clamp(0.75 - 0.5 * wn.y, 0.0, 1.0);
#endif
	float sunk = 1.0 - exp(-max(GAS_Y + 1.7 - v_world.y, 0.0) * 0.20);
	v_sunk = max(sunk, clamp(0.05 + (length(VERTEX) / UNIT - fog_from) * fog_far, 0.0, 0.42));
	vec3 eye = CAMERA_POSITION_WORLD / UNIT;
	vec3 dark, lit;
	vec3 d = normalize(v_world - eye);
	gas_colour(eye, d, dark, lit);
	v_gas_dark = dark; v_gas_lit = mix(dark, lit, shade_on_gas((eye + d * ((GAS_Y - eye.y) / d.y)).xz)); // the very gas that lies in front of this spot
	ALBEDO = vec3(1.0);
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0), sun = ATTENUATION * v_shade;
		vec3 c = v_albedo * (sun_colour * sun_strength * nl * sun + v_sky);
		vec3 g = mix(v_gas_dark, v_gas_lit, ATTENUATION);
#ifndef NO_DOTS
		if (v_sunk > 0.45) g = dots(g, FRAGCOORD.xy, dot_size, dot_levels);
#endif
		DIFFUSE_LIGHT += stored(mix(c, g, v_sunk));
	} else {
		DIFFUSE_LIGHT += stored_on(v_albedo * LIGHT_COLOR * (0.6 * lamp_falls(ATTENUATION) * clamp(dot(NORMAL, LIGHT), 0.0, 1.0) / PI), vec3(0.022));
	}
}
