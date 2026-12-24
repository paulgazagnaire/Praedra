// The thick cloud that hides ships (check L3): a walk through a finished block of fog. The block (SpaceCloud) already knows how thick the cloud is
// at every spot and how much sun gets there. Dots like the gas, because it is gas (check L10).
shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
uniform sampler3D block : repeat_disable, filter_linear;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
uniform vec3 at; // middle of the block
uniform float foot; // height of the cloud's own middle
uniform vec3 half_size;
uniform float hard = 1.7;
uniform vec3 cloud_colour = vec3(-1.0); // its own; below 0: the gas's
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
varying vec3 v_world;
const int STEPS = 30;

void vertex() { v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT; }

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT, d = normalize(v_world - eye);
	vec3 a = (at - half_size - eye) / d, b = (at + half_size - eye) / d, lo = min(a, b), hi = max(a, b);
	float t0 = max(max(lo.x, lo.y), max(lo.z, 0.0)), t1 = min(hi.x, min(hi.y, hi.z));
	float z = textureLod(depth_map, SCREEN_UV, 0.0).x;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec4 p4 = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z * 2.0 - 1.0, 1.0);
#else
	vec4 p4 = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
#endif
	t1 = min(t1, length(p4.xyz / p4.w) / UNIT);
	if (t1 <= t0) discard;
	float jitter = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
	float ds = (t1 - t0) / float(STEPS), through = 1.0;
	vec3 c = vec3(0.0), sun_c = sun_colour * vec3(1.10, 1.067, 1.022) * 3.1, tint = cloud_colour.r < 0.0 ? mix(gas_mid, gas_hi, 0.72) * 1.15 : cloud_colour;
	vec2 sd = normalize(sun_dir.xz);
	for (int i = 0; i < STEPS; i++) {
		vec3 p = eye + d * (t0 + ds * (float(i) + jitter));
		vec2 v = textureLod(block, (p - at) / half_size * 0.5 + 0.5, 0.0).rg;
		float q = (v.r - 0.5) * 2.5;
		if (q <= -0.12) continue;
		float fine = textureLod(noise, p.xz * 0.055 + p.y * 0.043, 0.0).r - 0.5; // small bulges the block is too coarse for
		q = clamp((q + fine * 0.30) * hard, 0.0, 1.0);
		if (q <= 0.004) continue;
		float g = clamp(sun_side(p.xz, sd), 0.0, 1.0), sun = mix(0.085, 1.0, g * g * (0.4 + 0.6 * g)) * 2.5;
		float s = v.g * (1.0 - 0.30 * exp(-q * 4.0));
		vec3 li = sun_c * s * (sun * 0.8 + 0.62) + vec3(0.15, 0.23, 0.24) * max(0.20 + 0.075 * (p.y - foot), 0.05);
#ifndef NO_FIRE_LIGHT
		if (i % 4 == 0) c += through * tint * field_light(p.xz).rgb * 0.45 * (1.0 - exp(-q * ds * 5.4));
#endif
		float al = 1.0 - exp(-q * ds * 1.35);
		c += through * al * tint * li;
		through *= 1.0 - al;
		if (through < 0.01) break;
	}
	float k = 1.0 - through;
	if (k < 0.004) discard;
	c /= k;
#ifndef NO_DOTS
	c = dots(c, FRAGCOORD.xy, dot_size, dot_levels);
#endif
#ifdef WHITE
	c = vec3(100.0); // for measuring: how much it hides and nothing else
#endif
	ALBEDO = given(c);
	ALPHA = k;
}
