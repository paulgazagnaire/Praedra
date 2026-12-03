// The coloured territory under the galaxy map (GalaxyView.Territory.cs), drawn by a CanvasGroup: screen_tex holds its pieces, drawn
// opaque: red = your territory, green = the enemy's. Out of them: an even fill, and a one-pixel edge where a side's pieces end.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_nearest;
uniform vec4 you_col : source_color = vec4(0.35, 0.66, 0.94, 1.0);
uniform vec4 enemy_col : source_color = vec4(0.94, 0.5, 0.28, 1.0);
uniform float fill = 0.15;          // a tinted sector's fill, on the near-black map (after the backdrop's veil)
uniform float edge_alpha = 0.85;    // the territory's outer edge

float side_of(vec2 uv, int ch) {
	vec4 t = textureLod(screen_tex, uv, 0.0);
	return ch == 0 ? t.r : t.g;
}

void fragment() {
	vec4 m = textureLod(screen_tex, SCREEN_UV, 0.0);
	int ch = m.r > 0.01 ? 0 : (m.g > 0.01 ? 1 : -1);
	if (ch < 0) {
		COLOR = vec4(0.0);
	} else {
		vec3 col = ch == 0 ? you_col.rgb : enemy_col.rgb;
		vec2 px = SCREEN_PIXEL_SIZE;
		float out_n = min(min(side_of(SCREEN_UV + vec2(px.x, 0.0), ch), side_of(SCREEN_UV - vec2(px.x, 0.0), ch)),
				min(side_of(SCREEN_UV + vec2(0.0, px.y), ch), side_of(SCREEN_UV - vec2(0.0, px.y), ch)));
		COLOR = vec4(col, out_n < 0.01 ? edge_alpha : fill);
	}
}
