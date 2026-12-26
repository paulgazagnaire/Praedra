// The three upper ones of Charter's five layers of dust (charter_dust.gdshaderinc), over its ring, that runs into the first of them and comes out again. Drawn in the small picture behind the battle, one pixel for every dot.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled; // over the ring, which is solid
#include "res://Scripts/Battle/Space/world_common.gdshaderinc"
#include "res://Scripts/Battle/Space/Maps/charter_dust.gdshaderinc"
uniform float ring_high = 155.0;
uniform vec3 ring_axis = vec3(0.0, 1.0, 0.0);
void vertex() { v_dir = world_ray(VERTEX.xy, PROJECTION_MATRIX, INV_VIEW_MATRIX); POSITION = world_place(VERTEX.xy); }
void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT / KM, d = normalize(v_dir), to = middle - eye; float along = dot(to, d), near2 = dot(to, to) - along * along; vec4 c = vec4(0.0);
	float edge = 1.0 - smoothstep(radius * radius, (radius + 9.0) * (radius + 9.0), near2); // over the edge of the world they thin out: nothing hangs alone among the stars
	if (edge > 0.0) {
		float high = ring_high + 4.0, aside = dot(eye + d * (along - sqrt(max(high * high - near2, 0.0))) - middle, ring_axis), hides = smoothstep(9.0, 4.0, abs(aside)); // where the ring runs into it this layer is thick: it dives in and comes out again
		c = lay(c, sheet_c, on_ball(eye, d, along, near2, high), 1.0, 1.15 * edge, hides * edge, vec3(0.640, 0.440, 0.225));
		c = lay(c, sheet_a, on_ball(eye, d, along, near2, ring_high + 15.0) * vec2(-1.0, 1.0) + vec2(9.0, 16.0), 0.80, 0.90 * edge, 0.0, vec3(0.600, 0.480, 0.340));
		c = lay(c, sheet_b, on_ball(eye, d, along, near2, ring_high + 31.0) + vec2(-14.0, 9.0), 0.52, 0.80 * edge, 0.0, vec3(0.740, 0.545, 0.300));
	}
	if (c.a < 0.004) discard; ALBEDO = world_out(c.rgb / c.a, FRAGCOORD.xy) * c.a; ALPHA = c.a;
}
