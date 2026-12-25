// An engine at full burn, for the home screen: a long flame that roars. White-hot where it leaves the engine, bright knots along its middle, blue rags that tear off towards its end; everything in it streams backwards.
// A flat strip that turns towards the camera, like the flames of the battles (space_fx.gdshader), but with far more to see.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform float now = 0.0;
uniform vec3 mouth;           // where the flame begins and where it ends, metres
uniform vec3 end;
uniform float half_wide = 20.0;
uniform float seed = 0.0;
uniform float strong = 1.0;
const float CORE = 22.0, TORN = 2.6, KNOT = 0.07; // how thin the white middle is, how ragged the edge, how far from knot to knot (shares of the flame)
varying vec2 v_q;
void vertex() {
	v_q = VERTEX.xy; vec3 along = end - mouth, eye = CAMERA_POSITION_WORLD, mid = mouth + along * 0.5, s = normalize(cross(along, eye - mid));
	VERTEX = (VIEW_MATRIX * vec4(mouth + along * (v_q.x * 0.5 + 0.5) + s * v_q.y * half_wide, 1.0)).xyz;
}
void fragment() {
	float t = v_q.x * 0.5 + 0.5, n1 = texture(noise, vec2(t * 0.55 - now * 0.85 - seed * 7.0, v_q.y * 0.10 + seed * 3.1)).r, n2 = texture(noise, vec2(t * 1.7 - now * 1.9 - seed * 3.0, v_q.y * 0.30 + seed * 5.3)).r;
	float wide = mix(0.40, 0.74, smoothstep(0.0, 0.10, t)) * mix(1.0, 0.45, smoothstep(0.10, 1.0, t)), w = abs(v_q.y / wide), torn = (n1 - 0.5) * TORN * smoothstep(0.02, 0.6, t) + (n2 - 0.5) * TORN * 0.55;
	float body = (1.0 - smoothstep(0.6, 1.0, w + torn)) * pow(1.0 - t, 1.1) * (0.30 + 1.2 * n1), core = exp(-pow(w + 0.35 * torn, 2.0) * CORE) * pow(1.0 - t, 1.7) * (0.65 + 0.7 * n2);
	float k = t / KNOT, f = fract(k) - 0.5, knot = exp(-f * f * 30.0) * exp(-w * w * CORE * mix(0.7, 3.0, abs(f) * 2.0)) * pow(max(1.0 - t * 1.45, 0.0), 1.4) * step(1.0, k);
	vec3 blue = mix(vec3(0.32, 0.62, 1.60), vec3(0.08, 0.30, 1.15), smoothstep(0.05, 0.7, t));
	vec3 o = blue * body * 1.2 + vec3(0.62, 0.86, 1.25) * core * 1.5 + vec3(1.0, 1.05, 1.1) * knot * 3.6;
	ALBEDO = stored(o * strong * smoothstep(1.0, 0.8, t) * smoothstep(1.0, 0.8, abs(v_q.y)));
}
