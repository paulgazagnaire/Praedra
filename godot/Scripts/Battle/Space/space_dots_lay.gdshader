// Lays the finished picture of a layer (SpaceDots) over what lies behind it: light that is added, on a sheet under the ships. It veils the stones far below and the feet of the rocks, never a ship.
shader_type spatial;
render_mode blend_add, cull_disabled, unshaded, shadows_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D seen : repeat_disable, filter_nearest;
uniform float dot_size = 2.0;
uniform bool behind = false; // it lies behind everything solid, and the rocks put it on themselves (space_body.gdshader, film_at): else it cuts a great rock along a hard line, and what lies under that looks like a film one sees through

void vertex() {
	POSITION = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	if (behind) POSITION.z = -POSITION.w * 0.99999;
#else
	if (behind) POSITION.z = POSITION.w * 0.00001;
#endif
}

void fragment() {
	ivec2 at = min(ivec2(FRAGCOORD.xy / dot_size), textureSize(seen, 0) - 1);
	ALBEDO = dots_stored(texelFetch(seen, at, 0).rgb, FRAGCOORD.xy, dot_size, 15.0); ALPHA = 1.0;
}
