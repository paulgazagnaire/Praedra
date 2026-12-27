// The world under Charter: one city from pole to pole. Planned districts grow like frost on a window: light runs along the avenues and thins out towards the middle of every block; the old seas are a few dark basins with a lit
// shore. It has no dark side: where the day ends the lamps are already on.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/world_common.gdshaderinc"
#include "res://Scripts/Battle/Space/Maps/charter_dust.gdshaderinc"
uniform sampler2D world_map : repeat_disable, filter_linear_mipmap;  // CharterCity.World: r avenues, g how much light the district burns, b basins, alpha gold (0) to white (1)
uniform sampler2D frost_map : repeat_enable, filter_linear_mipmap;   // CharterCity.Frost: r streets, g lanes, b single lamps, alpha roofs
uniform float reach = 130.0;
uniform float tile = 24.0;    // kilometres
uniform vec3 ring_axis = vec3(0.0, 1.0, 0.0);
uniform float ring_high = 155.0;
uniform float ring_half = 1.2;
uniform float field_half = 7.5;  // kilometres from the middle of the battle to its edge
const float BRIGHTEST = 0.020;  // the glow of the streets under the fight gets no lighter than this: far less than a hull's grey
const float LAMPS = 0.42;        // the city is no rival of the battle over it: less than half of its light
const float AVENUE = 0.15, BLOCK = 0.27, LAMP = 0.040;  // under the fight, kilometres: from lamp to lamp on an avenue and between them, and how large a lamp is
uniform vec3 gold = vec3(1.0, 0.83, 0.57);
uniform vec3 white_light = vec3(1.0, 0.925, 0.77);  // the richest districts: a paler gold, never blue
void vertex() { v_dir = world_ray(VERTEX.xy, PROJECTION_MATRIX, INV_VIEW_MATRIX); POSITION = world_place(VERTEX.xy); }

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT / KM, d = normalize(v_dir), to = middle - eye;
	float along = dot(to, d), near2 = dot(to, to) - along * along, near = sqrt(near2), over = near - radius, px = max(length(fwidth(d)) * along * 0.7, 1e-5);
	float disc = clamp(0.5 - over / px, 0.0, 1.0);
	vec3 rim_n = normalize(d * along - to); float rim_day = smoothstep(-0.34, 0.42, dot(rim_n, day_from)), up = max(over, 0.0);
	// the air at the edge: a thin line of ivory, slate blue over it
	vec3 halo = (vec3(0.95, 0.84, 0.66) * exp(-up * 1.9) * 0.95 + vec3(0.26, 0.40, 0.62) * exp(-up * 0.62) * 0.55 + vec3(0.10, 0.17, 0.30) * exp(-up * 0.17) * 0.22) * (0.05 + rim_day) + gold * 0.05 * exp(-up * 0.8);
	if (disc <= 0.0) { ALBEDO = world_out(halo, FRAGCOORD.xy); ALPHA = clamp(halo.b * 5.0, 0.0, 1.0) * smoothstep(26.0, 3.0, over); if (ALPHA < 0.003) discard; }
	else {
		float t = along - sqrt(max(radius * radius - near2, 0.0)); vec3 n = (eye + d * t - middle) / radius; vec2 p = on_map(n), across_x = dFdx(p), across_y = dFdy(p); float slant = max(-dot(n, d), 0.04), nl = dot(n, day_from);
		float day = smoothstep(-0.02, 0.50, nl), night = 1.0 - 0.93 * smoothstep(-0.06, 0.20, nl);
		{ // the ring's shadow, a dark line through the morning
			float h = dot(n, ring_axis) * radius, sh = dot(day_from, ring_axis); vec3 q = n * radius - ring_axis * h, s = day_from - ring_axis * sh; float a = dot(s, s), b = dot(q, s), way = (-b + sqrt(max(b * b - a * (dot(q, q) - ring_high * ring_high), 0.0))) / a;
			float off = abs(h + way * sh), soft = 0.15 + way * 0.006 + px; day *= 1.0 - 0.88 * smoothstep(ring_half + soft, ring_half - soft, off);
		}
		vec4 w = texture(world_map, p / reach * 0.5 + 0.5), a = texture(grain, p * 0.045), k = texture(frost_map, p / tile, -0.8), k2 = texture(frost_map, vec2(p.y, -p.x) / tile * 2.7 + 0.31, -0.6), g = texture(gas_map, p * 0.013);
		float basin = smoothstep(0.42, 0.58, w.b), shore = clamp(1.0 - abs(w.b - 0.5) * 5.0, 0.0, 1.0), burn = w.g * (0.55 + 0.9 * a.r);
		// by day: pale roofs, avenues in shadow, basins like dark glass
		float quarter = texture(gas_map, p * 0.021 + 0.4).x, green = smoothstep(0.52, 0.70, texture(gas_map, p * 0.037 + 0.13).y);
		vec3 roofs = mix(vec3(0.15, 0.135, 0.12), vec3(0.50, 0.47, 0.41), clamp(k.a * 0.55 + 0.25 * a.r + 1.1 * (quarter - 0.45) + 0.25 * w.g, 0.0, 1.0)); roofs = mix(roofs, vec3(0.085, 0.105, 0.085), green * 0.6 * (1.0 - w.g)); roofs *= (1.0 - 0.55 * k.r) * (1.0 - 0.35 * k2.r) * (1.0 - 0.5 * w.r); vec3 water = vec3(0.012, 0.022, 0.036);
		vec3 c = mix(roofs, water, basin) * (vec3(1.0, 0.93, 0.82) * 1.5 * day + vec3(0.012, 0.018, 0.031));
		{ // the old seas by night: deep blue, the lamps of the shore lying on them
			float lights = textureLod(world_map, p / reach * 0.5 + 0.5, 5.2).g, near_ = textureLod(world_map, p / reach * 0.5 + 0.5, 3.0).r, wave = texture(grain, p * vec2(0.21, 0.31) + drift * 0.002).g; c += basin * night * (vec3(0.0036, 0.0082, 0.0170) * (0.6 + 0.8 * wave) + mix(gold, white_light, 0.4) * (0.05 * lights * lights + 0.30 * near_ * near_ * smoothstep(0.35, 0.65, wave))); }
		vec3 half_way = normalize(day_from - d); c += basin * vec3(0.62, 0.66, 0.70) * 0.20 * pow(max(dot(n, half_way), 0.0), 120.0) * smoothstep(-0.10, 0.15, nl);
		// its light: frost that grows inwards from the avenues
		vec3 ink = mix(gold, white_light, clamp(w.a + 0.25 * (k.b - 0.3), 0.0, 1.0)) * vec3(1.0, 0.93, 0.79);
		float fine_ = 0.80 * k.r + 0.55 * k.g + 1.5 * k.b + 0.45 * k2.r + 0.5 * k2.b, light = 1.10 * w.r * (0.22 + w.r) + burn * burn * (0.03 + 1.75 * fine_ * fine_) + 0.05 * k.b;
		light *= 1.0 - basin; light = max(light, 0.55 * w.r * basin); light += shore * (0.05 + 0.9 * k.b) * (0.3 + 0.7 * w.g); light /= 1.0 + 1.1 * light; // no star of streets outshines a ship
		c += mix(vec3(0.60, 0.72, 1.0) * dot(ink, vec3(0.33)), ink, smoothstep(0.02, 0.22, light)) * light * night * 1.65 * LAMPS;
		// thin cloud, lit from below by the lamps and at the edge by the day
		vec2 blow = vec2(drift * 0.0030, drift * 0.0010); vec4 m = texture(gas_map, p * 0.017 + blow * 0.017 + 0.21), m2 = texture(gas_map, p * 0.047 + blow * 0.05 + m.yx * 0.10), f = texture(grain, p * 0.085 + m.xy * 0.13);
		float thick = 0.55 * m.x + 0.29 * m2.x + 0.16 * f.r, cover = smoothstep(0.575, 0.74, thick), wide = textureLod(world_map, p / reach * 0.5 + 0.5, 4.5).g, dark = textureLod(world_map, p / reach * 0.5 + 0.5, 4.5).b;
		vec3 cloud = vec3(0.010, 0.014, 0.022) + vec3(0.95, 0.92, 0.88) * day * (0.45 + 0.9 * f.r) + mix(gold, white_light, 0.35) * 0.085 * wide * (1.0 - dark) * night * (0.4 + 1.0 * m2.x);
		c *= 1.0 - 0.45 * day * smoothstep(0.53, 0.70, 0.55 * texture(gas_map, (p + day_from.xz * 1.6) * 0.017 + blow * 0.017 + 0.21).x + 0.29 * m2.x + 0.16 * f.r); c = mix(c, cloud, cover * 0.85);
		c = mix(c, c * vec3(1.18, 0.90, 0.72) + vec3(0.020, 0.012, 0.008), exp(-pow((nl - 0.02) / 0.09, 2.0)) * 0.6); // the last light
		{ // where ships fight, softly over some four kilometres: the glow between the lamps goes out and single lamps stay, in the city's own gold (blue is the player, everywhere)
			vec2 at = eye.xz - d.xz * (eye.y / min(d.y, -0.02)); float fight = smoothstep(field_half * 1.02, field_half * 0.50, length(at)) * step(d.y, -0.02);
			c /= 1.0 + fight * max(c.r, max(c.g, c.b)) / BRIGHTEST;
			mat2 per = inverse(mat2(across_x, across_y)); float wide = max(LAMP / px, 0.75), lamps = 0.0; // in points of the picture: round, and never smaller than one
			for (int k_ = 0; k_ < 2; k_++) { // the avenues are strings of lamps, one beside the other; the blocks between them have a few, the richer the more
				float block = k_ == 0 ? AVENUE : BLOCK, many = k_ == 0 ? 0.95 * smoothstep(0.08, 0.36, w.r) : 0.48 * burn * burn + 0.13 * burn;
				vec2 cell = floor(p / block); vec3 h = fract(vec3(cell.xyx) * vec3(0.1031, 0.1030, 0.0973)); h += dot(h, h.yxz + 33.33); h = fract((h.xxy + h.yzz) * h.zyx);
				vec2 off = per * (p - (cell + 0.5 + 0.5 * (h.xy - 0.5)) * block);
				lamps += smoothstep(0.0, 0.10, many * (1.0 - basin) - h.z) * (0.08 + 0.26 * h.x + 1.1 * pow(h.y, 10.0)) * exp(-dot(off, off) / (wide * wide));
			}
			c += fight * night * (1.0 - 0.8 * cover) * smoothstep(0.10, 0.30, slant) * lamps * ink * LAMPS;
		}
		if (near2 < radius * radius) { // the two lowest layers of dust, behind the ring; the day at the edge of the world lights them
			float morning = 1.0 + 0.8 * smoothstep(-0.20, 0.35, nl); vec4 low = lay(vec4(c, 1.0), sheet_a, on_ball(eye, d, along, near2, radius + 4.0), 1.0, 0.12, 0.85, 0.0, vec3(0.046, 0.040, 0.038) * morning, vec3(0.135, 0.116, 0.100) * morning, 0.0); c = lay(low, sheet_b, on_ball(eye, d, along, near2, radius + 9.5), 1.0, -0.07, 0.90, 0.0, vec3(0.088, 0.060, 0.038) * morning, vec3(0.260, 0.182, 0.108) * morning, 0.35).rgb;
		}
		float air = 1.0 - exp(-0.060 / slant); c = mix(c, vec3(0.010, 0.015, 0.024) + vec3(0.012, 0.013, 0.014) * night + vec3(0.46, 0.50, 0.56) * smoothstep(-0.20, 0.45, nl) * 1.1, air);
		ALBEDO = world_out(mix(halo, c, disc), FRAGCOORD.xy); ALPHA = 1.0;
	}
}
