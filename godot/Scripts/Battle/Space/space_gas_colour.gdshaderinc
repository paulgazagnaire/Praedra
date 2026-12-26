// The gas sheet as one function of the line of sight: three flat layers, the top one 150 m under the ships, with banks, bays and holes through which one looks down past it. The sheet itself draws with it, and a rock
// that stands in the gas fades into the very same colour, by as much as there is of it. What lies behind (veils, planet, stars) is drawn by itself (SpaceBackdrop).
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;   // SpaceLook.GasMap: broad, fine, two kinds of ridges
uniform sampler2D field_map : repeat_disable, filter_linear;       // SpaceField: left half light of fire, right half holes and wakes
uniform sampler2D bank_map : repeat_disable, filter_linear;         // SpaceLook.Banks: where the gas lies high and where it is open
uniform float bank_span = 640.0;                                   // units across it
uniform float field_span = 444.4;                                  // units across the field map
uniform float sun_fade = 0.0036;                                   // how fast the gas darkens away from the sun, per unit
uniform vec4 cloud_at[8];                                          // the thick clouds: x, z, half length, half width; their shadows, and gas always lies round their feet
uniform int cloud_n = 0;
uniform float drift = 0.0;                                         // seconds, the gas moves slowly
uniform float sunlight = 2.0;                                      // on the gas (check L1)
uniform float haze = 0.90;
uniform float field_edge = 166.7;                                  // where the field ends (units from its middle): from there on the gas thins out into open space
uniform float gas_amount = 1.0;                                    // GasLook.Amount
uniform vec4 gas_banks = vec4(0.0014, 0.0, 0.0, 0.0);              // how big its banks are (1 / units), another piece of the pattern (x, y)
uniform vec2 gas_open = vec2(-1.0, 0.07);                          // where it is open: under this much of the bank pattern; how soft the shore is
uniform float gas_shoals = 0.009;                                  // how far its two lower layers reach out under the shore (GasLook.Shoals)
uniform float gas_surf = 0.30;                                     // how much light its shores catch (GasLook.Surf)
uniform vec3 gas_sunk = vec3(1.0);                                 // what is left of the light one layer farther down (GasLook.Sunk)


const vec2 GAS_TILE = vec2(260.0);
vec2 gas_uv(vec2 p) { return vec2(0.86 * p.x + 0.5 * p.y, -0.5 * p.x + 0.86 * p.y) / GAS_TILE + gas_banks.yz; }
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

// The banks: the gas lies where this is higher than gas_open.x. Worked out once for the place, with the shape it asked for (SpaceLook.Banks).
float gas_bank(vec2 p) { return textureLod(bank_map, p / bank_span + 0.5, 0.0).r; }

// How much of the gas is left so far from the middle: all of it on the field, nothing 6 km past its edge, and in between first the thin places open and then the thick ones. No line anywhere.
float thins(float r, float thick) {
	float gone = clamp((r - field_edge * 0.96) / 130.0, 0.0, 1.0);
	return smoothstep(-0.10, 0.34, thick + 0.12 - gone * 1.05) * (1.0 - smoothstep(0.75, 1.0, gone));
}

// What a line of sight sees of the gas: once with the top layer in shadow, once in the sun, and how much of what lies behind it covers. eye in units, d normalised.
void gas_colour(vec3 eye, vec3 d, out vec3 dark, out vec3 lit, out float cover) {
	dark = vec3(0.0); lit = vec3(0.0); cover = 0.0;
#ifndef NO_GAS
	vec2 sd = normalize(sun_dir.xz), side = vec2(-sd.y, sd.x);
	vec2 p0 = (eye + d * ((gas_y - eye.y) / d.y)).xz;
	float rays = texture(gas_map, vec2(dot(p0, side) * 0.021, dot(p0, sd) * 0.002)).x;
	float bays = length(p0) > field_edge * 0.9 ? 190.0 * (textureLod(gas_map, p0 * 0.00085 + 0.37, 3.0).x - 0.47) : 0.0; // its outer shore runs in bays and headlands, not in a circle
	float cs = 0.0, feet = 0.0; // the thick clouds' own shadows on the gas, and the gas round their feet
	for (int i = 0; i < cloud_n; i++) {
		vec2 q = (p0 - cloud_at[i].xy + sd * 5.0) / cloud_at[i].zw;
		cs = max(cs, 0.62 * smoothstep(1.15, 0.45, length(q) + 0.5 * (rays - 0.5)));
		feet = max(feet, smoothstep(1.9, 1.0, length((p0 - cloud_at[i].xy) / cloud_at[i].zw)));
	}
	float bank = gas_bank(p0), slope = clamp((bank - gas_bank(p0 + sd * 9.0)) * 9.0, -1.0, 1.0); bank += 0.4 * feet; // a bank rises: its side towards the sun is light, the other dark
	vec3 fi = vec3(0.0);
	for (int k = 2; k >= 0; k--) {
		float fk = float(k);
		vec2 p = (eye + d * ((gas_y - fk * 3.4 - eye.y) / d.y)).xz;
		vec2 uv = gas_uv(p + vec2(17.0, -9.0) * fk) * (1.0 + 0.35 * fk) + vec2(drift * 0.00022 * (1.0 + fk), 0.0);
		vec4 m = texture(gas_map, uv);
		float heap = k == 0 ? clamp((m.x - texture(gas_map, gas_uv(p + sd * 3.2)+ vec2(drift * 0.00022, 0.0)).x) * 5.0, -1.0, 1.0) : 0.0; // and so does every heap on it
		if (k == 0) m = mix(m, texture(gas_map, uv * 3.7 + m.xy * 0.05), vec4(0.0, 0.22, 0.18, 0.30)); // finer threads for the close view
		float side_of = sun_side(p, sd), g = clamp(side_of + 0.16 * (m.x - 0.5), 0.0, 1.0);
		float sun = mix(0.14, 1.0, g * g * (0.40 + 0.60 * g)) * (0.62 + 0.76 * rays) * sunlight * (1.0 + 0.55 * slope + 0.50 * heap);
		float den = clamp(0.30 + 1.15 * (m.x - 0.32) + 0.35 * (m.y - 0.5), 0.0, 1.0);
		float wis = (k == 0 ? 1.0 : 0.5) * (0.62 * m.z * smoothstep(0.35, 0.62, m.x) + 0.38 * m.w * smoothstep(0.42, 0.7, m.y));
		// it is open where the pattern of the banks is low; the lower layers reach out farther under the shore, like shoals
		float shore = bank + 0.16 * (m.x - 0.5) + 0.12 * (m.y - 0.5) + gas_shoals * fk - gas_open.x, lies = smoothstep(-gas_open.y, gas_open.y, shore);
		if (k == 0) { // a blast tears a hole in the gas, a moving ship leaves a wake (check L20)
			vec4 t = field_dent(p + (m.xy - 0.5) * 3.0);
			den = clamp(den - 0.62 * t.r + 0.40 * t.g + 0.75 * t.b, 0.0, 1.0);
			wis = wis * (1.0 - 0.8 * min(t.r, 1.0)) + (0.67 * t.g + 1.15 * t.b * (0.4 + 1.1 * m.y)) * (0.35 + 1.3 * m.y);
		}
		wis += gas_surf * (1.0 - smoothstep(0.0, 2.2 * gas_open.y, abs(shore - gas_open.y))) * m.y; // the shore catches the light
		vec3 a = mix(gas_deep, gas_mid, smoothstep(0.08, 0.75, den));
		a = mix(a, gas_hi, clamp(wis, 0.0, 1.0) * 0.85 + 0.30 * smoothstep(0.62, 1.0, den));
		vec3 sky = vec3(0.20, 0.25, 0.26) * (0.42 + 0.36 * min(sun, 1.6));
		vec3 warm = sun * mix(vec3(1.0), vec3(1.14, 1.03, 0.88), g) * (1.0 - cs);
		float hz = smoothstep(0.62, 1.30, side_of) * (0.75 + 0.7 * m.x) * haze;
		float al = clamp((k == 0 ? 0.68 : 0.62) * clamp(0.52 + 0.80 * den + 0.4 * wis, 0.0, 1.0) * gas_amount, 0.0, 1.0) * lies;
		al *= thins(length(p) + bays, 0.55 * m.x + 0.30 * m.y + 0.15 * rays); // past the field it comes apart in banks and wisps, 3 to 6 km wide
		vec3 sunk = k == 0 ? vec3(1.0) : k == 1 ? gas_sunk : gas_sunk * gas_sunk, o = (a * sky + gas_hi * hz * 0.55) * sunk;
#ifndef NO_FIRE_LIGHT
		if (k != 1) fi = field_light(k == 0 ? p : (eye + d * ((gas_y - 3.4 - eye.y) / d.y)).xz).rgb; // the two lower layers share one look at it
		o += mix(vec3(dot(a, vec3(0.3, 0.5, 0.2))), a, 0.42) * fi * (0.75 + 0.5 * den) * (k == 0 ? 1.0 : 0.7);
#endif
		vec3 f = (a * warm + gas_hi * hz * 0.45) * sunk;
		float hold = k == 0 ? 0.95 : 0.90; // how much of the sunlight a shadow takes away
		dark = mix(dark, o + f * (1.0 - hold), al);
		lit = mix(lit, o + f, al);
		cover = mix(cover, 1.0, al);
	}
	float full = max(cover, 1e-4); dark /= full; lit /= full;
#endif
}
