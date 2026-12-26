// What the great skies of the maps share: a picture that fills the screen behind everything, the line of sight, flat layers far below the field, stars.
// A sky is drawn at half size on a fine screen (SpaceHalf) and laid behind everything (space_half_sky.gdshader), which adds the dots.
// The player looks down at 52 degrees and never sees a horizon, so a sky is what lies under the field: a layer at some depth is a plane, and it slides the slower the deeper it lies. Who watches a battle looks at 28 degrees (SpaceCommand.Director): a plane is good for that too, but not for stars (star_way).
#include "res://Scripts/Battle/Space/space_half.gdshaderinc"
uniform float now = 0.0;        // seconds
uniform mat3 sky_from = mat3(1.0); // from the directions of the field to those of the sky: it hangs before the player as it was painted, whichever side he comes from (SpaceSeen.Sky)

// Where the line of sight meets a layer so many units below the ships, in shares of that depth: 0,0 is straight down.
vec2 layer(vec3 eye, vec3 d, float depth) { return (eye.xz + d.xz * ((eye.y + depth) / -d.y)) / depth; }

// Stars are strewn over a plane under the field. Seen flatter than the player ever does they would crowd together and be pulled wide, like falling snow: from there on the plane bends up and becomes a dome, on which they stay round.
// way: the line of sight, d.xz / -d.y. xy: where among the stars it points; z: how many of them are left there, 1 for all, so that there are about as many in every picture.
const float FLAT = 1.54; // up to here, 57 degrees from straight down, it is the plane: the corners of the player's picture
vec3 star_way(vec2 way) {
	float r = length(way); if (r <= FLAT) return vec3(way, 1.0);
	float a = atan(r), a0 = atan(FLAT), soft = exp(-(a - a0) / 0.08), wide = FLAT * tan(a * 0.5) / tan(a0 * 0.5) * exp((1.0 / cos(a0) - 1.0) * 0.08 / sin(a0) * (1.0 - soft)); // as steep as the plane where it leaves it, soon as wide as high
	float across = wide / sin(a), along = across * (1.0 + (1.0 / cos(a0) - 1.0) * soft), many = across * along * pow(cos(a0), 3.0);
	return vec3(way / r * wide, min(1.0, mix(0.45, 1.0, exp(-(a - a0) / 0.15)) / many));
}
vec3 hash3(vec2 p) { vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return fract((q.xxy + q.yzz) * q.zyx); }
// Stars strewn evenly are falling snow. They stand in crowds with thin and empty places between them: how many there are at a place, 0.1 to 1.6 of the usual number. q: where among the stars.
float crowd(vec2 q) {
	float sum = 0.0, part = 0.62; q = q * 1.7 + 4.3;
	for (int i = 0; i < 2; i++) { vec2 c = floor(q), f = q - c; f = f * f * (3.0 - 2.0 * f); sum += part * mix(mix(hash3(c).x, hash3(c + vec2(1.0, 0.0)).x, f.x), mix(hash3(c + vec2(0.0, 1.0)).x, hash3(c + 1.0).x, f.x), f.y); part = 0.38; q = q * 2.7 + 11.9; }
	return mix(0.10, 1.6, smoothstep(0.30, 0.78, sum));
}
// One set of stars: p in cells, px how many cells a screen pixel is, left: how many of them are there (star_way). Sharp points of a fixed size in pixels, with no star nearer to its cell's rim than it is wide, so nothing is ever cut or twinkles.
vec3 stars(vec2 p, float px, float share, float bright, float size, float left) {
	vec2 c = floor(p), f = p - c; vec3 h = hash3(c);
	if (h.x > share) return vec3(0.0);
	vec2 at = 0.5 + (hash3(c + 71.7).xy - 0.5) * 0.7; float m = h.x / share, r = length(f - at) / px;
	float b = bright * (0.10 + 0.9 * pow(1.0 - m, 6.0)), w = size * (0.75 + 0.9 * pow(1.0 - m, 9.0));
	float same = w * look_share, most = max(same, min(w, 0.72)); b *= same * same / (most * most); w = most; // in a smaller picture (SpacePace) they stay as wide on the screen; what would be finer than a point gets fainter instead
	vec3 tint = mix(vec3(1.0, 0.80, 0.62), vec3(0.72, 0.84, 1.0), h.y); tint = mix(tint, vec3(1.0), 0.45);
	return tint * b * exp(-r * r / (w * w)) * clamp((left * 1.1 - h.z) * 10.0, 0.0, 1.0);
}
vec4 sky_out(vec3 c) { return vec4(tone(max(c, vec3(0.0))), 1.0); }
