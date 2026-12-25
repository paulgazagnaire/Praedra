// The thin glowing lines that lie flat on the field (check L22). Always as many pixels wide as asked, however far the camera is.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#define KEEPS_COLOUR // in the grey order view
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec3 colour = vec3(0.10, 0.40, 0.87);
uniform float screen_scale = 1.0; // screen pixels in one pixel of a picture 1,920 wide
uniform float fade = 1.0;
varying float v_across;
varying float v_half;
void vertex() {
	vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float pixel = length(at - CAMERA_POSITION_WORLD) * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y) * screen_scale;
	v_half = UV.y * 0.5 + 5.0; v_across = UV.x * v_half;
	VERTEX += NORMAL * UV.x * v_half * pixel;
}
void fragment() {
	float d = abs(v_across), w = v_half * 2.0 - 10.0;
	ALBEDO = given_on(colour * COLOR.a * fade * (smoothstep(w * 0.5 + 0.75, w * 0.5 - 0.35, d) * 1.4 + exp(-d * 0.42) * 0.16 * smoothstep(v_half, v_half - 2.0, d)), 1.0);
	ALPHA = clamp(COLOR.a * fade, 0.0, 1.0) * 0.72 * smoothstep(w * 0.5 + 2.4, w * 0.5, d); // a dark seam under the light: on white ice, on a bright planet the line keeps its colour; on black nobody sees it
}
