// Windows, lamps and the mouths of the engines (check L14): they shine by themselves, brighter than white, so that the glow finds them.
shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled, shadows_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float power = 3.4;
uniform float mouth_from = 1e5;   // units along the ship: what shines behind this is an engine's mouth
uniform float engines_on = 1.0;
#ifdef WAR
uniform vec4 mouths[8];            // where the engines are, and how brightly each still burns after hits; only while mouth_n is not 0
uniform int mouth_n = 0;
uniform float lamps[8];           // how bright the lamps of each eighth of the ship are, from bow to stern
uniform float long_half = 1.0;    // half its length (units)
uniform float there = 1.0;
uniform float through = 1e6;
uniform float past = -1e6;
uniform float pale = 0.0;
#include "res://Scripts/Battle/Space/space_guns.gdshaderinc"
#endif
varying vec3 v_p;
void vertex() {
	v_p = VERTEX / UNIT;
#ifdef WAR
	swing(VERTEX, NORMAL, COLOR.a);
#endif
}
#ifdef WRECK
uniform float cut = 0.0;
uniform float half_side = 1.0;
uniform float cut_aside = 0.0;
#endif
void fragment() {
#ifdef WRECK
	if ((mix(v_p.z, v_p.x, cut_aside) - cut) * half_side < 0.6 - 0.4 * cut_aside) discard;
#endif
	float on = v_p.z > mouth_from ? engines_on : 1.0;
#ifdef WAR
	if (there < 1.0 && bayer4(FRAGCOORD.xy) >= there || v_p.z > through || v_p.z < past) discard;
	if (v_p.z > mouth_from && mouth_n > 0) {
		float least = 1e9;
		for (int i = 0; i < mouth_n; i++) { float d = distance(v_p.xy, mouths[i].xy); if (d < least) { least = d; on = engines_on * mouths[i].w; } }
	}
	if (v_p.z <= mouth_from) on = lamps[clamp(int((v_p.z / long_half * 0.5 + 0.5) * 8.0), 0, 7)];
	on *= 1.0 - pale;
#endif
	ALBEDO = stored(COLOR.rgb * power * on);
}
