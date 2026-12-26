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
	float gone = smoothstep(8.5, 20.0, r), calm = smoothstep(6.5, 12.5, r); // farther out it breaks up into arms, and it is cooler and quieter: there the ships fight, and rings and fire have to read on it
	float arms = 0.5 + 0.5 * cos(3.0 * (th + 2.1 * l) + 4.0 * (m.x - 0.5) + 2.0 * (f.x - 0.5));
	body = mix(body, 0.30 + 0.45 * body, calm); thread *= 1.0 - 0.55 * calm;
	float cover = inner * mix(1.0, smoothstep(0.34, 1.0, arms * 0.75 + body * 0.55), gone);
	vec3 way = vec3(-sin(th), cos(th), 0.0); vec3 at = e1 * p.x + e2 * p.y; vec3 v = (e1 * way.x + e2 * way.y) * sqrt(0.5 / max(r - 1.0, 0.6));
	float dop = 1.0 / (1.0 - dot(v, normalize(o - at))); bright = dop * dop * dop;
	float h = 1.12 * pow(3.4 / r, 0.80) * (0.45 + 0.75 * body + 0.35 * thread) * (0.55 + 1.0 * smoothstep(0.32, 0.62, ring)) * mix(0.45, 1.15, clamp((dop - 0.72) / 0.75, 0.0, 1.0)) + 0.07 * thread * gone; h *= 1.0 - 0.42 * calm;
	return vec4(heat(h) * (0.20 + 0.9 * body + 0.8 * thread), cover);
}

// What it is eating: a small star, drawn out into a stream that runs once round the hole and joins the disc. Pale green, until the disc takes it.
uniform vec2 star_at = vec2(39.0, -0.10); // distance and place round the hole
const vec3 STAR = vec3(0.42, 0.95, 0.80);
vec3 stream(vec2 p, float r, inout float open) {
	float l = log(r), l0 = log(star_at.x), l1 = log(8.0), k = clamp((l0 - l) / (l0 - l1), 0.0, 1.0), th = atan(p.y, p.x), mid = star_at.y + 1.05 * (l0 - l) + 0.75 * k * k;
	float off = mod(th - mid + PI, TAU) - PI, wide = mix(0.016, 0.085, k), y = off / wide; if (abs(y) > 6.0 || l > l0 + 0.02) return vec3(0.0);
	vec4 m = texture(gas_map, vec2(l * 0.8 + now * 0.004, y * 0.07 + 0.4)), f = texture(gas_map, vec2(l * 1.7 + now * 0.007, y * 0.21 + 0.1));
	float bent = y + (m.x - 0.5) * 2.6, torn = smoothstep(0.30, 0.72, f.x + 0.35 * (m.y - 0.5)), body = exp(-bent * bent * 0.42) * torn, hair = exp(-bent * bent * 0.20) * f.z * f.z, core = exp(-bent * bent * 3.2);
	float ends = smoothstep(0.0, 0.05, k) * smoothstep(1.0, 0.60, k), fade = smoothstep(6.0, 3.0, abs(y)); vec3 tint = mix(STAR, vec3(0.80, 0.26, 0.26), smoothstep(0.35, 0.85, k));
	open *= 1.0 - 0.8 * max(body, 0.7 * core) * ends * fade; return (tint * (0.008 * exp(-bent * bent * 0.3) + body * 0.075 + hair * 0.10 + core * (0.05 + 0.32 * torn) * (1.0 - 0.6 * k)) + vec3(0.30, 0.36, 0.30) * core * core * torn * torn * (1.0 - k)) * ends * fade;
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
		vec3 s = stars(sq * 24.0, px * 24.0, 0.5, 0.8, 1.0, far.z) + stars(sq * 57.0 + 7.3, px * 57.0, 0.5, 0.35, 0.8, far.z) + stars(sq * 8.0 + 3.1, px * 8.0, 0.35, 4.0, 1.4, far.z);
		vec4 g = texture(gas_map, sq * 0.35); c = s * step(-out_d.y, 10.0) * step(0.05, -out_d.y) + vec3(0.0030, 0.0042, 0.0100) * g.x + vec3(0.018, 0.050, 0.085) * g.x * g.x * g.y;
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
	{ // the star itself, pulled into a drop
		vec3 at = (x_axis * cos(star_at.y) + y_axis * sin(star_at.y)) * star_at.x + up_disc * 0.2, to = at - o; float t = dot(to, d); vec3 off = o + d * t - at, pull = normalize(x_axis * cos(star_at.y + 2.25) + y_axis * sin(star_at.y + 2.25)); float along = dot(off, pull);
		off -= pull * along * (along > 0.0 ? 0.52 : 0.0); float b2 = length(off) / 1.35, rim = sqrt(max(1.0 - b2 * b2, 0.0));
		if (t > 0.0) { // it boils; its rim is softer and redder than its middle, and it has no edge: it is gas
			vec4 g = texture(gas_map, off.xz * 0.33 + now * 0.0008), g2 = texture(gas_map, off.xz * 0.95 - now * 0.0013); float boil = 0.55 + 1.1 * (g.x - 0.4) + 0.9 * g2.z * g2.w + 0.5 * (g2.x - 0.5), face = smoothstep(1.05, 0.62, b2 + 0.20 * (g.x - 0.5) + 0.10 * (g2.y - 0.5));
			c = mix(c, mix(vec3(0.16, 0.24, 0.24), vec3(0.42, 0.95, 0.80), sqrt(rim)) * (0.22 + 0.62 * rim) * boil + vec3(0.62, 0.70, 0.60) * pow(rim, 3.0) * boil * boil * 0.8, face);
			c += STAR * (0.10 * exp(-max(b2 - 0.9, 0.0) * 3.0) + 0.012 / (0.3 + b2 * b2 * 0.25)) * (1.0 - face) * smoothstep(14.0, 4.0, b2);
		}
	}
	COLOR = sky_out(c);
}
