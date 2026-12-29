// The broken world far below The Belt (BeltWorld): cold ground, the beds of stone under it, thin pale bands and the dark wall of the hollow. Drawn in the small picture of what lies behind the battle, where no lamp shines: its sun is worked out here, its own shadows
// come finished with the shape.
shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
uniform sampler2D grain : repeat_enable, filter_linear_mipmap; // SpaceGrain: slopes, depth, tone
uniform vec3 ground_dark = vec3(0.034, 0.034, 0.040);
uniform vec3 ground_pale = vec3(0.176, 0.172, 0.182);
uniform vec3 bed_dark = vec3(0.030, 0.024, 0.044);
uniform vec3 bed_pale = vec3(0.150, 0.124, 0.140);
uniform vec3 iron = vec3(0.026, 0.020, 0.036);
uniform vec3 haze_ink = vec3(0.0075, 0.0056, 0.0125); // the deep between it and the ships, and how much of it there is
uniform float haze_least = 0.08;
uniform float quiet = 1.0; // SpaceMap.Quieter: a third quieter once the ships have their names
uniform vec3 fill = vec3(0.042, 0.034, 0.082);
uniform float strength = 1.55;
uniform vec3 night_light = vec3(0.150, 0.134, 0.156);
uniform vec3 outline = vec3(0.020, 0.019, 0.029); // on the side turned away from the sun: one thin line where the stone ends and the deep begins
uniform vec3 day = vec3(0.0, 1.0, 0.0);
uniform float dot_size = 2.0;
uniform vec3 into = vec3(0.0, 1.0, 0.0); // where the light in the hollow comes from
uniform vec3 sheen = vec3(0.42, 0.34, 0.50); // what the wall of the hollow throws back: the colour of what grew there
uniform float bare = 0.0; // 1: no crystals grew here. One sees the wall of the hollow: bed on bed, pale and dark, and what light comes in goes round in it

varying vec3 v_own;  // in its own measure
varying float v_lit; // how much sun it gets past itself
varying vec3 v_way;  // from its middle to here

void vertex() { v_own = VERTEX; v_lit = UV.x; v_way = mat3(MODEL_MATRIX) * VERTEX; }

void side(vec2 p, float w, vec3 a, vec3 b, inout vec3 slope, inout vec2 deep) { vec4 g = texture(grain, p); vec2 s = (g.rg - 0.502) * 2.0 * w; slope += a * s.x + b * s.y; deep += g.ba * w; }

void fragment() {
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), w = abs(wn); w *= w; w *= w; w /= w.x + w.y + w.z; vec3 slope = vec3(0.0); vec2 deep = vec2(0.0);
	for (int k = 0; k < 2; k++) { // broad and fine: seen from here a grain of its true size is gone
		vec3 p = v_own * (k == 0 ? 0.50 : 1.9) + float(k) * 0.23; float much = k == 0 ? 0.55 : 0.50;
		side(p.zy, w.x * much, vec3(0, 0, 1), vec3(0, 1, 0), slope, deep); side(p.xz + 0.37, w.y * much, vec3(1, 0, 0), vec3(0, 0, 1), slope, deep); side(p.xy + 0.71, w.z * much, vec3(1, 0, 0), vec3(0, 1, 0), slope, deep);
	}
	wn = normalize(wn - 2.6 * (slope - wn * dot(slope, wn)));
	float open = COLOR.r * COLOR.r * (3.0 - 2.0 * COLOR.r), bed = COLOR.a / 0.95, sea = textureLod(gas_map, v_own.xz * 0.21 + v_own.y * vec2(0.13, -0.17), 1.0).x;
	vec3 c = mix(ground_dark, ground_pale, smoothstep(0.25, 0.85, 0.55 * deep.y + 0.75 * sea - 0.10)); // old ground with seas of darker stone
	float of = bed * 9.0 + 0.5 * (sea - 0.5), which = floor(of), kind = fract(sin(which * 12.9898) * 43758.5453);
	vec3 beds = mix(bed_dark, bed_pale, kind) * mix(0.45, 1.0, smoothstep(0.0, 0.25, of - which)) * (0.75 + 0.5 * deep.y); // under it bed on bed, each its own tone
	c = mix(beds, c, smoothstep(0.88, 0.93, bed)); float metal = smoothstep(0.20, 0.13, bed), agate = smoothstep(0.42, 0.34, bed) * (1.0 - metal); c = mix(c, mix(iron * 2.0, bed_pale * 1.35, smoothstep(0.35, 0.75, fract(bed * 24.0 + 0.6 * sea))), agate); c = mix(c, iron * (0.7 + 0.8 * deep.y), metal * (1.0 - bare));
	float hollow = metal * bare, level = length(v_own) * 46.0 + 1.6 * sea + 0.7 * deep.y, row = floor(level), tone = fract(sin(row * 78.233) * 43758.5453); c = mix(c, mix(bed_dark * 2.2, bed_pale * 1.45, 0.12 + 0.52 * tone + 0.6 * (deep.y - 0.4)) * mix(0.35, 1.0, smoothstep(0.0, 0.30, level - row)), hollow); // its beds run round the hollow like the lines on a map
	vec3 seen = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz), h = normalize(day + seen); float to_sun = dot(wn, day), sun = mix(smoothstep(-0.02, 0.95, to_sun) * v_lit, (0.10 + 1.15 * v_lit * pow(max(dot(wn, into), 0.0), 1.6)) * (0.30 + 0.70 * open) * mix(1.0, 0.16, smoothstep(-0.35, 0.80, -dot(normalize(v_way), seen))), hollow); metal *= 1.0 - bare;
	float lip = smoothstep(0.72, 0.92, of - which) * (1.0 - metal) * smoothstep(-0.05, 0.35, to_sun), brink = smoothstep(0.86, 0.90, bed) * (1.0 - smoothstep(0.93, 0.99, bed)) * smoothstep(-0.15, 0.30, to_sun); // the upper edge of every bed; the brink where the old ground breaks off
	float turned = 1.0 - max(dot(wn, seen), 0.0), limb = turned * turned * smoothstep(0.05, 0.55, to_sun); // what one sees from its side, towards the sun
	vec3 light = c * (sun_colour * strength * sun + mix(fill, sheen * 0.15, metal) * open * open * (0.7 + 0.5 * wn.y));
	light += sun_colour * v_lit * (ground_pale * (0.45 * COLOR.g * (1.0 - metal) * smoothstep(-0.05, 0.45, to_sun) + 0.8 * lip * (1.0 - smoothstep(0.88, 0.93, bed)) + 1.3 * brink * COLOR.g) + vec3(0.034, 0.038, 0.054) * limb);
	light += sheen * metal * v_lit * (0.42 * pow(max(dot(wn, h), 0.0), 30.0) + 0.75 * limb);
	// its night side: a breath lighter than the sky behind it, so that one sees how thick the shell is all round, and one thin even edge that goes with the ball and not with every crater
	vec3 ball = normalize(v_way); float stone = (1.0 - metal) * (1.0 - hollow), night = smoothstep(0.35, -0.05, dot(ball, day)) * stone * smoothstep(0.66, 0.76, length(v_own)), whole = smoothstep(0.86, 0.95, length(v_own)) * smoothstep(1.09, 1.04, length(v_own)), away = 1.0 - max(dot(ball, seen), 0.0);
	vec3 dim = haze_ink * 0.30 + c * night_light * (0.10 + 2.9 * pow(max(dot(wn, normalize(seen * 0.42 - day)), 0.0), 1.6) * mix(0.34, 1.0, smoothstep(0.20, 0.75, dot(ball, normalize(seen * 0.42 - day))))); // a weak light from the other side: it grows towards the edge and leaves the middle dark, so that one sees a round of stone with its folds and beds there too, and no flat film
	ALBEDO = mix(light, haze_ink, haze_least) * quiet + night * (dim * (0.15 + 0.85 * open) + outline * 0.45 * smoothstep(0.80, 1.0, away) * whole);
}
