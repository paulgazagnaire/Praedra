// The attackers' edge on its way in: a straight row of dots like those of the edge of the field, and brighter (SpaceRim.Front).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#define KEEPS_COLOUR // in the grey order view
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec4 line = vec4(0.0, 0.0, 1.0, 0.0); // x, z of its middle (metres), and the direction along it
uniform float half_long = 7500.0; // metres from its middle to where it meets the edge of the field
uniform float apart = 64.0;       // metres between two dots: a power of two, so that a dot has a place of its own on the line and never crawls
uniform float first = -512.0;     // the number of the first one drawn; the one in the middle is 0
uniform float between = 1.0;      // how much is seen of every second dot: they come and go softly while the picture zooms
uniform float wide = 1.0;         // pixels
uniform float strength = 0.75;
varying float v_seen;
void vertex() {
	float n = first + float(INSTANCE_ID), s = n * apart;
	vec4 p = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(line.x + line.z * s, 0.0, line.y + line.w * s, 1.0));
	v_seen = (mod(n, 2.0) < 0.5 ? 1.0 : between) * step(abs(s), half_long);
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
