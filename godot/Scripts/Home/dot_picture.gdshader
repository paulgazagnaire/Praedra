// A picture in dots: one point of the small picture is one dot on the window. Its brightness goes in steps, and between two steps a fixed pattern of 8 by 8, locked to the screen, decides, as on the
// galaxy map; the colour stays as it is (steps for red, green and blue alone would leave green and red specks in the dark).
shader_type canvas_item;
render_mode unshaded;
uniform sampler2D world : repeat_disable, filter_nearest;
uniform vec2 dots = vec2(720.0, 450.0);
uniform float open = 1.0;     // 0 dark, 1 the whole picture
uniform float contrast = 1.0;
uniform float shade = 0.0;    // how much darker the picture gets under the words
uniform vec4 shade_at = vec4(0.06, 0.70, 0.36, 0.52); // shares of the window: darkest left of x and below y, gone right of z and above w
uniform float shade_corner = 0.0; // the same for the small line at the lower right
uniform sampler2D name_map : repeat_disable, filter_nearest; // the game's name, a point for a dot: it stands there before the picture does, and gives way to the one in the picture
uniform ivec4 name_at = ivec4(0); // where, how wide and high; no name: 0
// until the picture is up: the stars, the edge of the world, and a dawn that runs along it as far as the picture is made. What stands there stands where it does in the picture (first_light).
uniform float waits = 0.0; // 0: nothing, 1: this
uniform vec3 middle = vec3(0.0, -1.0, 0.0); uniform float radius = 1.0; // of the world, from the eye (kilometres)
uniform vec3 sun_at = vec3(0.0, 0.0, -1.0);
uniform vec2 lens = vec2(0.4663, 0.0); // how far the eye sees up and down (tangent), and how it is tilted (radians)
const float STEPS = 5.0;
#include "res://Scripts/Home/first_air.gdshaderinc"
vec3 moment(vec2 at) {
	vec2 p = (at + 0.5) / dots * 2.0 - 1.0; p *= vec2(lens.x * dots.x / dots.y, -lens.x); float a = sin(lens.y), b = cos(lens.y); vec3 d = normalize(vec3(p.x * b - p.y * a, p.x * a + p.y * b, -1.0));
	float along = dot(middle, d), over = sqrt(max(dot(middle, middle) - along * along, 0.0)) - radius, up = max(over, 0.0), down = max(-over, 0.0);
	vec3 out_way = normalize(d * along - middle), s_out = normalize(sun_at * dot(middle, sun_at) - middle); float side = dot(out_way, s_out), past = smoothstep(-0.02, 0.02, dot(cross(out_way, s_out), normalize(middle)));
	vec3 c = (over > 0.0 ? stars(at, over) : vec3(0.0)) + dawn_air(up) * dawn(side) * exp(-down * 1.1) + night_air(up) * exp(-down * 1.1) * mix(0.10, 4.0, past); // the way the dawn has come stays bright, the way it still has to go is hardly there
	c = c * 0.94; c = c * (1.0 + c / 18.2) / (1.0 + c); return mix(c * 12.92, 1.055 * pow(max(c, vec3(1e-6)), vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c)); // the battle's curve (space_common)
}
float bayer2(vec2 a) { a = floor(a); return fract(a.x / 2.0 + a.y * a.y * 0.75); }
float bayer4(vec2 a) { return bayer2(0.5 * a) * 0.25 + bayer2(a); }
float bayer8(vec2 a) { return bayer4(0.5 * a) * 0.25 + bayer2(a); }
void fragment() {
	ivec2 at = ivec2(floor(UV * dots)); vec2 u = (vec2(at) + 0.5) / dots;
	vec3 c = clamp((texelFetch(world, at, 0).rgb - 0.5) * contrast + 0.5, 0.0, 1.0) * open;
	if (waits > 0.0 && open < 1.0) c += clamp((moment(vec2(at)) - 0.5) * contrast + 0.5, 0.0, 1.0) * (1.0 - open) * waits;
	c *= 1.0 - shade * smoothstep(shade_at.z, shade_at.x, u.x) * smoothstep(shade_at.w, shade_at.y, u.y);
	c *= 1.0 - shade_corner * smoothstep(0.72, 0.86, u.x) * smoothstep(0.87, 0.96, u.y);
	ivec2 q = at - name_at.xy;
	if (q.x >= 0 && q.y >= 0 && q.x < name_at.z && q.y < name_at.w && texelFetch(name_map, q, 0).r > 0.5) c += (1.0 - open) * clamp((mix(vec3(1.0), vec3(0.56, 0.63, 0.82), smoothstep(0.35, 1.0, float(q.y) / float(name_at.w))) - 0.5) * contrast + 0.5, 0.0, 1.0);
	float l = max(max(c.r, max(c.g, c.b)), 1e-4); COLOR = vec4(c / l * floor(l * STEPS + bayer8(vec2(at)) + 1.0 / 128.0) / STEPS, 1.0);
}
