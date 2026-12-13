// A map layer's halo behind a system (GalaxyView.Halos.cs): a ring from 2 px outside the sphere to the rim, its colour in COLOR, UV.x 0 at the
// inner edge and 1 at the rim; dots dense next to the sphere, thinning fast toward the rim (Paul 2026-12-13: "as dense at the center but way less
// dense on the outside").
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/MapDither.gdshaderinc"

uniform float unit_px = 1.0;
uniform vec2 grid_origin = vec2(0.0);
uniform float peak = 0.9;         // the density next to the system
uniform float falloff = 2.4;      // how fast the dots thin out (1 = straight; higher = sparse sooner)
uniform float dot_alpha = 0.9;

void fragment() {
	float t = clamp(UV.x, 0.0, 1.0);
	float density = peak * pow(1.0 - t, falloff);
	if (!dot_lit(FRAGCOORD.xy, density, unit_px, grid_origin)) discard;
	COLOR = vec4(COLOR.rgb, COLOR.a * dot_alpha);
}
