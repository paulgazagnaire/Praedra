// The ring of the pale giant (The Rings), out of its finished picture (rings_view.gdshader): here only the ships' shadows and the dots come on.
shader_type spatial;
render_mode blend_mix, cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D seen : repeat_disable, filter_nearest;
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
	ivec2 all = textureSize(seen, 0), at = min(ivec2(FRAGCOORD.xy / dot_size), ivec2(all.x / 2, all.y) - 1); vec4 dark = texelFetch(seen, at, 0);
	v_dark = dark.rgb; v_lit = texelFetch(seen, at + ivec2(all.x / 2, 0), 0).rgb; ALBEDO = vec3(1.0); ALPHA = dark.a;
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
