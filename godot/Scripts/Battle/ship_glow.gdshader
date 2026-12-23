// Praedra ship lit parts (engine light, slits, lamps): flat colour, never dithered. Surface 1 of a ship mesh.
shader_type spatial;
render_mode unshaded, cull_disabled;
// The Compatibility renderer blends and outputs in sRGB, so colours go out as they are; Forward+ and Mobile work in
// linear light and turn it back into sRGB at the end, so colours are turned into linear first. Either way a face shows its sRGB colour.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
vec3 to_lin(vec3 c) { return c; }
#else
vec3 to_lin(vec3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); } // Compatibility's own quick formula, so a dark hull is as dark in both
#endif
void fragment() { ALBEDO = to_lin(COLOR.rgb); }
