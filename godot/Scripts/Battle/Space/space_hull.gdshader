// A ship's hull in real light (checks L11 to L13): one low sun, its shadows, a weak sky, the light of fire nearby. The colour is the Ship
// Designer's vertex colour; on top of it the designer's rolled plates, wear, soot and rust (logic.js "THE STEEL"), which fade out as they get
// smaller than a pixel, so that nothing flickers. All the sunlight is worked out in one place, because the game's drawing mode adds separate
// lights onto the finished picture.
shader_type spatial;
render_mode cull_disabled, ambient_light_disabled, specular_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform sampler2D steel : repeat_enable, filter_linear_mipmap; // SpaceLook.Noise: cloud, fine, grain, scratches
uniform float sun_strength = 5.0;       // every class has its own (check L11)
uniform vec3 sky_light = vec3(0.10, 0.135, 0.15);
uniform vec3 gas_light = vec3(0.07, 0.17, 0.145);
uniform vec4 paint = vec4(0.62, 0.7, 0.3, 0.0); // the builder's word: light castings, painted parts, bare chips, rust
uniform vec4 dark_from[8];              // places that see no sky, in units: a hangar, the gap between two shells. w = how dark
uniform vec4 dark_to[8];
uniform int dark_n = 0;
uniform vec2 hot = vec2(1e5, 1e6);      // where the engine metal starts to colour and where it is hottest, along the ship (units, astern positive)
uniform vec3 engine_at = vec3(0.0, 0.0, 1e5); // the middle of the engines' fire, just behind the stern (units, in the ship); its light runs along the hull and picks out every rib (checks L14, L15)
uniform vec3 engine_light = vec3(0.0);
uniform float engine_reach = 18.0;
uniform float graze = 0.6;                // how much of the sun plates keep that it only grazes: little on the Mandate's stepped roof
uniform float lamp_part = 1.0;            // how much of the light of fire nearby this side's hulls take
uniform float engines_on = 1.0;
uniform vec3 fog_colour = vec3(0.02, 0.05, 0.043);
uniform float fog_far = 0.0018;         // per unit of distance beyond fog_from
uniform float fog_from = 160.0;
#ifdef WAR
uniform vec4 scars[16];                 // where shells tore it open (units, in the ship) and how wide
uniform float scar_heat[16];            // 1 fresh, 0 cold and black
uniform int scar_n = 0;
uniform vec4 ripples[4];                // a shield that is hit: where, and how far the ripple has run (units)
uniform float ripple_far = 3.0;         // the light of a shell on the shield stays this close to the spot, a quarter of the ship, and falls off from there (units)
uniform vec2 ripple_how[4];             // how strong; 1 = it crackles (a pulse gun)
uniform float flicker = 0.0;            // the shield fails: the whole ship lights up pale for a blink
uniform float there = 1.0;              // 0 to 1: it fades into sight
uniform float through = 1e6;            // out of the Deep: what lies behind this place along the ship (units) is not through the ring yet
uniform float past = -1e6;             // into the Deep: what lies ahead of this place along the ship is through the ring already
uniform float pale = 0.0;               // and how pale it still is
uniform float burnt = 0.0;              // a wreck is black
uniform float picked = 0.0;             // the pointer rests on it: it tints in its side's colour (check O5)
#include "res://Scripts/Battle/Space/space_guns.gdshaderinc"
#endif
#ifdef WRECK
uniform float cut = 0.0;                // the hull is broken here (units along the ship)
uniform float half_side = 1.0;          // +1 keeps the stern, -1 the bow
uniform float glow_edge = 1.0;          // the torn edge still glows
#endif

varying vec3 v_p;
varying vec3 v_n;
varying vec3 v_albedo;
varying vec3 v_sky;
varying float v_metal;
varying float v_rough;
varying float v_fog;
varying float v_shade;
varying vec3 v_there; // sun and sky on this spot, for the lamps to be added to, and the same after the tone curve
varying vec3 v_toned;

float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

// Plates are full of small things that shade one another when the sun only grazes them.
float grazed(float nl) { return nl * mix(graze, 1.0, smoothstep(0.25, 0.70, nl)); }

void vertex() {
	v_p = VERTEX / UNIT;
	v_n = NORMAL;
#ifdef WAR
	swing(VERTEX, NORMAL, COLOR.a);
#endif
}

void fragment() {
	vec3 p = v_p, n = normalize(v_n);
#ifdef WAR
	if (there < 1.0 && bayer4(FRAGCOORD.xy) >= there || p.z > through || p.z < past) discard;
#endif
#ifdef WRECK
	float edge = (p.z - cut - (texture(steel, p.xy * 0.13).r - 0.5) * 2.4 - (texture(steel, p.xy * 0.6).g - 0.5) * 0.5) * half_side;
	if (edge < 0.0) discard;
#endif
	// flat coordinates on the plate: along the ship, and up or across it
	vec2 q = abs(n.z) > 0.75 ? p.xy : vec2(p.z, dot(p, normalize(cross(n, vec3(0.0, 0.0, 1.0)) + 1e-5)));
	float px = max(length(dFdx(q)), length(dFdy(q)));
	float inside = 0.0;
	for (int i = 0; i < dark_n; i++) {
		vec3 a = smoothstep(dark_from[i].xyz - 0.05, dark_from[i].xyz + 0.05, p) * (1.0 - smoothstep(dark_to[i].xyz - 0.05, dark_to[i].xyz + 0.05, p));
		inside = max(inside, a.x * a.y * a.z * dark_from[i].w);
	}
	vec4 A = texture(steel, q / 6.3 + 0.13), B = texture(steel, q / 1.7 + 0.37), C = texture(steel, q / vec2(2.9, 0.62));
	// rows of rolled plate laid like brick, some cut in two
	float row = floor(q.y / 0.43), qx = q.x + 7.3 * h1(vec2(row, 3.0)), cw = 0.95 + 0.5 * h1(vec2(row, 9.0)), col = floor(qx / cw);
	vec2 f = vec2(fract(qx / cw) * cw, fract(q.y / 0.43) * 0.43);
	float id = h1(vec2(col, row)), sd = min(min(f.x, cw - f.x), min(f.y, 0.43 - f.y));
	if (id > 0.45) { float s = cw * (0.35 + 0.3 * h1(vec2(row, col))); sd = min(sd, abs(f.x - s)); if (f.x > s) id = h1(vec2(id * 91.0, col)); }
	float seam = (1.0 - smoothstep(0.003, 0.003 + max(px, 0.002), sd)) * clamp(0.009 / px, 0.0, 1.0) * (1.0 - inside);
	float plain = clamp(1.4 - px * 7.0, 0.35, 1.0); // from far away the plates calm down (check L13)

	vec3 c = COLOR.rgb;
	float top = max(c.r, max(c.g, c.b)), grey = (top - min(c.r, min(c.g, c.b))) / max(top, 0.001);
	float pt = smoothstep(0.3, 0.46, grey) * smoothstep(0.03, 0.07, top);        // painted
	float ca = smoothstep(0.2, 0.27, top) * (1.0 - smoothstep(0.2, 0.36, grey)); // light castings
	float keep = 1.0 - 0.55 * pt - 0.45 * ca;
	c *= 1.0 + keep * plain * (0.24 * (1.0 - ca) * (id - 0.5) + 0.26 * (A.r - 0.5) + 0.18 * (B.r - 0.5));
	c *= 1.0 - 0.07 * plain * smoothstep(0.45, 0.95, C.b);
	c *= 1.0 - 0.34 * seam * (1.0 - 0.6 * pt) * (1.0 - ca);
	float scratch = max(B.a * 0.9, C.a) * smoothstep(0.45, 0.75, A.r) * (1.0 - inside) * plain;
	c = mix(c, max(c * 1.7, vec3(0.17, 0.18, 0.195)), 0.22 * scratch * step(0.0008, top));
	if (paint.w > 0.0) { // years: rust runs down from the joints, dust lies in the lee
		vec4 R1 = texture(steel, q / vec2(1.3, 5.5) + 0.23), R2 = texture(steel, q / 3.1 + 0.71);
		float ru = smoothstep(0.5, 0.78, 0.55 * R1.g + 0.5 * R2.r + 0.12 * (1.0 - smoothstep(0.0, 0.08, sd))) * (1.0 - 0.8 * inside);
		c = mix(c, vec3(0.085, 0.042, 0.022) * (0.7 + 0.8 * B.r), clamp(paint.w * ru, 0.0, 0.9) * step(0.004, top));
	}
	float heat = smoothstep(hot.x, hot.y, p.z + 0.16 * (B.r - 0.5));
	c *= mix(vec3(1.0), mix(vec3(1.2, 1.05, 0.84), vec3(0.84, 0.93, 1.16), smoothstep(0.5, 0.95, heat)), smoothstep(0.05, 0.45, heat));
	c *= mix(1.0, paint.x, ca) * mix(1.0, paint.y, pt);
	vec3 shine = vec3(0.0);
#ifdef WRECK
	c *= 0.35 + 0.65 * smoothstep(0.0, 3.5, edge); // burnt black towards the break
	vec3 embers = texture(steel, p.xy * 0.21 + p.z * 0.17).rgb; // the torn edge: black and burnt, glowing only here and there
	shine = vec3(6.0, 4.1, 1.9) * glow_edge * (1.0 - smoothstep(0.0, 0.10 + 0.22 * embers.g, edge)) * smoothstep(0.42, 0.66, embers.r); c *= mix(0.12, 1.0, smoothstep(0.1, 1.5 + embers.b, edge));
#endif
#ifdef WAR
	c *= 1.0 - 0.72 * burnt;
	for (int i = 0; i < scar_n; i++) { // a torn hole, black, with an edge that glows until it is cold, and soot around it
		float d = length(p - scars[i].xyz) / scars[i].w; if (d > 1.6) continue; d += (A.r - 0.5) * 0.55 + (B.g - 0.5) * 0.35;
		c *= mix(0.05, 1.0, smoothstep(0.30, 1.05, d)); float hole = smoothstep(0.50, 0.30, d);
		float cracks = smoothstep(0.10, 0.02, abs(B.r - 0.5)) * smoothstep(0.75, 0.35, d), rim = smoothstep(0.14, 0.0, abs(d - 0.44)); // hot edges and cracks, a dark hole
		shine += (vec3(3.4, 2.6, 1.35) * rim * smoothstep(0.35, 0.75, B.g) + vec3(3.2, 2.3, 1.1) * cracks + vec3(0.30, 0.19, 0.08) * hole) * scar_heat[i] * scar_heat[i];
	}
	for (int i = 0; i < 4; i++) { // the shield: a pale ring that runs over the hull from where the shell broke
		if (ripple_how[i].x <= 0.0) continue; float off = length(p - ripples[i].xyz), d = off - ripples[i].w, near = mix(1.0 - 0.35 * min(off / ripple_far, 1.0) - 0.65 * smoothstep(ripple_far * 0.8, ripple_far * 1.7, off), 1.0, ripple_how[i].y), w = 0.35 + ripples[i].w * 0.16, ring = exp(-d * d / (w * w)), veil = smoothstep(w, -w, d) * 0.06;
		vec4 V = texture(steel, q / 5.3 + ripples[i].w * 0.021); float arc = 1.0 - smoothstep(0.0, 0.035, abs(V.r - 0.5)); // for a pulse gun: thin arcs that jump about
		shine += vec3(0.62, 0.90, 1.12) * near * ripple_how[i].x * mix(ring * (0.6 + 0.8 * B.r) + veil, ring * 0.10 + arc * 2.2 * smoothstep(w, -w, d - w), ripple_how[i].y);
	}
	shine += vec3(0.60, 0.86, 1.08) * flicker * (0.55 + 0.9 * B.r);
	shine += grey_as * picked * (0.10 + 0.16 * max(n.y, 0.0));
	c = mix(c, vec3(0.62, 0.72, 0.80), 0.85 * pale); shine += vec3(0.62, 0.86, 1.10) * (0.55 * pale + 3.0 * (exp((p.z - through) * 1.6) + exp((past - p.z) * 1.6))) * (0.7 + 0.5 * B.r);
#endif
#if defined(WAR) || defined(WRECK)
	EMISSION = given(shine);
#endif
	v_albedo = c;
	v_rough = clamp(0.55 + 0.2 * (A.r - 0.5) + 0.2 * (id - 0.5) * plain + 0.25 * seam - 0.1 * scratch, 0.3, 0.95);
	v_metal = mix(mix(0.42, 0.04, pt), 0.06, ca);
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_shade = shade_at((MODEL_MATRIX * vec4(v_p * UNIT, 1.0)).xyz / UNIT); // a ship in the shadow of a rock goes dark
	v_sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) * (1.0 - 0.85 * inside);
	vec3 to = engine_at - p; float far = length(to);
	v_sky += engine_light * (engines_on * pow(clamp(1.0 - far / engine_reach, 0.0, 1.0), 1.7) * max(dot(n, to / far), 0.0) * (1.0 - 0.7 * inside) * (1.0 - smoothstep(0.1, 0.8, n.y))); // the roof hardly sees it
	v_there = v_albedo * (1.0 - v_metal) * (sun_colour * sun_strength * grazed(max(dot(wn, sun_dir), 0.0)) * v_shade + v_sky) + 0.004; v_toned = tone(v_there);
	v_fog = clamp((length(VERTEX) / UNIT - fog_from) * fog_far, 0.0, 0.42);
	ALBEDO = vec3(1.0);
}

void light() {
	float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	vec3 matt = v_albedo * (1.0 - v_metal);
	if (LIGHT_IS_DIRECTIONAL) {
		vec3 h = normalize(LIGHT + VIEW);
		float nh = clamp(dot(NORMAL, h), 0.0, 1.0), nv = max(dot(NORMAL, VIEW), 0.05), a = v_rough * v_rough, a2 = a * a;
		float dn = nh * nh * (a2 - 1.0) + 1.0, k = 0.5 * a;
		float ggx = a2 / (dn * dn) * 0.25 / ((nl * (1.0 - k) + k) * (nv * (1.0 - k) + k));
		vec3 f0 = mix(vec3(0.04), v_albedo, v_metal);
		vec3 sun = sun_colour * sun_strength * grazed(nl) * ATTENUATION * v_shade;
		vec3 c = matt * (sun + v_sky) + min(f0 * ggx * sun * 0.55, vec3(4.0)) + f0 * v_sky * 0.5;
		DIFFUSE_LIGHT += stored(mix(c, fog_colour, v_fog));
	} else {
		DIFFUSE_LIGHT += stored_on_toned((matt + 0.02) * mix(vec3(dot(LIGHT_COLOR, vec3(0.3, 0.6, 0.1))), LIGHT_COLOR, 0.8) * (lamp_part * lamp_falls(ATTENUATION) * (nl * 0.95 + 0.05) / PI), v_there, v_toned);
	}
}
