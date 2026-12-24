// A thick cloud that hides ships (check L3), of any colour, with stars and lightning in it: a walk through a finished block of fog (SpaceClouds). The block knows how thick the cloud is at every spot (r), how much
// sun gets there (g), how much of the light of its own stars (b, square root) and how far it is to the next cloudy spot (a). Dots like the gas, because it is gas (check L10).
shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler3D block : repeat_disable, filter_linear;
uniform sampler3D fine_map : repeat_enable, filter_linear;            // SkyNoise.Fine: billows, threads
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D field_map : repeat_disable, filter_linear;          // SpaceField: left half light of fire
uniform float field_span = 444.4;
uniform vec3 at;        // middle of the block, units
uniform vec3 half_size;
uniform float hard = 1.7;
uniform float up = 7.5; // how high it stands over the ships
uniform vec3 lit = vec3(0.24, 0.38, 0.30);
uniform vec3 body = vec3(0.030, 0.066, 0.056);
uniform vec3 deep = vec3(0.006, 0.017, 0.016);
uniform vec3 edge = vec3(0.10, 0.36, 0.33); // where it is thin
uniform vec3 glow = vec3(0.0);
uniform vec3 bolt = vec3(0.85, 0.80, 1.0);
uniform vec4 flash = vec4(0.0); // where and how bright
uniform float threads = 0.0;    // 1: its nearest detail is threads, not billows
uniform float thick = 1.35;     // how much a unit of it hides
uniform vec4 ships[24];         // every ship the player sees: where (units), and how far from its middle the cloud is thin
uniform int ship_count = 0;
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
varying vec3 v_world;
const int STEPS = 46;
const float SKIP = 16.0; // SpaceClouds.SkipMost

void vertex() { v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT; }

vec3 fire_light(vec2 p) {
	vec2 u = p / field_span + 0.5;
	return textureLod(field_map, vec2(clamp(u.x, 0.001, 0.999) * 0.5, clamp(u.y, 0.001, 0.999)), 0.0).rgb;
}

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
	float ds = clamp(0.0045 * length(at - eye), 0.62, 1.5); // far away a longer step is as good
	float t = t0 + ds * jitter, through = 1.0;
	float toward = pow(max(dot(d, sun_dir), 0.0), 3.0); // thin edges shine when one looks towards the sun
	vec3 c = vec3(0.0), sun_c = sun_colour * 3.0 * (1.0 + 0.8 * toward);
	vec3 per = 0.5 / half_size;
	vec2 across = normalize(sun_dir.xz) / max(half_size.x, half_size.z);
	for (int i = 0; i < STEPS && t < t1; i++) {
		vec3 p = eye + d * t;
		vec4 v = textureLod(block, (p - at) * per + 0.5, 0.0);
		float q = (v.r - 0.5) * 2.5;
		if (q <= -0.15) { t += max(v.a * SKIP, ds); continue; }
		vec2 f2 = textureLod(fine_map, p * 0.083, 0.0).rg;
		float fine = mix(f2.r, f2.g, threads * 0.45);
		if (threads > 0.0) fine = mix(fine, textureLod(fine_map, p * vec3(0.031, 0.037, 0.029) + fine * 0.05, 0.0).g * 1.15, 0.55); // long wisps, bent by the small ones
		q = clamp((q + (fine - 0.42) * mix(0.30, 0.62, threads)) * hard, 0.0, 1.0);
		t += ds;
		if (q <= 0.004) continue;
		float s = v.g * sqrt(v.g) * (0.45 + 1.0 * fine) * mix(0.10, 1.45, smoothstep(-0.75, 0.75, dot(p.xz - at.xz, across))); // the side towards the sun is the bright one
		float high = clamp(p.y / up * 0.5 + 0.5, 0.0, 1.0);
		float g = v.b * v.b;
		vec3 hue = mix(edge, lit, smoothstep(0.05, 0.75, q));
		vec3 li = sun_c * hue * s + mix(deep, body, clamp(0.25 + 0.55 * high + 0.9 * (fine - 0.5), 0.0, 1.0)) + glow * g * (0.30 + 1.2 * fine) * (0.7 + 2.2 * g);
		if (flash.w > 0.0) { vec3 e = (p - flash.xyz) * 0.085; float r2 = dot(e, e); li += bolt * flash.w * (5.0 * exp(-r2 * 3.2) + 0.60 * exp(-r2 * 0.55)) * (0.15 + 1.5 * fine * fine); }
#ifndef NO_FIRE_LIGHT
		if (through > 0.4) li += (body * 6.0 + lit) * fire_light(p.xz) * 0.55;
#endif
		float al = 1.0 - exp(-q * ds * thick);
		c += through * al * li;
		through *= 1.0 - al;
		if (through < 0.03) { through = 0.0; break; }
	}
	float k = 1.0 - through;
	if (k < 0.004) discard;
	float clear = 0.0; // over a ship one sees it thins out softly, so that its hull can be read
	for (int i = 0; i < ship_count; i++) { vec3 e = ships[i].xyz - eye; float r = length(cross(e, d)) / ships[i].w; clear = max(clear, 1.0 - smoothstep(0.45, 1.25, r)); }
	c /= k;
#ifndef NO_DOTS
	c = dots(c, FRAGCOORD.xy, dot_size, dot_levels);
#endif
#ifdef WHITE
	c = vec3(100.0); // for measuring: how much it hides and nothing else
#endif
	ALBEDO = given(c);
	ALPHA = k * (1.0 - 0.66 * clear);
}
