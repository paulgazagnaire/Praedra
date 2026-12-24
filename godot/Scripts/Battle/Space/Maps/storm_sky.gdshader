// The Storm: a deck of cloud some 10 km under the field, with real height, light and shadow (worked out once, Storm.Bake), that flows; over it thin streaks and a fast mist, each at a depth of its own.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/Maps/sky_common.gdshaderinc"
uniform sampler2D deck_map : repeat_disable, filter_linear_mipmap; // r how high, g tone (0 umber, 1 cream), b sun, a cold
uniform sampler2D flow_map : repeat_disable, filter_linear;        // rg wind
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform float span = 88.0;    // kilometres
uniform float tall = 4.6;
uniform float low = 12.4;     // how far below the ships its deepest places lie, kilometres
uniform vec2 eye_at = vec2(2.6, -9.6);
uniform vec3 flashes[3];      // kilometres, brightness
uniform vec3 walls[24];       // the circles of the thick clouds, kilometres
uniform int wall_count = 0;
const float KM = 22.2222;     // units
const float LONG = 70.0, PACE = 0.030; // seconds, kilometres a second
void vertex() { v_dir = sky_ray(VERTEX.xy, PROJECTION_MATRIX, INV_VIEW_MATRIX); POSITION = sky_place(VERTEX.xy); }

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT / KM, d = normalize(v_dir); vec2 slant = d.xz / -d.y;
	float down1 = eye.y + low, down0 = down1 - tall; vec2 p0 = eye.xz + slant * down0, step_p = slant * tall;
	float px = length(fwidth(eye.xz + slant * down1)) * 0.7071;
	vec2 wind = texture(flow_map, (p0 + step_p * 0.6) / span + 0.5).rg * PACE * LONG;
	float a = fract(now / LONG), b = fract(a + 0.5), k = abs(2.0 * a - 1.0); vec2 wa = wind * (a - 0.5), wb = wind * (b - 0.5);
	float fine = max(0.0, 1.0 + log2(px / span * float(textureSize(deck_map, 0).x))), lod = max(fine, log2(float(textureSize(deck_map, 0).x) / 900.0)); // its body is soft, only its colours are fine
	// down through the height of the deck until the line of sight is under the cloud
	float s = 0.0, h = 0.0, last_gap = 1.0, last_s = 0.0; const float N = 15.0;
	for (float i = 1.0; i <= N; i++) {
		s = i / N; vec2 q = p0 + step_p * s; h = mix(textureLod(deck_map, (q - wa) / span + 0.5, lod).r, textureLod(deck_map, (q - wb) / span + 0.5, lod).r, k);
		float gap = 1.0 - s - h; if (gap <= 0.0) { s = mix(last_s, s, last_gap / max(last_gap - gap, 1e-4)); break; } last_gap = gap; last_s = s;
	}
	vec2 p = p0 + step_p * s, ua = (p - wa) / span + 0.5, ub = (p - wb) / span + 0.5; vec4 m = mix(textureLod(deck_map, ua, fine), textureLod(deck_map, ub, fine), k), soft = mix(textureLod(deck_map, ua, lod), textureLod(deck_map, ub, lod), k);
	float e = max(px, 0.11) / span; vec2 slope = vec2(mix(textureLod(deck_map, ua + vec2(e, 0.0), lod).r, textureLod(deck_map, ub + vec2(e, 0.0), lod).r, k), mix(textureLod(deck_map, ua + vec2(0.0, e), lod).r, textureLod(deck_map, ub + vec2(0.0, e), lod).r, k)) - soft.r;
	vec4 fa = texture(gas_map, (p - wa) * 0.21), fb = texture(gas_map, (p - wb) * 0.21 + 0.37), f = mix(fa, fb, k), g = texture(gas_map, p * 0.047 + 0.2);
	vec3 n = normalize(vec3(-slope.x * tall / (e * span) * 0.55 + (f.x - 0.5) * 0.12, 1.0, -slope.y * tall / (e * span) * 0.55 + (f.y - 0.5) * 0.12));
	float sun = smoothstep(-0.12, 0.85, dot(n, sun_dir)) * mix(soft.b, m.b, 0.5), tone = clamp(m.g + (f.z - 0.3) * 0.22 + (f.x - 0.5) * 0.18, 0.0, 1.0);
	vec3 warm = mix(vec3(0.034, 0.018, 0.052), vec3(0.195, 0.105, 0.200), smoothstep(0.05, 0.40, tone)); warm = mix(warm, vec3(0.68, 0.50, 0.46), smoothstep(0.32, 0.64, tone)); warm = mix(warm, vec3(1.08, 0.94, 0.76), smoothstep(0.58, 0.92, tone));
	vec3 cold = mix(vec3(0.010, 0.012, 0.034), vec3(0.066, 0.064, 0.150), smoothstep(0.05, 0.42, tone)); cold = mix(cold, vec3(0.34, 0.32, 0.45), smoothstep(0.38, 0.74, tone)); cold = mix(cold, vec3(0.92, 0.88, 0.88), smoothstep(0.68, 1.0, tone));
	vec3 col = mix(warm, cold, m.a); float deep = smoothstep(0.46, 0.04, soft.r); // down in the eye
	vec3 c = col * (sun_colour * 1.9 * sun + vec3(0.060, 0.054, 0.120) * (0.75 + 0.25 * n.y)); c = mix(c, vec3(0.006, 0.042, 0.056) * (0.25 + 1.2 * f.y + 2.2 * f.z * f.z), deep * 0.88);
	for (int i = 0; i < 3; i++) if (flashes[i].z > 0.0) { vec2 o = p - flashes[i].xy; float r2 = dot(o, o); c += vec3(0.62, 0.74, 1.0) * flashes[i].z * (3.0 * exp(-r2 * 1.1) + 0.50 * exp(-r2 * 0.14)) * (0.35 + 1.3 * f.y) * (0.25 + 0.75 * deep + col); }
	float patch = smoothstep(0.30, 0.68, texture(gas_map, p * 0.011 + vec2(0.31, 0.12) - now * 0.0002).x); c *= mix(0.22, 0.74, patch); c = mix(c, vec3(0.0035, 0.0045, 0.0120), 0.14); // great shadows of clouds higher up lie on it; and the air in between
	// streaks at 4 km and mist at 1 km, blown along
	vec2 q1 = eye.xz + slant * (eye.y + 4.2), q2 = eye.xz + slant * (eye.y + 1.1);
	vec4 t1 = texture(gas_map, vec2(q1.x * 0.022 - now * 0.0016, q1.y * 0.10 + 0.02 * sin(q1.x * 0.5))); float streak = smoothstep(0.46, 0.80, t1.x * 0.6 + t1.z * 0.5) * 0.20 * (1.0 - 0.6 * deep);
	c = mix(c, vec3(0.17, 0.14, 0.17), streak);
	float wall = 0.0; for (int i = 0; i < wall_count; i++) wall = max(wall, 1.0 - length(q2 - walls[i].xy) / (walls[i].z * 1.9));
	vec4 t2 = texture(gas_map, vec2(q2.x * 0.060 - now * 0.012, q2.y * 0.15)); float mist = smoothstep(0.50, 0.95, t2.x * 0.7 + t2.y * 0.4) * 0.20 * (1.0 - 0.7 * deep), foot = smoothstep(0.0, 0.85, wall + 0.5 * (t2.x - 0.5));
	c = mix(c, vec3(0.095, 0.078, 0.105), mist); c = mix(c, vec3(0.024, 0.018, 0.036) * (0.5 + t2.y), foot * 0.85);
	ALBEDO = sky_out(c, FRAGCOORD.xy);
}
