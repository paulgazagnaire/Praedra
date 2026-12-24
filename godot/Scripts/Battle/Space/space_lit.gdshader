// Windows, lamps and the mouths of the engines (check L14): they shine by themselves, brighter than white, so that the glow finds them.
shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled, shadows_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float power = 3.4;
uniform float mouth_from = 1e5;   // units along the ship: what shines behind this is an engine's mouth
uniform float engines_on = 1.0;
varying vec3 v_p;
void vertex() { v_p = VERTEX / UNIT; }
#ifdef WRECK
uniform float cut = 0.0;
uniform float half_side = 1.0;
#endif
void fragment() {
#ifdef WRECK
	if ((v_p.z - cut) * half_side < 0.6) discard;
#endif
	ALBEDO = stored(COLOR.rgb * power * (v_p.z > mouth_from ? engines_on : 1.0));
}
