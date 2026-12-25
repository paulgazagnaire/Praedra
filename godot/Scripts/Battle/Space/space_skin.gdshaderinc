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
		float wet; vec3 skin, slope, shines; vec4 sky; shadePlanet(p, wet, uL, 1.0, skin, slope, shines, sky);
		if (part == 0) {
			float flat_ground = max(dot(p, uL), 0.0), steep = max(dot(slope, uL), 0.0);
			COLOR = vec4(sqrt(calm(as_light(skin))), clamp((steep + 0.06) / (flat_ground + 0.06), 0.0, 2.0) * 0.5);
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
