// Fine dust at the height of the ships and a few flecks high over them (layer 8). VERTEX is the place in metres, UV the corner, CUSTOM0: light, points across (0: a fleck), metres across, its own number.
// A glint is one or two whole points of the picture, so it stays sharp and never flickers. A fleck is out of focus: soft, faint and wide, and gone before it can fill the picture.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform float point = 1.0; // pixels in a point
uniform float fewer = 0.0; // 1: every second grain is gone (SpaceScene.Pace)
uniform float focus = 230.0; // units: at this distance a thing is sharp
varying vec3 v_light;
varying vec2 v_at;
varying float v_soft;
void vertex() {
	vec4 p = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(VERTEX, 1.0)); vec3 at = VERTEX / UNIT;
	float far = p.w / UNIT, px = PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y * 0.5 / max(p.w, 1.0); // pixels in a metre there
	v_at = UV * 2.0 - 1.0; v_soft = step(CUSTOM0.y, 0.5);
	vec2 q = (p.xy / p.w * 0.5 + 0.5) * VIEWPORT_SIZE;
	if (v_soft < 0.5) { float s = CUSTOM0.y * point; q = floor(q) + UV * s; v_light = sun_colour * CUSTOM0.x * (0.12 + 0.88 * shade_on_stone(at)) * mix(1.0, 0.10, smoothstep(170.0, 380.0, far)); } // from far away a grain is nothing: there it would read as a star in front of the planet
	else {
		float blur = 5.0 * point * abs(focus / max(far, 1.0) - 1.0) + 1.5 * point, r = CUSTOM0.z * px * 0.5; q += v_at * (r + blur);
		v_light = sun_colour * CUSTOM0.x * (r * r / ((r + blur) * (r + blur))) * smoothstep(14.0, 60.0, far);
	}
#ifndef NO_FIRE_LIGHT
	v_light += fire_on_stone(field_light(at.xz).rgb) * CUSTOM0.x * 0.5 * (1.0 - v_soft) * (1.0 - smoothstep(170.0, 380.0, far));
#endif
	POSITION = vec4((q / VIEWPORT_SIZE * 2.0 - 1.0) * p.w, p.z, p.w);
	float stays = 1.0 - fewer * mod(CUSTOM0.w, 2.0); v_light *= stays;
	if (p.w <= 1.0 || stays <= 0.0) POSITION = vec4(9.0, 9.0, 0.0, 1.0);
}
void fragment() {
	vec3 c = v_light; if (v_soft > 0.5) c *= smoothstep(1.0, 0.25, length(v_at));
	ALBEDO = stored(c);
}
