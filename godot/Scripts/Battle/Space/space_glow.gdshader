// The halo of a lamp (SpaceGlow.Lamps): a point of light with soft air round it, never smaller than a pixel, so that a yard far away is still full of lights and none of them flickers. alpha of its colour: 0 steady,
// up to 1 a signal lamp that blinks, over 1 a welder's flame, under 0 a slow fire.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float drift = 0.0;
uniform float quiet = 1.0; // SpaceMap.Quieter; as much as the lamps themselves in space_built
uniform float keeps = 0.0; // how much of that it does not take part in: 1 for the lamps of what one hides behind
varying vec3 v_ink;
varying float v_soft;
varying vec3 v_at; // where on the halo, in cores; and how many cores it reaches
float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
void vertex() {
	vec3 at = MODEL_MATRIX[3].xyz; float size = length(MODEL_MATRIX[0].xyz), id = h1(floor(at.xz * 0.37) + at.y), beat = COLOR.a, on = 1.0;
	vec4 v = VIEW_MATRIX * vec4(at, 1.0); float px = -v.z * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y), core = max(size * 0.5, 0.75 * px), reach = 7.0; v_soft = 0.0;
	if (beat < 0.0) { float t = drift * 0.9 + id * 40.0; on = 0.55 + 0.25 * sin(t) * sin(t * 2.3 + 1.0) + 0.14 * sin(t * 5.1); reach = 5.0; v_soft = 1.0; }
	else if (beat > 1.0) { float f = floor(drift * 13.0 + id * 40.0); on = step(0.42, h1(vec2(floor(drift * 0.42 + id * 9.0), id))) * (0.25 + 1.6 * h1(vec2(f, id)) * h1(vec2(f, id + 3.0))); reach = 16.0; }
	else if (beat > 0.0) { float t = fract(drift / 2.6 + beat * 7.31); on = 0.12 + smoothstep(0.0, 0.04, t) * smoothstep(0.30, 0.16, t); reach = 9.0; }
	v_ink = COLOR.rgb * on * pow(mix(quiet, 1.0, keeps), 4.0) * mix(0.55, 1.0, clamp(size * 0.5 / core, 0.0, 1.0));
	v.xyz += normalize(-v.xyz) * size * 2.0; // before the box it hangs in
	v_at = vec3(VERTEX.xy * reach, reach); v.xy += VERTEX.xy * core * reach; POSITION = PROJECTION_MATRIX * v;
#if CURRENT_RENDERER != RENDERER_COMPATIBILITY
	POSITION.z = max(POSITION.z, POSITION.w * (0.00002 + 0.42 / max(-v.z, 1.0)));
#endif
}
void fragment() {
	float r = length(v_at.xy), rest = clamp(1.0 - r / v_at.z, 0.0, 1.0);
	ALBEDO = stored(v_ink * mix(1.5 * exp(-r * r * 1.1) + rest * rest * 0.30 / (1.0 + 0.45 * r * r), 0.42 * rest * rest * rest / (1.0 + 0.25 * r * r), v_soft));
}
