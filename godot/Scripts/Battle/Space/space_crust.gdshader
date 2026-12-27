// A plate of a harvested world (SpacePlate): old ground under ash on top, its layers on the sides, one side cut clean by the machine and still warm deep down. It fades into the gas below, as a rock does.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_seen.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
#include "res://Scripts/Battle/Space/space_sun_at.gdshaderinc"
uniform sampler2D steel : repeat_enable, filter_linear_mipmap; // SpaceLook.Noise: cloud, fine, grain, scratches
uniform float sun_strength = 5.0;
uniform vec3 ash = vec3(0.150, 0.134, 0.104);
uniform vec3 soil = vec3(0.026, 0.022, 0.019);
uniform vec3 clay = vec3(0.250, 0.190, 0.100);
uniform vec3 stone = vec3(0.078, 0.070, 0.062);
uniform vec3 rust = vec3(0.120, 0.056, 0.030);
uniform vec3 pale = vec3(0.430, 0.365, 0.220);   // thin bright seams between the dark ones
uniform vec3 ember = vec3(1.00, 0.110, 0.030);   // what still glows, dark red
uniform float glows = 0.8;
uniform float seams = 1.0;                       // how much of it is thin lines between the layers; 0: only a dull breath of red, deep down
uniform vec3 straw = vec3(0.50, 0.385, 0.150);   // wheat that nobody cut
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform float fog_far = 0.0018;
uniform float fog_from = 160.0;
uniform float sink = 0.10;
uniform float deep_from = 1e6;     // DEEP: far below the ships it fades into the haze: from this many units under them, all gone at the second
uniform float deep_gone = 2e6;
uniform vec3 deep_ink = vec3(0.02);
uniform float deep_least = 0.4;
uniform vec4 deep_world = vec4(0.0);  // the world it floats over (its middle and its radius, units): where one looks past that world there is no bright air behind the piece, only the dark
varying vec3 v_p;
varying vec3 v_world;
varying vec3 v_albedo;
varying vec3 v_sky;
varying vec3 v_gas_dark;
varying vec3 v_gas_lit;
varying float v_sunk;
varying float v_shade;
varying float v_day; // how much of the sun it takes: torn earth is darker than the ground on its back, or a side in full sun is a pale wall and hides the town

float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
void vertex() {
	v_p = VERTEX / UNIT; v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT;
#ifdef DEEP
	{ // the camera's far end lies nearer than the deepest of them: behind it they keep their order, squeezed into the last bit of depth
		vec4 seen = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); POSITION = PROJECTION_MATRIX * seen;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
		POSITION.z = min(POSITION.z, POSITION.w * (0.99998 - 0.4 / max(-seen.z, 1.0)));
#else
		POSITION.z = max(POSITION.z, POSITION.w * (0.00002 + 0.4 / max(-seen.z, 1.0)));
#endif
	}
#endif
}

void fragment() {
	float top = step(0.5, COLOR.b); vec3 n0 = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), flat_n = normalize(cross(dFdx(v_world), dFdy(v_world))); if (dot(flat_n, CAMERA_POSITION_WORLD / UNIT - v_world) < 0.0) flat_n = -flat_n;
	n0 = normalize(mix(mix(n0, flat_n, 0.85), n0, top)); // broken stone has flat faces, the old ground is soft
	vec3 p = v_p; float px = max(length(dFdx(p)), length(dFdy(p))), deep = COLOR.r, cut = (1.0 - top) * step(0.75, COLOR.g), town = (1.0 - top) * (step(0.95, COLOR.g) + step(0.1, COLOR.g) * step(COLOR.g, 0.5)), ledge = (1.0 - top) * smoothstep(0.55, 0.85, n0.y) * (1.0 - smoothstep(0.25, 0.50, deep)); vec2 q = top > 0.5 ? UV : vec2(UV.x, p.y);
	vec4 B = vec4(0.0), F = texture(steel, p.xz * 0.19); float id = 0.0, f = 0.0, g = 0.0, fade = 0.0, bites = 0.0; vec3 c = vec3(0.0); // a face is ground or side all over: only the one is worked out
	if (top < 0.5) {
	vec4 A = texture(steel, q * vec2(0.055, 0.21)), W = texture(steel, vec2(UV.x * 0.012, 0.31)); B = texture(steel, q * vec2(0.21, 0.55) + 0.3);
	// the layers: thick dark ones, thin bright ones; some grow thicker on their way and others pinch out
	float y = p.y + (W.r - 0.5) * 2.2 + (A.r - 0.5) * 0.5 + (texture(steel, vec2(UV.x * 0.019, p.y * 0.055) + 0.7).r - 0.5) * 2.0, l = y / 0.46; id = floor(l); f = fract(l); float hard = h1(vec2(id, 4.0)), kind = h1(vec2(id, 11.0));
	c = kind < 0.42 ? stone : kind < 0.68 ? soil * 1.7 : kind < 0.80 ? clay * 0.8 : kind < 0.90 ? rust : pale * 0.85; c *= (0.70 + 0.55 * hard) * (0.62 + 0.80 * B.r) * mix(1.0, 0.35, (1.0 - smoothstep(0.0, 0.10 + px * 2.0, f)) * clamp(0.10 / px, 0.0, 1.0));
	c = mix(c, stone * (0.45 + 0.6 * B.r), smoothstep(0.30, 0.62, deep)); c = mix(soil * (0.8 + 0.8 * F.g), c, smoothstep(0.030, 0.070, deep + 0.030 * (B.g - 0.5)));
	c *= mix(1.0, 0.22, smoothstep(0.50, 0.80, deep)); // charred where it hung over the fire
	if (town > 0.5) { // what the town had under it: cellars, and here and there a tunnel, cut open. UV.y: how deep under the ground, units
		float below = UV.y, clear = clamp(0.16 / px, 0.0, 1.0); vec2 r = vec2(UV.x / 0.62, below / 0.30 - 0.25), cell = floor(r), e = abs(fract(r) - 0.5) * vec2(0.62, 0.30); float there = step(0.0, r.y) * step(h1(cell + 3.0), 0.46 - 0.11 * cell.y), in_it = min(0.27 - e.x, 0.115 - e.y);
		c = mix(c, vec3(0.215, 0.195, 0.150) * (0.6 + 0.6 * B.r), there * clear * 0.85); c = mix(c, vec3(0.004), there * clear * smoothstep(-0.5 * px, 0.5 * px, in_it));
		float at_t = floor(UV.x / 9.0), off = length(vec2(UV.x - (at_t + 0.3 + 0.4 * h1(vec2(at_t, 5.0))) * 9.0, below - 2.3 - 0.9 * h1(vec2(at_t, 6.0)))), tunnel = step(h1(vec2(at_t, 8.0)), 0.6);
		c = mix(c, vec3(0.215, 0.195, 0.150), tunnel * clear * smoothstep(0.46 + px, 0.46, off)); c = mix(c, vec3(0.003), tunnel * clear * smoothstep(0.36 + px, 0.36, off));
	}
	// the machine's teeth: grooves that run down at a slant, deep in some passes and hardly there in others, and a polished band at each pass
	bites = smoothstep(0.40, 0.64, texture(steel, vec2(UV.x * 0.021, 0.77)).r); g = UV.x + p.y * 0.35 + 1.8 * (texture(steel, vec2(UV.x * 0.043, p.y * 0.02)).r - 0.5); fade = clamp(0.25 / px, 0.0, 1.0); float groove = abs(sin(g / 0.6)); c = mix(c, c * (0.70 + 0.45 * groove), cut * fade * bites); c = mix(c, vec3(0.30, 0.27, 0.21), cut * 0.35 * smoothstep(0.55, 0.8, B.b));
	}
	// the ground: black ash in drifts, pale where the wind has swept it
	float swept = smoothstep(0.36, 0.70, 0.55 * F.r + 0.45 * texture(steel, UV * 0.043 + 0.2).r); vec3 gr = mix(soil * 1.3, ash, 0.10 + 0.80 * swept) * (0.65 + 0.70 * F.g);
	if (top > 0.5 && COLOR.g > 0.5) { // the pattern of old fields: it runs on from one plate to the next
		vec2 r = mat2(vec2(0.978, -0.208), vec2(0.208, 0.978)) * UV, size = vec2(4.6, 3.4); r.x += 1.1 * h1(vec2(floor(r.y / 3.4), 3.0)); vec2 cell = floor(r / size), e = fract(r / size); float cutting = h1(cell + 7.0), at_x = 0.30 + 0.4 * h1(cell + 11.0), at_y = 0.30 + 0.4 * h1(cell + 13.0);
		if (cutting < 0.75) { float side = step(at_x, e.x); e.x = side > 0.5 ? (e.x - at_x) / (1.0 - at_x) : e.x / at_x; size.x *= side > 0.5 ? 1.0 - at_x : at_x; cell += side * 0.37; } if (cutting > 0.35) { float side = step(at_y, e.y); e.y = side > 0.5 ? (e.y - at_y) / (1.0 - at_y) : e.y / at_y; size.y *= side > 0.5 ? 1.0 - at_y : at_y; cell += side * 0.19; }
		float tone_of = h1(cell), sown = step(0.52, h1(cell + 31.0));
		gr = mix(gr, straw * (0.50 + 0.75 * F.g) * (0.65 + 0.55 * tone_of), sown * (0.86 - 0.60 * swept)); float line = min(min(e.x, 1.0 - e.x) * size.x, min(e.y, 1.0 - e.y) * size.y), rows = 0.5 + 0.5 * sin((tone_of > 0.5 ? r.x : r.y) * 42.0); gr *= mix(1.0, (0.55 + 0.75 * tone_of) * mix(0.40, 1.0, smoothstep(0.04, 0.10 + px, line)) * mix(1.0, 0.82 + 0.30 * rows, clamp(0.05 / px, 0.0, 1.0)), 1.0 - 0.35 * swept); }
	c = mix(c, gr, top); c = mix(c, ash * (0.45 + 0.7 * F.g), 0.75 * ledge * (0.4 + 0.6 * swept)); // ash on the ledges
	v_albedo = c;
	vec3 wn = n0; { float a0 = mix(1.1 * B.r + 0.6 * B.g, 1.5 * F.r + 0.7 * F.g, top), k = clamp(0.10 / px, 0.0, 1.0); vec2 s = vec2(dFdx(a0), dFdy(a0)); wn = normalize(n0 - (normalize(dFdx(v_world) + 1e-6) * s.x + normalize(dFdy(v_world) + 1e-6) * s.y) * 1.2 * k); if (cut > 0.5) wn = normalize(wn + normalize(cross(vec3(0.0, 1.0, 0.0), n0) + 1e-5) * cos(g / 0.6) * sign(sin(g / 0.6)) * 0.32 * fade * bites); }
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
	float open = mix(0.08, 1.0, COLOR.a); v_shade = sun_at(v_world, n0); v_day = mix(0.62, 1.0, top);
	v_sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) * open * clamp(1.0 + 0.6 * dot(wn, sun_dir), 0.4, 1.7);
#ifndef NO_FIRE_LIGHT
	v_sky += fire_on_stone(field_light(v_world.xz + wn.xz * 4.0).rgb) * 0.32 * clamp(0.75 - 0.5 * wn.y, 0.0, 1.0);
#endif
	// what still glows: thin lines between two layers, deep down, broken here and there
	vec3 hot = vec3(0.0); if (top < 0.5) { float seam = step(0.60, h1(vec2(id, 23.0))) * smoothstep(0.10, 0.42, deep) * smoothstep(0.44, 0.62, texture(steel, vec2(UV.x * 0.05, id * 0.37)).r) * (0.45 + 0.55 * cut), at = abs(f - 0.06) * 0.46, wide = max(0.028, px * 0.7);
	hot = ember * (seam * (exp(-at * at / (wide * wide)) * clamp(0.040 / px, 0.25, 1.0) * 2.4 * seams + exp(-at * 9.0) * 0.16) + mix(0.16, 0.05, seams) * smoothstep(mix(0.45, 0.75, seams), 1.0, deep) * (0.25 + 1.3 * smoothstep(0.35, 0.70, B.r))) * glows; }
	v_gas_dark = v_gas_lit = vec3(0.0); v_sunk = 0.0;
	float above = smoothstep(0.55, 0.74, INV_VIEW_MATRIX[2].y); v_sky *= mix(1.0 - 0.80 * (1.0 - top) * smoothstep(0.35, 0.75, deep), 1.0, above); // seen low from the side, as a fight opens, there is no gas under it: it is solid down to its keel, and darker than the sky behind it
#ifndef DEEP
	v_shade *= mix(1.0 - (1.0 - top) * smoothstep(0.55, 0.80, deep), 1.0, above); // no shadow is kept for what lies so deep under the gas (sun_at)
#endif
#ifdef DEEP
	float gone = mix(deep_least, 1.0, smoothstep(deep_from, deep_gone, -v_world.y)); gone = mix(gone, 1.0, 0.92 * (1.0 - top) * smoothstep(0.10, 0.80, deep)); // the haze stands in front of its lower half
	gone *= mix(0.55, 1.0, above);
	vec3 ink = deep_ink;
	if (deep_world.w > 0.0) { vec3 d = normalize(v_world - CAMERA_POSITION_WORLD / UNIT), to = deep_world.xyz - CAMERA_POSITION_WORLD / UNIT; float past = length(to - d * dot(to, d)) - deep_world.w; ink *= mix(0.16, 1.0, exp(-max(past, 0.0) * 0.016)); }
	v_albedo *= 0.55;
#endif
#if defined(BEHIND) && defined(DEEP) // in the small picture (SpaceBehind) no lamp shines: the sun is worked out here, and the gas comes when that picture is laid under the ships
	ALBEDO = vec3(0.0); EMISSION = mix(v_albedo * (sun_colour * sun_strength * max(dot(wn, sun_dir), 0.0) * v_shade * v_day + v_sky) + hot, ink, gone);
#else
	float far_off = clamp(0.03 + (length(VERTEX) / UNIT - fog_from) * fog_far, 0.0, 0.42);
	if (v_world.y < gas_y + 9.0 || far_off > 0.031) {
		vec3 dark, lit; float cover;
		gas_behind(FRAGCOORD.xy, dot_size, dark, lit, cover); v_gas_dark = dark; v_gas_lit = lit; // the very gas that lies in front of this spot
#ifdef DEEP
		v_gas_dark = mix(ink, dark, cover); v_gas_lit = mix(ink, lit, cover); v_sunk = gone + (1.0 - gone) * cover;
#else
		v_sunk = max((1.0 - exp(-max(gas_y + 1.7 - v_world.y, 0.0) * sink)) * above, far_off) * cover;
#endif
	}
	ALBEDO = vec3(1.0); EMISSION = given(hot * (1.0 - v_sunk));
#endif
}

void light() {
	float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	if (LIGHT_IS_DIRECTIONAL) {
		vec3 c = v_albedo * (sun_colour * sun_strength * nl * ATTENUATION * v_shade * v_day + v_sky), g = mix(v_gas_dark, v_gas_lit, ATTENUATION);
#ifndef NO_DOTS
		if (v_sunk > 0.45) g = dots(g, FRAGCOORD.xy, dot_size, dot_levels);
#endif
		DIFFUSE_LIGHT += stored(mix(c, g, v_sunk));
	} else {
		DIFFUSE_LIGHT += stored_on(v_albedo * LIGHT_COLOR * (0.6 * lamp_falls(ATTENUATION) * nl / PI), vec3(0.022));
	}
}
