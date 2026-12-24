// The page before the battle: the chosen place behind everything (SpaceChart), dot for dot, and one dissolving into the next.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/MapDither.gdshaderinc"
uniform sampler2D was : filter_nearest, repeat_disable;
uniform sampler2D now : filter_nearest, repeat_disable;
uniform float turn = 0.0; // 0 the old one, 1 the new one
uniform float unit = 1.0; // pixels of the screen in one of the picture
void fragment() {
	ivec2 p = ivec2(floor(FRAGCOORD.xy / unit)); vec3 c = vec3(0.027, 0.031, 0.051);
	if (turn > bayer8(p / 2)) c = texelFetch(now, min(p, textureSize(now, 0) - 1), 0).rgb; else c = texelFetch(was, min(p, textureSize(was, 0) - 1), 0).rgb;
	COLOR = vec4(c, 1.0);
}
