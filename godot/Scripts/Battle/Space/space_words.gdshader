// What stands on such a place: words, icons, bars. It comes and goes with the shade, dot by dot.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/MapDither.gdshaderinc"
uniform float lit = 1.0;
uniform float points = 1.0;
void fragment() { if (lit < 1.0 && lit <= bayer8(ivec2(floor(FRAGCOORD.xy / max(1.0, round(2.0 * points)))))) discard; }
