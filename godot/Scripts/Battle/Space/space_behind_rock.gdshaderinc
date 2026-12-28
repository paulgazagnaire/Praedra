// Behind a tall rock the lines and names of a ship are still there, at half their strength (BEHIND, SpaceLines.Behind): drawn only where something solid stands well before them. Its own hull and the ones beside it do not count, or the ring would run across their decks:
// for that test alone the line lies this many metres nearer to the camera.
const float TALL = 200.0;
#ifdef BEHIND
const float HOW = 0.5;
#else
const float HOW = 1.0;
#endif
vec4 nearer_by_tall(mat4 to_view, mat4 to_picture, vec3 at) {
	vec4 p = to_view * vec4(at, 1.0), here = to_picture * p, there = to_picture * vec4(p.xyz * (1.0 - TALL / length(p.xyz)), 1.0);
	return vec4(here.xy, there.z / there.w * here.w, here.w);
}
