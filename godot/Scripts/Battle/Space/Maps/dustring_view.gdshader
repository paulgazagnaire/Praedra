// The ring of a desert world, as one looks down on it (The Dust Ring), in two layers that slide over one another: deep down the clean bands of the ring, thin dust one sees the world through; close under the ships torn streams of golden dust that run along the three banks and past their ends. Under the field both are flat, to the north they sink away towards the world. Kilometres in here.
// Worked out once for every dot of the picture (SpaceDots), in the sun; w: how much it covers. rings_sheet.gdshader lays it on and puts the ships' shadows on it.
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);   // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot
uniform sampler2D bands : repeat_disable, filter_linear_mipmap; // how much there is, how light it is, how golden, how torn (DustRing.Bands)
uniform vec2 bands_from = vec2(30.0, 92.0);
uniform sampler2D grain : repeat_enable, filter_linear_mipmap; // SpaceLook.Noise
uniform vec3 world = vec3(0.0, -26.0, -45.0);  // its middle
uniform float world_wide = 26.0;
uniform vec3 along = vec3(1.0, 0.0, 0.0);      // the way the ring runs, eastward
uniform vec3 own_along = vec3(1.0, 0.0, 0.0);  // the same on the field: whoever attacks here comes from the other side, and the world and its ring go round with the player, the banks do not (SpacePlace.Lies)
uniform float turned = 0.0;                    // 0: both the same; 1: he comes from the other side; 2: from the left or the right
uniform vec4 bend = vec4(-1.10, -1.0, 6.0, 0.62); // the height of the flat part; from where northward it sinks, till where ever steeper, and how steep then (DustRing.Sink)
uniform float far = 19.0;                      // from the world's middle to the middle of the field, along the ring's face
uniform float high = -0.22;                    // the flat part of the streams over it
uniform vec4 banks[3];                         // the three banks that hide ships: how far outward, half as broad, where the thin place is, half as long (DustRing.Banks)
uniform vec2 ends[3];                          // where each of them begins and ends along the ring
uniform float places = 1.0;                    // in the wide field the banks lie so many times as far apart
uniform vec3 shade_ink = vec3(0.012, 0.008, 0.005); // what lies in its own shadow; brown and gold: as over Charter, never orange, that is the enemy
uniform vec3 brown = vec3(0.128, 0.080, 0.044);
uniform vec3 gold = vec3(0.660, 0.408, 0.176);
uniform vec3 bone = vec3(0.440, 0.360, 0.245);
uniform vec3 dusk = vec3(0.092, 0.066, 0.088);      // the ring deep down is another stuff than the dust over it: grey stone in a violet dusk, so that one tells the two layers apart
uniform vec3 stone_ink = vec3(0.330, 0.268, 0.262);

float dice(vec2 c) { vec3 p = fract(vec3(c.xyx) * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
// from close by it is dust with single stones in it: one in every cell, or none; each has its sunny and its dark side. x how much of the spot it covers, y how light it is
vec2 stones(vec2 at, float size, float much, vec2 sunny) {
	vec2 u = at / size, c = floor(u); float a = dice(c), b = dice(c + 57.0), r = 0.08 + 0.30 * a * a * a; vec2 o = vec2(dice(c + 11.0), dice(c + 23.0)) * (1.0 - 2.4 * r) + 1.2 * r, e = u - c - o;
	return vec2(step(1.0 - clamp(much, 0.0, 0.85), dice(c + 91.0)) * smoothstep(r, r * 0.70, length(e)), (0.30 + 0.45 * b) * clamp(0.55 + 0.95 * dot(e / r, sunny), 0.12, 1.4));
}
float sink(float n, vec4 bend_) { float u = clamp(n - bend_.y, 0.0, bend_.z - bend_.y), each = bend_.w / (bend_.z - bend_.y); return each * u * u * 0.5 + bend_.w * max(n - bend_.z, 0.0); }
float slope(float n, vec4 bend_) { return bend_.w * clamp((n - bend_.y) / (bend_.z - bend_.y), 0.0, 1.0); }
float way(float n, vec4 bend_) { float each = bend_.w / (bend_.z - bend_.y), u = clamp(n - bend_.y, 0.0, bend_.z - bend_.y); return min(n, bend_.z) + each * each * (u * u * u + min(bend_.y, 0.0) * bend_.y * bend_.y) / 6.0 + max(n - bend_.z, 0.0) * sqrt(1.0 + bend_.w * bend_.w); }
// how far along the line of sight d a layer lies; x: how far, y: 0 where the line of sight passes over it, and little where it only grazes it, or its crest would stand there as a cut edge
vec2 hits(vec3 from, vec3 d, vec3 north, float flat_at, vec4 bend_) {
	float t = (flat_at - from.y) / min(d.y, -0.01), dn = dot(d, north), fn = dot(from, north), ok = 1.0;
	for (int i = 0; i < 5; i++) { float n = fn + dn * t, down = d.y + slope(n, bend_) * dn; ok = smoothstep(-0.03, -0.17, down); t -= (from.y + d.y * t - flat_at + sink(n, bend_)) / min(down, -0.02); }
	return vec2(t, ok * step(0.0, t));
}
// a place on a layer's face, laid flat: along it and away from the world's middle; and the same as metres would be counted in the ring (kilometres along it at the field, outward from the field's middle)
vec2 laid(vec3 p, vec3 north, vec4 bend_) { return vec2(dot(p, along), far - way(dot(p, north), bend_)); }
vec2 in_ring(vec2 l) { return vec2(atan(l.x, l.y) * far, length(l) - far); }
float swing(vec2 a) { return 0.26 * sin(a.x * 0.50 + a.y * 0.42 + 0.6) + 0.11 * sin(a.x * 1.13 - a.y * 0.70 + 2.1); } // DustRing.Swing
// a place in the ring (a) as the banks count it, so that the streams lie under them from whichever side the player comes. Past the field they swing back into the ring he sees; y: how much of them is left
vec2 as_banks(vec2 a, vec3 p, out float left) {
	left = 1.0; if (turned < 0.5) return a;
	float past = turned > 1.5 ? smoothstep(5.5, 11.0, length(p.xz) / places) : smoothstep(5.0, 24.0, length(p.xz) / places); vec2 g = in_ring(vec2(dot(p, own_along), far - dot(p, cross(vec3(0.0, 1.0, 0.0), own_along)))) / vec2(1.0, places); if (turned > 1.5) { left = 1.0 - past; return g; }
	return mix(g, -a, past);
}
float hill(float v, float at, float half_) { float e = (v - at) / half_; return exp(-e * e); }
vec3 ink(float light, float golden) { return mix(mix(shade_ink, brown, smoothstep(0.0, 0.42, light)), mix(bone, gold, golden), smoothstep(0.32, 0.95, light)); }

// The streams: how thick they are here (x), and how light (y). a: place in the ring; they swing with the banks
vec2 streams(vec2 a, vec2 sunny, float fine) {
	float off = a.y - swing(a) * smoothstep(5.2, 3.6, abs(a.y)) * smoothstep(9.0, 4.0, abs(a.x)), run = a.x + drift * 0.007; vec2 u = vec2(run / 26.0, off / 3.1), v = vec2(run / 11.0 + 0.37, off / 1.15); float n1 = texture(grain, u).r; v.y += 0.25 * (n1 - 0.5); float n2 = texture(grain, v).r, n3 = fine > 0.0 ? texture(grain, vec2(run / 4.6 + 0.71, off / 0.42 + 0.5 * n2)).r : 0.5;
	float lies = max(max(hill(off, 3.35, 0.70), hill(off, 0.33, 1.05)), max(hill(off, -2.7, 0.62), 0.70 * hill(off, 6.6, 0.50))), torn = 0.52 * n1 + 0.33 * n2 + 0.15 * n3, much = smoothstep(0.70 - 0.42 * lies, 1.10 - 0.42 * lies, torn + 0.10) * smoothstep(0.04, 0.35, lies);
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
	vec4 over = vec4(bend.x, 4.0 * places, 4.0 * places + 7.0, bend.w); // the streams stay flat under the whole field and sink only past it: if they sank with the ring they would lie 0.8 km under the northern bank, and in the picture beside it
	vec3 from = eye * KM, d = normalize(ray_0 + ray_x * at_dot.x + ray_y * at_dot.y), north = cross(vec3(0.0, 1.0, 0.0), along), d_x = normalize(ray_0 + ray_x * (at_dot.x + 1.0) + ray_y * at_dot.y), d_y = normalize(ray_0 + ray_x * at_dot.x + ray_y * (at_dot.y + 1.0));
	vec2 sunny = normalize(vec2(dot(sun_dir, along), -dot(sun_dir, north))), own_sunny = normalize(vec2(dot(sun_dir, own_along), -dot(sun_dir, cross(vec3(0.0, 1.0, 0.0), own_along)))); float left; float mid = dot(world - from, d), miss = length(world - from - d * mid), clear = 1.0 - smoothstep(world_wide, world_wide * 0.997, miss); // what lies behind the world is hidden
	vec3 light_in = sun_colour * 0.62, faint = vec3(0.004, 0.005, 0.008);

	// deep down: the ring itself
	vec2 hit = hits(from, d, north, bend.x, bend); vec3 p = from + d * hit.x, q = p - world; vec2 l = laid(p, north, bend), a = in_ring(l); a.y /= places; float front = hit.y * max(clear, step(hit.x, mid)), span = bands_from.y - bands_from.x;
	float r_x = length(laid(from + d_x * hits(from, d_x, north, bend.x, bend).x, north, bend)) - length(l), r_y = length(laid(from + d_y * hits(from, d_y, north, bend.x, bend).x, north, bend)) - length(l), wide = abs(r_x) + abs(r_y), near = smoothstep(0.30, 0.05, wide);
	float out_of = length(l) - world_wide, inner = smoothstep(0.1, 1.0, out_of), slant = clamp(-dot(d, normalize(vec3(0.0, 1.0, 0.0) + north * slope(dot(p, north), bend))), 0.10, 1.0), run = a.x + drift * 0.006, quiet = smoothstep(0.38, 0.62, texture(grain, vec2(run / 90.0, a.y / 11.0)).g); // here it is busy, there it lies still
	vec4 n1 = texture(grain, vec2(run / 60.0, a.y / 2.9)), n2 = texture(grain, vec2(run / 34.0 + 0.37, a.y / 0.95)); float bent = a.y + near * 0.16 * (n1.r - 0.5);
	vec4 b = textureGrad(bands, vec2((far + bent - bands_from.x) / span, 0.5), vec2(r_x / span, 0.0), vec2(r_y / span, 0.0)); float thread = 0.6 * n1.r + 0.4 * n2.r, strand = smoothstep(0.34, 0.66, thread), busy = near * b.a * (1.0 - 0.75 * quiet);
	float much = inner * b.r * 1.2 * mix(0.85, 0.15 + 1.5 * strand, busy), cover = 1.0 - exp(-much * 2.4 / slant), light = clamp(0.10 + 0.72 * b.g * mix(0.9, 0.45 + 0.85 * strand, busy), 0.0, 1.0); vec3 col = mix(mix(shade_ink * 0.8, dusk, smoothstep(0.0, 0.42, light)), mix(stone_ink, gold, 0.55 * b.b * b.b), smoothstep(0.32, 0.95, light)) * mix(0.62, 0.46, smoothstep(4.0, 6.0, abs(a.y))); float deep = smoothstep(0.8, 8.2, out_of), dim = clamp(mix(0.34, 0.97, deep) + 0.60 * (b.g - 0.58) * (1.0 - deep), 0.10, 0.97) * smoothstep(1.06, 1.02, miss / world_wide) * step(hit.x, mid) * inner; col = mix(vec3(0.0085, 0.0062, 0.0080), col, clamp(cover / max(dim, cover), 0.0, 1.0)); cover = max(cover, dim); // before the bright world the thinnest dust still counts: near the world one sees it through the ring, band by band, under the field there is a hint of it left
	float behind = dot(q, sun_dir), aside = length(q - sun_dir * behind) - world_wide, night = smoothstep(1.2, -1.2, aside) * smoothstep(0.0, -2.0, behind); // the world's shadow on its ring, away from the sun, with a soft edge
	float lee = 1.0 - 0.75 * streams(as_banks(in_ring(l + sunny * (high - bend.x) * length(sun_dir.xz) / sun_dir.y) / vec2(1.0, places), p + sun_dir * (high - bend.x) / sun_dir.y, left), own_sunny, 0.0).x * left, shade = mix(1.0, shade_on_gas(p.xz / KM + sun_dir.xz / sun_dir.y * (gas_y - p.y / KM)), smoothstep(5.0, 2.0, abs(p.y))); // the streams' shadow on it, and that of the banks
	vec3 lit = col * light_in * mix(1.0, 0.34, night) * mix(0.14, 1.0, shade * lee) + col * faint; float all = clamp(cover, 0.0, 1.0) * front; lit *= all;

	// close under the ships: the streams
	hit = hits(from, d, north, high, over); p = from + d * hit.x; front = hit.y * max(clear, step(hit.x, mid)); l = laid(p, north, over); a = as_banks(in_ring(l) / vec2(1.0, places), p, left); float px = length(fwidth(p.xz)); front *= smoothstep(-0.10, -0.30, d.y + slope(dot(p, north), over) * dot(d, north)); // seen from the edge they would be one straight line across the world
	if (front > 0.0 && abs(a.y) < 9.0) {
		vec2 here = p.xz / KM; vec4 road = vec4(0.0); if (abs(p.y) < 3.0) { road = field_dent(here); if (road.b > 0.0) { float rag = texture(grain, p.xz * 0.9).r - 0.5; road = field_dent(here + own_along.xz * road.b * 1.4 * rag); } road.r = min(road.r, 1.0); road.g = min(road.g, 1.0); } // where a hull flew the dust is open, and what it pushed aside lies beside its road; the thin violet dust of the lanes hardly shows it, or it is a dark stain behind every ship
		vec2 m = streams(a, own_sunny, smoothstep(0.30, 0.10, px)); slant = clamp(-dot(d, normalize(vec3(0.0, 1.0, 0.0) + north * slope(dot(p, north), over))), 0.10, 1.0);
		float gilt = hides(a), open = mix(0.28, 0.62, gilt), thick = (m.x + 0.06 * gilt * road.g) * (1.0 + open * road.g) * (1.0 - open * road.r), c = 1.0 - exp(-thick * 1.5 / slant); light = clamp(m.y + 0.12 * open * road.g, 0.0, 1.0); col = mix(mix(mix(shade_ink, dusk, smoothstep(0.0, 0.42, light)), stone_ink * 0.62, smoothstep(0.32, 0.95, light)), ink(light, 0.85), gilt); c *= mix(0.56, 1.0, gilt);
		float grainy = smoothstep(0.050, 0.020, px); if (grainy > 0.0) { vec2 on = vec2(a.x + drift * 0.007, a.y); vec2 g1 = stones(on + 1.3, 0.060, 0.10 + thick * 0.45, own_sunny), g2 = stones(on * 1.07 + 8.1, 0.027, 0.10 + thick * 0.8, own_sunny); float solid = max(g1.x, g2.x * 0.9) * (1.0 - road.r) * grainy; c = max(c, solid * 0.85); col = mix(col, bone * 0.9 * mix(g2.y, g1.y, step(g2.x * 0.9, g1.x)), solid); }
		vec3 fire = field_light(here).rgb * smoothstep(1.2, 0.3, abs(p.y)); float sun = mix(1.0, shade_on_gas(here + sun_dir.xz / sun_dir.y * (gas_y - p.y / KM)), smoothstep(3.0, 0.2, abs(p.y))); c *= front * left * smoothstep(17.0, 8.0, abs(a.x));
		vec3 own = col * (light_in * 0.13 + faint + fire * 0.8); lit = mix(lit, mix(own, col * (light_in + faint + fire * 0.8), sun), c); all = 1.0 - (1.0 - all) * (1.0 - c);
	}
	COLOR = vec4(lit / max(all, 1e-4), all);
}
