// Night Side: a round world under the field, all of it night. Streets and lamps at every size, clouds lit from below, dark seas, lightning; over its edge the air glows and the dawn waits.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/Battle/Space/Maps/sky_common.gdshaderinc"
uniform sampler2D world_map : repeat_disable, filter_linear_mipmap;  // r how densely people live, g roads, b land over sea
uniform sampler2D city_map : repeat_enable, filter_linear_mipmap;    // a piece of city: r streets, g lamps, b busy blocks
uniform sampler2D chain_map : repeat_disable, filter_linear_mipmap; uniform vec2 chain_at = vec2(0.0, -42.0); uniform float chain_reach = 62.0; // lamps in chains along roads and coasts
uniform sampler2D cut_map : repeat_disable, filter_linear;            // where the lamps are out
uniform vec3 fires[3];      // what burns at the edge of it: kilometres, how strong
uniform sampler2D weather_map : repeat_disable, filter_linear_mipmap;
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform vec3 middle = vec3(0.0, -184.0, 60.0); // kilometres
uniform float radius = 168.0;
uniform float reach = 118.0;
uniform vec3 dawn_at = vec3(-0.4, 0.0, -0.9);
uniform vec3 flashes[3];
// what a system says of its own world (Night.World); as they stand here: the city world of this place
uniform vec3 gold = vec3(1.0, 0.82, 0.58); uniform vec3 cream = vec3(1.0, 0.95, 0.86); // weak lamps, strong lamps
uniform vec3 sea_ink = vec3(0.0022, 0.0042, 0.0062); uniform vec3 soil_ink = vec3(0.0060, 0.0062, 0.0075); uniform vec3 high_ink = vec3(0.0060, 0.0062, 0.0075); uniform float shore = 0.5025; // its ground without light, and how high its sea stands
uniform float people = 1.0; uniform float every = 0.0; uniform float weather = 1.0; uniform float hilly = 0.0; uniform float frozen = 0.0; uniform float floats = 0.0; // how many lamps burn, whether it is built all over, how many clouds, whether its hills stand out in the moonlight, whether its sea is ice, whether its towns float
uniform vec3 veins = vec3(0.0); // glowing rock
uniform vec3 dawn_0 = vec3(3.6, 2.7, 2.0); uniform vec3 dawn_1 = vec3(1.15, 0.42, 0.40); uniform vec3 dawn_2 = vec3(0.16, 0.13, 0.30); uniform vec3 air_ink = vec3(0.030, 0.085, 0.085); uniform vec3 cloud_ink = vec3(0.0085, 0.0130, 0.0165);
const float KM = 22.2222;
void vertex() { VERTEX = half_place(UV); }

vec2 on_map(vec3 n, vec3 pole, vec3 ax, vec3 ay) { float c = dot(n, pole); vec2 s = vec2(dot(n, ax), dot(n, ay)); float l = max(length(s), 1e-5); return s / l * atan(l, c) * radius; }

// Lamps one by one: one to a cell at most, never smaller than a point of the screen; where cells get finer than a few points they are left to the glow. much: how many of them burn, 0 to 1. x: light, y: its warmth
vec2 lamps(vec2 p, float size, float px, float much) {
	vec2 g = p / size, i = floor(g), f = g - i; vec4 h = fract(sin(vec4(dot(i, vec2(127.1, 311.7)), dot(i, vec2(269.5, 183.3)), dot(i, vec2(419.2, 371.9)), dot(i, vec2(83.7, 547.3)))) * 43758.5453);
	vec2 e = (f - (0.28 + 0.44 * h.xy)) * size; float wide = max(px * 0.85, 0.045 * size); float lit = smoothstep(h.z, h.z + 0.08, much);
	return vec2(lit * (0.25 + 1.6 * h.w * h.w * h.w) * exp(-dot(e, e) / (wide * wide)) * smoothstep(3.6, 6.5, size / px), h.w);
}

// hills and valleys of bare ground in the light of the moon
float hills(vec2 p, vec4 soil) {
	vec2 to = normalize((sky_from * sun_dir).xz + 1e-4); vec4 a = texture(gas_map, (p + to * 1.6) * 0.031), b = texture(gas_map, p * 0.083 + 0.2), c = texture(gas_map, (p + to * 0.6) * 0.083 + 0.2);
	float lean = 1.5 * (soil.x - a.x) + 0.9 * (soil.z - a.z) + 0.8 * (b.x - c.x) + 0.45 * (b.z - c.z); return (0.55 + 0.75 * soil.x + 0.35 * (b.y - 0.5)) * clamp(1.0 + 1.5 * lean, 0.45, 1.9);
}

void fragment() {
	vec3 eye = sky_from * look_from / UNIT / KM, d = normalize(sky_from * half_ray(SCREEN_UV)), to = middle - eye; float along = dot(to, d), near2 = dot(to, to) - along * along, near = sqrt(near2);
	vec3 pole = -normalize(middle), ax = vec3(1.0, 0.0, 0.0), ay = cross(ax, pole); vec3 far = star_way(d.xz / -d.y); float px = 0.7071 * length(fwidth(far.xy));
	// the dawn: strongest where the sun waits behind the edge
	vec3 out_way = d * along - to; out_way = normalize(out_way - pole * dot(out_way, pole)); float side = dot(out_way, normalize(dawn_at - pole * dot(dawn_at, pole))), rising = 0.55 + 0.45 * smoothstep(0.0, 420.0, now), sun_side = exp(-max(0.0, 1.0 - side) * 7.0);
	vec3 c = vec3(0.0);
	float over = (near - radius); // how far over the ground this line passes
	vec2 q = far.xy; float many = far.z * crowd(q); vec3 s = stars(q * 26.0, px * 26.0, 0.55, 0.8, 1.0, many) + stars(q * 61.0 + 7.3, px * 61.0, 0.5, 0.3, 0.8, many) + stars(q * 9.0 + 3.1, px * 9.0, 0.35, 4.5, 1.5, many);
	vec4 far_gas = texture(gas_map, q * 0.45 + 0.3); s += vec3(0.010, 0.009, 0.016) * far_gas.x * far_gas.x + vec3(0.030, 0.022, 0.040) * pow(far_gas.y, 3.0) * smoothstep(0.35, 0.75, far_gas.x);
	if (over >= 0.0) c = s * smoothstep(0.5, 9.0, over);
	else {
		float t = along - sqrt(radius * radius - near2); vec3 g = eye + d * t, n = (g - middle) / radius; vec2 p = on_map(n, pole, ax, ay); float slant = max(-dot(n, d), 0.03);
		float t2 = along - sqrt((radius + 1.6) * (radius + 1.6) - near2); vec3 n2 = (eye + d * t2 - middle) / (radius + 1.6); vec2 p2 = on_map(n2, pole, ax, ay) + vec2(now * 0.012, now * 0.003);
		vec2 uv = p / reach * 0.5 + 0.5; vec4 w = texture(world_map, uv); float on = 1.0 - texture(cut_map, uv).r, chain = texture(chain_map, (p - chain_at) / chain_reach * 0.5 + 0.5).r * smoothstep(1.0, 0.90, max(abs(p.x - chain_at.x), abs(p.y - chain_at.y)) / chain_reach); float land = smoothstep(shore - 0.0125, shore + 0.0125, w.b), built = clamp(w.r * people, 0.0, 1.0) * mix(land, 1.0, max(floats, step(every, 0.0))), live = built * on;
		// ground and sea without light: slate, a breath of moonlight, the sea a little brighter towards the moon
		vec4 soil = texture(gas_map, p * 0.031); c = mix(sea_ink * mix(1.0, (0.35 + 1.2 * soil.x) * (1.0 - 0.55 * smoothstep(0.035, 0.0, abs(soil.z - 0.5))), frozen), mix(soil_ink, high_ink, smoothstep(0.42, 0.70, soil.z * 0.6 + soil.x * 0.4)) * (hilly > 0.0 ? hills(p, soil) : 0.4 + 1.3 * soil.x), land); live = clamp(live + every * on * land * smoothstep(0.25, 0.75, soil.y * 0.5 + soil.x * 0.5), 0.0, 1.0); float roads = on * w.g * people * max(land, floats);
		vec3 half_way = normalize(sky_from * sun_dir - d); c += (1.0 - land) * vec3(0.030, 0.042, 0.046) * pow(max(dot(n + (vec3(soil.x, 0.5, soil.y) - 0.5) * 0.10, half_way), 0.0), 60.0);
		c *= mix(1.0, 0.45, (1.0 - on) * people * land); // no glow of lamps lies in its air
		// light: lamps in points. How many burn says the map of the world: a lamp is lit where its own brightness reaches over what is missing there
		float wide = 157.0 * sqrt(length(dFdx(p)) * length(dFdy(p))); // lamps finer than a point of the screen become one glow
		vec2 a = p / 13.0, b = mat2(vec2(0.78, 0.625), vec2(-0.625, 0.78)) * p / 31.0 + 0.37; vec4 ca = texture(city_map, a, -0.4), cb = texture(city_map, b, -0.4);
		float D = clamp(live + 0.42 * roads, 0.0, 1.0), far_a = smoothstep(3.0, 9.0, wide), heart = smoothstep(0.35, 0.95, live);
		float lack = max(1.0 - 1.22 * sqrt(D), 0.04), near_a = smoothstep(lack, lack + 0.22, ca.r) * (0.25 + 1.5 * ca.r), all_a = pow(D, 1.4) * 1.3 * (0.3 + 2.4 * ca.r); float dots_a = mix(near_a, all_a, far_a) * smoothstep(0.02, 0.10, D);
		float dots_b = smoothstep(lack + 0.05, lack + 0.30, cb.r) * (0.4 + 1.6 * cb.r) * smoothstep(0.03, 0.12, D) * mix(0.45, 1.0, far_a);
		vec3 hue = mix(gold, cream, clamp(0.25 * cb.b + 0.75 * heart, 0.0, 1.0));
		// roads and streets carry lamps in rows, the hearts of the cities are full of them
		float point = 0.62 * (length(dFdx(p)) + length(dFdy(p))) * 0.5 + 0.38 * sqrt(length(dFdx(p)) * length(dFdy(p))), town = pow(clamp(live * 1.30, 0.0, 1.0), 1.25), road = smoothstep(0.10, 0.60, roads), street = smoothstep(0.30, 0.75, ca.r), many = clamp(town * (0.62 + 0.85 * street) + 0.75 * road * smoothstep(0.02, 0.10, live + 0.3 * roads), 0.0, 1.0) * max(land, floats);
		vec2 l1 = lamps(p + 0.37, 1.10, point, many * 0.75), l2 = lamps(p * mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)), 0.62, point, many), l3 = lamps(p * mat2(vec2(0.96, 0.28), vec2(-0.28, 0.96)) + 5.1, 0.34, point, many), l4 = lamps(p + 9.3, 0.19, point, many * 0.9);
		float all = l1.x * 1.9 + l2.x * 1.5 + l3.x * 1.1 + l4.x * 0.8; vec3 light = mix(gold, cream, clamp(0.2 + 0.8 * max(l1.y, l2.y), 0.0, 1.0)) * all * (3.3 + 2.0 * heart);
		vec3 web = hue * (dots_a * (1.3 + 3.0 * heart) * (0.5 + 0.9 * ca.b) + dots_b * (0.9 + 1.4 * heart)) + cream * (cb.g * 2.2 * smoothstep(0.18, 0.60, live) + ca.g * 2.6 * heart * (1.0 - 0.7 * far_a));
		light += web * (0.13 + 0.80 * smoothstep(0.08, 0.95, web.g)); // what lies between the lamps stays dark: only streets and hearts shine as one
		light += mix(gold, cream, 0.35 + 0.5 * soil.y) * chain * on * people * max(land, floats) * 3.8;
		c += vec3(0.013, 0.017, 0.023) * (1.0 - on) * people * max(land, floats) * (built * (0.25 + 2.2 * ca.r + 1.2 * ca.b) + 1.5 * chain + 0.5 * w.g); // where the lamps are out the moon still finds the roofs and the roads
		c += light * 1.25;
		for (int i = 0; i < 3; i++) if (fires[i].z > 0.0) { // pale yellow, never the enemy's orange; its smoke drifts off and takes the light of the fire along
			vec2 o = p - fires[i].xy; float r2 = dot(o, o); if (r2 > 30.0) continue; float lit = fires[i].z * land * smoothstep(0.0, 0.3, people), flicker = 0.78 + 0.22 * sin(now * (5.0 + float(i)) + float(i) * 2.4) * sin(now * 3.1 + float(i));
			vec2 lee = vec2(0.86, -0.51); vec4 curl = texture(gas_map, o * 0.21 + float(i) * 0.37 - lee * now * 0.010); float down = dot(o, lee), wide_ = 0.09 + 0.17 * max(down, 0.0), off = (dot(o, vec2(-lee.y, lee.x)) + (curl.x - 0.5) * 0.55 * max(down, 0.0)) / wide_, smoke = exp(-off * off) * smoothstep(-0.05, 0.25, down) * exp(-max(down, 0.0) * 0.42) * (0.35 + 1.1 * curl.y);
			c = mix(c, vec3(0.020, 0.023, 0.028) + vec3(0.34, 0.29, 0.20) * flicker * exp(-max(down, 0.0) * 1.15), clamp(smoke, 0.0, 1.0) * 0.75 * lit);
			c += (vec3(1.0, 0.92, 0.70) * 5.0 * exp(-r2 / (point * point * 0.7 + 0.004)) + vec3(0.105, 0.092, 0.062) * exp(-r2 * 5.0)) * lit * flicker; }
		{ float crack = smoothstep(0.030, 0.0, abs(soil.z - 0.5)) * smoothstep(0.45, 0.75, soil.y), hot = crack * crack + 0.6 * smoothstep(0.62, 0.80, soil.y) * smoothstep(0.55, 0.75, soil.x); c += veins * land * hot * (0.4 + 1.6 * hot); }
		c += vec3(0.85, 0.80, 0.70) * 0.35 * step(0.82, cb.g) * step(0.80, cb.b) * (1.0 - land); // lonely ships
		// clouds: they hide the lights and glow over them
		vec4 sky = texture(weather_map, p2 / reach * 0.5 + 0.5); vec4 fine = texture(gas_map, p2 * 0.075); float cover = clamp(sky.r * 1.15 + (fine.x - 0.5) * 0.7 * smoothstep(0.0, 0.3, sky.r), 0.0, 1.0); cover = clamp(max(cover, 0.35 * sky.g * fine.z * 2.0) * weather, 0.0, 1.0);
		vec2 uv2 = p2 / reach * 0.5 + 0.5 - vec2(now * 0.012, now * 0.003) / reach * 0.5; float below = min(textureLod(world_map, uv2, 4.5).r * mix(0.15, 1.0, on) * people + 0.4 * every, 1.0), glow = below * below * 0.55 + 0.6 * textureLod(world_map, uv2, 6.0).r * people * below;
		vec4 near_moon = texture(weather_map, (p2 + vec2(0.9, -1.1)) / reach * 0.5 + 0.5); float relief = clamp(0.5 + 1.6 * (sky.r - near_moon.r) + 0.6 * (fine.y - 0.5), 0.0, 1.0);
		vec3 cloud = cloud_ink * (0.15 + 1.9 * relief) + vec3(0.21, 0.190, 0.175) * glow * (0.45 + 0.9 * fine.x) * (0.6 + 0.4 * (1.0 - relief));
		for (int i = 0; i < 3; i++) if (flashes[i].z > 0.0) { vec2 o = p2 - flashes[i].xy; float r2 = dot(o, o); cloud += vec3(0.72, 0.70, 1.0) * flashes[i].z * (3.2 * exp(-r2 * 0.30) + 0.5 * exp(-r2 * 0.035)) * (0.3 + 1.1 * fine.x); }
		c = mix(c, cloud, cover * 0.93); c += vec3(0.90, 0.72, 0.60) * 0.009 * pow(textureLod(world_map, uv, 5.0).r * people, 1.5); // the air over the cities
		float air = 1.0 - exp(-0.10 / slant); c = mix(c, vec3(0.012, 0.018, 0.024) + vec3(0.36, 0.13, 0.16) * sun_side * rising * 0.55 * smoothstep(0.35, 0.05, slant), air);
	}
	// the glow of the air along the edge
	float up = max(over, 0.0), down = max(-over, 0.0);
	vec3 rim = (dawn_0 * exp(-up * 1.5) + dawn_1 * exp(-up * 0.55) + dawn_2 * exp(-up * 0.20)) * sun_side * rising * exp(-down * 1.1);
	rim += (air_ink * exp(-up * 0.45) * exp(-down * 0.5) + vec3(0.020, 0.075, 0.055) * exp(-pow((over - 5.5) / 0.7, 2.0))); // the thin green line of the night air
	c += rim;
	COLOR = sky_out(c);
}
