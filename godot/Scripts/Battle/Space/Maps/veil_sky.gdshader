// The Veil: a nebula far below the field, rose and violet with teal in the hollows its young stars have blown. Painted once (Veil.Paint); the picture lays its three depths over one another.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/Maps/sky_common.gdshaderinc"
uniform sampler2D paint_map : repeat_disable, filter_linear_mipmap; // r rose, g teal, b dust, a violet
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;    // SpaceLook.GasMap
uniform float reach = 1.9;
void vertex() { v_dir = sky_ray(VERTEX.xy, PROJECTION_MATRIX, INV_VIEW_MATRIX); POSITION = sky_place(VERTEX.xy); }
vec2 uv(vec2 q) { return q / reach * 0.5 + 0.5; }
void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT, d = normalize(v_dir);
	vec2 q0 = layer(eye, d, 2600.0), q1 = layer(eye, d, 1300.0), q2 = layer(eye, d, 620.0);
	float px = length(fwidth(q0)) * 0.7071;
	vec4 g0 = texture(gas_map, q0 * 0.9), g1 = texture(gas_map, q1 * 1.7 + 0.31);
	vec2 bend = (g0.xy - 0.5) * 0.045;
	vec4 a = texture(paint_map, uv(q0 + bend)), b = texture(paint_map, uv(q1 + bend * 0.6));
	float thread = g0.z * 0.7 + g1.w * 0.5; // thin and few: only where the rose is thick
	vec3 s = stars(q0 * 26.0, px * 26.0, 0.55, 0.9, 1.0) + stars(q0 * 61.0 + 7.3, px * 61.0, 0.5, 0.35, 0.8) + stars(q0 * 9.0 + 3.1, px * 9.0, 0.35, 5.0, 1.5);
	float dust = clamp(b.b * 1.25 + (g1.x - 0.5) * 0.30 * step(0.02, b.b), 0.0, 1.0);
	vec3 c = vec3(0.0016, 0.0010, 0.0034);
	c += vec3(0.62, 0.085, 0.19) * a.r * a.r * a.r * (0.50 + 1.25 * thread * thread * thread);
	c += vec3(0.060, 0.42, 0.40) * a.g * a.g * a.g * (0.35 + 1.3 * g0.y);
	c += vec3(0.050, 0.019, 0.105) * a.a * a.a * (0.4 + 1.2 * g0.x);
	c += s * (1.0 - 0.75 * max(a.r, a.g));
	c = c * exp(-dust * vec3(2.6, 3.4, 3.0)) + vec3(0.010, 0.0035, 0.008) * dust;
	ALBEDO = sky_out(c, FRAGCOORD.xy);
}
