// The broken world far below The Belt (BeltWorld): cold ground, the beds of stone under it, the core of dark iron. Drawn in the small picture of what lies behind the battle, where no lamp shines: its sun is worked out here, its own shadows
// come finished with the shape.
shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
uniform sampler2D grain : repeat_enable, filter_linear_mipmap; // SpaceGrain: slopes, depth, tone
uniform vec3 ground_dark = vec3(0.028, 0.029, 0.047);
uniform vec3 ground_pale = vec3(0.090, 0.094, 0.138);
uniform vec3 bed_dark = vec3(0.030, 0.024, 0.044);
uniform vec3 bed_pale = vec3(0.150, 0.124, 0.140);
uniform vec3 iron = vec3(0.022, 0.029, 0.052);
uniform vec3 haze_ink = vec3(0.0075, 0.0056, 0.0125); // the deep between it and the ships, and how much of it there is
uniform float haze_least = 0.08;
uniform vec3 fill = vec3(0.042, 0.034, 0.082);
uniform float strength = 0.95;
uniform vec3 day = vec3(0.0, 1.0, 0.0);
uniform float dot_size = 2.0;

varying vec3 v_own;  // in its own measure
varying float v_lit; // how much sun it gets past itself

void vertex() { v_own = VERTEX; v_lit = UV.x; }

void side(vec2 p, float w, vec3 a, vec3 b, inout vec3 slope, inout vec2 deep) { vec4 g = texture(grain, p); vec2 s = (g.rg - 0.502) * 2.0 * w; slope += a * s.x + b * s.y; deep += g.ba * w; }

void fragment() {
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), w = abs(wn); w *= w; w *= w; w /= w.x + w.y + w.z; vec3 slope = vec3(0.0); vec2 deep = vec2(0.0);
	for (int k = 0; k < 2; k++) { // twice, broad and fine: seen from here a grain of its true size is gone
		vec3 p = v_own * (k == 0 ? 0.36 : 0.95) + float(k) * 0.23; float much = k == 0 ? 0.6 : 0.4;
		side(p.zy, w.x * much, vec3(0, 0, 1), vec3(0, 1, 0), slope, deep); side(p.xz + 0.37, w.y * much, vec3(1, 0, 0), vec3(0, 0, 1), slope, deep); side(p.xy + 0.71, w.z * much, vec3(1, 0, 0), vec3(0, 1, 0), slope, deep);
	}
	wn = normalize(wn - 1.5 * (slope - wn * dot(slope, wn)));
	float open = COLOR.r * COLOR.r * (3.0 - 2.0 * COLOR.r), bed = COLOR.a / 0.95, sea = textureLod(gas_map, v_own.xz * 0.21 + v_own.y * vec2(0.13, -0.17), 1.0).x;
	vec3 c = mix(ground_dark, ground_pale, smoothstep(0.25, 0.85, 0.55 * deep.y + 0.75 * sea - 0.10)); // old ground with seas of darker stone
	float of = bed * 9.0 + 0.5 * (sea - 0.5), which = floor(of), kind = fract(sin(which * 12.9898) * 43758.5453);
	vec3 beds = mix(bed_dark, bed_pale, kind) * mix(0.45, 1.0, smoothstep(0.0, 0.25, of - which)) * (0.75 + 0.5 * deep.y); // under it bed on bed, each its own tone
	c = mix(beds, c, smoothstep(0.88, 0.93, bed)); float metal = smoothstep(0.10, 0.04, bed); c = mix(c, iron * (0.7 + 0.8 * deep.y), metal);
	vec3 seen = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz), h = normalize(day + seen); float to_sun = dot(wn, day), sun = max(to_sun, 0.0) * v_lit;
	float lip = smoothstep(0.72, 0.92, of - which) * (1.0 - metal) * smoothstep(-0.05, 0.35, to_sun), brink = smoothstep(0.86, 0.90, bed) * (1.0 - smoothstep(0.93, 0.99, bed)) * smoothstep(-0.15, 0.30, to_sun); // the upper edge of every bed; the brink where the old ground breaks off
	float turned = 1.0 - max(dot(wn, seen), 0.0), limb = turned * turned * smoothstep(0.05, 0.55, to_sun); // what one sees from its side, towards the sun
	vec3 light = c * (sun_colour * strength * sun + fill * open * open * (0.7 + 0.5 * wn.y));
	light += sun_colour * v_lit * (ground_pale * (0.45 * COLOR.g * (1.0 - metal) * smoothstep(-0.05, 0.45, to_sun) + 0.8 * lip * (1.0 - smoothstep(0.88, 0.93, bed)) + 1.3 * brink * COLOR.g) + vec3(0.034, 0.038, 0.054) * limb);
	light += vec3(0.50, 0.56, 0.70) * metal * v_lit * (0.42 * pow(max(dot(wn, h), 0.0), 30.0) + 0.75 * limb);
	ALBEDO = mix(light, haze_ink, haze_least);
}
