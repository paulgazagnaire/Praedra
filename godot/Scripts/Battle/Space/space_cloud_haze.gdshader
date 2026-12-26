// The loose haze round the thick clouds (SpaceClouds.Around) and the torn veils between them (SpaceVeils): one sheet a little below the ships. It ties a cloud to the gas it stands in, carries the light of its stars outside, and hides nothing.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform sampler2D haze_map : repeat_disable, filter_linear_mipmap; // colour as a root, a: how much
uniform sampler2D glow_map : repeat_disable, filter_linear_mipmap; // light of the stars, halved
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform sampler2D field_map : repeat_disable, filter_linear;       // SpaceField: left half light of fire
uniform sampler2D veil_map : repeat_disable, filter_linear_mipmap; // r how much, g sun on it, b hue, a how much of the sheet that lies deeper
uniform float veils = 0.0;                                         // how much they may hide of what lies under them; 0: there are none
uniform vec3 veil_lit; uniform vec3 veil_other; uniform vec3 veil_shade;
uniform float drift = 0.0;
uniform float rough = 0.0;                                         // 1: only its broad shapes (SpaceClouds.Thinner)
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
varying vec3 v_at;
varying vec2 v_sway; // how the wind bends the veils: so smooth that the corners of the sheet's net carry it
void vertex() { v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / UNIT; v_sway = veils > 0.0 ? (textureLod(gas_map, v_at.xz * 0.0085 + vec2(drift * 0.00016, 0.0), 5.0).xy - 0.5) * 0.012 : vec2(0.0); }
void fragment() {
	vec4 m = texture(gas_map, v_at.xz * 0.0085 + vec2(drift * 0.00016, 0.0)), f = vec4(0.45); if (rough < 1.0) f = mix(texture(gas_map, v_at.zx * 0.031 - vec2(drift * 0.0004, 0.0)), f, rough);
	vec2 uv = v_at.xz / shade_span + 0.5, bent = uv + (m.xy - 0.5) * 0.022 + (f.xy - 0.5) * 0.007;
	vec4 h = texture(haze_map, bent); float a = clamp(h.a * (0.35 + 1.1 * f.x + 0.7 * m.z), 0.0, 1.0) * 0.72, b = 0.0; vec3 veil = vec3(0.0);
	if (veils > 0.0) {
		vec3 v_from = CAMERA_POSITION_WORLD / UNIT; float wide = smoothstep(130.0, 420.0, v_from.y), deep = 0.0; // from near the ground stays calm and dark, from far one sees how all hangs together
		vec4 near = texture(veil_map, uv + v_sway);
		if (wide > 0.0) { vec2 off = (v_at.xz - v_from.xz) / max(v_from.y - v_at.y, 1.0) * 9.0; off /= max(1.0, length(off) / 13.0); deep = texture(veil_map, uv + v_sway + off / shade_span).a * min(wide * 3.0, 1.0); } // the deeper sheet hangs 400 m further down (and the net of the sheet, SpaceVeils.Net, has room for so much and no more)
		near.r *= mix(0.45 + 1.15 * f.x, 1.0, wide); float one = near.r * (0.10 + 0.90 * near.r) * 1.15, two = deep * (0.10 + 0.90 * deep) * 0.7; b = veils * mix(0.38, 1.0, wide) * (1.0 - (1.0 - min(one, 1.0)) * (1.0 - two));
		if (b > 0.004) veil = mix(veil_lit, veil_other, near.b) * mix(0.10, 1.0, near.g * near.g * mix(0.25 + 1.0 * f.y, 1.0, wide)) * (0.40 + 1.3 * near.r * near.r) * mix(1.0, 0.45, clamp(two - one, 0.0, 1.0)) + veil_shade;
	}
	if (a + b < 0.004) discard;
	float sun = texture(shade_map, uv).r; vec3 hue = h.rgb * h.rgb, c = vec3(0.0);
	if (a > 0.002) c = hue * (sun_colour * 0.85 * sun * (0.45 + 0.9 * f.y) + 0.10) + texture(glow_map, bent).rgb * 2.0 * (0.02 + 0.8 * hue) * (0.35 + 1.1 * f.x);
	veil *= (0.30 + 0.70 * sun) * (0.70 + 0.6 * f.y); float all = 1.0 - (1.0 - a) * (1.0 - b);
#ifndef NO_FIRE_LIGHT
	vec3 fire = textureLod(field_map, vec2(uv.x * 0.5, uv.y), 0.0).rgb; fire /= 1.0 + max(fire.r, max(fire.g, fire.b)) * 0.5; c += hue * 1.6 * fire; veil += veil * 1.2 * fire; // held back like the light on the clouds: the flash of a ship that breaks is no sheet of ice
#endif
	c = (c * a + veil * b * (1.0 - a)) / all;
#ifndef NO_DOTS
	c = dots(c, FRAGCOORD.xy, dot_size, dot_levels);
#endif
	ALBEDO = given(c); ALPHA = all;
}
