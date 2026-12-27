// The ring of a desert world, as one looks down on it (The Dust Ring): thin dust one sees the world through, drawn out in threads along its way, thick only in its bands. It is flat 160 m under the ships, and to the north it sinks away towards the world. Kilometres in here.
// Worked out once for every dot of the picture (SpaceDots), twice side by side: left in the shadow of the ships, right in the sun; w: how much it covers. rings_sheet.gdshader lays it on.
shader_type canvas_item;
render_mode blend_disabled, unshaded;
#include "res://Scripts/Battle/Space/space_common.gdshaderinc"
#include "res://Scripts/Battle/Space/space_gas_colour.gdshaderinc"
#include "res://Scripts/Battle/Space/space_shade.gdshaderinc"
uniform vec3 eye = vec3(0.0, 200.0, 150.0);   // units
uniform vec3 ray_0; uniform vec3 ray_x; uniform vec3 ray_y; // the line of sight of the picture's upper left corner, and how it changes to the right and down, for a dot
uniform float half_wide = 960.0;              // dots across one of the two pictures
uniform sampler2D bands : repeat_disable, filter_linear_mipmap; // how much there is, how light it is, how golden, how torn (DustRing.Bands)
uniform vec2 bands_from = vec2(30.0, 92.0);
uniform sampler2D grain : repeat_enable, filter_linear_mipmap; // SpaceLook.Noise
uniform vec3 world = vec3(0.0, -26.0, -45.0);  // its middle
uniform float world_wide = 26.0;
uniform vec3 along = vec3(1.0, 0.0, 0.0);      // the way the ring runs, eastward
uniform vec4 bend = vec4(-0.16, -1.0, 6.0, 0.62); // the height of the flat part; from where northward it sinks, till where ever steeper, and how steep then (DustRing.Sink)
uniform float far = 19.0;                      // from the world's middle to the middle of the field, along the ring's face
uniform float places = 1.0;                    // in the wide field the banks lie so many times as far apart
uniform vec3 shade_ink = vec3(0.020, 0.015, 0.011); // what lies in its own shadow; brown and gold: as over Charter, never orange, that is the enemy
uniform vec3 brown = vec3(0.150, 0.114, 0.078);
uniform vec3 gold = vec3(0.560, 0.420, 0.235);
uniform vec3 bone = vec3(0.430, 0.370, 0.285);

float dice(vec2 c) { vec3 p = fract(vec3(c.xyx) * 0.1031); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
// from close by it is dust with single stones in it: one in every cell, or none; each has its sunny and its dark side. x how much of the spot it covers, y how light it is
vec2 stones(vec2 at, float size, float much, vec2 sunny) {
	vec2 u = at / size, c = floor(u); float a = dice(c), b = dice(c + 57.0), r = 0.08 + 0.30 * a * a * a; vec2 o = vec2(dice(c + 11.0), dice(c + 23.0)) * (1.0 - 2.4 * r) + 1.2 * r, e = u - c - o;
	return vec2(step(1.0 - clamp(much, 0.0, 0.85), dice(c + 91.0)) * smoothstep(r, r * 0.70, length(e)), (0.30 + 0.45 * b) * clamp(0.55 + 0.95 * dot(e / r, sunny), 0.12, 1.4));
}
float sink(float n) { float u = clamp(n - bend.y, 0.0, bend.z - bend.y), each = bend.w / (bend.z - bend.y); return each * u * u * 0.5 + bend.w * max(n - bend.z, 0.0); }
float slope(float n) { return bend.w * clamp((n - bend.y) / (bend.z - bend.y), 0.0, 1.0); }
float way(float n) { float each = bend.w / (bend.z - bend.y), u = clamp(n - bend.y, 0.0, bend.z - bend.y); return min(n, bend.z) + each * each * (u * u * u + bend.y * bend.y * bend.y) / 6.0 + max(n - bend.z, 0.0) * sqrt(1.0 + bend.w * bend.w); }
// how far along the line of sight d the ring's face lies; x: how far, y: 0 where the line of sight passes over it
vec2 hits(vec3 from, vec3 d, vec3 north) {
	float t = (bend.x - from.y) / min(d.y, -0.01), dn = dot(d, north), fn = dot(from, north), ok = 1.0;
	for (int i = 0; i < 5; i++) { float n = fn + dn * t, down = d.y + slope(n) * dn; ok = step(down, -0.02); t -= (from.y + d.y * t - bend.x + sink(n)) / min(down, -0.02); }
	return vec2(t, ok * step(0.0, t));
}
// a place on the ring's face, laid flat: along it and away from the world's middle
vec2 laid(vec3 p, vec3 north) { return vec2(dot(p, along), far - way(dot(p, north))); }

void fragment() {
	const float KM = 0.045; vec2 at_dot = FRAGCOORD.xy; bool sunny_one = at_dot.x > half_wide; if (sunny_one) at_dot.x -= half_wide;
	vec3 from = eye * KM, d = normalize(ray_0 + ray_x * at_dot.x + ray_y * at_dot.y), north = cross(vec3(0.0, 1.0, 0.0), along); vec2 hit = hits(from, d, north); vec3 p = from + d * hit.x, q = p - world, n = normalize(vec3(0.0, 1.0, 0.0) + north * slope(dot(p, north)));
	vec2 l = laid(p, north); float r = length(l), s = atan(l.x, l.y) * far;
	vec3 d_x = normalize(ray_0 + ray_x * (at_dot.x + 1.0) + ray_y * at_dot.y), d_y = normalize(ray_0 + ray_x * at_dot.x + ray_y * (at_dot.y + 1.0)); float r_x = length(laid(from + d_x * hits(from, d_x, north).x, north)) - r, r_y = length(laid(from + d_y * hits(from, d_y, north).x, north)) - r, wide = abs(r_x) + abs(r_y);
	float mid = dot(world - from, d), miss = length(world - from - d * mid), front = hit.y * (1.0 - smoothstep(world_wide, world_wide * 0.997, miss) * step(mid, hit.x)); // what lies behind the world is hidden
	float slant = clamp(-dot(d, n), 0.10, 1.0), span = bands_from.y - bands_from.x, bent = (r - far) / places;
	float run = s + drift * 0.006; vec4 n1 = texture(grain, vec2(run / 31.0, bent / 2.9)), n2 = texture(grain, vec2(run / 17.0 + 0.37, bent / 0.95)), n3 = texture(grain, vec2(run / 9.0 + 0.71, bent / 0.33));
	float near = smoothstep(0.30, 0.05, wide); bent += near * (0.22 * (n1.r - 0.5) + 0.12 * (n2.r - 0.5)); // torn sides
	vec4 b = textureGrad(bands, vec2((far + bent - bands_from.x) / span, 0.5), vec2(r_x / span, 0.0), vec2(r_y / span, 0.0));
	float thread = 0.45 * n1.r + 0.33 * n2.r + 0.22 * n3.r, strand = smoothstep(0.34, 0.66, thread), heap = smoothstep(0.30, 0.70, texture(grain, vec2(run / 7.5, bent / 3.9 + 0.2)).g);
	float much = b.r * 1.2 * mix(1.0, (0.12 + 1.5 * strand) * (0.55 + 0.8 * heap), b.a * near + 0.25 * (1.0 - near));
	vec4 road = vec4(0.0); float flat_here = smoothstep(4.0, 2.0, abs(p.y)); // where a hull flew the dust is open, and what it pushed aside lies beside its road
	if (flat_here > 0.0) { vec2 here = (from + d * ((bend.x - from.y) / d.y)).xz / KM; road = field_dent(here); if (road.b > 0.0) road = field_dent(here + along.xz * road.b * (1.4 * (n2.g - 0.5) + 1.6 * (n3.r - 0.5))); road.r = min(road.r, 1.0) * flat_here; road.g = min(road.g, 1.0) * flat_here; }
	much = (much + 0.06 * road.g) * (1.0 + 1.2 * road.g) * (1.0 - 0.97 * road.r); float cover = 1.0 - exp(-much * 2.4 / slant);
	// lit where a strand rises towards the sun, dark behind it
	vec2 sunny = normalize(vec2(dot(sun_dir, along), dot(sun_dir, normalize(q)))); float up = 0.45 * texture(grain, vec2(run / 31.0, bent / 2.9) + sunny * vec2(0.010, 0.050)).r + 0.33 * texture(grain, vec2(run / 17.0 + 0.37, bent / 0.95) + sunny * vec2(0.012, 0.060)).r + 0.22 * texture(grain, vec2(run / 9.0 + 0.71, bent / 0.33) + sunny * vec2(0.014, 0.070)).r;
	float light = clamp(0.12 + 0.62 * b.g * (0.45 + 0.85 * strand) + 1.7 * (thread - up) * near + 0.35 * road.g, 0.0, 1.0); vec3 pale = mix(bone, gold, b.b), col = mix(mix(shade_ink, brown, smoothstep(0.0, 0.42, light)), pale, smoothstep(0.34, 0.95, light));
	float px = max(length(fwidth(p.xz)), 1e-5), grainy = smoothstep(0.050, 0.020, px) * smoothstep(3.0, 1.0, abs(p.y));
	if (grainy > 0.0) { vec2 on = vec2(run, r); vec2 g1 = stones(on + 1.3, 0.060, much * 0.55, sunny), g2 = stones(on * 1.07 + 8.1, 0.027, much * 1.0, sunny); float solid = max(g1.x, g2.x * 0.9) * (1.0 - road.r) * grainy; cover = max(cover, solid * 0.85); col = mix(col, bone * 0.9 * mix(g2.y, g1.y, step(g2.x * 0.9, g1.x)), solid); }
	// the world's shadow on its ring, away from the sun, with a soft edge
	float behind = dot(q, sun_dir), aside = length(q - sun_dir * behind) - world_wide; float night = smoothstep(1.2, -1.2, aside) * smoothstep(0.0, -2.0, behind);
	vec3 light_in = sun_colour * 0.62, dark = col * (light_in * 0.16 + vec3(0.004, 0.005, 0.008)), lit = col * light_in * mix(1.0, 0.05, night) + col * vec3(0.004, 0.005, 0.008);
	vec2 g = p.xz / KM; vec3 fire = field_light(g).rgb * smoothstep(1.2, 0.3, abs(p.y)); dark += col * fire * 0.8; lit += col * fire * 0.8;
	float shade = mix(1.0, shade_on_gas(g + sun_dir.xz / sun_dir.y * (gas_y - p.y / KM)), smoothstep(3.0, 0.2, abs(p.y)));
	COLOR = vec4(sunny_one ? mix(dark, lit, shade) : dark, clamp(cover, 0.0, 1.0) * front);
}
