// A young star that stands in a thick cloud (SpaceClouds): a hard white point, a soft light around it and four faint rays. It is added onto the picture.
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled, fog_disabled, cull_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec3 colour = vec3(1.0);
void vertex() { // always turned to the camera
	mat4 m = VIEW_MATRIX * MODEL_MATRIX;
	POSITION = PROJECTION_MATRIX * (vec4(m[3].xyz, 1.0) + vec4(VERTEX.xy, 0.0, 0.0));
}
void fragment() {
	vec2 q = UV * 2.0 - 1.0; float r = length(q); if (r > 1.0) discard;
	float fall = (1.0 - r) * (1.0 - r), core = exp(-r * r * 2600.0) * 9.0 + exp(-r * r * 420.0) * 1.6, soft = fall * fall * (0.05 + 0.030 / (r + 0.06));
	vec2 a = abs(q); float rays = (exp(-a.y * 130.0) * exp(-a.x * 11.0) + exp(-a.x * 130.0) * exp(-a.y * 11.0)) * 0.55 * fall;
	vec3 c = mix(colour, vec3(1.0), 0.75) * core + colour * (soft + rays);
	ALBEDO = given_on(c, 1.0);
}
