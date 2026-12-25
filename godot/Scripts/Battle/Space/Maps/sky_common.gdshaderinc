// What the great skies of the maps share: a picture that fills the screen behind everything, the line of sight, flat layers far below the field, stars.
// A sky is drawn at half size on a fine screen (SpaceHalf) and laid behind everything (space_half_sky.gdshader), which adds the dots.
// The camera looks down at 52 degrees and never sees a horizon, so a sky is what lies under the field: a layer at some depth is a plane, and it slides the slower the deeper it lies.
#include "res://Scripts/Battle/Space/space_half.gdshaderinc"
uniform float now = 0.0;        // seconds
uniform mat3 sky_from = mat3(1.0); // from the directions of the field to those of the sky: it hangs before the player as it was painted, whichever side he comes from (SpaceSeen.Sky)

// Where the line of sight meets a layer so many units below the ships, in shares of that depth: 0,0 is straight down.
vec2 layer(vec3 eye, vec3 d, float depth) { return (eye.xz + d.xz * ((eye.y + depth) / -d.y)) / depth; }

vec3 hash3(vec2 p) { vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return fract((q.xxy + q.yzz) * q.zyx); }
// One set of stars: p in cells, px how many cells a screen pixel is. Sharp points of a fixed size in pixels, with no star nearer to its cell's rim than it is wide, so nothing is ever cut or twinkles.
vec3 stars(vec2 p, float px, float share, float bright, float size) {
	vec2 c = floor(p), f = p - c; vec3 h = hash3(c);
	if (h.x > share) return vec3(0.0);
	vec2 at = 0.5 + (hash3(c + 71.7).xy - 0.5) * 0.7; float m = h.x / share, r = length(f - at) / px;
	float b = bright * (0.10 + 0.9 * pow(1.0 - m, 6.0)), w = size * (0.75 + 0.9 * pow(1.0 - m, 9.0));
	vec3 tint = mix(vec3(1.0, 0.80, 0.62), vec3(0.72, 0.84, 1.0), h.y); tint = mix(tint, vec3(1.0), 0.45);
	return tint * b * exp(-r * r / (w * w));
}
vec4 sky_out(vec3 c) { return vec4(tone(max(c, vec3(0.0))), 1.0); }
