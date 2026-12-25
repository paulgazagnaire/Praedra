// The gas in front of a spot, out of the finished picture of it (space_gas_view.gdshader, SpaceGasView): one look instead of twenty.
uniform sampler2D gas_view : repeat_disable, filter_nearest;
uniform sampler2D gas_view_soft : repeat_disable, filter_linear;
uniform vec2 gas_dots = vec2(960.0, 540.0); // dots across and down

// For what is drawn in dots itself. px: FRAGCOORD, size: pixels in a dot.
void gas_in_dot(vec2 px, float size, out vec4 dark, out vec4 lit) {
	ivec2 at = ivec2(min(floor(px / size), gas_dots - 1.0));
	dark = texelFetch(gas_view, at, 0); lit = texelFetch(gas_view, at + ivec2(int(gas_dots.x), 0), 0);
}
// For what is smooth: the light of the gas, and how much of it there is. The lit one lies in the shadow of the rocks already.
void gas_behind(vec2 px, float size, out vec3 dark, out vec3 lit, out float cover) {
	vec2 at = clamp(px / size, vec2(0.5), gas_dots - 0.5), all = vec2(gas_dots.x * 2.0, gas_dots.y);
	vec4 a = textureLod(gas_view_soft, at / all, 0.0), b = textureLod(gas_view_soft, (at + vec2(gas_dots.x, 0.0)) / all, 0.0);
	dark = a.rgb / max(a.a, 0.02); lit = b.rgb / max(a.a, 0.02); cover = b.a;
}
// Nothing behind thick gas can be seen: whoever lies there need not be worked out.
bool gas_hides(vec2 px, float size) { return texelFetch(gas_view, ivec2(min(floor(px / size), gas_dots - 1.0)) + ivec2(int(gas_dots.x), 0), 0).a > 0.985; }
