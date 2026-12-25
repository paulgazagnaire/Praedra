// Dust in the air between the ships and the gas (SpaceShafts), out of its finished picture (space_shafts_view.gdshader). It is light that is added, on a sheet that lies under the ships: it veils the stones far below and the
// feet of the rocks, never a ship.
shader_type spatial;
render_mode blend_add, cull_disabled, unshaded, shadows_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D seen : repeat_disable, filter_nearest;
uniform float dot_size = 2.0;

void fragment() {
	ivec2 at = min(ivec2(FRAGCOORD.xy / dot_size), textureSize(seen, 0) - 1);
	ALBEDO = dots_stored(texelFetch(seen, at, 0).rgb, FRAGCOORD.xy, dot_size, 15.0); ALPHA = 1.0;
}
