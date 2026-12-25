// What stands on the orbital ring of Charter, far below the field: houses, arches, docks (SpaceKit). Sun and shadow from the shape alone, so it is cheap; lit windows; it fades into the air with the distance.
shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float dot_size = 2.0;
uniform float drift = 0.0;
uniform vec3 middle = vec3(0.0, -60.0, 0.0); // kilometres
uniform float radius = 45.0;
varying vec3 v_at;
varying vec3 v_n;
varying vec4 v_own;
void vertex() { v_n = normalize(mat3(MODEL_MATRIX) * NORMAL); v_own = CUSTOM0; v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / 1000.0;
	{ // the camera's far end lies nearer than the far side of the ring: behind it things keep their order, squeezed into the last bit of depth
		vec4 seen = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); POSITION = PROJECTION_MATRIX * seen;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
		POSITION.z = min(POSITION.z, POSITION.w * (0.99998 - 0.4 / max(-seen.z, 1.0)));
#else
		POSITION.z = max(POSITION.z, POSITION.w * (0.00002 + 0.4 / max(-seen.z, 1.0)));
#endif
	}
}
void fragment() {
	{ vec3 eye = CAMERA_POSITION_WORLD / 1000.0, d = v_at - eye; float far = length(d); d /= far; vec3 to = middle - eye; float along = dot(to, d), near2 = dot(to, to) - along * along; if (near2 < radius * radius && along - sqrt(radius * radius - near2) < far) discard; } // behind the world
	vec3 n = normalize(v_n); float open = COLOR.a;
	vec3 light = sun_colour * 2.2 * max(dot(n, sun_dir), 0.0) * smoothstep(0.10, 0.55, open) + mix(vec3(0.085, 0.072, 0.052), sky_light, 0.5 + 0.5 * dot(n, normalize(v_at - middle))) * (0.25 + 0.75 * open);
	vec3 c = COLOR.rgb * vec3(0.62, 0.62, 0.64) * light * (1.0 - v_own.b) + COLOR.rgb * v_own.b * 6.0; float air = 1.0 - exp(-max(length(VERTEX) / 1000.0 - 14.0, 0.0) / 150.0) * 0.8; c = mix(c, vec3(0.016, 0.021, 0.030), air);
#ifndef NO_DOTS
	ALBEDO = dots_stored(c, FRAGCOORD.xy, dot_size, 15.0);
#else
	ALBEDO = stored(c);
#endif
}
