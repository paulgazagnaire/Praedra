// The ring of the pale giant, as one looks down on it (The Rings). It is flat: it lies 160 m under the river of stones, and north of it it sinks away towards the giant. Hundreds of bands (Rings.Bands), clumps drawn out along them,
// the gap of the shepherd moon with the waves the moon leaves in its shores, and the giant's shadow. Kilometres in here.
// Worked out once for every dot of the picture (SpaceDots), twice side by side: left in the shadow of the ships, right in the sun; w: how much it covers. rings_sheet.gdshader lays it on.
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);   // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot
uniform float half_wide = 960.0;              // dots across one of the two pictures
uniform sampler2D bands : repeat_disable, filter_linear_mipmap; // how much there is, how light it is, how warm, how clumped
uniform vec2 bands_from = vec2(44.0, 116.0);
uniform vec3 giant = vec3(0.0, -40.0, -80.0);  // its middle
uniform vec3 along = vec3(1.0, 0.0, 0.0);      // the way the river runs, eastward
uniform float low = -0.16;                     // the flat part's height
uniform vec3 falls = vec3(0.6, 0.3, 0.8);      // the way the giant's shadow falls over the ring, and the way across it
uniform vec3 beside = vec3(1.0, 0.0, 0.0);
uniform vec3 shadow = vec3(19.0, 89.6, 2.2);   // half as wide as it is at the giant, how long from the giant's middle, how soft its edge
uniform vec4 moon = vec4(5.6, 0.0, -0.3, 1.3);  // place and size
uniform vec3 pale = vec3(0.80, 0.625, 0.435);
uniform vec3 dim = vec3(0.150, 0.108, 0.122);
uniform vec3 shine = vec3(0.0030, 0.0046, 0.0090); // the giant's own light on the ring's dark part
uniform vec3 edge_shine = vec3(0.16, 0.13, 0.17); // and what comes through its air along the shadow's edge
uniform float gap = 90.2;                      // the moon's gap: its middle and half its width
uniform float gap_half = 0.55;
uniform vec4 fords = vec4(-3.15, 1.9, 1.12, 0.62); // where the river is open: two places along it, and half the width of each

float dice(vec2 c) { vec3 p = fract(vec3(c.xyx) * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
// from close by it is no sheet but single stones: one in every cell, or none; each has its sunny and its dark side. x how much of the spot it covers, y how light it is
vec2 stones(vec2 at, float size, float much, vec2 sunny) {
	vec2 u = at / size, c = floor(u); float a = dice(c), b = dice(c + 57.0), r = 0.10 + 0.34 * a * a * a; vec2 o = vec2(dice(c + 11.0), dice(c + 23.0)) * (1.0 - 2.4 * r) + 1.2 * r, e = u - c - o; float turn = b * 6.28; vec2 f = vec2(cos(turn) * e.x - sin(turn) * e.y, sin(turn) * e.x + cos(turn) * e.y) * vec2(0.84, 1.0 + 0.6 * dice(c + 5.0)); f += 0.12 * r * sin(e.yx / r * 5.0 + turn);
	return vec2(step(1.0 - clamp(much, 0.0, 0.85), dice(c + 91.0)) * smoothstep(r, r * 0.72, length(f)), (0.30 + 0.45 * b) * clamp(0.55 + 0.95 * dot(e / r, sunny), 0.12, 1.4) + 1.5 * step(0.985, b));
}

// how far along the line of sight d the sheet lies: flat under the field, sinking to the north: the farther of the two planes
float hits(vec3 from, vec3 d, vec3 n, float over) { float flat_part = (low - from.y) / d.y; return max(flat_part, over < 0.0 ? over / min(dot(d, n), -1e-4) : flat_part); }

float tuft(float v) { float c = floor(v), f = v - c; return mix(dice(vec2(c, 7.0)), dice(vec2(c + 1.0, 7.0)), f * f * (3.0 - 2.0 * f)); }

void fragment() {
	const float KM = 0.045; vec2 at_dot = FRAGCOORD.xy; bool sunny_one = at_dot.x > half_wide; if (sunny_one) at_dot.x -= half_wide;
	vec3 from = eye * KM, d = normalize(ray_0 + ray_x * at_dot.x + ray_y * at_dot.y), to = -normalize(giant), n = normalize(cross(along, to)); if (n.y < 0.0) n = -n;
	float over = dot(vec3(0.0, low, 0.0) - from, n), t0 = (low - from.y) / d.y, t = hits(from, d, n, over);
	vec3 p = from + d * t, q = p - giant; float r = length(q), x = dot(q, along), s = atan(x, dot(q, to)) * length(giant); // how far from the giant, how far along the river
	// how much farther from the giant the next dot to the right and the next one down lie. Asked for each dot by itself: dFdx knows it only for a block of four, and seen flat along the sheet its far edge became a staircase
	vec3 d_x = normalize(ray_0 + ray_x * (at_dot.x + 1.0) + ray_y * at_dot.y), d_y = normalize(ray_0 + ray_x * at_dot.x + ray_y * (at_dot.y + 1.0));
	float r_x = length(from + d_x * hits(from, d_x, n, over) - giant) - r, r_y = length(from + d_y * hits(from, d_y, n, over) - giant) - r, wide = abs(r_x) + abs(r_y);
	float away = dot(vec3(moon.x, 0.0, moon.z), along) - s; // behind the moon, or before it: it overtakes what lies outside, what lies inside overtakes it, and so its waves run both ways, over the field from whichever side it is seen
	float at = away / 1.15 + 0.35 * sin(away * 1.9), crest = floor(at), high = mix(0.35, 1.35, mix(dice(vec2(crest, 3.0)), dice(vec2(crest + 1.0, 3.0)), smoothstep(0.0, 1.0, at - crest)));
	float wave = 0.27 * high * exp(-pow(away / 3.6, 2.0)) * sin(at * 6.2832) * smoothstep(0.6, 1.9, abs(away)); // strong next to the moon, gone after a few kilometres, no crest like the other
	float shore = abs(r - gap + wave * sign(r - gap)) - gap_half + 0.10 * (texture(gas_map, vec2(s / 3.1, r / 0.37)).x - 0.5) + 0.05 * (texture(gas_map, vec2(s / 0.9 + 0.3, r / 0.13)).y - 0.5), open = smoothstep(-0.012, 0.03 + wide, shore);
	float slant = clamp(-dot(d, n), 0.12, 1.0), span = bands_from.y - bands_from.x, bent = r + wave * smoothstep(2.4, 0.4, abs(shore)) - bands_from.x;
	vec2 dx = vec2(r_x / span, 0.0), dy = vec2(r_y / span, 0.0); vec4 b = textureGrad(bands, vec2(bent / span, 0.5), dx, dy);
	if (wide > 0.12) { // far away many thin rings and the gaps between them fall into one dot: four looks into it, and what they cover is what counts, not how much lies there, or one thin ring fills the dot and the next one stays empty
		vec4 sum = vec4(0.0); float covers = 0.0;
		for (int i = 0; i < 4; i++) { vec4 one = textureGrad(bands, vec2((bent + (float(i) - 1.5) * 0.25 * wide) / span, 0.5), dx * 0.25, dy * 0.25); float c = 1.0 - exp(-one.r * 2.6 / slant); sum += one * c; covers += c; }
		vec4 far_off = sum / max(covers, 1e-4); far_off.r = -log(max(1.0 - 0.25 * covers, 1e-3)) * slant / 2.6; b = mix(b, far_off, smoothstep(0.12, 0.30, wide));
	}
	float run = s + drift * 0.006; // everything goes the same way round
	vec4 c1 = texture(gas_map, vec2(run / 23.0, r / 3.1)), c2 = texture(gas_map, vec2(run / 5.3 + 0.37, r / 0.83));
	float river = smoothstep(gap + 0.30, gap + 0.60, r) * smoothstep(93.7, 93.2, r), clump = mix(1.0, 0.25 + 1.5 * smoothstep(0.25, 0.75, 0.6 * c1.x + 0.4 * c2.x), b.a * (1.0 - river)), fine = 0.82 + 0.36 * c2.y;
	float thread = smoothstep(0.36, 0.66, 0.50 * texture(gas_map, vec2(run / 83.0, r / 0.93)).x + 0.30 * texture(gas_map, vec2(run / 47.0 + 0.4, r / 0.31)).x + 0.20 * texture(gas_map, vec2(run / 29.0 + 0.7, r / 0.12)).y); // the river: fine straight threads, kilometres long
	float south = smoothstep(93.3, 94.1, r), silk = 0.0; if (south > 0.0) silk = smoothstep(0.38, 0.64, 0.55 * texture(gas_map, vec2(run / 61.0, r / 0.47)).y + 0.45 * texture(gas_map, vec2(run / 37.0 + 0.2, r / 0.14)).x); // south of the river the sheet is thin: fine silk, not broad smears
	float in_it = max(r + wave * smoothstep(3.2, 0.3, abs(shore)) - 90.75, 0.0); thread *= 0.72 + 0.42 * sin(30.0 * pow(in_it, 1.55)) * smoothstep(2.4, 0.4, in_it); // the moon's pull lays waves into it, closer and closer
	float gaps = smoothstep(0.020, 0.045, abs(in_it - 0.86)) * smoothstep(0.012, 0.034, abs(in_it - 1.42)) * smoothstep(0.030, 0.060, abs(in_it - 2.02)); // and three clean gaps
	// the two fords: nothing lies in them, and what drifted there lies piled up along their shores, so one sees them from above. The inner side runs ahead of the outer one, so the shores lean; every thread ends at another place, and to the south the fords close in a point
	float lean = 0.24 * (r - 92.2), ends = 0.62 * (texture(gas_map, vec2(0.31 + s * 0.02, r / 0.55)).x - 0.5) + 0.50 * (texture(gas_map, vec2(0.77 + s * 0.03, r / 0.17)).y - 0.5) + 0.75 * (texture(gas_map, vec2(0.21 + s * 0.012, r / 1.45)).y - 0.5) + 0.16 * (c2.x - 0.5);
	float runs_out = texture(gas_map, vec2(0.59 + s * 0.008, r / 0.36)).x; runs_out = 0.14 + 1.5 * smoothstep(0.40, 0.75, runs_out); // some threads break off, others run out over more than a kilometre: with one length for all the shore is a comb
	float ford = min(abs(s + lean - fords.x) - fords.z, abs(s + lean - fords.y) - fords.w) + ends + 1.5 * pow(max(r - 93.1, 0.0) / 1.7, 2.0);
	float gate = smoothstep(gap + 0.2, gap + 0.6, r) * smoothstep(95.6, 94.0, r), shut = smoothstep(-0.10, 1.0, ford / runs_out); shut = mix(shut, shut * shut, 0.5); float bank = river * shut * exp(-pow(max(ford, 0.0) / 0.50, 2.0));
	open *= mix(1.0, shut, gate); thread = min(thread + 0.55 * bank * (0.5 + thread), 1.3);
	// where a hull flew the dust is open, and what it pushed aside lies beside its road; every thread is torn off at another place, as at the fords. North of the river the ring lies deeper, but to the eye a ship flies through it all the same: the road is where the line of sight passes the ships' own depth
	vec4 road = vec4(0.0); float flat_here = smoothstep(9.0, 6.0, abs(p.y)), beside_it = 0.0;
	if (flat_here > 0.0) {
		vec3 over_it = from + d * t0; vec2 here = over_it.xz / KM; road = field_dent(here);
		if (road.r + road.g + road.b > 0.0) {
			float s0 = dot(over_it, along), r0 = dot(over_it, vec3(along.z, 0.0, -along.x)), torn = texture(gas_map, vec2(0.77 + s0 * 0.05, r0 / 0.21)).y;
			if (road.b > 0.0) { // every hair of dust breaks off at a place of its own, most of them short, a few far out: with one smooth edge for all the road has saw teeth. The wider the road, the longer they are
				float hair = tuft(r0 / 0.034), lock = tuft(r0 / 0.17 + 9.4); hair = 1.7 * hair * hair * hair - 0.42 + 0.9 * (lock * lock - 0.333);
				road = field_dent(here + along.xz * road.b * (0.9 * (texture(gas_map, vec2(0.31 + s0 * 0.02, r0 / 0.55)).x - 0.5) + 0.4 * (torn - 0.5) + hair * (r0 > 0.0 ? 1.0 : -1.0)));
			}
			road.r = min(road.r, 1.0) * flat_here; road.g = min(road.g, 1.0) * flat_here; beside_it = road.g * smoothstep(0.0, 0.3, road.b);
			road.g *= 0.30 + 0.80 * smoothstep(0.34, 0.60, 0.55 * torn + 0.45 * texture(gas_map, vec2(0.13 + s0 / 2.9, r0 / 0.083)).x);
		}
	}
	float much = mix(b.r * clump, b.r * (0.10 + 1.20 * thread) * gaps, river) * open * smoothstep(moon.w * 1.15, moon.w * 1.9, length(p.xz - moon.xz));
	much *= mix(1.0, 0.30 + 1.80 * silk, south); float strand = mix(thread * gaps, 0.10 + 0.50 * silk, south);
	float lay = smoothstep(0.004, 0.05, much); road.g *= lay; beside_it *= lay; // where nothing lay nothing was pushed aside
	much = (much + 0.05 * road.g) * (1.0 + 1.1 * road.g) * (1.0 - 0.985 * road.r);
	float v_cover = 1.0 - exp(-much * 2.6 / slant);
	vec3 col = mix(dim, pale, clamp(b.g * fine + 0.25 * (clump - 1.0), 0.0, 1.0)) * mix(vec3(0.86, 0.87, 0.99), vec3(1.10, 0.99, 0.86), smoothstep(0.0, 0.8, b.b));
	col = mix(col, mix(dim, pale, 0.10 + 0.62 * thread) * 0.62, river);
	float rim = road.g * mix(1.0, 0.60, river); col = mix(col, mix(col, pale, 0.35) * mix(1.45, 1.26, smoothstep(0.25, 0.55, dot(col, vec3(0.3, 0.6, 0.1)))), rim); v_cover = mix(v_cover, sqrt(v_cover), 0.5 * rim); // a bright rim on both sides: without it the road is taken for the ship's shadow
	if (river > 0.0) { // and here and there a single lump of ice in them
		vec2 lump = stones(vec2(run * 0.62, r), 0.095, 0.20 * smoothstep(0.03, 0.14, b.r), normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q))))) * vec2(river * open * (1.0 - road.r), 1.0); v_cover = max(v_cover, lump.x); col = mix(col, pale * 0.80 * lump.y, lump.x);
	}
	float px = max(length(fwidth(p.xz)), 1e-5), grainy = max(river, 0.85 * south * smoothstep(3.0, 1.0, abs(p.y))) * open * smoothstep(0.050, 0.022, px); // kilometres in one dot of the picture
	if (grainy > 0.0) { // the threads are ice and stones by the million: grains one can just tell apart, close together where a thread is thick, and between them the sheet is thin
		vec2 on = vec2(run, r * 1.25), sunny = normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q)))); vec2 g1 = stones(on + 1.3, 0.052, (0.10 + 0.85 * strand) * mix(1.0, shut, gate), sunny), g2 = stones(on * 1.07 + 8.1, 0.030, (0.06 + 0.90 * strand) * mix(1.0, shut, gate), sunny); float solid = max(g1.x, g2.x * 0.9) * (1.0 - road.r), lightness = mix(g2.y, g1.y, step(g2.x * 0.9, g1.x));
		v_cover = mix(v_cover, max(v_cover * 0.66, solid * clamp(much * 5.0, 0.0, 1.0)), grainy); col = mix(col, mix(col * 0.80, pale * (0.22 + 0.62 * lightness), solid), grainy);
	}
	float inner = smoothstep(0.0, -0.2, r - gap) * smoothstep(3.0, 1.0, abs(p.y)) * smoothstep(0.060, 0.022, px);
	if (inner > 0.0) { // the bright shore on this side of the moon's gap is the thickest ice there is: a scree of stones, not sand; and crumbs of it hang out in the gap
		vec2 on = vec2(run, (r - gap) * 0.84) + 2.9, sunny = normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q)))); float crumbs = 0.55 * exp(min(shore, 0.0) / 0.075) * (1.0 - open);
		float line = 0.6 * texture(gas_map, vec2(run / 41.0, (bent + bands_from.x) / 0.21)).x + 0.4 * texture(gas_map, vec2(run / 23.0 + 0.6, (bent + bands_from.x) / 0.083)).y; col *= mix(1.0, 0.66 + 0.60 * smoothstep(0.34, 0.62, line), inner); // hairlines that bend with the moon's waves
		vec2 g1 = stones(on, 0.098, 0.50 * open + crumbs, sunny), g2 = stones(on * 1.09 + 6.7, 0.040, 0.85 * open + crumbs, sunny); float solid = max(g1.x, g2.x * 0.9) * (1.0 - road.r), lightness = mix(g2.y, g1.y, step(g2.x * 0.9, g1.x));
		col = mix(col, mix(col * mix(1.0, mix(0.70, 0.36 + 1.45 * lightness, solid), open), pale * (0.20 + 0.66 * lightness), solid * (1.0 - open)), inner); v_cover = max(v_cover, solid * inner * (1.0 - open));
	}
	float close = smoothstep(0.0090, 0.0035, px) * smoothstep(2.0, 0.5, abs(p.y));
	if (close > 0.0) {
		vec2 on = vec2(run, r), sunny = normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q)))); vec2 big = stones(on, 0.062, much * 0.50, sunny), small = stones(on + 3.7, 0.023, much * 1.1, sunny); float solid = max(big.x, small.x * 0.9) * (1.0 - road.r), lightness = mix(small.y, big.y, step(small.x * 0.9, big.x));
		v_cover = mix(v_cover, max(v_cover * 0.62, solid * clamp(much * 3.0, 0.0, 1.0)), close); col *= mix(1.0, mix(0.60, 1.55 * lightness, solid), close);
	}
	if (beside_it > 0.02) { // what was pushed aside: lumps with fresh sides
		vec2 heap = stones(vec2(run, r * 1.2) + 5.3, 0.050, 0.60 * beside_it, normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q))))) * vec2(smoothstep(0.050, 0.022, px), 1.0); col = mix(col, pale * 0.85, 0.22 * road.g); v_cover = max(v_cover, heap.x); col = mix(col, pale * (0.16 + 0.60 * heap.y), heap.x);
	}
	// the giant's shadow
	vec2 tongue = vec2(dot(q, beside), dot(q, falls)) / shadow.xy; float far = max(length(tongue), 1e-3), outside = tongue.y > 0.0 ? (far - 1.0) * far / length(tongue / shadow.xy) : 99.0; // kilometres past its edge
	float end = smoothstep(0.80, 1.0, tongue.y / far), soft = shadow.z * (1.0 + 1.4 * end); // at its far end it runs out over a longer way, and the brightest stripes come through first: else that end is the rim of a second, black planet
	vec3 sun = mix(vec3(0.016, 0.020, 0.030) * (1.0 + 6.0 * end * smoothstep(-9.0, -2.0, outside) * smoothstep(0.30, 0.60, dot(col, vec3(0.3, 0.6, 0.1)))), vec3(1.0), smoothstep(-soft * 1.2, soft * 0.8, outside));
	float glow = exp(-pow((outside - 0.5) / 0.9, 2.0)); // light that went through the giant's air: a pale seam
	vec3 light = sun_colour * 0.62;
	vec3 v_dark = col * (shine * 2.2 + light * 0.16 * sun), v_lit = col * (shine * 2.2 + light * sun) + col * edge_shine * glow;
	vec2 g = p.xz / KM; float near = smoothstep(1.2, 0.3, abs(p.y));
	vec3 fire = field_light(g).rgb * near; v_dark += col * fire * 0.8; v_lit += col * fire * 0.8;
	float shade = mix(1.0, shade_on_gas(g + sun_dir.xz / sun_dir.y * (gas_y - p.y / KM)), smoothstep(3.0, 0.2, abs(p.y)));
	COLOR = vec4(sunny_one ? mix(v_dark, v_lit, shade) : v_dark, clamp(v_cover, 0.0, 1.0));
}
