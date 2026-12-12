// Praedra ship lit parts (engine light, slits, lamps): flat colour, never dithered. Surface 1 of a ship mesh.
shader_type spatial;
render_mode unshaded, cull_disabled;
// The Compatibility renderer (the game's) blends and outputs in sRGB, so colours go out as they are; Forward+ and Mobile work in
// linear light and turn it back into sRGB at the end, so colours are turned into linear first. Either way a face shows its sRGB colour.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
vec3 to_lin(vec3 c) { return c; }
#else
vec3 to_lin(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
#endif
void fragment() { ALBEDO = to_lin(COLOR.rgb); }
