// Another sun far below the field: a disc, a glow round it and, if wanted, thin beams. Dots, because it belongs to the far distance.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec3 way = vec3(0.0, -1.0, 0.0);
uniform float size = 0.01;      // half the disc, as a tangent
uniform vec3 colour = vec3(1.4, 1.25, 1.0);
uniform float glow_wide = 12.0;
uniform float glow = 0.5;
uniform float beams = 0.0;
uniform float dot_size = 2.0;
varying vec2 v_at;
void vertex() {
	vec3 to = mat3(VIEW_MATRIX) * way, side = normalize(cross(to, vec3(0.0, 1.0, 0.0))), up = cross(side, to);
	float wide = size * glow_wide;
	v_at = VERTEX.xy * glow_wide;
	vec4 p = PROJECTION_MATRIX * vec4(to + (side * VERTEX.x + up * VERTEX.y) * wide, 1.0);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION = vec4(p.xy, p.w * 0.99999, p.w);
#else
	POSITION = vec4(p.xy, p.w * 0.00001, p.w);
#endif
}
void fragment() {
	float r = length(v_at), px = fwidth(r), rest = clamp(1.0 - r / glow_wide, 0.0, 1.0);
	float g = glow * rest * rest * (0.10 + 0.9 / (1.0 + 0.55 * r * r)), a = atan(v_at.y, v_at.x);
	if (beams > 0.0) g += beams * rest * rest * 0.5 * pow(abs(cos(a * 3.0)), 90.0) * exp(-r * 0.22);
	vec3 c = colour * (4.0 * smoothstep(1.0 + px, 1.0 - px, r) + g);
#ifndef NO_DOTS
	ALBEDO = dots_stored(c, FRAGCOORD.xy, dot_size, 15.0);
#else
	ALBEDO = stored(c);
#endif
}
