// The Storm: a deck of cloud 8 km under the field, with real height and the light that comes through it (worked out once, Storm.Bake), that turns in two rings round an eye as wide as the field and 9 km deep; day on one side, night on the other; over it thin streaks and a fast mist, each at a depth of its own.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/Battle/Space/Maps/sky_common.gdshaderinc"
uniform sampler2D deck_map : repeat_disable, filter_linear_mipmap; // r how high, g tone (0 umber, 1 cream), b sun, a cold
uniform sampler2D flow_map : repeat_disable, filter_linear;        // rg wind
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform float span = 88.0;    // kilometres
uniform float tall = 9.0;
uniform float dusk = 17.0;    // so many kilometres beyond the middle the sun has gone down
uniform float low = 16.8;     // how far below the ships its deepest places lie, kilometres
uniform vec2 deck_at = vec2(0.0, -4.5); // where the middle of the deck lies under the field
uniform vec2 eye_at = vec2(1.2, -0.9); // the middle of the eye, kilometres
uniform vec3 flashes[3];      // kilometres, brightness
uniform vec3 walls[24];       // the circles of the thick clouds, kilometres
uniform int wall_count = 0;
uniform sampler2D walls_map : repeat_disable, filter_linear; // how far a place lies outside them (kilometres), and which way from the nearest (Storm.Around)
uniform float walls_span = 24.0;
uniform float walls_far = 6.0; // the farthest of them reaches so far from the middle
uniform sampler3D fine_map : repeat_enable, filter_linear; // SkyNoise.Fine: the round heads the clouds above are made of
// the deck from its shade to its crests, on the warm and on the cold side of the storm, and the floor of the eye: a giant's own colours when one fights at its system (Storm.Deck)
uniform vec3 warm_0 = vec3(0.024, 0.017, 0.058); uniform vec3 warm_1 = vec3(0.120, 0.078, 0.190); uniform vec3 warm_2 = vec3(0.42, 0.29, 0.36); uniform vec3 warm_3 = vec3(1.02, 0.86, 0.66);
uniform vec3 cold_0 = vec3(0.010, 0.014, 0.046); uniform vec3 cold_1 = vec3(0.052, 0.062, 0.160); uniform vec3 cold_2 = vec3(0.22, 0.24, 0.40); uniform vec3 cold_3 = vec3(0.80, 0.80, 0.82);
uniform vec3 floor_0 = vec3(0.0011, 0.0038, 0.0115); uniform vec3 floor_1 = vec3(0.016, 0.054, 0.122);
const float KM = 22.2222;     // units
const float LONG = 70.0, PACE = 0.030; // seconds, kilometres a second
// The cloud as one sees it at a place of the deck (kilometres) whose height is h: its sun, its shade, its colour, the lightning in it. deep: how far down in the eye.
vec3 cloud(vec2 p, float h, vec2 wa, vec2 wb, float k, float lod, float fine, float px, vec3 to_sun, float field, out float deep) {
	vec2 ua = (p - wa) / span + 0.5, ub = (p - wb) / span + 0.5; float rim = length(p - eye_at) - 15.8; rim = exp(-rim * rim / 14.0); float near_eye = length(p - eye_at), out_ = smoothstep(13.5, 17.5, near_eye), tower = out_ * smoothstep(0.62, 0.90, h), calm = fine + 2.6 * (1.0 - max(rim, 0.7 * tower)); // its detail lies at the rim of the eye and on the towers; between them it is weather seen from above, broad and soft
	float gone = -dot(p - eye_at, normalize(to_sun.xz)) / dusk, night = smoothstep(0.05, 0.95, gone - 0.7 * (h - 0.6) * out_); // from the day's side to the night's; what stands high has the sun a little longer
	vec4 m = mix(textureLod(deck_map, ua, calm), textureLod(deck_map, ub, calm), k), soft = mix(textureLod(deck_map, ua, lod), textureLod(deck_map, ub, lod), k);
	float e = max(px, 0.11) / span; vec2 slope = vec2(mix(textureLod(deck_map, ua + vec2(e, 0.0), lod).r, textureLod(deck_map, ub + vec2(e, 0.0), lod).r, k), mix(textureLod(deck_map, ua + vec2(0.0, e), lod).r, textureLod(deck_map, ub + vec2(0.0, e), lod).r, k)) - soft.r;
	float gl = max(0.0, log2(px * 0.21 * float(textureSize(gas_map, 0).x))) + 0.6; vec4 f = mix(textureLod(gas_map, (p - wa) * 0.21, gl), textureLod(gas_map, (p - wb) * 0.21 + 0.37, gl), k); // its sharpness from the distance, not from the neighbours: where the deck folds over itself those lie kilometres apart
	vec3 n = normalize(vec3(-slope.x * tall / (e * span) * mix(0.22, 0.46, max(rim, tower)) + (f.x - 0.5) * 0.10 * rim, 1.0, -slope.y * tall / (e * span) * mix(0.22, 0.46, max(rim, tower)) + (f.y - 0.5) * 0.10 * rim));
	float round_ = textureLod(deck_map, ua, lod + 3.0).r, crown = clamp(0.5 + 3.2 * (soft.r - round_), 0.0, 1.0); // what stands out is bright, what lies between is not: that makes heads of it and not stones
	float sun = (1.0 - 0.94 * night) * mix(soft.b, m.b, 0.6) * mix(1.0, smoothstep(-0.45, 0.70, dot(n, to_sun)), 0.35), tone = clamp(m.g + (f.x - 0.5) * mix(0.05, 0.14, rim), 0.0, 1.0), patch = smoothstep(0.30, 0.68, textureLod(gas_map, p * 0.011 + vec2(0.31, 0.12) - now * 0.0002, 0.0).x);
	float v = clamp(sun * (0.30 + 0.56 * tone + 0.46 * crown) + (0.10 * crown + 0.07 * tone + mix(0.07, 0.20, max(rim, tower)) * (f.y - 0.45)) * mix(1.0, 0.42, night), 0.0, 1.0) * mix(0.72, 1.0, patch); // light is scattered in a cloud: its shade is violet, never black
	vec3 warm = mix(warm_0, warm_1, smoothstep(0.06, 0.36, v)); warm = mix(warm, warm_2, smoothstep(0.30, 0.62, v)); warm = mix(warm, warm_3, smoothstep(0.55, 0.95, v));
	vec3 cold = mix(cold_0, cold_1, smoothstep(0.06, 0.36, v)); cold = mix(cold, cold_2, smoothstep(0.30, 0.62, v)); cold = mix(cold, cold_3, smoothstep(0.55, 0.95, v));
	float last = smoothstep(-0.30, 0.10, gone) * smoothstep(0.95, 0.45, gone) * smoothstep(8.0, 13.0, near_eye); // the last light is rose: it reaches the inner side of the ring once, before the night
	vec3 col = mix(warm, cold, m.a * (1.0 - 0.65 * last * smoothstep(0.1, 0.5, sun))); col = mix(col, vec3(0.0055, 0.0120, 0.0420) + col * vec3(0.20, 0.26, 0.42), smoothstep(0.42, 0.04, crown) * smoothstep(0.75, 0.25, sun)); vec3 c = col; // between the heads one looks down into blue depth
	deep = smoothstep(0.62, 0.10, soft.r) * (1.0 - out_); float bottom = smoothstep(0.34, 0.08, soft.r) * (1.0 - out_);
	c *= mix(vec3(1.0), vec3(1.02, 0.50, 0.82), last) * mix(vec3(1.0), vec3(0.80, 0.55, 0.80), smoothstep(0.45, 0.95, gone) * out_); c *= mix(0.92, 0.70, out_); c *= mix(1.0, 0.42, out_ * smoothstep(0.66, 0.48, soft.r)); // what lies low between the arms lies in the dusk
	// down in the eye, and on its floor
	{ vec3 water = mix(floor_0, floor_1, smoothstep(0.10, 0.75, tone) * (0.35 + 0.9 * f.y)); c = mix(c * mix(vec3(1.0), vec3(0.36, 0.60, 0.92), deep), water * (1.9 + 1.2 * sun) * mix(0.10, 1.0, smoothstep(0.8, 7.5, length(p - eye_at))), max(deep * 0.62, bottom)); }
	c *= mix(mix(0.34, 0.95, bottom), 1.0, smoothstep(0.02, 0.40, m.b)); // the side of the eye the sun does not reach
	{ float lit_side = smoothstep(0.10, 0.60, sun); c *= mix(vec3(1.0), vec3(0.36, 0.38, 0.50), field * lit_side * (0.75 + 0.5 * f.x)) * (1.0 - 0.30 * field); } // the walls throw their shadow under the field: where ships fly nothing is as bright as their rings
	float heads = flashes[0].z + flashes[1].z + flashes[2].z > 0.0 ? smoothstep(-0.035, 0.045, textureLod(deck_map, ua, fine + 0.5).r - textureLod(deck_map, ua, lod + 2.5).r) : 0.0;
	for (int i = 0; i < 3; i++) if (flashes[i].z > 0.0) { vec2 o = p - flashes[i].xy; float r2 = dot(o, o); c += vec3(0.62, 0.74, 1.0) * flashes[i].z * mix(3.4 * exp(-r2 * 0.9) + 0.80 * exp(-r2 * 0.09), 1.5 * exp(-r2 * 0.22) + 0.35 * exp(-r2 * 0.04), out_) * (0.35 + 1.3 * f.y) * (0.25 * (1.0 - 0.8 * out_) + 0.75 * deep + 0.6 * col + out_ * vec3(0.80, 0.80, 1.40) * heads * heads * (0.1 + 1.8 * tone * tone)); }
	return c;
}

// The thick clouds are the heads of towers that stand on the storm. Under the ships' plane each of them goes on down, a column of its own, into a floor of cloud that lies round their feet and thins out over the eye.
const float FEET = 4.0; // kilometres under the ships
// How far a place so many kilometres under the ships lies outside the towers (walls_map: at their necks); way: from the nearest one towards it.
float outside(vec2 p, float down, out vec2 way) { vec3 m = textureLod(walls_map, p / walls_span + 0.5, 0.0).rgb; way = m.gb; return m.r + 0.10 * smoothstep(0.0, 2.2, down) - 1.7 * smoothstep(1.7, 4.6, down) + 0.35 * smoothstep(0.7, 0.0, down); }
// Round heads on round heads, about -0.5 to 0.6. small: the smallest, only for the light on them; far: how far outside the towers this is, for no head hangs in the air on its own.
float heads(vec3 p, float small, float far) {
	float h = 1.3 * (textureLod(fine_map, p * vec3(0.125, 0.105, 0.125) + 0.17, 0.0).r - 0.45); if (far < 0.55) h += 0.55 * smoothstep(0.55, 0.15, far) * (textureLod(fine_map, p * 0.33, 0.0).r - 0.45);
	return small > 0.0 ? h + small * (textureLod(fine_map, p * 0.90 + 0.3, 0.0).r - 0.45) : h;
}
vec3 step_up(vec3 a, vec3 b, vec3 c, vec3 d, float v) { return mix(mix(mix(a, b, smoothstep(0.02, 0.34, v)), c, smoothstep(0.28, 0.66, v)), d, smoothstep(0.55, 1.10, v)); }
// away: how far from the lens, kilometres.
// A tower where one sees one: its light, and how much it hides. near: how close the line of sight comes to any of them; first: from how many kilometres under the ships on it could meet one.
vec4 tower(vec2 from, vec2 slant, float away, vec3 to_sun, float near, float first) {
	if (near > 1.6) return vec4(0.0);
	float run = length(slant), down = max(first, 0.05), was = down, last = 1.0, gap = 1.0, least = 1.0, at = 0.0; vec2 way, w_; vec3 p; bool hit = false;
	for (int i = 0; i < (away < 27.0 ? 14 : 9); i++) {
		p = vec3(from.x + slant.x * down, -down, from.y + slant.y * down); gap = outside(p.xz, down, way); gap -= heads(p, 0.0, gap); if (gap < least) { least = gap; at = down; }
		if (gap < 0.0) { hit = true; down = mix(was, down, last / max(last - gap, 1e-3)); break; }
		was = down; last = gap; down += clamp(gap * 0.85 / (run + 0.35), away < 27.0 ? 0.06 : 0.14, 0.9); if (down > FEET + 0.4) break;
	}
	float thin = 1.0; if (!hit) { if (least > 0.22) return vec4(0.0); down = at; thin = smoothstep(0.22, 0.0, least); } // its edge is no cut
	p = vec3(from.x + slant.x * down, -down, from.y + slant.y * down); outside(p.xz, down, way); float far = smoothstep(17.0, 27.0, away), next = mix(0.22, 0.32, far), small = mix(0.16, 0.08, far); // seen from far its smallest heads would only be spots
	float here = heads(p, small, 0.0), hides = thin * (1.0 - smoothstep(FEET - 1.7, FEET + 0.3, down - 0.5 * here)); if (hides < 0.02) return vec4(0.0);
	float to_it = 0.80 / next * (heads(p + to_sun * next, small, 0.0) - here), up = 0.80 / next * (heads(p + vec3(0.0, next, 0.0), small, 0.0) - here), n = 1.0 / sqrt(1.0 + to_it * to_it + up * up); // how it leans towards the sun and upwards
	vec3 b = p + to_sun * 1.2; float before = mix(smoothstep(-0.9, 0.35, outside(b.xz, max(-b.y, 0.7), w_) - heads(b, 0.0, 0.0)), 0.55, smoothstep(-1.3, 0.2, b.y)); // what stands between it and the sun: a neighbour, or its own head
	float sun = smoothstep(-0.55, 1.45, (dot(way, to_sun.xz) + 0.15 * to_sun.y - to_it) * n), cleft = smoothstep(-0.50, 0.55, here);
	float broad = smoothstep(-0.15, 0.95, dot(way, normalize(to_sun.xz))), light = 1.38 * mix(broad, sun, 0.65) * before * (0.40 + 0.60 * cleft); // a tower has a bright and a dark side first of all, and heads only on it
	float flat_on = smoothstep(0.40, -0.30, dot(slant, normalize(to_sun.xz)) / run) * broad; // with the sun in one's back a whole flank is bright at once: there it is held back, or it lies under the ships like paper
	vec3 own = mix(vec3(0.0060, 0.0058, 0.0250), vec3(0.036, 0.031, 0.088), (0.35 + 0.65 * (0.15 - up) * n) * (0.20 + 0.80 * cleft)) + mix(0.42, 0.24, flat_on) * vec3(1.0, 0.875, 0.91) * light * light / (1.0 + mix(0.35, 2.2, flat_on) * light * light) * exp(-0.14 * down); // the colours of the heads above
	return vec4(mix(own * 0.85, vec3(0.0125, 0.0125, 0.032), mix(0.80, 0.90, flat_on) * smoothstep(0.5, mix(4.2, 3.0, flat_on), down)), hides); // the deeper, the more air lies before it
}
// The floor round their feet: a carpet of small clouds, dark between them, that breaks up over the eye.
float carpet(vec2 q) { return 0.62 * textureLod(fine_map, vec3(q.x, 7.0, q.y) * vec3(0.150, 0.05, 0.170), 0.0).r + 0.38 * textureLod(fine_map, vec3(q.x, 5.0, q.y) * vec3(0.50, 0.05, 0.56), 0.0).r; }
vec4 ground(vec2 q, vec3 to_sun, float away) {
	vec2 way, sunward = normalize(to_sun.xz); float off = outside(q, FEET, way), far = smoothstep(17.0, 27.0, away); float ends = mix(2.5, 1.4, far); if (off > ends) return vec4(0.0);
	float broad = textureLod(deck_map, (q * 1.7 + vec2(-27.0, 6.0)) / span + 0.5, 4.0).r, here = 0.45, lean = 0.0;
	if (far < 0.98) { here = carpet(q); lean = here - carpet(q + sunward * 0.45); } // seen from far it is only haze
	float much = smoothstep(0.0, 0.55, 1.1 * broad + mix(0.9, 0.0, far) * (here - 0.45) - mix(0.27, 0.46, far) * max(off, 0.0)) * smoothstep(ends, ends - 1.1, off); if (much < 0.02) return vec4(0.0);
	float shade = 1.0; for (int k = 1; k <= 2; k++) { float d = 1.3 * float(k * k); shade = min(shade, smoothstep(-0.7, 0.6, outside(q + sunward * d, FEET - 0.38 * d, way))); }
	float light = clamp(0.32 + mix(2.3, 0.3, far) * lean, 0.0, 1.0) * (0.25 + 0.75 * shade), up = mix(smoothstep(0.25, 0.70, here), 0.50, 0.9 * far);
	return vec4(mix(vec3(0.0080, 0.0085, 0.0260), vec3(0.019, 0.0185, 0.047), up) + vec3(0.090, 0.081, 0.090) * light * light, much * mix(1.0, 0.55, far));
}
// Both together, floor and towers.
vec4 stand(vec2 from, vec2 slant, float away, vec3 to_sun) {
	float near = 1e3, steep = dot(slant, slant), run = sqrt(steep), first = FEET, reach = away < 27.0 ? 4.2 : 3.0;
	if (length(from + slant * clamp(-dot(from, slant) / steep, 0.0, FEET)) > walls_far + reach) return vec4(0.0); // most lines of sight go by all of it
	for (int i = 0; i < wall_count; i++) { vec2 o = walls[i].xy - from; float s = dot(o, slant) / steep, by = length(o - slant * s), wide = 0.86 * walls[i].z; if (by < wide + 1.6) first = min(first, s - sqrt((wide + 1.6) * (wide + 1.6) - by * by) / run); near = min(near, length(o - slant * clamp(s, 0.0, FEET)) - wide); }
	if (near > reach) return vec4(0.0);
	vec4 t = tower(from, slant, away, to_sun, near, first); if (t.a > 0.97) return vec4(t.rgb, 1.0);
	vec4 g = ground(from + slant * FEET, to_sun, away); float a = 1.0 - (1.0 - t.a) * (1.0 - g.a); return vec4((t.rgb * t.a + g.rgb * g.a * (1.0 - t.a)) / max(a, 1e-3), a);
}

void vertex() { VERTEX = half_place(UV); }

void fragment() {
	vec3 eye = sky_from * look_from / UNIT / KM, d = normalize(sky_from * half_ray(SCREEN_UV)); vec2 slant = d.xz / -d.y;
	float down1 = eye.y + low, down0 = down1 - tall; vec2 p0 = eye.xz - deck_at + slant * down0, step_p = slant * tall;
	float px = length(fwidth(eye.xz + slant * down1)) * 0.7071;
	vec2 wind = texture(flow_map, (p0 + step_p * 0.6) / span + 0.5).rg * PACE * LONG;
	float a = fract(now / LONG), b = fract(a + 0.5), k = abs(2.0 * a - 1.0); vec2 wa = wind * (a - 0.5), wb = wind * (b - 0.5);
	float fine = max(0.0, 0.3 + log2(px / span * float(textureSize(deck_map, 0).x))), lod = max(fine, log2(float(textureSize(deck_map, 0).x) / 900.0)); // its body is soft, only its colours are fine
	vec3 to_sun = sky_from * sun_dir; float field = 1.0 - smoothstep(6.0, 10.5, length(eye.xz + slant * eye.y)), deep = 0.0; vec3 c = vec3(0.0);
	vec4 on = stand(eye.xz + slant * eye.y, slant, eye.y * sqrt(1.0 + dot(slant, slant)), to_sun);
	if (on.a < 0.96) { // behind a tower nobody sees the deck
		// down through the height of the deck until the line of sight is under the cloud
		// long steps while it is far over the cloud, short ones close to it: with even steps thin ridges are jumped over and leave dark slits
		float less = on.a < 0.5 ? 1.0 : 1.8, s = 0.0, h = 0.0, last_gap = 1.0, last_s = 0.0;
		vec4 edge = vec4(0.0), late = vec4(0.0); // the thin edges of cloud the line goes through on its way: how much, the same as far as one still sees through what lies before it, where, how high; and what of all this lies right before the place where it is now
		for (int i = 0; i < 28; i++) {
			vec2 q = p0 + step_p * s; vec2 at = mix(textureLod(deck_map, (q - wa) / span + 0.5, lod).rg, textureLod(deck_map, (q - wb) / span + 0.5, lod).rg, k); h = at.x;
			float gap = 1.0 - s - h; if (gap <= 0.0) { s = mix(last_s, s, last_gap / max(last_gap - gap, 1e-4)); break; }
			if (s >= 1.0) break; float thin = max(0.0, 1.0 - gap / (0.030 + 0.085 * at.y)), step_ = min(clamp(gap * 0.45, 0.022, 0.14) * less, 1.0 - s);
			float w = thin * step_, seen = w * exp(-58.0 * edge.x); vec4 here = vec4(w, seen * vec3(1.0, s, h)); edge += here; late = late * exp(-step_ / 0.06) + here;
			last_gap = gap; last_s = s; s += step_;
		}
		edge = max(edge - late, vec4(0.0)); float veil = edge.x, veil_s = edge.z / max(edge.y, 1e-6), veil_h = edge.w / max(edge.y, 1e-6); // the last bit is the cloud itself it comes down on
		float over = (1.0 - exp(-58.0 * veil)) * smoothstep(0.050, 0.095, s - veil_s); // a cloud is no cut-out: its thin edge hangs over what lies behind it. Each of the two is only worked out where one sees it
		if (over < 0.97) c = cloud(p0 + step_p * s, h, wa, wb, k, lod, fine, px, to_sun, field, deep);
		if (over > 0.03) { float d_; c = mix(c, cloud(p0 + step_p * veil_s, veil_h, wa, wb, k, lod, fine, px, to_sun, field, d_), over < 0.97 ? over : 1.0); }
	}
	c = mix(c, vec3(0.0035, 0.0045, 0.0120), 0.10); // the air in between
	// streaks at 4 km and mist at 1 km, blown along
	vec2 q1 = eye.xz + slant * (eye.y + 4.2), q2 = eye.xz + slant * (eye.y + 1.1);
	vec4 t1 = texture(gas_map, vec2(q1.x * 0.030 - now * 0.0016, q1.y * 0.060 + 0.02 * sin(q1.x * 0.5))); float streak = smoothstep(0.46, 0.80, t1.x * 0.6 + t1.z * 0.5) * 0.03;
	float flat_ = smoothstep(2.6, FLAT, length(slant)); streak *= flat_; // they are drawn out along the wind: seen flat along it they would stand up like scratches
	c = mix(c, vec3(0.17, 0.14, 0.17), streak);
	vec4 t2 = texture(gas_map, vec2(q2.x * 0.060 - now * 0.012, q2.y * 0.095)); float mist = smoothstep(0.50, 0.95, t2.x * 0.7 + t2.y * 0.4) * 0.12 * (1.0 - 0.7 * deep) * flat_;
	c = mix(c, vec3(0.095, 0.078, 0.105), mist); c = mix(c, on.rgb, on.a < 0.96 ? on.a : 1.0);
	COLOR = sky_out(c);
}
