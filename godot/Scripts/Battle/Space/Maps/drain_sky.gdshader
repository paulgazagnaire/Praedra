// The Drain: a black hole and everything that falls into it, as one flat disc that fills the whole sky under the field. Light runs in bent lines there. How a line of sight bends depends only on how far beside the hole
// it passes, so all bends are worked out once (Drain.Bends: across, how far beside; down, how far round the hole; the value, one over the distance) and the picture looks up where its line meets the disc, first in front, then behind the hole.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/Battle/Space/Maps/sky_common.gdshaderinc"
uniform sampler2D bends : repeat_disable, filter_linear;
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform vec3 hole = vec3(0.0, -0.7, -0.7);  // towards it
uniform vec3 up_disc = vec3(0.0, 1.0, 0.0); // the disc's upper side
uniform float from = 36.0;                  // how far away we are, in widths of the hole's radius
uniform float edge = 0.07;                  // the angle at which light no longer comes back
uniform float turns = 9.4248;               // how far round the table goes
uniform float depth = 2200.0;               // units, for how the sky slides
void vertex() { VERTEX = half_place(UV); }

float across(float a) { return a > edge ? 0.3 + 0.7 * sqrt((a - edge) / (PI - edge)) : 0.3 - 0.3 * sqrt((edge - a) / edge); }
vec3 heat(float h) { // dark red, crimson, rose, cream, white: never orange, that is the enemy's
	vec3 c = mix(vec3(0.012, 0.0022, 0.0040), vec3(0.21, 0.022, 0.032), smoothstep(0.0, 0.30, h));
	c = mix(c, vec3(1.05, 0.33, 0.27), smoothstep(0.25, 0.58, h));
	c = mix(c, vec3(2.6, 1.75, 1.32), smoothstep(0.52, 0.80, h));
	return mix(c, vec3(8.0, 7.2, 6.3), smoothstep(0.76, 1.1, h));
}
// The disc at a place in it: streaks that run round, faster inside; two pictures of it fade into each other so that it never winds up.
vec4 disc(vec2 p, float r, vec3 o, vec3 e1, vec3 e2, out float bright) {
	float th = atan(p.y, p.x), l = log(r), w = 0.55 * pow(r, -1.5) * 6.0, spiral = th / TAU + l * 0.36;
	const float LONG = 80.0; float a = fract(now / LONG), b = fract(a + 0.5), k = abs(2.0 * a - 1.0);
	vec2 u = vec2(spiral * 2.0, l * 0.9);
	vec4 m = mix(textureGrad(gas_map, u + vec2(w * (a - 0.5) * LONG / TAU, 0.0), dFdx(p) * 0.3 / r, dFdy(p) * 0.3 / r), textureGrad(gas_map, u + vec2(w * (b - 0.5) * LONG / TAU, 0.37), dFdx(p) * 0.3 / r, dFdy(p) * 0.3 / r), k);
	vec4 f = textureGrad(gas_map, vec2(spiral * 3.0, l * 2.9) + m.xy * 0.16, dFdx(p) * 0.8 / r, dFdy(p) * 0.8 / r);
	float ring = textureLod(gas_map, vec2(0.13, l * 0.42 + 0.05 * m.x), 3.0).x; // broad rings, bright and dark
	float inner = smoothstep(2.7, 3.6, r), body = clamp(0.28 + 1.5 * (m.x - 0.36) + 0.8 * (f.y - 0.5), 0.0, 1.0), thread = 0.6 * m.z + 0.5 * f.w;
	float gone = smoothstep(5.0, 10.0, r), calm = smoothstep(5.5, 11.0, r); // white only close to the hole; farther out it falls apart into thin arms with black between them, cooler and quieter: there the ships come and fight, and rings and fire have to read on it
	float arms = 0.5 + 0.5 * cos(3.0 * (th + 2.1 * l) - 1.2 + 3.0 * (m.x - 0.5) + 1.6 * (f.x - 0.5)); // so turned that the middle of the field lies in a gap
	body = mix(body, 0.30 + 0.45 * body, calm); thread *= 1.0 - 0.55 * calm;
	float cover = inner * mix(1.0, smoothstep(mix(0.42, 0.66, calm), 1.12, arms * 0.80 + body * 0.45), gone);
	vec3 way = vec3(-sin(th), cos(th), 0.0); vec3 at = e1 * p.x + e2 * p.y; vec3 v = (e1 * way.x + e2 * way.y) * sqrt(0.5 / max(r - 1.0, 0.6));
	float dop = 1.0 / (1.0 - dot(v, normalize(o - at))); bright = dop * dop * dop;
	float h = 1.18 * pow(3.4 / r, 1.38) * (0.45 + 0.75 * body + 0.35 * thread) * (0.55 + 1.0 * smoothstep(0.32, 0.62, ring)) * mix(0.45, 1.15, clamp((dop - 0.72) / 0.75, 0.0, 1.0)) + 0.07 * thread * gone; h *= 1.0 - 0.58 * calm;
	return vec4(heat(h) * (0.20 + 0.9 * body + 0.8 * thread), cover);
}

// What it is eating: a star, swollen, pulled to a drop and torn open on the side of the hole. Its gas runs once round the hole, thinner and hotter, and falls into the white ring. Pale green, until it glows.
uniform vec2 star_at = vec2(22.6, 0.47); // distance and place round the hole
uniform float star_wide = 2.6;           // its radius, in radii of the hole
const float FALLS = 4.6;                 // where the stream hits the ring
const vec3 STAR = vec3(0.42, 0.95, 0.80), GLOWS = vec3(1.05, 0.70, 0.58);
const float WINDS = 1.05, TIGHTER = 0.75; // how the stream winds round the hole, and how much tighter at its end
float stream_mid(float k) { return star_at.y + WINDS * k * log(star_at.x / FALLS) + TIGHTER * k * k; }
vec3 stream(vec2 p, float r, inout float open) {
	float l = log(r), l0 = log(star_at.x), l1 = log(FALLS), k = clamp((l0 - l) / (l0 - l1), 0.0, 1.0), th = atan(p.y, p.x), mid = l > l0 ? star_at.y : stream_mid(k);
	float off = mod(th - mid + PI, TAU) - PI, wide = mix(0.050, 0.075, k), y = off / wide; if (abs(y) > 6.0 || l > l0 + 0.02) return vec3(0.0);
	vec4 m = texture(gas_map, vec2(l * 0.8 + now * 0.004, y * 0.07 + 0.4)), f = texture(gas_map, vec2(l * 1.7 + now * 0.007, y * 0.21 + 0.1));
	float bent = y + (m.x - 0.5) * 2.6, torn = smoothstep(0.30, 0.72, f.x + 0.35 * (m.y - 0.5)), body = exp(-bent * bent * 0.42) * torn, hair = exp(-bent * bent * 0.20) * f.z * f.z, core = exp(-bent * bent * 3.2);
	float ends = smoothstep(0.0, 0.04, k) * smoothstep(1.0, 0.86, k), fade = smoothstep(6.0, 3.0, abs(y)); vec3 tint = mix(STAR, GLOWS, smoothstep(0.45, 0.95, k));
	open *= 1.0 - 0.85 * max(body, 0.7 * core) * ends * fade; return (tint * (0.012 * exp(-bent * bent * 0.3) + body * 0.115 + hair * 0.15 + core * (0.08 + 0.46 * torn)) + vec3(0.36, 0.42, 0.36) * core * core * torn * torn * (1.0 + 1.5 * k) + vec3(1.5, 1.2, 1.0) * exp(-bent * bent * 1.2) * exp(-pow((l - log(6.6)) / 0.13, 2.0))) * ends * fade; // where it hits the ring it flashes up
}

void fragment() {
	vec3 eye = sky_from * look_from / UNIT; vec2 q = layer(eye, normalize(sky_from * half_ray(SCREEN_UV)), depth);
	vec3 d = normalize(vec3(q.x, -1.0, q.y)), e1 = -hole, side = d - hole * dot(d, hole); float far_side = length(side); vec3 e2 = side / max(far_side, 1e-5);
	float a = atan(far_side, dot(d, hole)), u0 = across(a);
	float round1 = atan(-dot(e1, up_disc), dot(e2, up_disc)); round1 = mod(round1, PI);
	vec3 x_axis = normalize(e1 - up_disc * dot(e1, up_disc)), y_axis = cross(up_disc, x_axis), o = e1 * from;
	vec3 c = vec3(0.0); float open = 1.0; const float ROWS = 768.0;
	// behind everything: stars, their light bent round the hole
	float past = texture(bends, vec2(u0, 0.5 / ROWS)).r; // how far round a line of sight gets until it is out again
	if (a > edge) {
		vec3 out_d = -(e1 * cos(past) + e2 * sin(past)); out_d = e1 * cos(past) + e2 * sin(past); vec2 sq = out_d.xz / max(-out_d.y, 0.05); float flat_look = smoothstep(FLAT, FLAT * 1.4, length(q)); // where the player never looks; not where the light comes from, for next to the hole that is anywhere
		vec3 far = mix(vec3(sq, 1.0), star_way(sq), flat_look); sq = far.xy; float px = length(fwidth(mix(q, star_way(q).xy, flat_look))) * 0.7071;
		float many = far.z * crowd(sq); vec3 s = stars(sq * 24.0, px * 24.0, 0.5, 0.8, 1.0, many) + stars(sq * 57.0 + 7.3, px * 57.0, 0.5, 0.35, 0.8, many) + stars(sq * 8.0 + 3.1, px * 8.0, 0.35, 4.0, 1.4, many);
		vec4 g = texture(gas_map, sq * 0.35); c = s * smoothstep(0.02, 0.14, abs(sin(past)) / max(far_side, 1e-4)) * step(0.05, -out_d.y) + vec3(0.0020, 0.0028, 0.0066) * g.x + vec3(0.009, 0.026, 0.044) * g.x * g.x * g.y;
	}
	vec3 add = vec3(0.0);
	for (int k = 0; k < 3; k++) {
		float round_k = round1 + PI * float(k), one_over = texture(bends, vec2(u0, (round_k / turns * (ROWS - 2.0) + 1.5) / ROWS)).r;
		if (one_over < 0.012 || one_over > 0.40) { if (one_over > 0.9 || one_over < 0.0) break; continue; }
		float r = 1.0 / one_over; vec3 at = (e1 * cos(round_k) + e2 * sin(round_k)) * r; vec2 p = vec2(dot(at, x_axis), dot(at, y_axis)); float b;
		vec4 l = disc(p, r, o, x_axis, y_axis, b); float al = l.a * mix(0.96, 0.80, smoothstep(10.0, 40.0, r)) * smoothstep(80.0, 50.0, r);
		float before = open; if (k == 0) add += stream(p, r, open);
		add += open * al * l.rgb * (k == 0 ? 1.0 : 0.8); open *= 1.0 - al; if (open < 0.02) break;
	}
	c = c * open + add;
	{ // the star itself
		vec3 at = (x_axis * cos(star_at.y) + y_axis * sin(star_at.y)) * star_at.x, there = normalize(at - o); float t = dot(at - o, there) / dot(d, there); vec3 off = (o + d * t - at) / star_wide; // on the plane through its middle, square to the way to it
		if (t > 0.0 && dot(off, off) < 16.0) { // nothing of it reaches farther
			float leaves = star_at.y + PI - atan(WINDS); // the way the stream leaves the star
			vec3 pull = x_axis * cos(leaves) + y_axis * sin(leaves); pull = normalize(pull - there * dot(pull, there)); vec3 beside = normalize(cross(there, pull));
			const float ON = 0.13; float on_r = star_at.x * pow(FALLS / star_at.x, ON), on_th = stream_mid(ON); vec3 next = ((x_axis * cos(on_th) + y_axis * sin(on_th)) * on_r - at) / star_wide; // a place a little way down the stream: the neck bends so that it goes through it
			float along = dot(next, pull), bend = dot(next, beside) / (along * along), s = dot(off, pull); vec2 at2 = vec2(s, dot(off, beside) - bend * max(s, 0.0) * max(s, 0.0)); float w = abs(at2.y);
			vec4 g = texture(gas_map, at2 * 0.19 + 0.2 + now * 0.0006), g2 = texture(gas_map, at2 * 0.52 - now * 0.0010), g3 = texture(gas_map, at2 * 1.35 + g2.xy * 0.10);
			// a ball, and from its shoulder on a neck that thins out into the stream
			const float NECK = 2.5, SHOULDER = 0.55; float ball = s < SHOULDER ? sqrt(max(1.0 - s * s, 0.0)) : mix(0.8352, 0.16, 1.0 - pow(1.0 - clamp((s - SHOULDER) / (NECK - SHOULDER), 0.0, 1.0), 1.75)); float tears = smoothstep(0.25, 1.5, s);
			float b = s > NECK || ball < 0.001 ? 9.0 : w / ball + (g.x - 0.5) * mix(0.06, 0.75, tears) + (g3.x - 0.5) * mix(0.03, 0.45, tears), deep = sqrt(max(1.0 - b * b, 0.0)), face = smoothstep(1.0, mix(0.95, 0.35, tears), b) * smoothstep(NECK, 1.5, s);
			// its skin: a few great slow cells and three dark spots, all drawn out towards the tear; it goes dark and deep green where the ball turns away
			vec2 on = at2 * (1.0 + 0.45 * b * b * b * b), away = vec2(1.9 - on.x, on.y); vec2 flow = vec2(log(length(away)) * 0.30 + now * 0.0008, atan(away.y, away.x) * 0.52);
			vec4 n1 = textureLod(gas_map, flow * 0.62 + 0.13 + (g.xy - 0.5) * 0.05, 3.0), n2 = texture(gas_map, flow * 1.5 + (n1.xy - 0.5) * 0.12 + 0.6), n3 = texture(gas_map, flow * 4.0 + (n2.xy - 0.5) * 0.16);
			float cell = smoothstep(0.34, 0.66, n1.x + 0.22 * (n2.x - 0.5)), lane = pow(1.0 - min(abs(n1.y - 0.5) * 6.0, 1.0), 2.0), dark = 0.0;
			for (int k = 0; k < 3; k++) { vec3 spot = k == 0 ? vec3(-0.38, 0.40, 0.125) : k == 1 ? vec3(-0.02, 0.50, 0.060) : vec3(-0.30, -0.62, 0.075); vec2 from_it = (on - spot.xy + (n2.xy - 0.5) * 0.16 + (n3.xy - 0.5) * 0.07) / spot.z * vec2(0.45, 1.0); dark = max(dark, 1.0 - smoothstep(0.35, 1.5, length(from_it))); }
			float near_tear = smoothstep(-0.7, 1.0, s), grain = pow(1.0 - min(abs(n3.y - 0.5) * 4.5, 1.0), 2.0), body = pow(deep, 1.4) * (0.27 + 0.34 * cell + 0.22 * (n2.y - 0.5) + 0.17 * grain - 0.10 * lane) * (0.55 + 0.85 * near_tear) * (1.0 - 0.75 * dark);
			float thread = texture(gas_map, vec2(at2.x * 0.10 - now * 0.002, at2.y / max(ball, 0.05) * 0.16 + 0.3)).z, heart = exp(-b * b * 2.6) * smoothstep(0.0, 1.15, s + 0.7 * (n2.x - 0.5) + 0.5 * (n1.x - 0.5));
			vec3 skin = mix(vec3(0.002, 0.012, 0.015), vec3(0.008, 0.070, 0.066), smoothstep(0.0, 0.24, body)); skin = mix(skin, vec3(0.075, 0.36, 0.29), smoothstep(0.20, 0.52, body)); skin = mix(skin, vec3(0.34, 0.86, 0.66), smoothstep(0.46, 0.85, body));
			vec3 inside = mix(STAR * 0.30, vec3(1.15, 1.30, 1.08), thread * thread) * (0.05 + 1.0 * thread * thread) * (0.25 + 0.9 * deep);
			skin = mix(skin, inside, tears); skin += vec3(1.10, 1.25, 1.02) * heart * (0.30 + 1.1 * thread * thread) * smoothstep(NECK, 1.3, s); // the tear shows its hot inside, almost white where the gas leaves it
			c = mix(c, skin, face * mix(1.0, 0.9, tears));
			float over = max(s < 0.0 ? length(off) - 1.0 : w - ball, 0.0); c += (STAR * (0.12 * exp(-over * 45.0) + 0.034 * exp(-over * 6.0)) * mix(1.0, 0.25, tears) * (1.0 - face) + STAR * 0.008 * (exp(-length(off) * 0.9) - 0.0273)) * smoothstep(NECK, 1.0, s); // a thin glowing skin of air round it
		}
	}
	COLOR = sky_out(c);
}
