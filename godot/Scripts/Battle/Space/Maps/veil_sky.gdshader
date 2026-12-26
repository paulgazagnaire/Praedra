// The Veil: a nebula far below the field, rose and violet with teal in the hollows its young stars have blown. Painted once (Veil.Paint); the picture lays its three depths over one another.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/Battle/Space/Maps/sky_common.gdshaderinc"
uniform sampler2D paint_map : repeat_disable, filter_linear_mipmap; // r rose, g teal, b dust, a violet
uniform sampler2D wall_map : repeat_disable, filter_linear_mipmap;  // the far wall in the east: r how much, g its rim, b its folds, a which colour the rim has
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;    // SpaceLook.GasMap
uniform float reach = 1.9;
void vertex() { VERTEX = half_place(UV); }
vec2 uv(vec2 q) { vec2 p = q / reach * 0.5 + 0.5; return 1.0 - abs(1.0 - mod(p, 2.0)); } // over the edge of what is painted it goes back the way it came
void fragment() {
	vec3 eye = sky_from * look_from / UNIT, d = normalize(sky_from * half_ray(SCREEN_UV));
	vec3 far = star_way(d.xz / -d.y); // the stars lie as deep as the deepest glow
	float out_far = length(d.xz / -d.y); // seen from the side the glow stands up like the rim of a bowl, as big as straight below; flat it would run far over the edge of what is painted
	if (out_far > FLAT) { float a = atan(out_far) - atan(FLAT); vec2 up = d.xz / length(d.xz) * (FLAT + 0.97 * a + 0.12 * (1.0 - exp(-a / 0.05))); d = vec3(up.x, -1.0, up.y); }
	vec2 q0 = layer(eye, d, 2600.0), q1 = layer(eye, d, 1300.0), q2 = layer(eye, d, 620.0);
	vec2 qs = (eye.xz + far.xy * (eye.y + 2600.0)) / 2600.0; float px = length(fwidth(qs)) * 0.7071;
	vec4 g0 = texture(gas_map, q0 * 0.9), g1 = texture(gas_map, q1 * 1.7 + 0.31);
	vec2 bend = (g0.xy - 0.5) * 0.045;
	vec4 a = texture(paint_map, uv(q0 + bend)), b = texture(paint_map, uv(q1 + bend * 0.6));
	float thread = g0.z * 0.7 + g1.w * 0.5; // thin and few: only where the rose is thick
	vec3 s = stars(qs * 26.0, px * 26.0, 0.55, 0.9, 1.0, far.z) + stars(qs * 61.0 + 7.3, px * 61.0, 0.5, 0.35, 0.8, far.z) + stars(qs * 9.0 + 3.1, px * 9.0, 0.35, 5.0, 1.5, far.z);
	float dust = clamp(b.b * 1.25 + (g1.x - 0.5) * 0.30 * step(0.02, b.b), 0.0, 1.0);
	vec3 c = vec3(0.0016, 0.0010, 0.0034);
	c += vec3(0.62, 0.085, 0.19) * a.r * a.r * a.r * (0.50 + 1.25 * thread * thread * thread);
	c += vec3(0.060, 0.42, 0.40) * a.g * a.g * a.g * (0.35 + 1.3 * g0.y);
	c += vec3(0.050, 0.019, 0.105) * a.a * a.a * (0.4 + 1.2 * g0.x);
	c += s * (1.0 - 0.75 * max(a.r, a.g));
	c = c * exp(-dust * vec3(2.6, 3.4, 3.0)) + vec3(0.010, 0.0035, 0.008) * dust;
	vec4 w = texture(wall_map, uv(q1 * 0.94 + bend * 0.35)); // nearer than the glow, so it slides before it
	vec3 rim = mix(vec3(0.16, 0.62, 0.60), vec3(1.00, 0.24, 0.47), smoothstep(0.35, 0.85, w.a)); rim = mix(rim, vec3(0.46, 0.34, 0.98), 0.8 * smoothstep(0.25, 0.0, abs(w.a - 0.55))); // from teal through violet to rose
	vec3 wall = vec3(0.0040, 0.0020, 0.0060) + (vec3(0.012, 0.004, 0.016) + rim * 0.030) * w.b * w.b * (0.35 + 1.4 * g1.y) + rim * w.g * w.g * (0.8 + 1.8 * g1.z);
	c = mix(c, wall, w.r);
	COLOR = sky_out(c);
}
