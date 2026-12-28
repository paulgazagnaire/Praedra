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
uniform vec3 fog_colour = vec3(0.02, 0.05, 0.043); // SpaceScene.Suit sets it for the place
uniform float fog_far = 0.0018;         // per unit of distance beyond fog_from
uniform float fog_from = 160.0;
// the hull's own relief (SpaceRelief): how high it is, how much sky a spot sees, and how high it rises in 24 directions around
uniform sampler2D ground : repeat_disable, filter_linear;
uniform sampler2DArray horizon : repeat_disable, filter_linear;
uniform vec4 relief_at = vec4(0.0);     // the corner of the map (x, z in metres) and one over its size; 0 = this hull has none
uniform float relief_step = 2.0;        // metres a spot of the map
uniform vec4 bars = vec4(0.0);          // two painted rings: where each has its middle along the ship, and half of their width (units); 0 = none
uniform float grown = 1.0;              // how many times life it is drawn: 1 for a ship, 5 to 13 for a fighter
uniform float clear = 0.0;               // how much further its light and its dark plates are pushed apart, around clear_at: small things need it to be seen
uniform float clear_at = 0.1;
uniform float edge_shine = 4.4;         // what the edge of a plate sees more of sky and engine light than the plate
uniform float from_ring = 0.0;          // in the wide shadow of a planet: so much more light from all round, off the ring that lies in the sun
#ifdef WAR
uniform vec4 scars[20];                 // where shells tore it open (units, in the ship) and how wide
uniform vec2 scar_heat[20];             // of a shell's mark: 1 fresh, 0 cold and black. Second number 1: no mark but a great wound (order 141), where a whole patch of plates is gone; below 0: a field of soot (Admiral 2026-12-26: between hurt and dying), and how black
uniform float inner = 0.0;              // how strongly it burns behind the torn plates, in the last quarter
uniform int scar_n = 0;
uniform vec4 ripples[4];                // a shield that is hit: where, and how far the ripple has run (units)
uniform float ripple_far = 3.0;         // the light of a shell on the shield stays this close to the spot, a quarter of the ship, and falls off from there (units)
uniform vec2 ripple_how[4];             // how strong; 1 = it crackles (a pulse gun)
uniform vec2 flicker = vec2(0.0);       // the shield fails: how bright, and how far it is with it (0 it is struck, 1 it is gone)
uniform vec4 fails;                     // where it was struck, and how far the tear has run (units)
uniform float there = 1.0;              // 0 to 1: it fades into sight
uniform float through = 1e6;            // out of the Deep: what lies behind this place along the ship (units) is not through the ring yet
uniform float past = -1e6;             // into the Deep: what lies ahead of this place along the ship is through the ring already
uniform float pale = 0.0;               // and how pale it still is
uniform float burnt = 0.0;              // a wreck is black
uniform vec4 coil = vec4(0.0);          // the ring of coils that makes a field nobody leaves: its middle and how wide it is (units); it lies round the ship's long axis, or flat (coil_flat)
uniform float coil_flat = 0.0;
uniform vec3 coil_glow = vec3(0.0);
uniform float picked = 0.0;             // the pointer rests on it: it tints in its side's colour (check O5)
#include "res://Scripts/Battle/Space/space_guns.gdshaderinc"
#ifndef WRECK
#define LAMPS
#include "res://Scripts/Battle/Space/space_lamps.gdshaderinc"
#endif
#endif
#if defined(WAR) || defined(WRECK)
uniform vec3 moon_ink = vec3(0.0);     // a weak light on the side the sun does not reach, most of it along the edges, and where it comes from (as on built things, space_built)
uniform vec3 moon_way = vec3(0.0, -1.0, 0.0);
#endif
#ifdef WRECK
uniform float cut = 0.0;                // the hull is broken here (units along the ship; cut_aside = 1: across it)
uniform float cut_aside = 0.0;
uniform float half_side = 1.0;          // +1 keeps the stern (starboard), -1 the bow (port)
uniform float glow_edge = 1.0;          // the torn edge still glows
uniform float cut_deep = 0.0;           // how deep the break is torn (units, SpaceStump.Deep): big hulls break in teeth, not in a wave; 0: a small ship
uniform float wreck_sky = 1.0;          // how much more of the light of sky and ground a cold wreck takes than its ship did
uniform float bare = 0.0;               // 1: the break is cold; where plates tore, their bare metal shows pale against the black inside
uniform float cold = 0.0;               // 1: nobody lives here any more: ash has greyed its paint and no edge of it is worn bright, so that no wreck is taken for a ship
uniform float frost = 0.0;              // 1: it has lain here for months; its own air froze on it, most of it round the break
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
varying vec3 v_edge;
varying flat float v_edged;
varying flat float v_slim; // 1 on a face without room for a window
varying flat vec3 v_sun; // where the sun stands, in the ship's own axes

vec4 quarter(float way) { return step(vec4(0.0, 6.0, 12.0, 18.0), vec4(way)) * step(vec4(way), vec4(5.5, 11.5, 17.5, 23.5)); } // which of the four numbers of a layer belongs to this direction
// How much sun and how much sky the hull's own relief leaves a spot (metres, in the ship).
vec2 relief(vec3 p, vec3 n) {
	if (relief_at.z <= 0.0) return vec2(1.0);
	float wall = 1.0 - smoothstep(0.3, 0.8, n.y); // a wall asks the ground in front of it
	vec2 uv = (p.xz + n.xz * wall * relief_step * 1.6 - relief_at.xy) * relief_at.zw; vec2 here = texture(ground, uv).rg;
	float up = p.y - here.r, under = smoothstep(1.5 / grown + relief_step, 5.0 / grown + 2.0 * relief_step, -up); // over the ground there; or below something
	float way = fract(atan(v_sun.z, v_sun.x) / 6.2831853) * 24.0, a = floor(way), b = mod(a + 1.0, 24.0);
	float rise = tan(mix(dot(texture(horizon, vec3(uv, mod(a, 6.0))), quarter(a)), dot(texture(horizon, vec3(uv, mod(b, 6.0))), quarter(b)), way - a) * 1.5707);
	float lift = max(up, 0.0) * wall * grown / 40.0, sun = v_sun.y / max(length(v_sun.xz), 0.01), soft = 0.05;
	return vec2(mix(1.0 - smoothstep(sun - soft, sun + soft, rise - lift), 1.0, under), mix(mix(here.g, 1.0, clamp(lift * 2.0, 0.0, 1.0)), 0.35, under));
}

float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

// Plates are full of small things that shade one another when the sun only grazes them.
// Neither the shadow map nor the relief can follow a plate that the sun runs along: they draw a saw on it, or stripes. Such a plate hardly has any sun to lose, so it keeps what it has.
float shaded(float att, float nl) { return mix(1.0, att, smoothstep(0.06, 0.24, nl)); }
float grazed(float nl) { return nl * mix(graze, 1.0, smoothstep(0.25, 0.70, nl)); }

#ifdef WAR
const float OPEN = 0.5625; // half way out of a great wound the plates begin
/** How far a place is inside the great wounds. They add up, so two that lie near one another run together. */
float opened(vec3 p) {
	float all = 0.0; for (int i = 0; i < scar_n; i++) { if (scar_heat[i].y <= 0.0) continue; vec3 o = (p - scars[i].xyz) / scars[i].w; o.y *= 0.45; float k = max(0.0, 1.0 - dot(o, o)); all += k * k; } // through the side of a hull as well as through its roof
	return all;
}
/** How near a place is to the middle of a great wound, where it burns in the end. */
float burns_in(vec3 p) {
	float all = 0.0; for (int i = 0; i < scar_n; i++) { if (scar_heat[i].y <= 0.0) continue; vec3 o = (p - scars[i].xyz) / scars[i].w; o.y *= 0.45; all += exp(-dot(o, o) * 48.0); }
	return min(all, 1.0);
}
/** Whether the whole plate that lies at q is gone: the edge of a wound runs along the seams. */
float torn_out(vec3 base, vec3 tx, vec3 ty, vec2 q) {
	float row = floor(q.y * grown / 0.43), push = 7.3 * h1(vec2(row, 3.0)), cw = 0.95 + 0.5 * h1(vec2(row, 9.0)), col = floor((q.x * grown + push) / cw); float half_way = floor(fract((q.x * grown + push) / cw) * 2.0); // half plates, or the edge would be too coarse
	vec2 mid = vec2((col + 0.25 + 0.5 * half_way) * cw - push, (row + 0.5) * 0.43) / grown; return step(OPEN, opened(base + tx * mid.x + ty * mid.y) + 0.30 * (h1(vec2(col * 2.0 + half_way, row + 0.7)) - 0.5));
}
#endif

void vertex() {
	v_p = VERTEX / UNIT;
	v_n = NORMAL; v_edge = CUSTOM0.xyz; v_edged = min(CUSTOM0.w, 1.0); v_slim = step(1.5, CUSTOM0.w); v_sun = transpose(mat3(MODEL_MATRIX)) * sun_dir;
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
	vec2 torn = mix(p.xy, p.zy, cut_aside); float edge = (mix(p.z, p.x, cut_aside) - cut - ((texture(steel, torn * 0.13).r - 0.5) * 2.4 + (texture(steel, torn * 0.6).g - 0.5) * 0.5) * (1.0 - 0.6 * cut_aside)) * half_side;
	if (cut_deep > 0.0) { // plates give way at their seams: steps, some deep, some hardly any, with a ragged end each
		vec2 g = vec2(torn.x + torn.y * 1.7, torn.y) / (cut_deep * 0.30); float strip = floor(g.x), next = floor(g.x * 2.7 + 3.0);
		edge = (p.z - cut) * half_side - cut_deep * (0.42 * h1(vec2(strip, 5.0)) * h1(vec2(strip, 8.0)) + 0.12 * h1(vec2(next, 2.0)) + 0.16 * (texture(steel, torn * 0.5).g - 0.5) - 0.06);
	}
	float stump = step(0.5, UV.y); edge = mix(edge, (1.0 - UV.x) * 2.2 + 0.02, stump); // what sticks out of the break (SpaceStump) is not cut off; it is hottest at its ends
	if (edge < 0.0) discard;
#endif
	// flat coordinates on the plate: along the ship, and up or across it
	vec2 q = abs(n.z) > 0.75 ? p.xy : vec2(p.z, dot(p, normalize(cross(n, vec3(0.0, 0.0, 1.0)) + 1e-5)));
	q *= grown; float px = max(length(dFdx(q)), length(dFdy(q)));
	float inside = 0.0;
	for (int i = 0; i < dark_n; i++) {
		vec3 a = smoothstep(dark_from[i].xyz - 0.05 / grown, dark_from[i].xyz + 0.05 / grown, p) * (1.0 - smoothstep(dark_to[i].xyz - 0.05 / grown, dark_to[i].xyz + 0.05 / grown, p));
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
	if (bars.z > 0.0) c = mix(c, vec3(0.36, 0.022, 0.016) * min(1.0, 8.0 / sun_strength), (1.0 - smoothstep(bars.z - 0.01, bars.z + 0.01, min(abs(p.z - bars.x), abs(p.z - bars.y)))) * (1.0 - inside) * smoothstep(0.004, 0.012, max(c.r, c.g)) * 0.94);
	float top = max(c.r, max(c.g, c.b)), grey = (top - min(c.r, min(c.g, c.b))) / max(top, 0.001);
	float pt = smoothstep(0.3, 0.46, grey) * smoothstep(0.03, 0.07, top);        // painted
	float ca = smoothstep(0.2, 0.27, top) * (1.0 - smoothstep(0.2, 0.36, grey)); // light castings
	if (clear > 0.0) c *= pow(clamp(dot(c, vec3(0.3, 0.6, 0.1)) / clear_at, 0.04, 6.0), clear);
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
	float heat = smoothstep(hot.x, hot.y, p.z + 0.16 / grown * (B.r - 0.5));
	c *= mix(vec3(1.0), mix(vec3(1.2, 1.05, 0.84), vec3(0.84, 0.93, 1.16), smoothstep(0.5, 0.95, heat)), smoothstep(0.05, 0.45, heat));
	c *= mix(1.0, paint.x, ca) * mix(1.0, paint.y, pt);
	vec3 shine = vec3(0.0); float dull_here = 0.0, soot = 0.0, rimlit = 0.0, gone = 0.0; // gone: the plate is torn away here; rimlit: the bright torn edge around that
#ifdef WRECK
	c *= 0.35 + 0.65 * smoothstep(0.0, 3.5, edge); // burnt black towards the break
	vec3 embers = texture(steel, p.xy * 0.21 + p.z * 0.17).rgb; // the torn edge: black and burnt, glowing only here and there
	float few = 1.0 - smoothstep(0.30, 0.55, glow_edge), out_of = 1.0 - clamp(glow_edge / 0.34, 0.0, 1.0); // as it cools they go out one by one, and what still glows is bright: all of them pale would be scraps of paper
	shine = vec3(6.0, 4.1, 1.9) * max(glow_edge, 0.34) * smoothstep(0.0, 0.02, glow_edge) * (1.0 - smoothstep(0.0, 0.10 + 0.22 * embers.g, edge)) * smoothstep(0.42 + 0.17 * few + 0.24 * out_of, 0.66 + 0.06 * few + 0.24 * out_of, embers.r); c *= mix(0.12, 1.0, smoothstep(0.1, 1.5 + embers.b, edge));
#endif
#ifdef WAR
#ifdef WRECK
	c *= 1.0 - 0.72 * burnt * mix(1.0, 0.12 + 0.75 * smoothstep(0.44, 0.68, 0.62 * A.r + 0.38 * B.g), cold); // once the smoke is gone the soot lies in patches: all of it black, a wreck was a hole in the picture and not a dead ship
#else
	c *= 1.0 - 0.72 * burnt;
#endif
#ifdef WRECK
	if (frost > 0.0) { float lies = smoothstep(0.42, 0.72, 0.55 * A.r + 0.35 * B.g + 0.34 * exp(-edge * 0.16) + 0.16 * max(n.y, 0.0) - 0.05); c = mix(c, vec3(0.108, 0.132, 0.156) * (0.6 + 0.8 * B.r), frost * lies * 0.55 * (1.0 - inside)); }
#endif
#ifdef WRECK
	c = mix(c, vec3(0.80, 0.75, 0.68) * dot(c, vec3(0.3, 0.6, 0.1)), 0.85 * cold); // grey-brown, whatever colour it had
	float ends = mix(1.0 - smoothstep(0.10, mix(0.42, 0.12, cut_aside) + 0.35 * A.r * B.g, edge), smoothstep(0.50, 0.80, UV.x), stump) * (1.0 - 0.8 * inside); c = mix(c, vec3(0.33, 0.32, 0.30) * (0.45 + 1.0 * B.r), bare * ends * 0.9); float dull = cold * (1.0 - 0.9 * ends); // soot takes the light, only the torn metal keeps it
#endif
#ifdef WRECK
	float ash = cold; // in a cold wreck ash lies over the black of its wounds, and light falls in: ribs and decks show
#else
	const float ash = 0.0;
#endif
	float torn_near = 9.0, scorched = 0.0; soot = smoothstep(0.03, 0.42, opened(p + (A.r - 0.5) * 0.5)) * (1.0 - 0.45 * ash);
	for (int i = 0; i < scar_n; i++) { // a torn spot, black, with an edge that glows until it is cold, and soot around it
		if (scar_heat[i].y < 0.0) { // burnt: ragged, in tongues along the ship, black in the middle
			vec3 o = (p - scars[i].xyz) / scars[i].w; o.y *= 0.6; float r = dot(o, o); if (r < 2.6) scorched = max(scorched, -scar_heat[i].y * smoothstep(1.03, 0.47, sqrt(r) + (A.r - 0.5) * 0.75 + (C.g - 0.5) * 0.8 + (B.g - 0.5) * 0.45)); continue;
		}
		if (scars[i].w <= 0.0 || scar_heat[i].y > 0.0) continue; float d = length(p - scars[i].xyz) / scars[i].w; torn_near = min(torn_near, d); if (d > 1.6) continue;
		d += (A.r - 0.5) * 0.55 + (B.g - 0.5) * 0.35;
		c *= mix(0.05, 1.0, smoothstep(0.30, 1.05, d)); float hole = smoothstep(0.50, 0.30, d);
		float rim = smoothstep(0.14, 0.0, abs(d - 0.44)); // a hot edge, a dark hole with embers in it
		shine += (vec3(3.4, 2.6, 1.35) * rim * smoothstep(0.35, 0.75, B.g) + vec3(1.5, 1.05, 0.48) * hole * smoothstep(0.50, 0.70, B.r)) * scar_heat[i].x * scar_heat[i].x;
	}
	if (soot > 0.0) { // where shells struck again and again a whole patch of plates is gone (order 141): one looks between a few ribs into the dark, and only the edge on the side of the light is bright
		c *= mix(1.0, 0.22, soot); torn_near = min(torn_near, 1.0); float afar = clamp(px * 9.0 - 0.3, 0.0, 1.0); vec3 tx, ty; if (abs(n.z) > 0.75) { tx = vec3(1.0, 0.0, 0.0); ty = vec3(0.0, 1.0, 0.0); } else { tx = vec3(0.0, 0.0, 1.0); ty = normalize(cross(n, tx) + 1e-5); }
		vec2 q0 = q / grown; vec3 base = p - tx * q0.x - ty * q0.y; float whole = float(int(COLOR.a * 255.0 + 0.5) < gun_n * 2); // a turret stays whole
		float field = opened(p); gone = mix(torn_out(base, tx, ty, q0), smoothstep(OPEN - 0.06, OPEN + 0.06, field), afar) * (1.0 - inside) * (1.0 - whole);
		if (gone > 0.0) {
			vec3 s3 = normalize(v_sun), e3 = normalize(transpose(mat3(MODEL_MATRIX)) * (mat3(INV_VIEW_MATRIX) * VIEW)); vec2 sun2 = vec2(dot(s3, tx), dot(s3, ty)), eye2 = vec2(dot(e3, tx), dot(e3, ty)); float up = max(dot(s3, n), 0.0);
			vec2 deep = q0 - eye2 * 0.30 / max(dot(e3, n), 0.40); // the ribs lie some metres down: they slide under the edge as one flies past
			float lit = up > 0.05 ? torn_out(base, tx, ty, deep + sun2 * 0.30 / max(up, 0.35)) : 0.0, rib = max(smoothstep(0.085, 0.065, abs(fract(deep.x / 1.15) - 0.5) * 1.15) * step(0.22, h1(vec2(floor(deep.x / 1.15), 4.0))), 0.6 * smoothstep(0.035, 0.025, abs(fract(deep.y / 1.9) - 0.5) * 1.9)) * (1.0 - 0.7 * afar); // few and thick, never a net
			rimlit = (1.0 - torn_out(base, tx, ty, q0 + sun2 / max(length(sun2), 0.05) * max(0.045, px * 0.8))) * (1.0 - afar) + afar * smoothstep(OPEN + 0.30, OPEN + 0.05, field) * smoothstep(0.02, 0.22, field - opened(p + (tx * sun2.x + ty * sun2.y) / max(length(sun2), 0.05) * 0.5)); rimlit *= gone;
			c = mix(c, mix(vec3(0.0025) + ash * vec3(0.040, 0.037, 0.033) * (0.4 + 1.2 * B.g), vec3(0.055) * (0.25 + 0.75 * lit) * (1.0 + 1.6 * ash), rib), gone); c = mix(c, vec3(0.30, 0.31, 0.32) * (0.6 + 0.8 * B.r), rimlit * 0.85);
			vec3 low = p - (tx * eye2.x + ty * eye2.y) * 0.45 / max(dot(e3, n), 0.40); shine += vec3(1.7, 1.32, 0.78) * inner * gone * (1.0 - rimlit) * burns_in(low) * smoothstep(0.25, 0.85, 0.65 * texture(steel, deep / 5.0 + 0.41).r + 0.35 * B.g) * (1.0 - 0.9 * rib); // a fire far down in the middle of each: it goes out softly towards the edge, or it looks painted on
		}
	}
#ifdef WRECK
	scorched *= 1.0 - 0.75 * cold; // a cold wreck has its own ash; black on top of it would make it a hole in the picture again
#endif
	if (scorched > 0.0) { // the paint has gone, the steel is black with soot, here and there it has burst down to bare metal; and whoever lived behind it has no light any more
		float bare_here = smoothstep(0.72, 0.80, 0.6 * B.g + 0.4 * C.r) * smoothstep(0.45, 0.9, scorched) * (1.0 - gone); c *= mix(1.0, 0.10 + 0.14 * B.r, scorched * (1.0 - gone)); c = mix(c, vec3(0.16, 0.15, 0.14) * (0.5 + B.r), 0.55 * bare_here); soot = max(soot, 0.85 * scorched * (1.0 - bare_here)); dull_here = 0.9 * scorched * (1.0 - bare_here); torn_near = min(torn_near, mix(2.6, 1.3, smoothstep(0.1, 0.6, scorched)));
		c = mix(c, vec3(0.075, 0.056, 0.042) * (0.5 + B.r), 0.5 * smoothstep(0.0, 0.2, scorched) * smoothstep(0.65, 0.3, scorched) * (1.0 - gone) * (1.0 - inside)); // where it was only hot, the edge of a field, the steel is brown: on a dark hull that is what one sees
	}
	for (int i = 0; i < 4; i++) { // the shield: a pale ring that runs over the hull from where the shell broke
		if (ripple_how[i].x <= 0.0) continue; float off = length(p - ripples[i].xyz), d = off - ripples[i].w, near = mix(1.0 - 0.35 * min(off / ripple_far, 1.0) - 0.65 * smoothstep(ripple_far * 0.8, ripple_far * 1.7, off), 1.0, ripple_how[i].y), w = 0.35 + ripples[i].w * 0.16, ring = exp(-d * d / (w * w)), veil = smoothstep(w, -w, d) * 0.06;
		vec4 V = texture(steel, q / 5.3 + ripples[i].w * 0.021); float arc = 1.0 - smoothstep(0.0, 0.035, abs(V.r - 0.5)); // for a pulse gun: thin arcs that jump about in the ring as it runs over the hull, and only there: all over the ship they are a net of cracks
		shine += vec3(0.62, 0.90, 1.12) * near * ripple_how[i].x * mix(ring * (0.6 + 0.8 * B.r) + veil, ring * (0.22 + 1.6 * arc), ripple_how[i].y);
	}
	if (flicker.x > 0.0) { // the shield fails: it tears where it was struck, the tear runs over the hull to both ends, and what is left behind it goes out flake by flake. One reads the ship through it at any moment: all of it pale at once was a ship of white plastic
		float d = length(p - fails.xyz) - fails.w, w = 0.25 + fails.w * 0.07, tear = d > 0.0 ? exp(-d * d / (w * w * 0.06)) : exp(d / (w * 0.6)), behind = smoothstep(0.0, -w, d), film = 0.65 * texture(steel, q / 11.0).r + 0.35 * A.g, goes = mix(0.34, 0.80, flicker.y), flake = smoothstep(goes, goes + 0.04, film), rim = flake * (1.0 - smoothstep(goes + 0.03, goes + 0.09, film)), slant = 1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0);
		shine += vec3(0.60, 0.88, 1.10) * flicker.x * (tear * (0.35 + 1.5 * B.r) + behind * (0.05 * flake + (0.75 - 0.45 * flicker.y) * rim + 0.55 * flake * slant * slant));
	}
	if (coil_glow.r + coil_glow.g > 0.0) { // the copper between its segments glows first and most, then the segments themselves, in bands that run round it
		vec3 o = p - coil.xyz; vec2 round = mix(o.xy, o.xz, coil_flat); float off = length(vec2(length(round) - coil.w, mix(o.z, o.y, coil_flat))) / (0.16 * coil.w), copper = smoothstep(1.5, 2.4, COLOR.r / max(COLOR.b, 0.002)) * smoothstep(0.02, 0.08, COLOR.r);
		shine += coil_glow * smoothstep(1.7, 0.8, off) * (0.10 + 0.9 * copper + 0.35 * pow(0.5 + 0.5 * sin(atan(round.y, round.x) * 24.0), 6.0)) * (0.7 + 0.6 * B.r);
	}
	shine += grey_as * picked * (0.10 + 0.16 * max(n.y, 0.0));
	c = mix(c, vec3(0.62, 0.72, 0.80), 0.85 * pale); shine += vec3(0.62, 0.86, 1.10) * (0.55 * pale + 3.0 * (exp((p.z - through) * 1.6) + exp((past - p.z) * 1.6))) * (0.7 + 0.5 * B.r);
#endif
	v_albedo = c;
	v_rough = clamp(0.55 + 0.2 * (A.r - 0.5) + 0.2 * (id - 0.5) * plain + 0.25 * seam - 0.1 * scratch, 0.3, 0.95);
	v_metal = mix(mix(0.42, 0.04, pt), 0.06, ca) * (1.0 - soot); v_rough = mix(v_rough, 0.95, soot) + max(gone * (1.0 - rimlit), dull_here); /* more than 1: a hole, or soot, which takes the light */ float burnt_here = soot * (1.0 - rimlit); // soot does not shine, and what is burnt has no bright edges left
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	vec3 where = (MODEL_MATRIX * vec4(v_p * UNIT, 1.0)).xyz / UNIT; v_shade = shade_on_hull(where); // a ship in the shadow of a rock goes dark
	vec2 open = relief(p * UNIT, n); open.x = shaded(open.x, max(dot(wn, sun_dir), 0.0)); v_shade *= open.x; // on a slope the relief is a stair: where the sun runs along it, every step would throw its own shadow
	v_sky = mix(gas_light, sky_light, 0.5 + 0.5 * wn.y) * (1.0 - 0.85 * inside) * open.y * open.y * mix(1.0, 0.5 + 0.5 * open.x, smoothstep(0.3, 0.8, n.y)) * (1.0 + from_ring * (1.0 - planet_leaves(where))); // on a deck in shadow the ship itself hides a good part of the bright gas; in the shadow of a planet the lit ring all round shines on it instead of the sun, or a small ship is one more stone there
#if defined(WAR) && defined(WRECK)
	v_shade *= 1.0 - 0.18 * dull; // the sun still falls on it: about half as bright as a ship that lives
	v_sky *= mix(1.0, wreck_sky, cold); // and what the sun does not reach is grey, not black
#endif
	vec3 to = engine_at - p; float far = length(to);
	v_sky += engine_light * (engines_on * pow(clamp(1.0 - far / engine_reach, 0.0, 1.0), 1.7) * max(dot(n, to / far), 0.0) * (1.0 - 0.7 * inside) * (1.0 - smoothstep(0.1, 0.8, n.y))); // the roof hardly sees it
	// the edge of a plate is round and sees all around it: a thin line of light where the plate itself is dark
	float rim = min(v_edge.x, min(v_edge.y, v_edge.z)), fine = max(px * UNIT, 0.01), wide = max(0.28, fine), line = v_edged * (1.0 - smoothstep(wide - fine * 0.5, wide + fine * 0.5, rim)) * clamp(0.45 / fine, 0.0, 1.0) * mix(0.62, 1.0, smoothstep(0.12, 0.5, fine)); // close up a line is wide enough to need less light
	line *= 0.35 + 1.3 * smoothstep(0.38, 0.66, A.g + 0.4 * (B.r - 0.5)); // worn bright here, dull there
	line *= 1.0 - 0.8 * burnt_here; v_sky *= 1.0 - 0.5 * burnt_here; v_shade *= 1.0 - 0.35 * burnt_here;
#ifdef WRECK
	line *= 1.0 - 0.7 * cold;
#endif
	v_sky += edge_shine * line * (vec3(dot(sky_light, vec3(0.36))) * vec3(1.04, 1.0, 0.95) + engine_light * engines_on * pow(clamp(1.0 - far / (engine_reach * 1.6), 0.0, 1.0), 2.0) * 0.35) * (1.0 - 0.7 * inside) * open.y;
#ifdef LAMPS
	float on = lamps_at(p.z) * (1.0 - pale), dark = 1.0 - smoothstep(0.03, 0.30, dot(v_albedo * (1.0 - v_metal) * (sun_colour * sun_strength * grazed(max(dot(wn, sun_dir), 0.0)) * v_shade + v_sky), vec3(0.3, 0.6, 0.1)));
	v_sky += floods_on(p, n, inside) * mix(0.12, 1.0, dark);
	if (windows > 0.0 && on > 0.0 && inside < 0.5 && int(COLOR.a * 255.0 + 0.5) >= gun_n * 2) {
		float roof = smoothstep(0.5, 0.8, abs(n.y)), room = (v_edged < 0.5 ? 1.0 : smoothstep(1.4, 2.6, rim - 0.6 * fine)) * smoothstep(1.5, 2.4, torn_near) * (1.0 - pt) * (1.0 - smoothstep(0.0, 0.4, heat));
		if (coil.w > 0.0) { vec3 o = p - coil.xyz; room *= smoothstep(0.20, 0.32, length(vec2(length(mix(o.xy, o.xz, coil_flat)) - coil.w, mix(o.z, o.y, coil_flat))) / coil.w); } // nobody lives in the coils
		room *= lived_in(p); if (intact && !same_lights) room *= 1.0 - v_slim; vec2 sill = q; float face = floor(n.x * 2.0 + 0.5) + 5.0 * floor(n.z * 2.0 + 0.5) + 11.0 * floor(n.y * 2.0 + 0.5);
		if (runs_on) { vec3 to_side = abs(n); bool up = to_side.y > max(to_side.x, to_side.z), ahead = to_side.z > max(to_side.x, to_side.y); sill = (ahead ? p.xy : up ? p.zx : p.zy) * grown; face = up ? 11.0 * sign(n.y) : ahead ? 5.0 * sign(n.z) : sign(n.x); }
		if (room > 0.0) shine += windows_on(sill, px, face, mix(windows < 1.5 ? 0.62 : 0.50, 0.18, roof) * mix(1.0, outer.y, step(outer.x, abs(p.x))) * (intact ? 1.0 : smoothstep(0.32, 0.60, A.g)) * mix(1.0, 1.6, clamp(px * 8.0 - 0.3, 0.0, 1.0))) * mix(3.2, 6.0, clamp(px * 8.0 - 0.3, 0.0, 1.0)) * on * room * mix(0.15, 1.0, dark);
	}
#endif
#if defined(WAR) || defined(WRECK)
	if (moon_ink.g > 0.0) shine += moon_ink * open.y * clamp(dot(wn, moon_way) * 1.6, 0.0, 1.0) * (0.35 + 0.65 * pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0)) * (0.14 * (1.0 - 0.7 * inside) * (1.0 - 0.85 * v_shade * smoothstep(0.0, 0.3, dot(wn, sun_dir)))); // as on bare metal: soot would swallow it
#endif
#if defined(WAR) || defined(WRECK)
	EMISSION = given(shine);
#endif
	v_there = v_albedo * (1.0 - v_metal) * (sun_colour * sun_strength * grazed(max(dot(wn, sun_dir), 0.0)) * v_shade + v_sky) + 0.004 * (1.0 - gone); v_toned = tone(v_there);
	v_fog = clamp((length(VERTEX) / UNIT - fog_from) * fog_far, 0.0, 0.42) * (1.0 - 0.85 * gone); // a hole is blacker than any shadow on the hull, or one would not see it on the dark side
	ALBEDO = vec3(1.0);
}

void light() {
	float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	vec3 matt = v_albedo * (1.0 - v_metal); float skin = 1.0 - clamp(v_rough - 0.95, 0.0, 1.0); // nothing shines in a hole
	if (LIGHT_IS_DIRECTIONAL) {
		vec3 h = normalize(LIGHT + VIEW);
		float nh = clamp(dot(NORMAL, h), 0.0, 1.0), nv = max(dot(NORMAL, VIEW), 0.05), a = min(v_rough, 1.0) * min(v_rough, 1.0), a2 = a * a;
		float dn = nh * nh * (a2 - 1.0) + 1.0, k = 0.5 * a;
		float ggx = a2 / (dn * dn) * 0.25 / ((nl * (1.0 - k) + k) * (nv * (1.0 - k) + k));
		vec3 f0 = mix(vec3(0.04), v_albedo, v_metal);
		vec3 sun = sun_colour * sun_strength * grazed(nl) * shaded(ATTENUATION, nl) * v_shade;
		vec3 c = matt * (sun + v_sky) + (min(f0 * ggx * sun * 0.55, vec3(4.0)) + f0 * v_sky * 0.5) * skin;
		DIFFUSE_LIGHT += stored(mix(c, fog_colour, v_fog));
	} else {
		float falls = lamp_falls(ATTENUATION);
		DIFFUSE_LIGHT += stored_on_toned((matt + 0.02 * skin) * lamp_on_steel(LIGHT_COLOR, falls) * (lamp_part * falls * (nl * 0.95 + 0.05) / PI), v_there, v_toned);
	}
}
