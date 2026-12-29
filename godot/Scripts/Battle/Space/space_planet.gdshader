// A planet or a moon far below the field (layers 3 and 4): a real ball, asked for along the line of sight. Its skin is finished (SpaceBackdrop.Ball: colours, the shading of its mountains, clouds); here come day, dusk and
// night, the shadows of its clouds, the thin line of air and its ring. Dots, because it belongs to the far distance.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec4 ball = vec4(0.0, -1600.0, 0.0, 600.0); // middle and radius, units
uniform vec3 map_x; uniform vec3 map_y; uniform vec3 map_z; // the map lies like this: z looks at the field
uniform float span = 3.0;
uniform sampler2D ground : repeat_disable, filter_linear_mipmap; // the root of its colour, and the light on its slopes
uniform sampler2D cover : repeat_disable, filter_linear_mipmap;  // clouds: how thick, and the light on them
uniform vec3 cloud_ink = vec3(0.8, 0.75, 0.7);
#ifdef BLOWN // a storm of dust over a system's own planet (SpaceBackdrop.Dust): how thick, the light on its heaps, how light it is itself, the thin dust over all of the world
uniform sampler2D storm : repeat_disable, filter_linear_mipmap; uniform vec3 sand; uniform vec3 sand_thin; uniform float sand_light = 1.0;
#endif
uniform vec3 air = vec3(0.4, 0.55, 0.52);
uniform float air_wide = 1.0;
uniform vec3 dusk = vec3(0.37, 0.06, 0.045);
uniform float bright = 1.0; uniform float quiet = 1.0; // quiet: SpaceMap.Quieter
uniform float dusk_wide = 0.32;
uniform float towns = 0.0;
uniform float lost = 0.0; // how far its night side runs out into the sky towards its edge: a dark disc with a clean edge reads as a circle drawn round the field
uniform float dot_size = 2.0;
#ifdef HOME // a system's own planet: SpaceSkin has painted it with the clouds' shadows on it, cover.b holds the lights of its towns (and its lava), cover.a how white they are
uniform vec3 lamp = vec3(1.0, 0.72, 0.42); uniform vec3 lamp_weak = vec3(1.0, 0.72, 0.42); uniform float lamps = 1.0; uniform float lava = 0.0; // of lava it is one glow, not lamps; lamp_weak: where few of them burn
uniform sampler2D ring_map : filter_linear_mipmap_anisotropic, repeat_enable; uniform vec3 turn_u; uniform vec3 turn_w; // round the ring
// Its towns lamp by lamp: a lamp to a cell, a point of the screen in size, and the cells always so wide that lamps stand apart, near and far. How many burn says the picture of the lights. x: light, y: how white it is
vec2 lamp_grid(vec2 u, float cells, float px) {
	vec2 g = u * cells, c = floor(g), all = vec2(0.0); uvec3 v = uvec3(uint(c.x + 4096.0), uint(c.y + 4096.0), uint(cells)) * uvec3(1664525u) + uvec3(1013904223u); v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; v ^= v >> uvec3(16u); v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; vec3 h = vec3(v & uvec3(0xffffu)) / 65535.0;
	vec2 at = 0.14 + 0.72 * h.xy; vec4 t = textureLod(cover, (c + at) / cells, 0.5); float much = t.b * t.b * 2.0; much *= 0.35 + 0.65 * smoothstep(0.1, 0.7, much);
	float on = smoothstep(h.z - 0.10, h.z + 0.10, min(much * 0.95, 0.95) - 0.04), near = length(g - c - at) / (cells * px);
	float big = fract(h.z * 7.13 + h.x); return vec2(on * smoothstep(1.25, 0.30, near) * (0.35 + 2.3 * big * big * big) * (0.45 + 0.75 * min(much, 1.3)), t.a);
}
vec2 lamps_at(vec2 u) {
	float px = max(length(dFdx(u)), length(dFdy(u))) * 0.75 + min(length(dFdx(u)), length(dFdy(u))) * 0.25, fit = log2(1.0 / (px * 4.4)), full = floor(fit), part = fit - full; vec2 a = lamp_grid(u, exp2(full), px), b = lamp_grid(u + 0.137, exp2(full + 1.0), px), k = lamp_grid(u + 0.271, exp2(full + 2.0), px);
	return vec2(a.x * (1.0 + 0.35 * part) + b.x * mix(0.42, 1.0, part) + k.x * 0.42 * part, max(a.y, max(b.y, k.y))); // the finer ones come up as one gets nearer
}
#endif
#if defined(HOME) || defined(OWN_DAY)
uniform vec3 day_from = vec3(-0.6, 0.3, -0.7); // its own day (SpacePlanet.Day), or the place's sun
#define sun_dir day_from
#endif
#ifdef SHONE
uniform vec3 shone; uniform vec3 shone_from; // light a wide bright thing beside it throws onto its night side (SpacePlanet.Shone), and from where
#endif
#ifdef HOME
uniform float torn = 0.0; // how far its clouds are opened: the thin ones go, the thick ones stay
uniform float drowned = 0.0; // how much of the place's own cloud drifts in front of it: there one sees that cloud and not the planet
#endif
#if defined(HOME) || defined(SEA)
uniform sampler2D wisps : repeat_enable, filter_linear_mipmap;
#endif
#ifdef SEA
const vec3 SEA_SHINES = vec3(0.008, 0.095, 0.064);
#endif
#ifdef SEA
uniform vec3 glint = vec3(0.165, 0.185, 0.190); uniform vec3 glint_rim = vec3(0.34, 0.31, 0.21); // the sun on the water, in the middle and where it breaks up
#endif
#ifdef STRUCK // something huge has fallen on it (SpacePlanet.Struck): a dark bruise, its clouds swept out into rings that stand still
uniform vec3 struck_at = vec3(0.0, 1.0, 0.0); uniform float struck_wide = 0.6; // straight up from the middle of the bruise; radians to its outermost ring
uniform sampler2D ripples : repeat_enable, filter_linear_mipmap;
void struck(vec3 n, vec3 sun, inout vec3 ground_ink, inout float cloud, inout float slope) {
	float far = acos(clamp(dot(n, struck_at), -1.0, 1.0)) / struck_wide; if (far > 1.8) return;
	vec3 e1 = normalize(cross(struck_at, abs(struck_at.y) < 0.9 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0))), e2 = cross(struck_at, e1); vec2 p = vec2(dot(n, e1), dot(n, e2)) / struck_wide, way = p / max(length(p), 1e-4);
	vec4 lie = texture(ripples, p * 0.36), fine = texture(ripples, p * 1.9 + 0.3), ray = texture(ripples, way * 0.13 + 0.2), dash = texture(ripples, way * 0.55 + p * 0.03); // where it lies; and what runs outward
	float a = far * (1.0 + 0.30 * (ray.x - 0.5)) + 0.16 * (lie.x - 0.5) + 0.022 * (fine.x - 0.5) + 0.018 * (dash.x - 0.5), high = 0.0, steep = 0.0;
	for (int i = 1; i < 3; i++) { // two rings (a third one farther in was louder than the moon that stands before it), each: a long thin rise, a steep front; here thick, there torn, no two alike
		float n0 = float(i), at = 0.38 + 0.24 * n0 + 0.045 * n0 * n0, x = a - at, there = texture(ripples, way * 0.09 + 0.37 * n0).y, wide = 0.012 + 0.040 * there; float strong = smoothstep(0.22, 0.58, there + 0.30 * (fine.y - 0.5) + 0.12) * (1.0 - 0.12 * n0), h = x > 0.0 ? exp(-x * x / 0.00045) : 0.86 * exp(x / wide) + 0.14 * exp(x / 0.09);
		high = max(high, h * strong); steep += (x > 0.0 ? -h * 1.8 : h * 0.35) * strong;
	}
	float swept = smoothstep(1.10, 1.02, a), core = smoothstep(0.80, 0.25, a + 0.34 * (fine.x - 0.5)), streak = smoothstep(0.50, 0.70, dash.x + 0.20 * (fine.y - 0.5)) * smoothstep(1.7, 0.6, far) * smoothstep(0.10, 0.35, far), under = smoothstep(1.7, 0.9, a);
	ground_ink = mix(ground_ink, dot(ground_ink, vec3(0.3, 0.5, 0.2)) * vec3(0.66, 0.68, 0.86), 0.7 * swept) * (1.0 - 0.78 * swept) * (1.0 - 0.80 * core) * (1.0 - 0.40 * streak);
	cloud = mix(cloud, max(cloud * 0.06, 0.40 * high * (0.25 + 0.65 * smoothstep(0.25, 0.65, fine.y)) * (1.0 - core)), swept); vec3 out_ = normalize(e1 * way.x + e2 * way.y); slope *= clamp(1.0 - 1.0 * steep * swept * dot(out_, sun), 0.30, 1.7) * (1.0 - 0.35 * under);
}
#endif
#if defined(RING) || defined(BAND)
uniform vec3 axis = vec3(0.0, 1.0, 0.0);
#endif
#ifdef RING
uniform vec4 ring = vec4(1.3, 2.2, 0.8, 0.0); // from, to (radii), how thick, another one
uniform vec3 ring_light; uniform vec3 ring_dark;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
// how much stuff there is so far out, and how light it is: many fine ringlets, a few gaps
vec2 ringlets(vec3 q) {
	float r = length(q), u = (r - ring.x) / (ring.y - ring.x);
	if (u <= 0.0 || u >= 1.0) return vec2(0.0);
#ifdef HOME
	return texture(ring_map, vec2(u, atan(dot(q, turn_w), dot(q, turn_u)) / 6.2831853 + 0.5)).rg;
#else
	float a = textureLod(noise, vec2(u * 0.9 + ring.w, 0.13 + ring.w), 0.0).r, b = textureLod(noise, vec2(u * 5.1 + ring.w, 0.57), 0.0).g, broad = smoothstep(0.0, 0.10, u) * smoothstep(1.0, 0.93, u);
	float gap = smoothstep(0.012, 0.022, abs(u - 0.62)) * smoothstep(0.004, 0.010, abs(u - 0.86));
	return vec2(clamp(broad * gap * (0.25 + 0.75 * smoothstep(0.30, 0.65, a)) * (0.65 + 0.5 * b), 0.0, 1.0) * ring.z, clamp(0.2 + 0.8 * a + 0.35 * (b - 0.5), 0.0, 1.0));
#endif
}
#endif
#ifdef BAND
// A ring that people have built round the planet, a band of steel with its flat side to the ground, and the cables that go up to it
uniform vec4 band = vec4(1.3, 0.02, 0.6, 0.0); // its radius and half its width (radii of the planet), its lights, how many cables
uniform vec2 cables; // how far out they end, where the first one stands round the axis
uniform vec3 band_hull = vec3(0.6); uniform vec3 band_light = vec3(1.0, 0.8, 0.5);
float in_shade(vec3 q) { float past = dot(q, sun_dir); return past < 0.0 ? 1.0 - smoothstep(0.97, 1.03, length(q - sun_dir * past)) : 0.0; }
// at: a spot of it (radii); up: how far across its width, -1 to 1; round: along it; n: the way this side looks
vec3 band_look(vec3 at, vec3 n, float up, float round_, vec3 light, float px) {
	float shade = in_shade(at), cells = band.x / band.y * 1.6, k = round_ * floor(cells * 3.14159) / 3.14159, plate = 0.75 + 0.5 * fract(sin(floor(k) * 12.9898) * 43758.5453), fine = smoothstep(0.5, 0.15, px * cells * 0.5);
	float seam = mix(1.0, smoothstep(0.0, 0.10, abs(fract(k) - 0.5)) * smoothstep(0.0, 0.10, abs(abs(up) - 0.55)), 0.4 * fine), windows = step(0.86, fract(sin(floor(k * 6.0) * 78.233 + floor(up * 4.0) * 37.7) * 43758.5453));
	return band_hull * mix(0.75, plate, fine) * seam * light * (0.03 + 0.85 * max(dot(n, sun_dir), 0.0) * (1.0 - shade)) + band_light * band.z * (0.02 + 0.22 * shade) * mix(0.25, windows, fine);
}
#endif
varying vec3 v_at;
#ifdef ROUND // a small moon stays a circle at the edge of the picture too, where a ball is pulled into an egg
varying vec2 v_disc;
#endif

void vertex() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT, to = eye - ball.xyz; float far = length(to), k = ball.w / far;
	vec3 z = to / far, x = normalize(cross(abs(z.y) < 0.95 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0), z)), y = cross(z, x);
	float wide = ball.w / sqrt(max(1.0 - k * k, 0.02)) * (1.0 + 0.05 * air_wide);
#ifdef RING
	wide = max(wide, ball.w * ring.y * (1.0 + k * ring.y));
#endif
#ifdef BAND
	{ float far_out = max(band.x + band.y, cables.x) * 1.02; wide = max(wide, ball.w * far_out * (1.0 + k * far_out)); }
#endif
#ifdef ROUND
	v_disc = VERTEX.xy * 1.05; v_at = ball.xyz + (INV_VIEW_MATRIX[0].xyz * v_disc.x + INV_VIEW_MATRIX[1].xyz * v_disc.y) * ball.w;
#else
	v_at = ball.xyz + (x * VERTEX.x + y * VERTEX.y) * wide;
#endif
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(v_at * UNIT, 1.0));
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION.z = POSITION.w * 0.99999;
#else
	POSITION.z = POSITION.w * 0.00001;
#endif
}

vec2 on_map(vec3 n) { vec3 l = vec3(dot(n, map_x), -dot(n, map_y), dot(n, map_z)); return l.xy * sqrt(2.0 / max(1.0 + l.z, 0.05)) / span + 0.5; }

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT, d = normalize(v_at - eye), oc = (eye - ball.xyz) / ball.w; // counted in its radii
#ifdef ROUND
	d = normalize(-oc); vec3 right = normalize(INV_VIEW_MATRIX[0].xyz - d * dot(INV_VIEW_MATRIX[0].xyz, d)); vec3 near = right * v_disc.x + cross(right, d) * v_disc.y; float b = -length(oc), off = length(near), px = max(fwidth(off), 1e-6);
#else
	float b = dot(oc, d); vec3 near = oc - d * b; float off = length(near), px = max(fwidth(off), 1e-6);
#endif
	float disc = clamp((1.0 - off) / px + 0.5, 0.0, 1.0), h = sqrt(max(1.0 - off * off, 0.0));
	vec3 n = normalize(near - d * h);
	vec2 u = on_map(n);
	vec4 g = texture(ground, u);
#ifdef HOME
	vec4 cl;
	if (torn > 0.0) { // the thin sheets go; a front is broad and soft and thins out towards its rim, where land and sea shine through: an even sheet with a sharp torn edge looks like paper
		vec2 broad = texture(wisps, u * 2.6 + 0.31, 2.6).xy, fine = texture(wisps, u * 7.0 + broad * 0.15, 1.8).xy, at = u + ((broad - 0.5) * 0.07 + (fine - 0.5) * 0.012) * torn; // read blurred: sharp, one point of it is three dots wide, and the rims became brown crumbs
		cl = texture(cover, at, 1.5); float wide = texture(cover, at, 4.5).r, thick = 0.30 * cl.r + 0.70 * wide + 0.9 * (broad.x - 0.5) + 0.55 * (fine.x - 0.5);
		cl.r = 0.60 * smoothstep(0.50 * torn, 1.45, thick); cl.g *= 0.62 + 0.55 * thick;
	} else cl = texture(cover, u);
#elif defined(CLOUDS)
	vec2 cl = texture(cover, u).rg;
#endif
	float nl = dot(n, sun_dir), day = smoothstep(-0.05, dusk_wide, nl) * (0.30 + 0.70 * clamp(nl * 1.15, 0.0, 1.0));
	vec3 light = sun_colour * 2.3 * bright * quiet;
#ifdef SEA // the water's share of this spot; what it lays on the land's side of the shore is the white of the surf
	float water = smoothstep(0.78, 0.97, g.a); g.a = mix(min(g.a / 0.75, 1.0), 0.5, smoothstep(0.76, 0.85, g.a));
#endif
	vec3 c = g.rgb * g.rgb; float slope = mix(1.0, g.a * 2.0, 0.9);
#ifdef HOME
	if (torn > 0.0) c /= 1.0 + 1.6 * dot(c, vec3(0.3, 0.6, 0.1)); // pale land and ice under a fight: about half as bright, green and sea stay
#endif
#ifdef STRUCK
#if defined(CLOUDS) || defined(HOME)
	struck(n, sun_dir, c, cl.r, slope);
#else
	float over_it = 0.0; struck(n, sun_dir, c, over_it, slope);
#endif
#endif
#ifdef LAVA
	float hot = smoothstep(0.55, 0.9, c.r) * smoothstep(0.2, 0.35, c.g); vec3 shines = c * hot * 0.55;
#endif
#if defined(CLOUDS) && !defined(HOME)
	vec3 flat_sun = sun_dir - n * nl;
	float shadow = texture(cover, on_map(normalize(n + flat_sun * 0.014))).r; // the clouds stand a little way over the ground
	c *= 1.0 - 0.72 * shadow * (1.0 - cl.r);
#endif
#ifdef BARE // a moon without air: its light and its shadows are painted (SpaceMoonSkin)
	day = g.a * g.a; slope = 1.0;
#endif
#ifdef BLOWN
	vec4 blown = texture(storm, u); float ground_light = dot(c, vec3(0.2126, 0.7152, 0.0722)); // thin dust takes a world's strong colours and leaves its light and its dark
	c = mix(c, sand_thin * (0.20 * sand_light + 1.3 * ground_light / (1.0 + 1.5 * ground_light)), max(blown.a, smoothstep(0.25, 0.6, ground_light)));
#endif
	c *= light * day * slope;
#ifdef SEA // the sun lies on the water: one long light towards the sun, silver white in the middle, gold where it breaks up, and it breaks up along the crests of the swell; it ends at the shore
	vec3 h2 = normalize(sun_dir - d), side = normalize(cross(sun_dir, vec3(0.0, 1.0, 0.0)) + 1e-5); vec2 q = vec2(dot(n, cross(side, sun_dir)), dot(n, side)); float fine = fwidth(q.x) * 520.0;
	if (water > 0.5 && dot(h2, n) > 0.72) { // elsewhere it is not to be seen
		vec3 on = normalize(sun_dir - n * nl + 1e-5); vec2 sway = textureLod(wisps, q * 1.3 + 0.4, 3.0).xy - 0.5; // the swell lies on the world: long crests, square to the light and never quite straight
		float a = dot(h2, on) / 0.18, b = dot(h2, cross(n, on)) / (0.072 + 0.022 * sway.x), far = a * a + b * b; q.x += 0.03 * sway.y;
		float wave = q.x * 520.0 + 2.2 * sin(q.y * 23.0 + 1.0) + 1.5 * sin(q.y * 61.0 - q.x * 37.0) + 1.4 * sin(q.x * 83.0 + q.y * 19.0); // long crests
		float core = exp(-5.0 * far), wide = exp(-1.7 * far), crest = pow(0.5 + 0.5 * sin(wave), 3.0) * (0.45 + 0.55 * sin(q.x * 71.0 - q.y * 57.0)) * smoothstep(3.2, 1.6, fine); // a small smooth core; round it only the crests catch the sun, and all the water about shines, reefs and all, while the land stays dark
		vec3 shine = (1.6 * c + vec3(0.016, 0.034, 0.038)) * exp(-0.22 * far) + glint * core + mix(glint_rim, glint, smoothstep(0.35, 0.80, wide)) * wide * (0.42 * crest) + vec3(0.050, 0.078, 0.082) * wide;
#if defined(CLOUDS) || defined(HOME)
		shine *= 1.0 - 0.9 * cl.r; // not through a cloud
#endif
		c += shine * smoothstep(0.50, 0.90, water) * smoothstep(-0.02, 0.10, nl) * quiet;
	}
#endif
#if defined(CLOUDS) || defined(HOME)
	c = mix(c, cloud_ink * light * day * mix(1.0, cl.g * 2.0, 0.75), cl.r * 0.92);
#endif
#ifdef BLOWN
	c = mix(c, sand * sand_light * blown.b * 2.0 * light * day * mix(1.0, blown.g * 2.0, 0.9), blown.r);
#endif
	float rim = 1.0 - h; // 0 in the middle of the disc, 1 at its edge
#ifndef BARE
	c = mix(c, c * (dusk * 2.4 + 0.35), exp(-pow((nl - 0.05) / 0.08, 2.0)) * 0.7); // the last light is red
#endif
#ifdef AIR
	float seen = smoothstep(-0.18, 0.30, nl);
	c += air * light * seen * (0.05 * rim + 0.50 * pow(rim, 5.0)) ;
#endif
	c += vec3(0.0016, 0.0019, 0.0022) * (0.5 + g.g); // its night is dark, but it is there
#ifdef SHONE
	float night = smoothstep(0.12, -0.10, nl), towards = 0.5 + 0.5 * dot(n, shone_from);
	c += shone * night * (0.35 + 1.3 * g.rgb * g.rgb) * towards * towards * towards; // round: brightest where it faces that light
	c += shone * night * (0.35 * pow(rim, 3.0) + 2.6 * pow(rim, 14.0)) * (0.35 + 0.65 * towards); // its air: a thin line all along the edge
#endif
#ifdef LAVA
	c += shines;
#endif
#ifdef SEA // the shallows shine by themselves, cold and green: one sees it where the sun is weak, brightest at night along the shores
	{ vec3 bed = g.rgb * g.rgb; float shoal = water * smoothstep(0.045, 0.16, bed.g - 0.6 * bed.r), weak = smoothstep(0.55, -0.10, nl);
		vec2 slow = texture(wisps, u * 3.1 + 0.2, 2.0).xy - 0.5; float swarm = texture(wisps, u * 6.0 + slow * 0.55, 2.0).x; // it drifts in broad soft swarms, thick along the shores, gone farther out
		float shore = 0.5 * smoothstep(1.0, 0.72, texture(ground, u, 3.5).a) + 0.5 * smoothstep(1.0, 0.76, texture(ground, u, 5.5).a); // how near the land is: the same picture read blurred
		float drift = smoothstep(0.30, 0.68, swarm), much = shoal * (0.07 + shore * (0.25 + 1.15 * shore) * (0.14 + 1.05 * drift * drift));
		c += mix(SEA_SHINES, vec3(0.048, 0.175, 0.125), shore * shore) * much * (0.12 + 0.88 * weak)
#if defined(CLOUDS) || defined(HOME)
			* (1.0 - 0.8 * cl.r)
#endif
			; }
#endif
	if (towns > 0.0) { float t = textureLod(ground, u * 7.3 + 0.17, 0.0).a; c += vec3(1.0, 0.86, 0.60) * towns * smoothstep(0.56, 0.66, t) * smoothstep(0.02, -0.12, nl) * 0.30 * g.r; }
#ifdef HOME
	vec2 lit = lamps_at(u); float glow = cl.b * cl.b * 2.0; vec3 pale = vec3(1.0, 0.95, 0.88);
	vec3 few = mix(lamp_weak, lamp, smoothstep(0.03, 0.35, glow)), shines = (mix(few, pale, smoothstep(0.25, 0.75, max(cl.a, 0.25 * lit.x))) * lit.x + lamp * glow * 0.035 + mix(lamp, pale, 0.5) * smoothstep(0.55, 1.7, glow) * 0.22) * lamps * smoothstep(0.10, -0.08, nl);
	shines = mix(shines, mix(vec3(0.20, 0.016, 0.010), vec3(0.95, 0.80, 0.52), smoothstep(0.45, 1.25, glow)) * glow * 0.45, lava); c += shines; // lava: dark red where it cools, pale yellow in the middle
#endif
	float a = disc * (1.0 - lost * smoothstep(0.12, -0.30, nl) * smoothstep(0.25, 1.0, off));
#ifdef HOME
	a = max(a, disc * clamp(dot(shines, vec3(1.0)) * 1.5, 0.0, 1.0)); // where the night side runs out into the sky its lights stay
#endif
#ifdef AIR
	{ // the thin line of air, on the day side only
		float up = max(off - 1.0, 0.0) / (0.011 * air_wide); vec3 e = near / max(off, 1e-4);
		float there = smoothstep(-0.25, 0.45, dot(e, sun_dir)), lit = there;
#ifdef SHONE
		vec3 cold = shone * 2.2 * (0.35 + 0.65 * (0.5 + 0.5 * dot(e, shone_from))) * (1.0 - there); lit = max(there, 0.6);
#else
		const vec3 cold = vec3(0.0);
#endif
		float glow = exp(-up * 1.5) * lit * (1.0 - disc) * step(up, 6.0);
		c = mix(c, air * light * 0.85 * there + cold, 1.0 - disc); a = max(a, glow * 0.85);
	}
#endif
#ifdef RING
	float dn = dot(d, axis), t = -dot(oc, axis) / (abs(dn) < 1e-4 ? 1e-4 : dn); vec3 q = oc + d * t;
	{ // its shadow on the planet
		float s = -dot(n, axis) / (abs(dot(sun_dir, axis)) < 1e-3 ? 1e-3 : dot(sun_dir, axis));
		if (s > 0.0) c *= 1.0 - 0.75 * ringlets(n + sun_dir * s).x;
	}
	vec2 rg = ringlets(q);
	if (rg.x > 0.0 && (off > 1.0 || t < -b - h)) {
		float past = dot(q, sun_dir), beside = length(q - sun_dir * past), lit = past < 0.0 ? smoothstep(0.97, 1.03, beside) : 1.0; // it lies in the planet's shadow
		vec3 rc = mix(ring_dark, ring_light, rg.y) * light * (0.04 + 0.75 * lit);
#ifdef HOME
		rc *= 0.48; // it may lie under half the field
#endif
		c = mix(c, rc, a > 0.0 ? clamp(rg.x / max(rg.x + a * (1.0 - rg.x), 1e-4), 0.0, 1.0) : 1.0); a = rg.x + a * (1.0 - rg.x);
	}
#endif
#ifdef BAND
	{
		float a1 = dot(oc, axis), a2 = dot(d, axis); vec3 op = oc - axis * a1, dp = d - axis * a2; float thick = band.y * 0.8, A = max(dot(dp, dp), 1e-6), B = dot(op, dp), wide_px = px * 0.5, planet_at = off < 1.0 ? -b - h : 1e6;
		// the inner side across from us, then the flat side, then the outer side towards us
		float inner = band.x - thick, outer = band.x + thick, qi = B * B - A * (dot(op, op) - inner * inner), qo = B * B - A * (dot(op, op) - outer * outer);
		if (qi > 0.0) { float t1 = (-B + sqrt(qi)) / A, up = a1 + a2 * t1; if (t1 > 0.0 && t1 < planet_at) { vec3 q = oc + d * t1; vec3 out_way = normalize(q - axis * up); float there = clamp((max(band.y, wide_px) - abs(up)) / px + 0.5, 0.0, 1.0); vec3 look = band_look(q, -out_way, up / band.y, atan(dot(q, turn_w), dot(q, turn_u)), light, px); c = mix(c, look, there); a = max(a, there); } }
		{ float side = -sign(a2) * band.y, t2 = (side - a1) / (abs(a2) < 1e-4 ? 1e-4 : a2); vec3 q = oc + d * t2; float r2 = length(q - axis * side), foot = px / max(abs(a2), 0.15); if (t2 > 0.0 && t2 < planet_at) { float there = clamp((thick - abs(r2 - band.x)) / foot + 0.5, 0.0, 1.0) * step(1e-5, band.x); c = mix(c, band_look(q, axis * sign(side), (r2 - band.x) / thick, atan(dot(q, turn_w), dot(q, turn_u)), light, px) * 0.9, there); a = max(a, there); } }
		if (qo > 0.0) { float t0 = (-B - sqrt(qo)) / A, up = a1 + a2 * t0; if (t0 > 0.0 && t0 < planet_at) { vec3 q = oc + d * t0; vec3 out_way = normalize(q - axis * up); float there = clamp((max(band.y, wide_px) - abs(up)) / px + 0.5, 0.0, 1.0); c = mix(c, band_look(q, out_way, up / band.y, atan(dot(q, turn_w), dot(q, turn_u)), light, px), there); a = max(a, there); } }
		int n_cables = int(band.w + 0.5); for (int i = 0; i < 4; i++) { // a cable is far thinner than a point: it is drawn as a faint line
			if (i >= n_cables) break; float turn = cables.y + 6.2831853 * float(i) / float(n_cables); vec3 way = turn_u * cos(turn) + turn_w * sin(turn); float along = dot(way, d), s = clamp((dot(way, -oc) + along * dot(oc, d)) / max(1.0 - along * along, 1e-4), 0.99, cables.x); vec3 spot = way * s; float t = dot(spot - oc, d), miss = length(oc + d * t - spot);
			if (t < planet_at + 0.02) { float there = clamp(1.2 - miss / px, 0.0, 1.0) * 0.6; c = mix(c, band_hull * light * 0.35 * (1.0 - in_shade(spot)) + band_light * band.z * 0.12, there); a = max(a, there); }
		}
	}
#endif
#ifdef HOME
	if (drowned > 0.0) { vec2 q = d.xz / -d.y; vec4 m = texture(wisps, q * 0.80 + 0.11), k = texture(wisps, q * 2.3 + m.xy * 0.35); a *= 1.0 - drowned * smoothstep(0.34, 0.64, m.x * 0.6 + k.x * 0.4); }
#endif
	if (a < 0.004) discard;
	if (quiet < 1.0) c = mix(c, vec3(dot(c, vec3(0.3, 0.6, 0.1))), 0.9 - 0.9 * quiet); // and greyer: the enemy's orange is to be the warmest thing in the picture
#ifndef NO_DOTS
	ALBEDO = dots_stored(c, FRAGCOORD.xy, dot_size, 15.0);
#else
	ALBEDO = stored(c);
#endif
	ALPHA = a;
}
