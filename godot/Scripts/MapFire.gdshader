// Paul 2026-12-14: an uprising as the info layers' dotted halo, "an animated orangey fiery gradient". A ring from SphereMargin outside
// the sphere outward, UV.x 0 at the inner edge and 1 at the rim; COLOR.rg the outward direction (0.5 + dir / 2), COLOR.b a seed per world.
// Flames: noise drifting outward over time thins and thickens the dots, and the colour runs yellow at the sphere through orange to deep red.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/MapDither.gdshaderinc"

uniform float unit_px = 1.0;
uniform vec2 grid_origin = vec2(0.0);
uniform float clock = 0.0;
uniform float peak = 0.95;
uniform float falloff = 1.6;
uniform vec3 hot = vec3(1.0, 0.60, 0.22);
uniform vec3 warm = vec3(0.95, 0.27, 0.08);
uniform vec3 deep = vec3(0.68, 0.08, 0.06);

float h21(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(h21(i), h21(i + vec2(1.0, 0.0)), f.x), mix(h21(i + vec2(0.0, 1.0)), h21(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	float t = clamp(UV.x, 0.0, 1.0);
	vec2 dir = normalize(COLOR.rg * 2.0 - 1.0);
	float seed = COLOR.b * 97.0;
	vec2 p = dir * (2.2 + t * 2.5) + vec2(seed);
	float n = vnoise(p * 1.4 - dir * clock * 1.3) * 0.65 + vnoise(p * 3.1 - dir * clock * 2.4 + 11.0) * 0.35;
	float density = peak * pow(1.0 - t, falloff) * (0.35 + 1.1 * n);
	if (!dot_lit(FRAGCOORD.xy, density, unit_px, grid_origin)) discard;
	float heat = clamp(1.05 - t * 1.25 + (n - 0.5) * 0.7, 0.0, 1.0);
	vec3 c = mix(deep, warm, smoothstep(0.15, 0.55, heat));
	c = mix(c, hot, smoothstep(0.78, 1.0, heat));
	COLOR = vec4(c, 0.95);
}
