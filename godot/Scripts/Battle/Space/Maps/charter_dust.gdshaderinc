// Charter's dust: sheets of gold and light brown dust between the ships and the city, one above the other at five heights, so that they slide over one another when the view moves: two low over the roofs, under the ring (charter_world), three over the ring (charter_dust). Layers BETWEEN, never a lid (Paul, 2026-12-26: "I still want the planet to be visible"; "multiple layers, not just a few clouds"). How they lie is painted by CharterDust.Sheet. Needs: grain, drift. Kilometres in here.
const vec2 WIND = vec2(0.945, -0.327), ACROSS = vec2(0.327, 0.945); // x east, y south: they are all drawn out along one wind
const vec3 BROWN = vec3(0.205, 0.138, 0.086), SHADE = vec3(0.020, 0.014, 0.011); // the middle and the side away from the sun; the lit side is each layer's own: dusty, never orange, that is the enemy
const float DUST_REACH = 90.0, AHEAD = 5.0, SPAN = 32.0;   // CharterDust.Reach, Ahead, Ahead + Behind
uniform sampler2D sheet_a : repeat_disable, filter_linear_mipmap;
uniform sampler2D sheet_b : repeat_disable, filter_linear_mipmap;
uniform sampler2D sheet_c : repeat_disable, filter_linear_mipmap;
uniform float much = 1.0;        // how thick they are

vec2 in_wind(vec2 p) { return vec2(dot(p, WIND) + drift * 0.004, dot(p, ACROSS)); }
// One sheet laid over what is there. q: the place, in the wind; cover: how thick; hides: 1 where it is so thick that nothing shows through; gold: its lit side; size: how large its picture is laid out (1: as painted)
vec4 lay(vec4 under, sampler2D map, vec2 q, float size, float cover, float hides, vec3 gold) {
	vec2 at = q / (size * DUST_REACH) * 0.5 + 0.5; vec4 m = texture(map, at), wide = textureLod(map, at, 5.0); q /= size;
	float torn = texture(grain, q * vec2(0.026, 0.044)).r, shred = texture(grain, q * vec2(0.075, 0.150) + torn * 0.15).r, fine_ = texture(grain, q * vec2(0.085, 0.170) + torn * 0.20).g;
	float off = m.r * SPAN - AHEAD + 6.0 * (torn - 0.5) + 3.4 * (shred - 0.5) + 0.9 * (fine_ - 0.5), back = max(off, 0.0), rim = exp(-pow((back - 0.7) / 1.2, 2.0));
	float a = min(cover * much * m.g * smoothstep(-0.30, 1.30, off) * (0.05 + 0.95 * exp(-back / 3.7)) * smoothstep(17.0, 9.0, back) * (0.70 + 0.6 * fine_), 0.94); a = max(a, 0.97 * hides * smoothstep(-0.30, 1.60, off) * smoothstep(0.03, 0.16, m.g) * smoothstep(13.0, 7.5, back + 6.0 * (shred - 0.5)));
	float light = clamp(0.34 + 1.5 * (m.b - 0.5) + 0.55 * rim * smoothstep(0.10, 0.45, m.g) + 0.75 * (fine_ - 0.5) - 0.22 * exp(-pow((back - 3.4) / 1.6, 2.0)), 0.0, 1.0);
	vec3 c = mix(mix(SHADE, BROWN, smoothstep(0.0, 0.45, light)), gold * mix(vec3(0.76, 0.78, 0.84), vec3(1.0), m.a), smoothstep(0.38, 1.0, light)) * (0.55 + 0.80 * max(gold.r, 0.0));
	float hush = 0.34 * cover * wide.g * smoothstep(0.08, 0.20, wide.r) * smoothstep(0.55, 0.30, wide.r); // it takes the light from what lies under it, a little beyond its own edge too: so the edge stands off
	under = vec4(under.rgb * (1.0 - hush), 1.0 - (1.0 - under.a) * (1.0 - hush)); return vec4(c * a, a) + under * (1.0 - a);
}
// the place where the line of sight meets a ball so many kilometres high, in the wind
vec2 on_ball(vec3 eye, vec3 d, float along, float near2, float high) { return in_wind(on_map((eye + d * (along - sqrt(max(high * high - near2, 0.0))) - middle) / high)); }
