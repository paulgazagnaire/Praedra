// The 4,000 specks and pebbles that slide past (check L7). They throw no shadow and take only that of the rocks, so their light is worked out per corner: cheap.
shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 stone = vec3(0.15, 0.16, 0.15);
uniform float sun_strength = 3.6;
uniform float full_face = 0.50; // with the sun behind the camera every speck shows its bright side; held down to this, or it snows and shells get lost in it
varying vec3 v_c;
void vertex() {
	vec3 n = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz), at = MODEL_MATRIX[3].xyz / UNIT;
	vec3 sky = mix(vec3(0.056, 0.136, 0.116), vec3(0.08, 0.108, 0.12), 0.5 + 0.5 * n.y);
#ifndef NO_FIRE_LIGHT
	sky += fire_on_stone(field_light(at.xz).rgb) * 0.12 * (0.5 - 0.5 * n.y);
#endif
	float sun = sun_strength * mix(1.0, full_face, smoothstep(0.0, 0.7, dot(normalize(CAMERA_POSITION_WORLD - at * UNIT), sun_dir)));
	v_c = stone * (0.7 + 0.6 * fract(at.x * 3.1 + at.z * 1.7)) * (sun_colour * sun * max(dot(n, sun_dir), 0.0) * shade_at(at) + sky);
	v_c = mix(v_c, gas_mid * 0.7, clamp(1.0 - exp((at.y - GAS_Y) * 0.35 - 0.7), 0.0, 0.8) * step(at.y, GAS_Y + 2.0));
}
void fragment() { ALBEDO = given(v_c); }
