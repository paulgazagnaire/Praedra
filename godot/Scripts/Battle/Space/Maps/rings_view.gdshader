// Two things in one picture (The Rings). Far below: the ring round the pale giant, whole and round, with the giant's shadow across it. Up here, 160 m under the stones: the dust of the river they swim in, a stray thread of that ring,
// open at its two fords and torn by every hull that flies through. Kilometres in here.
// Worked out once for every dot of the picture (SpaceDots), twice side by side: left in the shadow of the ships, right in the sun; w: how much it covers. rings_sheet.gdshader lays it on.
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);   // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot
uniform float half_wide = 960.0;              // dots across one of the two pictures
uniform sampler2D bands : repeat_disable, filter_linear_mipmap; // the river: how much there is, how light it is, how warm
uniform vec2 bands_from = vec2(89.0, 96.0);
uniform vec3 giant = vec3(0.0, 0.0, -38.0);    // the middle that the river runs round, and what is added to the way from there: the bands, the moon's waves and the fords count from 90 kilometres on
uniform float inland = 54.0;
uniform sampler2D deep : repeat_disable, filter_linear_mipmap; // the ring round the giant itself, far below: how much there is, how light it is, how warm, how clumped
uniform vec2 deep_from = vec2(1.1, 4.6);       // in radii of the giant
uniform vec3 world = vec3(47.0, -76.0, -88.0); uniform float world_r = 30.0;
uniform float quiet = 1.0;
uniform float deep_day = 0.142;                // the ring lies far below the fight: darker and colder than the river, or the river and its two fords are lost on it
uniform vec3 along = vec3(1.0, 0.0, 0.0);      // the way the river runs, eastward
uniform float low = -0.16;                     // the river's height
uniform vec4 moon = vec4(5.6, 0.0, -0.3, 1.3);  // place and size
uniform vec3 pale = vec3(0.80, 0.625, 0.435);
uniform vec3 dim = vec3(0.150, 0.108, 0.122);
uniform vec3 shine = vec3(0.0030, 0.0046, 0.0090); // the giant's own light on the ring's dark part
const float SHORE = 90.75;                     // the river's near shore, the one the moon combs
uniform float grown = 1.0;                     // the wide field is so much larger
uniform vec4 fords = vec4(-3.15, 1.9, 1.12, 0.62); // where the river is open: two places along it, and half the width of each

float dice(vec2 c) { vec3 p = fract(vec3(c.xyx) * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
// from close by it is no sheet but single stones: one in every cell, or none; each has its sunny and its dark side. x how much of the spot it covers, y how light it is
vec2 stones(vec2 at, float size, float much, vec2 sunny) {
	vec2 u = at / size, c = floor(u); float a = dice(c), b = dice(c + 57.0), r = 0.10 + 0.34 * a * a * a; vec2 o = vec2(dice(c + 11.0), dice(c + 23.0)) * (1.0 - 2.4 * r) + 1.2 * r, e = u - c - o; float turn = b * 6.28; vec2 f = vec2(cos(turn) * e.x - sin(turn) * e.y, sin(turn) * e.x + cos(turn) * e.y) * vec2(0.84, 1.0 + 0.6 * dice(c + 5.0)); f += 0.12 * r * sin(e.yx / r * 5.0 + turn);
	return vec2(step(1.0 - clamp(much, 0.0, 0.85), dice(c + 91.0)) * smoothstep(r, r * 0.72, length(f)), (0.30 + 0.45 * b) * clamp(0.55 + 0.95 * dot(e / r, sunny), 0.12, 1.4) + 1.5 * step(0.985, b));
}

// one great piece in every cell, or none, never smaller than a dot of the picture. x how much of the spot, y how light it is
vec2 glints(vec2 at, float size, float much, float dot_wide) {
	vec2 u = at / size, c = floor(u); float a = dice(c), b = dice(c + 31.0), r = max(0.04 + 0.16 * a * a * a * a, 0.75 * dot_wide / size); vec2 e = u - c - (vec2(dice(c + 7.0), dice(c + 19.0)) * (1.0 - 2.2 * r) + 1.1 * r);
	return vec2(step(1.0 - clamp(much, 0.0, 0.9), dice(c + 71.0)) * smoothstep(r, 0.6 * r, length(e)), 0.25 + 0.9 * b * b * b + 1.6 * step(0.97, b));
}

float tuft(float v) { float c = floor(v), f = v - c; return mix(dice(vec2(c, 7.0)), dice(vec2(c + 1.0, 7.0)), f * f * (3.0 - 2.0 * f)); }

void fragment() {
	const float KM = 0.045; vec2 at_dot = FRAGCOORD.xy; bool sunny_one = at_dot.x > half_wide; if (sunny_one) at_dot.x -= half_wide;
	vec3 from = eye * KM, d = normalize(ray_0 + ray_x * at_dot.x + ray_y * at_dot.y), to = normalize(giant), n = vec3(0.0, 1.0, 0.0);
	// how much farther from the giant the next dot to the right and the next one down lie. Asked for each dot by itself: dFdx knows it only for a block of four, and seen flat along the sheet its far edge became a staircase
	vec3 d_x = normalize(ray_0 + ray_x * (at_dot.x + 1.0) + ray_y * at_dot.y), d_y = normalize(ray_0 + ray_x * at_dot.x + ray_y * (at_dot.y + 1.0)), sun_way = normalize(sun_dir);
	vec3 far_ink = vec3(0.0); far_ink = mix(far_ink, dot(far_ink, vec3(0.3, 0.6, 0.1)) * vec3(0.96, 0.99, 1.07), 1.5 - 1.5 * quiet); float far_all = 0.0;
	{ // the giant's own ring, far below: whole and round
		float t_far = (world.y - from.y) / d.y; vec2 w = from.xz + d.xz * t_far - world.xz; float r = length(w) / world_r;
		float r_x = length(from.xz + d_x.xz * ((world.y - from.y) / d_x.y) - world.xz) / world_r - r, r_y = length(from.xz + d_y.xz * ((world.y - from.y) / d_y.y) - world.xz) / world_r - r, span = deep_from.y - deep_from.x;
		vec4 b = textureGrad(deep, vec2((r - deep_from.x) / span, 0.5), vec2(r_x / span, 0.0), vec2(r_y / span, 0.0)); float round_it = atan(w.y, w.x) / 6.2832, s = round_it * 14.77; // once round the giant is 1.0: every pattern goes a whole number of times into it, or there is a cut where the circle closes
		float other_way = fract(round_it), turn_it = fwidth(other_way) < fwidth(round_it) - 0.5 ? other_way : round_it; // where the circle closes the angle leaps from one half to minus one half, and the picture card would take its coarsest map there: one flat line from the giant outward
		float under = smoothstep(2.02, 2.16, r) * smoothstep(2.70, 2.52, r), dot_r = length(d_y - d) * t_far / world_r; vec2 on_it = vec2(s + 2.2 * r, r); // under the fight it is no stripes but clumps the size of mountains that trail behind
		float clumps = 0.45 * texture(gas_map, vec2(turn_it * 10.0 + 1.5 * r, r / 0.80)).x + 0.33 * texture(gas_map, vec2(turn_it * 31.0 + 4.7 * r, r / 0.27) + 0.4).y + 0.22 * texture(gas_map, vec2(turn_it * 92.0 + 13.8 * r, r / 0.10) + 0.1).x;
		float clump = mix(1.0, 0.35 + 1.3 * smoothstep(0.25, 0.75, texture(gas_map, vec2(turn_it * 12.0 + drift * 0.0004, r / 0.17)).x), b.a); clump = mix(clump, 0.45 + 1.0 * smoothstep(0.30, 0.74, clumps), under); float thick = b.r * clump * (0.55 + 0.9 * texture(gas_map, vec2(turn_it * 3.0 + 0.2, r / 1.9)).y), covers = (1.0 - exp(-thick * 2.2)) * smoothstep(deep_from.y, deep_from.y - 0.4, r);
		vec3 c = mix(dim, pale, b.g) * mix(vec3(0.84, 0.92, 1.16), vec3(0.98, 0.98, 1.00), b.b);
		vec2 far1 = glints(on_it, 0.034, 1.3 * thick, dot_r), far2 = glints(on_it * 1.13 + 3.7, 0.016, 1.6 * thick, dot_r); float glint = (far1.x * far1.y + 0.7 * far2.x * far2.y) * max(under, 0.35);
		vec3 on = vec3(w.x, 0.0, w.y); float to_it = -dot(on, sun_way), off = length(on + sun_way * to_it), lit = to_it > 0.0 ? smoothstep(-0.05, 0.06, off / world_r - 1.0) : 1.0; // the giant's shadow: does the line from here to the sun pass through the ball?
		vec3 e = world - from; float mid = dot(e, d), past = sqrt(max(dot(e, e) - mid * mid, 0.0)), dot_wide = length(d_y - d) * mid; if (t_far > mid) covers *= smoothstep(-0.6 * dot_wide, 0.6 * dot_wide, past - world_r); // and the ball hides what lies behind it
		far_ink = c * mix(shine * 2.0, sun_colour * deep_day * quiet, lit) + pale * sun_colour * (0.45 * quiet * glint * lit); far_all = max(covers, 0.0);
	}
	vec3 p = from + d * ((low - from.y) / d.y), q = p - giant; q.y = 0.0; float r = length(q) + inland, x = dot(q, along), s = atan(x, -dot(q, to)) * length(giant); // how far from the giant, how far along the river
	float r_x = length((from + d_x * ((low - from.y) / d_x.y) - giant).xz) + inland - r, r_y = length((from + d_y * ((low - from.y) / d_y.y) - giant).xz) + inland - r;
	float away = dot(vec3(moon.x, 0.0, moon.z), along) - s; // behind the moon, or before it: it overtakes what lies outside, what lies inside overtakes it, and so its waves run both ways, over the field from whichever side it is seen
	float at = away / 1.15 + 0.35 * sin(away * 1.9), crest = floor(at), high = mix(0.35, 1.35, mix(dice(vec2(crest, 3.0)), dice(vec2(crest + 1.0, 3.0)), smoothstep(0.0, 1.0, at - crest)));
	float wave = 0.14 * high * exp(-pow(away / 3.6, 2.0)) * sin(at * 6.2832) * smoothstep(0.6, 1.9, abs(away)); // strong next to the moon, gone after a few kilometres, no crest like the other
	float slant = clamp(-dot(d, n), 0.12, 1.0), span = bands_from.y - bands_from.x, bent = r + wave * smoothstep(2.4, 0.4, r - SHORE) - bands_from.x;
	vec4 b = textureGrad(bands, vec2(bent / span, 0.5), vec2(r_x / span, 0.0), vec2(r_y / span, 0.0));
	float run = s + drift * 0.006; // everything goes the same way round
	vec4 c2 = texture(gas_map, vec2(run / 5.3 + 0.37, r / 0.83));
	float thread = smoothstep(0.36, 0.66, 0.50 * texture(gas_map, vec2(run / 83.0, r / 0.93)).x + 0.30 * texture(gas_map, vec2(run / 47.0 + 0.4, r / 0.31)).x + 0.20 * texture(gas_map, vec2(run / 29.0 + 0.7, r / 0.12)).y); // the river: fine straight threads, kilometres long
	float in_it = max(r + wave * smoothstep(3.2, 0.3, r - SHORE) - SHORE, 0.0); thread *= 0.72 + 0.42 * sin(30.0 * pow(in_it, 1.55)) * smoothstep(2.4, 0.4, in_it); // the moon's pull lays waves into it, closer and closer
	float gaps = smoothstep(0.020, 0.045, abs(in_it - 0.86)) * smoothstep(0.012, 0.034, abs(in_it - 1.42)) * smoothstep(0.030, 0.060, abs(in_it - 2.02)); // and three clean gaps
	// the two fords: nothing lies in them, and what drifted there lies piled up along their shores, so one sees them from above. The inner side runs ahead of the outer one, so the shores lean; every thread ends at another place, and to the south the fords close in a point
	float lean = 0.24 * (r - 92.2), ends = 0.62 * (texture(gas_map, vec2(0.31 + s * 0.02, r / 0.55)).x - 0.5) + 0.50 * (texture(gas_map, vec2(0.77 + s * 0.03, r / 0.17)).y - 0.5) + 0.75 * (texture(gas_map, vec2(0.21 + s * 0.012, r / 1.45)).y - 0.5) + 0.16 * (c2.x - 0.5); ends *= 2.2 * grown;
	float runs_out = texture(gas_map, vec2(0.59 + s * 0.008, r / 0.36)).x; runs_out = grown * (0.14 + 2.0 * smoothstep(0.40, 0.75, runs_out)); // some threads break off, others run out over more than a kilometre: with one length for all the shore is a comb
	float ford = min(abs(s + lean - fords.x) - fords.z, abs(s + lean - fords.y) - fords.w) + ends + 1.5 * pow(max(r - 93.1, 0.0) / 1.7, 2.0);
	float open = smoothstep(-0.10, 1.0, ford / runs_out); open = mix(open, open * open, 0.5); thread = min(thread + 0.55 * open * exp(-pow(max(ford, 0.0) / 0.50, 2.0)) * (0.5 + thread), 1.3);
	// where a hull flew the dust is open, and what it pushed aside lies beside its road; every thread is torn off at another place, as at the fords
	vec2 here = p.xz / KM; vec4 road = field_dent(here); float beside_it = 0.0;
	if (road.r + road.g + road.b > 0.0) {
		float s0 = dot(p, along), r0 = dot(p, vec3(along.z, 0.0, -along.x)), torn = texture(gas_map, vec2(0.77 + s0 * 0.05, r0 / 0.21)).y;
		if (road.b > 0.0) { // every hair of dust breaks off at a place of its own, most of them short, a few far out: with one smooth edge for all the road has saw teeth. The wider the road, the longer they are
			float hair = tuft(r0 / 0.034), lock = tuft(r0 / 0.17 + 9.4); hair = 1.7 * hair * hair * hair - 0.42 + 0.9 * (lock * lock - 0.333);
			road = field_dent(here + along.xz * road.b * (0.9 * (texture(gas_map, vec2(0.31 + s0 * 0.02, r0 / 0.55)).x - 0.5) + 0.4 * (torn - 0.5) + hair * (r0 > 0.0 ? 1.0 : -1.0)));
		}
		road.rg = min(road.rg, vec2(1.0)); beside_it = road.g * smoothstep(0.0, 0.3, road.b);
		road.g *= 0.30 + 0.80 * smoothstep(0.34, 0.60, 0.55 * torn + 0.45 * texture(gas_map, vec2(0.13 + s0 / 2.9, r0 / 0.083)).x);
	}
	float much = b.r * (0.10 + 1.20 * thread) * gaps * open * smoothstep(moon.w * 1.15, moon.w * 1.9, length(p.xz - moon.xz)), strand = thread * gaps;
	float half_as_wide = 0.35 + 1.25 * smoothstep(-0.2, 2.6, ford) + 0.9 * (texture(gas_map, vec2(run / 9.0, r / 3.3)).x - 0.5) + 0.5 * (texture(gas_map, vec2(run / 3.1 + 0.3, r / 0.9)).y - 0.5); much *= smoothstep(0.55, -0.25, abs(r - 92.0) - half_as_wide); // every bank is a spindle, drawn out towards its fords: cut straight across it is a rug // only the river itself lies up here: to both sides one looks down on the giant and its ring
	float lay = smoothstep(0.004, 0.05, much); road.g *= lay; beside_it *= lay; // where nothing lay nothing was pushed aside
	much = (much + 0.05 * road.g) * (1.0 + 1.1 * road.g) * (1.0 - 0.985 * road.r);
	float v_cover = 1.0 - exp(-much * 3.4 / slant);
	vec3 col = mix(dim, pale, 0.10 + 0.62 * thread) * 0.62;
	float rim = road.g * 0.60; col = mix(col, mix(col, pale, 0.35) * mix(1.45, 1.26, smoothstep(0.25, 0.55, dot(col, vec3(0.3, 0.6, 0.1)))), rim); v_cover = mix(v_cover, sqrt(v_cover), 0.5 * rim); // a bright rim on both sides: without it the road is taken for the ship's shadow
	{ // and here and there a single lump in it
		vec2 lump = stones(vec2(run * 0.62, r), 0.095, 0.20 * smoothstep(0.03, 0.14, b.r), normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q))))) * vec2(open * (1.0 - road.r) * lay, 1.0); v_cover = max(v_cover, lump.x); col = mix(col, pale * 0.80 * lump.y, lump.x);
	}
	float px = max(length(fwidth(p.xz)), 1e-5), grainy = open * smoothstep(0.050, 0.022, px); // kilometres in one dot of the picture
	if (grainy > 0.0) { // the threads are ice and stones by the million: grains one can just tell apart, close together where a thread is thick, and between them the sheet is thin
		vec2 on = vec2(run, r * 1.25), sunny = normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q)))); vec2 g1 = stones(on + 1.3, 0.052, (0.10 + 0.85 * strand) * open, sunny), g2 = stones(on * 1.07 + 8.1, 0.030, (0.06 + 0.90 * strand) * open, sunny); float solid = max(g1.x, g2.x * 0.9) * (1.0 - road.r), lightness = mix(g2.y, g1.y, step(g2.x * 0.9, g1.x));
		v_cover = mix(v_cover, max(v_cover * 0.66, solid * clamp(much * 5.0, 0.0, 1.0)), grainy); col = mix(col, mix(col * 0.80, pale * (0.22 + 0.62 * lightness), solid), grainy);
	}
	float close = smoothstep(0.0090, 0.0035, px);
	if (close > 0.0) {
		vec2 on = vec2(run, r), sunny = normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q)))); vec2 big = stones(on, 0.062, much * 0.50, sunny), small = stones(on + 3.7, 0.023, much * 1.1, sunny); float solid = max(big.x, small.x * 0.9) * (1.0 - road.r), lightness = mix(small.y, big.y, step(small.x * 0.9, big.x));
		v_cover = mix(v_cover, max(v_cover * 0.62, solid * clamp(much * 3.0, 0.0, 1.0)), close); col *= mix(1.0, mix(0.60, 1.55 * lightness, solid), close);
	}
	if (beside_it > 0.02) { // what was pushed aside: lumps with fresh sides
		vec2 heap = stones(vec2(run, r * 1.2) + 5.3, 0.050, 0.60 * beside_it, normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q))))) * vec2(smoothstep(0.050, 0.022, px), 1.0); col = mix(col, pale * 0.85, 0.22 * road.g); v_cover = max(v_cover, heap.x); col = mix(col, pale * (0.16 + 0.60 * heap.y), heap.x);
	}
	vec3 light = sun_colour * 0.78;
	vec3 v_dark = col * (shine * 2.2 + light * 0.16), v_lit = col * (shine * 2.2 + light);
	vec3 fire = field_light(here).rgb; v_dark += col * fire * 0.8; v_lit += col * fire * 0.8;
	float shade = shade_on_gas(here + sun_dir.xz / sun_dir.y * (gas_y - low / KM));
	vec3 near_ink = sunny_one ? mix(v_dark, v_lit, shade) : v_dark; v_cover = clamp(v_cover, 0.0, 1.0); float all = v_cover + far_all * (1.0 - v_cover);
	COLOR = vec4((near_ink * v_cover + far_ink * far_all * (1.0 - v_cover)) / max(all, 1e-4), all);
}
