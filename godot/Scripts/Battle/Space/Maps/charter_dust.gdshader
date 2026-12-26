// Two of Charter's three layers of dust (charter_dust.gdshaderinc): the one over its ring, that runs into the streams and comes out of them again, and the one right under the ships. Drawn in the small picture behind the battle, one pixel for every dot.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled; // over the ring, which is solid
#include "res://Scripts/Battle/Space/world_common.gdshaderinc"
#include "res://Scripts/Battle/Space/Maps/charter_dust.gdshaderinc"
uniform float ring_high = 155.0;
const float OVER_RING = 6.0, UNDER_SHIPS = 2.6, NEARER = 5.0; // the layer under the ships is a piece of the low one, so many times smaller
void vertex() { v_dir = world_ray(VERTEX.xy, PROJECTION_MATRIX, INV_VIEW_MATRIX); POSITION = world_place(VERTEX.xy); }
void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT / KM, d = normalize(v_dir), to = middle - eye; float along = dot(to, d), near2 = dot(to, to) - along * along, shell = ring_high + OVER_RING; vec4 c = vec4(0.0);
	if (near2 < shell * shell) {
		vec2 q = in_wind(on_map((eye + d * (along - sqrt(shell * shell - near2)) - middle) / shell)); float edge = 1.0 - smoothstep(radius * radius, shell * shell, near2); // over the edge of the world it thins out: nothing hangs alone among the stars
		c = dust(texture(streams, q / DUST_REACH * 0.5 + 0.5).ba, 1.0 * edge, 0.80, texture(grain, q * 0.100).g);
	}
	if (d.y < -0.05) {
		vec3 p = eye - d * ((UNDER_SHIPS + eye.y) / d.y); float far = length(p.xz); vec2 q = in_wind(vec2(dot(p, map_x), dot(p, map_y)));
		if (far < 17.0) c = over(dust(texture(streams, (q * NEARER + vec2(4.0, 21.0)) / DUST_REACH * 0.5 + 0.5).rg, 0.50 * (1.0 - smoothstep(9.0, 17.0, far)), 0.50, texture(grain, q * 0.170).g), c);
	}
	if (c.a < 0.004) discard; ALBEDO = world_out(c.rgb / c.a, FRAGCOORD.xy); ALPHA = c.a;
}
