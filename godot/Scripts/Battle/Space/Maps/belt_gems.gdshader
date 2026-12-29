// The crystals in the hollow world of The Belt (BeltWorld): six flat sides and a point each. One looks INTO them: the eye's ray is bent at the side it meets, runs through the stone and comes out at one of the five others; what light stands
// behind that one is what one sees, darker and deeper in colour the longer the way was. So every side holds pieces of the sides behind it, they shift as one turns, the foot is dark and the tip is full of light.
// Those of the world are drawn in the small picture of what lies behind the battle, where no lamp shines: the sun is worked out here, the shadows come finished with the shape.
shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled, cull_back;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform vec3 gem_deep = vec3(0.026, 0.007, 0.055);
uniform vec3 gem_pale = vec3(0.500, 0.290, 0.700);
uniform vec3 haze_ink = vec3(0.0075, 0.0056, 0.0125);
uniform float haze_least = 0.08;
uniform vec3 day = vec3(0.0, 1.0, 0.0);
uniform float quiet = 1.0;

varying vec4 v_grew;   // which way it grew, how many times as long as wide
varying vec2 v_across; // across this side; where its point begins
const float SIDE = 0.8660254; // from the middle to a side, in its own width
void vertex() { v_across = UV; v_grew = vec4(normalize(mat3(MODEL_MATRIX) * CUSTOM0.xyz), CUSTOM0.w); }

void fragment() {
	vec3 n = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), eye = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz), up = normalize(v_grew.xyz); float along = COLOR.g, lit = mix(0.10, 1.45, COLOR.b), slim = v_grew.w, across = v_across.x;
	vec3 out_ = normalize(n - up * dot(n, up)), aside = cross(up, out_); float point = clamp((1.0 - along) / (1.0 - v_across.y), 0.0, 1.0); // 1 below the point, 0 at its tip
	vec3 ray = refract(-eye, n, 0.65); vec2 from = vec2(SIDE * point, 0.5 * across), way = vec2(dot(ray, out_), dot(ray, aside)); float far = 6.0; vec2 back = vec2(-1.0, 0.0);
	for (int k = 1; k < 6; k++) { float g = float(k) * 1.0471976; vec2 m = vec2(cos(g), sin(g)); float to = dot(way, m); if (to > 1e-3) { float t = (SIDE * point - dot(from, m)) / to; if (t > 0.0 && t < far) { far = t; back = m; } } }
	float end = along + far * dot(ray, up) / slim, in_tip = smoothstep(0.02, 0.95, end) * smoothstep(-0.05, 0.50, along); vec3 behind = out_ * back.x + aside * back.y;
	float sun_in = max(dot(behind, day), 0.0), sky_in = 0.5 + 0.5 * dot(behind, eye);
	vec3 tint = pow(gem_pale / max(gem_pale.r, max(gem_pale.g, gem_pale.b)), vec3(0.50 + 0.65 * min(far, 3.0))); // the longer the way, the deeper the colour
	float bright = max(gem_pale.r, max(gem_pale.g, gem_pale.b)) * (0.75 + 0.5 * COLOR.r);
	vec3 light = gem_deep * (0.35 + 0.65 * lit) * (0.5 + 0.8 * sky_in) + tint * bright * in_tip * lit * (0.14 + 2.1 * sun_in * sun_in + 0.35 * max(dot(n, day), 0.0));
	float edge = smoothstep(1.0 - 2.0 * fwidth(across), 1.0, abs(across) / max(point, 0.05)) * min(1.0, 0.10 / max(fwidth(across), 1e-4)), rim = pow(1.0 - max(dot(n, eye), 0.0), 4.0);
	light /= 1.0 + 1.3 * max(max(light.r, max(light.g, light.b)) - 0.45, 0.0); // no whole side as one pale triangle; the small ones may still flash
	light += mix(gem_pale, vec3(1.0, 0.95, 0.92), 0.6) * lit * (0.07 * edge * along + 0.10 * COLOR.a * rim * along + 1.9 * COLOR.a * pow(max(dot(n, normalize(day + eye)), 0.0), 24.0) * (0.12 + 0.88 * smoothstep(0.55, 1.0, 0.5 * along + 0.5 * (0.5 + 0.5 * across / max(point, 0.05)))));
	ALBEDO = mix(light, haze_ink, haze_least) * quiet;
}
