// The Veil: inside a nebula that a young star has blown hollow. The cloud round the hollow, its skin glowing on the side of the star, black in the middle where the ships fight. Painted once (Veil.Paint); the picture lays its depths over one another.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/Battle/Space/Maps/sky_common.gdshaderinc"
uniform sampler2D paint_map : repeat_disable, filter_linear_mipmap; // what is far behind: r threads of the old cloud, g the gas round the star, a violet
uniform sampler2D wall_map : repeat_disable, filter_linear_mipmap;  // the cloud round the hollow: r how much, g its skin in the star's light, b the folds behind it, a what boils off it
uniform vec2 born = vec2(-0.28, -1.13);                             // where the star stands, on the deepest layer
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;    // SpaceLook.GasMap
uniform float reach = 1.9;
uniform mat3 dye = mat3(1.0);                                       // over a system: this place in the colours of its world (SpaceDye)
uniform vec3 star_own = vec3(0.0);                                    // what the gas round the star has of its own then, beside the dye (Veil.Star)
void vertex() { VERTEX = half_place(UV); }
vec2 uv(vec2 q) { q += max(abs(q.yx) - reach, vec2(0.0)) * 0.7; vec2 p = q / reach * 0.5 + 0.5; return 1.0 - abs(1.0 - mod(p, 2.0)); } // over the edge of what is painted it goes back, but slantwise, or one sees the mirror
// Banks of cloud that lie level from wherever one looks at them: our noise is drawn out one way, so it is laid round the field like a ring (whole turns of it, or one sees where it closes).
float banks(vec2 q) { vec2 p = vec2(atan(q.y, q.x) / TAU, length(q)); return textureLod(gas_map, p * vec2(5.0, 0.62), 4.0).x + 0.25 * textureLod(gas_map, p * vec2(12.0, 1.43) + 0.4, 3.0).x; }
void fragment() {
	vec3 eye = sky_from * look_from / UNIT, d = normalize(sky_from * half_ray(SCREEN_UV));
	vec3 far = star_way(d.xz / -d.y); // the stars lie as deep as the deepest glow
	float out_far = length(d.xz / -d.y); // seen from the side the glow stands up like the rim of a bowl, on which its billows are as high as they are wide (a plane would pull them out to curtains)
	if (out_far > FLAT) { float a = atan(out_far), a0 = atan(FLAT); vec2 up = d.xz / length(d.xz) * (FLAT * tan(a * 0.5) / tan(a0 * 0.5) + 0.077 * (1.0 - exp(-(a - a0) / 0.05))); d = vec3(up.x, -1.0, up.y); }
	vec2 q0 = layer(eye, d, 2600.0), q1 = layer(eye, d, 1300.0), q2 = layer(eye, d, 620.0);
	vec2 qs = (eye.xz + far.xy * (eye.y + 2600.0)) / 2600.0; float px = length(fwidth(qs)) * 0.7071;
	vec4 g0 = texture(gas_map, q0 * 0.9), g1 = texture(gas_map, q1 * 1.7 + 0.31);
	vec2 bend = (g0.xy - 0.5) * 0.030;
	vec4 a = texture(paint_map, uv(q0 + bend)), w = texture(wall_map, uv(q1 + bend * 0.35 + (g1.xy - 0.5) * 0.010));
	float many = far.z * crowd(qs); vec3 s = stars(qs * 26.0, px * 26.0, 0.55, 0.9, 1.0, many) + stars(qs * 61.0 + 7.3, px * 61.0, 0.5, 0.35, 0.8, many) + stars(qs * 9.0 + 3.1, px * 9.0, 0.35, 5.0, 1.5, many);
	// the hollow: black, with stars, a breath of violet and thin dark threads that all run away from the star
	vec3 c = vec3(0.0012, 0.0008, 0.0026) + vec3(0.012, 0.005, 0.028) * a.a * a.a * a.a + vec3(0.048, 0.008, 0.024) * a.r * a.r * a.r;
	c += vec3(0.034, 0.235, 0.225) * a.g * a.g * (0.35 + 1.3 * g0.y); c = max(dye * c + star_own * a.g * a.g * (0.35 + 1.3 * g0.y), vec3(0.0)) + s; // the stars keep their own light
	// the star itself, and those that were born with it
	vec3 to = normalize(vec3(born.x * 2600.0 - eye.x, -(2600.0 + eye.y), born.y * 2600.0 - eye.z)); vec3 look = normalize(sky_from * half_ray(SCREEN_UV)); vec3 e1 = normalize(cross(to, vec3(0.0, 0.0, 1.0))), e2 = cross(e1, to); vec2 at = vec2(dot(look, e1), dot(look, e2)) / max(dot(look, to), 0.05); float one = length(fwidth(at)) * 0.7071;
	for (int k = 0; k < 6; k++) { vec3 h = hash3(vec2(float(k), 3.0)); vec2 p = k == 0 ? vec2(0.0) : (h.xy - 0.5) * vec2(0.085, 0.060); float big = k == 0 ? 1.0 : 0.10 + 0.22 * h.z, r = length(at - p); c += mix(vec3(0.72, 0.88, 1.0), vec3(1.0), big) * big * (3.0 * exp(-r * r / (one * one * (1.5 + 5.0 * big))) + 0.000012 / (r * r + 0.00003)); }
	// the cloud round it: a thin hot skin where the light hits it, rose behind, violet and then dark deeper in
	vec2 lit = w.gb / max(w.r, 0.04); float away = smoothstep(0.35, 1.25, length(q1 - born)); // rose near the star, violet far from it
	vec3 skin = mix(vec3(1.9, 0.95, 0.88), vec3(0.95, 0.42, 0.95), away), folds = mix(mix(vec3(0.075, 0.014, 0.050), vec3(0.80, 0.12, 0.23), smoothstep(0.10, 0.60, lit.y)), mix(vec3(0.030, 0.013, 0.075), vec3(0.36, 0.09, 0.36), smoothstep(0.10, 0.60, lit.y)), away);
	vec3 cloud = vec3(0.0045, 0.0018, 0.0070) + folds * lit.y * (0.10 + lit.y) * (0.45 + 1.3 * g1.y) + skin * lit.x * lit.x * (0.5 + 1.0 * g1.z);
	cloud = mix(cloud, vec3(dot(cloud, vec3(0.30, 0.45, 0.25))), 0.16) * mix(0.72, 0.62, away); // paler and darker than the clouds in the fight, or the eye goes to the edge of the picture
	cloud *= 1.0 - 0.80 * smoothstep(FLAT, 2.0, out_far); // from low down the wall stands behind the ships: dark there
	if (out_far > 1.3 && w.r > 0.05) { // and where the light of its edges ends it is not simply black: broad faint folds, each a little lighter on the side of the star
		float n = banks(q1), face = clamp(0.36 + 2.6 * (n - banks(q1 + normalize(born - q1) * 0.060)), 0.0, 1.0);
		cloud += mix(vec3(0.080, 0.019, 0.046), vec3(0.036, 0.013, 0.052), away) * face * face * (0.35 + 0.65 * smoothstep(0.45, 0.80, n)) * smoothstep(1.3, 1.9, out_far);
	}
	c = mix(c, max(dye * cloud, vec3(0.0)), w.r) + max(dye * vec3(0.026, 0.19, 0.185) + star_own * 0.81, vec3(0.0)) * w.a * w.a * (0.35 + 1.2 * g1.y) * (1.0 - w.r);
	COLOR = sky_out(c);
}
