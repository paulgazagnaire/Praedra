// Dust in the air between the ships and the gas (SpaceShafts): the sun draws shafts in it, and everything solid a dark lane beside them. A line of sight is asked in six places how much sun gets there; which six changes from point to point,
// in the pattern of our dots. It is light that is added, on a sheet that lies under the ships: it veils the stones far below and the feet of the rocks, never a ship.
shader_type spatial;
render_mode blend_add, cull_disabled, unshaded, shadows_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform float dot_size = 2.0;
uniform vec3 lit_ink = vec3(0.16, 0.12, 0.08);  // the dust in the sun
uniform float thick = 0.6;       // how much of it, 0 to 1
uniform float top = 3.0;         // from this height (units) down to the gas
uniform float lanes = 0.5;       // how much it gathers in lanes, 0 to 1
uniform float fine = 0.006;      // how fine those are (1 / units)
uniform float lengthwise = 0.13; // how fine along the sun's way beside across it: small = long rays
uniform float few = 0.0;         // 1: only here and there a sheaf of them, narrow or broad, with dark between
uniform float reach = 300.0;     // units from the middle: thinner from here on
varying vec3 v_at;

void vertex() {
	v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT, d = normalize(v_at / UNIT - eye); float step_by = bayer8(floor(FRAGCOORD.xy / dot_size)) + 1.0 / 128.0, sun = 0.0, much = 0.0;
	vec2 sd = normalize(sun_dir.xz), side = vec2(-sd.y, sd.x);
	for (int i = 0; i < 6; i++) {
		float y = mix(top, gas_y, (float(i) + step_by) / 6.0); vec3 p = eye + d * ((y - eye.y) / d.y);
		vec4 m = textureLod(gas_map, vec2(dot(p.xz, side), dot(p.xz, sd) * lengthwise) * fine + vec2(0.13 + drift * 0.00010, y * 0.004), 1.0);
		float here = mix(0.6, smoothstep(0.50, 0.80, m.x) * (0.4 + 1.2 * m.y) * 2.0, lanes) * smoothstep(reach * 1.5, reach * 0.8, length(p.xz)); much += here; sun += here * shade_at(p);
	}
	vec3 g = eye + d * ((0.5 * gas_y - eye.y) / d.y);
	if (few > 0.0) { float sheaf = mix(1.0, smoothstep(0.50, 0.68, textureLod(gas_map, vec2(dot(g.xz, side) * 0.33, dot(g.xz, sd) * lengthwise * 0.25) * fine + vec2(0.57, 0.21), 1.0).x), few); sun *= sheaf; much *= sheaf; }
	sun = 1.0 - exp(-sun / 6.0 * thick / max(-d.y, 0.3));
	float towards = mix(0.30, 1.50, smoothstep(-0.75, 0.45, dot(d, sun_dir))); // dust is brightest when one looks towards the sun through it
	ALBEDO = dots_stored(lit_ink * sun_colour * sun * towards + (lit_ink + 0.05) * field_light(g.xz).rgb * much / 6.0 * thick * 0.6, FRAGCOORD.xy, dot_size, 15.0); ALPHA = 1.0;
}
