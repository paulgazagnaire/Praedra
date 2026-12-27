// One line of the interface, seen across: how light it is d away from its middle. d and wide in the line's own pixels (LINE_THIN of a pixel of a picture 1,920 wide each), so that everything about it is half as wide as it was
// (Paul, 26 December: "divide the interface line's thickness by 2"): the light, its rim and its glow.
// A line that gets thinner than a pixel of the screen stays one pixel wide and gets fainter instead, and its rim is always spread over more than a pixel: it does not flicker when the view moves.
#define LINE_THIN 0.5
float line_core(float d, float wide) {
	float px = max(fwidth(d), 1e-4), half_ = wide * 0.5 + 0.2, least = 0.5 * px, rim = max(0.55, 0.65 * px);
	return smoothstep(max(half_, least) + rim, max(half_, least) - rim, abs(d)) * clamp(half_ / least, 0.6, 1.0);
}
// The lines lie flat on the field: seen from low down the width of one that runs across the picture is foreshortened, and it got thin and faint (order 208). So much wider it is laid there that it shows as it does at the far edge of the common view from above; there itself nothing changes.
// across: the way its width goes, on the field, one long; to: from the camera to the place; view: VIEW_MATRIX
float line_lift(vec3 across, vec3 to, mat4 view) {
	float side = dot(across, vec3(view[0][0], view[1][0], view[2][0])), deep = -dot(to, vec3(view[0][2], view[1][2], view[2][2])), lies = clamp(-to.y / max(1.0, deep), 0.05, 1.0);
	side *= side; float along = max(0.0, 1.0 - side), least = max(lies, 0.66); return sqrt((side + along * least * least) / (side + along * lies * lies));
}
