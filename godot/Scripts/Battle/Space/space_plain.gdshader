// A plain solid thing (stand-in): one colour, the sun, the finished shadows, half sunk in the gas.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 stone = vec3(0.115, 0.125, 0.118);
uniform float sun_strength = 4.8;
uniform float dot_size = 2.0;
uniform float fog_far = 0.0018;
uniform float fog_from = 160.0;
varying vec3 v_world; varying vec3 v_sky; varying vec3 v_dark; varying vec3 v_lit; varying float v_sunk; varying float v_shade;
void vertex() { v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT; }
void fragment() {
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), eye = CAMERA_POSITION_WORLD / UNIT, d = normalize(v_world - eye), dark, lit; float cover;
	gas_colour(eye, d, dark, lit, cover); v_dark = dark; v_lit = lit; v_shade = shade_at(v_world + wn * 0.6); v_sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y);
#ifndef NO_FIRE_LIGHT
	v_sky += fire_on_stone(field_light(v_world.xz + wn.xz * 4.0).rgb) * 0.32 * clamp(0.75 - 0.5 * wn.y, 0.0, 1.0);
#endif
	v_sunk = (1.0 - exp(-max(gas_y + 1.7 - v_world.y, 0.0) * 0.20)) * cover; ALBEDO = vec3(1.0);
}
void light() {
	if (LIGHT_IS_DIRECTIONAL) DIFFUSE_LIGHT += stored(mix(stone * (sun_colour * sun_strength * clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * ATTENUATION * v_shade + v_sky), mix(v_dark, v_lit, ATTENUATION), v_sunk));
	else DIFFUSE_LIGHT += stored_on(stone * LIGHT_COLOR * (0.6 * lamp_falls(ATTENUATION) * clamp(dot(NORMAL, LIGHT), 0.0, 1.0) / PI), vec3(0.022));
}
