// A word laid flat on the field, bent along a circle (check L22). Light only, like the lines.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
#define KEEPS_COLOUR // in the grey order view
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D word : filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 colour = vec3(0.4, 0.6, 0.9);
uniform vec4 place = vec4(500.0, 0.0, 120.0, 400.0); // radius of the circle, where on it (radians from the camera's side), height and width of the word: metres
uniform float near = 1.0;                            // 1: read from inside the circle's near half, -1: from its far half
uniform float fade = 1.0;
uniform vec4 upright = vec4(0.0, 1.0, 50.0, 200.0);   // from low down (SpaceLines.Lying): how much it stands up, how flat its circle lies there, height and width of the word as they show in the picture: metres
uniform float aside = 0.0;                            // how far the lines that run towards the camera lean to the side there
void vertex() {
	float a = place.y + near * (UV.x - 0.5) * place.w / place.x, r = place.x - near * (0.5 - UV.y) * place.z;
	VERTEX = vec3(sin(a), 0.0, cos(a)) * r;
	if (upright.x > 0.0) { // in the picture: x to the right, y towards the camera. The line leaves its circle where that would bend it by more than Bent (SpaceLines.Standing says the same)
		float f = upright.y, s = sin(place.y), c = cos(place.y), e = c - f * aside * s, runs = sqrt(e * e + f * f * s * s), round1 = place.x - 0.5 * place.z, from = atan(f * s, e), bend = min(f / (round1 * runs * runs * runs), 0.9 / upright.w), to = from + bend * near * (UV.x - 0.5) * upright.w;
		vec2 at = vec2(s + f * aside * c, f * c) * round1 + vec2(sin(to) - sin(from), cos(to) - cos(from)) / bend + vec2(sin(to), cos(to)) * (0.5 + near * (UV.y - 0.5)) * upright.z;
		VERTEX = mix(VERTEX, vec3(at.x - at.y * aside, 0.0, at.y / f), upright.x);
	}
}
void fragment() {
	// a dark edge, so that it can be read over the bright planet
	vec2 e = vec2(0.075 * place.z / place.w, 0.075); float dark = 0.0; for (int i = 0; i < 8; i++) { float a = float(i) * 0.7854; dark = max(dark, texture(word, UV + vec2(cos(a), sin(a)) * e).r); }
	// and a soft shade around the whole word, for a tower, ice or a cloud in the light behind it: over dark space nobody sees it
	vec2 rim = min(UV, 1.0 - UV) * vec2(place.w / place.z, 1.0); float shade = smoothstep(0.02, 0.30, texture(word, UV, 3.0).r) * smoothstep(0.0, 0.18, min(rim.x, rim.y)) * 0.62;
	dark = max(shade, max(dark, texture(word, UV).r) * 0.85) * fade;
	ALBEDO = given_on(colour * texture(word, UV).r * 1.5 * fade, 1.0 - dark);
	ALPHA = dark;
}
