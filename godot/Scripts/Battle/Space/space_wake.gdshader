// The wake a ship leaves in the gas (check L20), as a band along the way it really came. It is drawn into the right half of SpaceField's picture.
// UV.x: how old the gas is here, counted in widths of the wake; UV.y: across, -1 to 1; COLOR.r: how strong.
shader_type canvas_item;
render_mode blend_add, unshaded;
varying float v_strong;
void vertex() { v_strong = COLOR.r; }
void fragment() {
	if (FRAGCOORD.x < 0.5 / SCREEN_PIXEL_SIZE.x) discard;
	float x = UV.x, y = abs(UV.y) * 9.0, v = x * 0.34 + 0.5;
	float f = exp(-x / 7.5) * smoothstep(0.0, 1.0, x) * v_strong * smoothstep(1.0, 0.8, abs(UV.y)) * smoothstep(22.0, 15.4, x);
	COLOR = vec4(0.97 * exp(-pow(y / (v * 0.8), 2.0)) * f, 0.0, exp(-pow((y - v) / (0.55 + 0.03 * x), 2.0)) * 1.15 * f, 1.0);
}
