// First light: a round world under the ships, all of it night, its cities lit; over its edge the air glows and the sun waits. In front of the stars, behind everything that has a shape, stands the game's name.
// The maps are those of the battle over the night side (NightLights); past their rim they are laid on mirrored, so that the ships may fly on for ever.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D world_map : repeat_disable, filter_linear_mipmap;  // r how densely people live, g roads, b land over sea
uniform sampler2D city_map : repeat_enable, filter_linear_mipmap;    // a piece of city: r streets, g lamps, b busy blocks
uniform sampler2D weather_map : repeat_disable, filter_linear_mipmap;
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform vec3 middle = vec3(0.0, -184.0, 60.0); // kilometres from the eye
uniform float radius = 168.0;
uniform float reach = 118.0;              // the maps' rim, from their middle
uniform vec3 sun_at = vec3(0.2, -0.1, -0.9);
uniform float now = 0.0;
uniform vec2 flown = vec2(0.0);                 // kilometres over the map
const float CROWD = 1.6, LIGHTS = 0.9, HAZE = 0.1; // how many live here, how bright they light it, how far the dawn reaches into the sky
uniform sampler2D title_map : repeat_disable, filter_nearest; // the game's name, a point for a dot
uniform ivec2 title_at = ivec2(74, 40);
void vertex() {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION = vec4(VERTEX.xy, 0.999995, 1.0);
#else
	POSITION = vec4(VERTEX.xy, 0.000005, 1.0);
#endif
}
vec3 hash3(vec2 p) { vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return fract((q.xxy + q.yzz) * q.zyx); }
vec2 on_map(vec3 n, vec3 pole, vec3 ax, vec3 ay) { float c = dot(n, pole); vec2 s = vec2(dot(n, ax), dot(n, ay)); float l = max(length(s), 1e-5); s = s / l * atan(l, c) * radius; return s + flown; }
vec2 fold(vec2 p) { return 1.0 - abs(mod(p / reach * 0.5 + 0.5, 2.0) - 1.0); }
vec2 lamps(vec2 p, float size, float px, float much) {
	vec2 g = p / size, i = floor(g), f = g - i; vec4 h = fract(sin(vec4(dot(i, vec2(127.1, 311.7)), dot(i, vec2(269.5, 183.3)), dot(i, vec2(419.2, 371.9)), dot(i, vec2(83.7, 547.3)))) * 43758.5453);
	vec2 e = (f - (0.28 + 0.44 * h.xy)) * size; float wide = max(px * 0.85, 0.045 * size); float lit = smoothstep(h.z, h.z + 0.08, much);
	return vec2(lit * (0.25 + 1.6 * h.w * h.w * h.w) * exp(-dot(e, e) / (wide * wide)) * smoothstep(3.6, 6.5, size / px), h.w);
}
void fragment() {
	vec4 r4 = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, 0.5, 1.0); vec3 d = normalize((INV_VIEW_MATRIX * vec4(r4.xyz / r4.w, 0.0)).xyz);
	vec3 to = middle; float along = dot(to, d), near2 = dot(to, to) - along * along, near = sqrt(max(near2, 0.0)), over = near - radius;
	vec3 pole = -normalize(middle), ax = vec3(1.0, 0.0, 0.0), ay = normalize(cross(ax, pole)); ax = cross(pole, ay);
	float to_sun = max(dot(d, sun_at), 0.0);
	// where along the edge the dawn stands
	vec3 out_way = d * along - to; out_way = normalize(out_way); vec3 s_out = sun_at * dot(to, sun_at) - to; s_out = normalize(s_out); float side = dot(out_way, s_out), sun_side = exp(-(1.0 - side) * 26.0) + 0.35 * exp(-(1.0 - side) * 7.0);
	vec3 c = vec3(0.0);
	if (over >= 0.0) {
		vec2 px = FRAGCOORD.xy; vec3 h = hash3(floor(px)); float star = step(0.9965, h.x); float big = h.y * h.y * h.y * h.y;
		vec4 g1 = texture(gas_map, d.xy * 0.55 + 0.21), g2 = texture(gas_map, d.xy * 1.3 + 0.57); float band = exp(-pow(dot(d, normalize(vec3(0.35, 0.92, 0.12))) - 0.10, 2.0) * 30.0);
		c += (vec3(0.0010, 0.0016, 0.0045) * (0.5 + g1.x) + vec3(0.016, 0.022, 0.060) * band * pow(g1.x, 1.8) * (0.3 + g2.x) * 1.6);
		c += star * mix(vec3(1.0, 0.90, 0.80), vec3(0.75, 0.86, 1.0), h.z) * (0.16 + 3.0 * big) * smoothstep(2.0, 14.0, over);
	} else {
		float t = along - sqrt(radius * radius - near2); vec3 g = d * t, n = (g - middle) / radius; vec2 p = on_map(n, pole, ax, ay); float slant = max(-dot(n, d), 0.02);
		float t2 = along - sqrt((radius + 1.6) * (radius + 1.6) - near2); vec3 n2 = (d * t2 - middle) / (radius + 1.6); vec2 p2 = on_map(n2, pole, ax, ay) + vec2(now * 0.012, now * 0.003);
		vec4 w = texture(world_map, fold(p)); float live = clamp(w.r * CROWD, 0.0, 1.0), land = smoothstep(0.49, 0.515, w.b); vec4 soil = texture(gas_map, p * 0.031);
		c = mix(vec3(0.0026, 0.0050, 0.0100), vec3(0.0070, 0.0085, 0.0130) * (0.4 + 1.3 * soil.x), land);
		float wide = 157.0 * sqrt(length(dFdx(p)) * length(dFdy(p))); vec2 a = p / 13.0, b = mat2(vec2(0.78, 0.625), vec2(-0.625, 0.78)) * p / 31.0 + 0.37; vec4 ca = texture(city_map, a, -0.4), cb = texture(city_map, b, -0.4);
		float D = clamp(live + 0.42 * w.g, 0.0, 1.0), far_a = smoothstep(3.0, 9.0, wide), heart = smoothstep(0.35, 0.95, live);
		// a net of streets, thin and bright, black between them; the hearts of the cities burn cream, the rest gold
		float lack = mix(0.92, 0.46, sqrt(D)), net_a = smoothstep(lack, lack + 0.16, ca.r) * (0.35 + 1.4 * ca.r), net_b = smoothstep(lack + 0.04, lack + 0.22, cb.r) * (0.4 + 1.5 * cb.r), far_net = pow(D, 1.8) * 1.1 * (0.2 + 1.9 * ca.r);
		vec3 gold = vec3(1.0, 0.76, 0.44), cream = vec3(1.0, 0.93, 0.80), hue = mix(gold, cream, clamp(0.25 * cb.b + 0.75 * heart, 0.0, 1.0));
		float point = 0.62 * (length(dFdx(p)) + length(dFdy(p))) * 0.5 + 0.38 * sqrt(length(dFdx(p)) * length(dFdy(p))), town = pow(clamp(live * 1.15, 0.0, 1.0), 1.3), road = smoothstep(0.10, 0.60, w.g), street = smoothstep(0.30, 0.75, ca.r), many = clamp(town * (0.35 + 0.75 * street) + 0.85 * road * smoothstep(0.02, 0.10, live + 0.3 * w.g), 0.0, 1.0) * land;
		vec2 l0 = lamps(p + 1.7, 2.9, point, many * 0.8), l1 = lamps(p + 0.37, 1.60, point, many * 0.8), l2 = lamps(p * mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)), 0.95, point, many), l3 = lamps(p * mat2(vec2(0.96, 0.28), vec2(-0.28, 0.96)) + 5.1, 0.55, point, many);
		float all = l0.x * 3.4 + l1.x * 2.6 + l2.x * 2.0 + l3.x * 1.4; vec3 light = mix(gold, cream, clamp(0.1 + 0.9 * max(l1.y, l2.y), 0.0, 1.0)) * all * (2.6 + 2.8 * heart);
		light += hue * mix(net_a * (0.7 + 1.5 * heart) + net_b * (0.4 + 0.8 * heart), far_net * 0.9, far_a) * smoothstep(0.04, 0.16, D) + gold * road * 0.10 * smoothstep(0.02, 0.10, live + 0.3 * w.g); c += light * LIGHTS;
		vec4 sky = texture(weather_map, fold(p2)); vec4 fine = texture(gas_map, p2 * 0.075); float cover = clamp(sky.r * 1.15 + (fine.x - 0.5) * 0.7 * smoothstep(0.0, 0.3, sky.r), 0.0, 1.0); cover = max(cover, 0.35 * sky.g * fine.z * 2.0);
		vec2 uv2 = fold(p2); float below = textureLod(world_map, uv2, 3.5).r, glow = below * below * 0.55 + 0.6 * textureLod(world_map, uv2, 5.0).r * below;
		vec4 near_sun = texture(weather_map, fold(p2 + vec2(1.2, 1.6))); float relief = clamp(0.5 + 1.6 * (sky.r - near_sun.r) + 0.6 * (fine.y - 0.5), 0.0, 1.0);
		vec3 cloud = vec3(0.010, 0.016, 0.030) * (0.15 + 1.9 * relief) + vec3(0.21, 0.190, 0.175) * glow * (0.45 + 0.9 * fine.x) * (0.6 + 0.4 * (1.0 - relief)) * LIGHTS;
		// towards the sun the high clouds catch the first light
		float low = smoothstep(0.30, 0.02, slant) * sun_side; cloud += vec3(1.05, 0.55, 0.50) * low * (0.15 + 1.6 * relief);
		c = mix(c, cloud, cover * 0.93);
		float air = 1.0 - exp(-0.10 / slant); c = mix(c, vec3(0.012, 0.022, 0.045) + vec3(0.55, 0.20, 0.26) * sun_side * smoothstep(0.45, 0.03, slant), air);
	}
	float up = max(over, 0.0), down = max(-over, 0.0);
	vec3 rim = (vec3(6.0, 4.8, 3.6) * exp(-up * 1.1) + vec3(1.60, 0.62, 0.60) * exp(-up * 0.36) * HAZE + vec3(0.26, 0.20, 0.46) * exp(-up * 0.13) * HAZE) * sun_side * exp(-down * 1.1);
	rim += vec3(0.045, 0.085, 0.170) * exp(-up * 0.35) * exp(-down * 0.5) * (0.6 + 0.9 * exp(-(1.0 - side) * 3.0)); // the thin blue line of the night air
	c += rim + (vec3(1.0, 0.86, 0.72) * pow(to_sun, 900.0) * 5.0 + vec3(0.62, 0.30, 0.34) * pow(to_sun, 90.0) * 0.55 + vec3(0.16, 0.12, 0.26) * pow(to_sun, 14.0) * 0.35 * HAZE);
	ivec2 q = ivec2(FRAGCOORD.xy) - title_at, big = textureSize(title_map, 0);
	if (q.x >= 0 && q.y >= 0 && q.x < big.x && q.y < big.y && texelFetch(title_map, q, 0).r > 0.5) { float f = smoothstep(0.35, 1.0, float(q.y) / float(big.y)); ALBEDO = to_linear(mix(vec3(1.0), vec3(0.56, 0.63, 0.82), f)) * STORE; }
	else ALBEDO = stored(c);
}
