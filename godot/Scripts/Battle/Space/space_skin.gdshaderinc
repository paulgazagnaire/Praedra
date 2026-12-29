// The end of the Planet Maker's code when it paints a system's planet for a battle (SpaceSkin puts it in place of pmMain; it does not run by itself). It lays the half of the ball that the field sees on a flat map (equal areas) and
// writes down, for every spot: its colour and how its slope takes the sun; the clouds and their light; the lights of towns and lava.
// ---- from here
uniform vec3 map_x; uniform vec3 map_y; uniform vec3 map_z; uniform float map_span = 3.0;
uniform int part = 0;

vec3 as_light(vec3 c) { c = clamp(c, 0.0, 1.0); return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c)); }

// Behind a fight a planet keeps its colours, but softer: orange and red belong to the enemy, bright cyan to nobody
vec3 calm(vec3 c) {
	float l = dot(c, vec3(0.2126, 0.7152, 0.0722)), most = max(c.r, max(c.g, c.b)) + 1e-4, least = min(c.r, min(c.g, c.b)), strong = (most - least) / most;
	float warm = smoothstep(0.05, 0.42, (c.r - max(c.g, c.b)) / most) * smoothstep(0.35, 0.8, strong), cold = smoothstep(0.45, 0.85, strong) * smoothstep(0.0, 0.3, (min(c.g, c.b) - c.r) / most);
	vec3 soft = mix(vec3(l), c, 0.84); soft = mix(soft, l * vec3(1.34, 0.93, 0.76), 0.78 * warm) * (1.0 - 0.25 * warm); return mix(soft, l * vec3(0.62, 1.02, 1.30), 0.55 * cold) * (1.0 - 0.30 * cold);
}

#ifdef PM_SHOALS
uniform float shoals = 1.0;
// A sea that is shallow far out (The Shallows): pale sand at the shore, turquoise banks with channels between them, reefs as thin pale lines on the edge where a bank falls away, then dark water, more green than blue: blue is the player's.
// deep: how far the ground lies under the water, in the Planet Maker's heights. A sea with few shoals keeps the system's own colour but for a narrow rim of reef
// seen: how much one sees of the ground there. The clearer a system's own sea (a strong, light colour), the more turquoise its banks; a grey or a black sea has dull ones.
vec3 shoal(vec3 q, float deep, float falls, out float seen) {
	vec3 o = sOff() + 71.0, w = q + 0.050 * vec3(gnoise(q * 6.0 + o), gnoise(q * 6.0 + o + 19.0), gnoise(q * 6.0 + o + 43.0)) + 0.012 * vec3(gnoise(q * 31.0 + o), gnoise(q * 31.0 + o + 7.0), gnoise(q * 31.0 + o + 23.0));
	float lie = fbm(w * 4.6 + o, 7), grain = fbm(w * 27.0 + o, 6), run = 1.0 - abs(2.0 * fbm(w * 9.0 + o + 5.0, 6) - 1.0), bank = smoothstep(0.42, 0.55, lie), few = smoothstep(0.0, 0.45, shoals); // where a bank lies; its sand; channels that wind through it
	float off = 0.045 + 0.030 * (fbm(q * 7.0 + o + 31.0, 4) - 0.5), ring = exp(-pow((deep - off) / 0.0060, 2.0)) * smoothstep(0.40, 0.52, fbm(q * 23.0 + o + 3.0, 4)) * few, lagoon = smoothstep(off + 0.004, off - 0.004, deep) * few; // a reef lies off the coast, broken here and there, and keeps a pale lagoon
	float down = 0.95 + 0.5 * smoothstep(0.0, 0.10, deep) - 1.0 * exp(-deep * mix(110.0, 42.0, few)) - 0.86 * bank * shoals - 0.26 * smoothstep(0.55, 0.75, lie) * few + 0.50 * smoothstep(0.84, 0.98, run) * bank + 0.62 * (grain - 0.5); down = mix(down, 0.16 + 0.5 * (grain - 0.5), 0.75 * lagoon); // 0: awash, 1: one sees no ground any more
	seen = mix(1.0 - smoothstep(0.50, 1.0, down), 1.0, smoothstep(0.5, 0.9, shoals)); // a world whose sea is deep keeps its own water wherever one sees no ground
	seen *= mix(smoothstep(0.004, 0.010, 1.0 / (mix(110.0, 42.0, few) * max(falls, 0.01))), 1.0, smoothstep(0.5, 0.9, shoals)); // and where its coast falls away steeply it has no rim at all: a rim narrower than that (in radii of the world) is a scratch
	vec3 c = mix(vec3(0.42, 0.56, 0.45), vec3(0.120, 0.560, 0.480), smoothstep(-0.12, 0.22, down)); c = mix(c, vec3(0.022, 0.215, 0.215), smoothstep(0.22, 0.62, down)); c = mix(c, vec3(0.0035, 0.0230, 0.0290), smoothstep(0.55, 1.05, down));
	float reef = exp(-pow((down - 0.60) / 0.045, 2.0)) * smoothstep(0.40, 0.56, fbm(q * 10.0 + o + 9.0, 4)); c = mix(c, vec3(0.36, 0.56, 0.48), max(0.8 * reef, 0.9 * ring));
	vec3 own = uPal[0]; float most = max(own.r, max(own.g, own.b)), clear = smoothstep(0.35, 0.80, 1.0 - min(own.r, min(own.g, own.b)) / max(most, 1e-3)) * smoothstep(0.22, 0.48, most);
	c *= mix(1.0, 0.68, smoothstep(0.03, 0.30, dot(c, vec3(0.2126, 0.7152, 0.0722)))); // the pale banks a third darker: a planet stands behind a fight, it must not be the first thing one sees
	return mix(0.62 * dot(c, vec3(0.2126, 0.7152, 0.0722)) * mix(vec3(1.0), own / max(dot(own, vec3(0.2126, 0.7152, 0.0722)), 1e-3), 0.5), c, clear);
}
#endif

float vein(vec3 p) { return 1.0 - abs(2.0 * noise(p) - 1.0); }

// A city as wide as a world, by night: light that has grown like frost on a window, in districts round dark basins. 0 to about 2.5. near: how many times closer than a whole ball the map looks; the pattern gets finer with it.
float frost(vec3 q, float near) {
	vec3 o = sOff() + 311.0, w = q + 0.11 / near * vec3(gnoise(q * 3.1 * near + o), gnoise(q * 3.1 * near + o + 19.0), gnoise(q * 3.1 * near + o + 43.0)); float wide = pow(near, 0.7);
	float basin = smoothstep(0.40, 0.56, fbm(w * 2.1 * wide + o + 7.0, 5)), rich = smoothstep(0.35, 0.72, fbm(w * 5.0 * wide + o + 23.0, 4)); w *= near;
	vec3 v = w + 0.030 * vec3(gnoise(w * 13.0 + o), gnoise(w * 13.0 + o + 9.0), gnoise(w * 13.0 + o + 31.0)); // the branches bend
	float a1 = vein(v * 6.0 + o), b1 = vein(v * 15.0 + o + 5.0), c1 = vein(v * 39.0 + o + 3.0), a = pow(a1, 16.0), b = pow(b1, 12.0), c = pow(c1, 8.0), d = pow(vein(v * 92.0 + o + 1.0), 5.0);
	float by_a = smoothstep(0.55, 0.95, a1), by_b = max(by_a, smoothstep(0.6, 0.95, b1)), by_c = by_b * smoothstep(0.35, 0.9, c1), lamps = smoothstep(0.80, 0.93, noise(w * 170.0 + o)); // single quarters
	return basin * (0.02 + rich * (0.03 + 1.4 * a + b * (0.20 + 0.90 * by_a) + c * (0.06 + 0.75 * by_b) + d * 0.55 * by_c) + lamps * (0.15 + 1.2 * by_b) * (0.3 + 0.7 * rich));
}

void fragment() {
	COLOR = vec4(0.0);
#ifdef PM_RINGS
	float r = mix(uRingIn, uRingOut, UV.x); vec2 rp = ringProps(r, (UV.y - 0.5) * 6.2831853);
	COLOR = vec4(1.0 - exp(-rp.x * uRingOp * 2.2), rp.y, 0.0, 1.0);
#else
	vec2 m = vec2(UV.x - 0.5, 0.5 - UV.y) * map_span; float r2 = dot(m, m);
	float edge = map_span * 0.4989;
	if (r2 < edge * edge * 1.09) {
		if (r2 > edge * edge) { m *= edge / sqrt(r2); r2 = edge * edge; } // the last ring of dots repeats the edge, or a dark seam would show there
		float k = sqrt(1.0 - r2 / 4.0); vec3 p = normalize(map_x * (m.x * k) + map_y * (m.y * k) + map_z * (1.0 - r2 / 2.0));
		float wet; vec3 skin, slope, shines; vec4 sky; float deep, falls; shadePlanet(p, wet, uL, 1.0, skin, slope, shines, sky, deep, falls);
		if (part == 0) {
			float flat_ground = max(dot(p, uL), 0.0), steep = max(dot(slope, uL), 0.0);
			COLOR = vec4(sqrt(calm(as_light(skin))), clamp((steep + 0.06) / (flat_ground + 0.06), 0.0, 2.0) * 0.5);
#ifdef PM_SHOALS
			COLOR.a *= 0.75; if (deep >= 0.0) { float seen; vec3 sea = shoal(vec3(dot(p, uU), dot(p, uAxis), dot(p, uW)), deep, falls, seen); COLOR = vec4(mix(COLOR.rgb, sqrt(sea), seen), 1.0); } // the fourth value: up to three quarters the light on a slope, all of it: water
#endif
		} else {
			float low = smoothstep(0.03, 0.70, sky.x) * 0.97, high = smoothstep(0.03, 0.9, sky.z) * 0.55 * (1.0 - uAsh), all = 1.0 - (1.0 - low) * (1.0 - high);
			float lit = clamp(0.92 + (sky.x - sky.y) * 0.6, 0.55, 1.08) * mix(0.58, 1.0, smoothstep(0.25, 0.95, sky.x)); lit = mix(lit, 0.95, high / max(all, 1e-3));
			float packed = smoothstep(0.75, 1.0, uCities) * smoothstep(3.4, 4.4, uDens); if (packed > 0.0) shines *= mix(1.0, frost(vec3(dot(p, uU), dot(p, uAxis), dot(p, uW)), 3.0 / map_span) * 1.7, packed);
			float most = max(shines.r, max(shines.g, shines.b)), white = clamp(shines.b / max(most, 1e-3), 0.0, 1.0); most *= (1.0 - sky.x * 0.85) * (1.0 - sky.z * 0.25);
			COLOR = vec4(all, lit * 0.5, sqrt(clamp(most * 0.5, 0.0, 1.0)), white);
		}
	}
#endif
}
