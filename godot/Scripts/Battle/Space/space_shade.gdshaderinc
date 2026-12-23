// The shadows of the rocks, worked out once when the battle loads (SpaceBake): how much of the sun every spot of the gas sees, and how high over that
// spot the shadow reaches. The sun never moves, so a spot in the air lies in shadow exactly when the spot of gas behind it, seen from the sun, does.
uniform sampler2D shade_map : repeat_disable, filter_linear_mipmap; // SpaceBake.Shade.Light
uniform sampler2D shade_top : repeat_disable, filter_linear;        // SpaceBake.Shade.Top
const float SHADE_SPAN = 444.4444; // units across both (SpaceBake.Span)
const float SHADE_HIGH = 40.0;     // the top picture's 1.0 (SpaceBake.TopHigh)

float shade_on_gas(vec2 p) {
#ifdef NO_SHADE
	return 1.0;
#else
	return texture(shade_map, p / SHADE_SPAN + 0.5).r;
#endif
}
float shade_at(vec3 p) { // units
#ifdef NO_SHADE
	return 1.0;
#else
	float up = p.y - GAS_Y;
	vec2 u = (p.xz - sun_dir.xz * (up / sun_dir.y)) / SHADE_SPAN + 0.5;
	float light = textureLod(shade_map, u, 0.0).r;
	if (light > 0.99) return 1.0;
	float top = textureLod(shade_top, u, 0.0).r * SHADE_HIGH;
	return mix(light, 1.0, smoothstep(top - 0.4, top + 0.4, up));
#endif
}
