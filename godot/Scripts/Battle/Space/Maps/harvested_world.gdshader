// The Harvested World: black ash under sulphur air, and across all of it the cuts of the machine, side by side, some forty kilometres of them: steps down to a floor where thin lines still glow. The cuts are really deep:
// a line of sight goes down into them until it meets a step.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://Scripts/Battle/Space/world_common.gdshaderinc"
uniform vec2 across = vec2(0.86, -0.51);   // on the map: from one cut to the next
uniform vec4 cuts[12];                     // middle (km from the map's middle, across), half its width, from, to (km along)
uniform int cut_n = 0;
uniform sampler2D land : repeat_disable, filter_linear_mipmap; // SpaceWorld.Drained, 72 km of it: beds, what lay under water, light on the slopes, height
uniform vec3 sulphur = vec3(0.68, 0.535, 0.115);
uniform float deep = 1.7;                  // km
uniform float steps = 6.0;
uniform vec2 machine = vec2(0.0);           // where it works, across and along (km): dust stands over it
uniform float field = 0.0;                 // km from the middle of the field to where the haze under the fight begins to open; 0: no haze
uniform sampler2D scar : repeat_disable, filter_linear; // where the town in the middle came out of the ground: how far inside, and the way inwards (Harvested.ScarMap)
uniform vec3 scar_at = vec3(0.0);          // its middle and the side of its picture (km)
uniform float scar_deep = 1.10;            // km
void vertex() { v_dir = world_ray(VERTEX.xy, PROJECTION_MATRIX, INV_VIEW_MATRIX); POSITION = world_place(VERTEX.xy); }

// how far inside a cut a place lies: 0 at its rim, 1 in its middle
float inside(vec2 q, vec4 cut, float wob) { float s = (cut.y - abs(q.x - cut.x + wob)) / cut.y, e = min(q.y - cut.z, cut.w - q.y) / cut.y; return min(s, e + 0.25 * wob); }
// and how deep the ground lies there (km)
float down(float x) { if (x <= 0.0) return 0.0; float f = min(x * 1.45, 1.0) * steps, i = floor(f); return deep * min((i + smoothstep(0.0, 0.30, f - i)) / steps, 1.0); }

// The scar: the same for it. Its walls are the sides of the town that hangs above it, layer under layer, each a little further in
vec3 torn(vec2 p) { vec3 s = textureLod(scar, (p - scar_at.xy) / scar_at.z + 0.5, 0.0).rgb; return vec3((s.r - 0.55) * 6.0, s.gb * 2.0 - 1.0); }
float sunk(vec2 p) {
	float x = torn(p).x; if (x <= 0.0) return 0.0; float f = min((x + 0.30 * (textureLod(grain, p * 0.16, 0.0).r - 0.5) + 0.22 * (textureLod(grain, p * 0.55, 0.0).r - 0.5)) / 0.50, 1.0) * 6.0, i = floor(f); if (f <= 0.0) return 0.0;
	return scar_deep * (min((i + smoothstep(0.0, 0.42, f - i)) / 6.0, 1.0) + 0.10 * (textureLod(grain, p * 0.11, 0.0).r - 0.5) * smoothstep(0.5, 0.8, x));
}
// the layers of this ground, from the old fields (0) down to where it glows (1): dark and pale ones, one thin bright one near the top, charred below
vec3 layers(float at, float rough) {
	vec3 rock = mix(vec3(0.050, 0.043, 0.036), vec3(0.150, 0.124, 0.090), fract(sin(floor(at * 13.0) * 91.7) * 437.5)) * (0.65 + 0.7 * rough); rock = mix(rock, vec3(0.36, 0.29, 0.155), (1.0 - smoothstep(0.018, 0.040, abs(at - 0.17))) * 0.85);
	return mix(rock, vec3(0.046, 0.021, 0.015) * (0.6 + 0.8 * rough), smoothstep(0.42, 0.70, at));
}
// what one sees there from the ground at p along way (km sideways for each km down); w: how much of the scar
vec4 scarred(vec2 p, vec2 way, float px) {
	float h0 = 0.0, h1 = scar_deep * 1.06; for (int i = 1; i <= 20; i++) { float h = scar_deep * 1.06 * float(i) / 20.0; if (sunk(p + way * h) <= h) { h1 = h; break; } h0 = h; }
	for (int i = 0; i < 5; i++) { float h = 0.5 * (h0 + h1); if (sunk(p + way * h) <= h) h1 = h; else h0 = h; }
	if (h1 < 0.03) return vec4(0.0);
	vec2 at = p + way * h1; vec3 s = torn(at); float t = h1 / scar_deep, run = dot(at, vec2(-s.z, s.y)); vec2 sun = vec2(day_from.x, day_from.z); float rise = day_from.y / length(sun); sun = normalize(sun);
	float open = 1.0; for (int i = 1; i <= 6; i++) { float l = 0.12 + 0.42 * float(i); open = min(open, 1.0 - smoothstep(0.0, 0.16, (h1 - l * rise) - sunk(at + sun * l))); } // does the sun reach it
	vec4 a = texture(grain, at * 0.35), b = texture(grain, vec2(run * 0.5, h1 * 3.1)); float wall = 1.0 - smoothstep(0.86, 0.97, t), bent = t + 0.035 * (textureLod(gas_map, vec2(run * 0.09, 0.37), 1.0).x - 0.5) + 0.012 * (b.r - 0.5);
	float band = bent * 13.0, n = floor(band), one = fract(sin(n * 91.7) * 437.5), seam = 1.0 - smoothstep(0.0, 0.16, abs(fract(band) - 0.5) - 0.02);
	vec3 rock = mix(layers(bent, b.g), vec3(0.040, 0.015, 0.009) * (0.4 + a.r), 1.0 - wall);
	float face = clamp(dot(s.yz, sun), 0.0, 1.0) * wall + 0.5 * (1.0 - wall); vec3 c = rock * (vec3(1.0, 0.86, 0.58) * 2.7 * face * open + vec3(0.42, 0.34, 0.22) * mix(1.0, 0.45, t) * mix(0.25, 1.0, wall));
	float vein = textureLod(gas_map, at * 0.045 + 0.21, 1.0).z * smoothstep(0.40, 0.66, textureLod(gas_map, at * 0.07 + 0.5, 1.5).x), hot = smoothstep(0.45, 0.8, bent); c += vec3(0.62, 0.035, 0.011) * hot * (seam * wall * smoothstep(0.38, 0.62, b.r) * (0.4 + one) + (1.0 - wall) * smoothstep(0.30, 0.85, vein)) * 0.6 + vec3(0.022, 0.003, 0.0015) * hot;
	return vec4(c, 1.0);
}

// Dust hangs between the fight and the ground, so that the eye stays with the ships (order 160): two layers of long streams along one wind, one far under the other, with wide gaps; they slide across each other as the camera moves. The world stays to be seen: a thin veil makes it quieter, and only the heart of a stream covers it.
const vec2 WIND = vec2(0.985, 0.173);
// how thick the dust is there (km east and south of the middle of the field), and how much sun it has: one stream near, right under the middle; two far below, north and south of it, so that from every side one of them lies behind the fight. The pattern of the gas is read blurred: no ridge and no outline is left
vec2 stream(vec2 q, vec2 sun, float low) {
	vec2 n = vec2(-WIND.y, WIND.x), w = vec2(dot(q, WIND), dot(q, n)); float side = w.y < 0.0 ? -1.0 : 1.0, wide = mix(1.7, 2.8, low), v = mix(w.y, abs(w.y) - 9.5, low) + mix(1.1, 1.7, low) * (sin(w.x * 0.15 + 1.1 + 2.1 * low + 1.7 * side * low) + 0.45 * sin(w.x * 0.37 + 0.6 + side * low));
	vec2 p = vec2(w.x - drift * mix(0.028, 0.016, low), w.y) * mix(vec2(0.017, 0.050), vec2(0.0110, 0.033), low) + vec2(0.31, 0.77) * low; float torn = 0.66 * textureLod(gas_map, p, 2.2).x + 0.34 * textureLod(gas_map, p * vec2(2.3, 2.1) + 0.4, 1.6).x;
	float thick = exp(-v * v / (wide * wide)) * smoothstep(0.32, 0.58, torn); return vec2(thick, smoothstep(-0.55, 0.85, dot(n, sun) * mix(1.0, side, low) * 1.7 * v / wide + 3.4 * (torn - 0.47)));
}
vec3 dusty(vec3 c, vec3 eye, vec3 d, float from_above) { // seen low from the side, as a fight opens, the ground lies clear
	if (field <= 0.0 || d.y > -0.02 || from_above <= 0.0) return c;
	float opens = from_above * (1.0 - smoothstep(field * 0.70, field * 1.70, length((eye + d * max(eye.y + 3.0, 0.0) / -d.y).xz))); vec2 sun = normalize(vec2(day_from.x, day_from.z)); c = mix(c, vec3(0.0150, 0.0112, 0.0048), 0.24 * opens);
	for (int i = 1; i >= 0; i--) {
		float low = float(i); vec2 q = (eye + d * max(eye.y + mix(6.0, 15.0, low), 0.0) / -d.y).xz, dust = stream(q, sun, low); float heart = smoothstep(0.03, 0.70, dust.x) * (0.88 + 0.24 * (textureLod(grain, q * 0.21, 1.0).r - 0.5));
		c = mix(c, mix(vec3(0.0085, 0.0058, 0.0027), vec3(0.108, 0.075, 0.023), dust.y), heart * opens * mix(0.82, 0.70, low));
	}
	return c;
}

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD / UNIT / KM, d = normalize(v_dir), to = middle - eye;
	float along = dot(to, d), near2 = dot(to, to) - along * along, near = sqrt(near2), over = near - radius, px = max(length(fwidth(d)) * along * 0.7, 1e-5), disc = clamp(0.5 - over / px, 0.0, 1.0);
	vec3 rim_n = normalize(d * along - to); float sun_side = smoothstep(-0.75, 0.95, dot(rim_n, normalize(day_from - pole * dot(day_from, pole)))), up = max(over, 0.0);
	vec3 halo = sulphur * (exp(-up * 1.5) * 1.5 + exp(-up * 0.50) * 0.42 + exp(-up * 0.20) * 0.07) * (0.10 + 1.15 * sun_side * sun_side); halo *= mix(vec3(1.0), vec3(1.0, 0.78, 0.58), smoothstep(0.5, 7.0, up));
	if (disc <= 0.0) { ALBEDO = world_out(halo, FRAGCOORD.xy); ALPHA = clamp(max(halo.r, halo.g) * 14.0, 0.0, 1.0); }
	else {
		float t = along - sqrt(max(radius * radius - near2, 0.0)); vec3 n = (eye + d * t - middle) / radius; vec2 p = on_map(n); float slant = max(-dot(n, d), 0.05), nl = dot(n, day_from);
		vec4 a = texture(grain, p * 0.043), b = texture(grain, p * 0.27 + a.xy * 0.08), g = texture(gas_map, p * 0.019 + 0.3), far = texture(gas_map, p * 0.0085); float wob = 0.42 * (g.x - 0.5) + 0.16 * (a.r - 0.5) + 0.035 * (b.r - 0.5);
		// into the cut under this place, or the one the line of sight enters
		vec2 q = vec2(dot(p, across), dot(p, vec2(-across.y, across.x))), way = vec2(dot(d, map_x), dot(d, map_y)) / slant; way = vec2(dot(way, across), dot(way, vec2(-across.y, across.x))); float fall = 0.0, x = -1.0, high = 0.0; int which = -1; vec2 hit = q;
		for (int i = 0; i < cut_n; i++) { float best = max(inside(q, cuts[i], wob), inside(q + way * deep, cuts[i], wob)); if (best > x) { x = best; which = i; } }
		float in0 = -1.0;
		if (which >= 0 && x > 0.0) {
			vec4 cut = cuts[which]; float h0 = 0.0, h1 = deep; in0 = inside(q, cut, wob);
			for (int i = 1; i <= 18; i++) { float h = deep * float(i) / 18.0; if (down(inside(q + way * h, cut, wob)) <= h) { h1 = h; break; } h0 = h; }
			for (int i = 0; i < 5; i++) { float h = 0.5 * (h0 + h1); if (down(inside(q + way * h, cut, wob)) <= h) h1 = h; else h0 = h; }
			fall = h1; if (in0 <= 0.0 && down(inside(q + way * 0.02, cut, wob)) <= 0.0) fall = 0.0; hit = q + way * fall; x = inside(hit, cut, wob);
		}
		// the ground: black ash, paler where the wind has swept it, the beds of dead rivers and the salt of the lakes they fed
		vec4 l = texture(land, p / 72.0 + 0.5 + (b.rg - 0.5) * 0.0011); float swept = smoothstep(0.42, 0.72, 0.5 * a.r + 0.5 * far.x), salt = smoothstep(0.02, 0.30, l.g) * (0.55 + 0.45 * smoothstep(0.35, 0.65, a.r)), shore = 1.0 - 0.35 * smoothstep(0.35, 0.0, abs(fract(l.g * 5.0) - 0.5)) * (1.0 - l.g);
		vec3 ground = mix(mix(vec3(0.0060, 0.0068, 0.0085), vec3(0.020, 0.020, 0.021), l.a), vec3(0.046, 0.050, 0.056), swept * swept * (0.3 + 1.0 * b.r)); ground = mix(ground, vec3(0.100, 0.112, 0.122) * (0.45 + 0.9 * b.r) * shore, 0.75 * salt); ground = mix(ground, vec3(0.110, 0.118, 0.120), 0.55 * l.r * (1.0 - salt)); // the sea dried out: salt, pale and cold; so did what ran into it
		float light = 0.35 + 1.5 * clamp(nl, 0.0, 1.0) + 3.2 * (l.b - 0.5) + 2.2 * (a.r - texture(grain, (p + vec2(day_from.x, -day_from.z) * 0.10) * 0.043).r) + 0.9 * (b.r - texture(grain, (p + 0.03) * 0.27 + a.xy * 0.08).r); light = max(light, 0.05);
		vec3 sun = vec3(1.0, 0.86, 0.58) * 1.55, c = ground * (sun * light + vec3(0.10, 0.14, 0.22)), shine = vec3(0.0);
		if (which >= 0 && fall > 0.0) {
			float f = min(x * 1.45, 1.0) * steps, i = floor(f), riser = 1.0 - smoothstep(0.24, 0.34, f - i), side = sign(cuts[which].x - hit.x + wob), lit = clamp(side * dot(vec2(day_from.x, day_from.z), vec2(across.x, across.y)) * 1.7, 0.0, 1.0), low = fall / deep; // sunlit only on the side that looks at the sun
			vec4 s = texture(grain, vec2(hit.x * 1.6 + fall * 3.0, hit.y * 0.11)), tooth = texture(grain, vec2(hit.y * 0.9, fall * 1.3));
			vec3 rock = mix(vec3(0.046, 0.036, 0.031), vec3(0.185, 0.140, 0.092), s.r) * (0.75 + 0.5 * tooth.r); float shade = mix(0.10, 1.0, lit) * mix(1.0, 0.35, low);
			float aside = 1.0 - smoothstep(0.55, 0.74, INV_VIEW_MATRIX[2].y); // seen low from the side its walls show the same layers as the scar and the plates; from above it stays quiet
			if (aside > 0.0) { float bent = low + 0.05 * (g.x - 0.5) + 0.02 * (s.r - 0.5); vec3 wall = mix(layers(bent, tooth.r), vec3(0.040, 0.015, 0.009), smoothstep(0.90, 0.98, low)); rock = mix(rock, wall * 1.25, aside); riser = mix(riser, 0.62 + 0.38 * riser, aside); }
			c = rock * sun * mix(0.30 * mix(1.0, 0.25, low), 1.35 * shade, riser);
			// thin lines along the floor, broken here and there; the lowest steps have their light
			float wide = cuts[which].y, u = (hit.x - cuts[which].x) / wide * 5.0, line = abs(fract(u + 0.5) - 0.5) * wide / 5.0, thick = 0.010 + 0.022 * s.r, floor_ = smoothstep(0.93, 0.99, low), hot = texture(gas_map, vec2(hit.y * 0.045, floor(u + 0.5) * 0.31 + float(which) * 0.17)).x;
			float alive = smoothstep(0.40, 0.56, hot + 0.10 * (s.g - 0.5)), aa = max(px / slant * 0.6, 0.012); float seam = (1.0 - smoothstep(thick, thick + aa, line)) * clamp(thick / aa * 0.8, 0.0, 1.0);
			shine = vec3(0.90, 0.026, 0.009) * seam * alive * floor_ * (0.35 + 1.9 * s.g * s.g) + vec3(0.26, 0.010, 0.003) * alive * floor_ * exp(-line * 12.0) * 0.40 + vec3(0.10, 0.0045, 0.002) * smoothstep(0.55, 1.0, low) * smoothstep(0.42, 0.60, texture(gas_map, vec2(hit.y * 0.045, float(which) * 0.17)).x) * (0.25 + 0.5 * riser);
			c = mix(c, vec3(0.085, 0.066, 0.036) * light, 0.16 * low); // dust lies in it
		} else if (which >= 0 && in0 > -0.30) c = mix(c, mix(vec3(0.120, 0.104, 0.074), ground, 0.35) * sun * light * (0.6 + 0.9 * b.r), 0.65 * smoothstep(-0.30, -0.02, in0)); // what was dug out lies along its rim
		float hole = 0.0;
		if (scar_at.z > 0.0 && max(abs(p.x - scar_at.x), abs(p.y - scar_at.y)) < scar_at.z * 0.5) {
			float rim = -torn(p).x; vec4 s = rim < 0.0 ? scarred(p, vec2(dot(d, map_x), dot(d, map_y)) / slant, px) : vec4(0.0); hole = s.a;
			if (hole > 0.0) { c = s.rgb; shine = vec3(0.0); }
			else { // the fields that lay round it, cut off at its edge; further out the ash has them
				vec2 f = p - scar_at.xy; f = vec2(f.x * 0.9976 + f.y * 0.0698, f.y * 0.9976 - f.x * 0.0698) + 0.05 * (a.rg - 0.5); float lane = floor(f.x / 0.62), run = f.y / (0.36 + 0.30 * fract(sin(lane * 12.99) * 437.6)); vec2 e = vec2(abs(fract(f.x / 0.62) - 0.5), abs(fract(run) - 0.5)); float tone = fract(sin(lane * 78.2 + floor(run) * 37.7) * 437.6), hedge = smoothstep(0.49, 0.44, max(e.x, e.y));
				float lies = fall > 0.0 ? 0.0 : smoothstep(3.0, 1.3, rim + 2.4 * (a.r - 0.5)) * smoothstep(3.2, 2.6, rim) * smoothstep(-0.02, -0.25, in0); c = mix(c, mix(vec3(0.085, 0.078, 0.064), vec3(0.235, 0.182, 0.078), tone * tone) * (0.35 + 0.65 * hedge) * (0.75 + 0.5 * b.r) * sun * (0.45 + 0.55 * light), 0.90 * lies); shine *= 1.0 - lies;
			}
		}
		// sulphur dust that blows over it, and the thick air towards the edge of the world
		vec2 blow = vec2(drift * 0.012, -drift * 0.004); vec2 wind = vec2(dot(p + blow, vec2(0.8, 0.6)), dot(p + blow, vec2(-0.6, 0.8)) + 0.7 * (g.x - 0.5)); float dust = smoothstep(0.46, 0.70, 0.62 * texture(grain, vec2(wind.x * 0.010, wind.y * 0.034) + 0.11).r + 0.38 * texture(grain, vec2(wind.x * 0.030, wind.y * 0.150) + 0.57).r) * (0.45 + 0.55 * b.r);
		{ vec2 o = q - machine + 0.9 * (vec2(g.x, a.r) - 0.5) + vec2(0.0, 0.0); float back = max(o.y, 0.0), wide = 1.7 + 0.24 * back, smoke = exp(-o.x * o.x / (wide * wide)) * (o.y < 0.0 ? exp(-o.y * o.y * 0.55) : exp(-back * 0.11)); dust = max(dust, 1.35 * smoke * smoothstep(0.22, 0.75, 0.55 * a.r + 0.45 * b.r + 0.12 * smoke)); }
		float scatter = 0.25 + 1.0 * smoothstep(0.2, 1.0, nl) + 0.5 * sun_side; c = mix(c + shine, sulphur * vec3(1.0, 0.92, 0.85) * 0.26 * scatter, clamp(dust * mix(0.42, 0.12, hole), 0.0, 0.62)); float air = 1.0 - exp(-0.0065 / (slant * slant * slant)); c = mix(c, sulphur * (0.05 + 1.15 * pow(sun_side, 3.0)), air);
		ALBEDO = world_out(mix(halo, dusty(c, eye, d, smoothstep(0.55, 0.74, INV_VIEW_MATRIX[2].y)), disc), FRAGCOORD.xy); ALPHA = 1.0;
	}
}
