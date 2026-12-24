// The wall of haze around the field (check L9). Shape, billows and sunlight come finished from SpaceEdge. It has dots, because it is gas (check L10).
shader_type spatial;
#ifdef SOLID
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
#else
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, depth_draw_always;
#endif
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
uniform sampler2D deck_map : repeat_enable, filter_linear_mipmap; // SpaceEdge: sunlight, height
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
const float TILE = 230.0; // SpaceEdge.Tile
varying vec3 v_world;
varying float v_face;

void vertex() {
	v_world = VERTEX / UNIT;
	v_face = smoothstep(-0.15, 0.80, dot(NORMAL, sun_dir)); // the bank as a whole: its sunny side and the side in its own shade
}

void fragment() {
	vec2 p = v_world.xz, sd = normalize(sun_dir.xz);
	vec2 deck = texture(deck_map, p / TILE).rg;
	float r = length(p), calm = smoothstep(176.0, 300.0, r); // far behind the bank it is only haze
	vec4 m = texture(gas_map, gas_uv(p) * 0.62);
	float broad = m.x, g = clamp(sun_side(p, sd) + 0.2 * (broad - 0.5), 0.0, 1.0);
	float sun = mix(0.16, 1.0, g * g * (3.0 - 2.0 * g)) * mix(0.40, 1.75, v_face) * mix(0.65, 1.35, broad);
	deck = mix(deck, vec2(0.40, 0.5), 0.20 + 0.62 * calm);
	vec3 tint = mix(gas_mid, gas_hi, 0.22 + 0.35 * deck.g + 0.45 * (m.z * 0.6 + m.w * 0.4) + 0.25 * (m.y - 0.5)) * 1.1;
	vec3 c = tint * (vec3(1.10, 1.03, 0.92) * deck.r * sun * 0.57 + vec3(0.20, 0.27, 0.28) * (0.22 + 0.25 * deck.g));
#ifndef NO_FIRE_LIGHT
	c += tint * field_light(p).rgb * 0.45;
#endif
	float thick = v_world.y - GAS_Y;
#ifndef NO_DOTS
	c = dots(c, FRAGCOORD.xy, dot_size, dot_levels);
#endif
	ALBEDO = given(c);
#ifndef SOLID
	float wisp = texture(noise, p * 0.021).r + 0.5 * (texture(noise, p * 0.073).r - 0.5);
	ALPHA = max(smoothstep(0.0, 1.0, clamp((thick - 4.0 * wisp) / 6.5, 0.0, 1.0)), smoothstep(202.0, 222.0, r)); // it ends in wisps, not in a line
#endif
}
