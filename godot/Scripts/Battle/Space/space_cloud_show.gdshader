// The picture of all thick clouds (SpaceClouds, drawn on its own by SpaceHalf), laid over the scene wherever nothing solid stands in one of them; there the clouds themselves are drawn (space_clouds).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_cloud_walk.gdshaderinc"
uniform sampler2D half_map : repeat_disable, filter_linear;
uniform float half_share = 1.0; // how much of it is used (SpaceHalf.Share), and where that ends
uniform vec2 half_most = vec2(1.0);
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
void vertex() { POSITION = vec4(VERTEX.xy, 0.5, 1.0); }
void fragment() {
	vec4 v = textureLod(half_map, min(SCREEN_UV * half_share, half_most), 0.0); if (v.a < 0.004) discard;
	float z = textureLod(depth_map, SCREEN_UV, 0.0).x;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec4 p4 = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z * 2.0 - 1.0, 1.0);
#else
	vec4 p4 = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
#endif
	vec3 solid = p4.xyz / p4.w; vec4 far = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, 0.5, 1.0); vec3 eye = CAMERA_POSITION_WORLD / UNIT, d = normalize(mat3(INV_VIEW_MATRIX) * (far.xyz / far.w));
	if (solid_in(eye, d, length(solid) / UNIT)) discard;
	vec3 c = untone(v.rgb / v.a);
#ifndef NO_DOTS
	c = dots(c, FRAGCOORD.xy, dot_size, dot_levels);
#endif
	ALBEDO = given(c); ALPHA = v.a;
}
