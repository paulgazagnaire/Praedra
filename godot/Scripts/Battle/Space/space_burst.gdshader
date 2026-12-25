// A burst of fire and what is left of it (checks H1, L17, L18): a ball of fire and soot in depth, looked through step by step, so that its light comes from inside,
// its edge is torn, a hull stands in it, and dark smoke is what stays. Colours: white, cream, yellow, dark brown, never orange (orange is the enemy).
// INSTANCE_CUSTOM: heat (1.6 white all through, 1 white heart, 0.5 yellow in the folds, 0 smoke), a number for its own shape (behind the point; before it: in how many steps it is looked through, SpaceBurst.End), how much of it is gone (0 to 1), its own turn.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
uniform sampler3D billows : repeat_enable, filter_linear; // red: round billows, green: fine tatters
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
varying flat vec4 v_c;    // colour of the smoke, how thick
varying flat vec4 v_d;
varying flat vec4 v_ball; // middle (seen from the camera), radius
varying flat vec3 v_sun;
varying flat mat3 v_own;  // from the camera's axes to the burst's own
varying flat float v_step;  // of the radius
varying flat float v_reach; // of the radius: tatters stick out, 1.45 at most; what is half gone has shrunk, and the empty air round it costs nothing

void vertex() {
	v_c = COLOR; v_d = INSTANCE_CUSTOM; float r = length(MODEL_MATRIX[0].xyz);
	v_step = 2.9 / max(floor(v_d.y), 1.0); v_d.y = fract(v_d.y);
	v_reach = clamp(1.50 - 1.35 * v_d.z, 0.05, 1.45); // the billows never add more than 0.5
	v_ball = vec4((VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz, r);
	vec3 f = normalize(-v_ball.xyz), x = normalize(cross(vec3(0.0, 1.0, 0.0), f)), y = cross(f, x);
	VERTEX = v_ball.xyz + (x * VERTEX.x + y * VERTEX.y) * r * v_reach * 1.03;
	v_sun = normalize(mat3(VIEW_MATRIX) * sun_dir);
	float a = v_d.y * 40.0 + v_d.w, c = cos(a), s = sin(a);
	v_own = mat3(vec3(c, 0.0, -s), vec3(0.0, 1.0, 0.0), vec3(s, 0.0, c)) * transpose(mat3(VIEW_MATRIX));
}

// how dense it is there (0 and less: nothing), in y how deep in a fold or high on a billow the spot lies, in z the same without the finest billows
vec3 thick(vec3 p, vec3 off, float gone) {
	vec3 q = v_own * p; float n = textureLod(billows, q * 0.29 + off, 0.0).r, full = 1.00 - length(p) + (n - 0.55) * 1.30 - gone * 1.35; if (full < -0.34) return vec3(full, 0.0, full); // the finer ones add less than that
	vec2 m = textureLod(billows, q * 0.71 + off.zxy + n * 0.10, 0.0).rg; float k = textureLod(billows, q * 1.9 + off.yzx + m.r * 0.05, 0.0).r;
	full += (m.r - 0.55) * 0.75 + (m.g - 0.5) * 0.35; return vec3(full + (k - 0.55) * 0.42, n * 0.42 + m.r * 0.36 + k * 0.34, full);
}
// the same for the sun: only the two larger ones
float rough(vec3 p, vec3 off, float gone) {
	vec3 q = v_own * p; float n = textureLod(billows, q * 0.29 + off, 0.0).r; vec2 m = textureLod(billows, q * 0.71 + off.zxy + n * 0.10, 0.0).rg; return 1.00 - length(p) + (n - 0.55) * 1.30 + (m.r - 0.55) * 0.75 + (m.g - 0.5) * 0.35 - gone * 1.35;
}

vec3 burning(float h) {
	vec3 c = mix(vec3(0.0), vec3(0.115, 0.074, 0.034), smoothstep(0.02, 0.16, h));
	c = mix(c, vec3(1.15, 0.86, 0.42), smoothstep(0.14, 0.40, h));
	c = mix(c, vec3(3.6, 2.9, 1.65), smoothstep(0.38, 0.74, h));
	return mix(c, vec3(11.0, 10.0, 7.8), smoothstep(0.70, 1.12, h));
}

void fragment() {
	vec3 way = normalize(VERTEX), c = v_ball.xyz / v_ball.w; float b = dot(way, c), under = b * b - dot(c, c) + v_reach * v_reach;
	if (under <= 0.0) discard;
	float half_way = sqrt(under), from = b - half_way, to = b + half_way, z = textureLod(depth_map, SCREEN_UV, 0.0).x;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec4 s = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z * 2.0 - 1.0, 1.0);
#else
	vec4 s = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
#endif
	to = min(to, length(s.xyz / s.w) / v_ball.w); // up to the hull it stands in
	if (to <= from) discard;
	float dt = v_step, t = from + dt * bayer4(FRAGCOORD.xy), left = 1.0; vec3 o = vec3(0.0), off = fract(v_d.y * vec3(7.13, 3.77, 5.31)); float before = -1.0, lit = 0.0; int looks = 0;
	for (int i = 0; i < 26; i++) {
		if (t >= to || left < 0.04) break;
		vec3 p = way * t - c; vec3 d = thick(p, off, v_d.z); float go = dt;
		if (d.x > 0.0) {
			go = dt * 0.6;
			if (before <= 0.0) { looks = 0; t = max(from, t - dt * d.x / (d.x - before)) + go * 0.5; p = way * t - c; before = d.x; d = thick(p, off, v_d.z); d.x = max(d.x, 0.02); } // back to its skin, worked out from the two looks: else one would see the steps as grain
			else before = d.x;
			float r = length(p); if (looks % 2 == 0) lit = clamp((d.z - rough(p + v_sun * 0.30, off, v_d.z)) * 1.3 + (d.x - d.z) * 0.9 + 0.45, 0.0, 1.0); looks++; // the side towards the sun, asked at every second step
			// it burns out from the outside in: fresh, its billows are bright and its creases dark; later the crust is black and the light stays in the cracks and in a heart that shrinks
			float fresh = smoothstep(0.42, 1.02, v_d.x), h = v_d.x * (0.10 * fresh + 0.92 * exp(-r * r * mix(6.5, 3.0, fresh))) * mix(1.55 * smoothstep(0.60, 0.46, d.y) + 0.30 * min(d.x, 0.8), 0.06 + 1.45 * smoothstep(0.44, 0.76, d.y) + 0.42 * min(d.x, 0.8), fresh);
			vec3 e = v_c.rgb * (0.16 + 2.3 * lit * lit) + vec3(1.0, 0.72, 0.36) * max(v_d.x, 0.0) * mix(0.03, 0.10, fresh) * exp(-r * 1.5) + burning(h);
			float a = 1.0 - exp(-min(d.x * 6.5, 3.6) * go * 4.0 * v_c.a); o += e * a * left; left *= 1.0 - a;
		} else before = min(d.x, -0.001);
		t += go;
	}
	float a = 1.0 - left; if (a < 0.004) discard;
	ALBEDO = given_on(o * mix(1.0, 0.12, space_grey), 1.0 - a);
	ALPHA = a;
}
