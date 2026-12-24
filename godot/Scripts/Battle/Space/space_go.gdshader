// The one big button of the page before the battle: dots of the map in the player's blue, and a slow light that runs through them.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/MapDither.gdshaderinc"
uniform float points = 1.0;
uniform float much = 1.0; // 0: it can not be pressed, 1: it shines, more: the pointer is on it
uniform vec3 ink : source_color = vec3(0.353, 0.663, 0.941);
void fragment() {
	float size = max(1.0, round(2.0 * points)); ivec2 cell = ivec2(floor(FRAGCOORD.xy / size)); float wave = 0.5 + 0.5 * sin(UV.x * 5.0 - UV.y * 1.2 - TIME * 1.5); float edge = pow(abs(UV.x - 0.5) * 2.0, 2.0);
	float full = much * (0.16 + 0.34 * edge + 0.20 * wave * wave); bool on = full > bayer8(cell);
	COLOR = vec4(mix(vec3(0.047, 0.075, 0.130), ink, on ? 0.62 : 0.10 * much), 0.94);
}
