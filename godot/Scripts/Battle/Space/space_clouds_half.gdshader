// One thick cloud in the picture of all clouds that is drawn on its own (SpaceHalf), as if nothing solid stood in it.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/Battle/Space/space_half.gdshaderinc"
#include "res://Scripts/Battle/Space/space_cloud_walk.gdshaderinc"
uniform vec4 window = vec4(0.0, 0.0, 1.0, 1.0); // where in the picture it can be: from, to
void vertex() { VERTEX = half_place(mix(window.xy, window.zw, UV)); }
void fragment() {
	vec3 eye = look_from / UNIT, d = normalize(half_ray(SCREEN_UV)); vec2 t = through_box(eye, d, at, half_size); if (t.y <= t.x) discard;
	vec4 v = walk(eye, d, t.x, t.y, FRAGCOORD.xy); if (v.a < 0.004) discard; COLOR = vec4(tone(v.rgb), v.a);
}
