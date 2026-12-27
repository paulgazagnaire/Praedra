// The ring one fights in (RingGround): the ground of The Rings, The Ice Ring and The Dust Ring. Under the field it lies level, close below the ships; to the north it leans away, ever steeper, and runs up the picture to its planet, which stands half risen behind
// it. A true ring is flat, but our camera looks down on it so steeply that one would never see where it goes. The planet's shadow comes across it as one long soft edge. Kilometres in here. Needs space_common, space_gas_colour (gas_map, drift).
uniform vec3 rg_along = vec3(1.0, 0.0, 0.0);   // the way the ring runs under the field, level
uniform vec3 rg_to = vec3(0.0, 0.0, -1.0);     // the way to its planet, level
uniform vec4 rg_bend = vec4(-0.35, -1.0, 7.0, 0.75); // the height of its level part; from where on it leans away, till where ever steeper, and how steep then
uniform float rg_far = 70.0;                   // from the planet's middle to the middle of the field, along the ring
uniform vec4 rg_world = vec4(0.0, -40.0, -45.0, 14.0); // the planet's middle and radius
uniform vec2 rg_shade = vec2(0.24, 1.0);       // the shadow: how far its axis is turned from the line between the planet and the field (radians), how soft its edge is
uniform sampler2D rg_bands : repeat_disable, filter_linear_mipmap; // from the planet outward: how much there is, how light it is, how warm, how clumped (RingGround.Bands)
uniform vec2 rg_from = vec2(17.0, 110.0);
uniform vec3 rg_pale = vec3(0.80, 0.625, 0.435);
uniform vec3 rg_dim = vec3(0.118, 0.094, 0.082);
uniform vec3 rg_night = vec3(0.0085, 0.0098, 0.0138); // what light still reaches the ring in the planet's shadow
uniform float rg_day = 0.58;

float rg_dice(vec2 c) { vec3 p = fract(vec3(c.xyx) * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
float rg_sink(float n) { float u = clamp(n - rg_bend.y, 0.0, rg_bend.z - rg_bend.y), each = rg_bend.w / (rg_bend.z - rg_bend.y); return each * u * u * 0.5 + rg_bend.w * max(n - rg_bend.z, 0.0); }
float rg_slope(float n) { return rg_bend.w * clamp((n - rg_bend.y) / (rg_bend.z - rg_bend.y), 0.0, 1.0); }
float rg_way(float n) { float each = rg_bend.w / (rg_bend.z - rg_bend.y), u = clamp(n - rg_bend.y, 0.0, rg_bend.z - rg_bend.y); return min(n, rg_bend.z) + each * each * (u * u * u) / 6.0 + max(n - rg_bend.z, 0.0) * sqrt(1.0 + rg_bend.w * rg_bend.w); }
// how far along the line of sight d the ring lies; y: 0 where the line of sight passes over it, little where it only grazes it
vec2 rg_hits(vec3 from, vec3 d) {
	float t = (rg_bend.x - from.y) / min(d.y, -0.01), dn = dot(d, rg_to), fn = dot(from, rg_to), ok = 1.0;
	for (int i = 0; i < 6; i++) { float n = fn + dn * t, down = d.y + rg_slope(n) * dn; ok = smoothstep(-0.004, -0.030, down); t -= (from.y + d.y * t - rg_bend.x + rg_sink(n)) / min(down, -0.004); }
	return vec2(clamp(t, 0.0, 2000.0), ok * step(0.0, t));
}
// a place on it, laid flat: x along it, y outward from the planet's middle
vec2 rg_laid(vec3 p) { return vec2(dot(p, rg_along), rg_far - rg_way(dot(p, rg_to))); }
// how much sun gets past the planet to a place on the ring (laid flat). The shadow is as wide as the planet and hardly narrower out here
float rg_sun(vec2 l) { vec2 axis = vec2(sin(rg_shade.x), cos(rg_shade.x)); float out_ = dot(l, axis), aside = l.x * axis.y - l.y * axis.x, soft = rg_shade.y * (0.20 + 0.010 * out_); return mix(1.0, smoothstep(-soft, soft, abs(aside) - rg_world.w), smoothstep(-0.3, 0.3, out_ / rg_world.w)); }

// single stones: one in every cell or none, each with a sunny side, a dark one and a long shadow. x how much of the spot it covers, y how light it is, z how dark its shadow
vec3 rg_stones(vec2 at, float size, float much, vec2 sunny, float dot_wide) {
	vec2 u = at / size, c = floor(u); float a = rg_dice(c), b = rg_dice(c + 57.0), r = max(0.04 + 0.16 * a * a * a, 0.6 * dot_wide / size); vec2 o = vec2(0.5) + (vec2(rg_dice(c + 11.0), rg_dice(c + 23.0)) - 0.5) * (0.9 - 2.0 * r) + 0.10 * sunny, e = u - c - o;
	float there = step(1.0 - clamp(much, 0.0, 0.9), rg_dice(c + 91.0)), turn = b * 6.28; vec2 f = vec2(cos(turn) * e.x - sin(turn) * e.y, sin(turn) * e.x + cos(turn) * e.y) * vec2(0.80, 1.0 + 0.5 * a); f += 0.14 * r * sin(e.yx / r * 4.0 + turn);
	float behind = -dot(e, sunny), beside = abs(e.x * sunny.y - e.y * sunny.x);
	return vec3(there * smoothstep(r, 0.65 * r, length(f)), (0.30 + 0.50 * b) * clamp(0.60 + 1.0 * dot(e / r, sunny), 0.10, 1.5) + 0.8 * step(0.97, b), there * smoothstep(0.0, r, behind) * smoothstep(r * 5.0, r * 2.0, behind) * smoothstep(r, 0.5 * r, beside));
}

// the glitter of it: one great piece in every cell or none, never smaller than a dot of the picture. x how much of the spot, y how light it is
vec2 rg_glints(vec2 at, float size, float much, float dot_wide) {
	vec2 u = at / size, c = floor(u); float a = rg_dice(c), b = rg_dice(c + 31.0), r = max(0.012 + 0.045 * a * a * a, 0.70 * dot_wide / size); vec2 e = u - c - (vec2(rg_dice(c + 7.0), rg_dice(c + 19.0)) * (1.0 - 2.2 * r) + 1.1 * r);
	return vec2(step(1.0 - clamp(much, 0.0, 0.9), rg_dice(c + 71.0)) * smoothstep(r, 0.6 * r, length(e)), 0.25 + 0.9 * b * b * b + 1.6 * step(0.97, b));
}

// what one sees of the ring in one dot: its light, and how much it covers. shaded: the same place in the shadow of a rock or a ship (the sheet that lays it on has the light's own shadows and mixes both)
void ring_ground(vec3 from, vec3 d, vec3 d_x, vec3 d_y, bool shaded, out vec3 ink, out float covers) {
	vec2 hit = rg_hits(from, d); vec3 p = from + d * hit.x; vec2 l = rg_laid(p), l_x = rg_laid(from + d_x * rg_hits(from, d_x).x) - l, l_y = rg_laid(from + d_y * rg_hits(from, d_y).x) - l;
	float r = length(l), off = r - rg_far, run = atan(l.x, l.y) * rg_far; vec2 out_way = l / r, on_way = vec2(out_way.y, -out_way.x);
	vec2 a_x = vec2(dot(l_x, on_way) * rg_far / r, dot(l_x, out_way)), a_y = vec2(dot(l_y, on_way) * rg_far / r, dot(l_y, out_way)); float dot_run = max(abs(a_x.x), abs(a_y.x)), dot_off = max(abs(a_x.y), abs(a_y.y)); // how much of the ring lies in one dot
	float slant = clamp(-(d.y + rg_slope(dot(p, rg_to)) * dot(d, rg_to)) / sqrt(1.0 + pow(rg_slope(dot(p, rg_to)), 2.0)), 0.02, 1.0); run += drift * 0.006;
	float wander = 0.22 * (textureGrad(gas_map, vec2(run / 47.0, off / 11.0), vec2(a_x.x / 47.0, a_x.y / 11.0), vec2(a_y.x / 47.0, a_y.y / 11.0)).x - 0.5), span = rg_from.y - rg_from.x;
	vec4 b = textureGrad(rg_bands, vec2((r + wander - rg_from.x) / span, 0.5), vec2(a_x.y / span, 0.0), vec2(a_y.y / span, 0.0));
	// along the ring it is not the same everywhere: long banks, and in them clumps that trail behind; the finer ones only close by. Where a dot holds more than a clump is wide it fades into its middle by itself (the coarser maps)
	#define RG_THREAD(L, W, S, C) textureGrad(gas_map, vec2(run / L + S + 0.35 * (off + wander) / L, (off + wander) / W + S * 3.7), vec2(a_x.x / L, a_x.y / W), vec2(a_y.x / L, a_y.y / W)).C
	float t1 = RG_THREAD(61.0, 5.3, 0.13, x), t2 = RG_THREAD(23.0, 0.71, 0.41, y), t3 = RG_THREAD(3.1, 0.62, 0.77, x), t4 = RG_THREAD(0.83, 0.27, 0.29, y);
	float thread = 0.36 * t1 + 0.24 * t2 + 0.24 * t3 + 0.16 * t4, open = smoothstep(0.34, 0.62, thread);
	float much = b.r * mix(1.0, 0.45 + 0.95 * open, b.a), light_ = clamp(b.g + 0.22 * (thread - 0.5), 0.0, 1.0);
	vec2 sun_on = vec2(-sin(rg_shade.x), -cos(rg_shade.x)), sunny = normalize(vec2(dot(sun_on, on_way), dot(sun_on, out_way)) + vec2(-0.55, 0.0)); // along the ring, outward: where its sun stands
	vec3 col = mix(rg_dim, rg_pale, light_) * mix(vec3(0.92, 0.95, 1.02), vec3(1.05, 1.0, 0.90), b.b); covers = 1.0 - exp(-much * 6.0 / max(slant, 0.10));
	// single stones, from mountains to boulders, each size as long as one can tell it apart
	float px = max(dot_run, dot_off), dark = 0.0; vec2 at = vec2(run, off + wander);
	for (int k = 0; k < 2; k++) {
		float size = k == 0 ? 0.43 : 0.17, sees = smoothstep(0.34 * size, 0.12 * size, px); if (sees <= 0.0) continue;
		vec3 s = rg_stones(at + float(k) * 5.3, size, (k == 0 ? 0.07 : 0.30) * smoothstep(0.03, 0.55, much * (0.4 + 0.9 * open)), sunny, px); dark = max(dark, s.z * sees * (k < 2 ? 0.6 : 0.35)); covers = mix(covers, 1.0, s.x * sees); col = mix(col, rg_pale * (0.10 + 1.35 * s.y), s.x * sees);
	}
	float grainy = smoothstep(0.060, 0.022, px);
	if (grainy > 0.0) { // close under the ships it is no sheet but ice and stones by the million: grains one can just tell apart, close together where a strand is thick, and between them one sees down
		float strand = 0.55 * RG_THREAD(2.6, 0.17, 0.53, x) + 0.45 * RG_THREAD(1.1, 0.066, 0.17, y); strand = smoothstep(0.30, 0.64, strand) * smoothstep(0.02, 0.50, much);
		vec3 s1 = rg_stones(at + 1.3, 0.066, 0.08 + 0.85 * strand, sunny, px * 0.5), s2 = rg_stones(at * 1.07 + 8.1, 0.036, 0.05 + 0.90 * strand, sunny, px * 0.5); float solid = max(s1.x, s2.x * 0.9), bright = mix(s2.y, s1.y, step(s2.x * 0.9, s1.x));
		float floor_ = smoothstep(0.35, 0.75, b.r); covers = mix(covers, max(covers * mix(0.42 + 0.45 * strand, 1.0, floor_), solid * clamp(much * 5.0, 0.0, 1.0)), grainy); col = mix(col, mix(col * (0.45 + 0.60 * strand), rg_pale * (0.16 + 0.80 * bright) * (0.55 + 0.6 * light_), solid), grainy);
	}
	vec2 g1 = rg_glints(at, 1.03, 1.2 * much, px), g2 = rg_glints(at * 1.13 + 3.7, 0.41, 1.4 * much, px); float glint = g1.x * g1.y + 0.7 * g2.x * g2.y;
	float sun = rg_sun(l) * (shaded ? 0.22 : 1.0); ink = rg_pale * sun_colour * (0.45 * glint * sun) + col * mix(rg_night * 9.0, sun_colour * rg_day * (1.0 - dark), sun); // in the shadow it is no hole: the planet and the bright part of the ring still light it
	covers *= hit.y * smoothstep(rg_from.y, rg_from.y - 12.0, r);
	vec3 e = rg_world.xyz - from; float mid = dot(e, d), past = sqrt(max(dot(e, e) - mid * mid, 0.0)), wide = length(d_y - d) * mid; if (mid > 0.0 && hit.x > mid) covers *= smoothstep(-0.6 * wide, 0.6 * wide, past - rg_world.w); // the ball hides what lies behind it
}
