// The Harvested World: a dead ball of ash with whole pieces cut out of it, down to where it was once hot. The machine cuts like a quarry: flat floors, sheer walls, hard corners, and from one side a stair of long steps. Where a cut runs out
// through the horizon the outline of the world has a piece missing; what is left of the air still shows where it ran. The pieces are really gone: a line of sight goes on until it meets what is left.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/world_common.gdshaderinc"
uniform mat3 cut_as[4];                    // one cut each, how it lies: across it (from the stair to the sheer wall), up out of it, and on towards the horizon
uniform vec4 box_from[24];                 // a cut is made of blocks that are gone, each open to the sky: where a block begins across, up and on (km from the middle of the ball), and which cut it belongs to
uniform vec2 box_to[24];                   // and where it ends, across and on
uniform vec4 box_more[24];                 // what lies round its floor: where the next step goes down (x) and where the steep side does (z), and how high the ground stands behind the wall (y)
uniform vec4 machine_at = vec4(0.0);           // the machine on the first floor: where (across, on) and half its size: its shadow
uniform int box_n = 0;
uniform float deepest = 9.0;               // how deep the deepest goes under the old ground (km)
uniform sampler2D land : repeat_disable, filter_linear_mipmap; // SpaceWorld.Drained, 72 km of it: beds, what lay under water, light on the slopes, height
uniform vec3 sulphur = vec3(0.62, 0.52, 0.235);
uniform float quiet = 1.0;                 // SpaceMap.Quieter: once the ships have their names the sunlit steps of the stair no longer outshine a hull; their dark layers stay
uniform float field = 0.0;                 // km from the middle of the field to where the haze under the fight begins to open; 0: no haze
void vertex() { v_dir = world_ray(VERTEX.xy, PROJECTION_MATRIX, INV_VIEW_MATRIX); POSITION = world_place(VERTEX.xy); }

vec2 folded(vec2 u) { return abs(fract(u * 0.5) * 2.0 - 1.0); } // the pattern of the gas does not fit to itself: it is laid back and forth, or a straight line runs through the ground
float die(float x) { return fract(sin(x * 91.7 + 3.1) * 437.5); }
// the machine cut it clean, but where nobody works any more the old ground hangs over the edge, slumped and broken: how far (km), at a place along it
float broken(float x, float who) { float n = floor(x), f = clamp((x - n) * 1.6 - 0.3, 0.0, 1.0); return mix(die(n + who), die(n + 1.0 + who), f); }
float hangs(float x, float who) { who = floor(who * 2.0) * 17.0; float big = broken(x / 3.1, who); return 1.7 * big * big + 0.65 * broken(x / 0.95, who + 5.0) + 0.22 * broken(x / 0.31, who + 9.0); }
// from a place in the open (o: from the middle of the ball) along d: how far until something is left. which: the block's number, face: 0 a wall across, 1 a floor, 2 a wall on; -1: it was not in the open at all. lip: how far the broken edge is, if the old ground still hangs over the cut there (km)
float opened(vec3 o, vec3 d, float t, out int which, out int face, out float lip) {
	which = -1; face = -1; lip = 99.0;
	for (int k = 0; k < 7; k++) {
		float far = t; for (int i = 0; i < box_n; i++) {
			vec4 b = box_from[i]; mat3 m = cut_as[int(b.w)]; vec3 q = (o + d * (t + 0.004)) * m; if (q.x <= b.x || q.y <= b.y || q.z <= b.z || q.x >= box_to[i].x || q.z >= box_to[i].y) continue;
			if (k == 0 && t > 0.0) { float edge = max(b.z + hangs(q.x, b.w) - q.z, max(q.x - box_to[i].x + 0.35 * hangs(q.z, b.w + 0.5), b.w > 0.5 ? b.x + 0.35 * hangs(q.z, b.w + 1.0) - q.x : -1.0)); if (edge > 0.0) { lip = min(lip, edge); continue; } } // seen from outside only: the ground still lies there
			vec3 w = d * m; float x = ((w.x > 0.0 ? box_to[i].x : b.x) - q.x) / (abs(w.x) < 1e-5 ? 1e-5 : w.x), y = w.y < -1e-5 ? (b.y - q.y) / w.y : 1e4, z = ((w.z > 0.0 ? box_to[i].y : b.z) - q.z) / (abs(w.z) < 1e-5 ? 1e-5 : w.z), l = t + 0.004 + min(y, min(x, z));
			if (l > far) { far = l; which = i; face = y <= x && y <= z ? 1 : x <= z ? 0 : 2; }
		}
		if (far <= t + 0.004) break; t = far;
	}
	return t;
}
// is this place of the old ground gone (1), softly over the last kilometre
float taken(vec3 p) { float all = 0.0; for (int i = 0; i < box_n; i++) { vec4 b = box_from[i]; vec3 q = p * cut_as[int(b.w)]; vec2 e = min(q.xz - b.xz, box_to[i] - q.xz); all = max(all, smoothstep(-1.5, 3.5, min(q.y - b.y, min(e.x, e.y)))); } return all; }
// how far it is from a place on the old ground to the nearest rim (km)
float rim_of(vec3 p) { float best = 99.0; for (int i = 0; i < box_n; i++) { vec4 b = box_from[i]; vec3 q = p * cut_as[int(b.w)]; if (q.y <= b.y) continue; vec2 e = max(max(b.xz - q.xz, q.xz - box_to[i]), 0.0); best = min(best, length(e)); } return best; }

// Dust hangs between the fight and the ground, so that the eye stays with the ships (order 160): two layers of long streams along one wind, one far under the other, with wide gaps; they slide across each other as the camera moves. The world stays to be seen: a thin veil makes it quieter, and only the heart of a stream covers it.
const vec2 WIND = vec2(0.985, 0.173);
// how thick the dust is there (km east and south of the middle of the field), and how much sun it has: one stream near, right under the middle; two far below, north and south of it, so that from every side one of them lies behind the fight. The pattern of the gas is read blurred: no ridge and no outline is left
vec2 stream(vec2 q, vec2 sun, float low) {
	vec2 n = vec2(-WIND.y, WIND.x), w = vec2(dot(q, WIND), dot(q, n)); float side = w.y < 0.0 ? -1.0 : 1.0, wide = mix(1.7, 2.8, low), v = mix(w.y, abs(w.y) - 9.5, low) + mix(2.1, 2.3, low) * (sin(w.x * 0.15 + 1.1 + 2.1 * low + 1.7 * side * low) + 0.45 * sin(w.x * 0.37 + 0.6 + side * low));
	vec2 p = vec2(w.x - drift * mix(0.028, 0.016, low), w.y) * mix(vec2(0.017, 0.050), vec2(0.0110, 0.033), low) + vec2(0.31, 0.77) * low; float torn = 0.66 * textureLod(gas_map, folded(p), 2.2).x + 0.34 * textureLod(gas_map, folded(p * vec2(2.3, 2.1) + 0.4), 1.6).x;
	float thick = exp(-v * v / (wide * wide)) * smoothstep(0.32, 0.58, torn); return vec2(thick, smoothstep(-0.55, 0.85, dot(n, sun) * mix(1.0, side, low) * 1.7 * v / wide + 3.4 * (torn - 0.47)));
}
vec3 dusty(vec3 c, vec3 eye, vec3 d, float from_above) { // seen low from the side, as a fight opens, the ground lies clear
	if (field <= 0.0 || d.y > -0.02 || from_above <= 0.0) return c;
	float opens = from_above * (1.0 - smoothstep(field * 0.70, field * 1.70, length((eye + d * max(eye.y + 3.0, 0.0) / -d.y).xz))); vec2 sun = normalize(vec2(day_from.x, day_from.z)); c = mix(c, vec3(0.0060, 0.0056, 0.0056), 0.25 * opens);
	for (int i = 1; i >= 0; i--) {
		float low = float(i); vec2 q = (eye + d * max(eye.y + mix(6.0, 15.0, low), 0.0) / -d.y).xz, dust = stream(q, sun, low); float heart = smoothstep(0.03, 0.70, dust.x) * (0.88 + 0.24 * (textureLod(grain, q * 0.21, 1.0).r - 0.5));
		c = mix(c, mix(vec3(0.0050, 0.0046, 0.0044), vec3(0.030, 0.0265, 0.0215), dust.y), heart * opens * mix(0.27, 0.24, low));
	}
	return c;
}

// the inside of the world at a depth (km): a pale rind, clay, stone, and dark raw rock below
vec3 inside_of(float h, float bent, float rough) {
	float n = floor(bent * 1.35), one = fract(sin(n * 91.7) * 437.5), seam = smoothstep(0.0, 0.10, abs(fract(bent * 1.35) - 0.5));
	vec3 c = mix(vec3(0.190, 0.172, 0.138), vec3(0.150, 0.127, 0.094), smoothstep(0.35, 1.2, h)); c = mix(c, vec3(0.108, 0.084, 0.064), smoothstep(1.6, 5.0, h)); c = mix(c, vec3(0.070, 0.040, 0.031), smoothstep(5.0, 13.0, h));
	return c * (0.38 + 1.05 * one) * (0.40 + 0.60 * seam) * (0.7 + 0.6 * rough);
}

// what lies at the foot of a wall: heaps, one here, one there. at: along the wall, and away from it (floor) or up it (wall). x: how thick, yz: which way its side falls
vec3 heap(vec2 at, float seed, float up_wall, float torn) {
	vec3 best = vec3(0.0); float cell = floor(at.x / 1.7); for (float k = -1.0; k <= 1.0; k += 1.0) {
		float n = cell + k, has = die(n + seed * 7.0), mid = (n + 0.5 + 0.9 * (die(n * 1.7 + seed) - 0.5)) * 1.7, r = (0.20 + 1.35 * has * has) * (0.55 + 0.9 * torn); if (has < 0.52) continue;
		vec2 to = vec2(at.x - mid, at.y); float in_ = (up_wall > 0.5 ? r - length(vec2(to.x, 0.25 * r)) + 0.03 * r - to.y / 0.42 : r - abs(to.x) * 0.75 - to.y * 0.9) + 0.9 * r * (torn - 0.55); if (in_ > best.x) best = vec3(in_, up_wall > 0.5 ? vec2(sign(to.x), 0.4) : to / max(length(to), 1e-3));
	}
	return best;
}

// The machine at work: every drum along its front throws up what it tears off, a pale fan over the old ground before it, and where the teeth bite the lamps make it bright. q: as the first cut lies (km)
vec3 at_work(vec3 c, vec3 q, float on_floor) {
	float whole = machine_at.w / 0.165, ahead = machine_at.y - 0.205 * whole - q.z, side = abs(q.x - machine_at.x) / machine_at.z, aside = max(side - 0.85, 0.0) * machine_at.z; if (machine_at.w <= 0.0) return c;
	float far = max(ahead, 0.0), near = smoothstep(mix(-3.6, -1.9, on_floor), mix(-0.4, -0.3, on_floor), ahead), off = sqrt(far * far + 2.5 * aside * aside); vec2 p = vec2(q.x * 0.13, q.z * 0.10 + drift * 0.006);
	vec4 big = textureLod(grain, p, 1.0); vec2 swim = q.xz + vec2(0.0, -drift * 0.02) + 0.5 * (big.xy - 0.5); float crust = 0.62 * texture(grain, swim * 0.23).r + 0.38 * texture(grain, swim * 0.71 + 0.3).r, plates = smoothstep(0.47, 0.53, crust + 0.10 * smoothstep(0.3, 3.0, off) - 0.10 * exp(-off / 0.5));
	c += vec3(0.085, 0.0080, 0.0030) * near * exp(-off / 2.6) * (0.35 + 1.2 * (1.0 - plates)); // what it lights round about
	float rests = exp(-off * off / 5.5) * smoothstep(3.0, 1.9, off + 1.2 * (crust - 0.5)), heat = near * rests * (1.12 - 0.30 * smoothstep(0.0, 1.6, off) + 1.1 * (0.47 - crust)) * (1.0 - (0.72 - 0.35 * exp(-off / 0.35)) * plates); // molten where it bites; black plates swim on it, more and more of them farther out
	vec3 fire = mix(vec3(0.0), vec3(0.26, 0.016, 0.007), smoothstep(0.02, 0.24, heat)); fire = mix(fire, vec3(0.74, 0.070, 0.024), smoothstep(0.24, 0.80, heat)); fire = mix(fire, vec3(1.95, 1.28, 0.52), smoothstep(0.50, 0.95, heat) * smoothstep(0.75, 0.20, off + 0.9 * (crust - 0.4))); // one hot mouth under the hull, duller the farther out
	return mix(c, fire * mix(1.0, quiet, 0.6), smoothstep(0.0, 0.25, heat));
}

// what one sees where a cut runs out behind the horizon: the thin air where the edge of the world ran, and deeper in the pit's own dust, so that no star shines through what was the world and its steps go down into something. a: how full it is
vec4 pit_of(vec3 rim_n, float in_, float sun_side, float warm) { // warm: how red it is; the pit beside the machine is dark, or it takes the eye from the fire
	vec2 at = on_map(rim_n); float full = smoothstep(0.6, 4.5, in_), billow = 0.6 * textureLod(gas_map, folded(at * vec2(0.05, 0.09) + 0.3), 1.0).x + 0.4 * textureLod(gas_map, folded(at * 0.21 + in_ * 0.03), 1.0).x;
	vec3 c = sulphur * (exp(-in_ * 1.6) * 0.09 + exp(-in_ * 0.6) * 0.03) * (0.10 + 1.15 * sun_side * sun_side) + mix(vec3(0.024, 0.009, 0.006), vec3(0.150, 0.026, 0.011), warm) * smoothstep(0.3, 8.5, in_) * smoothstep(0.10, 0.80, textureLod(gas_map, folded(at * vec2(0.03, 0.05) + in_ * 0.012), 1.5).x);
	return vec4(c + mix(vec3(0.013, 0.0105, 0.0075), mix(vec3(0.012, 0.0070, 0.0052), vec3(0.046, 0.0125, 0.0070), warm), smoothstep(2.5, 9.0, in_)) * full * (0.15 + 1.75 * billow), full);
}

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT / KM, d = normalize(v_dir), to = middle - eye;
	float along = dot(to, d), near2 = dot(to, to) - along * along, near = sqrt(near2), over = near - radius, px = max(length(fwidth(d)) * along * 0.7, 1e-5), disc = clamp(0.5 - over / px, 0.0, 1.0);
	vec3 rim_n = normalize(d * along - to); float sun_side = smoothstep(-0.75, 0.95, dot(rim_n, normalize(day_from - pole * dot(day_from, pole)))), up = max(over, 0.0);
	vec3 halo = sulphur * (exp(-up * 1.05) * 3.5 + exp(-up * 0.62) * 0.50 + exp(-up * 0.24) * 0.035) * (0.34 + 0.91 * sun_side * sun_side); halo *= mix(vec3(1.0), vec3(1.0, 0.78, 0.58), smoothstep(0.5, 7.0, up));
	halo *= mix(1.0, 0.05, taken(rim_n * radius)); // where the edge of the world is gone its air is thin
	if (disc <= 0.0) { ALBEDO = world_out(halo, FRAGCOORD.xy); ALPHA = clamp(max(halo.r, halo.g) * 14.0, 0.0, 1.0); }
	else {
		float t = along - sqrt(max(radius * radius - near2, 0.0)); vec3 n = (eye + d * t - middle) / radius; float slant = max(-dot(n, d), 0.05), nl = dot(n, day_from), out_at = along + sqrt(max(radius * radius - near2, 0.0)); vec3 o = eye - middle; int which, face; float lip, none; float a1 = opened(o, d, t, which, face, lip);
		bool cut = which >= 0 && a1 < out_at, gone = which >= 0 && !cut; vec3 c = vec3(0.0); float air = 1.0 - exp(-0.0065 / (slant * slant * slant)), scatter = 0.25 + 1.0 * smoothstep(0.2, 1.0, nl) + 0.5 * sun_side;
		if (cut) {
			vec3 at = o + d * a1; mat3 as = cut_as[int(box_from[which].w)]; vec3 q = at * as, w = d * as, sunny = day_from * as; vec3 g = face == 1 ? vec3(0.0, 1.0, 0.0) : face == 0 ? vec3(-sign(w.x), 0.0, 0.0) : vec3(0.0, 0.0, -sign(w.z));
			int w2, f2; float s1 = opened(at + (as * g) * 0.02, day_from, 0.0, w2, f2, none), open = step(radius, length(at + day_from * s1) + 0.02); // does the sun reach it: only if nothing is left between them
			vec2 flat_at = face == 1 ? q.zx : face == 0 ? vec2(q.z, q.y) : vec2(q.x, q.y); vec4 b0 = texture(grain, flat_at * 0.09 + float(face) * 0.3), b1 = texture(grain, flat_at * 0.37 + b0.xy * 0.1); float foot = max(length(fwidth(d)) * a1 * 0.7 / sqrt(max(abs(dot(d, as * g)), 0.08)), 1e-4), far_in = smoothstep(0.1, 0.7, a1 - t), fine = smoothstep(0.60, 0.20, foot);
			float deep = radius - q.y, lit = clamp(dot(g, sunny), 0.0, 1.0) * open, foot_of = face == 1 ? q.x - box_from[which].x : q.y - box_from[which].y, line = max(0.10, foot * 1.2), who = float(which); vec4 more = box_more[which]; vec3 sun = vec3(1.0, 0.86, 0.62), shade = vec3(0.22, 0.22, 0.24) * mix(0.9, 0.35, clamp(deep / deepest, 0.0, 1.0));
			if (face == 1) { // a floor: long tracks of the teeth, the way the machine went
				float edge = q.x < more.x ? more.x - q.x : q.x - more.z, lane = q.x / 1.7 + 0.05 * (b0.r - 0.5), tone = die(floor(lane) + who), teeth = sin(q.x * 13.5 + 1.6 * (b0.g - 0.5)) * smoothstep(0.30, 0.75, texture(grain, vec2(q.z * 0.016, q.x * 0.21) + who * 0.37).r + 0.25 * tone);
				vec3 rock = mix(vec3(0.050, 0.046, 0.041), vec3(0.030, 0.023, 0.020), smoothstep(3.0, 13.0, deep)) * (0.45 + 0.75 * b0.r) * (0.45 + 1.10 * tone); rock *= 1.0 + 0.75 * teeth * smoothstep(0.34, 0.12, foot); rock *= 1.0 - 0.40 * smoothstep(0.44, 0.49, abs(fract(lane) - 0.5));
				rock *= mix(0.45, 1.0, smoothstep(0.0, 1.6, foot_of)); rock = mix(rock, vec3(0.115, 0.102, 0.078) * (0.5 + b1.r), smoothstep(0.50, 0.80, texture(grain, q.zx * vec2(0.040, 0.012) + 0.5).r) * smoothstep(2.6, 0.2, edge) * 0.60); // dust drifts to the edge
				if (which == 0) { vec2 by = abs(q.xz - machine_at.xy - vec2(-sunny.x, -sunny.z) / max(sunny.y, 0.2) * 0.9) - machine_at.zw; lit *= mix(0.18, 1.0, smoothstep(-0.35, 0.25, max(by.x, by.y))); }
				c = rock * (sun * 2.9 * lit + shade + vec3(0.86, 0.66, 0.43) * 0.9 * (1.0 - open) * exp(-max(deep - 2.0, 0.0) / 7.0));
				float road = q.x - box_from[which].x - 1.55 - 0.34 * sin(q.z * 0.42 + who * 2.0) - 0.10 * sin(q.z * 1.3), wide = max(0.055, foot * 0.55); if (which % 2 == 1 && edge > 0.3) { // the road of those who served it, and its lamps, one in three out
					c = mix(c, vec3(0.150, 0.135, 0.105) * (sun * 2.4 * lit + shade), 0.75 * smoothstep(wide * 1.6, wide * 0.6, abs(road)));
					float post = q.z / 0.85, n = floor(post); vec2 to = vec2((fract(post) - 0.5) * 0.85, road - 0.10); float r = length(to), dot_ = max(0.040, foot * 0.80); if (die(n + who) > 0.34) c += vec3(1.0, 0.80, 0.50) * (0.55 * smoothstep(dot_ * 1.3, dot_ * 0.7, r) * min(1.0, 0.06 / foot) + 0.045 * exp(-r * r / 0.030));
				}
				vec3 h = heap(vec2(q.z, foot_of), who, 0.0, b1.r); if (h.x > 0.0) c = mix(c, vec3(0.105, 0.090, 0.068) * (0.55 + 0.9 * b1.r) * (sun * 3.3 * open * max(dot(normalize(vec3(h.z * 0.62, 0.78, h.y * 0.62)), sunny), 0.0) + shade), smoothstep(0.0, line * 0.6, h.x));
				c = mix(c, vec3(0.200, 0.180, 0.140) * (0.55 + 0.75 * b1.r) * (sun * 3.4 * lit + shade), 0.80 * far_in * smoothstep(line * 1.5, line * 0.5, edge)); // the edge itself, worn pale
			} else { // a wall: the beds of the ground, the marks of the teeth, upright
				float row = flat_at.x / 1.05, mark = smoothstep(0.0, 0.10, abs(fract(row) - 0.5)), over_it = min(more.y - q.y, radius - length(at)); vec3 rock = inside_of(deep, deep + 0.16 * (b0.r - 0.5) + 0.06 * (b1.r - 0.5), b1.g);
				rock *= mix(1.0, (0.70 + 0.30 * mark) * (0.90 + 0.20 * die(floor(row + 0.5))), fine); rock *= mix(0.45, 1.0, smoothstep(0.0, 0.8, foot_of));
				float run = 0.60 * texture(grain, vec2(flat_at.x * 0.047, 0.37 + who * 0.21)).r + 0.40 * texture(grain, vec2(flat_at.x * 0.39, 0.11 + flat_at.y * 0.01)).g, falls = smoothstep(0.38, 0.62, run) * smoothstep(1.0, 0.0, over_it / (0.25 + 6.0 * max(run - 0.36, 0.0))); rock = mix(rock, vec3(0.175, 0.155, 0.118) * (0.7 + 0.6 * b1.r), 0.80 * falls); // dust runs over the edge and down
				float back = (1.0 - lit) * exp(-max(deep - 2.0, 0.0) / 7.0) * (face == 0 ? 1.0 : 0.45); // the stair opposite lies in the sun and throws its light back: a wall in shadow keeps its layers and its corners
				c = rock * (sun * 5.4 * lit + shade * (1.0 + 1.5 * exp(-over_it / 2.2)) + vec3(0.86, 0.66, 0.43) * back);
				vec3 h = heap(vec2(flat_at.x, foot_of), who, 1.0, b1.r); if (face == 0 && h.x > 0.0) c = mix(c, vec3(0.105, 0.090, 0.068) * (0.55 + 0.9 * b1.r) * (sun * 3.3 * open * max(dot(normalize(vec3(g.x * 0.5, 0.7, h.y * 0.45)), sunny), 0.0) + shade), smoothstep(0.0, line * 0.6, h.x));
				c = mix(c, vec3(0.210, 0.190, 0.148) * (0.6 + 0.7 * b1.r) * (sun * 4.6 * lit + shade * 2.6), 0.80 * far_in * smoothstep(line * 1.3, line * 0.4, over_it));
			}
			// it was hot down there, and the deepest still is: dull red between plates that have gone cold, and what it lights
			float hot = smoothstep(7.5, 15.5, deep), plates = smoothstep(0.40, 0.72, 0.55 * b0.g + 0.45 * b1.r); c += vec3(0.80, 0.085, 0.022) * mix(0.12, 1.4, smoothstep(7.0, 17.0, on_map(normalize(at)).y)) * hot * (0.020 + (face == 1 ? 0.15 * plates : 0.16 * exp(-foot_of / 1.1) + 0.22 * plates * die(floor(deep * 1.35) + 0.5)));
			if (face != 1 && (face == 2 || w.x > 0.0)) { vec4 pit = pit_of(rim_n, -over, sun_side, smoothstep(7.0, 17.0, on_map(rim_n).y)); c = mix(c, pit.rgb, 1.0 - smoothstep(1.0, 10.0, out_at - a1 + 5.0 * (b0.r - 0.5))); } // a plane through a ball ends in an arc, and the wall stands there like a hill: its far end goes down in the dust
			float mist = 1.0 - exp(-(a1 - t) * 0.020); c = mix(c, sulphur * 0.16 * (0.25 + sun_side), mist * 0.22); air = 0.0;
		}
		if (gone) { // here was the world: only the thin air still lies where its edge ran, and dust that the heat below lights
			vec4 pit = pit_of(rim_n, -over, sun_side, smoothstep(7.0, 17.0, on_map(rim_n).y)); halo = pit.rgb;
			ALBEDO = world_out(halo, FRAGCOORD.xy); ALPHA = max(clamp(max(halo.r, halo.g) * 14.0, 0.0, 1.0), 0.96 * pit.a);
		} else {
			if (!cut) {
				float rim = -rim_of(n * radius); vec2 p = on_map(n); vec4 a = texture(grain, p * 0.043), b = texture(grain, p * 0.27 + a.xy * 0.08), g = texture(gas_map, folded(p * 0.019 + 0.3)), far = texture(gas_map, folded(p * 0.0085 + 0.4));
				// the ground: black ash, paler where the wind has swept it, the beds of dead rivers and the salt of the lakes they fed
				vec4 l = texture(land, p / 72.0 + 0.5 + (b.rg - 0.5) * 0.0011); float swept = smoothstep(0.42, 0.72, 0.5 * a.r + 0.5 * far.x), salt = smoothstep(0.02, 0.30, l.g) * (0.55 + 0.45 * smoothstep(0.35, 0.65, a.r)), shore = 1.0 - 0.35 * smoothstep(0.35, 0.0, abs(fract(l.g * 5.0) - 0.5)) * (1.0 - l.g);
				vec3 ground = mix(vec3(0.0062, 0.0060, 0.0064), vec3(0.0135, 0.0128, 0.0125), 0.5 * l.a + 0.5 * swept * (0.4 + 0.9 * b.r)); float behind = smoothstep(9.0, 19.0, max(p.y, p.x)); ground = mix(ground, vec3(0.022, 0.0215, 0.021), 0.35 * salt); ground = mix(ground, ground * 1.9 + vec3(0.115, 0.120, 0.124) * (0.75 * salt * shore + 0.6 * l.r) * (0.45 + 0.9 * b.r), behind); // whoever turns round to where no fire is still sees that rivers ran here; // burnt out: one dark ground, so that the ships, the rim and the fire are all there is to see
				float under = 1.0 - 0.38 * exp(-dot(p, p) / 420.0), light = 0.05 + 2.1 * clamp(nl, 0.0, 1.0) + 0.45 * (3.2 * (l.b - 0.5) + 2.2 * (a.r - texture(grain, (p + vec2(day_from.x, -day_from.z) * 0.10) * 0.043).r) + 0.9 * (b.r - texture(grain, (p + 0.03) * 0.27 + a.xy * 0.08).r)) * smoothstep(-0.1, 0.35, nl); light = max(light, 0.02);
				vec3 sun = vec3(1.0, 0.86, 0.58) * 1.55; c = under * ground * (sun * light * 1.35 + vec3(0.16, 0.16, 0.19) * 1.2);
				c = mix(c, vec3(0.060, 0.054, 0.044) * (sun * light * 0.75 + 0.05) * (0.35 + 1.1 * b.r), 0.85 * smoothstep(-1.1, -0.1, rim) * smoothstep(0.42, 0.62, b.r + 0.35 * smoothstep(-0.6, 0.0, rim))); // the rind, broken along the edge
				c *= mix(1.0, 0.16 + 0.30 * b.r, smoothstep(0.42, 0.16, lip + 0.30 * (b.r - 0.5))); // it breaks off there: a dark raw face
				// sulphur dust that blows over it
				vec2 blow = vec2(drift * 0.012, -drift * 0.004); vec2 wind = vec2(dot(p + blow, vec2(0.8, 0.6)), dot(p + blow, vec2(-0.6, 0.8)) + 0.7 * (g.x - 0.5)); float dust = smoothstep(0.46, 0.70, 0.62 * texture(grain, vec2(wind.x * 0.010, wind.y * 0.034) + 0.11).r + 0.38 * texture(grain, vec2(wind.x * 0.030, wind.y * 0.150) + 0.57).r) * (0.45 + 0.55 * b.r);
				c = mix(c, sulphur * vec3(1.0, 0.92, 0.85) * 0.26 * scatter * smoothstep(-0.05, 0.5, nl), clamp(dust * 0.10, 0.0, 0.2));
			}
			if (cut) c *= 0.66 * quiet; // the first look shows the stair; as soon as the ships have their names it is dark stone
			if (!cut || which == 0) c = at_work(c, (o + d * (cut ? a1 : t)) * cut_as[0], cut ? 1.0 : 0.0);
			c = mix(c, sulphur * (0.05 + 1.15 * pow(sun_side, 3.0)), air);
			ALBEDO = world_out(mix(halo, dusty(c, eye, d, smoothstep(0.55, 0.74, INV_VIEW_MATRIX[2].y) * (cut ? 0.35 : 1.0)), disc), FRAGCOORD.xy); ALPHA = 1.0;
		}
	}
}
