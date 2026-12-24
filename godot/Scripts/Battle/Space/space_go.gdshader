// The one big button of the page before the battle: dots of the map in the player's blue, a slow light that runs through them, and a glow round it that dissolves into the page.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/MapDither.gdshaderinc"
uniform float points = 1.0;
uniform float much = 1.0; // 0: it can not be pressed, 1: it shines, more: the pointer is on it
uniform vec2 box = vec2(300.0, 56.0); // the button, in points
uniform vec2 halo = vec2(150.0, 7.0); // how far the glow may reach beside it: words stand over and under it
uniform vec3 ink : source_color = vec3(0.353, 0.663, 0.941);
void fragment() {
	float size = max(1.0, round(2.0 * points)); ivec2 cell = ivec2(floor(FRAGCOORD.xy / size)); float sieve = bayer8(cell);
	vec2 p = UV * (box + 2.0 * halo) - halo, out_by = max(max(-p, p - box), vec2(0.0)); float far = length(out_by / halo); vec2 at = clamp(p / box, vec2(0.0), vec2(1.0));
	float wave = 0.5 + 0.5 * sin(at.x * 5.0 - at.y * 1.2 - TIME * 1.5);
	if (far > 0.0) { float glow = much * (0.34 + 0.22 * wave) * pow(max(0.0, 1.0 - far), 1.6); if (glow <= sieve) discard; COLOR = vec4(ink, 0.55); }
	else { float edge = pow(abs(at.x - 0.5) * 2.0, 2.0), full = much * (0.16 + 0.34 * edge + 0.20 * wave * wave); COLOR = vec4(mix(vec3(0.047, 0.075, 0.130), ink, full > sieve ? 0.62 : 0.10 * much), 0.94); }
}
