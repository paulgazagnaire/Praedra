// The thin glowing lines that lie flat on the field (check L22). Always as many pixels wide as asked, however far the camera is.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#define KEEPS_COLOUR // in the grey order view
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_thin.gdshaderinc"
#include "res://Scripts/Battle/Space/space_behind_rock.gdshaderinc"
uniform vec3 colour = vec3(0.10, 0.40, 0.87);
uniform float screen_scale = 1.0; // screen pixels in one pixel of a picture 1,920 wide
uniform float fade = 1.0;
uniform float full = 1.0; // the shield: each quarter of the ring closes from its middle outwards, and crumbles from its ends
uniform float cold = 0.0; // the shield of a ship that has come out of the Deep and has not fought yet (order 136): a thin, dull ring; what is there of it already lies on it in one arc that grows from the bow round both sides
varying float v_across;
varying float v_half;
varying vec2 v_round;
float grain(float n) { return fract(sin(n * 91.7) * 4375.85); }
void vertex() {
	vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float pixel = length(at - CAMERA_POSITION_WORLD) * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y) * screen_scale * LINE_THIN;
	v_round = UV2; v_half = UV.y * 0.5 + 5.0; v_across = UV.x * v_half;
	VERTEX += NORMAL * UV.x * v_half * pixel / length(MODEL_MATRIX[0].xyz); // the ring of a ship that is drawn smaller is scaled, its line is not
#ifdef BEHIND
	POSITION = nearer_by_tall(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
#endif
}
void fragment() {
	float d = abs(v_across), w = v_half * 2.0 - 10.0, there = 1.0; vec3 ink = colour;
	if (v_round.y > 0.5 && full < 0.995) { float piece = floor(v_round.x * 22.0), out_ = abs(fract((piece + 0.5) / 22.0) - 0.5) * 2.0; there = out_ + (grain(piece) - 0.5) * 0.34 < full * 1.17 - 0.17 ? 1.0 : 0.20; }
	if (v_round.y > 0.5 && cold > 0.0) { float has = step(abs(fract(v_round.x + 0.5) - 0.5) * 2.0, full - 0.002), dull = dot(colour, vec3(0.25, 0.6, 0.15)); w *= mix(1.0, mix(0.45, 0.8, has), cold); ink = mix(colour, mix(vec3(dull), colour, mix(0.35, 0.75, has)), cold); there = mix(there, mix(0.42, 0.8, has), cold); }
	ALBEDO = given_on(ink * COLOR.a * fade * HOW * there * (line_core(v_across, w) * 1.4 + exp(-d * 0.42) * 0.16 * smoothstep(v_half, v_half - 2.0, d)), 1.0);
	ALPHA = clamp(COLOR.a * fade * HOW, 0.0, 1.0) * 0.72 * smoothstep(w * 0.5 + 2.4, w * 0.5, d); // a dark seam under the light: on white ice, on a bright planet the line keeps its colour; on black nobody sees it
}
