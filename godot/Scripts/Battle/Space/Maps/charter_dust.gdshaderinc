// Charter's dust: sheets of gold and light brown dust between the ships and the city, one above the other at five heights, so that they slide over one another when the view moves: two low over the roofs, under the ring (charter_world), three over the ring (charter_dust). Layers BETWEEN, never a lid (Paul, 2026-12-26: "I still want the planet to be visible"; "multiple layers, not just a few clouds"). How they lie is painted by CharterDust.Sheet. Needs: grain, drift. Kilometres in here.
const vec2 WIND = vec2(0.945, -0.327), ACROSS = vec2(0.327, 0.945); // x east, y south: they are all drawn out along one wind
const vec3 SHADE = vec3(0.020, 0.014, 0.011); // the side away from the sun; body and lit side are each layer's own, darker and duller the deeper it lies, so that one is told from the next: dusty, never orange, that is the enemy
const float DUST_REACH = 90.0, AHEAD = 5.0, SPAN = 32.0;   // CharterDust.Reach, Ahead, Ahead + Behind
uniform sampler2D sheet_a : repeat_disable, filter_linear_mipmap;
uniform sampler2D sheet_b : repeat_disable, filter_linear_mipmap;
uniform sampler2D sheet_c : repeat_disable, filter_linear_mipmap;
uniform float much = 1.0;        // how thick they are

vec2 in_wind(vec2 p) { return vec2(dot(p, WIND) + drift * 0.004, dot(p, ACROSS)); }
const vec2 TO_SUN = vec2(-0.483, -0.875); // the way to the sun, in the wind
// One layer laid over what is there. q: the place, in the wind; size: how large its picture is laid out (1: as painted); turn: it runs a little askew to the next; cover: how thick; hides: 1 where it is so thick that nothing shows through;
// body, gold: its own colour in the shade and in the light; near: 0 deep down, soft and dull, 1 close under the ships, sharp and lit
vec4 lay(vec4 under, sampler2D map, vec2 q, float size, float turn, float cover, float hides, vec3 body, vec3 gold, float near) {
	q = vec2(q.x - turn * q.y, q.y + turn * q.x) / size; vec2 at = q / DUST_REACH * 0.5 + 0.5; vec4 m = texture(map, at), cast = textureLod(map, at + TO_SUN * 2.6 / (size * DUST_REACH) * 0.5, 4.0);
	float torn = texture(grain, q * vec2(0.020, 0.044)).r, shred = texture(grain, q * vec2(0.055, 0.150) + torn * 0.15).r, fine_ = texture(grain, q * vec2(0.085, 0.170) + torn * 0.20).g, rag = 3.6 * (torn - 0.5) + mix(1.2, 2.4, near) * (shred - 0.5);
	float back = m.r * SPAN - AHEAD + rag + mix(0.2, 0.9, near) * (fine_ - 0.5), left = m.a * SPAN - AHEAD - 0.7 * rag + 1.5 * (fine_ - 0.5), in_ = smoothstep(-0.30, mix(2.6, 0.9, near), back), out_ = smoothstep(-0.30, mix(5.0, 4.0, near), left);
	float rim = exp(-pow((back - 0.7) / (0.5 + 2.4 * torn), 2.0)) * (0.35 + 0.65 * smoothstep(0.30, 0.65, 0.5 * torn + 0.5 * shred)); // the lit edge is broad here and gone there: a line all along it would be a coast on a chart
	float a = min(cover * much * m.g * in_ * out_ * (0.42 + 0.58 * exp(-max(back, 0.0) / 4.5)) * (0.82 + 0.36 * fine_), 0.94); a = max(a, 0.97 * hides * in_ * smoothstep(-0.30, 1.40, left) * smoothstep(0.0, 0.06, m.g));
	float light = clamp(0.30 + 1.0 * (m.b - 0.5) + mix(0.25, 0.70, near) * rim + 0.35 * (fine_ - 0.5) + hides * 0.30 * exp(-pow((left - 0.8) / 1.1, 2.0)), 0.0, 1.0);
	vec3 c = mix(mix(SHADE, body, smoothstep(0.0, 0.40, light)), gold, smoothstep(0.30, 0.95, light));
	float hush = 0.55 * min(cover, 1.0) * smoothstep(0.02, 0.30, cast.g) * smoothstep(0.08, 0.20, cast.r) * smoothstep(0.08, 0.20, cast.a); // its shadow on what lies under it, away from the sun
	under = vec4(under.rgb * (1.0 - hush), 1.0 - (1.0 - under.a) * (1.0 - hush)); return vec4(c * a, a) + under * (1.0 - a);
}
// the place where the line of sight meets a ball so many kilometres high, in the wind
vec2 on_ball(vec3 eye, vec3 d, float along, float near2, float high) { return in_wind(on_map((eye + d * (along - sqrt(max(high * high - near2, 0.0))) - middle) / high)); }
