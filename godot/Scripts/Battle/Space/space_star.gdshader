// The stars (layer 1): a square of one, two or three points each, on whole pixels, so that they stay sharp and never twinkle while the camera turns. VERTEX is the direction, CUSTOM0 the light and the size.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_seen.gdshaderinc"
uniform float point = 1.0; // pixels in a point
uniform vec4 balls[6]; uniform int ball_n = 0; // planets and moons as the camera sees them: the way there, and the cosine of half their width
varying vec4 v_light;
varying vec2 v_at;
void vertex() {
	vec4 p = PROJECTION_MATRIX * vec4(mat3(VIEW_MATRIX) * VERTEX, 1.0);
	float size = CUSTOM0.a * point;
	vec2 px = floor((p.xy / p.w * 0.5 + 0.5) * VIEWPORT_SIZE) + UV * size;
	v_light = CUSTOM0; v_at = UV * CUSTOM0.a;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION = vec4(px / VIEWPORT_SIZE * 2.0 - 1.0, 0.99999, 1.0);
#else
	POSITION = vec4(px / VIEWPORT_SIZE * 2.0 - 1.0, 0.00001, 1.0);
#endif
	// drawn over the gas and the planets, so each asks whether it can be seen; its middle decides, or its corners would disagree
	ivec2 dot_at = ivec2(clamp((p.xy / p.w * 0.5 + 0.5) * gas_dots, vec2(0.0), gas_dots - 1.0)); float through = 1.0 - texelFetch(gas_view, dot_at + ivec2(int(gas_dots.x), 0), 0).a;
	for (int i = 0; i < ball_n; i++) if (dot(VERTEX, balls[i].xyz) > balls[i].w) through = 0.0;
	v_light.rgb *= through; if (through < 0.15) POSITION = vec4(9.0, 9.0, 0.0, 1.0);
	if (p.w <= 0.0) POSITION = vec4(9.0, 9.0, 0.0, 1.0);
}
void fragment() {
	vec3 c = v_light.rgb;
	if (v_light.a > 2.5) { vec2 q = abs(floor(v_at) - 1.0); c *= q.x + q.y > 1.5 ? 0.0 : q.x + q.y > 0.5 ? 0.30 : 1.0; } // the few bright ones: a small cross
	else if (v_light.a > 1.5) c *= 0.55;
	ALBEDO = stored(c);
}
