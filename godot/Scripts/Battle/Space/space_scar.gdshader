// What a shell leaves on something that has a skin of its own (SpaceStruck, order 164): a thin piece over the spot, soot that covers and heat that shines. No light of the sun is worked out here: soot is black in any light.
// STEEL: a torn hole whose edges glow longest, soot blown out round it. SOIL: a pit in dark earth, thrown out in streaks. Neither: stone.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler2D steel : repeat_enable, filter_linear_mipmap; // SpaceLook.Noise: cloud, fine, grain, scratches
instance uniform vec2 mark_now = vec2(0.0, 1.0); // how hot it still is, how much of the mark is there
instance uniform vec3 mark_face = vec3(0.0, 1.0, 0.0); // which way the wall looks there
varying vec3 v_scar;      // from the middle of the mark, in its radius
varying flat vec3 v_seed; // no two look alike

void vertex() {
	v_scar = vec3(UV.y, UV2); v_seed = fract(MODEL_MATRIX[3].xyz * 0.00137);
	VERTEX += (CAMERA_POSITION_WORLD - (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz) * 0.0015; // towards the eye by some points of the screen, off the wall it lies on
}

void fragment() {
	float off = length(v_scar); if (off > 1.45) discard;
	vec2 p = along_wall(v_scar, mark_face), way = p / max(length(p), 0.04);
#if !defined(STEEL) && !defined(SOIL)
	p += dot(v_scar, mark_face) * vec2(0.71, -0.53); // slanted by how far the wall falls away: else the pattern is pulled into strings over a round shoulder
#endif
	vec4 torn = texture(steel, p * 0.23 + v_seed.xz); float ray = 0.6 * texture(steel, way * 0.17 + v_seed.zx).r + 0.4 * texture(steel, way * 0.41 + v_seed.xy).g, fine = texture(steel, p * 0.9 + v_seed.yz).b;
	float r = off * (0.72 + 0.56 * torn.r) + 0.22 * (0.5 - torn.g), px = fwidth(off) + 0.02;
#ifdef STEEL
	float hole = 1.0 - smoothstep(0.24 - px, 0.24 + px, r + 0.24 * (ray - 0.5)), lip = smoothstep(0.20, 0.26, r + 0.24 * (ray - 0.5)) * smoothstep(0.40, 0.28, r + 0.24 * (ray - 0.5));
	float soot = 0.86 * (1.0 - smoothstep(0.28, 0.55 + 0.95 * smoothstep(0.35, 0.72, ray), off)) * (0.72 + 0.5 * fine), a = max(hole * 0.97, soot * (1.0 - 0.22 * lip));
	float grain = texture(steel, p * 0.47 + v_seed.yx).g, cold = 1.0 - mark_now.x; // it cools from the middle of the hole and from outside: the torn edge glows last
	float hot = clamp(1.20 * mark_now.x - (2.4 + 1.6 * cold) * max(r - 0.25, 0.0) - (0.7 + 7.0 * cold) * max(0.23 - r, 0.0) + 0.30 * lip * smoothstep(0.0, 0.35, mark_now.x) - 0.10 + (0.28 + 0.20 * cold) * (grain - 0.5), 0.0, 1.0);
	vec3 shines = vec3(0.045, 0.043, 0.041) * lip * (0.4 + fine);
#elif defined(SOIL)
	float hole = 1.0 - smoothstep(0.16, 0.34, r), soot = 0.80 * (1.0 - smoothstep(0.30, 0.50 + 1.05 * smoothstep(0.40, 0.70, ray), off)) * (0.55 + 0.8 * fine), a = max(hole * 0.95, soot), hot = clamp(1.25 * mark_now.x - 1.5 * r, 0.0, 1.0);
	vec3 shines = vec3(0.016, 0.011, 0.006) * soot * (1.0 - hole);
#else
	// stone: white where it is hottest; from the rim inwards it cools to dark plates, and only the cracks between them still glow. What was hot once stays burnt, less and less towards the edge
	float hole = 1.0 - smoothstep(0.17, 0.31, r), soot = 0.84 * (1.0 - smoothstep(0.30, 0.55 + 0.90 * smoothstep(0.40, 0.70, ray), off)) * (0.62 + 0.65 * fine), a = max(hole * 0.94, soot), most = 1.35 - 1.45 * r + 0.24 * (torn.g - 0.5), lies = smoothstep(0.15, 0.65, a) * smoothstep(1.10, 0.62, off); // most: how hot this spot was when the shell came
	float cold = 1.0 - mark_now.x, heat = clamp(most - cold - 0.45 * smoothstep(0.94, 1.0, cold), 0.0, 1.2) * lies, plates = 0.55 * texture(steel, p * 0.34 + v_seed.yx).g + 0.45 * texture(steel, p * 0.83 + v_seed.zy).g;
	float wide = 0.024 + 0.26 * smoothstep(0.25, 0.95, heat) * (1.0 - 0.85 * smoothstep(0.15, 0.50, cold)), crack = 1.0 - smoothstep(0.5 * wide, wide + fwidth(plates), abs(plates - 0.5));
	float hot = clamp(mix(heat * crack, heat * 1.15, smoothstep(0.70, 0.95, heat)), 0.0, 1.0); hot *= smoothstep(0.06, 0.60, hot); a = max(a, lies * smoothstep(0.0, 0.70, most) * mix(0.97, 0.80 + 0.16 * fine, cold));
	vec3 shines = vec3(0.020, 0.0195, 0.0185) * soot * (1.0 - hole) * fine * 2.0;
#endif
	a = clamp(a, 0.0, 1.0); hot *= smoothstep(0.15, 0.65, a); // what glows is black already: red light on a pale wall would be orange, the enemy's colour
	a = max(a, 0.98 * smoothstep(0.0, 0.16, hot)) * mark_now.y; vec3 light = (shines + heat_ink(hot)) * mark_now.y;
	ALBEDO = given_on(light, 1.0 - a); ALPHA = a;
}
