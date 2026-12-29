// The ring of an ice world, seen from a place in it (The Ice Ring): white bands with clean black gaps, bottle green where the ice lies deep, and round every giant the open water it has cut for itself.
// Worked out once for every dot of the picture (SpaceDots), in the sun; w: how much it covers. rings_sheet.gdshader lays it on and puts the shadows of the ships and the giants on it (in_shade). Kilometres in here.
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
#include "res://Scripts/Battle/Space/ring_ground.gdshaderinc"
#include "res://Scripts/Battle/Space/steps_back.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);   // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot

void fragment() {
	const float KM = 0.045; vec2 at_dot = FRAGCOORD.xy;
	vec3 from = eye * KM, d = normalize(ray_0 + ray_x * at_dot.x + ray_y * at_dot.y), d_x = normalize(ray_0 + ray_x * (at_dot.x + 1.0) + ray_y * at_dot.y), d_y = normalize(ray_0 + ray_x * at_dot.x + ray_y * (at_dot.y + 1.0));
	vec3 ink; float covers; ring_ground(from, d, d_x, d_y, false, ink, covers);
	vec3 lies = from + d * ((rg_low - from.y) / d.y); vec2 g = lies.xz / KM;
	ink *= mix(1.0, mix(0.42, 1.0, rg_cast(lies.xz, g + sun_dir.xz / sun_dir.y * (gas_y - rg_low / KM))), rg_sun(rg_laid(lies))); ink = stepped_back(ink, 0.40, 0.84, 2.5); ink += rg_pale * field_light(g).rgb * 0.35; // the long shadows of the giants lie across the ring
	COLOR = vec4(ink, covers);
}
