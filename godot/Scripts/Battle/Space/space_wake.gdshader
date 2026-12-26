// The wake a ship leaves in the gas (check L20), as a band along the way it really came. It is drawn into the right half of SpaceField's picture.
// UV.x: how old the gas is here, counted in widths of the wake; UV.y: across, -1 to 1; COLOR.r: how strong; COLOR.g: how open the furrow through a thick cloud still is (as wide as the hull; the cloud closes over it by itself, space_cloud_walk).
shader_type canvas_item;
render_mode blend_add, unshaded;
// FURROW: the road of a hull through dust and pebbles (SpaceScene.Furrow). UV.x: 0 open, 1 closed again, and twice as many whole steps on it as half the hull is wide (tenths of a unit). r: how open it is, g: what was pushed aside, b: how far a pebble there is pushed (units).
varying float v_strong; varying float v_open;
void vertex() { v_strong = COLOR.r; v_open = COLOR.g; }
void fragment() {
	if (FRAGCOORD.x < 0.5 / SCREEN_PIXEL_SIZE.x) discard;
#ifdef FURROW
	float wide = floor(UV.x * 0.5), old = UV.x - 2.0 * wide, side = abs(UV.y) * 2.2, open = (1.0 - smoothstep(0.50, 0.94, old)) * mix(0.35, 1.0, v_strong), shut = smoothstep(1.0, 0.86, old) * v_strong; // side: in half widths of the hull. The road keeps its width and closes from its far end inwards, where the two rims meet
	COLOR = vec4(smoothstep(open + 0.22, open - 0.18, side) * shut, exp(-pow((side - open - 0.34) / 0.30, 2.0)) * shut * (1.0 - 0.35 * old), max(1.35 * open - 0.72 * side, 0.0) * wide * 0.1 * shut, 1.0);
#else
	float x = UV.x, y = abs(UV.y) * 9.0, v = x * 0.34 + 0.5;
	float f = exp(-x / 7.5) * smoothstep(0.0, 1.0, x) * v_strong * smoothstep(1.0, 0.8, abs(UV.y)) * smoothstep(22.0, 15.4, x);
	vec2 g = FRAGCOORD.xy; float patches = 0.5 + 0.5 * sin(g.x * 0.23 + 1.6 * sin(g.y * 0.19)) * sin(g.y * 0.21 + 1.4 * sin(g.x * 0.13 + 1.0)), open = max(v_open - (1.0 - v_open) * 0.55 * patches, 0.0); // it closes in patches, here sooner and there later, or what is left of it looks like an eye
	COLOR = vec4(0.97 * exp(-pow(y / (v * 0.8), 2.0)) * f, open * smoothstep(0.0, 0.3, x) * exp(-pow(y / (0.62 + 0.05 * x), 2.0)), exp(-pow((y - v) / (0.55 + 0.03 * x), 2.0)) * 1.15 * f, 1.0);
#endif
}
