// An asteroid (check L8): smooth, bright on the sunny side, dark on ours. Its skin and the shadows on it come finished from SpaceBake; only ships still throw live ones on it. The part that stands in the gas fades into the gas behind it.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_seen.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform sampler2D stone_map : repeat_disable, filter_linear_mipmap;   // SpaceBake.Skin.Stone: fine slopes (world), colour
uniform sampler2D stone_light : repeat_disable, filter_linear_mipmap; // SpaceBake.Skin.Light: how much of the sun each spot sees past this rock and the others
uniform float stone_px = 1024.0;                                      // pixels across stone_map
uniform vec3 middle;                                                  // of the rock, units
uniform vec3 stone = vec3(0.115, 0.125, 0.118); // SpaceRocks.Tone
uniform float sun_strength = 4.8;
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform float fog_far = 0.0018;
uniform float fog_from = 160.0;

varying vec3 v_n;
varying vec3 v_world;
varying vec3 v_albedo;
varying vec3 v_sky;
varying vec3 v_gas_dark;
varying vec3 v_gas_lit;
varying float v_sunk;
varying float v_low;
varying float v_shade;

void vertex() {
	v_n = (MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT;
}

// the ball of directions around the rock's middle, unrolled into a square (SpaceBake.Unroll)
vec2 unrolled(vec3 d) {
	d /= abs(d.x) + abs(d.y) + abs(d.z);
	vec2 q = d.y >= 0.0 ? d.xz : (1.0 - abs(d.zx)) * vec2(d.x < 0.0 ? -1.0 : 1.0, d.z < 0.0 ? -1.0 : 1.0);
	return q * 0.5 + 0.5;
}

void fragment() {
	vec3 way = normalize(v_world - middle);
	vec2 at = unrolled(way);
	float lod = max(log2(sqrt(length(dFdx(way)) * length(dFdy(way))) * stone_px * 0.27), 0.0);
	vec4 st = textureLod(stone_map, at, lod);
	v_shade = textureLod(stone_light, at, max(lod - 1.0, 0.0)).r;
#ifdef NO_SHADE
	v_shade = 1.0;
#endif
	vec3 n = normalize(v_n);
	vec3 slope = (st.rgb * 255.0 - 128.0) / 127.0 * 2.0; // SpaceBake.SlopeMost
	vec3 wn = normalize(n - (slope - dot(slope, n) * n));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
	v_albedo = stone * st.a * 2.5;
	v_sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) * clamp(1.0 + 1.6 * dot(wn - n, sun_dir), 0.4, 2.2); // the haze on the sun's side glows a little: it draws the folds of the dark side
#ifndef NO_FIRE_LIGHT
	v_sky += fire_beside(burnt_out(v_albedo * fire_on_wall(field_light(v_world.xz + wn.xz * 5.0).rgb) * 0.95 * clamp(0.80 - 0.45 * wn.y, 0.0, 1.0))) / max(v_albedo, vec3(0.001)); // light() times the colour
#endif
	// the mist climbs its foot in tongues, or the rock is cut off along a ruler
	vec2 lie = vec2(v_world.x - 0.8 * v_world.z, 1.6 * v_world.y); float sunk = 0.0, ragged = 0.0, fine = log2(max(length(fwidth(lie)), 1e-4) * 7.0);
	if (v_world.y < gas_y + 46.0) {
		float tongue = 0.60 * textureLod(gas_map, lie * 0.021, max(fine, 0.0)).x + 0.40 * textureLod(gas_map, lie * 0.075 + 0.4, max(fine + 1.8, 0.0)).x;
		sunk = 1.0 - exp(-max(gas_y + 7.0 + 17.0 * smoothstep(0.40, 0.68, tongue) - v_world.y, 0.0) * 0.20); // where the sheet itself begins the rock is gone already: there it would cut it off
		ragged = (3.6 * sin(lie.x * 0.085) + 2.0 * sin(lie.x * 0.19 + 1.0) + 0.8 * sin(lie.x * 0.43 + 2.0)) * smoothstep(46.0, 30.0, v_world.y - gas_y) * UNIT * PROJECTION_MATRIX[1][1] / max(-(VIEW_MATRIX * vec4(v_world * UNIT, 1.0)).z, 0.01) * 0.5 * VIEWPORT_SIZE.y; // the rock's own shadow ends on the sheet along a level line: on the rock that line goes up and down like the edge of a mist
	}
	vec3 dark, lit; float cover; gas_behind(FRAGCOORD.xy + vec2(0.0, ragged), dot_size, dark, lit, cover); v_gas_dark = dark; v_gas_lit = lit; // the very gas that lies in front of this spot; above the sheet the one behind it, so that nothing changes where the sheet begins
	v_low = (1.0 - exp(-max(gas_y + 1.7 - v_world.y, 0.0) * 0.20)) * cover; // dots only where the sheet itself lies in front: a tongue is smooth like the rock
	v_sunk = max(sunk, clamp(0.05 + (length(VERTEX) / UNIT - fog_from) * fog_far, 0.0, 0.42)) * cover; // where the sheet is open one sees its foot
	ALBEDO = vec3(1.0);
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0), sun = ATTENUATION * v_shade;
		vec3 c = v_albedo * (sun_colour * sun_strength * nl * sun + v_sky);
		vec3 g = mix(v_gas_dark, v_gas_lit, ATTENUATION);
#ifndef NO_DOTS
		if (v_low > 0.45) g = dots(g, FRAGCOORD.xy, dot_size, dot_levels);
#endif
		DIFFUSE_LIGHT += stored(mix(c, g, v_sunk));
	} else {
		DIFFUSE_LIGHT += lamp_joins(stored_on(burnt_out(v_albedo * lamp_on_stone(LIGHT_COLOR) * (0.4 * lamp_beside(ATTENUATION) * clamp(dot(NORMAL, LIGHT), 0.0, 1.0) / PI)), vec3(0.022)), DIFFUSE_LIGHT);
	}
}
