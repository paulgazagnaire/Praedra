// The ring of an ice world, as one looks down on it from a place in it (The Ice Ring). Two things in one: far below the ring itself, round the world it belongs to and behind it, cut off by the world's shadow; and 220 m under the ships
// the thin sheet of grains the giants stand in, with the dark gap each of them has swept. Kilometres in here.
// Worked out once for every dot of the picture (SpaceDots), twice side by side: left in the shadow of the ships, right in the sun; w: how much it covers. rings_sheet.gdshader lays it on.
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);   // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot
uniform float half_wide = 960.0;              // dots across one of the two pictures
uniform sampler2D bands : repeat_disable, filter_linear_mipmap; // how much there is, how light it is, how green, how clumped
uniform vec2 bands_from = vec2(1.1, 7.1);     // in radii of the world
uniform vec3 world = vec3(-30.0, -78.0, -80.0); uniform float world_r = 16.0;
uniform vec3 around = vec3(-20.0, 0.0, -17.0); // what the sheet's grains run round
uniform float low = -0.22;                     // the sheet's height
uniform vec4 giants[9]; uniform vec4 ways[9]; // where they stand (x, z), half their length and breadth; the way they lie
uniform vec3 pale = vec3(0.32, 0.56, 0.70);
uniform vec3 dim = vec3(0.024, 0.074, 0.108);
uniform float glint_day = 0.55; uniform float day = 0.24; uniform float ribbon_at = 0.0; uniform float ribbon_much = 0.0; uniform float glare = 3.0; uniform float mist_much = 0.30; uniform float sheet_day = 0.42; // how much sun lies on the ring, and on the sheet
uniform vec3 green = vec3(0.10, 0.20, 0.165);

float dice(vec2 c) { vec3 p = fract(vec3(c.xyx) * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
// from close by it is no sheet but single stones: one in every cell, or none; each has its sunny and its dark side. x how much of the spot it covers, y how light it is
vec2 stones(vec2 at, float size, float much, vec2 sunny) {
	vec2 u = at / size, c = floor(u); float a = dice(c), b = dice(c + 57.0), r = 0.10 + 0.34 * a * a * a; vec2 o = vec2(dice(c + 11.0), dice(c + 23.0)) * (1.0 - 2.4 * r) + 1.2 * r, e = u - c - o; float turn = b * 6.28; vec2 f = vec2(cos(turn) * e.x - sin(turn) * e.y, sin(turn) * e.x + cos(turn) * e.y) * vec2(0.84, 1.0 + 0.6 * dice(c + 5.0)); f += 0.12 * r * sin(e.yx / r * 5.0 + turn);
	return vec2(step(1.0 - clamp(much, 0.0, 0.85), dice(c + 91.0)) * smoothstep(r, r * 0.72, length(f)), (0.30 + 0.45 * b) * clamp(0.55 + 0.95 * dot(e / r, sunny), 0.12, 1.4) + 1.5 * step(0.985, b));
}

// one great piece of ice in every cell, or none, never smaller than a dot of the picture. x how much of the spot, y how light it is
vec2 glints(vec2 at, float size, float much, float dot_wide) {
	vec2 u = at / size, c = floor(u); float a = dice(c), b = dice(c + 31.0), r = max(0.04 + 0.16 * a * a * a * a, 0.75 * dot_wide / size); vec2 e = u - c - (vec2(dice(c + 7.0), dice(c + 19.0)) * (1.0 - 2.2 * r) + 1.1 * r);
	return vec2(step(1.0 - clamp(much, 0.0, 0.9), dice(c + 71.0)) * smoothstep(r, 0.6 * r, length(e)), 0.25 + 0.9 * b * b * b + 1.6 * step(0.97, b));
}

void fragment() {
	const float KM = 0.045; vec2 at_dot = FRAGCOORD.xy; bool sunny_one = at_dot.x > half_wide; if (sunny_one) at_dot.x -= half_wide;
	vec3 from = eye * KM, d = normalize(ray_0 + ray_x * at_dot.x + ray_y * at_dot.y), d_x = normalize(ray_0 + ray_x * (at_dot.x + 1.0) + ray_y * at_dot.y), d_y = normalize(ray_0 + ray_x * at_dot.x + ray_y * (at_dot.y + 1.0)), sun = normalize(sun_dir);
	vec3 far_ink = vec3(0.0); float far_all = 0.0;
	{ // the ring itself
		float t = (world.y - from.y) / d.y; vec2 q = from.xz + d.xz * t - world.xz; float r = length(q) / world_r;
		float r_x = length(from.xz + d_x.xz * ((world.y - from.y) / d_x.y) - world.xz) / world_r - r, r_y = length(from.xz + d_y.xz * ((world.y - from.y) / d_y.y) - world.xz) / world_r - r, span = bands_from.y - bands_from.x;
		vec4 b = textureGrad(bands, vec2((r - bands_from.x) / span, 0.5), vec2(r_x / span, 0.0), vec2(r_y / span, 0.0)); 
		// how far round the world, once round is 1.0: every pattern goes a whole number of times into it, or there is a cut where the circle closes; and there the angle leaps, and the picture card would take its coarsest map: a flat line from the world outward
		float turn = atan(q.y, q.x) / 6.2832, other_way = fract(turn), round_it = fwidth(other_way) < fwidth(turn) - 0.5 ? other_way : turn;
		// it is ice by the thousand million, in clumps the size of mountains that trail behind; from here one sees the clumps, and of the ice only the greatest pieces
		float under = smoothstep(1.84, 1.96, r) * smoothstep(2.98, 2.84, r), dot_r = length(d_y - d) * t / world_r; vec2 on_it = vec2(turn * 14.77 + 2.8 * r, r);
		float clumps = 0.45 * texture(gas_map, vec2(round_it * 10.0 + 1.9 * r, r / 0.80)).x + 0.33 * texture(gas_map, vec2(round_it * 31.0 + 6.0 * r, r / 0.27) + 0.4).y + 0.22 * texture(gas_map, vec2(round_it * 92.0 + 17.5 * r, r / 0.10) + 0.1).x;
		float clump = mix(mix(1.0, 0.35 + 1.3 * smoothstep(0.25, 0.75, texture(gas_map, vec2(round_it * 12.0 + drift * 0.0004, r / 0.17)).x), b.a), 0.10 + 1.7 * smoothstep(0.36, 0.68, clumps), under);
		float arcs = mix(1.0, smoothstep(0.34, 0.60, texture(gas_map, vec2(round_it * 4.0 + 0.3, r / 0.95)).x), 0.75 * smoothstep(2.9, 3.1, r) * smoothstep(6.2, 5.8, r)), thick = b.r * clump * arcs, covers = (1.0 - exp(-thick * 2.2)) * smoothstep(bands_from.y, bands_from.y - 0.4, r);
		vec2 far1 = glints(on_it, 0.034, 1.3 * thick, dot_r), far2 = glints(on_it * 1.13 + 3.7, 0.016, 1.6 * thick, dot_r); float glint = (far1.x * far1.y + 0.7 * far2.x * far2.y) * under;
		vec3 c = mix(dim, pale, b.g) * mix(vec3(1.0), green / 0.17, 0.55 * b.b);
		// the world's own shadow: does the line from here to the sun pass through the ball?
		vec3 w = vec3(q.x, 0.0, q.y); float to = -dot(w, sun), off = length(w + sun * to); float lit = to > 0.0 ? smoothstep(-0.05, 0.06, off / world_r - 1.0) : 1.0;
		// and the ball hides what lies behind it
		vec3 e = world - from; float mid = dot(e, d), past = sqrt(max(dot(e, e) - mid * mid, 0.0)), dot_wide = length(d_y - d) * mid; if (t > mid) covers *= smoothstep(-0.6 * dot_wide, 0.6 * dot_wide, past - world_r);
		far_ink = c * mix(vec3(0.010, 0.014, 0.016), sun_colour * day, lit) + pale * sun_colour * (glint_day * glint * lit); far_all = max(covers, 0.0);
	}
	// the sheet round the giants
	float to_sun = max(dot(normalize(d.xz), normalize(sun.xz)), 0.0), back = 1.0 + 1.2 * to_sun * to_sun * to_sun + glare * pow(to_sun, 14.0); // fine ice shines most when one looks towards the sun through it: a bright lane under the sun, which the giants' shadows cut into beams
	float t = (low - from.y) / d.y; vec3 p = from + d * t; vec2 q = p.xz - around.xz, u = normalize(q), along = vec2(-u.y, u.x); float r = length(q), s = atan(q.y, q.x) * length(around.xz) + drift * 0.004, px = length(d_y - d) * t;
	float gap = 9.0, edge = 9.0; for (int i = 0; i < 9; i++) { vec2 e = p.xz - giants[i].xy, w = ways[i].xy; vec2 o = vec2(dot(e, w), w.x * e.y - w.y * e.x); float k = length(o / giants[i].zw), near = (k - 1.0) * length(o) / max(k, 1e-3); edge = min(edge, near); // from its wall, kilometres
		vec2 a = vec2(dot(e, along), dot(e, u)); a.x = max(abs(a.x) - 0.9 * giants[i].z, 0.0) * 0.42; gap = min(gap, max(length(a) - 0.62 * (giants[i].z + giants[i].w) - 0.10, 0.0) + 0.6 * max(near - 1.2, 0.0)); }
	vec4 n1 = texture(gas_map, vec2(s / 31.0, r / 1.35)), n2 = texture(gas_map, vec2(s / 17.0 + 0.4, r / 0.37)), n3 = texture(gas_map, vec2(s / 9.0 + 0.7, r / 0.13));
	float lines = 0.40 * texture(gas_map, p.xz / 7.3 + 0.13).x + 0.25 * texture(gas_map, p.xz / 2.6 + 0.57).y + 0.20 * n1.x + 0.15 * n2.x, home = length(p.xz), reach = 6.0 + 9.0 * (texture(gas_map, vec2(s / 23.0 + 0.2, r / 2.9)).x - 0.5);
	float much = smoothstep(0.38, 0.66, lines) * smoothstep(reach + 2.5, reach - 1.5, home) * smoothstep(2.6 + 2.0 * (n1.y - 0.5), 1.0, edge); float torn = 0.35 * (n2.y - 0.5) + 0.2 * (n3.x - 0.5);
	float open = smoothstep(0.05, 0.42, min(gap, edge - 0.18) + torn), bank = open * exp(-pow(max(min(gap, edge) - 0.25, 0.0) / 0.45, 2.0)); much = 0.45 * much * open + 0.24 * bank * (0.4 + lines);
	vec2 on = vec2(s, r * 1.2), sunny = normalize(vec2(dot(sun.xz, along), dot(sun.xz, u))); float close = smoothstep(0.050, 0.020, px);
	vec2 g1 = stones(on + 1.3, 0.120, 0.10 + 0.85 * much, sunny), g2 = stones(on * 1.07 + 8.1, 0.055, 0.05 + 0.9 * much, sunny); float solid = max(g1.x, 0.9 * g2.x) * step(0.02, much), light_on = mix(g2.y, g1.y, step(0.9 * g2.x, g1.x));
	// it lies in ribbons of uneven breadth that run round the world like the ring itself, with nothing between them: a sheet without gaps was a floor, and the giants stood on it
	float across = r + 0.45 * sin(s * 0.17 + 0.6) + 0.20 * sin(s * 0.41 + r * 0.3 + 2.0), ribbon = sin(across * 0.83 + ribbon_at) + 0.65 * sin(across * 1.57 + 4.1 + ribbon_at) + 0.40 * sin(across * 3.10 + 0.7); ribbon = smoothstep(-0.25, 0.75, ribbon + ribbon_much + 0.35 * (lines - 0.5) + 0.5 * (n2.x - 0.5));
	much *= 0.12 + 0.88 * ribbon; float mist = mist_much * ribbon * smoothstep(3.4, 0.2, edge) * smoothstep(-0.05, 0.25, edge) * (0.55 + 0.9 * lines), covers = clamp(1.0 - exp(-much * 1.3), 0.0, 1.0); covers = mix(covers, max(covers * 0.14, solid * clamp(much * 4.0, 0.0, 1.0)), close); covers = max(covers, mist);
	vec3 c = mix(dim, pale, clamp(0.15 + 0.75 * lines, 0.0, 1.0)) * 0.8; c = mix(c, mix(c * 0.75, pale * (0.20 + 0.75 * light_on), solid), close);
	vec2 g = p.xz / KM; float shade = shade_on_gas(g + sun_dir.xz / sun_dir.y * (gas_y - p.y / KM));
	vec3 night = vec3(0.020, 0.025, 0.026), sun_on = sun_colour * sheet_day; vec3 fire = field_light(g).rgb * 0.8;
	vec3 v_dark = c * (night + fire), v_lit = c * (night + fire + sun_on * back); vec3 near_ink = sunny_one ? mix(v_dark, v_lit, shade) : v_dark;
	far_ink *= min(back, 2.4); // it lies far too deep for the giants' shadows: those fall on the sheet
	float all = covers + far_all * (1.0 - covers); COLOR = vec4((near_ink * covers + far_ink * far_all * (1.0 - covers)) / max(all, 1e-4), all);
}
