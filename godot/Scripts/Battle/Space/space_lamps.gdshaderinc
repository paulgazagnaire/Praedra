// A living ship lights itself (order 139): rows of windows, floodlights on its own plates, the light in its hangars. The Hand's are cold and stand in straight rows, like an office at night;
// the Collective's are warm and patched, no two decks alike. They shine as strongly by night as by day, and give way where the plate itself is bright: so nobody has to say which place is dark.
// They go out with the ship: section by section (lamps), deck by deck (hull_left), round every hole a shell tore. A wreck has none of this.
uniform float lamps[8];                 // how bright the lamps of each eighth of the ship are, from bow to stern (the same as in space_lit)
uniform float lamps_half = 1.0;         // half its length (units)
uniform float windows = 0.0;            // 0 none (small ships, fighters), 1 the Hand's, 2 the Collective's
uniform vec3 asleep = vec3(1.0, 1.0, 0.0); // whole pieces of a hull without a window: how long and how high one is (units) and how many of 1 are dark
uniform vec2 outer = vec2(1000.0, 1.0);  // from how far off the middle (units) a hull has fewer windows, and how many of 1 it keeps there
uniform vec3 blind_from[4];             // where nobody lives: rock, armour walls, engines (units, in the ship), from the lowest corner of a box
uniform vec3 blind_to[4];               // to its highest
uniform int blind_n = 0;
uniform vec4 drive_at[6];               // its engines, where the flame begins, and how wide they are: no window in a bell, nor on it
uniform int drive_n = 0;
uniform bool intact = false;            // a window is lit or dark as a whole
uniform bool same_lights = false;       // but the lights stay the ones it had, also from far away: for the two ships Paul approved with theirs
uniform bool runs_on = false;           // on a round hull the rows run on from facet to facet, or every facet cuts its windows to scraps
uniform float hull_left = 1.0;          // the share of the decks that still have light
uniform vec4 flood_at[4];               // where a floodlight hangs over the plates (units, in the ship) and how far it reaches
uniform int flood_n = 0;
uniform vec4 door_at[6];                // the mouths of its hangars and how far their light reaches
uniform int door_n = 0;
uniform vec3 lamp_white = vec3(1.0);    // the colour of its floodlights and hangars

float lamps_at(float z) { return lamps[clamp(int((z / lamps_half * 0.5 + 0.5) * 8.0), 0, 7)]; }
float lh(vec2 p) { vec3 a = fract(p.xyx * 0.1031); a += dot(a, a.yzx + 33.33); return fract((a.x + a.y) * a.z); }

// Windows of one size. q: units on the plate, along the ship and up; s: how many times life; px: a pixel; face: which way the plate looks; much: how many of them this plate has.
vec3 panes(vec2 q, float s, float px, float face, float much) {
	bool ours = windows < 1.5; vec2 cell = (ours ? vec2(0.20, 0.17) : vec2(0.23, 0.19)) * s, g = q / cell; float side = face * 7.0 + s, slid = 0.0;
	if (!ours) { float block = floor(g.x / 9.0); slid = 3.0 * lh(vec2(block, side)); g.y += slid; side += block; } // every stretch of a Collective ship was built by somebody else
	float row = floor(g.y), run = floor((g.x + 23.0 * lh(vec2(row, side))) / (ours ? 12.0 : 5.0)), who = lh(vec2(run + side, row)); if (who > much) return vec3(0.0); // most of the plate is dark: nothing more to work out there
	if (intact && who > much * smoothstep(0.32, 0.60, textureLod(steel, (floor(g) + 0.5 - vec2(0.0, slid)) * cell / 6.3 + 0.13, same_lights ? log2(max(px * float(textureSize(steel, 0).x) / 6.3, 1.0)) : 0.0).g)) return vec3(0.0); // where the plate is dull nobody has a light: asked once for each window, at its middle. Asked at every pixel, the noise tore the windows to scraps
	float one = lh(vec2(floor(g.x) + side, row + 5.0)), lit = step(one, ours ? 0.93 : 0.62) * step(fract(who * 371.3), hull_left);
	vec2 at = abs(fract(g) - 0.5) * cell, half_of = max(ours ? vec2(0.060, 0.022) : vec2(0.040, 0.030), vec2(px * mix(0.55, 0.75, clamp(px * 8.0 - 0.3, 0.0, 1.0)))), e = 1.0 - smoothstep(half_of - px * 0.5, half_of + px * 0.5, at);
	float hue = fract(who * 97.7); vec3 light = ours ? mix(vec3(0.72, 0.90, 1.12), vec3(0.95, 1.0, 1.05), hue) : hue < 0.6 ? vec3(1.12, 0.84, 0.50) : hue < 0.85 ? vec3(1.05, 0.95, 0.72) : vec3(0.70, 0.92, 0.80); // there one lamp in seven is an old green tube
	return light * (lit * e.x * e.y * (0.7 + 0.5 * fract(one * 53.1)));
}
// 0 where nobody lives.
float lived_in(vec3 p) {
	for (int i = 0; i < drive_n; i++) { vec3 o = p - drive_at[i].xyz; if (o.z > -1.6 * drive_at[i].w && length(o.xy) < 1.25 * drive_at[i].w) return 0.0; } // the stern is +z
	for (int i = 0; i < blind_n; i++) if (all(greaterThan(p, blind_from[i])) && all(lessThan(p, blind_to[i]))) return 0.0; return 1.0;
}
// From far away a window would be smaller than a pixel and flicker: there are fewer and larger ones then, two sizes at a time that fade into one another.
vec3 windows_on(vec2 q, float px, float face, float much) {
	if (asleep.z > 0.0 && lh(floor(q / asleep.xy + 0.37) + face) < asleep.z) return vec3(0.0);
	float l = log2(max(px / 0.045, 1.0)), a = floor(l), b = smoothstep(0.35, 0.65, l - a); vec3 c = b < 1.0 ? panes(q, exp2(a), px, face, much) * (1.0 - b) : vec3(0.0); return b > 0.0 ? c + panes(q, exp2(a + 1.0), px, face, much) * b : c;
}
// What its own floodlights throw onto a plate, and what falls out of its hangars. inside: how deep in a hangar this place lies.
vec3 floods_on(vec3 p, vec3 n, float inside) {
	float l = 0.0;
	for (int i = 0; i < flood_n; i++) { vec3 to = flood_at[i].xyz - p; float d = length(to), s = 1.0 - d / flood_at[i].w; if (s > 0.0) l += s * s * max(dot(n, to / d), 0.0) * lamps_at(flood_at[i].z); }
	for (int i = 0; i < door_n; i++) { vec3 to = door_at[i].xyz - p; float d = length(to), s = 1.0 - d / door_at[i].w; if (s > 0.0) l += s * s * (0.25 + 0.75 * max(dot(n, to / max(d, 0.01)), 0.0)) * mix(0.5, 1.6, inside) * lamps_at(door_at[i].z); }
	return lamp_white * l;
}
