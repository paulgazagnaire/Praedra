// Fire, sparks, shells, trails, engine flames and muzzle light: flat pieces that turn towards the camera, all in one draw (scene.js "effects").
// What each piece is stands in INSTANCE_CUSTOM: kind, number for its own pattern, heat or waver, softness against solid things (metres).
//   0 engine flame   1 soft light   2 hard streak (or, with 1 in its third number, a piece of a longer line)   3 thin trail   4 fire and smoke
//   5 gas out of a hole; its third number: how much of it burns   6 a torn plate that tumbles: the only piece that does not turn towards the camera; how hot its edge still is
//   7 a piece of a trail of smoke; its third number: how thick it is at its far end, its fourth: how fine its clouds are
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float clock = 0.0; // the scene's own seconds: a flame wavers with the battle, not with the computer
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
varying vec2 v_q;
varying flat vec4 v_c;
varying flat vec4 v_d;
varying vec2 v_run; // of a trail of smoke: how thick, and how much this edge looks to the sun
varying vec2 v_smoke; // and where on the field

void vertex() {
	v_q = VERTEX.xy; // -1 to 1
	v_c = COLOR; v_d = INSTANCE_CUSTOM;
	vec3 a = MODEL_MATRIX[3].xyz, along = MODEL_MATRIX[0].xyz, w = MODEL_MATRIX[1].xyz, eye = CAMERA_POSITION_WORLD, at;
	if (v_d.x == 1.0 || v_d.x == 4.0) {
		vec3 f = normalize(eye - a), x = normalize(cross(vec3(0.0, 1.0, 0.0), f)), y = cross(f, x);
		vec2 q = mat2(vec2(cos(w.y), sin(w.y)), vec2(-sin(w.y), cos(w.y))) * v_q;
		at = a + (x * q.x + y * q.y) * w.x;
	} else if (v_d.x > 5.5 && v_d.x < 6.5) {
		vec3 n = normalize(cross(along, w)), to_eye = normalize(eye - a); n *= dot(n, to_eye) < 0.0 ? -1.0 : 1.0;
		at = a + along * v_q.x + w * v_q.y;
		v_c.rgb *= sun_colour * (max(dot(n, sun_dir), 0.0) * 3.2 + 5.0 * pow(max(dot(n, normalize(sun_dir + to_eye)), 0.0), 40.0)) + 0.35; // it flashes when it turns into the sun
	} else if (v_d.x > 6.5) {
		float t = v_q.x * 0.5 + 0.5, way = t < 0.5 ? MODEL_MATRIX[2].y : MODEL_MATRIX[2].z; at = a + along * t; vec3 s = normalize(cross(vec3(cos(way), 0.0, sin(way)), eye - at));
		at += s * v_q.y * mix(w.x, w.y, t); v_run = vec2(mix(v_c.a, v_d.z, t), dot(s, sun_dir) * v_q.y); v_smoke = at.xz * v_d.w;
	} else {
		vec3 mid = a + along * 0.5, s = normalize(cross(along, eye - mid));
		float t = v_q.x * 0.5 + 0.5, half_w = mix(w.x, w.y, t);
		float pixel = length(eye - mid) * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
		float grown = max(half_w, pixel * (v_d.x == 0.0 ? 1.0 : 0.75)); // never thinner than a pixel and a half, or it would flicker; dimmer instead
		v_c.rgb *= half_w > 0.0 ? mix(1.0, half_w / grown, 0.6) : 1.0;
		at = a + along * t + s * v_q.y * grown;
	}
	VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
}

float cloudy(vec2 p) { return texture(noise, p).r; }

void fragment() {
	vec2 q = clamp(v_q, -1.0, 1.0); float k = v_d.x; vec3 o = vec3(0.0); float a = 0.0;
	if (k < 0.5) {
		float t = q.x * 0.5 + 0.5, w = abs(q.y), n = cloudy(vec2(t * 0.5 - v_d.y * 7.0 - clock * 1.6, q.y * 0.18 + v_d.y * 3.1));
		float core = exp(-w * w * 26.0 * (1.0 + 2.0 * t)) * pow(1.0 - t, 1.7), body = exp(-w * w * 7.0 * (1.0 + 1.2 * t)) * pow(1.0 - t, 1.25) * (0.45 + 0.95 * n);
		o = (v_c.rgb * body * 1.25 + vec3(1.0, 1.05, 1.1) * core * 2.6 * v_c.a) * smoothstep(1.0, 0.75, t);
	} else if (k < 1.5) {
		float r = length(q);
		o = v_c.rgb * (exp(-r * r * 5.5) * 0.55 + exp(-r * r * 36.0) * 1.2 * v_c.a) * smoothstep(1.0, 0.6, r);
	} else if (k < 2.5) {
		float w = abs(q.y), t = q.x * 0.5 + 0.5;
		o = v_c.rgb * exp(-w * w * 3.0) * max(v_d.z, smoothstep(0.0, 0.12, t) * smoothstep(1.0, 0.93, t)) * v_c.a; // 1: a piece of a longer line, its ends do not fade
	} else if (k < 3.5) {
		float t = q.x * 0.5 + 0.5, wob = (cloudy(vec2(t * 0.9, v_d.y * 5.0)) - 0.5) * v_d.z * smoothstep(0.0, 0.75, 1.0 - t);
		float w = abs(q.y - wob * 2.0) * (1.6 + 2.6 * t), n = 0.65 + 0.7 * cloudy(vec2(t * 2.2, v_d.y * 0.9 + 0.3));
		o = v_c.rgb * exp(-w * w * 9.0) * pow(t, 1.5) * n * v_c.a;
	} else if (k > 6.5) {
		float n = cloudy(v_smoke * 0.9 + v_d.y * 5.0), n2 = cloudy(v_smoke * 2.3 + v_d.y * 2.0), y = q.y * 1.45 + (cloudy(v_smoke * 0.33 + v_d.y) - 0.5) * 0.9; // its clouds lie still in space, whatever the ship does
		float body = smoothstep(1.0, 0.15, abs(y) + (n - 0.5) * 0.8 + (n2 - 0.5) * 0.35) * smoothstep(1.0, 0.8, abs(q.y));
		a = clamp(body * v_run.x * (0.8 + 1.3 * n2), 0.0, 1.0); o = v_c.rgb * mix(0.30, 1.45, smoothstep(-0.75, 0.75, v_run.y + (n2 - 0.5) * 1.3 + (n - 0.5) * 0.8)) * a; // dark on the side away from the sun and pale on the other: so it has a body
	} else if (k > 5.5) {
		float d = max(abs(q.x), abs(q.y)) + 0.95 * cloudy(q * 0.13 + v_d.y * 5.0) - 0.30, thin = max(fwidth(d), 0.02);
		a = (1.0 - smoothstep(0.62 - thin, 0.62 + thin, d)) * v_c.a; float line = smoothstep(0.03, 0.06, abs(q.y - 0.18)) * 0.5 + 0.5;
		o = (v_c.rgb * line * (0.6 + 0.8 * cloudy(q * 0.5 + v_d.y)) + vec3(4.2, 3.2, 1.6) * v_d.z * smoothstep(0.30, 0.62, d) * smoothstep(0.42, 0.62, cloudy(q * 0.16 + v_d.y * 9.0))) * a; // here and there its edge still glows
	} else if (k > 4.5) {
		// a cone on a piece of even width; it streams outwards, fast at the hole, and tears into rags where it is thin
		float t = q.x * 0.5 + 0.5, wide = mix(0.07, 0.95, t), y = q.y / wide, w = abs(y), n = cloudy(vec2(t * 0.55 - clock * 0.62 - v_d.y * 7.0, q.y * 0.20 + v_d.y * 3.1)), n2 = cloudy(vec2(t * 1.5 - clock * 1.45 - v_d.y * 3.0, q.y * 0.55 + v_d.y * 5.3));
		float edge = (1.0 - smoothstep(0.10, 0.90, w + (n - 0.5) * 1.2 * t)) * smoothstep(1.0, 0.75, abs(q.y)), body = edge * pow(1.0 - t, 1.1) * (0.20 + 1.5 * n2), core = exp(-w * w * 9.0) * pow(1.0 - t, 2.6);
		a = clamp(body + core * 0.8, 0.0, 1.0) * v_c.a; float hot = clamp((body * 1.3 + core) * v_d.z, 0.0, 1.0);
		o = v_c.rgb * (0.55 + 0.75 * n2 + 0.5 * core) * a + mix(vec3(1.10, 0.80, 0.40), vec3(6.0, 5.0, 3.0), hot) * hot * v_c.a;
	} else {
		float r = length(q), n = cloudy(q * 0.17 + v_d.y * 1.7), n2 = cloudy(q * 0.41 + v_d.y * 0.7 + n * 0.10), n3 = cloudy(q * 1.15 + v_d.y * 2.3 + n2 * 0.12);
		float s = smoothstep(1.0, 0.12, r + (n - 0.5) * 0.85 + (n3 - 0.5) * 0.5) * smoothstep(1.0, 0.85, max(abs(q.x), abs(q.y))), h = clamp(v_d.z * s * (0.30 + 0.95 * n2 + 0.55 * n3) - 0.12, 0.0, 2.0);
		vec3 fire = mix(vec3(0.10, 0.062, 0.032), vec3(1.10, 0.84, 0.44), smoothstep(0.04, 0.34, h));
		fire = mix(fire, vec3(3.4, 2.65, 1.45), smoothstep(0.34, 0.80, h));
		fire = mix(fire, vec3(10.0, 9.0, 7.0), smoothstep(0.66, 1.12, h));
		a = clamp(s * 1.5 * v_c.a * (0.5 + n2), 0.0, 1.0);
		o = mix(v_c.rgb * (0.55 + 0.9 * n2), fire, smoothstep(0.03, 0.16, h)) * a;
	}
	float soft = 1.0, near = k > 6.5 ? 24.0 : v_d.w;
	if (near > 0.0) {
		float z = textureLod(depth_map, SCREEN_UV, 0.0).x;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
		vec4 p = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z * 2.0 - 1.0, 1.0);
#else
		vec4 p = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
#endif
		soft = clamp((VERTEX.z - p.z / p.w) / near, 0.0, 1.0);
	}
	float calm = k > 5.5 && k < 6.5 ? 1.0 : mix(1.0, k > 4.5 ? 0.5 : 0.12, space_grey); a *= k > 4.5 ? soft * calm : soft;
	ALBEDO = given_on(o * soft * calm, 1.0 - a); // a flash that stands still in the order view would only cover the ship
	ALPHA = a;
}
