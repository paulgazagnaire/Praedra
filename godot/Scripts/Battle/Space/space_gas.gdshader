// The gas sheet under the field, with the planet far below it (checks L3 to L6 and L10). One flat plane 150 m under the ships.
// It takes the real shadows of rocks and ships. The dots are put on here and nowhere else, so nothing that is drawn over the gas has any.
shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
uniform float dot_size = 2.0;     // screen pixels
uniform float dot_levels = 15.0;

varying vec3 v_at;
varying vec3 v_dark;
varying vec3 v_lit;

void vertex() {
	v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	POSITION = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	// It lies behind everything that is solid, so that a rock can stand in the gas and fade into it instead of being cut off by it.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION.z = -POSITION.w * 0.99999;
#else
	POSITION.z = POSITION.w * 0.00001;
#endif
}

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT;
	vec3 dark, lit;
	gas_colour(eye, normalize(v_at / UNIT - eye), dark, lit);
	v_dark = dark; v_lit = lit;
	ALBEDO = vec3(1.0);
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		vec3 c = mix(v_dark, v_lit, ATTENUATION);
#ifndef NO_DOTS
		c = dots(c, FRAGCOORD.xy, dot_size, dot_levels);
#endif
		DIFFUSE_LIGHT += c;
	}
}
