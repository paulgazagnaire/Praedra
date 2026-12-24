// A curtain of the aurora (Night.Curtain): folds that wander along it, rays that stand in it, a sharp bright foot that fades upwards. It only adds light.
shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform float now = 0.0;
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform float bright = 1.0;
uniform float seed = 0.0;
uniform vec3 foot = vec3(0.10, 0.80, 0.62);
uniform vec3 top = vec3(0.34, 0.16, 0.62);
void vertex() {
	float s = UV.x + seed, k = now * 0.05; float fold = 1300.0 * sin(s * 0.47 + k * 1.3) + 620.0 * sin(s * 1.13 - k * 2.1 + 1.0) + 130.0 * sin(s * 2.7 + k * 3.7);
	VERTEX += NORMAL * fold; VERTEX.y += 260.0 * sin(s * 0.8 + k);
}
void fragment() {
	vec4 broad = texture(gas_map, vec2(UV.x * 0.035 + seed - now * 0.0012, 0.31)), rays = texture(gas_map, vec2(UV.x * 0.33 + seed + now * 0.004, 0.62 + UV.y * 0.05)), fine = texture(gas_map, vec2(UV.x * 1.3 - now * 0.010, 0.17 + UV.y * 0.04));
	float strong = 0.12 + 1.25 * smoothstep(0.36, 0.74, broad.x), ray = 0.25 + 1.1 * rays.x * rays.x * 1.6 + 0.5 * fine.z, reach = 0.35 + 0.65 * rays.y;
	float v = UV.y, prof = smoothstep(0.0, 0.055, v) * exp(-v * 3.6 / reach) + 0.22 * exp(-pow((v - 0.05) / 0.035, 2.0));
	vec3 c = mix(foot, top, smoothstep(0.10, 0.62, v / reach)) * prof * ray * strong * smoothstep(1.0, 0.7, v) * smoothstep(0.0, 0.12, UV2.x) * smoothstep(1.0, 0.88, UV2.x) * bright * 0.42;
	ALBEDO = given_on(dots(c * 0.85, FRAGCOORD.xy, dot_size, dot_levels), 1.0);
}
