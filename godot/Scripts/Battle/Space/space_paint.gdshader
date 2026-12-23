// For the checks only (SpaceScene.Paint): which ship a spot of the picture belongs to, and whether its plate faces the sun.
shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled, shadows_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec3 colour = vec3(1.0);
void fragment() {
	float s = dot(normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), sun_dir);
	ALBEDO = colour * 2.0 * (s > 0.35 ? 1.0 : s > 0.0 ? 0.25 : 0.08);
}
