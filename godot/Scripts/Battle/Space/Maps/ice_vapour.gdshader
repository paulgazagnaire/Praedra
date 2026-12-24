// What the sun drives off the ice (The Ice Field): long bright streams, all the same way, away from the sun. How much of it there is where comes finished (Ice.Streams, laid along the wind); here it moves, in three layers under the ships.
shader_type spatial;
render_mode blend_add, cull_disabled, unshaded, shadows_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform float dot_size = 2.0;
uniform sampler2D streams : repeat_disable, filter_linear; // x along the wind, y across: how much
uniform float wide = 640.0;                                // units across that picture
uniform vec3 ink = vec3(0.55, 0.70, 0.72);
uniform float strong = 1.0;
varying vec3 v_at;

void vertex() { v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT, d = normalize(v_at / UNIT - eye); vec2 wind = -normalize(sun_dir.xz), side = vec2(-wind.y, wind.x); float all = 0.0;
	for (int i = 0; i < 3; i++) {
		float y = -1.7 - 1.5 * float(i); vec3 p = eye + d * ((y - eye.y) / d.y); vec2 q = vec2(dot(p.xz, wind), dot(p.xz, side));
		float much = textureLod(streams, q / wide + 0.5, 0.0).r;
		vec4 m = texture(gas_map, vec2(q.x * 0.0009 - drift * 0.0012 * (1.0 + 0.3 * float(i)), q.y * 0.0105 + 0.29 * float(i))), k = texture(gas_map, vec2(q.x * 0.0031 - drift * 0.0034, q.y * 0.021 + 0.41 * float(i)));
		float threads = smoothstep(0.30, 0.80, 0.62 * m.x + 0.38 * k.x) * (0.5 + 0.9 * k.y + 0.8 * m.z);
		all += much * threads * mix(0.30, 1.0, shade_at(p));
	}
	all = 1.0 - exp(-all * strong * 0.6);
	ALBEDO = dots_stored(ink * sun_colour * all * all * 1.1 + ink * sun_colour * all * 0.12, FRAGCOORD.xy, dot_size, 15.0); ALPHA = 1.0;
}
