// A ring world or a shell far below the field: the Planet Maker's own finished picture of it (SpaceSkin), flat, looking at the middle of the field.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec4 ball = vec4(0.0, -1600.0, 0.0, 600.0); // middle and radius, units
uniform vec3 map_x; uniform vec3 map_y;
uniform float reach = 1.4; // half the picture's width, radii
uniform sampler2D picture : repeat_disable, filter_linear_mipmap, hint_default_transparent;
uniform float bright = 1.0; uniform float quiet = 1.0;
uniform float dot_size = 2.0;

void vertex() {
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4((ball.xyz + (map_x * VERTEX.x + map_y * VERTEX.y) * ball.w * reach) * UNIT, 1.0)); UV = vec2(VERTEX.x, -VERTEX.y) * 0.5 + 0.5;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION.z = POSITION.w * 0.99999;
#else
	POSITION.z = POSITION.w * 0.00001;
#endif
}

void fragment() {
	vec4 t = texture(picture, UV); if (t.a < 0.004) discard; float l = dot(t.rgb, vec3(0.3, 0.6, 0.1)); vec3 c = mix(vec3(l), t.rgb, 0.62); c = c * c * sun_colour * 2.3 * bright * quiet;
#ifndef NO_DOTS
	ALBEDO = dots_stored(c, FRAGCOORD.xy, dot_size, 15.0);
#else
	ALBEDO = stored(c);
#endif
	ALPHA = t.a;
}
