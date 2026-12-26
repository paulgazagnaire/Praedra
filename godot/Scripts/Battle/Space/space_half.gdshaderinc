// For the shaders of a picture that is drawn on its own and laid into the scene (SpaceHalf): flat ones, one rectangle over the whole picture. vertex() has to be: void vertex() { VERTEX = half_place(UV); }
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec3 look_from;            // the camera, metres
uniform mat3 look_way;             // its right and its up, as long as half the picture is wide and high one metre in front of it, and what lies behind it
uniform vec2 look_size;            // points of the picture
uniform float look_share = 1.0;    // how much of it is used (SpaceHalf.Share)
vec2 half_place(vec2 uv) { return uv * look_size; }
vec3 half_ray(vec2 uv) { uv /= look_share; return look_way * vec3(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, -1.0); }
