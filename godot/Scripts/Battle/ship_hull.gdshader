// Praedra ship hull (screens only). The lighting and the four-tone ramp are the Ship Designer's (ship kit ship_dither.gdshader,
// the canvas "Praedra ships, dithered", logic.js ditherMat): change one, change both.
// Every colour on a ship is the MID tone of its own four-tone ramp (shadow, half, mid, shine; dark end pulled cold, bright end warm).
// The light on a face picks a place on the ramp. With dither on, a fixed 8 by 8 pattern locked to the screen picks between the two
// nearest tones; with dither off (Paul 2026-12-11: "dither off by default") the face shows the light smoothly between those tones.
// The meshes carry no normals: the face normal comes from the surface itself, so faces stay flat.
shader_type spatial;
render_mode unshaded, cull_disabled;

uniform vec3 key_dir = vec3(0.3841, 0.7682, 0.5121);   // main light, world space, towards the light
uniform vec3 rim_dir = vec3(-0.6447, -0.2418, -0.7253); // weak back light
uniform vec4 tone = vec4(0.3, 0.62, 1.0, 1.38);         // the four tones as multiples of the mid tone
uniform float ambient = 0.16;
uniform bool dither = false;
// Size of one dither dot in screen pixels (whole device pixels; the game's rule is 2).
uniform float dot_px = 2.0;
// A tint mixed over the hull (0 = none): the battle screen marks sides with it (blue you, orange the enemy).
uniform vec4 tint = vec4(0.0, 0.0, 0.0, 0.0);

// The Compatibility renderer blends and outputs in sRGB, so colours go out as they are; Forward+ and Mobile work in
// linear light and turn it back into sRGB at the end, so colours are turned into linear first. Either way a face shows its sRGB colour.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
vec3 to_lin(vec3 c) { return c; }
#else
vec3 to_lin(vec3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); } // Compatibility's own quick formula, so a dark hull is as dark in both
#endif
float b2(vec2 a) { a = floor(a); return fract(a.x / 2.0 + a.y * a.y * 0.75); }
float b4(vec2 a) { return b2(0.5 * a) * 0.25 + b2(a); }
float b8(vec2 a) { return b4(0.5 * a) * 0.25 + b2(a); }

void fragment() {
	vec3 nv = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	if (dot(nv, -VERTEX) < 0.0) nv = -nv;
	vec3 n = normalize((INV_VIEW_MATRIX * vec4(nv, 0.0)).xyz);
	float t = ambient + 0.14 * (0.5 + 0.5 * n.y) + 0.74 * max(dot(n, normalize(key_dir)), 0.0) + 0.2 * max(dot(n, normalize(rim_dir)), 0.0);
	vec3 c = COLOR.rgb; // the mid tone, sRGB
	vec3 T0 = c * tone.x * vec3(0.84, 0.93, 1.16);
	vec3 T1 = c * tone.y * vec3(0.93, 0.97, 1.07);
	vec3 T2 = c * tone.z;
	vec3 T3 = min(c * tone.w * vec3(1.05, 1.02, 0.93) + 0.05, vec3(1.0));
	float p = clamp(t, 0.0, 0.999) * 3.0;
	float i = floor(p);
	float f = fract(p);
	vec3 o;
	if (dither) {
		if (f > b8(floor(FRAGCOORD.xy / dot_px)) + 1.0 / 128.0) i += 1.0;
		o = i < 0.5 ? T0 : (i < 1.5 ? T1 : (i < 2.5 ? T2 : T3));
	} else {
		vec3 a = i < 0.5 ? T0 : (i < 1.5 ? T1 : T2);
		vec3 b = i < 0.5 ? T1 : (i < 1.5 ? T2 : T3);
		o = mix(a, b, f);
	}
	o = mix(o, tint.rgb, tint.a);
	ALBEDO = to_lin(o);
}
