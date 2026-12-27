// Fire, sparks, shells, trails, engine flames and muzzle light: flat pieces that turn towards the camera, all in one draw (scene.js "effects").
// What each piece is stands in INSTANCE_CUSTOM: kind, number for its own pattern, heat or waver, softness against solid things (metres).
//   0 engine flame   1 soft light   2 hard streak (or, with 1 in its third number, a piece of a longer line)   3 thin trail   4 fire and smoke
//   3.25 a piece of a thin trail that does not waver; its last two numbers: from which part of it to which
//   5 gas out of a hole; its third number: how much of it burns, its fourth: how far it is spent   6 a torn plate that tumbles: the only piece that does not turn towards the camera; how hot its edge still is
//   7 a cloud of a trail of smoke, longer along its way than wide; its third number: how much it still glows, its fourth: how fine its clouds are
//   8 a strand of a cloud that a ship drags along   9 the blow on a shield: a bow of light; its third number: how far it has run, 0 to 1
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float clock = 0.0; // the scene's own seconds: a flame wavers with the battle, not with the computer
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
varying vec2 v_q;
varying flat vec4 v_c;
varying flat vec4 v_d;
varying float v_run; // of a trail of smoke: how much this side of it looks to the sun
varying vec2 v_side; // of a piece that is wider at one end than at the other: how far this place lies beside its middle line, and how wide the piece is here
varying vec2 v_smoke; // and where in its cloud, in metres: not where on the field, or a flat view would comb the smoke into upright stripes

void vertex() {
	v_q = VERTEX.xy; // -1 to 1
	v_c = COLOR; v_d = INSTANCE_CUSTOM; v_side = vec2(v_q.y, 1.0);
	vec3 a = MODEL_MATRIX[3].xyz, along = MODEL_MATRIX[0].xyz, w = MODEL_MATRIX[1].xyz, eye = CAMERA_POSITION_WORLD, at;
	if (v_d.x == 1.0 || v_d.x == 4.0) {
		vec3 f = normalize(eye - a), x = normalize(cross(vec3(0.0, 1.0, 0.0), f)), y = cross(f, x);
		vec2 q = mat2(vec2(cos(w.y), sin(w.y)), vec2(-sin(w.y), cos(w.y))) * v_q;
		at = a + (x * q.x + y * q.y) * w.x;
	} else if (v_d.x > 5.5 && v_d.x < 6.5) {
		vec3 n = normalize(cross(along, w)), to_eye = normalize(eye - a); n *= dot(n, to_eye) < 0.0 ? -1.0 : 1.0;
		at = a + along * v_q.x + w * v_q.y;
		v_c.rgb *= sun_colour * (max(dot(n, sun_dir), 0.0) * 3.2 + 5.0 * pow(max(dot(n, normalize(sun_dir + to_eye)), 0.0), 40.0)) + 0.35; // it flashes when it turns into the sun
	} else if (v_d.x > 6.5 && v_d.x < 7.5) {
		vec3 s = normalize(cross(along, eye - a)); at = a + along * v_q.x + s * v_q.y * w.x; v_run = dot(s, sun_dir) * v_q.y; v_smoke = v_q * vec2(length(along), w.x) * v_d.w;
	} else {
		vec3 mid = a + along * 0.5, s = normalize(cross(along, eye - mid));
		float t = v_q.x * 0.5 + 0.5, half_w = mix(w.x, w.y, t);
		float pixel = length(eye - mid) * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
		bool shell = v_d.x == 2.0 && v_d.z < 0.0;
		float grown = max(half_w, pixel * (v_d.x == 0.0 ? 1.0 : shell ? 1.7 : 0.75)); // never thinner than a pixel and a half, or it would flicker; dimmer instead
		v_c.rgb *= half_w > 0.0 ? mix(1.0, half_w / grown, shell ? 0.2 : 0.6) : 1.0;
		if (v_d.x > 7.5 && v_d.x < 8.5) v_d.z = dot(s, sun_dir); // its lit side
		if (MODEL_MATRIX[2].z > 1.5) { float way = mix(MODEL_MATRIX[2].x, MODEL_MATRIX[2].y, step(0.5, t)); s = normalize(cross(vec3(cos(way), 0.0, sin(way)), eye - a - along * t)); } // a piece of a band that bends: its edge stands across the band, not across the piece
		at = a + along * t + s * v_q.y * grown; v_side = vec2(v_q.y * grown, grown);
	}
	VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz; if (v_d.x > 8.5) VERTEX *= max(0.3, 1.0 - 350.0 / length(VERTEX)); // nearer along the line of sight: the hull it stands round does not cut it off, and it stays where it is on the screen
}

float cloudy(vec2 p) { return texture(noise, p).r; }

void fragment() {
	// not v_q.y: over the two triangles of such a piece it bends, and a trail had a kink of several metres in its middle
	vec2 q = clamp(vec2(v_q.x, v_side.x / max(v_side.y, 1e-6)), -1.0, 1.0); float k = v_d.x; vec3 o = vec3(0.0); float a = 0.0;
	if (k < 0.5) {
		float t = q.x * 0.5 + 0.5, w = abs(q.y), n = cloudy(vec2(t * 0.5 - v_d.y * 7.0 - clock * 1.6, q.y * 0.18 + v_d.y * 3.1));
		float core = exp(-w * w * 26.0 * (1.0 + 2.0 * t)) * pow(1.0 - t, 1.7), body = exp(-w * w * 7.0 * (1.0 + 1.2 * t)) * pow(1.0 - t, 1.25) * (0.45 + 0.95 * n);
		o = (v_c.rgb * body * 1.25 + vec3(1.0, 1.05, 1.1) * core * 2.6 * v_c.a) * smoothstep(1.0, 0.75, t);
	} else if (k < 1.5) {
		float r = length(q);
		o = v_c.rgb * (exp(-r * r * 5.5) * 0.55 + exp(-r * r * 36.0) * 1.2 * v_c.a) * smoothstep(1.0, 0.6, r);
	} else if (k < 2.5) {
		float w = abs(q.y), t = q.x * 0.5 + 0.5;
		if (v_d.z < 0.0) o = v_c.rgb * mix(vec3(1.0, 0.90, 0.72), vec3(1.0), t * t) * exp(-w * w * (5.0 + 60.0 * smoothstep(0.90, 1.0, t))) * (0.05 + 0.95 * t * t) * smoothstep(0.0, 0.15, t) * smoothstep(1.0, 0.97, t) * v_c.a; // a shell: pointed head, dying tail
		else o = v_c.rgb * exp(-w * w * 3.0) * max(v_d.z, smoothstep(0.0, 0.12, t) * smoothstep(1.0, 0.93, t)) * (1.0 - max(v_d.y, 0.0) * (1.0 - t) + min(v_d.y, 0.0) * t) * v_c.a; // 1: a piece of a longer line, its ends do not fade; its second number: how much darker the one end is (above 0: where it begins)
	} else if (k < 3.5) {
		bool piece = k > 3.1; float t = q.x * 0.5 + 0.5; if (piece) t = mix(v_d.z, v_d.w, t); // one piece of a trail: from which part of it to which
		float wob = (cloudy(vec2(t * 0.9, v_d.y * 5.0)) - 0.5) * (piece ? 0.0 : v_d.z) * smoothstep(0.0, 0.75, 1.0 - t);
		float w = abs(q.y - wob * 2.0) * (1.6 + 2.6 * t), n = 0.65 + 0.7 * cloudy(vec2(t * 2.2, v_d.y * 0.9 + 0.3));
		o = v_c.rgb * exp(-w * w * 9.0) * pow(t, 1.5) * n * v_c.a;
	} else if (k > 8.5) {
		// the shield is a dome round the middle of the piece, seen from above: bright at its rim, where the shell struck, and thinning out inwards in points. It stays one bow, thick in its middle and thin at its ends, that runs apart to both sides and then goes out as a whole: with a gap in its middle it was two loose scraps, a gull over the ship
		float turn = atan(q.y, q.x), th = abs(turn), run = v_d.z, reach = mix(0.55, 1.40, 1.0 - pow(1.0 - run, 2.2)), n = cloudy(vec2(turn * 0.30 + v_d.y * 7.0, length(q) * 0.35 + v_d.y * 3.1)), off = length(q) - 0.85, arc = smoothstep(reach, reach * 0.30, th);
		float full = (off > 0.0 ? exp(-off * off * 900.0) : exp(off / (mix(0.20, 0.09, run) * (0.35 + 0.65 * arc)))) * sqrt(arc) * (1.0 - smoothstep(0.25, 1.0, run)) * (0.75 + 0.5 * n);
		o = v_c.rgb * (0.22 + 1.2 * full * full) * smoothstep(-0.12, 0.12, full * v_c.a * 1.35 - 0.26 - bayer4(FRAGCOORD.xy));
	} else if (k > 7.5) {
		float t = q.x * 0.5 + 0.5, sway = (cloudy(vec2(t * 0.35 + v_d.y * 3.0, v_d.y * 5.0)) - 0.5) * 0.9, y = q.y - sway, n = cloudy(vec2(t * 0.30 + v_d.y * 7.0, y * 0.17 + v_d.y * 3.1)), n2 = cloudy(vec2(t * 0.85 + v_d.y * 2.0, y * 0.55 + v_d.y * 5.3 + n * 0.1));
		float s = smoothstep(0.0, 0.50, t) * smoothstep(1.0, 0.72, t) * (1.0 - smoothstep(0.10, 0.85, abs(y))), rag = 0.6 * n + 0.75 * n2;
		a = clamp(smoothstep(0.98, 1.48, s + rag) * smoothstep(0.0, 0.12, s) * smoothstep(1.0, 0.8, abs(q.y)) * v_c.a, 0.0, 1.0); // threads where it ends, one body in the middle
		o = v_c.rgb * clamp(0.62 + 0.75 * y * v_d.z + 1.3 * (n2 - 0.45), 0.12, 1.6) * a;
	} else if (k > 6.5) {
		// torn into points at its edge and where it thins out, like the smoke over a hull: a soft even sheet was a woollen sausage beside everything else that is drawn in points
		float n = cloudy(v_smoke * 0.9 + v_d.y * vec2(5.0, 3.7)), n2 = cloudy(v_smoke * 2.3 + v_d.y * vec2(2.0, 8.3) + (n - 0.5) * 0.5), n3 = cloudy(mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80)) * v_smoke * 5.1 + v_d.y * vec2(6.1, 1.3) + vec2(n2 - 0.5, n - 0.5) * 0.7), r = length(q); // turned and bent, each by the coarser one: in a giant's cloud the pattern comes back eight times, and stood there as a net
		float full = smoothstep(1.0, 0.0, r + (n - 0.5) * 1.3 + (n2 - 0.5) * 1.0) * mix(1.0, smoothstep(0.12, 0.55, 0.45 * n2 + 0.55 * n3 + 0.34 * v_c.a - 0.10), smoothstep(0.10, 0.60, r + 0.5 - 0.5 * v_c.a)) * smoothstep(1.0, 0.8, r) * v_c.a;
		a = 0.92 * smoothstep(-0.22, 0.22, full * 1.9 - 0.10 - bayer4(FRAGCOORD.xy)); float lit = smoothstep(-0.7, 0.7, v_run + (n - 0.5) * 0.9 + (n2 - 0.5) * 1.1 + (n3 - 0.5) * 0.9);
		vec3 hue = sun_colour / max(max(sun_colour.r, sun_colour.g), sun_colour.b); hue = mix(vec3(dot(hue, vec3(0.30, 0.59, 0.11))), hue, 0.4);
		o = v_c.rgb * mix(vec3(0.22), 2.3 * hue, lit) * a; // dark on the side away from the sun and pale on the other: so it has a body. Its hue only half the sun's: over a yellow world smoke in full yellow light is not to be seen
		float ember = v_d.z * smoothstep(0.44, 0.72, 0.55 * n3 + 0.45 * n2 + 0.20 * (1.0 - r)); o = mix(o, mix(vec3(0.30, 0.22, 0.13), vec3(4.6, 3.7, 2.1), ember * ember) * a, smoothstep(-0.18, 0.18, ember * 1.1 - 0.06 - bayer4(FRAGCOORD.xy))); // a ship in its last quarter burns inside: its smoke glows where it comes out
	} else if (k > 5.5) {
		float d = max(abs(q.x), abs(q.y)) + 0.95 * cloudy(q * 0.13 + v_d.y * 5.0) - 0.30, thin = max(fwidth(d), 0.02);
		a = (1.0 - smoothstep(0.62 - thin, 0.62 + thin, d)) * v_c.a; float line = smoothstep(0.03, 0.06, abs(q.y - 0.18)) * 0.5 + 0.5;
		o = (v_c.rgb * line * (0.6 + 0.8 * cloudy(q * 0.5 + v_d.y)) + vec3(4.2, 3.2, 1.6) * v_d.z * smoothstep(0.30, 0.62, d) * smoothstep(0.42, 0.62, cloudy(q * 0.16 + v_d.y * 9.0))) * a; // here and there its edge still glows
	} else if (k > 4.5) {
		// a spray on a piece of even width: hard and white at the hole, threads that fly apart along their own rays. v_d.w, how far it is spent (0 to 1): the hole runs dry first, and what is out flies on and tears into rags. It never thins out evenly: single points of the dither in rows were a net hung beside the ship
		float t = q.x * 0.5 + 0.5, spent = v_d.w, wide = mix(0.12, 0.95, pow(t, 0.8)), y = q.y / wide, w = abs(y), n = cloudy(vec2(t * 0.30 - clock * 0.30 - v_d.y * 7.0, y * 0.16 + v_d.y * 3.1)), thread = smoothstep(0.30, 0.70, cloudy(vec2(t * 0.22 - clock * 0.20 - v_d.y * 3.0, y * 0.55 + v_d.y * 5.3)));
		float core = exp(-w * w * 5.0) * pow(1.0 - t, 3.0) * (1.0 - smoothstep(0.0, 0.35, spent)), full = (1.0 - smoothstep(0.30, 1.0, w + (n - 0.5) * 0.9)) * mix(pow(1.0 - t, 1.1), (1.0 - t) * smoothstep(0.0, 0.5, t) * 1.6, spent) * (0.40 + 0.75 * thread) + core;
		float there = smoothstep(mix(0.08, 0.60, spent), mix(0.65, 1.25, spent), full);
		a = 0.92 * smoothstep(-0.12, 0.12, there * 1.2 - 0.22 - bayer4(FRAGCOORD.xy) * 0.9) * v_c.a; float hot = clamp((full * 1.2) * v_d.z, 0.0, 1.0);
		o = v_c.rgb * (0.18 + 0.45 * thread + 0.60 * smoothstep(0.2, 1.0, full)) * mix(1.0, 0.45, spent) * a + mix(vec3(1.10, 0.80, 0.40), vec3(6.0, 5.0, 3.0), hot) * hot * a;
	} else {
		float r = length(q), n = cloudy(q * 0.17 + v_d.y * 1.7), n2 = cloudy(q * 0.41 + v_d.y * 0.7 + n * 0.10), n3 = cloudy(q * 1.15 + v_d.y * 2.3 + n2 * 0.12);
		float s = smoothstep(1.0, 0.12, r + (n - 0.5) * 0.85 + (n3 - 0.5) * 0.5) * smoothstep(1.0, 0.85, max(abs(q.x), abs(q.y))), h = clamp(v_d.z * s * (0.30 + 0.95 * n2 + 0.55 * n3) - 0.12, 0.0, 2.0);
		vec3 fire = mix(vec3(0.10, 0.062, 0.032), vec3(1.10, 0.84, 0.44), smoothstep(0.04, 0.34, h));
		fire = mix(fire, vec3(3.4, 2.65, 1.45), smoothstep(0.34, 0.80, h));
		fire = mix(fire, vec3(10.0, 9.0, 7.0), smoothstep(0.66, 1.12, h));
		a = clamp(s * 1.5 * v_c.a * (0.5 + n2), 0.0, 1.0);
		o = mix(v_c.rgb * (0.55 + 0.9 * n2), fire, smoothstep(0.03, 0.16, h)) * a;
	}
	float soft = 1.0, near = k > 6.5 && k < 7.5 ? 24.0 : k > 3.1 && k < 3.5 || k > 4.5 && k < 5.5 ? 0.0 : v_d.w;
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
