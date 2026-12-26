// Charter's dust: gold and light brown streams between the ships and the city, in three layers at three heights, so that they slide over one another when the view moves: low over the roofs (charter_world), over the ring (charter_dust), right under the ships
// (charter_dust). Something BETWEEN, never a cover (Paul, 2026-12-26: "I still want the planet to be visible"). Painted by CharterDust.Streams, sun and all. Needs: grain, drift. Kilometres in here.
const vec2 WIND = vec2(0.945, -0.327), ACROSS = vec2(0.327, 0.945); // x east, y south: they are all drawn out along one wind
const vec3 GOLD = vec3(0.640, 0.440, 0.245), BROWN = vec3(0.200, 0.130, 0.080), SHADE = vec3(0.022, 0.015, 0.011); // the sun's side, the middle, the side away from the sun. Dusty, never orange: that is the enemy
const float DUST_REACH = 90.0;   // CharterDust.Reach
uniform sampler2D streams : repeat_disable, filter_linear_mipmap;
uniform float much = 1.0;        // how thick they are

// Light, and how much it takes of what lies under it. m: how much sun, how thick; cover, bright: of this layer; g: its grain, 0 to 1
vec4 dust(vec2 m, float cover, float bright, float g) {
	float a = min(cover * much * m.y * (0.75 + 0.50 * g), 0.88); vec3 c = mix(mix(SHADE, BROWN, smoothstep(0.0, 0.5, m.x)), GOLD, smoothstep(0.42, 1.0, m.x)) * (0.62 + 1.4 * g * g);
	return vec4(c * bright * a, a);
}
vec2 in_wind(vec2 p) { return vec2(dot(p, WIND) + drift * 0.004, dot(p, ACROSS)); }
vec4 over(vec4 top, vec4 under) { return top + under * (1.0 - top.a); }
