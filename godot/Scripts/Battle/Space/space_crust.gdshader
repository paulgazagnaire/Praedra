// A slice of a harvested world (SpaceCrust): old ground under ash on top, its layers on the sides, one side cut clean by the machine and still warm deep down. It fades into the gas below, as a rock does.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
#include "res://Scripts/Battle/Space/space_sun_at.gdshaderinc"
uniform sampler2D steel : repeat_enable, filter_linear_mipmap; // SpaceLook.Noise: cloud, fine, grain, scratches
uniform float sun_strength = 5.0;
uniform vec3 ash = vec3(0.275, 0.262, 0.25);
uniform vec3 soil = vec3(0.075, 0.058, 0.048);
uniform vec3 clay = vec3(0.25, 0.19, 0.15);
uniform vec3 stone = vec3(0.135, 0.130, 0.136);
uniform vec3 ember = vec3(0.80, 0.060, 0.030);   // what still glows, dark red
uniform float glows = 0.55;
uniform vec3 straw = vec3(0.40, 0.315, 0.165);   // wheat that nobody cut
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform float fog_far = 0.0018;
uniform float fog_from = 160.0;
uniform float sink = 0.10;
uniform float deep_from = 1e6;     // DEEP: far below the ships it fades into the haze: from this many units under them, all gone at the second
uniform float deep_gone = 2e6;
uniform vec3 deep_ink = vec3(0.02);
uniform float deep_least = 0.4;
varying vec3 v_p;
varying vec3 v_world;
varying vec3 v_albedo;
varying vec3 v_sky;
varying vec3 v_gas_dark;
varying vec3 v_gas_lit;
varying float v_sunk;
varying float v_shade;

float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
void vertex() { v_p = VERTEX / UNIT; v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT; }

void fragment() {
	vec3 n0 = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), p = v_p; float px = max(length(dFdx(p)), length(dFdy(p)));
	float deep = COLOR.r, cut = COLOR.g > 0.75 ? 1.0 : 0.0, top = smoothstep(0.55, 0.95, COLOR.b);
	vec4 A = texture(steel, p.zy * vec2(0.055, 0.21) + p.x * 0.03), B = texture(steel, p.zy * vec2(0.21, 0.55) + p.x * 0.11), F = texture(steel, p.xz * 0.19), W = texture(steel, vec2(p.z * 0.012, 0.31));
	// the layers: a height that rises and falls slowly along the slice
	float y = p.y + (W.r - 0.5) * 3.4 + (A.r - 0.5) * 0.7, l = y / 0.62, id = floor(l), f = fract(l), hard = h1(vec2(id, 4.0)), kind = h1(vec2(id, 11.0));
	vec3 c = kind < 0.34 ? stone : kind < 0.62 ? clay : kind < 0.80 ? mix(clay, ash, 0.45) : soil * 1.4;
	c *= (0.72 + 0.5 * hard) * (0.72 + 0.6 * B.r) * mix(1.0, 0.45, (1.0 - smoothstep(0.0, 0.10 + px * 1.6, f)) * clamp(0.12 / px, 0.0, 1.0));
	c = mix(c, stone * (0.55 + 0.5 * B.r), smoothstep(0.25, 0.6, deep)); c = mix(soil * (0.7 + 0.6 * F.g), c, smoothstep(0.010, 0.030, deep + 0.012 * (B.g - 0.5)));
	// the machine's teeth: grooves that run down at a slant, and a polished band at each pass
	float g = p.z + p.y * 0.35, groove = abs(sin(g / 0.6)), fade = clamp(0.25 / px, 0.0, 1.0); c = mix(c, c * (0.62 + 0.6 * groove), cut * fade); c = mix(c, mix(c, vec3(0.27, 0.265, 0.26), 0.30 * smoothstep(0.55, 0.8, B.b)), cut);
	// the ground: ash in drifts, dark where the wind has swept it
	float swept = smoothstep(0.30, 0.68, 0.55 * F.r + 0.45 * texture(steel, p.xz * 0.043 + 0.2).r); vec3 gr = mix(soil * 1.1, ash, 0.16 + 0.76 * swept) * (0.70 + 0.60 * F.g);
	if (COLOR.g > 0.5) { // the pattern of old fields
		 vec2 q = mat2(vec2(0.96, 0.28), vec2(-0.28, 0.96)) * p.xz, cell = floor(q / vec2(2.4, 1.5)), e = fract(q / vec2(2.4, 1.5)); float tone_of = h1(cell), sown = step(0.42, h1(cell + 31.0));
		gr = mix(gr, straw * (0.55 + 0.7 * F.g) * (0.7 + 0.5 * tone_of), sown * (0.78 - 0.55 * swept)); float line = min(min(e.x, 1.0 - e.x) * 2.4, min(e.y, 1.0 - e.y) * 1.5), rows = 0.5 + 0.5 * sin((tone_of > 0.5 ? q.x : q.y) * 42.0); gr *= mix(1.0, (0.55 + 0.75 * tone_of) * mix(0.55, 1.0, smoothstep(0.03, 0.08 + px, line)) * mix(1.0, 0.86 + 0.24 * rows, clamp(0.05 / px, 0.0, 1.0)), 1.0 - 0.45 * swept); }
	c = mix(c, gr, top); c = mix(c, ash * (0.8 + 0.4 * F.g), 0.62 * (1.0 - top) * smoothstep(0.35, 0.75, n0.y) * swept); // ash on the ledges
	v_albedo = c;
	vec3 wn = n0; { float a0 = mix(B.r + 0.6 * B.g, 1.6 * F.r + 0.7 * F.g, top), k = clamp(0.10 / px, 0.0, 1.0); vec2 s = vec2(dFdx(a0), dFdy(a0)); wn = normalize(n0 - (normalize(dFdx(v_world) + 1e-6) * s.x + normalize(dFdy(v_world) + 1e-6) * s.y) * 1.3 * k ); if (cut > 0.5) wn = normalize(wn + (MODEL_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz / UNIT * 45.0 * 0.0 + normalize((MODEL_MATRIX * vec4(0.0, 0.35, 1.0, 0.0)).xyz) * cos(g / 0.6) * sign(sin(g / 0.6)) * 0.42 * fade); }
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
	float open = mix(0.08, 1.0, COLOR.a); v_shade = sun_at(v_world, n0);
	v_sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) * open * clamp(1.0 + 0.6 * dot(wn, sun_dir), 0.4, 1.7);
#ifndef NO_FIRE_LIGHT
	v_sky += fire_on_stone(field_light(v_world.xz + wn.xz * 4.0).rgb) * 0.32 * clamp(0.75 - 0.5 * wn.y, 0.0, 1.0);
#endif
	// what still glows: thin cracks, only deep down
	float crack = 1.0 - smoothstep(0.0, 0.055 + px * 0.06, abs(texture(steel, p.zy * vec2(0.085, 0.16)).r - 0.5)), low = smoothstep(0.10, 0.60, deep) * (0.30 + 0.70 * cut); vec3 hot = ember * (crack * smoothstep(0.42, 0.68, A.g + 0.2 * B.r) * 2.2 + 0.035 * smoothstep(0.3, 0.8, deep)) * low * glows;
	float far_off = clamp(0.03 + (length(VERTEX) / UNIT - fog_from) * fog_far, 0.0, 0.42); v_gas_dark = v_gas_lit = vec3(0.0); v_sunk = 0.0;
	if (v_world.y < gas_y + 9.0 || far_off > 0.031) {
		vec3 eye = CAMERA_POSITION_WORLD / UNIT, dark, lit, d = normalize(v_world - eye); float cover;
		gas_colour(eye, d, dark, lit, cover); v_gas_dark = dark; v_gas_lit = mix(dark, lit, shade_on_gas((eye + d * ((gas_y - eye.y) / d.y)).xz));
#ifdef DEEP
		float gone = mix(deep_least, 1.0, smoothstep(deep_from, deep_gone, -v_world.y)); v_gas_dark = mix(deep_ink, dark, cover); v_gas_lit = mix(deep_ink, lit, cover); v_sunk = gone + (1.0 - gone) * cover;
#else
		v_sunk = max(1.0 - exp(-max(gas_y + 1.7 - v_world.y, 0.0) * sink), far_off) * cover;
#endif
	}
	ALBEDO = vec3(1.0); EMISSION = given(hot * (1.0 - v_sunk));
}

void light() {
	float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	if (LIGHT_IS_DIRECTIONAL) {
		vec3 c = v_albedo * (sun_colour * sun_strength * nl * ATTENUATION * v_shade + v_sky), g = mix(v_gas_dark, v_gas_lit, ATTENUATION);
#ifndef NO_DOTS
		if (v_sunk > 0.45) g = dots(g, FRAGCOORD.xy, dot_size, dot_levels);
#endif
		DIFFUSE_LIGHT += stored(mix(c, g, v_sunk));
	} else {
		DIFFUSE_LIGHT += stored_on(v_albedo * LIGHT_COLOR * (0.6 * lamp_falls(ATTENUATION) * nl / PI), vec3(0.022));
	}
}
