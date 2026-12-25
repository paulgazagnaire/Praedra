// Sparks of the moon's core on their way out of the canyon: dark red ones and a few that are still hot.
shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
varying flat vec3 v_ink;

void vertex() {
	float hot = INSTANCE_CUSTOM.r * INSTANCE_CUSTOM.r * (1.0 - 0.7 * INSTANCE_CUSTOM.g); v_ink = mix(vec3(0.20, 0.012, 0.008), vec3(1.30, 0.36, 0.10), hot * hot);
}
void fragment() { ALBEDO = v_ink; }
