// Tactical battle marks drawn over the ships (paths, previews, hover and selection outlines): no depth test.
shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never, depth_test_disabled;
// The Compatibility renderer (the game's) blends in sRGB; Mobile and Forward+ blend in linear light, where a low alpha looks much stronger.
// Turning the colour and the alpha into linear (alpha^2.2) makes a 5% line look like 5% in both.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
vec3 to_lin(vec3 c) { return c; }
float a_lin(float a) { return a; }
#else
vec3 to_lin(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
float a_lin(float a) { return pow(a, 2.2); }
#endif
void fragment() { ALBEDO = to_lin(COLOR.rgb); ALPHA = a_lin(COLOR.a); }
