// The gas as this very camera sees it, worked out once for every dot of it instead of for every pixel, and once for everybody: the sheet, the rocks and stones that stand in it, the planet and the stars behind it
// (space_gas_seen.gdshaderinc). Two pictures side by side. Left: the gas with the ships' shadow on it, the veils mixed in, and in w how much both cover together. Right: the same in the sun (behind the rocks it is in their
// shadow already), and in w how much the gas alone covers. Its light is multiplied with its cover.
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);            // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot
uniform float half_wide = 960.0;                       // dots across the picture
uniform vec4 veil = vec4(0.017, 0.044, 0.0375, 0.6);   // the veils' colour, and how much of them

void fragment() {
	vec2 at = FRAGCOORD.xy; bool sunny = at.x > half_wide; if (sunny) at.x -= half_wide;
	vec3 d = normalize(ray_0 + ray_x * at.x + ray_y * at.y), dark, lit; float cover;
	if (d.y > -0.05) { COLOR = vec4(0.0); }
	else {
		gas_colour(eye, d, dark, lit, cover);
		vec4 v = vec4(0.0);
		if (veil.a > 0.0 && cover < 0.97) { // far below, 8 km and 2.5 km under the ships: they slide more slowly than the sheet
			vec2 far = (eye + d * ((-178.0 - eye.y) / d.y)).xz, near = (eye + d * ((-56.0 - eye.y) / d.y)).xz;
			vec4 a = texture(gas_map, far * 0.00095 + 0.21 + gas_banks.zy, 1.5), b = texture(gas_map, vec2(near.y, -near.x) * 0.0016 + 0.63 + gas_banks.yz, 1.2);
			float fa = veil.a * smoothstep(0.44, 0.80, a.x + 0.10 * (a.y - 0.5)), fb = veil.a * 0.8 * smoothstep(0.48, 0.82, b.x + 0.14 * (b.y - 0.5));
			vec3 ca = veil.rgb * (0.35 + 1.5 * a.x * a.y), cb = veil.rgb * (0.45 + 1.9 * b.x * b.y);
			v = vec4(ca * fa * (1.0 - fb) + cb * fb, 1.0 - (1.0 - fa) * (1.0 - fb)); // multiplied already
		}
		vec3 c = sunny ? mix(dark, lit, shade_on_gas((eye + d * ((gas_y - eye.y) / d.y)).xz)) : dark;
		COLOR = vec4(c * cover + v.rgb * (1.0 - cover), sunny ? cover : cover + (1.0 - cover) * v.a);
	}
}
