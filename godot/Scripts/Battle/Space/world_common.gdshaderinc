// What the worlds right under a field share (SpaceWorld): the line of sight, the ball, its map in kilometres. A place's own shader draws the ground on it.
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float dot_size = 2.0;
uniform float drift = 0.0;        // seconds
uniform vec3 middle = vec3(0.0, -60.0, 0.0); // kilometres
uniform float radius = 45.0;
uniform vec3 pole = vec3(0.0, 1.0, 0.0);
uniform vec3 map_x = vec3(1.0, 0.0, 0.0);
uniform vec3 map_y = vec3(0.0, 0.0, 1.0);
uniform vec3 day_from = vec3(-0.6, 0.2, -0.7);
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap; // broad, fine, two kinds of ridges
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;   // cloud, fine, grain, scratches
const float KM = 22.2222; // units
varying vec3 v_dir;

vec3 world_ray(vec2 corner, mat4 projection, mat4 inv_view) { return mat3(inv_view) * vec3(corner.x / projection[0][0], corner.y / projection[1][1], -1.0); }
vec4 world_place(vec2 corner) { // behind everything
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	return vec4(corner, 0.99999, 1.0);
#else
	return vec4(corner, 0.00001, 1.0);
#endif
}
vec2 on_map(vec3 n) { float c = dot(n, pole); vec2 s = vec2(dot(n, map_x), dot(n, map_y)); float l = max(length(s), 1e-5); return s / l * atan(l, c) * radius; }
vec3 world_out(vec3 c, vec2 frag) {
#ifndef NO_DOTS
	return dots_stored(c, frag, dot_size, 15.0);
#else
	return stored(c);
#endif
}
