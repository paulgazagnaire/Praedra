// The coloured territory under the galaxy map (GalaxyView.Territory.cs). TEXTURE holds per cell: R = your territory, G = the enemy's,
// B = contested; soft_tex the same masks blurred. Read with linear filtering and cut at one half, the cells' blocks become smooth borders.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D soft_tex : filter_linear;
uniform vec4 you_col : source_color = vec4(0.3, 0.6, 1.0, 1.0);
uniform vec4 enemy_col : source_color = vec4(1.0, 0.5, 0.2, 1.0);
uniform float fill_alpha = 0.15;
uniform float edge_alpha = 0.9;
uniform float glow_alpha = 0.0;

// one mask: its flat fill, its one-pixel edge, and the band glowing inward from the edge
float layer(float v, float soft) {
	float fw = max(fwidth(v), 1e-4);
	float inside = clamp((v - 0.5) / fw + 0.5, 0.0, 1.0);
	float edge = 1.0 - clamp(abs(v - 0.5) / fw, 0.0, 1.0);
	float glow = inside * (1.0 - smoothstep(0.5, 0.95, soft));
	return max(edge * edge_alpha, inside * (fill_alpha + glow * glow_alpha));
}

void fragment() {
	vec4 m = texture(TEXTURE, UV);
	vec4 s = texture(soft_tex, UV);
	float a_you = layer(m.r, s.r);
	float a_enemy = layer(m.g, s.g);
	// contested: thin stripes of both colours, no edge of its own (the sector's dashed outline is drawn on the map)
	float fwb = max(fwidth(m.b), 1e-4);
	float in_b = clamp((m.b - 0.5) / fwb + 0.5, 0.0, 1.0);
	float stripe = step(0.5, fract((FRAGCOORD.x + FRAGCOORD.y) / 12.0));
	vec4 c = vec4(0.0);
	c = mix(c, vec4(you_col.rgb, 1.0), a_you);
	c = mix(c, vec4(enemy_col.rgb, 1.0), a_enemy);
	c = mix(c, vec4(mix(you_col.rgb, enemy_col.rgb, stripe), 1.0), in_b * fill_alpha * 1.4);
	COLOR = vec4(c.rgb, c.a);
}
