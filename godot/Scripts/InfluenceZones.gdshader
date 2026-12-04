// The influence zones on the galaxy map (GalaxyView.Influence.cs), drawn by a CanvasGroup: screen_tex holds the pieces from
// InfluenceMask.gdshader (red = yours, green = the enemy's, blue = depth inside the zone in dots).
// The look Paul picked on 2026-12-04 (B, Pixel), drawn in the galaxy's own pixels: one art pixel is one dot of the galaxy's dither
// (galaxy-backdrop.json "dot"), on the same screen-locked grid, and the fill is the same 8x8 ordered dither. The edge is one dot in the
// zone's colour; inside it the dots thin out over band_dots, then stay at an even fill. Where two sides meet, each keeps its own edge.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_nearest;
uniform vec4 you_col : source_color = vec4(0.35, 0.66, 0.94, 1.0);
uniform vec4 enemy_col : source_color = vec4(0.94, 0.5, 0.28, 1.0);
uniform float dot_px = 2.0;              // one art pixel, in screen pixels
uniform vec2 grid_origin = vec2(0.0);    // where the galaxy's dot grid starts, in screen pixels
uniform float edge_alpha = 0.8;
uniform float dot_alpha = 0.4;           // a lit dot of the fill
uniform float band_density = 0.5;        // share of lit dots just inside the edge
uniform float fill_density = 0.25;       // share of lit dots deep inside
uniform float band_dots = 4.0;           // how many dots the band takes to thin out to the fill

// the galaxy backdrop's ordered dither (GalaxyBackdrop.gdshader, pattern "fine"): an 8x8 Bayer threshold in 0..1
float bayer8(ivec2 p) {
	int x = p.x, xy = p.x ^ p.y, v = 0;
	for (int b = 0; b < 3; b++) v = (v << 2) | (((xy >> b) & 1) << 1) | ((x >> b) & 1);
	return (float(v) + 0.5) / 64.0;
}

// a dot's piece, read at the middle of one whole screen pixel inside it (a read on a pixel corner gets a blend of four: the screen
// texture is not always read nearest, and half a zone's colour at a zone's edge then counts as the other side's)
vec4 piece(ivec2 c, vec2 pxsize) {
	return textureLod(screen_tex, (floor(grid_origin + (vec2(c) + 0.5) * dot_px) + 0.5) * pxsize, 0.0);
}

// 0 yours, 1 the enemy's, -1 none
int kind_of(vec4 t) {
	if (t.a < 0.5) return -1;
	return t.r > 0.5 ? 0 : 1;
}

void fragment() {
	vec2 pxsize = SCREEN_PIXEL_SIZE;
	ivec2 c = ivec2(floor((SCREEN_UV / pxsize - grid_origin) / dot_px));
	vec4 t = piece(c, pxsize);
	int k = kind_of(t);
	if (k < 0) {
		COLOR = vec4(0.0);
	} else {
		// the edge: a dot whose four neighbours are not all its own zone, so the line is one dot thin and steps cleanly on diagonals;
		// where two sides meet both colours show side by side (neighbour test 2026-12-04: a grey line there made the enemy read as a hole)
		bool edge = kind_of(piece(c + ivec2(1, 0), pxsize)) != k || kind_of(piece(c - ivec2(1, 0), pxsize)) != k
			|| kind_of(piece(c + ivec2(0, 1), pxsize)) != k || kind_of(piece(c - ivec2(0, 1), pxsize)) != k;
		float a;
		if (edge) {
			a = edge_alpha;
		} else {
			float depth = t.b * 8.0;
			float density = mix(band_density, fill_density, clamp((depth - 1.0) / band_dots, 0.0, 1.0));
			a = bayer8(c & ivec2(7)) < density ? dot_alpha : 0.0;
		}
		COLOR = vec4(k == 0 ? you_col.rgb : enemy_col.rgb, a);
	}
}
