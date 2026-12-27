// The ring of an ice world, seen from a place in it (The Ice Ring): white bands with clean black gaps, bottle green where the ice lies deep, and round every giant the open water it has cut for itself.
// Worked out once for every dot of the picture (SpaceDots), twice side by side: left in the shadow of the ships and the giants, right in the sun; w: how much it covers. rings_sheet.gdshader lays it on. Kilometres in here.
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
#include "res://Scripts/Battle/Space/ring_ground.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);   // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot
uniform float half_wide = 960.0;              // dots across one of the two pictures

void fragment() {
	const float KM = 0.045; vec2 at_dot = FRAGCOORD.xy; bool sunny_one = at_dot.x > half_wide; if (sunny_one) at_dot.x -= half_wide;
	vec3 from = eye * KM, d = normalize(ray_0 + ray_x * at_dot.x + ray_y * at_dot.y), d_x = normalize(ray_0 + ray_x * (at_dot.x + 1.0) + ray_y * at_dot.y), d_y = normalize(ray_0 + ray_x * at_dot.x + ray_y * (at_dot.y + 1.0));
	vec3 ink; float covers; ring_ground(from, d, d_x, d_y, !sunny_one, ink, covers);
	vec2 g = (from + d * ((rg_bend.x - from.y) / d.y)).xz / KM; ink += rg_pale * field_light(g).rgb * 0.35;
	COLOR = vec4(ink, covers);
}
