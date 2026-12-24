// The dust in the canyon of The Broken Moon and before both its mouths: it glows red from the core, and where the sun gets at it, it is pale. A sheet right under the ships, looked at in four depths.
shader_type spatial;
render_mode blend_add, cull_disabled, unshaded, shadows_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform float dot_size = 2.0;
uniform vec2 half_size = vec2(33.0, 75.0); // units: how far it reaches across the canyon and along it
varying vec3 v_at;

void vertex() { v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT, d = normalize(v_at / UNIT - eye), light = vec3(0.0);
	for (int i = 0; i < 4; i++) {
		float n = float(i), y = -2.2 - 3.6 * n; vec3 p = eye + d * ((y - eye.y) / d.y); float out_ = abs(p.z) / half_size.y, wide = mix(0.30, 1.0, smoothstep(0.15, 0.85, out_)); // narrow between the halves, a fan before the mouths
		vec4 slow = textureLod(gas_map, p.xz * 0.0038 + vec2(0.31 * n, -sign(p.z) * drift * 0.0005), 1.0); vec2 q = p.xz + (slow.yz - 0.5) * 26.0; vec4 m = texture(gas_map, vec2(q.x * 0.0105, q.y * 0.0048 - sign(p.z) * drift * 0.0011) + 0.23 * n);
		float across = q.x / (half_size.x * wide), much = exp(-across * across * 2.2) * smoothstep(1.0, 0.35, abs(q.y) / half_size.y); much *= smoothstep(0.34, 0.78, 0.6 * m.x + 0.4 * slow.x) * (0.35 + 1.1 * m.z);
		float hot = exp(-pow(length(p.xz / half_size * vec2(2.6, 2.1)), 2.0));
		light += much * (mix(vec3(0.16, 0.012, 0.010), vec3(1.10, 0.085, 0.036), hot) * hot * 1.5 + vec3(0.21, 0.165, 0.150) * sun_colour * shade_at(p) * 0.55 * (1.0 - hot));
	}
	ALBEDO = dots_stored(light * 0.62, FRAGCOORD.xy, dot_size, 15.0); ALPHA = 1.0;
}
