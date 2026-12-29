// Floodlight in dusty air (SpaceGlow.Cones): bright at the lamp, gone at its end, soft at its sides.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D dust_map : repeat_enable, filter_linear_mipmap;
uniform float drift = 0.0;
uniform float quiet = 1.0; // SpaceMap.Quieter
uniform float keeps = 0.0; // how much of that it does not take part in
varying vec3 v_ink;
varying vec3 v_world;
void vertex() { v_ink = COLOR.rgb * pow(mix(quiet, 1.0, keeps), 4.0); v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; vec4 v = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); POSITION = PROJECTION_MATRIX * v;
#if CURRENT_RENDERER != RENDERER_COMPATIBILITY
	POSITION.z = max(POSITION.z, POSITION.w * (0.00002 + 0.41 / max(-v.z, 1.0))); // as far away as it may be
#endif
}
void fragment() {
	float t = UV.y, side = abs(dot(normalize(NORMAL), VIEW)), dust = texture(dust_map, v_world.xz * 0.0011 + vec2(v_world.y * 0.0017, drift * 0.0016)).r;
	ALBEDO = stored(v_ink * pow(side, 1.8) * (1.0 - t) * (1.0 - t) * smoothstep(0.0, 0.03, t) / (0.35 + 2.2 * t) * (0.35 + 1.3 * dust));
}
