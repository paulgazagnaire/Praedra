// Ash, dust, sparks that drift by themselves through a place (SpaceBuilt.Motes): each a small soft point that turns towards the camera, never smaller than a pixel and a half, so that none of them flickers. They stop nothing.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec3 ink = vec3(0.30, 0.29, 0.28);
uniform vec3 hot = vec3(0.0);        // some of them still glow
uniform float hot_share = 0.0;
uniform vec3 going = vec3(0.0, 10.0, 0.0); // metres a second
uniform vec2 heights = vec2(-900.0, 260.0); // they rise from here to there and begin again
uniform float drift = 0.0;
uniform vec2 far = vec2(26000.0, 60000.0);
varying vec4 v_ink;
varying vec2 v_uv;
void vertex() {
	vec3 p = MODEL_MATRIX[3].xyz; float size = length(MODEL_MATRIX[0].xyz), high = heights.y - heights.x, pace = 0.55 + 0.9 * fract(size * 7.13);
	float up = mod(p.y - heights.x + drift * going.y * pace, high), t = up / high;
	p.y = heights.x + up; p.xz += going.xz * drift * 0.2 + vec2(sin(drift * 0.21 + p.x * 0.013), cos(drift * 0.17 + p.z * 0.011)) * (14.0 + 40.0 * t); // it sways
	vec4 v = VIEW_MATRIX * vec4(p, 1.0); float px = -v.z * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y), wide = max(size, 0.8 * px);
	float is_hot = step(1.0 - hot_share, fract(size * 91.7)), glows = is_hot * (0.6 + 0.4 * sin(drift * 2.0 + p.x)) * (1.0 - t);
	v_ink = vec4(mix(ink * (0.6 + 0.8 * fract(size * 13.7)), hot, glows), smoothstep(0.0, 0.12, t) * smoothstep(1.0, 0.82, t) * min(size * size / (wide * wide), 1.0) * smoothstep(far.y, far.x, -v.z));
	v_uv = VERTEX.xy; v.xy += VERTEX.xy * wide; POSITION = PROJECTION_MATRIX * v;
}
void fragment() { ALBEDO = stored(v_ink.rgb); ALPHA = v_ink.a * smoothstep(1.0, 0.35, length(v_uv)); }
