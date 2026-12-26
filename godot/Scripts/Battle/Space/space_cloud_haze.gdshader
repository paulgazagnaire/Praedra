// The loose haze round the thick clouds (SpaceClouds.Around): one sheet a little below the ships. It ties a cloud to the gas it stands in, carries the light of its stars outside, and hides nothing.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform sampler2D haze_map : repeat_disable, filter_linear_mipmap; // colour as a root, a: how much
uniform sampler2D glow_map : repeat_disable, filter_linear_mipmap; // light of the stars, halved
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform sampler2D field_map : repeat_disable, filter_linear;       // SpaceField: left half light of fire
uniform float drift = 0.0;
uniform float rough = 0.0;                                         // 1: only its broad shapes (SpaceClouds.Thinner)
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
varying vec3 v_at;
void vertex() { v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT; }
void fragment() {
	vec4 m = texture(gas_map, v_at.xz * 0.0085 + vec2(drift * 0.00016, 0.0)), f = vec4(0.45); if (rough < 1.0) f = mix(texture(gas_map, v_at.zx * 0.031 - vec2(drift * 0.0004, 0.0)), f, rough);
	vec2 uv = v_at.xz / shade_span + 0.5, bent = uv + (m.xy - 0.5) * 0.022 + (f.xy - 0.5) * 0.007;
	vec4 h = texture(haze_map, bent); float a = clamp(h.a * (0.35 + 1.1 * f.x + 0.7 * m.z), 0.0, 1.0) * 0.72;
	if (a < 0.004) discard;
	vec3 hue = h.rgb * h.rgb, light = texture(glow_map, bent).rgb * 2.0;
	vec3 c = hue * (sun_colour * 0.85 * texture(shade_map, uv).r * (0.45 + 0.9 * f.y) + 0.10) + light * (0.02 + 0.8 * hue) * (0.35 + 1.1 * f.x);
#ifndef NO_FIRE_LIGHT
	vec3 fire = textureLod(field_map, vec2(uv.x * 0.5, uv.y), 0.0).rgb; c += hue * 1.6 * fire / (1.0 + max(fire.r, max(fire.g, fire.b)) * 0.5); // held back like the light on the clouds: the flash of a ship that breaks is no sheet of ice
#endif
#ifndef NO_DOTS
	c = dots(c, FRAGCOORD.xy, dot_size, dot_levels);
#endif
	ALBEDO = given(c); ALPHA = a;
}
