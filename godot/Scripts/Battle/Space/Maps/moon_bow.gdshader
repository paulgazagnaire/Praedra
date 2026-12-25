// The dust between the stones of the bow (The Broken Moon): fine threads along the moon's old way, thick near the wound, thin where it goes round the planet.
shader_type spatial;
render_mode blend_add, cull_disabled, unshaded, shadows_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
uniform float dot_size = 2.0;

void fragment() {
	float on = abs(UV.x), off = UV.y * 2.0 - 1.0; vec4 a = texture(gas_map, vec2(UV.x * 0.23, UV.y * 0.21)), b = texture(gas_map, vec2(UV.x * 0.61 + 0.3, UV.y * 0.83));
	float much = exp(-off * off * 5.0) * smoothstep(1.0, 0.7, abs(off)) * smoothstep(0.28, 0.72, 0.6 * a.x + 0.4 * b.x) * (0.35 + 0.9 * b.y) * mix(1.0, 0.45, smoothstep(0.2, 1.8, on)) * smoothstep(0.05, 0.22, on) * (UV.x < 0.0 ? smoothstep(1.10, 1.45, on) * 0.7 : 1.0);
	vec3 n = normalize(cross(dFdx(VERTEX), dFdy(VERTEX))); much *= smoothstep(0.04, 0.22, abs(dot(n, normalize(VERTEX)))); // seen from its edge all its dust would lie in one bright line
	ALBEDO = dots_stored(vec3(0.40, 0.30, 0.36) * sun_colour * much, FRAGCOORD.xy, dot_size, 15.0); ALPHA = 1.0;
}
