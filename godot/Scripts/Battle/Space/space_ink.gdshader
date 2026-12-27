// The lines of the player's orders: paths, circles, outlines (SpaceInk). Flat on the field, always as many pixels wide as asked, the colour with every point. They keep their colour in the grey order view.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#define KEEPS_COLOUR
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_thin.gdshaderinc"
uniform float screen_scale = 1.0; // screen pixels in one pixel of a picture 1,920 wide
varying float v_across;
varying float v_half;
void vertex() {
	float pixel = length(VERTEX - CAMERA_POSITION_WORLD) * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y) * screen_scale * LINE_THIN;
	v_half = UV.y * 0.5 + 5.0; v_across = UV.x * v_half;
	VERTEX += NORMAL * UV.x * v_half * pixel * line_lift(normalize(NORMAL), VERTEX - CAMERA_POSITION_WORLD, VIEW_MATRIX);
}
void fragment() {
	float d = abs(v_across), w = v_half * 2.0 - 10.0;
	ALBEDO = given_on(COLOR.rgb * (line_core(v_across, w) * 1.15 + exp(-d * 0.42) * 0.12 * smoothstep(v_half, v_half - 2.0, d)), 1.0);
	ALPHA = 0.0;
}
