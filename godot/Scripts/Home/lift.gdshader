// A lift of Charter's ring, seen from far away: a white line one dot wide from its station down to the city, dark beside it so that it stands out from the lights below, cabins crawling on it as bright points.
// The line is Charter.Cable's: VERTEX a point of it, NORMAL its way, UV side (-1, 1) and metres from the top.
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, blend_mix, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float now = 0.0;
uniform vec3 middle = vec3(0.0, -184.0, 60.0); // of the world, kilometres
uniform float radius = 140.0;
varying vec3 v_at;
varying vec2 v_q; // dots from the line, kilometres from its top
void vertex() {
	v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / 1000.0; vec4 c = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); vec3 aside = normalize(cross((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz, c.xyz));
	v_q = vec2(UV.x * 2.0, UV.y / 1000.0); c.xyz += aside * v_q.x * -c.z * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y); POSITION = PROJECTION_MATRIX * c;
#if CURRENT_RENDERER != RENDERER_COMPATIBILITY
	POSITION.z = max(POSITION.z, POSITION.w * 0.00002); // it stands beyond the farthest thing the camera sees
#endif
}
void fragment() {
	vec3 d = v_at - CAMERA_POSITION_WORLD / 1000.0, to = middle - CAMERA_POSITION_WORLD / 1000.0; float far = length(d), along = dot(to, d / far), near2 = dot(to, to) - along * along;
	if (near2 < radius * radius && along - sqrt(radius * radius - near2) < far) discard; // behind the world, or under its ground
	float w = abs(v_q.x), line = 1.0 - smoothstep(0.45, 0.80, w), up = fract(v_q.y / 2.6 + now * 0.03), down = fract(v_q.y / 3.4 - now * 0.025 + 0.4), cabin = max(step(0.82, up), step(0.86, down));
	ALBEDO = stored(mix(vec3(0.0), mix(vec3(0.80, 0.82, 0.88), vec3(1.8, 1.05, 0.35), cabin), line)); ALPHA = max(line, 0.85 * (1.0 - smoothstep(1.2, 1.9, w)));
}
