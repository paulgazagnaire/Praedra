// The torn veils between the thick clouds (SpaceVeils): one sheet a little below the ships, with a second one seen through it farther down. They hide nothing. Drawn into the small picture of what lies behind the battle (SpaceBehind), one pixel for
// every dot, so the ships and rocks stand before them.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform sampler2D veil_map : repeat_disable, filter_linear_mipmap; // r how much, g sun on it, b hue, a how much of the sheet that lies deeper
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform sampler2D field_map : repeat_disable, filter_linear;       // SpaceField: left half light of fire
uniform float pale = 0.0;                                          // how much of its colour that light loses on it (CloudLook.Pale)
uniform bool deeper = true;                                       // whether there is a deeper sheet at all
uniform float veils = 0.5;                                         // how much they may hide of what lies under them
uniform vec3 lit; uniform vec3 other; uniform vec3 shade;          // the two ends of their hue in the sun, and their own shade
uniform vec2 wind = vec2(0.0);                                    // which way its fine wisps are drawn out near by; none: they curl every way
uniform float drift = 0.0;
uniform float under = 0.0;                                         // how much of what lies under them the shadow in them hides (SpaceMap.Under); 0: it only takes the sun from them
uniform vec3 shines = vec3(0.0);                                   // the light far below that shines through it, units
varying vec3 v_at;
varying vec2 v_sway; // how the wind bends them: so smooth that the corners of the sheet's net carry it
void vertex() { v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT; v_sway = (textureLod(gas_map, v_at.xz * 0.0085 + vec2(drift * 0.00016, 0.0), 5.0).xy - 0.5) * 0.012; }
void fragment() {
	vec3 from = CAMERA_POSITION_WORLD / UNIT; float wide = smoothstep(130.0, 420.0, from.y), deep = 0.0; // from near the ground stays calm and dark, from far one sees how all hangs together
	vec2 uv = v_at.xz / shade_span + 0.5; vec4 near = texture(veil_map, uv + v_sway), f = vec4(0.45);
	if (deeper && wide > 0.0) { vec2 off = (v_at.xz - from.xz) / max(from.y - v_at.y, 1.0) * 9.0; off /= max(1.0, length(off) / 13.0); deep = texture(veil_map, uv + v_sway + off / shade_span).a * min(wide * 3.0, 1.0); } // it hangs 400 m further down; the net of the sheet (SpaceVeils.Net) has room for so much and no more
	if (max(near.r, deep) < 0.035) discard; // so thin that it would not change the picture by one step
	if (wide < 1.0) { f = wind == vec2(0.0) ? texture(gas_map, v_at.zx * 0.031 - vec2(drift * 0.0004, 0.0)) : texture(gas_map, vec2(dot(v_at.xz, wind) * 0.0055 - drift * 0.0002, dot(v_at.xz + v_sway * 500.0, vec2(-wind.y, wind.x)) * 0.017), 2.0); near.r *= mix(0.45 + 1.15 * f.x, 1.0, wide); }
	float one = min(near.r * (0.10 + 0.90 * near.r) * 1.15, 1.0), two = deep * (0.10 + 0.90 * deep) * 0.7, all = veils * mix(0.38, 1.0, wide) * (1.0 - (1.0 - one) * (1.0 - two));
	float dusk = 0.0, sun = texture(shade_map, uv).r; if (under > 0.0) { // the solid things and clouds before the sun throw a shadow through the depth of the gas: from low one looks through more of it
		vec3 look = normalize(v_at - from); dusk = 1.0 - pow(1.0 - min(under * gone_below(uv) * smoothstep(0.035, 0.20, near.r) * (0.62 + 0.8 * f.x), 0.95), clamp(-0.79 / look.y, 0.8, 3.0)); dusk *= smoothstep(0.08, 0.32, length(look - normalize(shines - from)));
	}
	if (all + dusk < 0.004) discard;
	vec3 c = mix(lit, other, near.b) * mix(0.10, 1.0, near.g * near.g * mix(0.25 + 1.0 * f.y, 1.0, wide)) * (0.40 + 1.3 * near.r * near.r) * mix(1.0, 0.45, clamp(two - one, 0.0, 1.0)) + shade;
	c *= (0.30 + 0.70 * sun) * mix(0.70 + 0.6 * f.y, 0.97, wide);
#ifndef NO_FIRE_LIGHT
	vec3 fire = textureLod(field_map, vec2(uv.x * 0.5, uv.y), 0.0).rgb; fire = mix(fire, vec3(dot(fire, vec3(0.3, 0.6, 0.1))), pale); c += c * 1.2 * fire / (1.0 + max(fire.r, max(fire.g, fire.b)) * 0.5); // held back like the light on the clouds
#endif
	if (dusk > 0.0) { float both = all + dusk * (1.0 - all); c = mix(c, mix(lit, other, near.b) * 0.012 + shade, dusk / both); all = both; }
	ALBEDO = stored(c); ALPHA = all;
}
