// The ring one fights in (RingGround): the ground of The Rings, The Ice Ring and The Dust Ring. One flat ring close below the ships, as wide as the eye reaches, and its planet stands in the middle of it, in the same plane.
// The planet's shadow lies across it, straight through the fight. Kilometres in here. Needs space_common, space_gas_colour (gas_map, drift).
uniform vec3 rg_along = vec3(1.0, 0.0, 0.0);   // the way the ring runs under the field, level
uniform vec3 rg_to = vec3(0.0, 0.0, -1.0);     // the way to its planet, level
uniform float rg_low = -0.25;                  // its height: so far under the ships
uniform float rg_far = 70.0;                   // from the planet's middle to the middle of the field, along the ring
uniform vec4 rg_world = vec4(0.0, -0.25, -26.0, 7.6); // the planet's middle and the radius of its ball
uniform vec3 rg_shade = vec3(0.45, 0.6, 12.0);  // the shadow: how far its axis is turned from the line between the planet and the field (radians), how soft its edge is, half its breadth
uniform sampler2D rg_bands : repeat_disable, filter_linear_mipmap; // from the planet outward: how much there is, how light it is, how warm, how clumped (RingGround.Bands)
uniform vec2 rg_from = vec2(17.0, 110.0); uniform float rg_rim = 12.0; // from its inner to its outer edge, and over how many kilometres it thins out there
uniform vec3 rg_pale = vec3(0.76, 0.665, 0.545);
uniform vec3 rg_dim = vec3(0.114, 0.098, 0.090);
uniform vec3 rg_night = vec3(0.0085, 0.0098, 0.0138); // what light still reaches the ring in the planet's shadow
uniform float rg_day = 0.58;
uniform vec2 rg_quiet = vec2(6.0, 18.0);        // from the middle of the field in kilometres: so far it stays as quiet as rg_calm, and from there on it is as light as the sun makes it
uniform float rg_calm = 0.62;                   // how light the ring is right under the fight: it must never be lighter than the ships
uniform vec4 rg_blocks[16]; uniform int rg_block_n = 0; // the largest stones: where they stand (along the ring, outward), half as broad across it, half as long along it. Each sweeps a lane of its own
uniform vec4 rg_feet[16];                       // where such a stone goes through the ring: half the length and half the breadth of the ellipse it fills there, and the way that lies
uniform vec4 rg_lane = vec4(1.25, 6.0, 1.5, 1.0); uniform float rg_goes = -1.0; // how broad the lane is beside it, how long on its long and on its short side (halves of its breadth), how far the streams give way to it; which way the ring goes round
uniform vec3 rg_depth = vec3(0.0036, 0.0038, 0.0074); // what one sees through a gap under the fight: the place's own dark sky
uniform vec3 rg_cold = vec3(0.80, 0.90, 1.08); uniform vec3 rg_warm = vec3(1.07, 1.0, 0.89); // the ring's two stuffs, laid over its light and its dark
uniform vec2 rg_stony = vec2(1.0, 1.0);         // how many single stones one sees close under the ships, and how much it glitters far off: a ring of dust has little of either

uniform vec3 rg_split = vec3(1.0, 1.0, 1.0);    // how long and narrow the single stones are; how light the sheet between them is close up; how light they are: in ice they are white splinters on dark water
uniform sampler2D rg_grain : repeat_enable, filter_linear_mipmap_anisotropic; uniform float rg_grainy = 0.0; // what it is made of close up (RingGrain), and whether this place has such a picture
uniform float rg_hair = 1.0;                    // how much of it lies in fine threads
uniform float rg_dust = 0.0;                    // a ring of dust (The Dust Ring): as finely drawn as the others, and close below blown into threads with the dark between them (0 to 1)
uniform sampler2D rg_noise : repeat_enable, filter_linear_mipmap; // SpaceLook.Noise, for those threads
uniform vec3 rg_glow = vec3(0.0);              // dust glows once more just before the dark, where the sun comes to it through the planet's air

uniform float rg_swing = 0.0;                   // 1: near the field its streams swing in and out with the banks that lie in them
float rg_swings(vec2 a) { return (0.26 * sin(a.x * 0.50 + a.y * 0.42 + 0.6) + 0.11 * sin(a.x * 1.13 - a.y * 0.70 + 2.1)) * smoothstep(5.2, 3.6, abs(a.y)) * smoothstep(11.0, 5.5, abs(a.x)); } // DustRing.Swing, dying away outside the field
uniform float rg_lines = 0.0;                   // how strong the fine lines are that run on to the far edge (0: none)
vec2 rg_fold(vec2 u) { return 1.0 - abs(1.0 - mod(u, 2.0)); } // the gas picture does not tile: laid back and forth it has no seam

float rg_dice(vec2 c) { vec3 p = fract(vec3(c.xyx) * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
// far off the ring's own streams are finer than a dot and run into broad flat stripes, and with them its size is lost. So lines go on to its far edge, always two to four dots wide: the farther off, the more kilometres one of them holds. x light, y warm, each from 0 to 1
float rg_row(float r, float each, float k) { float x = r / each, i = floor(x), f = x - i; return mix(rg_dice(vec2(i, k)), rg_dice(vec2(i + 1.0, k)), f * f * (3.0 - 2.0 * f)); }
vec2 rg_far_lines(float r, float dot_off) {
	float size = log2(max(dot_off, 1e-3) * 1.15), n = floor(size), f = size - n, a = exp2(n + 1.0); // from one width to the next without a jump
	float mid = rg_row(r, 2.0 * a, n + 41.0); return vec2(0.62 * mix(rg_row(r, a, n + 40.0), mid, f) + 0.38 * mix(mid, rg_row(r, 4.0 * a, n + 42.0), f), mix(rg_row(r, 2.0 * a, n + 71.0), rg_row(r, 4.0 * a, n + 72.0), f));
}
// how far along the line of sight d the ring lies; y: 0 just below its horizon, where one dot holds all of it that is left
vec2 rg_hits(vec3 from, vec3 d) { return vec2(clamp((rg_low - from.y) / min(d.y, -1e-4), 0.0, 4000.0), smoothstep(-0.0004, -0.0016, d.y)); }
// a place on it from the planet's middle: x along the ring, y outward to the field
vec2 rg_laid(vec3 p) { return vec2(dot(p, rg_along), rg_far - dot(p, rg_to)); }
// how far along the ring from the field such a place lies
float rg_run(vec2 l) { return atan(l.x, l.y) * rg_far; }
// how much sun gets past the planet to a place on the ring (laid flat). The shadow is as wide as the planet and hardly narrower out here
float rg_sun_over(vec2 l, float least) { vec2 axis = vec2(sin(rg_shade.x), cos(rg_shade.x)); float out_ = dot(l, axis), aside = l.x * axis.y - l.y * axis.x, soft = max(rg_shade.y * (0.20 + 0.010 * out_), least); return mix(1.0, smoothstep(-soft, soft, abs(aside) - rg_shade.z), smoothstep(-0.3, 0.3, out_ / rg_shade.z)); }
float rg_sun(vec2 l) { return rg_sun_over(l, 0.0); }

// single stones: one in every cell or none, each with a sunny side, a dark one and a long shadow. x how much of the spot it covers, y how light it is, z how dark its shadow
vec3 rg_stones(vec2 at, float size, float much, vec2 sunny, float least, float dot_wide) {
	vec2 u = at / size, c = floor(u); float a = rg_dice(c), b = rg_dice(c + 57.0), r = max(least + 0.22 * a * a, 0.6 * dot_wide / size); vec2 o = vec2(0.5) + (vec2(rg_dice(c + 11.0), rg_dice(c + 23.0)) - 0.5) * (0.96 - 2.0 * r), e = u - c - o;
	float there = step(1.0 - clamp(much, 0.0, 0.95), rg_dice(c + 91.0)), turn = b * 6.28; vec2 f = vec2(cos(turn) * e.x - sin(turn) * e.y, sin(turn) * e.x + cos(turn) * e.y) * vec2(0.82 / sqrt(rg_split.x), (1.0 + 0.6 * a) * rg_split.x); f += 0.13 * r * sin(e.yx / r * 4.0 + turn);
	float behind = -dot(e, sunny), beside = abs(e.x * sunny.y - e.y * sunny.x);
	return vec3(there * smoothstep(r, 0.72 * r, length(f)), (0.28 + 0.42 * b) * clamp(0.62 + 1.15 * dot(e / r, sunny), 0.08, 1.6) + 0.5 * step(0.97, b), there * smoothstep(0.0, r, behind) * smoothstep(r * 3.6, r * 1.4, behind) * smoothstep(r, 0.5 * r, beside));
}

// the glitter of it: one great piece in every cell or none, never smaller than a dot of the picture. x how much of the spot, y how light it is
vec2 rg_glints(vec2 at, float size, float much, float dot_wide) {
	vec2 u = at / size, c = floor(u); float a = rg_dice(c), b = rg_dice(c + 31.0), r = max(0.012 + 0.045 * a * a * a, 0.70 * dot_wide / size); vec2 e = u - c - (vec2(rg_dice(c + 7.0), rg_dice(c + 19.0)) * (1.0 - 2.2 * r) + 1.1 * r);
	return vec2(step(1.0 - clamp(much, 0.0, 0.9), rg_dice(c + 71.0)) * smoothstep(r, 0.6 * r, length(e)), 0.25 + 0.9 * b * b * b + 1.6 * step(0.97, b));
}

// The torn edge of a gap (rg_torn): moonlets pull its stuff up into peaks, and the low sun lays their shadows over the ring as long thin spikes. at: along the edge, away: from the edge, both in kilometres. How much of a spot such a spike covers
uniform vec4 rg_torn = vec4(0.0, 3.0, 0.9, 1.0); // from the planet's middle to the edge (0: none), the longest shadow, how far the peaks stand up over the gap as one sees them, how wide a piece of the edge is that has one peak
float rg_spikes(float at, float away, float size, float long_, float px) {
	float u = at / size, c = floor(u), a = rg_dice(vec2(c, 3.0)), b = rg_dice(vec2(c, 17.0)), len = long_ * (0.16 + 0.84 * b * b), w = size * (0.12 + 0.20 * a) * (1.0 - away / len), e = abs(u - c - 0.5 - 0.36 * (rg_dice(vec2(c, 41.0)) - 0.5)) * size;
	return step(0.0, away) * step(away, len) * smoothstep(w + 0.6 * px, w - 0.6 * px, e) * smoothstep(0.0, px, w);
}

// what one sees of the ring in one dot: its light, and how much it covers. shaded: the same place in the shadow of a rock or a ship (the sheet that lays it on has the light's own shadows and mixes both)
void ring_ground(vec3 from, vec3 d, vec3 d_x, vec3 d_y, bool shaded, out vec3 ink, out float covers) {
	vec2 hit = rg_hits(from, d); vec3 p = from + d * hit.x; vec2 l = rg_laid(p), l_x = rg_laid(from + d_x * rg_hits(from, d_x).x) - l, l_y = rg_laid(from + d_y * rg_hits(from, d_y).x) - l;
	float r = length(l), off = r - rg_far, run = rg_run(l); vec2 out_way = l / r, on_way = vec2(out_way.y, -out_way.x);
	vec2 a_x = vec2(dot(l_x, on_way) * rg_far / r, dot(l_x, out_way)), a_y = vec2(dot(l_y, on_way) * rg_far / r, dot(l_y, out_way)); float dot_run = max(abs(a_x.x), abs(a_y.x)), dot_off = max(abs(a_x.y), abs(a_y.y)); // how much of the ring lies in one dot
	float slant = clamp(-d.y, 0.02, 1.0); run += drift * 0.006;
	vec3 e = rg_world.xyz - from; float mid = dot(e, d), past = sqrt(max(dot(e, e) - mid * mid, 0.0)), wide = length(d_y - d) * mid; bool on_ball = mid > 0.0 && past < rg_world.w * 1.07;
	float round_it = rg_run(l);
	float torn = 0.0; if (rg_dust < 1.0) torn = (0.34 * (textureGrad(gas_map, rg_fold(vec2(run / 9.1, off / 5.3)), vec2(a_x.x / 9.1, a_x.y / 5.3), vec2(a_y.x / 9.1, a_y.y / 5.3)).y - 0.5) + 0.20 * (textureGrad(gas_map, rg_fold(vec2(run / 2.7 + 0.3, off / 2.1)), vec2(a_x.x / 2.7, a_x.y / 2.1), vec2(a_y.x / 2.7, a_y.y / 2.1)).x - 0.5) + 0.05 * (textureGrad(gas_map, rg_fold(vec2(run / 0.9 + 0.7, off / 0.8)), vec2(a_x.x / 0.9, a_x.y / 0.8), vec2(a_y.x / 0.9, a_y.y / 0.8)).y - 0.5)) * (1.0 - rg_dust); // no gap has a shore as straight as a ruler
	// What a great stone does to the ring it lies in: it sweeps a lane, and the lane closes behind it. Nearer to the planet everything runs faster than the stone does, farther out slower: so on the inner side the lane reaches ahead of it and on the outer side it trails behind,
	// as from the two blades of a propeller. Next to it the shores stand in waves. What it has swept lies on it: a skirt of dust round its waist, and rubble that clings to it and comes off along the ring
	float lane = 1.0, heaped = 0.0, worn = 0.0, clings = 0.0;
	for (int i = 0; i < rg_block_n; i++) {
		vec4 k = rg_blocks[i], f = rg_feet[i]; vec2 at_it = vec2((round_it - k.x) * r / rg_far, off - k.y); float z = k.z, side = abs(at_it.y); if (side > 5.0 * z || abs(at_it.x) > k.w + 3.2 * rg_lane.y * z) continue;
		float ahead = at_it.x * rg_goes, blade = smoothstep(-0.9, 0.9, -sign(ahead) * at_it.y / z), past_it = max(abs(at_it.x) - 0.6 * k.w, 0.0) / z, long_ = mix(rg_lane.z, rg_lane.y, blade), shut = max(1.0 - past_it * past_it / (long_ * long_), 0.0);
		float w = z * (rg_lane.x * shut * shut + 0.16 * sin(past_it * 3.3 + 1.2) * exp(-0.45 * past_it) * smoothstep(0.0, 0.5, past_it) * blade), there = side - w, own = min(z, 1.0);
		float push = rg_lane.w * min(w * exp(-max(there, 0.0) / (1.3 * z)), side); off -= sign(at_it.y) * push; lane = min(lane, smoothstep(-0.10 * own, 0.24 * own, there + 0.55 * torn * own + 0.6 * z * smoothstep(0.35, 0.0, shut)));
		heaped = max(heaped, exp(-pow(max(there, 0.0) / (0.35 * z), 2.0)) * smoothstep(0.0, 0.5, shut));
		if (f.x > 0.0) { // how far from the foot of the stone, in halves of its breadth
			vec2 q = vec2(dot(at_it, f.zw), dot(at_it, vec2(-f.w, f.z))) / f.xy; float out_of = (length(q) - 1.0) * f.y / z, tail = exp(-pow(at_it.y / (0.30 * z), 2.0)) * smoothstep(3.4, 0.9, past_it); // along the ring what it loses is drawn out thin
			worn = max(worn, smoothstep(0.10, 0.07, out_of)); clings = max(clings, max(smoothstep(0.42, 0.08, out_of), 0.70 * tail));
		}
	}
	float wander = 0.22 * (textureGrad(gas_map, rg_fold(vec2(run / 47.0, off / 11.0)), vec2(a_x.x / 47.0, a_x.y / 11.0), vec2(a_y.x / 47.0, a_y.y / 11.0)).x - 0.5), span = rg_from.y - rg_from.x; if (rg_swing > 0.0) wander -= rg_swing * rg_swings(vec2(round_it, off));
	lane = mix(1.0, lane, 1.0 - 0.45 * rg_dust); // dust drifts back into a lane as soon as it is swept
	float even = mix(1.0, mix(1.35, 3.4, smoothstep(0.08, 0.60, dot_off)), rg_grainy) * mix(1.0, 2.2, rg_lines * smoothstep(0.10, 0.45, dot_off)) * mix(1.0, 3.0, rg_dust * (1.0 - rg_grainy) * smoothstep(0.015, 0.030, dot_off)); /* dust shows its finest lines only close up: from far they would be planed wood */ vec4 b = textureGrad(rg_bands, vec2((rg_far + off + wander - rg_from.x) / span, 0.5), vec2(a_x.y * even / span, 0.0), vec2(a_y.y * even / span, 0.0)); // a line narrower than two dots would be a row of dashes
	// its shores are torn, its fine lines are not: so the shore comes from the ring as one sees it half blind, where no line is left
	vec2 blind = vec2(max(0.25, dot_off) / span, 0.0); float plain = textureGrad(rg_bands, vec2((rg_far + off + wander - rg_from.x) / span, 0.5), blind, vec2(0.0)).r, body = rg_dust < 1.0 ? textureGrad(rg_bands, vec2((rg_far + off + wander + torn - rg_from.x) / span, 0.5), blind, vec2(0.0)).r : plain;
	b.r = max(b.r * clamp(body / max(plain, 0.05), 0.0, 1.0), body * smoothstep(0.30, 0.05, plain)) * lane; body *= lane;
	if (clings > 0.0) { // loose rubble, thinner and thinner until only single pieces are left; the skirt lies close and is as pale as fresh dust
		vec2 lump = vec2(run, r - rg_far); float rubble = 0.6 * textureGrad(rg_noise, lump / 2.3, a_x / 2.3, a_y / 2.3).r + 0.4 * textureGrad(rg_noise, lump / 0.7 + 0.3, a_x / 0.7, a_y / 0.7).r; rubble = 0.55 * clings * clings * smoothstep(0.25, 0.70, rubble + 0.25 * clings); b.r = max(b.r, max(0.85 * rubble, worn)); body = max(body, max(0.85 * rubble, worn)); b.g = mix(b.g, 0.62, max(rubble, worn)); b.a *= 1.0 - max(rubble, worn);
	}
	// along the ring it is not the same everywhere: long banks, and in them clumps that trail behind; the finer ones only close by. Where a dot holds more than a clump is wide it fades into its middle by itself (the coarser maps)
	#define RG_THREAD(L, W, S, C) textureGrad(gas_map, rg_fold(vec2(run / L + S + 0.35 * (off + wander) / L, (off + wander) / W + S * 3.7)), vec2(a_x.x / L, a_x.y / W), vec2(a_y.x / L, a_y.y / W)).C
	float t1 = 0.5, t2 = RG_THREAD(29.0, 0.43, 0.41, y), t3 = 0.5; if (rg_dust < 1.0) { t1 = RG_THREAD(61.0, 5.3, 0.13, x); t3 = RG_THREAD(17.0, 0.15, 0.77, x); } // a ring of dust has threads of its own, below
	t2 = mix(0.5, t2, rg_hair); t3 = mix(0.5, t3, rg_hair); float thread = 0.34 * t1 + 0.34 * t2 + 0.32 * t3, open = smoothstep(0.34, 0.62, thread);
	float much = b.r * mix(1.0, 0.45 + 0.95 * open, b.a), light_ = clamp(b.g + 0.50 * (thread - 0.5) + 0.30 * heaped, 0.0, 1.0);
	if (rg_dust > 0.0) {
		#define RG_BLOWN(L, W, S) textureGrad(rg_noise, vec2(run / L + S, (off + wander) / W), vec2(a_x.x / L, a_x.y / W), vec2(a_y.x / L, a_y.y / W)).r
		float blown = 0.30 * RG_BLOWN(31.0, 3.4, 0.0) + 0.42 * RG_BLOWN(15.0, 1.15, 0.37) + 0.28 * RG_BLOWN(6.0, 0.42, 0.71) + 0.16 * (RG_BLOWN(3.4, 0.17, 0.19) - 0.5) + 0.10 * (RG_BLOWN(1.1, 0.07, 0.53) - 0.5), loose = rg_dust * (0.22 * smoothstep(-9.0, -3.0, off) + 0.30 * smoothstep(0.0, 7.0, off)); blown = smoothstep(0.26, 0.80, blown);
		much = b.r * mix(1.0, 0.15 + 1.5 * blown, loose); light_ = clamp(b.g * mix(1.0, 0.30 + 1.25 * blown, loose), 0.0, 1.0);
	}
	if (rg_lines > 0.0 && dot_off > 0.05) { float far_off = rg_lines * smoothstep(0.05, 0.30, dot_off); vec2 row = rg_far_lines(r, dot_off); light_ = clamp(mix(light_, 0.5 + 0.7 * (light_ - 0.5), far_off) + far_off * mix(0.85, 0.50, smoothstep(0.8, 5.0, dot_off)) * (smoothstep(0.12, 0.88, row.x) - 0.56), 0.02, 1.0); b.b = mix(b.b, 0.5 + 0.45 * (b.b - 0.5) + 0.40 * (row.y - 0.5), far_off); }
	float inside = smoothstep(rg_from.x, rg_from.x + 0.03 * rg_from.x, r); float hazy = rg_grainy * 0.97 * max(smoothstep(mix(0.30, 0.10, rg_lines), mix(1.50, 0.50, rg_lines), dot_off), smoothstep(20.0, 90.0, hit.x)); much = max(much, -log(1.0 - hazy) * max(slant, 0.10) / 6.0) * inside; /* so much of it that it covers just that share of a dot: a gap fades with distance and has no blunt end */ // far off no gap is wider than a dot or two: haze in it, not a row of black dashes
	vec2 sun_on = vec2(-sin(rg_shade.x), -cos(rg_shade.x)), sunny = normalize(vec2(dot(sun_on, on_way), dot(sun_on, out_way)) + vec2(-0.55 * sign(rg_shade.x), 0.0)); // along the ring, outward: where its sun stands
	vec3 col = mix(rg_dim, rg_pale, light_) * mix(rg_cold, rg_warm, smoothstep(0.25, 0.75, b.b + 0.7 * (t2 - 0.5))); covers = 1.0 - exp(-much * 6.0 / max(slant, 0.10)); col = mix(col, mix(rg_depth, col, clamp(max(1.25 * much, rg_grainy * (0.40 * smoothstep(0.30, 1.50, dot_off) + 0.40 * smoothstep(1.0, 4.0, dot_off))), 0.0, 1.0)), smoothstep(0.06, 0.40, dot_off)); // far off a dot holds gap and stream at once: it is as dark as there is gap in it, else every gap is a black staircase
	// Close up it is no sheet but ice and stones by the million: from hills to boulders, each size as long as one can tell it apart, close together where a strand is thick; between them one looks down into the dark of the ring. From far they run into one another and are its bands
	float px = max(dot_run, dot_off), dark = 0.0; vec2 at = vec2(run, r - rg_far);
	if (rg_grainy > 0.0) { // what lies in the ring is never longer than a tenth of a Writ: from far it is a shimmer, close by single pieces, and where a stream ends they thin out, single ones, nothing. No edge is cut
		#define RG_CLUMP(L, W, S, C) textureGrad(gas_map, rg_fold(vec2(run / L + S - sign(rg_shade.x) * 0.9 * off / L, off / W + S * 2.3)), vec2(max(dot_run, 0.03) / L, 0.0), vec2(0.0, max(dot_off, 0.03) / W)).C
		float clump = 0.55 * RG_CLUMP(5.3, 1.9, 0.29, y) + 0.45 * RG_CLUMP(1.9, 0.83, 0.61, x); clump = smoothstep(0.30, 0.70, clump); // its own weight draws it together, aslant, for a while
		float near_ = smoothstep(0.075, 0.020, px), sees = smoothstep(0.034, 0.012, px); much *= mix(1.0, 0.58 + 0.62 * clump, near_ * (1.0 - worn));
		vec2 lies = vec2(-sign(rg_shade.x) * run, r - rg_far); float dense = clamp(0.86 * smoothstep(0.0, 0.75, much) + 0.30 * heaped, 0.0, 1.0), sheet = mix(covers, 0.85 * smoothstep(0.06, 0.60, much), near_), fine = 0.0, lie = 0.0, shade_ = 0.0;
		col = mix(rg_dim, rg_pale, light_) * mix(rg_cold, rg_warm, smoothstep(0.25, 0.75, b.b + 0.7 * (t2 - 0.5))) * mix(1.0, 0.89 + 0.20 * clump, near_);
		if (sees > 0.0) for (int k = 0; k < 2; k++) {
			float L = k == 0 ? 0.23 : 0.37; vec2 c = k == 0 ? vec2(0.829, 0.559) : vec2(1.0, 0.0), w = vec2(-sign(rg_shade.x), 1.0); mat2 turn = mat2(vec2(c.x, c.y), vec2(-c.y, c.x));
			vec4 g = textureGrad(rg_grain, turn * lies / L, 0.6 * turn * (a_x * w) / L, 0.6 * turn * (a_y * w) / L); float soft = mix(0.04, 0.16, smoothstep(0.8, 20.0, px * 1024.0 / L)), there = g.r * smoothstep(-soft, soft, dense * (k == 0 ? 0.90 : 0.50) - g.a);
			lie = mix(lie * (1.0 - 0.7 * g.b * dense), 0.10 + 2.0 * g.g * g.g * (k == 0 ? 1.0 : 1.25), there); fine = max(fine, there); shade_ = max(shade_, g.b * dense);
		}
		col = mix(col, mix(col * (0.60 - 0.40 * shade_) * sheet, col * lie, fine) / max(max(sheet, fine), 1e-3), sees); covers = mix(covers, max(sheet, fine), near_);
	}
	else if (px < 0.045) {
		float strand = 0.5 * RG_THREAD(9.0, 0.105, 0.53, x) + 0.5 * RG_THREAD(4.1, 0.041, 0.17, y); strand = smoothstep(0.30, 0.64, strand) * smoothstep(0.0, 0.40, much); float shore = smoothstep(0.30, 0.15, much) * smoothstep(0.0, 0.10, much), floor_ = smoothstep(0.35, 0.75, b.r);
		covers *= mix(mix(1.0, mix(smoothstep(0.36, 0.56 + 0.16 * (1.0 - light_), strand + 0.05 * floor_ + 0.5 * heaped), mix(0.42 + 0.45 * strand, 1.0, floor_), on_ball ? smoothstep(-5.5, -8.0, off) : 0.0), smoothstep(0.045, 0.022, px)) * mix(1.0, smoothstep(0.13, 0.24, body + 0.12 * (strand - 0.5)), smoothstep(0.024, 0.012, px)), 1.0, rg_dust); // true holes, but none through which the planet would shine; close up a shore is no soft edge: the sheet stops, and single stones lie beyond it. Dust has neither
		col *= mix(1.0, rg_split.y, smoothstep(0.040, 0.016, px));
		for (int k = 0; k < 5; k++) {
			float size = k == 0 ? 0.43 : k == 1 ? 0.17 : k == 2 ? 0.074 : k == 3 ? 0.033 : 0.015, sees = smoothstep(0.26 * size, 0.10 * size, px); if (sees <= 0.0) break;
			vec3 s = rg_stones(at * (1.0 + 0.07 * float(k)) + float(k) * 5.3, size, (k == 0 ? 0.05 : k == 1 ? 0.16 : k == 2 ? 0.45 : 0.75) * rg_stony.x * max((0.25 + 0.75 * strand) * smoothstep(0.0, 0.30, much), k > 1 ? 0.55 * shore : 0.0), sunny, k == 0 ? 0.07 : k == 1 ? 0.12 : 0.20, 0.5 * px) * sees;
			dark = max(dark * (1.0 - s.x), s.z * 0.55); covers = mix(covers, 1.0, s.x); col = mix(col, mix(rg_dim, rg_pale, 0.35 + 0.65 * light_) * rg_split.z * (0.12 + 1.75 * s.y / sees), s.x);
		}
	}
	float glint = 0.0; if (rg_stony.y > 0.0) { vec2 g1 = rg_glints(at, 0.61, 1.2 * much, px), g2 = rg_glints(at * 1.13 + 3.7, 0.23, 1.4 * much, px); glint = (g1.x * g1.y + 0.7 * g2.x * g2.y) * smoothstep(0.11, 0.035, px); if (rg_grainy > 0.0) { vec2 g3 = rg_glints(at * 1.31 + 9.1, 0.097, 0.9 * much, 0.8 * px); glint = max(glint, 0.55 * g3.x * g3.y * smoothstep(0.045, 0.018, px)); } }
	vec2 athwart = vec2(cos(rg_shade.x), -sin(rg_shade.x)); float sun = rg_sun_over(l, 1.2 * min(max(abs(dot(l_x, athwart)), abs(dot(l_y, athwart))), 12.0)) * (shaded ? 0.22 : 1.0); // its edge is never narrower than a dot, or far off it climbs in steps
	if (rg_torn.x > 0.0) {
		float away = r - rg_torn.x + 0.10 * (textureGrad(gas_map, rg_fold(vec2(run / 7.0, 0.3)), vec2(a_x.x / 7.0, 0.0), vec2(a_y.x / 7.0, 0.0)).y - 0.5), base = run + away * tan(rg_shade.x + 0.35); // the shadows run aslant, as the sun stands
		float falls = max(rg_spikes(base, away, rg_torn.w, rg_torn.y, dot_run), 0.8 * rg_spikes(base + 5.7, away, 0.37 * rg_torn.w, 0.42 * rg_torn.y, dot_run)); dark = max(dark, falls);
		float stands = max(rg_spikes(run, -away, rg_torn.w, rg_torn.z, dot_run), rg_spikes(run + 5.7, -away, 0.37 * rg_torn.w, 0.42 * rg_torn.z, dot_run)), crest = smoothstep(0.16, 0.02, abs(away - 0.05)) * b.r;
		covers = max(covers, stands); col = mix(col, rg_pale * 0.20, stands); col = mix(col, rg_pale * 1.25, crest * (1.0 - dark));
	}
	float calm = mix(rg_calm, 1.0, smoothstep(rg_quiet.x, rg_quiet.y, length(p.xz))) * mix(1.0, 0.65, rg_dust * smoothstep(38.0, 70.0, length(p.xz))); // and dust far off fades
	ink = rg_pale * sun_colour * (0.70 * rg_stony.y * glint * sun) + col * mix(rg_night * 9.0, sun_colour * rg_day * calm * (1.0 - dark), sun) + col * rg_glow * (shaded ? 0.0 : 4.0 * sun * (1.0 - sun)); // in the shadow it is no hole: the planet and the bright part of the ring still light it
	covers *= hit.y * inside * smoothstep(rg_from.y, rg_from.y - rg_rim, r);
	if (on_ball && rg_dust > 0.0 && hit.x < mid && r > rg_world.w) { float hidden = max(covers, 0.99 * smoothstep(0.004, 0.020, b.r) * smoothstep(1.07, 1.03, past / rg_world.w)); ink *= covers / max(hidden, 1e-4); covers = hidden; } // before the bright planet the thinnest dust still counts: it shows through true gaps alone
	if (on_ball) { float below = max(smoothstep(1.5, 1.8, r / rg_world.w), rg_dust * step(rg_world.w, r)) * hit.y; ink = mix(rg_depth, ink, covers); covers = mix(covers, 1.0, below); } // under the fight one looks down into the depth of the ring and never on the planet
	if (mid > 0.0 && hit.x > mid) covers *= smoothstep(-0.6 * wide, 0.6 * wide, past - rg_world.w); // the ball hides what lies behind it
}
