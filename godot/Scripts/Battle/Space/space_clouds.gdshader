// A thick cloud that hides ships (check L3), of any colour, with stars and lightning in it, where something solid stands in it: there it is walked through up to the ship or the rock (space_cloud_walk). Everywhere else the
// picture of all clouds is laid in (space_cloud_show). Dots like the gas, because it is gas (check L10).
shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_cloud_walk.gdshaderinc"
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
varying vec3 v_world;
void vertex() { v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT; }

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT, d = normalize(v_world - eye);
	float z = textureLod(depth_map, SCREEN_UV, 0.0).x;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec4 p4 = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z * 2.0 - 1.0, 1.0);
#else
	vec4 p4 = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
#endif
	float solid = length(p4.xyz / p4.w) / UNIT;
#ifndef WHITE
	if (!solid_in(eye, d, solid)) discard;
#endif
	vec2 t = through_box(eye, d, at, half_size); t.y = min(t.y, solid); if (t.y <= t.x) discard;
	vec4 v = walk(eye, d, t.x, t.y, FRAGCOORD.xy); if (v.a < 0.004) discard; vec3 c = v.rgb;
#ifndef NO_DOTS
	c = dots(c, FRAGCOORD.xy, dot_size, dot_levels);
#endif
#ifdef WHITE
	c = vec3(100.0); // for measuring: how much it hides and nothing else
#endif
	ALBEDO = given(c); ALPHA = v.a;
}
