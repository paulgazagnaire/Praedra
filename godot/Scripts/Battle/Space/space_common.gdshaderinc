// The new space battle (screens only): what every material of the scene shares. Numbers come from the target pictures' own drawing code
// (specs/space-combat/tactical/first-scene-source/scene.js); lengths there are in units of 45 m, so the shaders count in those units too.
const float UNIT = 45.0;      // metres
const float WHITE2 = 18.2;    // white point squared of the picture's tone curve (SpaceLook.White, the environment's)

uniform vec3 sun_dir = vec3(-0.576, 0.342, -0.742);          // towards the sun, world space (SpaceLook.Sun)
uniform vec3 sun_colour = vec3(1.0, 0.965, 0.90);
uniform float gas_y = -3.3333;                               // the height of the gas sheet, units: 150 m below the ships (check L3)
uniform vec3 sky_light = vec3(0.08, 0.108, 0.12);            // the weak light on what the sun does not reach: from the open sky above
uniform vec3 gas_light = vec3(0.056, 0.136, 0.116);          // and from the gas below
uniform vec3 gas_deep = vec3(0.0050, 0.0148, 0.0140);        // the colour of this star system, linear: deep, middle, bright (check L2)
uniform vec3 gas_mid = vec3(0.0170, 0.0440, 0.0375);
uniform vec3 gas_hi = vec3(0.080, 0.142, 0.108);
uniform float exposure = 0.94;                               // of the picture; the environment applies the same one

vec3 to_srgb(vec3 c) { c = clamp(c, 0.0, 1.0); return mix(c * 12.92, 1.055 * pow(max(c, vec3(1e-6)), vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c)); }
vec3 to_linear(vec3 c) { return mix(c / 12.92, pow((max(c, vec3(0.0)) + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
// the picture's tone curve (Reinhard with a white point, what the environment is set to) and its inverse
vec3 tone(vec3 c) { c *= exposure; return c * (1.0 + c / WHITE2) / (1.0 + c); }
vec3 untone(vec3 y) { y = clamp(y, 0.0, 0.985); vec3 b = 1.0 - y; return (sqrt(b * b + 4.0 * y / WHITE2) - b) * WHITE2 * 0.5 / exposure; }

// Mobile keeps the picture's light in a store that ends at 2 and has only 1,023 even steps: fire would turn grey and the dark gas would lose its
// colour. So there (and in Forward+) the tone curve is worked out here, and the store holds the finished picture's light times this. SpaceScene sets the
// environment to match: no curve, half the brightness.
const float STORE = 2.0;
// The order view (check O3): the picture turns grey while the battle stands still. It is worked out where the light is, because the light of a picture is added up in pieces and a sum of greys is grey. Yours are blue, enemies orange (grey_as);
// lines and names keep their colour (KEEPS_COLOUR).
global uniform float space_grey;
global uniform float space_grey_place; // the same for everything that is not a ship: until the battle starts for the first time the place keeps most of its colours
uniform float of_ship = 0.0;
uniform vec3 grey_as = vec3(0.70, 0.74, 0.78);
uniform float stands_lit = 0.0; // a hull is lighter while the battle stands still (order 180): one finds one's ships by themselves and not by the rings round them. 1 = a dark plate twice as light; what is light already hardly changes, so no enemy turns from orange to cream. It comes and goes with the grey
float stands(float how) { return how * (1.0 + stands_lit) / (1.0 + stands_lit * how); }
vec3 grey_on(vec3 c, vec3 there) { // c is added to what is there already: only the step from the one to the other counts. Each lamp lifted by itself, as if it fell on a black plate, makes a burning ship glare as soon as the battle stands
#ifdef KEEPS_COLOUR
	return c;
#else
	float under = dot(there, vec3(0.30, 0.55, 0.15));
	return mix(c, (stands(under + dot(c, vec3(0.30, 0.55, 0.15))) - stands(under)) * grey_as, mix(space_grey_place, space_grey, of_ship));
#endif
}
vec3 grey(vec3 c) { return grey_on(c, vec3(0.0)); }
vec3 stored(vec3 c) { // what light() adds up
#ifdef BEHIND // drawn into the small picture of what is behind the battle (SpaceBehind): the light as it is; curve, grey and dots come when that is laid under the ships
	return c;
#elif CURRENT_RENDERER == RENDERER_COMPATIBILITY
	return grey(c);
#else
	return grey(tone(c)) * STORE;
#endif
}

// Compatibility takes the colour of an unlit surface and its own glow as a picture's colour and turns it into light with a curve of
// its own (scene.glsl, srgb_to_linear). This is that curve backwards, so that what goes in as light comes out as the same light.
vec3 given(vec3 c) {
#ifdef BEHIND
	return c;
#elif CURRENT_RENDERER == RENDERER_COMPATIBILITY
	c = max(c, vec3(0.0));
	c = grey(c); vec3 x = pow(c + 1e-7, vec3(0.42));
	for (int i = 0; i < 2; i++) x -= (x * (x * (x * 0.305306011 + 0.682171111) + 0.012522878) - c) / (x * (x * 0.915918033 + 1.364342222) + 0.012522878);
	return max(x, vec3(0.0));
#else
	return stored(c);
#endif
}

// The dots of the gas and the far distance (check L10), the same pattern as on the map: a fixed 8 by 8 pattern locked to the screen
// picks between two steps of brightness. The hue stays.
float bayer2(vec2 a) { a = floor(a); return fract(a.x / 2.0 + a.y * a.y * 0.75); }
float bayer4(vec2 a) { return bayer2(0.5 * a) * 0.25 + bayer2(a); }
float bayer8(vec2 a) { return bayer4(0.5 * a) * 0.25 + bayer2(a); }
uniform float dark_steps = 1.0; // over 1: so many steps for one in its darkest fifth. In the wide shadow of a planet everything lies between two steps, and the pattern would be louder there than what it draws
vec3 dots_toned(vec3 c, vec2 px, float size, float levels) {
	vec3 r1 = sqrt(tone(c)), r2 = sqrt(r1); // the way to the picture's colours and back without a pow: half the screen is gas. Less than one step of 255 off
	vec3 v = max(0.662002687 * r1 + 0.684122060 * r2 - 0.323583601 * sqrt(r2) - 0.0225411470 * r1 * r1, vec3(0.0));
	float l = max(dot(v, vec3(0.30, 0.55, 0.15)), 1e-4);
	float fine = l * levels < 3.0 ? levels * dark_steps : levels, q = floor(l * fine + bayer8(floor(px / size)) + 1.0 / 128.0) / fine;
	v = mix(vec3(l), v, 0.25 + 0.75 * smoothstep(0.05, 0.3, l * levels)); // nearly black: one dot in 64 is lit, and in its full hue it blinked up bright blue (P11)
	v *= q / l;
	return v * (v * (v * 0.305306011 + 0.682171111) + 0.012522878);
}
vec3 dots(vec3 c, vec2 px, float size, float levels) { return untone(dots_toned(c, px, size, levels)); }
vec3 dots_stored(vec3 c, vec2 px, float size, float levels) { // the same, ready for light()
#ifdef BEHIND
	return c;
#elif CURRENT_RENDERER == RENDERER_COMPATIBILITY
	return grey(dots(c, px, size, levels));
#else
	return grey(dots_toned(c, px, size, levels)) * STORE;
#endif
}

// Light is added onto the finished picture, after the tone curve (in Compatibility even after the picture's own curve). Light that should be
// added is turned here into what has to be added there to get the same result. stored_on: for light(). given_on: for unlit surfaces.
vec3 stored_on_toned(vec3 c, vec3 b, vec3 toned) { // b: the light that is there already, and tone(b)
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	return grey(untone(to_linear(to_srgb(tone(b + c)) - to_srgb(toned))));
#else
	return grey_on(tone(b + c) - toned, toned) * STORE;
#endif
}
vec3 stored_on(vec3 c, vec3 b) { return stored_on_toned(c, b, tone(b)); }
vec3 given_on(vec3 c, float over) { // over a dark place, over: how much of it still shows
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	return given(stored_on(c, vec3(0.022) * over)); // grey twice is grey once
#else
	return stored_on(c, vec3(0.022) * over);
#endif
}

// Fire near a hull or a rock. The lamps are set so that the engine only tells how far away they are (SpaceScene.Lamp, no attenuation of its own); the light then
// falls off as the light on the gas does (space_field.gdshader), to nothing at the lamp's reach: a rock beside dark gas stays dark.
float lamp_falls(float given_attenuation) {
	float near = 1.0 - sqrt(sqrt(max(1.0 - sqrt(clamp(given_attenuation, 0.0, 1.0)), 0.0))), root = sqrt(near);
	return near * near * root; // near to the power of 2.5, without a pow for every lamp
}
float lamp_beside(float given_attenuation) { float falls = lamp_falls(given_attenuation); return falls * falls; } // on stone (lamp_joins)
// The light of fire on stone and steel is cream: with less blue a grey rock turns mustard yellow. Orange is the enemy's colour. Blue light (engines, guns) stays as it is.
vec3 fire_on_stone(vec3 l) { return vec3(l.r, max(l.gb, l.r * vec2(0.88, 0.59))); }
// The same for the engine's lamps, which are a pale yellow (SpaceScene.FireLit).
vec3 lamp_on_stone(vec3 l) { return l.r > l.b ? vec3(l.r, min(l.g, l.r * 0.88), max(l.b, l.r * 0.59)) : l; }
// On stone the lamp counts only close by, and what is lit already takes little more: a lamp for every hit, up to eight of them, all reaching over the whole rock and
// all added up, made it flash white from edge to edge, brighter than the ships that fought beside it. there: what light() has gathered so far (DIFFUSE_LIGHT).
vec3 lamp_joins(vec3 light, vec3 there) { return light * clamp(1.0 - 1.3 * dot(there, vec3(0.3, 0.6, 0.1)), 0.0, 1.0); }
// And on a hull. Pale yellow light on dark grey steel is OLIVE, and a dozen hits painted a whole giant with it from end to end. Steel therefore gets a warm white that
// is redder than it is green (red as strong as green, with less blue, IS olive), and what comes further along the hull is a plain grey light, and little of it.
// Blue light (engines, guns) stays as it is.
vec3 lamp_on_steel(vec3 l, float falls) {
	float plain = dot(l, vec3(0.3, 0.6, 0.1));
	return l.r <= l.b ? mix(vec3(plain), l, 0.8) : plain * mix(vec3(0.55), vec3(1.09, 0.98, 0.82), smoothstep(0.02, 0.35, falls));
}
// A stone right beside a fire: its light goes to white and comes to an end there, as on a photograph. Red and green alone at their end, and blue not, make a yellow cheese of it.
vec3 burnt_out(vec3 c) { float m = max(c.r, max(c.g, c.b)); return mix(c, vec3(m), 0.45 * smoothstep(0.05, 0.6, m)) / (1.0 + 1.6 * m); }
// The gas lies flat and far fire only grazes it; a wall that stands up takes the same light full in the face.
vec3 fire_on_wall(vec3 l) { l = fire_on_stone(l); return l * mix(3.6, 1.0, smoothstep(0.0, 0.7, l.r)); }
// How much of it a stone takes, already burnt out: with all of it a rock beside a fire was pale and flat all over, its sunny and its dark side gone, and the lightest thing in the picture. Blue light (engines) stays as it is.
vec3 fire_beside(vec3 c) { return c * mix(1.0, 0.45, smoothstep(0.8, 1.3, c.r / max(c.b, 1e-4))); }
// The glow of something that a shell has struck, from 1 (just now) to 0 (cold): white, a little yellow, deep red, and out. Hardly any orange: that is the enemy's.
vec3 heat_ink(float hot) { float h = hot * hot; return vec3(0.95, 0.050, 0.014) * smoothstep(0.02, 0.45, hot) * (0.35 + hot) + vec3(3.4, 2.5, 1.15) * h * h + vec3(3.0, 3.1, 2.7) * h * h * h * h; }
// Where a spot of a mark lies as seen from in front of it: along the wall, not from above, else the pattern is pulled into strings on a steep one.
vec2 along_wall(vec3 d, vec3 face) { vec3 x = normalize(cross(face, abs(face.y) < 0.8 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0))); return vec2(dot(d, x), dot(d, cross(face, x))); }
