// The map's info layers as a fine ordered dither (Paul 2026-12-13: "the info layers must be integrated with more finesse. I want a fine
// dithered gradient like in the reference picture"): square dots of one layout pixel on a grid tied to the map, lit where a smooth density
// beats the 8x8 Bayer threshold of their cell, so a fade reads as dots thinning out, not as a soft glow.

// the 8x8 Bayer threshold of a dot cell, in (0, 1)
float bayer8(ivec2 c) {
	int x = c.x & 7, y = c.y & 7;
	int v = 0;
	int xy = x ^ y;
	// bit-interleave of (x ^ y) and y, reversed: the classic recursive Bayer matrix
	v = ((xy & 1) << 5) | ((y & 1) << 4) | ((xy & 2) << 2) | ((y & 2) << 1) | ((xy & 4) >> 1) | ((y & 4) >> 2);
	return (float(v) + 0.5) / 64.0;
}

// true where a dot is lit for this density (0 none, 1 all); px is the screen pixel, unit_px one layout pixel in screen pixels,
// grid_origin the dot grid's origin, tied to the map so the dots do not crawl as it pans
bool dot_lit(vec2 px, float density, float unit_px, vec2 grid_origin) {
	ivec2 cell = ivec2(floor((px - grid_origin) / unit_px));
	return density > bayer8(cell);
}
