// What the sun drives off the ice (The Ice Field): long bright streams, all the same way, away from the sun. How much of it there is where comes finished (Ice.Streams, laid along the wind); here it moves, in three layers under the ships.
// Worked out once for every dot of the picture (SpaceDots).
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);   // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot
uniform sampler2D streams : repeat_disable, filter_linear; // x along the wind, y across: how much
uniform float wide = 640.0;                                // units across that picture
uniform vec3 ink = vec3(0.74, 0.90, 0.92);
uniform float strong = 1.0;
uniform vec4 world = vec4(0.0, 0.0, 0.0, 2.0);             // the ice world far below: the way there, and the cosine of half its width. Before it the streams are thin: over its dark hole they looked like the sky seen through it

void fragment() {
	vec2 at = FRAGCOORD.xy; vec3 d = normalize(ray_0 + ray_x * at.x + ray_y * at.y); vec2 wind = -normalize(sun_dir.xz), side = vec2(-wind.y, wind.x); float all = 0.0;
	for (int i = 0; i < 3; i++) {
		float n = float(i), y = -1.7 - 1.7 * n; vec3 p = eye + d * ((y - eye.y) / d.y); vec2 q = vec2(dot(p.xz, wind), dot(p.xz, side));
		vec4 slow = textureLod(gas_map, q * 0.0021 + vec2(-drift * 0.0009, 0.37 * n), 1.0); q.y += (slow.y - 0.5) * 15.0; q.x += (slow.z - 0.5) * 60.0; // it wanders and curls as it goes
		float much = textureLod(streams, q / wide + 0.5, 0.0).r; vec2 k = vec2(q.x * 0.00062 - drift * 0.0010 * (1.0 + 0.3 * n), q.y * 0.0066 + 0.29 * n);
		vec4 m = texture(gas_map, k), f = texture(gas_map, vec2(k.x * 3.1, k.y * 2.7 + (m.y - 0.5) * 0.10)); float body = smoothstep(0.42, 0.76, 0.66 * m.x + 0.34 * slow.x);
		all += much * (body * (0.55 + 0.9 * f.y) + 0.8 * body * smoothstep(0.50, 0.85, f.x) + 0.04 * f.x) * mix(0.25, 1.0, shade_at(p));
	}
	all = 1.0 - exp(-all * strong * mix(0.75, 0.16, smoothstep(world.w - 0.0006, world.w + 0.0014, dot(d, world.xyz))));
	COLOR = d.y < -0.05 ? vec4(mix(vec3(0.05, 0.42, 0.46), ink, smoothstep(0.1, 0.7, all)) * sun_colour * (all * all * 1.45 + all * 0.05), 1.0) : vec4(0.0, 0.0, 0.0, 1.0);
}
