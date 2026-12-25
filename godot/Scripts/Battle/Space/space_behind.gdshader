// Lays the picture of what is behind the battle under it, where a place has no gas (with gas space_gas.gdshader does it on the way). Here the dots fall on it.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_behind.gdshaderinc"
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
void vertex() {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION = vec4(VERTEX.xy, 0.99999, 1.0);
#else
	POSITION = vec4(VERTEX.xy, 0.00001, 1.0);
#endif
}
void fragment() {
	vec4 far = behind_at(FRAGCOORD.xy); if (far.a < 0.004) discard;
#ifndef NO_DOTS
	ALBEDO = dots_stored(far.rgb / far.a, FRAGCOORD.xy, dot_size, dot_levels);
#else
	ALBEDO = stored(far.rgb / far.a);
#endif
	ALPHA = min(far.a, 1.0);
}
