// The gas sheet under the field and the two thin veils far below it (checks L3 to L6 and L10). One flat plane under the ships; one looks through where it is open.
// It takes the live shadows of the ships and the finished ones of the rocks. The dots are put on here and on what lies behind it, so nothing that is drawn over the gas has any.
shader_type spatial;
render_mode blend_mix, cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform float dot_size = 2.0;     // screen pixels
uniform float dot_levels = 15.0;
uniform vec4 veil = vec4(0.017, 0.044, 0.0375, 0.6); // the veils' colour, and how much of them

varying vec3 v_at;
varying vec3 v_dark;
varying vec3 v_lit;
varying vec4 v_veil;
varying float v_cover;
varying float v_shade;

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
	vec3 dark, lit; float cover;
	vec3 d = normalize(v_at / UNIT - eye);
	gas_colour(eye, d, dark, lit, cover);
	v_shade = shade_on_gas((eye + d * ((gas_y - eye.y) / d.y)).xz);
	v_dark = dark; v_lit = lit; v_cover = cover; v_veil = vec4(0.0);
	if (veil.a > 0.0 && cover < 0.97) { // far below, 8 km and 2.5 km under the ships: they slide more slowly than the sheet
		vec2 far = (eye + d * ((-178.0 - eye.y) / d.y)).xz, near = (eye + d * ((-56.0 - eye.y) / d.y)).xz;
		vec4 a = texture(gas_map, far * 0.00125 + 0.21 + gas_banks.zy), b = texture(gas_map, vec2(near.y, -near.x) * 0.0019 + 0.63 + gas_banks.yz);
		float fa = veil.a * smoothstep(0.42, 0.78, a.x) * (0.55 + 0.6 * a.y), fb = veil.a * 0.8 * smoothstep(0.46, 0.80, b.x) * (0.5 + 0.7 * b.y);
		vec3 ca = veil.rgb * (0.55 + 1.3 * a.z + 0.5 * a.w), cb = veil.rgb * (0.75 + 1.5 * b.z + 0.6 * b.w);
		v_veil.a = 1.0 - (1.0 - fa) * (1.0 - fb); v_veil.rgb = (ca * fa * (1.0 - fb) + cb * fb) / max(v_veil.a, 1e-4);
	}
	ALBEDO = vec3(1.0);
	ALPHA = clamp(cover + (1.0 - cover) * v_veil.a, 0.0, 1.0);
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		vec3 c = mix(v_dark, v_lit, ATTENUATION * v_shade);
		float all = v_cover + (1.0 - v_cover) * v_veil.a;
		c = (c * v_cover + v_veil.rgb * (v_veil.a * (1.0 - v_cover))) / max(all, 1e-4);
#ifndef NO_DOTS
		DIFFUSE_LIGHT += dots_stored(c, FRAGCOORD.xy, dot_size, dot_levels);
#else
		DIFFUSE_LIGHT += stored(c);
#endif
	}
}
