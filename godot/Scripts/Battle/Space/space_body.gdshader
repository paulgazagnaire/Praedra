// Something solid (SpaceBodies): stone, metal, rubble, ice, crust. Its light is worked out live; its shape, its grain and the picture of the field as the sun sees it come finished.
// STREWN: far below, the deep swallows it. PLAIN: many small ones: one look at the grain, the sun once per corner. ICE: light goes in and comes out again. BURST: ice in plates (SpaceGrain). SHINE: it mirrors the sun. GLOW: it shines by itself where the shape says so. LAYERS: beds of stone show where it is broken. GLASS: black glass: it has no colour, one sees what it mirrors. SCAR: a piece of it that a shell has struck (SpaceScars).
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_seen.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform sampler2D grain : repeat_enable, filter_linear_mipmap; // SpaceGrain: slopes, depth, tone
uniform vec3 tone_dark = vec3(0.055);
uniform vec3 tone_pale = vec3(0.17);
uniform vec3 tone_dust = vec3(0.13);
uniform vec3 at_night = vec3(1.0); // what the wide shadow of a planet leaves of a stone's own colour (SpaceMap.StonesAtNight)
uniform vec3 sky_at_night = vec3(0.17, 0.20, 0.25); // and of the light from all round
uniform float dusty = 0.35;
#ifdef SILT
uniform vec3 silt = vec3(0.0); // v_kind.a: how much of the ring's dust lies there
#endif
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
uniform vec3 mirrored = vec3(0.0); // GLASS: the light along the edge of the world, that it mirrors (BodyLook.Mirrored)
#ifdef SCAR
instance uniform vec2 mark_now = vec2(0.0, 1.0); // how hot it still is, how much of the mark is there (SpaceStruck)
instance uniform vec3 mark_face = vec3(0.0, 1.0, 0.0); // which way the wall looks there
#endif
uniform float sun_strength = 4.8;
uniform float fire_strength = 1.0;
#include "res://Scripts/Battle/Space/steps_back.gdshaderinc"
#ifdef BURST
const float thin_light = 0.30; // hard clear ice: the sun comes through where it is thin
#else
const float thin_light = 0.050;
#endif
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform float fog_far = 0.0018;
uniform float fog_from = 160.0;
uniform float haze_from = 900.0;
uniform float haze_gone = 9000.0;
uniform vec4 flames[12]; // the engines of big ships that burn close by (SpaceBodies.Flames): where (units) and how far their light reaches
uniform float burns[12];
uniform int flame_n = 0;
uniform float furrow = 0.0; // STREWN: 1: hulls push the stones aside (SpaceMap.Furrow)
uniform sampler2D film_1 : repeat_disable, filter_linear, hint_default_black; uniform sampler2D film_2 : repeat_disable, filter_linear, hint_default_black; uniform vec4 film_at = vec4(0.0); // light in the dust it stands in (SpaceDots.Lay): how high the sheet lies, and 1 / how much deeper it is wholly in it, twice
uniform vec3 fill_light = vec3(0.0); uniform float fill_up = 0.30; // from the side away from the sun, and from how high (SunLook.Fill, FillUp)
uniform vec3 haze_ink = vec3(-1.0); // what the deep fades into where no gas lies over it; below 0: the gas's own dark

varying vec3 v_own;    // its own place, metres
varying vec3 v_world;  // units
varying vec4 v_kind;   // open, edge, thin, bed
#ifdef GLOW
varying vec4 v_form;   // its place in the shape's own measure, and how much it glows
#endif
#ifdef SCAR
varying vec3 v_scar;   // from the middle of the scar, in its radius
#endif
varying flat mat3 v_turn;
varying vec3 v_albedo;
varying vec3 v_sky;    // light that does not come from the sun, already times the colour
varying vec3 v_gas_dark;
varying vec3 v_gas_lit;
varying vec4 v_fire;   // what burns near by, on this corner, and how much of the open distance lies before it (PLAIN: how much sun it sees)
varying vec4 v_rest;   // how much sun it sees, how deep it lies in the gas, how thin it is, ICE: how bare and clear (in packs: a shader may have 32)

vec3 fire_at(vec3 p, vec3 n) { // a burning ship lights the stone that faces it
#ifdef NO_FIRE_LIGHT
	return vec3(0.0);
#else
	vec3 light = field_light(p.xz + n.xz * 5.0).rgb; float full = 0.25 + 0.75 * clamp(0.75 - 0.5 * n.y, 0.0, 1.0);
	if (light.r > 0.004) { // the fire is where the light grows: what looks away from it stays dark, else the whole rock glows like a lamp
		float here = field_light(p.xz).r; vec2 way = vec2(field_light(p.xz + vec2(5.0, 0.0)).r, field_light(p.xz + vec2(0.0, 5.0)).r) - here; float steep = length(way);
		float faces = clamp(dot(n, normalize(vec3(way.x, 0.35 * steep + 1e-5, way.y))) * 0.75 + 0.25, 0.0, 1.0); full = mix(full, 1.25 * faces * faces, smoothstep(0.03, 0.15, steep / max(here, light.r)));
	}
	light = fire_on_wall(light) * (fire_strength * full * smoothstep(16.0, 2.0, p.y));
	for (int i = 0; i < flame_n; i++) { // order 144: soft cold blue on the side that looks at the flame
		vec3 to = flames[i].xyz - p; float on = clamp(1.0 - length(to) / flames[i].w, 0.0, 1.0); if (on > 0.0) light += vec3(0.08, 0.40, 1.0) * burns[i] * on * on * clamp(dot(n, normalize(to + vec3(0.0, flames[i].w * 0.3, 0.0))) * 0.8 + 0.2, 0.0, 1.0); // as from a little above: else the glow lies where nobody looks
	}
	return light;
#endif
}

void vertex() {
	vec3 s = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
	v_turn = mat3(MODEL_MATRIX[0].xyz / s.x, MODEL_MATRIX[1].xyz / s.y, MODEL_MATRIX[2].xyz / s.z);
	v_own = VERTEX * s + fract(MODEL_MATRIX[3].xyz * 0.00137) * 700.0; mat3 had = v_turn;
#ifdef STREWN
	if (furrow > 0.0) { // a hull flew here: its road pushes the stone out to its side, rolling, and lets it drift back
		vec2 at = MODEL_MATRIX[3].xz / UNIT; float far = field_dent(at).b * smoothstep(-10.0, -5.0, MODEL_MATRIX[3].y / UNIT);
		if (far > 0.02) {
			vec2 off = vec2(field_span / 1024.0 * 1.5, 0.0), up = vec2(field_dent(at + off.xy).b - field_dent(at - off.xy).b, field_dent(at + off.yx).b - field_dent(at - off.yx).b); vec3 way = -vec3(up.x, 0.0, up.y) / max(length(up), 1e-3);
			float turn = min(far * UNIT / (length(s) * 0.6), 7.0), c = cos(turn), o = 1.0 - c, e = sin(turn); vec3 a = vec3(way.z, 0.0, -way.x); // it rolls about the level axis across its way
			mat3 roll = mat3(vec3(o * a.x * a.x + c, -e * a.z, o * a.x * a.z), vec3(e * a.z, c, -e * a.x), vec3(o * a.x * a.z, e * a.x, o * a.z * a.z + c)); v_turn = roll * had;
			vec3 lies = transpose(had) * v_turn * (VERTEX * s) + transpose(had) * (way * far * UNIT); NORMAL = normalize(transpose(had) * v_turn * (NORMAL / s) * s); VERTEX = lies / s;
		}
	}
#endif
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT;
	v_kind = COLOR; v_fire.rgb = fire_at(v_world, normalize(had * (NORMAL / s)));
#ifdef PLAIN
	v_fire.w = shade_on_stone(v_world);
#else
	v_fire.w = clamp(0.03 + (length(CAMERA_POSITION_WORLD / UNIT - v_world) - fog_from) * fog_far, 0.0, 0.42);
#endif
#ifdef GLOW
	v_form = vec4(VERTEX, UV.x);
#endif
#ifdef SCAR
	v_scar = vec3(UV.y, UV2); VERTEX += NORMAL * 1.5 / s; // a hand's breadth over the stone it is cut from
	VERTEX += ((inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz - VERTEX) * 0.0015; // and towards the eye by some points of the screen: from far the stone is drawn simpler (SpaceForm) and may stand out a little farther here
#endif
}

// the grain from the two sides it faces most (the third counts for nothing there): how steep it is along the thing's own axes, and depth and tone
void side(int k, vec3 p, vec3 dx, vec3 dy, float w, inout vec3 slope, inout vec2 deep) {
	vec4 g = textureGrad(grain, k == 0 ? p.zy : k == 1 ? p.xz + 0.37 : p.xy + 0.71, k == 0 ? dx.zy : k == 1 ? dx.xz : dx.xy, k == 0 ? dy.zy : k == 1 ? dy.xz : dy.xy);
	vec2 s = (g.rg - 0.502) * 2.0 * w; slope += k == 0 ? vec3(0.0, s.y, s.x) : k == 1 ? vec3(s.x, 0.0, s.y) : vec3(s, 0.0); deep += g.ba * w;
}
void lay(vec3 p, vec3 w, out vec3 slope, out vec2 deep) {
	int most = w.x > w.y ? (w.x > w.z ? 0 : 2) : (w.y > w.z ? 1 : 2), least = w.x <= w.y ? (w.x <= w.z ? 0 : 2) : (w.y <= w.z ? 1 : 2), next = 3 - most - least;
	vec3 dx = dFdx(p), dy = dFdy(p); vec2 much = vec2(w[most], w[next]) - w[least]; much /= max(much.x + much.y, 1e-4); slope = vec3(0.0); deep = vec2(0.0);
	side(most, p, dx, dy, much.x, slope, deep); side(next, p, dx, dy, much.y, slope, deep);
}

// how much of the sun a spot sees past everything solid: the picture of the field as the sun sees it, four of its points in one look. coarse: how far the stone may be off its true shape, else it lies in the shadow of itself
float sun_at(vec3 p, vec3 n, float coarse) {
#ifdef NO_SHADE
	return 1.0;
#else
	float up = p.y - gas_y, facing = dot(n, sun_dir); if (up < 0.0) return shade_on_gas(p.xz) * planet_leaves(p); if (facing < -0.35) return 0.0;
	vec2 size = vec2(textureSize(shade_top, 0)), u = ((p.xz - sun_dir.xz * (up / sun_dir.y)) / shade_span + 0.5) * size - 0.5, at = floor(u), f = u - at;
	if (min(at.x, at.y) < 1.0 || max(at.x, at.y) > size.x - 3.0) return under_clouds((u + 0.5) / size, up); // beyond the picture no rock throws a shadow, but a planet does
	float free = min(0.10 + 1.6 * shade_span / size.x * length(n.xz) * sun_dir.y / max(facing, 0.04), 3.0) + coarse;
	vec4 sees = step(textureGather(shade_top, (at + 1.0) / size) * shade_high, vec4(up + free));
	return mix(mix(sees.w, sees.z, f.x), mix(sees.x, sees.y, f.x), f.y) * under_clouds((u + 0.5) / size, up);
#endif
}

void fragment() {
#ifdef SCAR
	if (dot(v_scar, v_scar) > 2.1) discard; // the stone round it is drawn already
#endif
	vec3 wide_n = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), n = wide_n * v_turn, w = abs(n); w *= w; w *= w; w /= w.x + w.y + w.z;
#ifdef PLAIN
	vec4 g = texture(grain, (v_own.xz + v_own.y * vec2(0.71, -0.53)) / tile); vec3 slope = vec3((g.r - 0.502) * 2.0, 0.0, (g.g - 0.502) * 2.0); float low = g.b, tone = g.a; // from aslant: nobody sees it on a pebble
#else
	vec3 slope, more; vec2 deep, wide; lay(v_own / tile, w, slope, deep); lay(v_own.yzx / (tile * 4.3) + 0.21, w.yzx, more, wide);
	slope = slope * 0.75 + more.zxy * 0.9; float low = 0.55 * deep.x + 0.45 * wide.x, tone = 0.5 * deep.y + 0.5 * wide.y;
#endif
	slope *= bump; vec3 worn = normalize(n - (slope - n * dot(slope, n)));
	vec3 wn = normalize(v_turn * worn);
	float open = v_kind.r * v_kind.r * (3.0 - 2.0 * v_kind.r), crack = smoothstep(0.12, 0.52, low); // dark in the cracks: the shape's own and the grain's
#ifdef GLASS
	crack = 1.0; low = 0.5; tone = 0.5; // smooth: no grain, no seams
#endif
	vec3 c = mix(tone_dark, tone_pale, smoothstep(0.12, 0.88, tone));
#ifdef LAYERS
	float bed = v_kind.a * 20.0, which = floor(bed), in_bed = bed - which; // the shape counts its beds from 0 to 20
	float kind = fract(sin(which * 12.9898) * 43758.5453); c *= mix(vec3(0.60, 0.58, 0.62), vec3(1.50, 1.36, 1.24), kind); c *= mix(0.40, 1.0, smoothstep(0.0, 0.20, in_bed)); // each bed its own tone, a dark joint under it
	c *= mix(0.17, 1.0, smoothstep(10.5, 18.8, bed)); // the deeper, the darker: only the skin is pale
#endif
#if defined(ICE) && !defined(PLAIN)
	// v_kind.a: how far, in kilometres, it is from here to where the ice broke. It is white there, a thin torn line and here and there a splash; the rest is old clear ice, swept bare: dark and deep, and one looks down into it, on cracks that lie farther in and slide under the top as one flies past
	float far = v_kind.a, runs = mix(0.004, 0.085, smoothstep(0.50, 0.80, 0.7 * wide.y + 0.3 * deep.y)), fine = max(fwidth(far), 0.004), swept = smoothstep(runs - fine, runs + fine, far) * smoothstep(0.75, 0.95, wide_n.y);
	vec3 eye = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz) * v_turn; vec2 within = texture(grain, (v_own.xz - eye.xz / max(eye.y, 0.3) * 60.0) / (tile * 2.3)).ba;
	c = mix(c, inside * (0.018 + 0.17 * within.y * within.y + 0.22 * smoothstep(0.30, 0.12, within.x) * smoothstep(0.46, 0.66, wide.y) + 0.10 * smoothstep(0.16, 0.0, far)), swept);
#else
	const float swept = 0.0;
#endif
	c = mix(c, tone_dust * (0.8 + 0.4 * tone), (1.0 - swept) * dusty * smoothstep(0.45, 0.95, wn.y) * smoothstep(0.35, 0.75, v_kind.r) * smoothstep(0.75, 0.40, low)); // dust lies on what is flat and open
#ifdef SILT
	c = mix(c, silt * (0.70 + 0.60 * tone), 0.92 * v_kind.a); // the ring it has swept up
#endif
	c *= mix(0.42, 1.0, crack) * mix(0.55, 1.0, open);
#ifdef ICE
	c *= mix(0.55, 1.0, smoothstep(0.10, 0.60, wide_n.y)); // the walls lie back: what is bright is the edge between wall and top
#endif
	c += tone_pale * edge_light * v_kind.g * smoothstep(0.45, 0.75, low) * 0.6;
#ifdef SCAR
	float off = length(v_scar); vec3 out_of = v_scar / max(off, 0.05); // a pit with torn sides, bare stone round it, and splashes of dust that run out, some far
	vec2 on = along_wall(v_scar, mark_face), torn = texture(grain, on * 0.41 + v_own.zx * 0.0013).ba, ray = texture(grain, on / max(length(on), 0.05) * 0.23 + 0.31).ab;
	float r = off * (0.60 + 0.85 * torn.x) + 0.30 * (0.5 - torn.y) + smoothstep(1.0, 1.4, off) * 2.0, reach = smoothstep(0.42, 0.70, ray.x), pit = (1.0 - smoothstep(0.17, 0.30, r)) * mark_now.y;
#ifdef ICE
	float star = abs(fract(atan(on.y, on.x) * 1.114 + 0.9 * torn.x + 0.25 * r) - 0.5) * 2.0, crazed = smoothstep(0.80 + 0.17 * smoothstep(0.35, 1.1, off), 0.99, star) * smoothstep(1.25, 0.55, off) * smoothstep(0.10, 0.26, r), bare = (1.0 - smoothstep(0.36, 0.48 + 0.60 * reach, r)) * mark_now.y; // seven cracks run out from the hole
	c = mix(c, inside * (0.05 + 0.10 * tone), bare * 0.94) * (1.0 - 0.75 * pit); c = mix(c, vec3(0.80, 0.88, 0.90), 0.85 * mark_now.y * max(crazed, 0.8 * smoothstep(0.24, 0.30, r) * smoothstep(0.42, 0.32, r) * smoothstep(0.40, 0.62, torn.x + 0.3 * (low - 0.5)))); // the snow is gone: a dark hole in clear old ice, white where it has burst
#else
	float bare = (1.0 - smoothstep(0.30, 0.58 + 0.60 * reach, r + 0.25 * (0.5 - low))) * mark_now.y, chips = smoothstep(0.27, 0.36, r) * smoothstep(0.74, 0.50, r) * smoothstep(0.50, 0.66, torn.x + 0.35 * (low - 0.5)) * mark_now.y;
	c *= mix(1.0, 0.13 + 0.10 * tone, bare); c = mix(c, max(dot(tone_pale, vec3(0.3, 0.6, 0.1)) * 1.7, 0.27) * vec3(1.04, 1.0, 0.94) * (0.5 + tone), chips * 0.75) * (1.0 - 0.8 * pit); // burnt black, and here and there the fresh pale stone under it
#endif
	wn = normalize(wn + out_of * (0.7 * smoothstep(0.70, 0.50, r) * smoothstep(0.28, 0.42, r) - 1.3 * smoothstep(0.34, 0.24, r) * smoothstep(0.03, 0.12, off)));
#endif
#if defined(ICE) && !defined(PLAIN)
	// where the planet takes the sun, white frost and old clear ice lie in the same dim light and are nearly one: else the line between them is a second edge of the shadow, in the wrong place
	if (dusky > 0.0) { vec3 both = 0.24 * dot(mix(tone_pale, tone_dust, 0.25), vec3(0.30, 0.59, 0.11)) * vec3(0.50, 1.02, 1.12) * (0.7 + 0.6 * tone) * mix(0.55, 1.0, crack); c = mix(mix(c, both, 0.88), c, planet_leaves(v_world)); }
#endif
	v_albedo = c; v_rest.z = v_kind.b;
#ifdef ICE
	v_rest.w = swept;
#endif
#ifdef PLAIN
	v_rest.x = v_fire.w;
#else
	v_rest.x = sun_at(v_world, wide_n, length(VERTEX) / UNIT * 2.0 * dot_size / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y)); // one dot of the picture, there (SpaceBodies.Dots)
#ifdef BURST
	{ // read at every corner of the net the edge of a shadow is a saw: the mean of five spots, 60 m apart
		vec3 side_1 = normalize(cross(wide_n, abs(wide_n.y) < 0.9 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0))) * 60.0 / UNIT, side_2 = cross(wide_n, side_1); float off = 20.0 / UNIT;
		v_rest.x = 0.2 * (v_rest.x + sun_at(v_world + side_1, wide_n, off) + sun_at(v_world - side_1, wide_n, off) + sun_at(v_world + side_2, wide_n, off) + sun_at(v_world - side_2, wide_n, off));
	}
#endif
#endif
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
	float shut = open * mix(0.6, 1.0, crack); vec3 sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) + fill_light * pow(max(dot(wn, normalize(vec3(-sun_dir.x, fill_up, -sun_dir.z))), 0.0), 1.4);
	v_sky = sky * shut * clamp(1.0 + 1.3 * dot(wn - wide_n, sun_dir), 0.4, 2.0); // the haze on the sun's side glows a little: it draws the folds of the dark side
	v_sky += fire_beside(burnt_out(v_albedo * v_fire.rgb * mix(0.5, 1.0, shut))) / max(v_albedo, vec3(0.001));
	v_sky *= c;
#ifdef GLASS
	{ // black sky above, black ground below, and between them the light along the edge of the world, strongest under the sun; the ripples of the break bend it into streaks, and what one sees aslant mirrors most
		vec3 eye = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz), back = reflect(-eye, wn); float aslant = 1.0 - max(dot(wn, eye), 0.0), under_sun = 0.5 + 0.5 * dot(normalize(back.xz + 1e-4), normalize(sun_dir.xz)), band = (back.y + 0.06) / (back.y > -0.06 ? 0.24 : 0.09);
#ifdef STREWN
		const float line = 0.03, shows = 0.0; // a chip is all edge, and nobody steers round it
#else
		const float line = 0.13, shows = 0.07;
#endif
		float veils = 0.5 + 0.5 * sin(back.x * 11.0 + 2.6 * sin(back.z * 6.0) + v_world.x * 0.13); // thin ash far above: a level face mirrors that, and is no dull lid
		v_sky += open * (mirrored * (exp(-band * band) * mix(0.16, 1.0, under_sun * under_sun) * (0.06 + 0.94 * aslant * aslant) + shows * aslant * aslant * smoothstep(-0.1, 0.5, wide_n.y)) + (sky_light * 0.05 + mirrored * 0.05 * veils * veils * veils) * max(back.y, 0.0)) + mirrored * line * v_kind.g * v_kind.g * (0.25 + 0.75 * clamp(dot(wide_n, sun_dir) + 0.4, 0.0, 1.0)); // and a thin line of light on every edge
	}
#endif
#ifdef SCAR
#ifdef ICE
	v_sky += inside * vec3(1.5, 1.9, 2.0) * mark_now.x * smoothstep(1.1, 0.1, off) * (0.5 + tone); // ice does not burn: for a moment the light stands in it
#else
	v_sky += heat_ink(clamp(1.38 * mark_now.x - 1.8 * r + 1.1 * (0.42 - low), 0.0, 1.0)) * mark_now.y; // it stays longest in the cracks
#endif
#endif
#ifdef ICE
	v_sky += inside * (sky * 0.55 * (0.35 + 0.65 * v_rest.z) + sun_colour * sun_strength * thin_light * v_rest.z * (0.35 + 0.65 * v_rest.x)) * mix(0.35, 1.0, crack) * (1.0 - 0.82 * swept); // light that wanders about in it
#endif
#if defined(ICE) && !defined(PLAIN)
	// the broken sides: cold light comes out of them, a band under the floe's own edge (a floe may lean) with long streaks down from it, and gone where a ship can stand in front of it. What the sun lights already gets hardly any
	float own_y = v_own.y - fract(MODEL_MATRIX[3].y * 0.00137) * 700.0, high = own_y / (tile * 9.0), runs_down = w.x * texture(grain, vec2(v_own.z / (tile * 0.9), high)).a + (1.0 - w.x) * texture(grain, vec2(v_own.x / (tile * 0.9) + 0.37, high)).a; runs_down = smoothstep(0.45, 0.85, runs_down);
	float band = smoothstep(-170.0 - 230.0 * runs_down, 70.0, own_y); band *= band * smoothstep(-200.0, 40.0, v_world.y * UNIT) * (0.70 + 0.55 * runs_down) * (1.0 - smoothstep(130.0, 170.0, own_y)); // the peaks that stand on top get none
#ifdef SCAR
	band *= 1.0 - max(pit, 0.8 * bare);
#endif
	v_sky += vec3(0.056, 0.202, 0.308) * smoothstep(0.62, 0.20, wide_n.y) * v_kind.a * band * mix(0.35, 1.0, crack) * (1.0 - 0.8 * v_rest.x * smoothstep(0.0, 0.5, dot(wide_n, sun_dir)));
#endif
	if (dusky > 0.0) { // in the wide shadow of a planet the sky has less light too, else great pale stones shine in it as if they lay in the sun
		float lit = planet_leaves(v_world); v_sky *= mix(sky_at_night, vec3(1.0), lit); v_albedo *= mix(at_night, vec3(1.0), smoothstep(0.12, 0.62, lit)); // a stone turns dark where the ring under it does, and into the ring's own colour
#ifdef ICE
		v_rest.w = 1.0 - (1.0 - v_rest.w) * mix(0.45, 1.0, lit);
#endif
	}
#ifdef GLOW
	float hot = v_form.w * mix(1.0, 0.45, smoothstep(0.28, 0.60, low)); hot *= hot * hot; v_sky += glow * hot + vec3(1.6, 0.95, 0.42) * glow.r * 0.60 * hot * hot; // dark red, and nearly white where a crack is deepest
	vec3 on_line = ember_b - ember_a; on_line = ember_a + on_line * clamp(dot(v_form.xyz - ember_a, on_line) / max(dot(on_line, on_line), 1e-4), 0.0, 1.0); vec3 to = on_line - v_form.xyz; float away = length(to);
	float near = ember_reach * ember_reach / (ember_reach * ember_reach + away * away); float faces = dot(worn, to / max(away, 1e-3)); v_sky += c * ember_ink * near * near * (0.12 * smoothstep(-0.45, 0.10, faces) + max(faces, 0.0)) * mix(0.4, 1.0, crack); // the far side of the rock lies in the rock's own shade
#endif
	v_gas_dark = v_gas_lit = vec3(0.0); v_rest.y = 0.0; float under = gas_y + 1.7 - v_world.y;
#ifdef STREWN
	float down = -v_world.y * UNIT; v_rest.y = smoothstep(haze_from, haze_gone, down);
#else
	v_rest.y = v_fire.w * min(gas_amount, 1.0) * 0.7; v_gas_dark = v_gas_lit = mix(gas_mid, gas_hi, 0.10); // far away everything pales a little
#endif
	if (under > 0.0) { // the very gas that lies in front of this spot
		vec3 dark, lit; float cover, sunk = 1.0 - exp(-under * 0.20); gas_behind(FRAGCOORD.xy, dot_size, dark, lit, cover);
#ifdef STREWN
		vec3 ink = haze_ink.r < 0.0 ? gas_mid * 0.7 : haze_ink; sunk *= cover; v_gas_dark = mix(ink, dark, cover); v_gas_lit = mix(ink, lit, cover); v_rest.y = max(v_rest.y, sunk);
#else
		float all = max(sunk * cover, v_rest.y), of_it = sunk * cover / max(all, 1e-4); v_gas_dark = mix(v_gas_dark, dark, of_it); v_gas_lit = mix(v_gas_lit, lit, of_it); v_rest.y = all;
#endif
	}
	if (film_at.y > 0.0) {
		vec2 deep = vec2(film_at.x, film_at.z) - v_world.y; vec2 dot_at = FRAGCOORD.xy / dot_size;
#ifdef STREWN
		deep = step(0.0, deep);
#else
		deep = smoothstep(0.0, 1.0, deep * film_at.yw);
#endif
		v_sky += texture(film_1, dot_at / vec2(textureSize(film_1, 0))).rgb * deep.x; if (film_at.w > 0.0) v_sky += texture(film_2, dot_at / vec2(textureSize(film_2, 0))).rgb * deep.y;
	}
	ALBEDO = vec3(1.0);
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		float nl = dot(NORMAL, LIGHT), sun = ATTENUATION * v_rest.x; vec3 ray = sun_colour * sun_strength;
#ifdef ICE
#ifdef BURST
		float through = mix(clamp(1.6 * dot(v_albedo, vec3(1.0)) / dot(tone_pale, vec3(1.0)) - 0.2, 0.10, 1.6), 1.0, sun); // where no sun falls every plate still shows how clear it is
#else
		const float through = 1.0;
#endif
		vec3 c = v_albedo * ray * max(nl, 0.0) * sun + inside * ray * 0.16 * (1.0 - 0.92 * v_rest.w) * smoothstep(-0.55, 0.65, nl) * mix(0.25, 1.0, sun) * through;
#else
		vec3 c = v_albedo * ray * max(nl, 0.0) * sun;
#endif
#ifdef SHINE
		float nh = max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0), rim = 1.0 - max(dot(NORMAL, VIEW), 0.0);
#ifdef ICE
		float broad = 0.10 * (1.0 - 0.9 * v_rest.w); ray *= mix(vec3(1.0), vec3(0.55, 0.92, 1.08), v_rest.w); // what clear ice throws back is cold: the sun's own cream lies on it like brown dirt
#else
		const float broad = 0.10;
#endif
#ifdef GLASS
		c += ray * shine * sun * step(0.0, nl) * (0.006 * pow(nh, 14.0) + 0.50 * pow(nh, 420.0)); // the sun itself, small and hard
#else
		c += ray * shine * sun * step(0.0, nl) * (broad * pow(nh, 22.0) + 0.30 * pow(nh, 160.0)) * (0.35 + 2.0 * dot(v_albedo, vec3(1.0)));
		c += v_sky * shine * 1.6 * rim * rim * rim;
#endif
#endif
		c += v_sky;
#ifdef BURST
		c = stepped_back(c, 0.60, 0.34, 100.0);
#else
		c = stepped_back(c, 0.30, 1.1, 2.5); // stones, the moon and its brim go with the ring they lie in (rings_view.gdshader): left as light as before they float on it like paper
#endif
		vec3 g = mix(v_gas_dark, v_gas_lit, ATTENUATION);
#ifndef NO_DOTS
		if (v_rest.y > 0.45) g = dots(g, FRAGCOORD.xy, dot_size, dot_levels);
#endif
		DIFFUSE_LIGHT += stored(mix(c, g, v_rest.y));
	} else {
		DIFFUSE_LIGHT += lamp_joins(stored_on(burnt_out(v_albedo * lamp_on_stone(LIGHT_COLOR) * (0.5 * lamp_beside(ATTENUATION) * clamp(dot(NORMAL, LIGHT) * 0.85 + 0.15, 0.0, 1.0) / PI)), vec3(0.022)), DIFFUSE_LIGHT);
	}
}
