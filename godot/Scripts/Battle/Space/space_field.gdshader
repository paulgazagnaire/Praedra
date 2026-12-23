// What the gas is told about the battle over it, seen from above (SpaceField). Left half of the picture: the light that fire, shells and engines
// throw on the gas (check L16). Right half: the holes blasts tear into it and the wakes ships leave (check L20). Any number of them cost
// the gas one look-up.
shader_type canvas_item;
render_mode blend_add, unshaded;
varying flat vec4 v_d;
void vertex() { v_d = INSTANCE_CUSTOM; }
void fragment() {
	vec2 q = UV * 2.0 - 1.0; vec3 o = vec3(0.0); float half_w = 0.5 / SCREEN_PIXEL_SIZE.x;
	if (v_d.w < 1.0) { // light: rgb its colour, w how high above the gas it hangs (squared, in its own radii)
		if (FRAGCOORD.x > half_w) discard;
		float r2 = dot(q, q) * 3.2 + v_d.w;
		o = v_d.rgb * (exp(-r2 * 2.1) * 0.62 + 0.38 / (1.0 + 7.0 * r2 * (1.0 + r2))) * smoothstep(3.2, 0.6, r2);
	} else {
		if (FRAGCOORD.x < half_w) discard;
		if (v_d.w < 2.5) { // a hole with a bright rim: r how open, g how strong the rim
			float h = length(q) * 1.6;
			o = vec3(exp(-pow(h * 1.25, 4.0)) * v_d.r, exp(-pow((h - 1.08) / 0.20, 2.0)) * v_d.g, 0.0);
		} else { // a wake: x astern 0 to 1, y across; r how strong
			float x = UV.x * 22.0, y = abs(q.y) * 9.0, v = x * 0.34 + 0.5; // in widths of the wake
			float f = exp(-x / 7.5) * smoothstep(0.0, 1.0, x) * v_d.r * smoothstep(1.0, 0.8, abs(q.y)) * smoothstep(1.0, 0.7, UV.x);
			o = vec3(0.97 * exp(-pow(y / (v * 0.8), 2.0)) * f, 0.0, exp(-pow((y - v) / (0.55 + 0.03 * x), 2.0)) * 1.15 * f);
		}
	}
	COLOR = vec4(o, 1.0);
}
