// The wake a ship leaves in the gas (check L20), as a band along the way it really came. It is drawn into the right half of SpaceField's picture.
// UV.x: how old the gas is here, counted in widths of the wake; UV.y: across, -1 to 1; COLOR.r: how strong; COLOR.g: how open the furrow through a thick cloud still is (as wide as the hull; the cloud closes over it by itself, space_cloud_walk).
shader_type canvas_item;
render_mode blend_add, unshaded;
varying float v_strong; varying float v_open;
void vertex() { v_strong = COLOR.r; v_open = COLOR.g; }
void fragment() {
	if (FRAGCOORD.x < 0.5 / SCREEN_PIXEL_SIZE.x) discard;
	float x = UV.x, y = abs(UV.y) * 9.0, v = x * 0.34 + 0.5;
	float f = exp(-x / 7.5) * smoothstep(0.0, 1.0, x) * v_strong * smoothstep(1.0, 0.8, abs(UV.y)) * smoothstep(22.0, 15.4, x);
	vec2 g = FRAGCOORD.xy; float patches = 0.5 + 0.5 * sin(g.x * 0.23 + 1.6 * sin(g.y * 0.19)) * sin(g.y * 0.21 + 1.4 * sin(g.x * 0.13 + 1.0)), open = max(v_open - (1.0 - v_open) * 0.55 * patches, 0.0); // it closes in patches, here sooner and there later, or what is left of it looks like an eye
	COLOR = vec4(0.97 * exp(-pow(y / (v * 0.8), 2.0)) * f, open * smoothstep(0.0, 0.3, x) * exp(-pow(y / (0.62 + 0.05 * x), 2.0)), exp(-pow((y - v) / (0.55 + 0.03 * x), 2.0)) * 1.15 * f, 1.0);
}
