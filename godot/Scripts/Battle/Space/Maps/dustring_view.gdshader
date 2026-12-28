// The ring of a desert world with the fight in it (The Dust Ring): the ring itself, level to its far edge and with its planet in the same plane (ring_ground.gdshaderinc), and close under the ships torn streams of golden dust that run along the three banks and past their ends. Kilometres in here.
// Worked out once for every dot of the picture (SpaceDots), in the sun; w: how much it covers. rings_sheet.gdshader lays it on and puts the ships' shadows on it.
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
#include "res://Scripts/Battle/Space/ring_ground.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);   // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot
uniform sampler2D grain : repeat_enable, filter_linear_mipmap; // SpaceLook.Noise
uniform vec3 along = vec3(1.0, 0.0, 0.0);      // the way the banks run, eastward
uniform vec3 own_along = vec3(1.0, 0.0, 0.0);  // the same on the field: whoever attacks here comes from the other side, and the world and its ring go round with the player, the banks do not (SpacePlace.Lies)
uniform float turned = 0.0;                    // 0: both the same; 1: he comes from the other side; 2: from the left or the right
uniform float far = 21.0;                      // the middle that the banks and their streams swing round, so far from the middle of the field
uniform float high = -0.22;                    // the flat part of the streams over it
uniform vec4 banks[3];                         // the three banks that hide ships: how far outward, half as broad, where the thin place is, half as long (DustRing.Banks)
uniform vec2 ends[3];                          // where each of them begins and ends along the ring
uniform float places = 1.0;                    // in the wide field the banks lie so many times as far apart
uniform float stone_dark = 1.0;               // how dark the shadow of a boulder is on the ring: the sun stands so low that it falls far from its stone and belongs to nothing
uniform float veil_light = 0.62;              // how light the streams close under the ships are in the sun
uniform vec3 shade_ink = vec3(0.012, 0.008, 0.005); // what lies in its own shadow; brown and gold: as over Charter, never orange, that is the enemy
uniform vec3 brown = vec3(0.128, 0.080, 0.044);
uniform vec3 gold = vec3(0.660, 0.408, 0.176);
uniform vec3 bone = vec3(0.440, 0.360, 0.245);
uniform vec3 dusk = vec3(0.100, 0.076, 0.060);      // the thin dust of the lanes: the ring's own sand, never the gold of the banks
uniform vec3 stone_ink = vec3(0.470, 0.385, 0.285);

float dice(vec2 c) { vec3 p = fract(vec3(c.xyx) * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
// from close by it is dust with single stones in it: one in every cell, or none; each has its sunny and its dark side. x how much of the spot it covers, y how light it is
vec2 stones(vec2 at, float size, float much, vec2 sunny) {
	vec2 u = at / size, c = floor(u); float a = dice(c), b = dice(c + 57.0), r = 0.08 + 0.30 * a * a * a; vec2 o = vec2(dice(c + 11.0), dice(c + 23.0)) * (1.0 - 2.4 * r) + 1.2 * r, e = u - c - o;
	return vec2(step(1.0 - clamp(much, 0.0, 0.85), dice(c + 91.0)) * smoothstep(r, r * 0.70, length(e)), (0.30 + 0.45 * b) * clamp(0.55 + 0.95 * dot(e / r, sunny), 0.12, 1.4));
}
vec2 laid(vec3 p, vec3 north) { return vec2(dot(p, along), far - dot(p, north)); } // a place from the middle the banks swing round: along them, outward
vec2 in_ring(vec2 l) { return vec2(atan(l.x, l.y) * far, length(l) - far); }
float swing(vec2 a) { return rg_swings(a); } // DustRing.Swing
// a place in the ring (a) as the banks count it, so that the streams lie under them from whichever side the player comes. Past the field they swing back into the ring he sees; y: how much of them is left
vec2 as_banks(vec2 a, vec3 p, out float left) {
	left = 1.0; if (turned < 0.5) return a;
	float past = turned > 1.5 ? smoothstep(5.5, 11.0, length(p.xz) / places) : smoothstep(5.0, 24.0, length(p.xz) / places); vec2 g = in_ring(vec2(dot(p, own_along), far - dot(p, cross(vec3(0.0, 1.0, 0.0), own_along)))) / places; if (turned > 1.5) { left = 1.0 - past; return g; }
	return mix(g, -a, past);
}
float hill(float v, float at, float half_) { float e = (v - at) / half_; return exp(-e * e); }
vec3 ink(float light, float golden) { return mix(mix(shade_ink, brown, smoothstep(0.0, 0.42, light)), mix(bone, gold, golden), smoothstep(0.32, 0.95, light)); }

// The streams: how thick they are here (x), and how light (y). a: place in the ring; they swing with the banks
vec2 streams(vec2 a, vec2 sunny, float fine) {
	float off = a.y - swing(a), run = a.x + drift * 0.007, lies = max(max(hill(off, 3.35, 0.70), hill(off, 0.33, 1.05)), hill(off, -2.7, 0.62)); if (lies < 0.04) return vec2(0.0, 0.2); vec2 u = vec2(run / 26.0, off / 3.1), v = vec2(run / 11.0 + 0.37, off / 1.15); float n1 = texture(grain, u).r; v.y += 0.25 * (n1 - 0.5); float n2 = texture(grain, v).r, n3 = fine > 0.0 ? texture(grain, vec2(run / 4.6 + 0.71, off / 0.42 + 0.5 * n2)).r : 0.5;
	float torn = 0.52 * n1 + 0.33 * n2 + 0.15 * n3, much = smoothstep(0.70 - 0.42 * lies, 1.10 - 0.42 * lies, torn + 0.10) * smoothstep(0.04, 0.35, lies);
	float up = 0.52 * texture(grain, u + sunny * vec2(0.012, 0.060)).r + 0.33 * texture(grain, v + sunny * vec2(0.014, 0.090)).r + 0.15 * n3; return vec2(much, clamp(0.20 + 0.20 * much + 3.4 * (torn - up) + 0.5 * (n3 - 0.5), 0.0, 1.0));
}

// 1 where one of the three banks lies; in their thin places, past their ends and in the streams beside them 0: only dust that hides a ship is golden
float hides(vec2 a) {
	float off = a.y - swing(a), m = 0.0, along_it = a.x + 1.5 * (texture(grain, vec2(a.x / 5.5 + 0.2, off / 0.55)).r - 0.5); // gold and violet run into one another in long threads, not along a line across the stream
	for (int i = 0; i < 3; i++) m = max(m, smoothstep(banks[i].y + 0.45, banks[i].y + 0.05, abs(off - banks[i].x)) * smoothstep(banks[i].w - 0.45, banks[i].w + 0.25, abs(along_it - banks[i].z)) * smoothstep(ends[i].x - 0.1, ends[i].x + 0.9, along_it) * smoothstep(ends[i].y + 0.1, ends[i].y - 0.9, along_it));
	return m;
}

void fragment() {
	const float KM = 0.045; vec2 at_dot = FRAGCOORD.xy;
	vec3 from = eye * KM, d = normalize(ray_0 + ray_x * at_dot.x + ray_y * at_dot.y), north = vec3(along.z, 0.0, -along.x), d_x = normalize(ray_0 + ray_x * (at_dot.x + 1.0) + ray_y * at_dot.y), d_y = normalize(ray_0 + ray_x * at_dot.x + ray_y * (at_dot.y + 1.0));
	vec2 own_sunny = normalize(vec2(dot(sun_dir, own_along), -dot(sun_dir, cross(vec3(0.0, 1.0, 0.0), own_along)))); float left; vec3 light_in = sun_colour * veil_light, faint = vec3(0.004, 0.005, 0.008);

	// the ring itself, and on it the shadows of the streams, the banks and the boulders
	vec3 lit; float all; ring_ground(from, d, d_x, d_y, false, lit, all); vec2 hit = rg_hits(from, d); vec3 p = from + d * hit.x; vec2 a;
	float near = smoothstep(17.0, 9.0, length(p.xz)) * hit.y, sunny = near > 0.0 ? rg_sun(rg_laid(p)) : 0.0; if (sunny > 0.01) { // in the planet's shadow there is no other
		vec3 q = p + sun_dir * ((high - p.y) / sun_dir.y); a = as_banks(in_ring(laid(q, north)) / places, q, left);
		float lee = 1.0 - 0.75 * streams(a, own_sunny, 0.0).x * left, shade = mix(1.0, shade_on_gas(p.xz / KM + sun_dir.xz / sun_dir.y * (gas_y - p.y / KM)), stone_dark); lit *= mix(1.0, mix(0.34, 1.0, lee * mix(1.0, shade, sunny)), near * smoothstep(0.01, 0.20, sunny));
	}
	lit *= all;

	// close under the ships: the streams
	p = from + d * (high - from.y) / min(d.y, -0.01); a = as_banks(in_ring(laid(p, north)) / places, p, left); float px = length(fwidth(p.xz)), front = smoothstep(-0.10, -0.30, d.y); // seen from the edge they would be one straight line across the world
	if (front * left > 0.0 && abs(a.x) < 30.0 && a.y > -8.0 && a.y < 9.0) {
		vec2 here = p.xz / KM; vec4 road = vec4(0.0); if (abs(p.y) < 3.0) { road = field_dent(here); if (road.b > 0.0) { float rag = texture(grain, p.xz * 0.9).r - 0.5; road = field_dent(here + own_along.xz * road.b * 1.4 * rag); } road.r = min(road.r, 1.0); road.g = min(road.g, 1.0); } // where a hull flew the dust is open, and what it pushed aside lies beside its road; the thin violet dust of the lanes hardly shows it, or it is a dark stain behind every ship
		vec2 m = streams(a, own_sunny, smoothstep(0.30, 0.10, px));
		float slant = clamp(-d.y, 0.10, 1.0), gilt = hides(a), open = mix(0.28, 0.62, gilt), thick = (m.x + 0.06 * gilt * road.g) * (1.0 + open * road.g) * (1.0 - open * road.r), c = 1.0 - exp(-thick * 1.5 / slant); float light = clamp(m.y + 0.12 * open * road.g, 0.0, 1.0); vec3 col = mix(mix(mix(shade_ink, dusk, smoothstep(0.0, 0.42, light)), stone_ink * 0.62, smoothstep(0.32, 0.95, light)), ink(light, 0.85), gilt); c *= mix(0.40, 1.0, gilt);
		float grainy = smoothstep(0.050, 0.020, px); if (grainy > 0.0) { vec2 on = vec2(a.x + drift * 0.007, a.y); vec2 g1 = stones(on + 1.3, 0.060, 0.10 + thick * 0.45, own_sunny), g2 = stones(on * 1.07 + 8.1, 0.027, 0.10 + thick * 0.8, own_sunny); float solid = max(g1.x, g2.x * 0.9) * (1.0 - road.r) * grainy; c = max(c, solid * 0.85); col = mix(col, bone * 0.9 * mix(g2.y, g1.y, step(g2.x * 0.9, g1.x)), solid); }
		vec3 fire = field_light(here).rgb * smoothstep(1.2, 0.3, abs(p.y)); fire *= mix(vec3(1.0), vec3(0.42, 0.46, 0.62), gilt); fire /= 1.0 + max(fire.r, max(fire.g, fire.b)) / 1.1; /* on golden dust a fire would be the enemy's orange, and brighter than the ship that burns: less of it there, and nowhere more than so much */ float sun = rg_sun(rg_laid(p)) * mix(1.0, shade_on_gas(here + sun_dir.xz / sun_dir.y * (gas_y - p.y / KM)), smoothstep(3.0, 0.2, abs(p.y))); c *= front * left * mix(smoothstep(30.0, 12.0, abs(a.x)), 1.0, smoothstep(11.0, 6.0, abs(a.x))) * smoothstep(-8.0, -4.5, a.y);
		vec3 own = col * (light_in * mix(0.05, 0.13, rg_sun(rg_laid(p))) + faint + fire * 0.8); lit = mix(lit, mix(own, col * (light_in + faint + fire * 0.8), sun), c); all = 1.0 - (1.0 - all) * (1.0 - c);
	}
	COLOR = vec4(lit / max(all, 1e-4), all);
}
