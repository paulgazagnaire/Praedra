// The darker places of the picture where words stand (70-the-battle-screen, A1): no box, a shade that dissolves into the dots of the map, 8 by 8, two points each, locked to the screen.
// Every place is one rectangle of the node; where two of them meet only the darker one draws, so nothing is darkened twice.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/MapDither.gdshaderinc"
const int MOST = 10;
uniform vec4 place[MOST]; // left, top, right, bottom of the full shade, in points
uniform vec4 fades[MOST]; // how far it takes to each side until there is none
uniform float lit[MOST]; // 0 gone, 1 there: it comes and goes dot by dot
uniform int many = 0;
uniform vec4 holes[8]; // middle and half size of what shines through
uniform int open = 0;
uniform float points = 1.0; // pixels of the screen in a point
uniform vec3 dark : source_color = vec3(0.035, 0.043, 0.067);
varying flat int v_me;
void vertex() { v_me = int(COLOR.r * 255.0 + 0.5); }
float here(int i, vec2 p) {
	vec4 a = place[i], f = max(fades[i], vec4(0.01));
	return smoothstep(a.x - f.x, a.x, p.x) * smoothstep(a.y - f.y, a.y, p.y) * (1.0 - smoothstep(a.z, a.z + f.z, p.x)) * (1.0 - smoothstep(a.w, a.w + f.w, p.y));
}
void fragment() {
	float size = max(1.0, round(2.0 * points)); ivec2 cell = ivec2(floor(FRAGCOORD.xy / size)); vec2 at = (vec2(cell) + 0.5) * size / points; float sieve = bayer8(cell), most = 0.0; int who = -1;
	for (int i = 0; i < many; i++) { if (lit[i] <= sieve) continue; float a = here(i, at); if (a > most) { most = a; who = i; } }
	if (who != v_me) discard;
	for (int i = 0; i < open; i++) most *= 0.12 + 0.88 * smoothstep(0.85, 1.25, length((at - holes[i].xy) / holes[i].zw));
	COLOR = vec4(dark, min(0.86, (most * 1.02 > sieve ? 0.50 + 0.30 * most : 0.0) + max(0.0, most - 0.55) / 0.45 * 0.35));
}
