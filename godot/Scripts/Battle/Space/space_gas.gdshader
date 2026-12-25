// The gas sheet under the field and the two thin veils far below it (checks L3 to L6 and L10). One flat plane under the ships; one looks through where it is open. What it looks like comes finished from SpaceGasView;
// here come what lies behind it (SpaceBehind), the live shadows of the ships and the dots.
shader_type spatial;
render_mode blend_mix, cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_seen.gdshaderinc"
#include "res://Scripts/Battle/Space/space_behind.gdshaderinc"
uniform float dot_size = 2.0;     // screen pixels
uniform float dot_levels = 15.0;

varying vec3 v_dark;
varying vec3 v_lit;

void vertex() {
	POSITION = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	// It lies behind everything that is solid, so that a rock can stand in the gas and fade into it instead of being cut off by it.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION.z = -POSITION.w * 0.99999;
#else
	POSITION.z = POSITION.w * 0.00001;
#endif
}

void fragment() {
	vec4 dark, lit; gas_in_dot(FRAGCOORD.xy, dot_size, dark, lit); vec4 far = behind_at(FRAGCOORD.xy) * (1.0 - min(dark.a, 1.0)); float a = dark.a + far.a; if (a < 0.004) discard;
	v_dark = (dark.rgb + far.rgb) / a; v_lit = (lit.rgb + far.rgb) / a;
	ALBEDO = vec3(1.0); ALPHA = min(a, 1.0);
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		vec3 c = mix(v_dark, v_lit, ATTENUATION);
#ifndef NO_DOTS
		DIFFUSE_LIGHT += dots_stored(c, FRAGCOORD.xy, dot_size, dot_levels);
#else
		DIFFUSE_LIGHT += stored(c);
#endif
	}
}
