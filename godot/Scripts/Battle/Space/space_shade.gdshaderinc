// The shadows of the rocks, worked out once when the battle loads (SpaceBake): how much of the sun every spot of the gas sees, and how high over that
// spot the shadow reaches. The sun never moves, so a spot in the air lies in shadow exactly when the spot of gas behind it, seen from the sun, does.
uniform sampler2D shade_map : repeat_disable, filter_linear_mipmap; // SpaceBake.Shade.Light
uniform sampler2D shade_top : repeat_disable, filter_linear;        // SpaceBake.Shade.Top
uniform sampler2D shade_clouds : repeat_disable, filter_linear, hint_default_black; // SpaceBake.Shade.Clouds: r how much of the sun the thick clouds take, g how high that reaches
uniform float shade_span = 444.4;  // units across both (SpaceBake.Span)
uniform float shade_high = 40.0;   // the top picture's 1.0 (SpaceBake.TopHigh)

float shade_on_gas(vec2 p) {
#ifdef NO_SHADE
	return 1.0;
#else
	return texture(shade_map, p / shade_span + 0.5).r;
#endif
}
// What the thick clouds leave of the sun, with a soft edge. u: the spot of gas behind it, seen from the sun, 0 to 1; up: how high over the gas it is.
float under_clouds(vec2 u, float up) { vec2 c = textureLod(shade_clouds, u, 0.0).rg; return 1.0 - c.r * smoothstep(-2.0, 2.0, c.g * shade_high - up); }
// How much of the sun is gone down in the depth of the gas, for what lies flat under the battle: all that a cloud takes; a rock is small beside that depth, so its shadow is half filled and soft.
float gone_below(vec2 u) { return max(textureLod(shade_clouds, u, 0.0).r, 0.45 * (1.0 - textureLod(shade_map, u, 5.0).r)); }
float shade_at(vec3 p) { // units
#ifdef NO_SHADE
	return 1.0;
#else
	float up = p.y - gas_y;
	vec2 u = (p.xz - sun_dir.xz * (up / sun_dir.y)) / shade_span + 0.5;
	float light = textureLod(shade_map, u, 0.0).r;
	if (light > 0.99) return 1.0;
	float top = max(textureLod(shade_top, u, 0.0).r, textureLod(shade_clouds, u, 0.0).g) * shade_high;
	return mix(light, 1.0, smoothstep(top - 0.4, top + 0.4, up));
#endif
}
// In the wide shadow of a planet (dusky: SpaceMap.Dusk): how much of the sun it leaves to a place. It falls on everything on the field, as far out as it lies: ring, dust, small stones and the greatest ones.
uniform float dusky = 0.0;
float planet_leaves(vec3 p) { float up = p.y - gas_y; return dusky > 0.0 ? under_clouds((p.xz - sun_dir.xz * (up / sun_dir.y)) / shade_span + 0.5, up) : 1.0; }
float shade_on_stone(vec3 p) { return shade_at(p) * planet_leaves(p); }
// And for a hull: its edge runs over her as over everything, but in the shade she keeps enough light to be found at once, for the rules know nothing of it.
float shade_on_hull(vec3 p) { return shade_at(p) * mix(1.0, planet_leaves(p), 0.72); }
