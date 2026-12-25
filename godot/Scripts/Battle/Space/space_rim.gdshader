// The edge of the field: a circle of dots on the plane of the ships, each one point of the screen wide and sharp, however far the camera is (SpaceRim).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#define KEEPS_COLOUR // in the grey order view
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float radius = 7500.0;   // metres
uniform vec2 middle = vec2(0.0); // x, z of the middle of the circle, metres
uniform float count = 1536.0;    // dots all round, a whole number: a dot has a place of its own on the circle and never crawls
uniform float first = 0.0;       // the number of the first one drawn
uniform float between = 1.0;     // how much is seen of every second dot: they come and go softly while the picture zooms
uniform float wide = 1.0;        // pixels
uniform float strength = 0.32;  // a quarter of white for the eye: the light behind is added up in light, not in the picture's colours
uniform vec4 calls[8];           // x, z of a place on the circle that calls (metres), and how loudly
uniform int call_n = 0;
uniform vec4 closed = vec4(0.0);  // x, z of a place on the closing edge and the direction in which it moves: behind it this one counts no more
varying float v_seen;
void vertex() {
	float n = first + float(INSTANCE_ID), a = n / count * TAU;
	vec3 at = vec3(sin(a) * radius, 0.0, -cos(a) * radius);
	v_seen = mod(n, 2.0) < 0.5 ? 1.0 : between;
	float loud = 0.0;
	for (int i = 0; i < call_n; i++) loud = max(loud, calls[i].z * smoothstep(850.0, 650.0, distance(at.xz, calls[i].xy)));
	v_seen *= (1.0 + 1.6 * loud) * step(0.0, dot(at.xz - closed.xy, closed.zw));
	at.xz += middle;
	vec4 p = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(at, 1.0));
	vec2 px = floor((p.xy / p.w * 0.5 + 0.5) * VIEWPORT_SIZE - 0.5 * wide + 0.5) + (VERTEX.xz + 0.5) * wide; // on whole pixels, or it would be a blur
	POSITION = vec4((px / VIEWPORT_SIZE * 2.0 - 1.0) * p.w, p.z, p.w);
	if (p.w <= 0.0) POSITION = vec4(9.0, 9.0, 0.0, 1.0);
}
void fragment() {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	ALBEDO = vec3(1.0);
#else
	ALBEDO = vec3(STORE);
#endif
	ALPHA = strength * v_seen;
}
