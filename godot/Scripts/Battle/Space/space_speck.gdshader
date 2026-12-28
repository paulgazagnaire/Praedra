// The 4,000 specks and pebbles that slide past (check L7). They throw no shadow and take only that of the rocks, so their light is worked out per corner: cheap.
shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 stone = vec3(0.15, 0.16, 0.15);
uniform float sun_strength = 3.6;
uniform float full_face = 0.50; // with the sun behind the camera every speck shows its bright side; held down to this, or it snows and shells get lost in it
#ifdef HIGH // the ones high above the ships (SpaceRocks.High): metres
uniform vec4 ships[24]; // ships in sight: place on the field, and how far ring and name reach
uniform int ship_count = 0;
uniform float night = 0.0; // 1: the place has a night of its own, and they go dark in it (SpaceMap.Night)
const float BROAD = 1.9; // how wide a stone of the size 1 is (SpaceRocks.High)
float shown(vec3 at, vec3 eye, float points) { // 1, or less: none stands before a ship and its name, none close to the camera, and none too small for the screen (points), for it would only flicker
	float up = at.y / max(eye.y, 1.0), here = smoothstep(0.42, 0.28, up) * smoothstep(1.2, 2.2, points); if (here <= 0.0) return 0.0;
	vec2 on = mix(eye.xz, at.xz, 1.0 / (1.0 - up)); // the spot of the field it covers
	for (int i = 0; i < ship_count; i++) here = min(here, smoothstep(1.0, 1.18, distance(on, ships[i].xy) / max(ships[i].z, 1.0)));
	return here;
}
#endif
// A camera that lies low among the ships (the film's) looks through everything that hangs over them: there nothing small hangs higher than they do, so none stands nearer than the ship it looks at. slope: how steeply it looks down; the player's own camera sees them all
float low_sky(float up, float slope) { return mix(1.0, smoothstep(170.0, 60.0, up), smoothstep(0.75, 0.66, slope)); }
varying vec3 v_c;
void vertex() {
	vec3 n = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz), at = MODEL_MATRIX[3].xyz / UNIT;
	vec3 sky = mix(gas_light, sky_light, 0.5 + 0.5 * n.y);
	float sun = sun_strength * mix(1.0, full_face, smoothstep(0.0, 0.7, dot(normalize(CAMERA_POSITION_WORLD - at * UNIT), sun_dir))) * max(dot(n, sun_dir), 0.0);
	vec3 own = stone * (0.7 + 0.6 * fract(at.x * 3.1 + at.z * 1.7));
#ifdef HIGH // over the gas, the rocks' shadows and the fire of the battle: only sun and sky
	vec3 middle = MODEL_MATRIX[3].xyz; VERTEX *= low_sky(middle.y, INV_VIEW_MATRIX[2].y) * shown(middle, CAMERA_POSITION_WORLD, length(MODEL_MATRIX[0].xyz) * BROAD * abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y * 0.5 / distance(middle, CAMERA_POSITION_WORLD));
	vec3 over = CAMERA_POSITION_WORLD / UNIT; over += (at - over) / max(1.0 - at.y / over.y, 0.05); // the spot of the field it stands before
	v_c = own * (sun_colour * sun + sky) * (night + dusky > 0.0 ? mix(0.25, 1.0, shade_on_stone(vec3(over.x, 0.0, over.z))) : 1.0);
#else
	VERTEX *= low_sky(at.y * UNIT, INV_VIEW_MATRIX[2].y);
#ifndef NO_FIRE_LIGHT
	sky += fire_on_wall(field_light(at.xz + n.xz * 4.0).rgb) * 0.34 * (0.62 - 0.38 * n.y);
#endif
	v_c = own * (sun_colour * sun * shade_on_stone(at) + sky);
	v_c = mix(v_c, gas_mid * 0.7, clamp(1.0 - exp((at.y - gas_y) * 0.35 - 0.7), 0.0, 0.8) * step(at.y, gas_y + 2.0));
#endif
}
void fragment() { ALBEDO = given(v_c); }
