// A ring under the ships, out of its finished picture (The Rings: rings_view.gdshader; The Dust Ring: dustring_view.gdshader): here only the ships' shadows and the dots come on.
shader_type spatial;
render_mode blend_mix, cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform sampler2D seen : repeat_disable, filter_nearest;
uniform float in_shade = 0.0; // 0: the picture has two halves, left in the shadow of the ships, right in the sun. Over 0: it has one, in the sun, and a shadow leaves so much of it
uniform float shade_in_night = 0.92; // in the planet's shadow there is no sun that a ship could stand in: her own shadow is gone there but for this much of the ground, and goes at the soft edge
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
varying vec3 v_dark;
varying vec3 v_lit;

void vertex() {
	POSITION = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION.z = -POSITION.w * 0.99999;
#else
	POSITION.z = POSITION.w * 0.00001; // behind everything solid
#endif
}

void fragment() {
	ivec2 all = textureSize(seen, 0), at = min(ivec2(FRAGCOORD.xy / dot_size), ivec2(in_shade > 0.0 ? all.x : all.x / 2, all.y) - 1); vec4 dark = texelFetch(seen, at, 0);
	v_dark = dark.rgb; if (in_shade > 0.0) { v_lit = v_dark; vec3 there = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT; v_dark *= mix(shade_in_night, in_shade, smoothstep(0.15, 0.95, planet_leaves(there))); } else v_lit = texelFetch(seen, at + ivec2(all.x / 2, 0), 0).rgb; ALBEDO = vec3(1.0); ALPHA = dark.a;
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
