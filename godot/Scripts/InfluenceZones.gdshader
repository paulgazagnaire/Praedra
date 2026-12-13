// The influence zones on the galaxy map (GalaxyView.Influence.cs), drawn by a CanvasGroup: screen_tex holds the pieces from
// InfluenceMask.gdshader (red = yours, green = the enemy's).
// The look Paul picked on 2026-12-04 (card, B "Pixel"; he kept the card's version over a finer one the same day: "the left is far better"):
// the zone's edge steps on a grid of cell_px tied to the map, one layout pixel wide in the zone's colour, and the fill is a one-pixel
// checker. Sizes are in layout pixels (unit_px screen pixels each), so a Retina screen shows the card's proportions. Where two sides meet,
// each keeps its own edge.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_nearest;
uniform vec4 you_col : source_color = vec4(0.35, 0.66, 0.94, 1.0);
uniform vec4 enemy_col : source_color = vec4(0.94, 0.5, 0.28, 1.0);
uniform float unit_px = 1.0;            // one layout pixel, in screen pixels
uniform float cell_px = 4.0;            // one step of the edge, in screen pixels (4 layout pixels)
uniform vec2 grid_origin = vec2(0.0);   // the step grid's origin, tied to the map
// Paul 2026-12-13: edge opacity down 50% (0.85 -> 0.425), fill down 20% (0.18/0.03 -> 0.144/0.024); the legend swatch matches (GameScreen.Influence.cs)
uniform float edge_alpha = 0.425;
uniform float fill_lit = 0.144;         // the checker's two pixels: about as quiet as an even 8% fill
uniform float fill_dim = 0.024;

// the middle of the step cell holding a screen pixel, moved to the middle of a whole pixel (a read on a pixel corner gets a blend of four)
vec2 snap(vec2 px) {
	return floor(floor((px - grid_origin) / cell_px) * cell_px + grid_origin + cell_px * 0.5) + 0.5;
}

// 0 yours, 1 the enemy's, -1 none
int kind_of(vec4 t) {
	if (t.a < 0.5) return -1;
	return t.r > t.g ? 0 : 1;
}

int kind_at(vec2 px, vec2 pxsize) {
	return kind_of(textureLod(screen_tex, snap(px) * pxsize, 0.0));
}

void fragment() {
	vec2 pxsize = SCREEN_PIXEL_SIZE;
	vec2 px = SCREEN_UV / pxsize;
	int k = kind_at(px, pxsize);
	if (k < 0) {
		COLOR = vec4(0.0);
	} else {
		// the edge: one layout pixel in the zone's own colour wherever the zone ends, at open map or at the other side's zone, so where two
		// zones meet both colours show side by side (neighbour test 2026-12-04: a grey line there made the enemy's zone read as a hole)
		bool edge = kind_at(px + vec2(unit_px, 0.0), pxsize) != k || kind_at(px - vec2(unit_px, 0.0), pxsize) != k
			|| kind_at(px + vec2(0.0, unit_px), pxsize) != k || kind_at(px - vec2(0.0, unit_px), pxsize) != k;
		ivec2 ip = ivec2(floor(px / unit_px));
		float a = edge ? edge_alpha : ((ip.x + ip.y) % 2 == 0 ? fill_lit : fill_dim);
		COLOR = vec4(k == 0 ? you_col.rgb : enemy_col.rgb, a);
	}
}
