// The gas and the planet far below it, as one function of the line of sight. The gas plane draws with it, and a rock that stands in the
// gas fades into the very same colour. Three flat sheets; the top one, 150 m under the ships, carries the detail, the shadows and the fire.
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;   // SpaceLook.GasMap: broad, fine, two kinds of ridges
uniform sampler2D field_map : repeat_disable, filter_linear;       // SpaceField: left half light of fire, right half holes and wakes
uniform float field_span = 444.4;                                  // units across the field map
uniform vec4 planet = vec4(176.0, 150.0, 150.0, -34.0);            // x, z, radius, height (units)
uniform float sun_fade = 0.0036;                                   // how fast the gas darkens away from the sun, per unit
uniform vec4 cloud_at = vec4(0.0, 0.0, 0.0, 0.0);                  // the thick cloud's shadow: x, z, half length, half width (0 = none)
uniform float drift = 0.0;                                         // seconds, the gas moves slowly
uniform float haze = 1.25;

const vec2 GAS_TILE = vec2(260.0);
vec2 gas_uv(vec2 p) { return vec2(0.86 * p.x + 0.5 * p.y, -0.5 * p.x + 0.86 * p.y) / GAS_TILE; }
float sun_side(vec2 p, vec2 sd) { return dot(p, sd) * sun_fade + 0.53; }

vec4 field_light(vec2 p) {
	vec2 u = p / field_span + 0.5;
	float in_field = step(0.0, u.x) * step(u.x, 1.0) * step(0.0, u.y) * step(u.y, 1.0);
	return textureLod(field_map, vec2(clamp(u.x, 0.001, 0.999) * 0.5, u.y), 0.0) * in_field;
}
vec4 field_dent(vec2 p) {
	vec2 u = p / field_span + 0.5;
	float in_field = step(0.0, u.x) * step(u.x, 1.0) * step(0.0, u.y) * step(u.y, 1.0);
	return textureLod(field_map, vec2(clamp(u.x, 0.001, 0.999) * 0.5 + 0.5, u.y), 0.0) * in_field;
}

// What a line of sight sees of gas and planet: once with the top sheet in shadow, once in the sun. eye in units, d normalised.
void gas_colour(vec3 eye, vec3 d, out vec3 dark, out vec3 lit) {
	vec2 sd = normalize(sun_dir.xz), side = vec2(-sd.y, sd.x);
	// far below: the planet
	vec2 pp = (eye + d * ((planet.w - eye.y) / d.y)).xz, e = pp - planet.xy;
	float r = length(e), s = r - planet.z, disc = smoothstep(0.35, -0.35, s);
	vec3 c = gas_deep * 0.6;
	vec3 n = vec3(e.x, sqrt(max(planet.z * planet.z - r * r, 0.0)), e.y) / planet.z;
	vec2 b = n.xz * 5.0;
	vec2 w = textureLod(gas_map, b * 0.06, 4.0).xy - 0.5;
	float band = textureLod(gas_map, vec2(b.x * 0.9 + b.y * 0.35, b.y * 1.7) * 0.055 + w * 0.12, 1.5).x;
	float cl = textureLod(gas_map, b * vec2(0.10, 0.055) + w * 0.30 + 0.37, 3.5).x;
	float day = clamp(dot(n, sun_dir) * 1.5 - 0.10, 0.0, 1.0);
	vec3 land = mix(gas_mid * 0.8, gas_hi * 1.9, band) * (0.30 + 1.5 * smoothstep(0.42, 0.62, cl)) * day * 2.1;
	float rim_lit = clamp(dot(e / max(r, 1e-3), sd) * 0.62 + 0.38, 0.0, 1.0);
	float air = exp(-abs(s) / (s > 0.0 ? 3.4 : 1.3)) * rim_lit;
	c = land * disc + c * (1.0 - disc) + (gas_hi * 3.2 + vec3(0.13, 0.21, 0.19)) * air * air * 1.5;
	dark = c; lit = c;
#ifndef NO_GAS
	vec2 p0 = (eye + d * ((GAS_Y - eye.y) / d.y)).xz;
	float rays = texture(gas_map, vec2(dot(p0, side) * 0.021, dot(p0, sd) * 0.002)).x;
	float cs = 0.0; // the cloud's own shadow on the gas
	if (cloud_at.z > 0.0) {
		vec2 q = (p0 - cloud_at.xy + sd * 5.0) / cloud_at.zw;
		cs = 0.62 * smoothstep(1.15, 0.45, length(q) + 0.5 * (rays - 0.5));
	}
	for (int k = 2; k >= 0; k--) {
		float fk = float(k);
		vec2 p = (eye + d * ((GAS_Y - fk * 3.4 - eye.y) / d.y)).xz;
		vec2 uv = gas_uv(p + vec2(17.0, -9.0) * fk) * (1.0 + 0.35 * fk) + vec2(drift * 0.00022 * (1.0 + fk), 0.0);
		vec4 m = texture(gas_map, uv);
		if (k == 0) m = mix(m, texture(gas_map, uv * 3.7 + m.xy * 0.05), vec4(0.0, 0.22, 0.18, 0.30)); // finer threads for the close view
		float g = clamp(sun_side(p, sd) + 0.16 * (m.x - 0.5), 0.0, 1.0);
		float sun = mix(0.085, 1.0, g * g * (0.40 + 0.60 * g)) * (0.62 + 0.76 * rays) * 2.15;
		float den = clamp(0.30 + 1.15 * (m.x - 0.32) + 0.35 * (m.y - 0.5), 0.0, 1.0);
		float wis = (k == 0 ? 1.0 : 0.5) * (0.62 * m.z * smoothstep(0.35, 0.62, m.x) + 0.38 * m.w * smoothstep(0.42, 0.7, m.y));
		if (k == 0) { // a blast tears a hole in the gas, a moving ship leaves a wake (check L20)
			vec4 t = field_dent(p + (m.xy - 0.5) * 3.0);
			den = clamp(den - 0.62 * t.r + 0.40 * t.g + 0.75 * t.b, 0.0, 1.0);
			wis = wis * (1.0 - 0.8 * min(t.r, 1.0)) + (0.67 * t.g + 1.15 * t.b * (0.4 + 1.1 * m.y)) * (0.35 + 1.3 * m.y);
		}
		vec3 a = mix(gas_deep, gas_mid, smoothstep(0.08, 0.75, den));
		a = mix(a, gas_hi, clamp(wis, 0.0, 1.0) * 0.85 + 0.30 * smoothstep(0.62, 1.0, den));
		vec3 sky = vec3(0.20, 0.25, 0.26) * (0.42 + 0.36 * min(sun, 1.6));
		vec3 warm = sun * mix(vec3(1.0), vec3(1.14, 1.03, 0.88), g) * (1.0 - cs);
		float hz = smoothstep(0.62, 1.30, sun_side(p, sd)) * (0.75 + 0.7 * m.x) * haze;
		float al = (k == 0 ? 0.62 : 0.52) * clamp(0.35 + 0.95 * den + 0.5 * wis, 0.0, 1.0) * (1.0 - 0.42 * disc);
		vec3 o = a * sky + gas_hi * hz * 0.55;
#ifndef NO_FIRE_LIGHT
		vec3 fi = field_light(p).rgb;
		o += mix(vec3(dot(a, vec3(0.3, 0.5, 0.2))), a, 0.42) * fi * (0.75 + 0.5 * den) * (k == 0 ? 1.0 : 0.7);
#endif
		vec3 f = a * warm + gas_hi * hz * 0.45;
		float hold = k == 0 ? 0.95 : 0.90; // how much of the sunlight a shadow takes away
		dark = mix(dark, o + f * (1.0 - hold), al);
		lit = mix(lit, o + f, al);
	}
#endif
}
