// A sky that was drawn on its own (SpaceHalf), laid behind everything. The dots come last, on the points of the screen.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D half_map : repeat_disable, filter_linear;
uniform float dot_size = 2.0;   // screen pixels
uniform float dot_levels = 15.0;
void vertex() {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION = vec4(VERTEX.xy, 0.999995, 1.0);
#else
	POSITION = vec4(VERTEX.xy, 0.000005, 1.0);
#endif
}
void fragment() {
	vec3 c = untone(textureLod(half_map, SCREEN_UV, 0.0).rgb);
#ifndef NO_DOTS
	ALBEDO = dots_stored(c, FRAGCOORD.xy, dot_size, dot_levels);
#else
	ALBEDO = stored(c);
#endif
}
