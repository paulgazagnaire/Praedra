// First light: Charter behind the ships, one city from pole to pole, turning; over its edge the air glows and the sun waits. In front of the stars, behind everything that has a shape, stands the game's name.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
// CharterGlobe, unrolled: how bright the avenues are; and the ground: r how much light a district burns, g how deep in an old sea (0.5: the shore), b gold (0) to white (1), alpha how near the middle of its district
uniform sampler2D avenue_map : repeat_enable, filter_linear_mipmap;
uniform sampler2D ground_map : repeat_enable, filter_linear_mipmap;
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform vec3 middle = vec3(0.0, -184.0, 60.0); // kilometres from the eye
uniform float radius = 140.0;
uniform float belt = 0.5585;                   // how far the maps reach to both sides of the ring (radians)
uniform mat3 turn = mat3(1.0);                 // from the window's space to the globe's own: it turns
uniform vec3 sun_at = vec3(0.2, -0.1, -0.9);
uniform float now = 0.0;
uniform sampler2D title_map : repeat_disable, filter_nearest; // the game's name, a point for a dot
uniform ivec2 title_at = ivec2(74, 40);
const vec3 GOLD = vec3(1.0, 0.73, 0.36), WHITE = vec3(0.95, 0.96, 0.98);
const float BLOCKS = 518.0; // of streets, once round the world
void vertex() {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION = vec4(VERTEX.xy, 0.999995, 1.0);
#else
	POSITION = vec4(VERTEX.xy, 0.000005, 1.0);
#endif
}
vec3 hash3(vec2 p) { vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return fract((q.xxy + q.yzz) * q.zyx); }
vec2 on_belt(vec3 q) { return vec2(atan(q.z, q.x) / TAU + 0.5, 0.5 - asin(clamp(q.y, -1.0, 1.0)) / (2.0 * belt)); }
// the same without a seam where the belt closes: of two ways to count, the one that does not jump here
vec2 seamless(vec2 u) { float v = fract(u.x + 0.5) - 0.5; return vec2(fwidth(u.x) <= fwidth(v) + 1e-6 ? u.x : v, u.y); }
vec4 round_map(sampler2D m, vec3 q, float often) { vec3 w = q * q; w *= w; w /= w.x + w.y + w.z; return texture(m, q.yz * often) * w.x + texture(m, q.zx * often + 0.37) * w.y + texture(m, q.xy * often + 0.71) * w.z; }
// lamps: one in every square of that size (kilometres), as many of them lit as there are people; px: how much of the ground a dot covers
vec2 lamps(vec2 p, float size, float px, float much) {
	vec2 g = p / size, i = floor(g), f = g - i; vec4 h = fract(sin(vec4(dot(i, vec2(127.1, 311.7)), dot(i, vec2(269.5, 183.3)), dot(i, vec2(419.2, 371.9)), dot(i, vec2(83.7, 547.3)))) * 43758.5453);
	vec2 e = (f - (0.28 + 0.44 * h.xy)) * size; float wide = max(px * 0.55, 0.045 * size); float lit = smoothstep(h.z, h.z + 0.08, much);
	return vec2(lit * (0.25 + 1.6 * h.w * h.w * h.w) * exp(-dot(e, e) / (wide * wide)) * smoothstep(3.2, 6.0, size / px), h.w);
}
// the net of small streets between the avenues, so many blocks once round the world: how near the next street is, gone where a block is smaller than a few dots; px: how much of a block a dot covers; many: how many of the blocks have streets
float streets(vec2 uv, float blocks, float px, float many) {
	vec2 g = uv * vec2(blocks, blocks * 2.0 * belt / TAU), i = floor(g), f = g - i; float a = 9.0, b = 9.0, own = 0.0;
	for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { vec2 o = vec2(float(x), float(y)); vec3 h = hash3(vec2(mod(i.x + o.x, blocks), i.y + o.y)); float d = length(o + 0.12 + 0.76 * h.xy - f); if (d < a) { b = a; a = d; own = h.z; } else b = min(b, d); }
	return (1.0 - smoothstep(0.0, max(px * 1.1, 0.10), b - a)) * smoothstep(0.32, 0.12, px) * step(own, many);
}
void fragment() {
	vec4 r4 = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, 0.5, 1.0); vec3 d = normalize((INV_VIEW_MATRIX * vec4(r4.xyz / r4.w, 0.0)).xyz);
	vec3 to = middle; float along = dot(to, d), near2 = dot(to, to) - along * along, near = sqrt(max(near2, 0.0)), over = near - radius;
	float to_sun = max(dot(d, sun_at), 0.0);
	// where along the edge the dawn stands
	vec3 out_way = normalize(d * along - to), s_out = normalize(sun_at * dot(to, sun_at) - to); float side = dot(out_way, s_out), sun_side = exp(-(1.0 - side) * 26.0) + 0.35 * exp(-(1.0 - side) * 7.0);
	vec3 c = vec3(0.0);
	if (over >= 0.0) {
		vec3 h = hash3(floor(FRAGCOORD.xy)); float star = step(0.9965, h.x), big = h.y * h.y * h.y * h.y;
		vec4 g1 = texture(gas_map, d.xy * 0.55 + 0.21), g2 = texture(gas_map, d.xy * 1.3 + 0.57); float band = exp(-pow(dot(d, normalize(vec3(0.35, 0.92, 0.12))) - 0.10, 2.0) * 30.0);
		c += vec3(0.0010, 0.0016, 0.0045) * (0.5 + g1.x) + vec3(0.016, 0.022, 0.060) * band * pow(g1.x, 1.8) * (0.3 + g2.x) * 1.6;
		c += star * mix(vec3(1.0, 0.90, 0.80), vec3(0.75, 0.86, 1.0), h.z) * (0.16 + 3.0 * big) * smoothstep(2.0, 14.0, over);
	} else {
		float t = along - sqrt(radius * radius - near2); vec3 n = (d * t - middle) / radius, q = turn * n; float slant = max(-dot(n, d), 0.02), fine = min(length(dFdx(q)), length(dFdy(q))) * radius;
		vec2 uv = seamless(on_belt(q)), p = uv * vec2(TAU, 2.0 * belt) * radius; vec4 g = texture(ground_map, uv), soil = round_map(gas_map, q, 4.3); float line = texture(avenue_map, uv, -0.5).r, deep = g.g, dry = 1.0 - smoothstep(0.495, 0.505, deep);
		vec3 ink = mix(GOLD, WHITE, clamp(0.85 * g.b + 0.6 * g.a, 0.0, 1.0));
		// the ground between the avenues is never quite dark; the old seas are
		float burn = g.r * (0.6 + 0.8 * soil.x), much = clamp(burn * 0.95 + 0.5 * line, 0.0, 1.0);
		c = mix(vec3(0.0022, 0.0045, 0.0100), vec3(0.0060, 0.0070, 0.0095) + ink * burn * (0.084 + 0.525 * burn), dry);
		vec2 l0 = lamps(p + 1.7, 2.9, fine, much * 0.7), l1 = lamps(p + 0.37, 1.60, fine, much * 0.8), l2 = lamps(p * mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)), 0.95, fine, much), l3 = lamps(p * mat2(vec2(0.96, 0.28), vec2(-0.28, 0.96)) + 5.1, 0.55, fine, much);
		float block = TAU * radius / BLOCKS, net = streets(uv, BLOCKS, fine / block, 1.0) + 0.55 * streets(uv, BLOCKS * 2.5, fine / block * 2.5, 0.65);
		float px = max(fwidth(deep), 0.004), shore = clamp(1.4 - abs(deep - 0.475) / (px * 0.9), 0.0, 1.0) * step(deep, 0.5);
		vec3 light = mix(ink, WHITE, 0.6 * max(l1.y, l2.y)) * (l0.x * 3.2 + l1.x * 2.4 + l2.x * 1.8 + l3.x * 1.2) + ink * net * burn * (0.5 + 4.5 * burn) + WHITE * g.a * g.a * 1.6;
		c += light * dry + ink * line * (0.59 + 5.15 * line) + ink * shore * (0.25 + 0.9 * g.r) * smoothstep(0.02, 0.10, g.r);
		// thin cloud, lit from below, blown a little faster than the ground turns
		float a = now * 0.0016; vec3 q2 = vec3(q.x * cos(a) - q.z * sin(a), q.y, q.x * sin(a) + q.z * cos(a)); vec4 m = round_map(gas_map, q2, 1.9), m2 = round_map(gas_map, q2, 6.1); float cover = smoothstep(0.52, 0.72, 0.62 * m.x + 0.38 * m2.x), under = textureLod(ground_map, on_belt(q2), 4.0).r, low = smoothstep(0.30, 0.02, slant) * sun_side;
		c = mix(c, vec3(0.010, 0.014, 0.024) + mix(GOLD, WHITE, 0.3) * 0.16 * under * (0.4 + m2.x) + vec3(1.05, 0.66, 0.46) * low * (0.15 + 1.4 * m2.y), cover * 0.85);
		float air = 1.0 - exp(-0.10 / slant); c = mix(c, vec3(0.018, 0.022, 0.038) + GOLD * 0.02 + vec3(0.62, 0.34, 0.20) * sun_side * smoothstep(0.45, 0.03, slant), air);
	}
	float up = max(over, 0.0), down = max(-over, 0.0);
	vec3 rim = (vec3(6.0, 4.9, 3.5) * exp(-up * 1.1) + vec3(0.128, 0.069, 0.035) * exp(-up * 0.36) + vec3(0.192, 0.128, 0.218) * exp(-up * 0.13)) * sun_side * exp(-down * 1.1);
	rim += (vec3(0.20, 0.17, 0.12) * exp(-up * 1.2) + vec3(0.050, 0.085, 0.150) * exp(-up * 0.35)) * exp(-down * 0.5) * (0.6 + 0.9 * exp(-(1.0 - side) * 3.0)); // the thin line of the night air: ivory, slate blue over it
	c += rim + vec3(1.0, 0.88, 0.70) * pow(to_sun, 900.0) * 5.0 + vec3(0.273, 0.176, 0.097) * pow(to_sun, 90.0) + vec3(0.038, 0.027, 0.045) * pow(to_sun, 14.0);
	ivec2 q = ivec2(FRAGCOORD.xy) - title_at, big = textureSize(title_map, 0);
	if (q.x >= 0 && q.y >= 0 && q.x < big.x && q.y < big.y && texelFetch(title_map, q, 0).r > 0.5) { float f = smoothstep(0.35, 1.0, float(q.y) / float(big.y)); ALBEDO = to_linear(mix(vec3(1.0), vec3(0.56, 0.63, 0.82), f)) * STORE; }
	else ALBEDO = stored(c);
}
