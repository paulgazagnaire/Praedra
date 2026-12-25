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
uniform vec3 air = vec3(0.4, 0.55, 0.52);
uniform float air_wide = 1.0;
uniform vec3 dusk = vec3(0.37, 0.06, 0.045);
uniform float bright = 1.0;
uniform float dusk_wide = 0.32;
uniform float towns = 0.0;
uniform float lost = 0.0; // how far its night side runs out into the sky towards its edge: a dark disc with a clean edge reads as a circle drawn round the field
uniform float dot_size = 2.0;
#ifdef HOME // a system's own planet: SpaceSkin has painted it with the clouds' shadows on it, cover.b holds the lights of its towns (and its lava), cover.a how white they are
uniform vec3 lamp = vec3(1.0, 0.72, 0.42); uniform float lamps = 1.0; uniform float lava = 0.0; // of lava it is one glow, not lamps
uniform sampler2D ring_map : filter_linear_mipmap, repeat_enable; uniform vec3 turn_u; uniform vec3 turn_w; // round the ring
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
#ifdef RING
uniform vec3 axis = vec3(0.0, 1.0, 0.0);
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
varying vec3 v_at;

void vertex() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT, to = eye - ball.xyz; float far = length(to), k = ball.w / far;
	vec3 z = to / far, x = normalize(cross(abs(z.y) < 0.95 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0), z)), y = cross(z, x);
	float wide = ball.w / sqrt(max(1.0 - k * k, 0.02)) * (1.0 + 0.05 * air_wide);
#ifdef RING
	wide = max(wide, ball.w * ring.y * (1.0 + k * ring.y));
#endif
	v_at = ball.xyz + (x * VERTEX.x + y * VERTEX.y) * wide;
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
	float b = dot(oc, d); vec3 near = oc - d * b; float off = length(near), px = max(fwidth(off), 1e-6);
	float disc = clamp((1.0 - off) / px + 0.5, 0.0, 1.0), h = sqrt(max(1.0 - off * off, 0.0));
	vec3 n = normalize(near - d * h);
	vec2 u = on_map(n);
	vec4 g = texture(ground, u);
#ifdef HOME
	vec4 cl = texture(cover, u);
#endif
	float nl = dot(n, sun_dir), day = smoothstep(-0.05, dusk_wide, nl) * (0.30 + 0.70 * clamp(nl * 1.15, 0.0, 1.0));
	vec3 light = sun_colour * 2.3 * bright;
	vec3 c = g.rgb * g.rgb; float slope = mix(1.0, g.a * 2.0, 0.9);
#ifdef LAVA
	float hot = smoothstep(0.55, 0.9, c.r) * smoothstep(0.2, 0.35, c.g); vec3 shines = c * hot * 0.55;
#endif
#if defined(CLOUDS) && !defined(HOME)
	vec2 cl = texture(cover, u).rg;
	vec3 flat_sun = sun_dir - n * nl;
	float shadow = texture(cover, on_map(normalize(n + flat_sun * 0.014))).r; // the clouds stand a little way over the ground
	c *= 1.0 - 0.72 * shadow * (1.0 - cl.r);
#endif
	c *= light * day * slope;
#if defined(CLOUDS) || defined(HOME)
	c = mix(c, cloud_ink * light * day * mix(1.0, cl.g * 2.0, 0.75), cl.r * 0.92);
#endif
	float rim = 1.0 - h; // 0 in the middle of the disc, 1 at its edge
	c = mix(c, c * (dusk * 2.4 + 0.35), exp(-pow((nl - 0.05) / 0.08, 2.0)) * 0.7); // the last light is red
#ifdef AIR
	float seen = smoothstep(-0.18, 0.30, nl);
	c += air * light * seen * (0.05 * rim + 0.50 * pow(rim, 5.0)) ;
#endif
	c += vec3(0.0016, 0.0019, 0.0022) * (0.5 + g.g); // its night is dark, but it is there
#ifdef LAVA
	c += shines;
#endif
	if (towns > 0.0) { float t = textureLod(ground, u * 7.3 + 0.17, 0.0).a; c += vec3(1.0, 0.86, 0.60) * towns * smoothstep(0.56, 0.66, t) * smoothstep(0.02, -0.12, nl) * 0.30 * g.r; }
#ifdef HOME
	vec2 lit = lamps_at(u); float glow = cl.b * cl.b * 2.0; vec3 pale = vec3(1.0, 0.95, 0.88);
	vec3 shines = (mix(lamp, pale, smoothstep(0.25, 0.75, max(cl.a, 0.25 * lit.x))) * lit.x + lamp * glow * 0.035 + mix(lamp, pale, 0.5) * smoothstep(0.55, 1.7, glow) * 0.22) * lamps * smoothstep(0.10, -0.08, nl);
	shines = mix(shines, mix(vec3(0.20, 0.016, 0.010), vec3(0.95, 0.80, 0.52), smoothstep(0.45, 1.25, glow)) * glow * 0.45, lava); c += shines; // lava: dark red where it cools, pale yellow in the middle
#endif
	float a = disc * (1.0 - lost * smoothstep(0.12, -0.30, nl) * smoothstep(0.25, 1.0, off));
#ifdef HOME
	a = max(a, disc * clamp(dot(shines, vec3(1.0)) * 1.5, 0.0, 1.0)); // where the night side runs out into the sky its lights stay
#endif
#ifdef AIR
	{ // the thin line of air, on the day side only
		float up = max(off - 1.0, 0.0) / (0.011 * air_wide); vec3 e = near / max(off, 1e-4);
		float there = smoothstep(-0.25, 0.45, dot(e, sun_dir)), glow = exp(-up * 1.5) * there * (1.0 - disc) * step(up, 6.0);
		c = mix(c, air * light * 0.85 * there, 1.0 - disc); a = max(a, glow * 0.85);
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
		c = mix(c, rc, a > 0.0 ? clamp(rg.x / max(rg.x + a * (1.0 - rg.x), 1e-4), 0.0, 1.0) : 1.0); a = rg.x + a * (1.0 - rg.x);
	}
#endif
	if (a < 0.004) discard;
#ifndef NO_DOTS
	ALBEDO = dots_stored(c, FRAGCOORD.xy, dot_size, 15.0);
#else
	ALBEDO = stored(c);
#endif
	ALPHA = a;
}
