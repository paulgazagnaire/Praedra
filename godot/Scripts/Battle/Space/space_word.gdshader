// A word laid flat on the field, bent along a circle (check L22). Light only, like the lines.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D word : filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 colour = vec3(0.4, 0.6, 0.9);
void fragment() {
	ALBEDO = given(added(colour * texture(word, UV).r * 1.5, 1.0));
	ALPHA = 0.0;
}
