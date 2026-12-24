// The ring of the pale giant, as one looks down on it (The Rings). It is flat: it lies 160 m under the river of stones, and north of it it sinks away towards the giant. Hundreds of bands (Rings.Bands), clumps drawn out along them,
// the gap of the shepherd moon with the waves the moon leaves in its shores, and the giant's shadow, hard and dark. Kilometres in here.
shader_type spatial;
render_mode blend_mix, cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled, depth_draw_never;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform float dot_size = 2.0;
uniform float dot_levels = 15.0;
uniform sampler2D bands : repeat_disable, filter_linear_mipmap; // how much there is, how light it is, how warm, how clumped
uniform vec2 bands_from = vec2(44.0, 116.0);
uniform vec3 giant = vec3(0.0, -40.0, -80.0);  // its middle
uniform float giant_wide = 38.0;
uniform vec3 along = vec3(1.0, 0.0, 0.0);      // the way the river runs, eastward
uniform float low = -0.16;                     // the flat part's height
uniform vec3 falls = vec3(0.6, 0.3, 0.8);      // the way the giant's shadow falls
uniform vec4 moon = vec4(5.6, 0.0, -0.3, 1.3);  // place and size
uniform vec3 pale = vec3(0.74, 0.60, 0.47);
uniform vec3 dim = vec3(0.150, 0.108, 0.122);
uniform vec3 shine = vec3(0.020, 0.014, 0.016); // the giant's own light on the ring's dark part
uniform float gap = 90.2;                      // the moon's gap: its middle and half its width
uniform float gap_half = 0.55;
uniform vec4 fords = vec4(-3.15, 1.9, 0.62, 0.0); // where the river is open: two places along it, half their width

varying vec3 v_at;
varying vec3 v_dark;
varying vec3 v_lit;
varying float v_cover;
varying float v_shade;

void vertex() {
	v_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	POSITION = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	POSITION.z = -POSITION.w * 0.99999;
#else
	POSITION.z = POSITION.w * 0.00001;
#endif
}

void fragment() {
	const float KM = 0.045;
	vec3 eye = CAMERA_POSITION_WORLD * 0.001, d = normalize(v_at * 0.001 - eye), to = -normalize(giant), n = normalize(cross(along, to)); if (n.y < 0.0) n = -n;
	float over = dot(vec3(0.0, low, 0.0) - eye, n), t0 = (low - eye.y) / d.y, t = max(t0, over < 0.0 ? over / min(dot(d, n), -1e-4) : t0); // flat under the field, sinking to the north: the farther of the two planes
	vec3 p = eye + d * t, q = p - giant; float r = length(q), x = dot(q, along), s = atan(x, dot(q, to)) * length(giant); // how far from the giant, how far along the river
	float away = moon.x - s; // behind the moon (it overtakes what lies outside, so its waves run west)
	float wave = 0.20 * exp(-max(away, 0.0) / 7.0) * sin(away * 6.2832 / 1.15) * smoothstep(0.6, 2.2, away);
	float shore = abs(r - gap + wave * sign(r - gap)) - gap_half, open = smoothstep(-0.012, 0.03 + fwidth(r), shore);
	vec2 dx = vec2(dFdx(r), 0.0) / (bands_from.y - bands_from.x), dy = vec2(dFdy(r), 0.0) / (bands_from.y - bands_from.x);
	vec4 b = textureGrad(bands, vec2((r + wave * smoothstep(2.4, 0.4, abs(shore)) - bands_from.x) / (bands_from.y - bands_from.x), 0.5), dx, dy);
	float run = s + drift * 0.006; // everything goes the same way round
	vec4 c1 = texture(gas_map, vec2(run / 23.0, r / 3.1)), c2 = texture(gas_map, vec2(run / 5.3 + 0.37, r / 0.83));
	float clump = mix(1.0, 0.25 + 1.5 * smoothstep(0.25, 0.75, 0.6 * c1.x + 0.4 * c2.x), b.a), fine = 0.82 + 0.36 * c2.y;
	float ford = min(abs(s - fords.x), abs(s - fords.y)) - fords.z + 0.5 * (c2.x - 0.5) + 0.15 * (c2.y - 0.5); // the shores of the two fords are frayed
	open *= mix(1.0, mix(0.10, 1.0, smoothstep(-0.18, 0.30, ford)), smoothstep(gap + 0.2, gap + 0.6, r) * smoothstep(93.7, 93.2, r));
	float slant = clamp(-dot(d, n), 0.12, 1.0), much = b.r * clump * open * smoothstep(moon.w * 1.15, moon.w * 1.9, length(p.xz - moon.xz));
	v_cover = 1.0 - exp(-much * 2.6 / slant);
	vec3 col = mix(dim, pale, clamp(b.g * fine + 0.25 * (clump - 1.0), 0.0, 1.0)) * mix(vec3(0.74, 0.84, 1.10), vec3(1.10, 0.99, 0.86), smoothstep(0.0, 0.8, b.b));
	// the giant's shadow
	float past = dot(q, falls), beside = length(q - falls * past) - giant_wide, sun = past > 0.0 ? smoothstep(-0.10, 0.22, beside) : 1.0;
	float glow = exp(-pow((beside - 0.15) / 0.35, 2.0)) * step(0.0, past); // light that went through the giant's air: a thin rose seam
	vec3 light = sun_colour * 0.62;
	v_dark = col * (shine * 2.2 + light * 0.16 * sun); v_lit = col * (shine * 2.2 + light * sun) + col * vec3(0.30, 0.10, 0.08) * glow;
	vec2 g = p.xz / KM; float near = smoothstep(1.2, 0.3, abs(p.y));
	vec3 fire = field_light(g).rgb * near; v_dark += col * fire * 0.8; v_lit += col * fire * 0.8;
	v_shade = mix(1.0, shade_on_gas(g + sun_dir.xz / sun_dir.y * (gas_y - p.y / KM)), smoothstep(3.0, 0.2, abs(p.y)));
	ALBEDO = vec3(1.0); ALPHA = clamp(v_cover, 0.0, 1.0);
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		vec3 c = mix(v_dark, v_lit, ATTENUATION * v_shade);
#ifndef NO_DOTS
		DIFFUSE_LIGHT += dots_stored(c, FRAGCOORD.xy, dot_size, dot_levels);
#else
		DIFFUSE_LIGHT += stored(c);
#endif
	}
}
