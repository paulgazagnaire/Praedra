// The orbital ring of Charter: a road of white hull round the whole world, one red band, a trench of docks along its middle, windows lit. It goes under the field and down behind the edge of the world. UV: metres across and along; UV2.x: which side.
shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform float dot_size = 2.0;
uniform float drift = 0.0;
uniform vec3 middle = vec3(0.0, -60.0, 0.0); // kilometres
uniform float radius = 45.0;
uniform vec3 day_from = vec3(-0.6, 0.2, -0.7);
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
uniform vec3 hull = vec3(0.31, 0.30, 0.28);
uniform vec3 red = vec3(0.36, 0.030, 0.022);
uniform vec3 lamp = vec3(1.0, 0.84, 0.58);
varying vec3 v_at;
varying vec3 v_n;
#include "res://Scripts/Battle/Space/Maps/charter_air.gdshaderinc"
const float KM = 22.2222;
float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
// a line of width w at every step: its share of the pixel, however far it is
float line_at(float x, float step_m, float w, float px) { float d = abs(fract(x / step_m + 0.5) - 0.5) * step_m; return clamp((w * 0.5 + px * 0.5 - d) / px, 0.0, 1.0) * min(1.0, w / px) * 1.0; }
void vertex() { v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / 1000.0; v_n = mat3(MODEL_MATRIX) * NORMAL; // the ring over the home screen turns
	{ // the camera's far end lies nearer than the far side of the ring: behind it things keep their order, squeezed into the last bit of depth
		vec4 seen = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); POSITION = PROJECTION_MATRIX * seen;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
		POSITION.z = min(POSITION.z, POSITION.w * (0.99998 - 0.4 / max(-seen.z, 1.0)));
#else
		POSITION.z = max(POSITION.z, POSITION.w * (0.00002 + 0.4 / max(-seen.z, 1.0)));
#endif
	}
}
void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / 1000.0; float far = length(v_at - eye); vec4 veil = charter_air(v_at, eye); if (veil.w > 1.5) discard;
	vec3 n = normalize(v_n); vec2 u = UV, s = vec2(length(vec2(dFdx(u.x), dFdy(u.x))), length(vec2(dFdx(u.y), dFdy(u.y)))) + 0.5; float side = floor(UV2.x + 0.5);
	float near = clamp(1.3 - max(s.x, s.y) / 60.0, 0.0, 1.0);
	float x = u.x, ax = abs(x), open = 1.0, tone1 = h1(floor(u / vec2(170.0, 410.0)) + side), tone2 = h1(floor(u / vec2(60.0, 90.0)) + side * 7.0); vec3 shine = vec3(0.0), c;
	if (side < 0.5) { // terraces, the canyon of docks in the middle, the white kerbs outside
		float canyon = step(ax, 285.0), kerb = step(1435.0, ax), low = step(1010.0, ax) * (1.0 - kerb), high = step(ax, 640.0) * (1.0 - canyon), mid_ = 1.0 - canyon - kerb - low - high;
		c = mix(vec3(0.075, 0.088, 0.108), hull * 0.55, high) * (0.8 + 0.5 * (tone1 - 0.5) + 0.3 * (tone2 - 0.5) * near); c *= mix(1.0, 0.6, low); c = mix(c, hull * 1.25, kerb); c = mix(c, vec3(0.012, 0.015, 0.020), canyon);
		c *= 1.0 - 0.4 * line_at(u.y, 410.0, 14.0, s.y) * (1.0 - kerb); open = mix(mix(1.0, 0.45, low), 0.25, canyon);
		c = mix(c, red, step(715.0, x) * step(x, 935.0)); // the red band, on one side only
		shine += lamp * canyon * (0.02 + 0.16 * exp(-pow(ax / 130.0, 2.0)) * mix(0.6, step(0.45, tone2), near) + 1.6 * line_at(x, 190.0, 16.0, s.x) * line_at(u.y, 82.0, 30.0, s.y));
		shine += vec3(0.95, 0.97, 1.0) * kerb * line_at(u.y, 410.0, 40.0, s.y) * 2.6 + lamp * low * line_at(ax - 1040.0, 340.0, 20.0, s.x) * line_at(u.y, 103.0, 34.0, s.y) * 1.3;
		shine += lamp * (high + mid_) * step(0.86, tone2) * 0.7 * near + lamp * line_at(ax, 640.0, 16.0, s.x) * (1.0 - canyon) * step(ax, 700.0) * line_at(u.y, 68.0, 34.0, s.y) * 1.1;
		float go = fract((u.y - sign(x) * drift * 260.0) / 5200.0 + h1(vec2(sign(x), 3.0))); shine += vec3(1.0, 0.95, 0.85) * canyon * exp(-pow((ax - 170.0) / (22.0 + s.x), 2.0)) * smoothstep(0.05, 0.0, go) * 2.4; // trains
	} else { // walls and belly: white plates between dark ribs, a trough with a line of light, floors of windows
		float rib = line_at(u.y, 820.0, 90.0, s.y), trough = clamp((150.0 + s.x * 0.5 - abs(x + 560.0)) / s.x, 0.0, 1.0); c = hull * (0.95 + 0.5 * (tone1 - 0.5) + 0.25 * (tone2 - 0.5) * near) * (1.0 - 0.55 * rib); c = mix(c, vec3(0.045, 0.052, 0.064), trough);
		float lit = step(0.45, h1(floor(vec2(u.x / 52.0, u.y / 64.0)))); shine += lamp * line_at(u.x, 52.0, 14.0, s.x) * mix(0.20, line_at(u.y, 64.0, 40.0, s.y) * 1.3 * lit, near) * 0.6 * (1.0 - trough);
		shine += lamp * trough * exp(-pow((x + 560.0) / (40.0 + s.x), 2.0)) * 0.55 * (1.0 - rib);
		float edge = min(abs(x + 235.0), abs(x + 885.0)); c = mix(c, red * 1.25, clamp((72.0 + s.x * 0.5 - edge) / s.x, 0.0, 1.0));
		float row = min(abs(x + 390.0), min(abs(x + 730.0), abs(x - 180.0))), some = smoothstep(0.35, 0.75, h1(vec2(floor(u.y / 260.0), 2.0 + sign(x + 560.0)))); shine += lamp * exp(-pow(row / (20.0 + s.x * 0.6), 2.0)) * min(1.0, 60.0 / (20.0 + s.x * 0.6)) * some * 1.5;
	}
	{ // lamps like pearls along both edges and the belly, one every mile; between them small ones that travel
		float line = side < 0.5 ? abs(ax - 1470.0) : min(abs(x - 420.0), min(abs(x + 180.0), min(abs(x + 700.0), abs(x + 950.0)))), across = exp(-pow(line / (34.0 + s.x * 0.7), 2.0)) * min(1.0, 90.0 / (34.0 + s.x * 0.7));
		float y = (fract(u.y / 1640.0) - 0.5) * 1640.0, on = exp(-pow(y / (44.0 + s.y * 0.7), 2.0)) * min(1.0, 110.0 / (44.0 + s.y * 0.7)), way = sign(x + 60.0), z = u.y - way * drift * 340.0, id = floor(z / 2300.0), y2 = (fract(z / 2300.0) - 0.5) * 2300.0, run = step(0.35, h1(vec2(id, way))) * exp(-pow(y2 / (40.0 + s.y * 0.7), 2.0)) * min(1.0, 90.0 / (40.0 + s.y * 0.7));
		shine += across * (vec3(1.0, 0.93, 0.80) * on * (side < 0.5 ? 2.6 : 4.0) + vec3(0.85, 0.93, 1.0) * run * 1.7);
	}
	// sun, the shadow of the world, the glow of the city from below
	float shadow; { vec3 m = v_at - middle; float a = dot(m, day_from); vec3 q = m - day_from * a; shadow = a > 0.0 ? 1.0 : smoothstep(radius - 6.0, radius + 6.0, length(q)); }
	vec3 out_ = normalize(v_at - middle); vec3 light = sun_colour * 1.9 * max(dot(n, sun_dir), 0.0) * shadow + vec3(0.62, 0.58, 0.50) * max(-dot(n, out_), 0.0) * smoothstep(-0.15, 0.35, dot(out_, day_from)) + mix(vec3(0.085, 0.072, 0.052), sky_light * 0.9 * open, 0.5 + 0.5 * dot(n, out_));
	c = c * light + shine * 1.5; float air = 1.0 - exp(-max(far - 14.0, 0.0) / 150.0) * 0.8; c = mix(c, vec3(0.016, 0.021, 0.030), air); c = mix(c, veil.rgb, veil.w);
#ifndef NO_DOTS
	ALBEDO = dots_stored(c, FRAGCOORD.xy, dot_size, 15.0);
#else
	ALBEDO = stored(c);
#endif
}
