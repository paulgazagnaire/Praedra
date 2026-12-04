// The influence field (GalaxyView.Influence.cs) turned into opaque pieces inside the zones' CanvasGroup: red = your zone, green = the
// enemy's. The texture holds each side's smoothly merged pressure in map units (r yours, g the enemy's), read filtered, so the edges are
// round before the look steps them. An exact tie goes to the enemy here; whether a world there is contested is the rule's call
// (m6-influence-zones §Z4), never the drawing's.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D field : filter_linear, repeat_disable;   // the same texture as TEXTURE, read smoothly (the map's default filter is nearest)

void fragment() {
	vec2 t = texture(field, UV).rg;
	float a = t.r, b = t.g;   // pressures in map units (half floats)
	if (a < 0.0 && b < 0.0) COLOR = vec4(0.0);
	else COLOR = a > b ? vec4(1.0, 0.0, 0.0, 1.0) : vec4(0.0, 1.0, 0.0, 1.0);
}
