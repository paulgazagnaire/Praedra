// The far sky (layer 2): one picture of the directions one can look to, so it only turns with the camera and never slides (SpaceBackdrop.FarSky).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_seen.gdshaderinc"
uniform sampler2D far_map : repeat_disable, filter_linear_mipmap;
uniform float reach = 2.2;
uniform float most = 0.5;
uniform float dot_size = 2.0;
varying vec3 v_way;
void vertex() {
	vec4 p = INV_PROJECTION_MATRIX * vec4(VERTEX.xy, 0.5, 1.0);
	v_way = (INV_VIEW_MATRIX * vec4(p.xyz / p.w, 0.0)).xyz;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION = vec4(VERTEX.xy, 0.99999, 1.0);
#else
	POSITION = vec4(VERTEX.xy, 0.00001, 1.0);
#endif
}
void fragment() {
	if (gas_hides(FRAGCOORD.xy, dot_size)) discard;
	vec3 d = v_way / max(-v_way.y, 1e-4), c = texture(far_map, d.xz / reach * 0.5 + 0.5).rgb;
	c = c * c * most;
#ifndef NO_DOTS
	ALBEDO = dots_stored(c, FRAGCOORD.xy, dot_size, 15.0);
#else
	ALBEDO = stored(c);
#endif
	ALPHA = 1.0;
}
