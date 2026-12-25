// What stands on the orbital ring of Charter, far below the field: houses, arches, docks (SpaceKit). Sun and shadow from the shape alone, so it is cheap; lit windows; it fades into the air with the distance.
shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float dot_size = 2.0;
uniform float drift = 0.0;
varying vec3 v_n;
varying vec4 v_own;
void vertex() { v_n = normalize(mat3(MODEL_MATRIX) * NORMAL); v_own = CUSTOM0; }
void fragment() {
	vec3 n = normalize(v_n); float open = COLOR.a;
	vec3 light = sun_colour * 2.2 * max(dot(n, sun_dir), 0.0) * smoothstep(0.10, 0.55, open) + mix(vec3(0.085, 0.072, 0.052), sky_light, 0.5 + 0.5 * n.y) * (0.25 + 0.75 * open);
	vec3 c = COLOR.rgb * vec3(0.80, 0.80, 0.82) * light * (1.0 - v_own.b) + COLOR.rgb * v_own.b * 6.0; float air = 1.0 - exp(-max(length(VERTEX) / 1000.0 - 14.0, 0.0) / 95.0) * 0.9; c = mix(c, vec3(0.016, 0.021, 0.030), air);
#ifndef NO_DOTS
	ALBEDO = dots_stored(c, FRAGCOORD.xy, dot_size, 15.0);
#else
	ALBEDO = stored(c);
#endif
}
