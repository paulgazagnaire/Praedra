// A sheet of long soft streams of thin cloud far under a battle (SpaceStreams): painted while the battle loads, only the finest wisps are laid on here. Drawn into the small picture of what lies behind the battle, one pixel for every dot.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D stream_map : repeat_disable, filter_linear_mipmap; // r how much, g the sun on it
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;       // SpaceLook.Noise
uniform vec2 size = vec2(210.0, 130.0); // kilometres, along the wind and across it
uniform vec3 lit; uniform vec3 shade;   // its light in the sun and in its own shade
uniform float most = 0.8;               // how much its heart hides
uniform float pace = 0.008;             // kilometres a second
uniform float seed = 0.0;
uniform vec2 from = vec2(0.0);         // where its shadow comes from: so far towards the sun, kilometres along the wind and across it
uniform float drift = 0.0;              // seconds
varying vec3 v_at;
void vertex() { v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec2 p = (UV - 0.5) * size - vec2(drift * pace, 0.0), at = p / size + 0.5; vec4 s = texture(stream_map, at); float before = textureLod(stream_map, at + from / size, 2.5).r; if (max(s.r, before) < 0.006) discard;
	vec4 fine = texture(grain, p * vec2(0.060, 0.125) + seed), dust = texture(grain, p * vec2(0.33, 0.62) + fine.xy * 0.12 + seed);
	float torn = 0.58 * fine.x + 0.42 * dust.x - 0.5, d = clamp(s.r + torn * 2.0 * s.r * (1.35 - s.r), 0.0, 1.0); // the wisps tear its sides, its heart stays whole
	vec3 c = shade + lit * s.g * (0.55 + 0.45 * s.r) * (0.85 + 1.5 * torn) * (0.86 + 0.28 * dust.z);
	vec3 to = CAMERA_POSITION_WORLD - v_at; float steep = smoothstep(0.14, 0.50, to.y / length(to)); // seen flat along the sheet, far away, a stream is a scratch in the sky
	float much = most * steep * mix(d, d * (2.0 - d), d), under = 0.55 * steep * before * (2.0 - before) * (1.0 - much); // beside it, away from the sun, it is darker: so it lies over the ground and not on it
	ALBEDO = stored(c * much / max(much + under, 1e-4)); ALPHA = much + under;
}
