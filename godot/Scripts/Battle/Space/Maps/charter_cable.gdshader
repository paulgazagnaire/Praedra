// A cable of Charter's lifts: four ropes from a station down to the city, sixty kilometres, cabins with lit windows crawling on them. However far down, it never gets thinner than a dot, only fainter. VERTEX: a point of its line, NORMAL: its way, UV: side (-1, 1) and metres from the top.
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, blend_mix, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float dot_size = 2.0;
uniform float drift = 0.0;
uniform float now = 0.0;
uniform float wide = 96.0;    // metres
uniform float seed = 0.0;
uniform float hidden = 0.0;   // 1: may stand behind the world (the lifts of the ring)
uniform float lost = 0.0;     // metres: so far down it goes into the dust and is gone; 0: there is none
uniform vec3 middle = vec3(0.0, -60.0, 0.0); // kilometres
uniform float radius = 45.0;
uniform vec3 day_from = vec3(-0.6, 0.2, -0.7);
#include "res://Scripts/Battle/Space/Maps/charter_air.gdshaderinc"
varying vec3 v_at;
varying float v_thin;
varying float v_far;
void vertex() {
	v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / 1000.0;
	vec4 c = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); vec3 way = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), aside = normalize(cross(way, normalize(c.xyz)));
	float px = -c.z * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y) * dot_size, w = max(wide, px * 1.6); v_thin = wide / w; v_far = -c.z; c.xyz += aside * UV.x * w * 0.5; POSITION = PROJECTION_MATRIX * c;
#if CURRENT_RENDERER != RENDERER_COMPATIBILITY
	POSITION.z = max(POSITION.z, POSITION.w * (0.00002 + 0.4 / max(v_far, 1.0)));
#endif
}
float h1(float p) { return fract(sin(p * 127.1) * 43758.5453); }
void fragment() {
	float veil = 0.0; if (hidden > 0.5) { veil = charter_air(v_at, CAMERA_POSITION_WORLD / 1000.0).w; if (veil > 1.5) discard; }
	float x = UV.x * 0.5 * wide / v_thin, y = UV.y, sx = fwidth(x) + 0.3, sy = fwidth(y) + 0.3; // metres across, along
	float ropes = clamp((7.0 + sx * 0.5 - abs(abs(x) - 34.0)) / sx, 0.0, 1.0) * min(1.0, 14.0 / sx) * 1.0, frame = clamp((9.0 + sy * 0.5 - abs(fract(y / 420.0) - 0.5) * 420.0) / sy, 0.0, 1.0) * min(1.0, 18.0 / sy);
	// darker downwards: never the brightest line in a fight
	vec3 c = vec3(0.36, 0.35, 0.33) * mix(1.1, 0.7, smoothstep(500.0, 9000.0, y)) * sun_colour; float a = max(ropes, frame * 0.9); a = max(a, (1.0 - v_thin) * 0.75);
	vec3 shine = vec3(1.0, 0.86, 0.62) * frame * 0.5;
	for (int i = 0; i < 2; i++) { // up on one side, down on the other
		float s = i == 0 ? 1.0 : -1.0, z = y / 1900.0 + s * now * 0.045 + seed + 0.37 * float(i), id = floor(z), m = (fract(z) - 0.5) * 1900.0; if (h1(id + 9.0 * float(i) + seed) < 0.25) continue;
		float at = s * 13.0 * v_thin, in_y = clamp((46.0 + sy * 0.5 - abs(m)) / sy, 0.0, 1.0) * min(1.0, 92.0 / sy), in_x = clamp((12.0 + sx * 0.5 - abs(x - at)) / sx, 0.0, 1.0) * min(1.0, 24.0 / sx);
		float cabin = in_y * in_x, windows = clamp(0.5 + 0.5 * sin(m * 0.55), 0.0, 1.0); c = mix(c, vec3(0.5, 0.48, 0.44) * 0.7, cabin); shine += vec3(1.0, 0.90, 0.68) * cabin * mix(1.2, 2.2 * windows, clamp(6.0 / sy, 0.0, 1.0)) + vec3(1.0, 0.9, 0.7) * in_y * in_x * 1.4 * (1.0 - v_thin); a = max(a, cabin);
	}
	float gone = max(smoothstep(9000.0, 62000.0, y), hidden * 0.7); ALBEDO = stored(c + shine); ALPHA = clamp(a, 0.0, 1.0) * mix(1.0, 0.45, gone) * mix(1.0, v_thin, 0.35) * (1.0 - veil) * (lost > 0.0 ? 0.70 * smoothstep(lost, lost * 0.15, y) : 1.0);
}
