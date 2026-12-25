// Something solid (SpaceBodies): stone, metal, rubble, ice, crust. Its light is worked out live; its shape, its grain and the picture of the field as the sun sees it come finished.
// STREWN: many small ones, cheaper. ICE: light goes in and comes out again. SHINE: it mirrors the sun. GLOW: it shines by itself where the shape says so. LAYERS: beds of stone show where it is broken.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_seen.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform sampler2D grain : repeat_enable, filter_linear_mipmap_anisotropic; // SpaceGrain: slopes, depth, tone
uniform vec3 tone_dark = vec3(0.055);
uniform vec3 tone_pale = vec3(0.17);
uniform vec3 tone_dust = vec3(0.13);
uniform float dusty = 0.35;
uniform float edge_light = 0.7;
uniform float bump = 1.0;
uniform float shine = 0.0;
uniform float tile = 560.0;       // metres
uniform vec3 glow = vec3(0.0);
uniform vec3 ember_a = vec3(0.0); // what glows lights the walls beside it: a line of light in the shape's own measure (BodyLook.Ember)
uniform vec3 ember_b = vec3(0.0);
uniform vec3 ember_ink = vec3(0.0);
uniform float ember_reach = 0.3;
uniform vec3 inside = vec3(0.10, 0.42, 0.44);
uniform float layers = 0.0;       // metres
uniform float sun_strength = 4.8;
uniform float fire_strength = 1.0;
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform float fog_far = 0.0018;
uniform float fog_from = 160.0;
uniform float haze_from = 900.0;
uniform float haze_gone = 9000.0;
uniform vec3 fill_light = vec3(0.0); // from the side away from the sun (SunLook.Fill)
uniform vec3 haze_ink = vec3(-1.0); // what the deep fades into where no gas lies over it; below 0: the gas's own dark

varying vec3 v_own;    // its own place, metres
varying vec3 v_on;     // its own normal
varying vec3 v_world;  // units
varying vec4 v_kind;   // open, edge, thin, bed
#ifdef GLOW
varying float v_hot;
varying vec3 v_form;
#endif
varying flat mat3 v_turn;
varying vec3 v_albedo;
varying vec3 v_sky;    // light that does not come from the sun, already times the colour
varying vec3 v_gas_dark;
varying vec3 v_gas_lit;
varying float v_sunk;
varying float v_shade;
varying float v_thin;

void vertex() {
	vec3 s = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
	v_turn = mat3(MODEL_MATRIX[0].xyz / s.x, MODEL_MATRIX[1].xyz / s.y, MODEL_MATRIX[2].xyz / s.z);
	v_own = VERTEX * s + fract(MODEL_MATRIX[3].xyz * 0.00137) * 700.0;
	v_on = normalize(NORMAL / s);
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT;
	v_kind = COLOR;
#ifdef GLOW
	v_hot = UV.x; v_form = VERTEX;
#endif
}

// the grain from three sides: how steep it is along the thing's own axes, and depth and tone
void lay(vec3 p, vec3 w, out vec3 slope, out vec2 deep) {
	vec4 a = texture(grain, p.zy), b = texture(grain, p.xz + 0.37), c = texture(grain, p.xy + 0.71);
	vec2 sa = (a.rg - 0.502) * 2.0 * w.x, sb = (b.rg - 0.502) * 2.0 * w.y, sc = (c.rg - 0.502) * 2.0 * w.z;
	slope = vec3(sb.x + sc.x, sa.y + sc.y, sa.x + sb.y);
	deep = a.ba * w.x + b.ba * w.y + c.ba * w.z;
}

// how much of the sun a spot sees past everything solid: the picture of the field as the sun sees it, looked at in nine places
float sun_at(vec3 p, vec3 n) {
#ifdef NO_SHADE
	return 1.0;
#else
	float up = p.y - gas_y; if (up < 0.0) return shade_on_gas(p.xz);
	vec2 size = vec2(textureSize(shade_top, 0)), u = ((p.xz - sun_dir.xz * (up / sun_dir.y)) / shade_span + 0.5) * size - 0.5, f = fract(u);
	ivec2 at = ivec2(floor(u)); if (at.x < 1 || at.y < 1 || at.x > int(size.x) - 4 || at.y > int(size.y) - 4) return 1.0;
	float nl = max(dot(n, sun_dir), 0.04), free = 0.10 + 1.6 * shade_span / size.x * length(n.xz) * sun_dir.y / nl; free = min(free, 3.0);
	float lit = 0.0; vec3 wx = vec3(1.0 - f.x, 1.0, f.x), wy = vec3(1.0 - f.y, 1.0, f.y);
	// three by three, the outer ones by how far the spot reaches into them
	for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++) lit += wx[x] * wy[y] * step(texelFetch(shade_top, at + ivec2(x, y), 0).r * shade_high, up + free);
	return lit * 0.25;
#endif
}

void fragment() {
	vec3 n = normalize(v_on), w = abs(n); w *= w; w *= w; w /= w.x + w.y + w.z;
	vec3 slope, more; vec2 deep, wide;
	lay(v_own / tile, w, slope, deep);
#ifndef STREWN
	lay(v_own.yzx / (tile * 4.3) + 0.21, w.yzx, more, wide);
	slope = slope * 0.75 + more.zxy * 0.9; float low = 0.55 * deep.x + 0.45 * wide.x, tone = 0.5 * deep.y + 0.5 * wide.y;
#else
	float low = deep.x, tone = deep.y;
#endif
	slope *= bump; vec3 worn = normalize(n - (slope - n * dot(slope, n)));
	vec3 wn = normalize(v_turn * worn), wide_n = normalize(v_turn * n);
	float open = v_kind.r * v_kind.r * (3.0 - 2.0 * v_kind.r), crack = smoothstep(0.12, 0.52, low); // dark in the cracks: the shape's own and the grain's
	vec3 c = mix(tone_dark, tone_pale, smoothstep(0.12, 0.88, tone));
#ifdef LAYERS
	float bed = v_kind.a * 20.0, which = floor(bed), in_bed = bed - which; // the shape counts its beds from 0 to 20
	float kind = fract(sin(which * 12.9898) * 43758.5453); c *= mix(vec3(0.60, 0.58, 0.62), vec3(1.50, 1.36, 1.24), kind); c *= mix(0.40, 1.0, smoothstep(0.0, 0.20, in_bed)); // each bed its own tone, a dark joint under it
	c *= mix(0.24, 1.0, smoothstep(11.0, 18.8, bed)); // the deeper, the darker: only the skin is pale
#endif
#ifdef ICE
	float swept = v_kind.a; c = mix(c, inside * (0.05 + 0.32 * tone) + tone_dark * 0.12, swept * smoothstep(0.30, 0.55, low)); // clear old ice where no snow lies: dark, deep, it mirrors
#else
	const float swept = 0.0;
#endif
	c = mix(c, tone_dust * (0.8 + 0.4 * tone), (1.0 - 0.85 * swept) * dusty * smoothstep(0.45, 0.95, wn.y) * smoothstep(0.35, 0.75, v_kind.r) * smoothstep(0.75, 0.40, low)); // dust lies on what is flat and open
	c *= mix(0.42, 1.0, crack) * mix(0.55, 1.0, open);
	c += tone_pale * edge_light * v_kind.g * smoothstep(0.45, 0.75, low) * 0.6;
	v_albedo = c; v_thin = v_kind.b;
	v_shade = sun_at(v_world, wide_n);
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
	float shut = open * mix(0.6, 1.0, crack); vec3 sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) + fill_light * pow(max(dot(wn, normalize(vec3(-sun_dir.x, 0.30, -sun_dir.z))), 0.0), 1.4);
	v_sky = sky * shut * clamp(1.0 + 1.3 * dot(wn - wide_n, sun_dir), 0.4, 2.0); // the haze on the sun's side glows a little: it draws the folds of the dark side
#ifndef NO_FIRE_LIGHT
	vec3 fire = fire_on_wall(field_light(v_world.xz + wide_n.xz * 5.0).rgb); // a burning ship lights the stone that faces it
	v_sky += fire * fire_strength * (0.25 + 0.75 * clamp(0.75 - 0.5 * wn.y, 0.0, 1.0)) * mix(0.5, 1.0, shut) * smoothstep(16.0, 2.0, v_world.y);
#endif
	v_sky *= c;
#ifdef ICE
	v_sky += inside * (sky * 0.55 * (0.35 + 0.65 * v_thin) + sun_colour * sun_strength * 0.050 * v_thin * (0.35 + 0.65 * v_shade)) * mix(0.35, 1.0, crack) * (1.0 - 0.5 * swept); // light that wanders about in it
#endif
#ifdef GLOW
	float hot = v_hot * mix(1.0, 0.45, smoothstep(0.28, 0.60, low)); hot *= hot * hot; v_sky += glow * hot + vec3(1.6, 0.95, 0.42) * glow.r * 0.60 * hot * hot; // dark red, and nearly white where a crack is deepest
	vec3 on_line = ember_b - ember_a; on_line = ember_a + on_line * clamp(dot(v_form - ember_a, on_line) / max(dot(on_line, on_line), 1e-4), 0.0, 1.0); vec3 to = on_line - v_form; float away = length(to);
	float near = ember_reach * ember_reach / (ember_reach * ember_reach + away * away); v_sky += c * ember_ink * near * near * (0.12 + max(dot(worn, to / max(away, 1e-3)), 0.0)) * mix(0.4, 1.0, crack);
#endif
	v_gas_dark = v_gas_lit = vec3(0.0); v_sunk = 0.0;
#ifdef STREWN
	float down = -v_world.y * UNIT; v_sunk = smoothstep(haze_from, haze_gone, down);
	if (abs(v_world.y - gas_y) < 9.0 || v_sunk > 0.0) {
#else
	float far_off = clamp(0.03 + (length(VERTEX) / UNIT - fog_from) * fog_far, 0.0, 0.42);
	if (v_world.y < gas_y + 9.0 || far_off > 0.031) {
#endif
		vec3 dark, lit; float cover; gas_behind(FRAGCOORD.xy, dot_size, dark, lit, cover); v_gas_dark = dark; v_gas_lit = lit; // the very gas that lies in front of this spot
		float sunk = 1.0 - exp(-max(gas_y + 1.7 - v_world.y, 0.0) * 0.20);
#ifdef STREWN
		vec3 ink = haze_ink.r < 0.0 ? gas_mid * 0.7 : haze_ink; sunk *= cover; v_gas_dark = mix(ink, dark, cover); v_gas_lit = mix(ink, v_gas_lit, cover); v_sunk = max(v_sunk, sunk);
#else
		v_sunk = max(sunk, far_off) * cover;
#endif
	}
	ALBEDO = vec3(1.0);
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		float nl = dot(NORMAL, LIGHT), sun = ATTENUATION * v_shade; vec3 ray = sun_colour * sun_strength;
#ifdef ICE
		vec3 c = v_albedo * ray * max(nl, 0.0) * sun + inside * ray * 0.16 * smoothstep(-0.55, 0.65, nl) * mix(0.25, 1.0, sun);
#else
		vec3 c = v_albedo * ray * max(nl, 0.0) * sun;
#endif
#ifdef SHINE
		float nh = max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0), rim = 1.0 - max(dot(NORMAL, VIEW), 0.0);
		c += ray * shine * sun * step(0.0, nl) * (0.10 * pow(nh, 22.0) + 0.30 * pow(nh, 160.0)) * (0.35 + 2.0 * dot(v_albedo, vec3(1.0)));
		c += v_sky * shine * 1.6 * rim * rim * rim;
#endif
		c += v_sky;
		vec3 g = mix(v_gas_dark, v_gas_lit, ATTENUATION);
#ifndef NO_DOTS
		if (v_sunk > 0.45) g = dots(g, FRAGCOORD.xy, dot_size, dot_levels);
#endif
		DIFFUSE_LIGHT += stored(mix(c, g, v_sunk));
	} else {
		DIFFUSE_LIGHT += stored_on(v_albedo * LIGHT_COLOR * (1.5 * lamp_falls(ATTENUATION) * clamp(dot(NORMAL, LIGHT) * 0.85 + 0.15, 0.0, 1.0) / PI), vec3(0.022));
	}
}
