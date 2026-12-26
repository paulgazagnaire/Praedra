// The world under The Yard: all industry, most of it night. Works laid out in blocks with straight streets, furnaces, smoke that leans with the wind and is lit from below, sharp clouds; along one side the day begins.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/world_common.gdshaderinc"
uniform sampler2D world_map : repeat_disable, filter_linear_mipmap; // r how densely it is built, g land over sea, b smoke
uniform sampler2D works_map : repeat_enable, filter_linear_mipmap;  // SpaceWorld.Works
uniform sampler2D land_map : repeat_disable, filter_linear_mipmap; // SpaceWorld.Drained over the same ground: rivers, lakes, light on the slopes
uniform float reach = 42.0;
uniform vec3 sodium = vec3(1.0, 0.76, 0.42);
uniform vec3 white_light = vec3(0.90, 0.95, 1.0);
void vertex() { v_dir = world_ray(VERTEX.xy, PROJECTION_MATRIX, INV_VIEW_MATRIX); POSITION = world_place(VERTEX.xy); }

vec2 turned(vec2 p, float a) { float c = cos(a), s = sin(a); return vec2(c * p.x - s * p.y, s * p.x + c * p.y); }

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT / KM, d = normalize(v_dir), to = middle - eye;
	float along = dot(to, d), near2 = dot(to, to) - along * along, near = sqrt(near2), over = near - radius, px = max(length(fwidth(d)) * along * 0.7, 1e-5);
	float disc = clamp(0.5 - over / px, 0.0, 1.0);
	vec3 rim_n = normalize(d * along - to); float rim_day = smoothstep(-0.30, 0.35, dot(rim_n, day_from));
	float up = max(over, 0.0);
	vec3 halo = vec3(0.20, 0.36, 0.62) * (exp(-up * 3.4) * 0.80 + exp(-up * 0.75) * 0.10) * (0.03 + rim_day);
	// by night the air glows by itself: smoke lit by the works close to the ground, a dark gap, and a thin line over it. Without it the dark side has no edge
	float dusk = 1.0 - rim_day; vec3 smog = vec3(0.150, 0.112, 0.055) * exp(-up * 3.0) * dusk; halo += smog + vec3(0.110, 0.130, 0.090) * exp(-pow((up - 1.15) / 0.26, 2.0)) * dusk;
	if (disc <= 0.0) { ALBEDO = world_out(halo, FRAGCOORD.xy); ALPHA = clamp(max(halo.g, halo.b) * 4.0, 0.0, 1.0) * smoothstep(9.0, 0.5, over); if (ALPHA < 0.003) discard; }
	else {
		float t = along - sqrt(max(radius * radius - near2, 0.0)); vec3 n = (eye + d * t - middle) / radius; vec2 p = on_map(n); float slant = max(-dot(n, d), 0.04), nl = dot(n, day_from);
		float day = 1.25 * smoothstep(-0.03, 0.46, nl), night = 1.0 - smoothstep(-0.10, 0.10, nl); vec2 uv = p / reach * 0.5 + 0.5; vec4 w = texture(world_map, uv);
		vec4 a = texture(grain, p * 0.055), b = texture(grain, p * 0.31 + a.xy * 0.1), g = texture(gas_map, p * 0.021); float land = smoothstep(0.46, 0.54, w.g + 0.10 * (a.r - 0.5));
		vec4 l = texture(land_map, uv + (b.rg - 0.5) * 0.0011); float wet = max(smoothstep(0.03, 0.10, l.g), 0.8 * smoothstep(0.20, 0.60, l.r)); land *= 1.0 - wet;
		// how much of it is works: the map says roughly, the grain says where exactly
		float live = clamp(w.r + 0.30 * (b.r - 0.5) * smoothstep(0.02, 0.3, w.r), 0.0, 1.0) * land;
		vec2 q1 = turned(p, 0.31) * 0.150, q2 = turned(p, -0.42) * 0.150 + 0.37, q3 = turned(p, 0.95) * 0.055 + 0.13; float pick = smoothstep(0.47, 0.53, texture(gas_map, p * 0.017 + 0.4).x + 0.05 * (b.r - 0.5));
		vec4 k = mix(texture(works_map, q1), texture(works_map, q2), pick), wide = texture(works_map, q3);
		// the ground: slate and steel; halls have roofs, streets are dark by day
		vec3 rock = mix(vec3(0.022, 0.026, 0.032), vec3(0.120, 0.124, 0.130), smoothstep(0.25, 0.75, a.r * 0.6 + b.r * 0.4)), roofs = mix(vec3(0.055, 0.062, 0.074), vec3(0.23, 0.235, 0.24), k.a);
		rock = mix(rock, vec3(0.150, 0.096, 0.062) * (0.5 + 0.9 * b.r), 0.75 * smoothstep(0.50, 0.66, g.x + 0.16 * (a.r - 0.5))); vec3 ground = mix(rock, roofs * (1.0 - 0.7 * k.r), smoothstep(0.10, 0.34, live) * 0.9), sea = vec3(0.010, 0.020, 0.032); ground *= 0.80 + smoothstep(0.0, 0.2, nl) * 2.6 * clamp(l.b - 0.5, -0.24, 0.30); ground = mix(sea, ground, land);
		vec3 c = ground * (vec3(1.0, 0.95, 0.88) * 2.2 * day + vec3(0.020, 0.032, 0.060));
		vec3 half_way = normalize(day_from - d); c += (1.0 - land) * vec3(0.22, 0.27, 0.34) * pow(max(dot(n, half_way), 0.0), 50.0) * smoothstep(-0.15, 0.1, nl);
		// its lights
		float busy = smoothstep(0.08, 0.85, live), core = smoothstep(0.50, 0.95, live), street = k.r * k.r;
		vec3 ink = mix(sodium, white_light, smoothstep(0.55, 0.95, k.b * (0.4 + 0.8 * wide.b)) * 0.8);
		vec3 light = ink * (busy * busy * (0.010 + 0.95 * street + 2.6 * k.g * k.g) + busy * 0.55 * k.g) + white_light * core * (1.9 * k.g * k.g * k.b + 0.05 * k.a * k.b);
		light += sodium * (0.10 * wide.r * wide.r + 0.8 * wide.g * wide.g) * smoothstep(0.05, 0.4, live);
		c += light * night * 4.2; // about half of what a town gives: one sees that somebody lives there, not which street it is
		// smoke, and clouds with sharp shores: dark blue over the dark, lit from below over the works
		vec2 blow = vec2(drift * 0.0040, drift * 0.0012); vec4 m = texture(gas_map, p * 0.034 + blow * 0.034 + 0.21), f = texture(grain, p * 0.110 + blow * 0.11 + m.xy * 0.13); float glow = textureLod(world_map, uv, 4.0).r, glow_near = textureLod(world_map, uv, 2.0).r * land;
		vec4 m2 = texture(gas_map, p * 0.083 + blow * 0.083 + m.yx * 0.10); float thickness = 0.52 * m.x + 0.30 * m2.x + 0.18 * f.r + 0.06 * (m2.z - 0.5);
		float cover = smoothstep(0.580, 0.665, thickness), thin = 0.20 * smoothstep(0.50, 0.60, thickness), smoke = clamp(w.b * (0.35 + 1.3 * f.r), 0.0, 1.0);
		vec2 to_sun = vec2(day_from.x, day_from.z) * 0.35; float sunward = 0.52 * texture(gas_map, (p + to_sun + blow) * 0.034 + 0.21).x + 0.30 * texture(gas_map, (p + to_sun + blow) * 0.083 + m.yx * 0.10).x + 0.18 * f.r, lift = clamp(0.45 + 5.0 * (thickness - sunward) + 0.5 * (f.r - 0.5), 0.0, 1.0);
		float noon = smoothstep(0.0, 0.25, nl); c *= 1.0 - 0.62 * noon * smoothstep(0.545, 0.625, sunward); thin *= 1.0 - 0.75 * noon; // by day they throw their shadow on the ground, and the veil between them opens
		vec3 cloud = mix(vec3(0.0050, 0.0085, 0.0160), vec3(0.020, 0.032, 0.055), lift) + vec3(0.62, 0.66, 0.72) * day * (0.30 + 1.0 * lift) + sodium * glow * glow * (0.13 - 0.09 * lift) * night;
		vec3 fume = vec3(0.012, 0.014, 0.020) + vec3(0.135, 0.112, 0.090) * (0.35 + 1.1 * f.r) * day + mix(sodium, vec3(1.0, 0.80, 0.52), 0.5) * night * glow_near * 0.37 * (0.4 + 0.9 * f.r);
		c = mix(c, fume, smoke * mix(0.80, 0.62, noon)); c = mix(c, cloud, max(cover * 0.95, thin));
		c += sodium * 0.015 * glow * glow * night; // the air over the works
		c = mix(c, c * vec3(1.25, 0.86, 0.66) + vec3(0.012, 0.006, 0.006), exp(-pow((nl - 0.03) / 0.07, 2.0)) * 0.7); // the last light
		c *= 1.0 - 0.46 * noon; // and its day stays under the ships' own light
		float air = 1.0 - exp(-mix(0.075, 0.046, noon) / slant); c = mix(c, vec3(0.006, 0.011, 0.022) + vec3(0.22, 0.36, 0.60) * smoothstep(-0.16, 0.40, nl) * 1.1 + smog * 0.55 * smoothstep(0.30, 0.04, slant), air);
		ALBEDO = world_out(mix(halo, c, disc), FRAGCOORD.xy); ALPHA = 1.0;
	}
}
