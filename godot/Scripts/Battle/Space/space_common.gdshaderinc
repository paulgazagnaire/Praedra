// The new space battle (screens only): what every material of the scene shares. Numbers come from the target pictures' own drawing code
// (specs/space-combat/tactical/first-scene-source/scene.js); lengths there are in units of 45 m, so the shaders count in those units too.
const float UNIT = 45.0;      // metres
const float GAS_Y = -3.3333;  // the gas sheet: 150 m below the ships (check L3)
const float WHITE2 = 18.2;    // white point squared of the picture's tone curve (SpaceLook.White, the environment's)

uniform vec3 sun_dir = vec3(-0.576, 0.342, -0.742);          // towards the sun, world space (SpaceLook.Sun)
uniform vec3 sun_colour = vec3(1.0, 0.965, 0.90);
uniform vec3 gas_deep = vec3(0.0050, 0.0148, 0.0140);        // the colour of this star system, linear: deep, middle, bright (check L2)
uniform vec3 gas_mid = vec3(0.0170, 0.0440, 0.0375);
uniform vec3 gas_hi = vec3(0.080, 0.142, 0.108);
uniform float exposure = 0.94;                               // of the picture; the environment applies the same one

vec3 to_srgb(vec3 c) { c = clamp(c, 0.0, 1.0); return mix(c * 12.92, 1.055 * pow(max(c, vec3(1e-6)), vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c)); }
vec3 to_linear(vec3 c) { return mix(c / 12.92, pow((max(c, vec3(0.0)) + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
// the picture's tone curve (Reinhard with a white point, what the environment is set to) and its inverse
vec3 tone(vec3 c) { c *= exposure; return c * (1.0 + c / WHITE2) / (1.0 + c); }
vec3 untone(vec3 y) { y = clamp(y, 0.0, 0.985); vec3 b = 1.0 - y; return (sqrt(b * b + 4.0 * y / WHITE2) - b) * WHITE2 * 0.5 / exposure; }

// The game's drawing mode takes the colour of an unlit surface and its own glow as a picture's colour and turns it into light with a curve of
// its own (scene.glsl, srgb_to_linear). This is that curve backwards, so that what goes in as light comes out as the same light.
vec3 given(vec3 c) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	c = max(c, vec3(0.0));
	vec3 x = pow(c + 1e-7, vec3(0.42));
	for (int i = 0; i < 2; i++) x -= (x * (x * (x * 0.305306011 + 0.682171111) + 0.012522878) - c) / (x * (x * 0.915918033 + 1.364342222) + 0.012522878);
	return max(x, vec3(0.0));
#else
	return c;
#endif
}

// The dots of the gas and the far distance (check L10), the same pattern as on the map: a fixed 8 by 8 pattern locked to the screen
// picks between two steps of brightness. The hue stays.
float bayer2(vec2 a) { a = floor(a); return fract(a.x / 2.0 + a.y * a.y * 0.75); }
float bayer4(vec2 a) { return bayer2(0.5 * a) * 0.25 + bayer2(a); }
float bayer8(vec2 a) { return bayer4(0.5 * a) * 0.25 + bayer2(a); }
vec3 dots(vec3 c, vec2 px, float size, float levels) {
	vec3 v = to_srgb(tone(c));
	float l = max(dot(v, vec3(0.30, 0.55, 0.15)), 1e-4);
	float q = floor(l * levels + bayer8(floor(px / size)) + 1.0 / 128.0) / levels;
	return untone(to_linear(v * (q / l)));
}

// Compatibility adds light onto the finished picture, after the tone curve; Mobile (the game's drawing mode) and Forward+ add it before.
// Light that should be added is turned here into what has to be added to the finished picture to get the same result over a dark place.
vec3 added(vec3 c, float over) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	vec3 b = vec3(0.022) * over;
	return untone(to_linear(to_srgb(tone(b + c)) - to_srgb(tone(b))));
#else
	return c;
#endif
}
