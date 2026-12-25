// The Storm: a deck of cloud 8 km under the field, with real height, light and shadow (worked out once, Storm.Bake), that flows round an eye as wide as the field and 9 km deep; over it thin streaks and a fast mist, each at a depth of its own.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/Battle/Space/Maps/sky_common.gdshaderinc"
uniform sampler2D deck_map : repeat_disable, filter_linear_mipmap; // r how high, g tone (0 umber, 1 cream), b sun, a cold
uniform sampler2D flow_map : repeat_disable, filter_linear;        // rg wind
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform float span = 88.0;    // kilometres
uniform float tall = 9.0;
uniform float low = 16.8;     // how far below the ships its deepest places lie, kilometres
uniform vec2 eye_at = vec2(1.2, -0.9); // the middle of the eye, kilometres
uniform vec3 flashes[3];      // kilometres, brightness
uniform vec3 walls[24];       // the circles of the thick clouds, kilometres
uniform int wall_count = 0;
// the deck from its shade to its crests, on the warm and on the cold side of the storm, and the floor of the eye: a giant's own colours when one fights at its system (Storm.Deck)
uniform vec3 warm_0 = vec3(0.024, 0.017, 0.058); uniform vec3 warm_1 = vec3(0.120, 0.078, 0.190); uniform vec3 warm_2 = vec3(0.42, 0.29, 0.36); uniform vec3 warm_3 = vec3(1.02, 0.86, 0.66);
uniform vec3 cold_0 = vec3(0.010, 0.014, 0.046); uniform vec3 cold_1 = vec3(0.052, 0.062, 0.160); uniform vec3 cold_2 = vec3(0.22, 0.24, 0.40); uniform vec3 cold_3 = vec3(0.80, 0.80, 0.82);
uniform vec3 floor_0 = vec3(0.0010, 0.0060, 0.0095); uniform vec3 floor_1 = vec3(0.014, 0.090, 0.104);
const float KM = 22.2222;     // units
const float LONG = 70.0, PACE = 0.030; // seconds, kilometres a second
void vertex() { VERTEX = half_place(UV); }

void fragment() {
	vec3 eye = sky_from * look_from / UNIT / KM, d = normalize(sky_from * half_ray(SCREEN_UV)); vec2 slant = d.xz / -d.y;
	float down1 = eye.y + low, down0 = down1 - tall; vec2 p0 = eye.xz + slant * down0, step_p = slant * tall;
	float px = length(fwidth(eye.xz + slant * down1)) * 0.7071;
	vec2 wind = texture(flow_map, (p0 + step_p * 0.6) / span + 0.5).rg * PACE * LONG;
	float a = fract(now / LONG), b = fract(a + 0.5), k = abs(2.0 * a - 1.0); vec2 wa = wind * (a - 0.5), wb = wind * (b - 0.5);
	float fine = max(0.0, 0.3 + log2(px / span * float(textureSize(deck_map, 0).x))), lod = max(fine, log2(float(textureSize(deck_map, 0).x) / 900.0)); // its body is soft, only its colours are fine
	// down through the height of the deck until the line of sight is under the cloud
	// long steps while it is far over the cloud, short ones close to it: with even steps thin ridges are jumped over and leave dark slits
	float s = 0.0, h = 0.0, last_gap = 1.0, last_s = 0.0;
	for (int i = 0; i < 26; i++) {
		vec2 q = p0 + step_p * s; h = mix(textureLod(deck_map, (q - wa) / span + 0.5, lod).r, textureLod(deck_map, (q - wb) / span + 0.5, lod).r, k);
		float gap = 1.0 - s - h; if (gap <= 0.0) { s = mix(last_s, s, last_gap / max(last_gap - gap, 1e-4)); break; }
		if (s >= 1.0) break; last_gap = gap; last_s = s; s = min(s + clamp(gap * 0.45, 0.016, 0.12), 1.0);
	}
	vec2 p = p0 + step_p * s, ua = (p - wa) / span + 0.5, ub = (p - wb) / span + 0.5; float rim = length(p - eye_at) - 15.8; rim = exp(-rim * rim / 14.0); float calm = fine + 2.6 * (1.0 - rim); // its detail lies at the rim of the eye; further out it is weather seen from above, broad and soft
	vec4 m = mix(textureLod(deck_map, ua, calm), textureLod(deck_map, ub, calm), k), soft = mix(textureLod(deck_map, ua, lod), textureLod(deck_map, ub, lod), k);
	float e = max(px, 0.11) / span; vec2 slope = vec2(mix(textureLod(deck_map, ua + vec2(e, 0.0), lod).r, textureLod(deck_map, ub + vec2(e, 0.0), lod).r, k), mix(textureLod(deck_map, ua + vec2(0.0, e), lod).r, textureLod(deck_map, ub + vec2(0.0, e), lod).r, k)) - soft.r;
	float gl = max(0.0, log2(px * 0.21 * float(textureSize(gas_map, 0).x))) + 0.6; vec4 f = mix(textureLod(gas_map, (p - wa) * 0.21, gl), textureLod(gas_map, (p - wb) * 0.21 + 0.37, gl), k); // its sharpness from the distance, not from the neighbours: where the deck folds over itself those lie kilometres apart
	vec3 n = normalize(vec3(-slope.x * tall / (e * span) * mix(0.22, 0.46, rim) + (f.x - 0.5) * 0.10 * rim, 1.0, -slope.y * tall / (e * span) * mix(0.22, 0.46, rim) + (f.y - 0.5) * 0.10 * rim));
	float round_ = textureLod(deck_map, ua, lod + 3.0).r, crown = clamp(0.5 + 3.2 * (soft.r - round_), 0.0, 1.0); // what stands out is bright, what lies between is not: that makes heads of it and not stones
	float sun = smoothstep(-0.45, 0.80, dot(n, sky_from * sun_dir)) * mix(soft.b, m.b, 0.3), tone = clamp(m.g + (f.x - 0.5) * mix(0.05, 0.14, rim), 0.0, 1.0), patch = smoothstep(0.30, 0.68, textureLod(gas_map, p * 0.011 + vec2(0.31, 0.12) - now * 0.0002, 0.0).x);
	float v = clamp(sun * (0.16 + 0.52 * tone + 0.40 * crown) + 0.14 * crown + 0.10 * tone + mix(0.07, 0.20, rim) * (f.y - 0.45), 0.0, 1.0) * mix(0.62, 1.0, patch); // light is scattered in a cloud: its shade is violet, never black
	vec3 warm = mix(warm_0, warm_1, smoothstep(0.06, 0.36, v)); warm = mix(warm, warm_2, smoothstep(0.30, 0.62, v)); warm = mix(warm, warm_3, smoothstep(0.55, 0.95, v));
	vec3 cold = mix(cold_0, cold_1, smoothstep(0.06, 0.36, v)); cold = mix(cold, cold_2, smoothstep(0.30, 0.62, v)); cold = mix(cold, cold_3, smoothstep(0.55, 0.95, v));
	vec3 col = mix(warm, cold, m.a); col = mix(col, vec3(0.0055, 0.0120, 0.0420) + col * vec3(0.20, 0.26, 0.42), smoothstep(0.42, 0.04, crown) * smoothstep(0.75, 0.25, sun)); vec3 c = col; // between the heads one looks down into blue depth
	float deep = smoothstep(0.62, 0.10, soft.r), bottom = smoothstep(0.34, 0.08, soft.r); // down in the eye, and on its floor
	{ vec3 water = mix(floor_0, floor_1, smoothstep(0.10, 0.75, tone) * (0.35 + 0.9 * f.y)); c = mix(c * mix(vec3(1.0), vec3(0.36, 0.60, 0.92), deep), water * (1.0 + 1.6 * sun) * mix(0.10, 1.0, smoothstep(0.8, 7.5, length(p - eye_at))), max(deep * 0.62, bottom)); }
	c *= mix(0.34, 1.0, smoothstep(0.02, 0.45, m.b)); // the side of the eye the sun does not reach
	{ vec2 over = eye.xz + slant * eye.y; float field = 1.0 - smoothstep(6.0, 10.5, length(over)), lit_side = smoothstep(0.10, 0.60, sun); c *= mix(vec3(1.0), vec3(0.36, 0.38, 0.50), field * lit_side * (0.75 + 0.5 * f.x)); } // the walls throw their shadow under the field: where ships fly nothing is as bright as their rings
	for (int i = 0; i < 3; i++) if (flashes[i].z > 0.0) { vec2 o = p - flashes[i].xy; float r2 = dot(o, o); c += vec3(0.62, 0.74, 1.0) * flashes[i].z * (3.4 * exp(-r2 * 0.9) + 0.80 * exp(-r2 * 0.09)) * (0.35 + 1.3 * f.y) * (0.25 + 0.75 * deep + 0.6 * col); }
	c = mix(c, vec3(0.0035, 0.0045, 0.0120), 0.10); // the air in between
	// streaks at 4 km and mist at 1 km, blown along
	vec2 q1 = eye.xz + slant * (eye.y + 4.2), q2 = eye.xz + slant * (eye.y + 1.1);
	vec4 t1 = texture(gas_map, vec2(q1.x * 0.022 - now * 0.0016, q1.y * 0.10 + 0.02 * sin(q1.x * 0.5))); float streak = smoothstep(0.46, 0.80, t1.x * 0.6 + t1.z * 0.5) * 0.05;
	c = mix(c, vec3(0.17, 0.14, 0.17), streak);
	float wall = 0.0; for (int i = 0; i < wall_count; i++) wall = max(wall, 1.0 - length(q2 - walls[i].xy) / (walls[i].z * 1.9));
	vec4 t2 = texture(gas_map, vec2(q2.x * 0.060 - now * 0.012, q2.y * 0.15)); float mist = smoothstep(0.50, 0.95, t2.x * 0.7 + t2.y * 0.4) * 0.20 * (1.0 - 0.7 * deep), foot = smoothstep(0.0, 0.85, wall + 0.5 * (t2.x - 0.5));
	c = mix(c, vec3(0.095, 0.078, 0.105), mist); c = mix(c, vec3(0.024, 0.018, 0.036) * (0.5 + t2.y), foot * 0.85);
	COLOR = sky_out(c);
}
