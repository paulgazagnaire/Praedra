// Things that somebody built and that never move in a battle: wrecks, docks, cranes (SpaceKit). Plates, seams, worn edges, rust that runs, soot, dust on what looks up; how much sky a corner sees and the light of
// the place's own lamps come finished with the mesh. The part that stands in the gas fades into it, as a rock does.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_seen.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
#include "res://Scripts/Battle/Space/space_sun_at.gdshaderinc"
uniform sampler2D steel : repeat_enable, filter_linear_mipmap; // SpaceLook.Noise: cloud, fine, grain, scratches
uniform float sun_strength = 6.0;
uniform float fill = 0.10;          // how much of the weak light reaches even the deepest corner
uniform vec3 rust_a = vec3(0.115, 0.185, 0.145); // copper green
uniform vec3 rust_b = vec3(0.115, 0.062, 0.036);  // iron brown
uniform float rust_mix = 0.5;      // 0 all green, 1 all brown
uniform vec4 dust = vec4(0.20, 0.19, 0.16, 0.6); // its colour, and how much lies on what looks up
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform float fog_far = 0.0018;
uniform float fog_from = 160.0;
uniform float sink = 0.20;         // how fast it fades into the gas below its surface
uniform float rooms = 0.0;         // walls without plates have rows of empty windows, so dark (0: none)

uniform float rests = 1.0;         // how much of its own light is left while the battle stands still: what is lit up right beside the player's ships steps back when they are looked for
uniform vec3 moon_ink = vec3(0.0);  // a moon's weak light on the side the sun does not reach, and where it stands
uniform vec3 moon_way = vec3(0.0, -1.0, 0.0);

uniform float deep_from = 1e6;     // DEEP: far below the ships it fades into the haze: from this many units under them, all gone at the second
uniform float deep_gone = 2e6;
uniform vec3 deep_ink = vec3(0.02);
uniform float deep_least = 0.4;
uniform float quiet = 1.0;         // DEEP: SpaceMap.Quieter: once the ships have their names it steps back behind them, darker and greyer, for the enemy's orange is to be the warmest thing in the picture
uniform float dead = 0.0;          // SpaceMap.DeadSteel: a wreck beside ships that fly has no paint and no lamps left, so that nobody takes it for one of them
uniform float dies = 1.0;          // BuiltLook.Dies: how much of that this one thing takes part in; 0: a dock one hides in, it keeps its paint and its lamps
#define DEAD (dead * dies)
uniform float grain = 1.0;         // DEEP: a thing that lies there many times its own size gets plates of its real size
uniform vec4 hearth = vec4(0.0);   // DEEP: a fire at its feet: its middle and how far it reaches (units); 0: none
uniform vec3 hearth_along = vec3(1.0, 0.0, 0.0); // from its middle to its end
uniform vec3 hearth_ink = vec3(1.0, 0.10, 0.035);
uniform vec4 veil = vec4(0.0);     // BEHIND: streaks of dust between it and the ships, as light, and how thick they are
varying vec3 v_p;
varying vec3 v_n;
varying vec3 v_world;
varying flat vec4 v_part;          // rust, soot, glow, which part
varying vec3 v_burnt;              // the same as runs from corner to corner
varying vec4 v_lamps;              // their light, and how much of it is fire
varying vec3 v_albedo;
varying vec3 v_sky;
varying vec3 v_gas_dark;
varying vec3 v_gas_lit;
varying float v_sunk;
varying float v_shade;
varying float v_rough;

#ifdef DEEP
#define GRAIN * grain
#else
#define GRAIN
#endif
float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

void vertex() {
	v_p = VERTEX / UNIT; v_n = NORMAL; v_part = CUSTOM0; v_burnt = CUSTOM0.rgb; v_lamps = vec4(CUSTOM1.rgb * CUSTOM1.rgb * 8.0, CUSTOM1.a);
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT;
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
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), n = normalize(v_n);
	float which = floor(v_part.a * 255.0 + 0.5), plated = step(127.5, which); which = mod(which, 128.0);
	vec2 q = UV / UNIT GRAIN; float px = max(length(dFdx(q)), length(dFdy(q)));
	vec2 o = vec2(fract(which * 0.618), fract(which * 0.414)) * 7.0, u = q + o;
	vec4 A = texture(steel, u / 5.1), B = texture(steel, u / 1.4 + 0.37), C = texture(steel, u / vec2(2.9, 0.62));
	vec4 L = texture(steel, v_p.xz * 0.031 + v_p.y * vec2(0.043, 0.027)), M = texture(steel, v_p.zy * vec2(0.17, 0.052) + v_p.x * 0.031); // stains that run over many plates
	// rolled plates laid like brick
	float row = floor(u.y / 0.29), qx = u.x + 7.3 * h1(vec2(row, which)), cw = 0.62 + 0.4 * h1(vec2(row, 9.0)), col = floor(qx / cw);
	vec2 f = vec2(fract(qx / cw) * cw, fract(u.y / 0.29) * 0.29);
	float id = h1(vec2(col, row + which)), sd = min(min(f.x, cw - f.x), min(f.y, 0.29 - f.y));
	float seam = plated * (1.0 - smoothstep(0.004, 0.004 + max(px, 0.003), sd)) * clamp(0.012 / px, 0.0, 1.0), plain = plated * clamp(1.4 - px * 7.0, 0.30, 1.0);
	float edge = min(min(UV.x, UV2.x - UV.x), min(UV.y, UV2.y - UV.y)) / UNIT GRAIN; // how far from the rim of its plate

	vec3 c = COLOR.rgb;
	c *= 1.0 + plain * (0.30 * (id - 0.5) + 0.26 * (A.r - 0.5) + 0.2 * (B.r - 0.5)) + 1.15 * (L.r - 0.5);
	c *= 1.0 - 0.45 * seam;
	if (rooms > 0.0 && plated < 0.5 && abs(n.y) < 0.3 && COLOR.g > 0.16) { // storey over storey, some windows walled up, some torn open into one
		vec2 r = vec2(dot(v_p.xz, normalize(vec2(-n.z, n.x))) / 0.125, v_p.y / 0.20), cell = floor(r), e = abs(fract(r) - 0.5); float gone = h1(cell + which), wide = gone > 0.86 ? 0.5 : 0.30, by = px / 0.16;
		float open_ = smoothstep(0.5 * by, -0.5 * by, max(e.x - wide, e.y - 0.31)) * step(0.16, gone); c *= 1.0 - rooms * mix(open_, 0.36, clamp(by - 0.9, 0.0, 1.0));
	}
	float rust = clamp(v_burnt.r, 0.0, 1.0), runs = 0.40 * M.r + 0.24 * L.g + 0.10 * A.r + 0.26 * B.g + 0.10 * (1.0 - smoothstep(0.0, 0.10, min(sd, edge)));
	float ru = smoothstep(0.84 - 0.56 * rust, 0.98 - 0.56 * rust, runs + 0.16);
	vec3 rc = mix(rust_a, rust_b, smoothstep(0.62 - rust_mix * 0.5, 0.98 - rust_mix * 0.5, L.g * 0.5 + B.r * 0.35 + 0.15)) * (0.65 + 0.75 * B.r);
	c = mix(c, rc, 0.88 * ru);
	float worn = (1.0 - smoothstep(0.010, 0.030 + px, edge + 0.03 * (B.g - 0.5))) * clamp(0.035 / px, 0.0, 1.0) * smoothstep(0.30, 0.62, A.r + 0.2 * B.g);
	c = mix(c, max(c * 2.1, vec3(0.26, 0.26, 0.25)), 0.6 * worn * (1.0 - v_burnt.g));
	c = mix(c, vec3(0.30, 0.31, 0.32), 0.20 * max(B.a, C.a) * plain * (1.0 - ru));
	float soot = clamp(v_burnt.g * 1.5 - 0.35 + 0.9 * (A.r - 0.5) + 0.4 * (B.g - 0.5), 0.0, 1.0) * step(0.004, v_burnt.g); c *= mix(1.0, 0.10, soot);
	float lies = dust.a * smoothstep(0.35, 0.92, wn.y) * smoothstep(0.30, 0.66, 0.55 * L.r + 0.45 * A.r + 0.10) * (1.0 - v_part.b); c = mix(c, dust.rgb * (0.8 + 0.4 * B.g), lies);
	v_rough = clamp(0.5 + 0.3 * ru + 0.4 * lies + 0.2 * soot + 0.2 * (A.g - 0.5), 0.3, 1.0);
	vec3 skin = c * (1.0 - v_part.b);
	float open = mix(fill, 1.0, COLOR.a);
	float shade = sun_at(v_world, wn) * smoothstep(0.0, 0.10, COLOR.a);
	vec3 sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) * open * clamp(1.0 + 0.5 * dot(wn, sun_dir), 0.4, 1.6);
	float slow = drift * 0.9 + v_world.x * 0.7, fire = mix(1.0, 0.62 + 0.30 * sin(slow) * sin(slow * 2.3 + 1.0) + 0.16 * sin(slow * 5.1), v_lamps.a); float awake = mix(1.0, rests, space_grey); vec3 lamp = v_lamps.rgb * fire * awake;
	sky += lamp + moon_ink * open * clamp(dot(wn, moon_way) * 1.6, 0.0, 1.0) * (0.35 + 0.65 * pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0)); // most of it along the edge
#ifndef NO_FIRE_LIGHT
	sky += fire_on_stone(field_light(v_world.xz + wn.xz * 4.0).rgb) * mix(vec3(1.0), vec3(0.72, 0.46, 0.36), DEAD) * (0.34 * open * clamp(0.75 - 0.5 * wn.y, 0.0, 1.0));
#endif
#ifdef DEEP
	skin = mix(skin, dot(skin, vec3(0.3, 0.6, 0.1)) * vec3(0.80, 1.0, 1.18), 0.9 * DEAD) * (1.0 - 0.45 * DEAD); // it stops nothing: far darker than what does
#else
	skin = mix(skin, dot(skin, vec3(0.3, 0.6, 0.1)) * vec3(0.84, 1.0, 1.14), 0.9 * DEAD) * (1.0 - 0.10 * DEAD); // fire beside it still lights it in its own colour
#endif
#ifdef DEEP
	if (hearth.w > 0.0) { vec3 to = hearth.xyz - v_world; to += hearth_along * clamp(-dot(to, hearth_along) / dot(hearth_along, hearth_along), -1.0, 1.0); float away = length(to); sky += hearth_ink * max(dot(wn, to / away), 0.0) * smoothstep(0.75, 0.15, wn.y) / (1.0 + away * away / (hearth.w * hearth.w)); }
#endif
	v_albedo = skin; v_shade = shade; v_sky = sky; v_gas_dark = v_gas_lit = vec3(0.0); v_sunk = 0.0; // all of them always: one that is left out shifts the others
#ifdef BEHIND // in the small picture (SpaceBehind) no lamp shines: the sun is worked out here, and the gas comes when that picture is laid under the ships
	vec2 way = normalize(sun_dir.xz); vec4 streak = textureLod(gas_map, vec2(dot(v_world.xz, vec2(-way.y, way.x)), dot(v_world.xz, way) * 0.07) * 0.0042 + 0.31, 1.0);
	float glows = v_part.b * (1.0 - v_lamps.a), gone = mix(deep_least, 1.0, smoothstep(deep_from, deep_gone, -v_world.y)), dusty = veil.a * smoothstep(0.52, 0.74, streak.x) * (0.5 + streak.y);
	vec3 seen = skin * (sun_colour * sun_strength * max(dot(wn, sun_dir), 0.0) * shade + sky) + COLOR.rgb * glows * 9.0;
	ALBEDO = vec3(0.0); EMISSION = mix(mix(seen, deep_ink, gone), veil.rgb, min(dusty, 1.0)) * mix(1.0, quiet, DEAD);
#else
	float far_off = clamp(0.03 + (length(VERTEX) / UNIT - fog_from) * fog_far, 0.0, 0.42);
	if (v_world.y < gas_y + 9.0 || far_off > 0.031) {
		vec3 dark, lit; float cover;
		gas_behind(FRAGCOORD.xy, dot_size, dark, lit, cover); v_gas_dark = dark; v_gas_lit = lit; // the very gas that lies in front of this spot
#ifdef DEEP
		float gone = mix(deep_least, 1.0, smoothstep(deep_from, deep_gone, -v_world.y)); v_gas_dark = mix(deep_ink * quiet, dark, cover); v_gas_lit = mix(deep_ink * quiet, lit, cover); v_sunk = gone + (1.0 - gone) * cover;
#else
		v_sunk = max(1.0 - exp(-max(gas_y + 1.7 - v_world.y, 0.0) * sink), far_off) * cover;
#endif
	}
	ALBEDO = vec3(1.0);
	float coals = v_lamps.a * clamp(v_lamps.g * 1.2, 0.0, 1.0) * smoothstep(0.50, 0.72, texture(steel, u / 2.3 + drift * 0.003).g * 0.6 + B.g * 0.5); // what still burns
	EMISSION = given((COLOR.rgb * v_part.b * 9.0 * awake * mix(1.0, fire, v_part.b * v_lamps.a) + vec3(1.0, 0.42, 0.13) * coals * coals * 3.0 * fire) * (1.0 - v_sunk));
#ifdef DEEP
	EMISSION *= pow(quiet, 4.0); // a lamp gives up more than the wall it hangs on: white points beside a hull are gunfire
#else
	EMISSION *= 1.0 - 0.92 * DEAD;
#endif
#endif
}

void light() {
	float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	if (LIGHT_IS_DIRECTIONAL) {
		vec3 sun = sun_colour * sun_strength * nl * ATTENUATION * v_shade, h = normalize(LIGHT + VIEW); float nh = clamp(dot(NORMAL, h), 0.0, 1.0), a = v_rough * v_rough, a2 = a * a, dn = nh * nh * (a2 - 1.0) + 1.0;
		vec3 c = v_albedo * (sun + v_sky) + (v_albedo * 0.35 + 0.02) * sun * min(a2 / (dn * dn) * 0.25, 5.0);
#ifdef DEEP
		c = mix(c, vec3(dot(c, vec3(0.3, 0.6, 0.1))), 0.6 - 0.6 * quiet) * quiet;
#else
		c *= pow(max(dot(c, vec3(0.3, 0.6, 0.1)) / 0.050, 1.0), -0.38 * DEAD); // its white glints go, its sunlit edge stays
#endif
		vec3 g = mix(v_gas_dark, v_gas_lit, ATTENUATION);
#ifndef NO_DOTS
		if (v_sunk > 0.45) g = dots(g, FRAGCOORD.xy, dot_size, dot_levels);
#endif
		DIFFUSE_LIGHT += stored(mix(c, g, v_sunk));
	} else {
		DIFFUSE_LIGHT += stored_on(v_albedo * LIGHT_COLOR * mix(vec3(1.0), vec3(0.62, 0.42, 0.36), DEAD) * (0.7 * lamp_falls(ATTENUATION) * (nl * 0.95 + 0.05) / PI), vec3(0.022));
	}
}
