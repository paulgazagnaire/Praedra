// The walk through one finished block of fog (SpaceClouds). The block knows how thick the cloud is at every spot (r), how much sun gets there (g), how much of the light of its own stars (b, square root) and how far it is to the
// next cloudy spot (a). Used twice: by the picture of all clouds that is drawn on its own (space_clouds_half), and by the clouds in the scene for the points where something solid stands in one (space_clouds).
uniform sampler3D block : repeat_disable, filter_linear;
uniform sampler3D fine_map : repeat_enable, filter_linear;            // SkyNoise.Fine: billows, threads
uniform float pale = 0.0;                                                  // how much of its colour the light of fires loses on it (CloudLook.Pale)
uniform sampler2D field_map : repeat_disable, filter_linear;          // SpaceField: left half light of fire, right half the furrows of ships
uniform float field_span = 444.4;
uniform vec3 at;        // middle of the block, units
uniform vec3 half_size;
uniform float hard = 1.7;
uniform float grain = 1.0; // how much of its nearest detail it shows
uniform vec2 wind = vec2(0.0); // which way it is torn (x, z), and how much
uniform float up = 7.5; // how high it stands over the ships
uniform float down = 6.4; // how deep its foot reaches under them
uniform float loose = 0.0; // how far its foot dissolves into the haze under the field: 1: up to the ships' plane
uniform vec3 lit = vec3(0.24, 0.38, 0.30);
uniform vec3 body = vec3(0.030, 0.066, 0.056);
uniform vec3 deep = vec3(0.006, 0.017, 0.016);
uniform vec3 in_shade = vec3(1.0); // what colour is left of it where no sun gets (CloudLook.InShade)
uniform vec3 edge = vec3(0.10, 0.36, 0.33); // where it is thin
uniform vec3 glow = vec3(0.0);
uniform vec3 bolt = vec3(0.85, 0.80, 1.0);
uniform float within = 0.0; // 1: the light in it is no lightning but its own, and never goes out
uniform vec4 flash = vec4(0.0); // where and how bright
uniform float sky = 0.0; // over 0: the block's b says how much of the sky a spot sees, and its shaded side goes by that so far
uniform float threads = 0.0;    // 1: its nearest detail is threads, not billows
uniform float thick = 1.35;     // how much a unit of it hides
uniform float rough = 0.0;      // 1: longer steps (SpaceClouds.Simpler)
uniform float thin = -0.15;     // what is thinner than this never shows, whatever the nearest detail adds (SpaceClouds.Thin)
uniform vec4 ships[24];         // every ship the player sees: where (units), and how far from its middle the cloud is thin
uniform int ship_count = 0;
uniform vec4 holes[6];          // what a dying ship tears open in this cloud: where, how far round (units)
uniform float torn[6];          // and how much of the cloud is gone there, 0 to 1
uniform int hole_count = 0;
uniform float roads = 0.0;      // 1: a place whose dust and pebbles make way for a hull (SpaceMap.Furrow): there the picture of the field keeps how open a road is in its first colour (space_wake)
uniform vec4 furrows = vec4(1e5, 1e5, -1e5, -1e5); // the piece of this cloud (from x, z to x, z) in which a ship the player sees is under way, or was a moment ago; nowhere: from above to below
const int STEPS = 46;
const float SKIP = 16.0; // SpaceClouds.SkipMost
uniform vec3 all_at[8];    // every cloud of the place: the middle of its block and half its size, units
uniform vec3 all_half[8];
uniform int all_n = 0;

vec2 through_box(vec3 eye, vec3 d, vec3 mid, vec3 size) { vec3 a = (mid - size - eye) / d, b = (mid + size - eye) / d, lo = min(a, b), hi = max(a, b); return vec2(max(max(lo.x, lo.y), max(lo.z, 0.0)), min(hi.x, min(hi.y, hi.z))); }
// Whether something solid so far away stands in a block on this line of sight or before it: then the picture of all clouds is wrong here.
bool solid_in(vec3 eye, vec3 d, float solid) { for (int i = 0; i < all_n; i++) { vec2 t = through_box(eye, d, all_at[i], all_half[i]); if (t.y > t.x && solid < t.y) return true; } return false; }

vec3 fire_light(vec2 p) {
	vec2 u = p / field_span + 0.5;
	return textureLod(field_map, vec2(clamp(u.x, 0.001, 0.999) * 0.5, clamp(u.y, 0.001, 0.999)), 0.0).rgb;
}

// The furrow a ship leaves on its way through (SpaceField.Band: only for a ship the player sees, along the way it really came): how open it still is.
float furrow(vec2 p) { vec2 u = p / field_span + 0.5, f = textureLod(field_map, vec2(clamp(u.x, 0.001, 0.999) * 0.5 + 0.5, clamp(u.y, 0.001, 0.999)), 0.0).rg; return roads > 0.5 ? f.r * 0.45 : f.g; }

// Its light and how much it hides of what lies behind it, from t0 to t1 along the line of sight.
vec4 walk(vec3 eye, vec3 d, float t0, float t1, vec2 point) {
	float jitter = fract(52.9829189 * fract(dot(floor(point), vec2(0.06711056, 0.00583715))));
	float ds = clamp(0.0045 * length(at - eye), 0.68, 1.5) * (1.0 + 0.6 * rough); // far away a longer step is as good
	float t = t0 + ds * jitter, through = 1.0;
	int edge_at = hard > 2.0 ? 0 : 2; float was = -1.0, came = ds; // a hard cloud: 0 outside, 1 goes back to where the line of sight entered it, 2 inside. Found from how thick it is before and after; else its slopes would show the steps as lines like those on a map
	float toward = pow(max(dot(d, sun_dir), 0.0), 3.0); // thin edges shine when one looks towards the sun
	vec3 c = vec3(0.0), sun_c = sun_colour * 3.0 * (1.0 + 0.8 * toward);
	vec3 per = 0.5 / half_size;
	vec2 across = normalize(sun_dir.xz) / max(half_size.x, half_size.z);
	float lean = 0.75 / min(d.y, -0.35);
	for (int i = 0; i < STEPS && t < t1; i++) {
		vec3 p = eye + d * t;
		vec4 v = textureLod(block, (p - at) * per + 0.5, 0.0);
		float q = (v.r - 0.5) * 2.5;
		if (q <= thin) { if (edge_at == 1) { t += 0.3 * ds; edge_at = 2; } else { came = max(v.a * SKIP, 1.2 * ds); t += came; was = q; if (hard > 2.0) edge_at = 0; } continue; }
		float by_us = smoothstep(120.0, 45.0, t); vec3 o = p - vec3(wind.x, 0.0, wind.y) * dot(p.xz, wind) * 0.70; vec2 f2 = textureLod(fine_map, o * 0.083, 0.0).rg; // drawn out along the wind
		float fine = mix(f2.r, f2.g, threads * 0.45);
		if (threads > 0.0) fine = mix(fine, textureLod(fine_map, o * vec3(0.031, 0.037, 0.029) + fine * 0.05, 0.0).g * 1.15, 0.55); // long wisps, bent by the small ones
		float raw = fine, tiny = 0.0; fine = mix(0.42, fine, grain);
		float foot = loose > 0.0 ? 1.0 - smoothstep(-down, down * (loose - 1.0) + 0.01, p.y + (fine - 0.42) * 3.0) : 0.0; // threads that hang out of it, thinner the deeper they are
		float now = q + (fine - 0.42) * (mix(0.30, 0.62, threads) + 0.9 * foot) - 0.35 * foot;
		if (by_us > 0.0 && through > 0.35 && now > -0.04) { tiny = by_us * (textureLod(fine_map, o * vec3(0.19, 0.22, 0.20) + f2.g * 0.12, 0.0).r - 0.42); now += 0.26 * tiny; } // small heads on the big ones, for whoever looks from near: without them a cloud beside the camera is dough
		float cut = 0.0, rim = 0.0, bared = 0.0;
		vec2 on = p.xz - d.xz * lean * max(p.y, 0.0);
		bool gully = on.x > furrows.x && on.y > furrows.y && on.x < furrows.z && on.y < furrows.w;
		if (now > 0.0 && (gully || hole_count > 0)) { // a gully: torn along the wind, wider the higher up and leaning towards whoever looks (or a high wall would hide it), with a floor of gas under the ship and a rim it has pushed up
			vec2 rag = textureLod(fine_map, vec3(on.x, p.y * 0.8, on.y) * 0.025, 0.0).rg - 0.42, by = on + rag * 8.0 + (raw - 0.42) * 1.0 + tiny * 2.5; float full = now, rise = smoothstep(-0.8 * down, 0.9 * up, p.y + (raw - 0.42) * 6.0); // its walls are billows like the rest of the cloud, not cut with a knife
			if (gully) {
				cut = furrow(by + wind * (fine - 0.42) * 14.0); float from = mix(0.34, 0.05, rise);
				rim = smoothstep(0.3 * from, 0.8 * from, cut) * smoothstep(2.4 * from, from, cut); bared = smoothstep(0.01, 0.07, cut); now += 0.06 * rim - mix(0.35, 2.6, smoothstep(0.06, 0.42, cut)) * smoothstep(from, from + mix(0.6, 0.30, rise), cut) * smoothstep(0.0, 0.30, rise);
			}
			for (int h = 0; h < hole_count; h++) { // a blast has torn it open, wider above: a ship that dies in a cloud must be seen to die. The hole closes from its walls and from below
				float gone = smoothstep(1.10, 0.80, length(by - holes[h].xz) / (holes[h].w * (0.25 + 0.75 * torn[h]) * (0.80 + 0.35 * rise))) * smoothstep(0.0, 0.30, rise - 0.5 * (1.0 - torn[h]) + 0.15) * smoothstep(0.0, 0.15, torn[h]);
				cut = max(cut, gone); bared = max(bared, smoothstep(0.02, 0.30, gone)); now -= 2.6 * gone;
			}
			bared *= smoothstep(0.0, 0.75, full);
		}
		q = clamp(now * hard * (1.0 - 0.75 * foot) * smoothstep(4.0, 38.0, t), 0.0, 1.0); // right before the lens (nearer than 1.7 km, only the end of a battle and a duel look from there) it is soft and thin: one looks through it, not at the corners of its block
		if (q <= 0.004) { if (edge_at == 1) { t += 0.3 * ds; edge_at = 2; } else { came = ds * (now < -0.03 ? 1.4 : 1.0 + 1.4 * min(cut, 0.8)); t += came; was = now; if (hard > 2.0) edge_at = 0; } continue; }
		if (edge_at == 0 && t > 26.0) { t -= min(came, 1.7 * ds) * clamp(now / (now - min(was, 0.0) + 0.001), 0.0, 1.0); edge_at = 1; continue; }
		t += ds; edge_at = 2;
		float s = v.g * sqrt(v.g) * max(0.45 + 1.0 * fine + 0.9 * tiny + 0.6 * by_us * (raw - 0.42), 0.12) * mix(0.10, 1.45, smoothstep(-0.75, 0.75, dot(p.xz - at.xz, across))); // the side towards the sun is the bright one
		float high = clamp(p.y / up * 0.5 + 0.5, 0.0, 1.0);
		float g = sky > 0.0 ? 0.0 : v.b * v.b, open = mix(1.0, 0.12 + 1.75 * v.b * v.b, sky);
		vec3 hue = mix(edge, lit, smoothstep(0.05, 0.75, q));
		vec3 li = sun_c * hue * s + mix(deep, body, clamp(0.25 + 0.55 * high + 0.9 * (fine - 0.5) + 1.2 * tiny, 0.0, 1.0)) * open + glow * g * (0.30 + 1.2 * fine) * (0.7 + 2.2 * g);
		li *= mix(in_shade, vec3(1.0), smoothstep(0.10, 0.34, v.g));
		if (flash.w > 0.0) { // lit from inside: its heads stand dark before the light, the clefts between them glow
			float most = max(max(lit.r, lit.g), lit.b); vec3 own = mix(vec3(1.0), lit / most, 0.95 * smoothstep(0.35, 0.65, 1.0 - min(min(lit.r, lit.g), lit.b) / most)); // light that comes out through a coloured cloud has the cloud's colour; in a white one it stays blue
			vec3 e = (p - flash.xyz) * 0.066; float r2 = dot(e, e), cleft = mix(1.25, 0.40, smoothstep(0.25, 0.70, raw));
			float near = 5.0 * exp(-r2 * 2.6) + 0.75 * exp(-r2 * 0.65), dim = 0.55;
			if (sky > 0.0) { float deep_in = 1.0 - smoothstep(0.10, 0.68, v.b + 0.35 * (raw - 0.42)); near = 5.5 * exp(-r2 * 1.7) + 3.0 * exp(-r2 * 0.38); cleft = (0.03 + 3.4 * deep_in * deep_in) * (0.35 + 0.65 * through); dim = 0.55 + 0.45 * exp(-r2 * 0.30); } // what sees little of the sky lies deep between the heads
			if (within > 0.0) { // deep inside and soft: it wells up between the heads in the middle and is gone before the rim and the feet, or the cloud is a burning crust
				float core = 1.0 - smoothstep(0.05, 0.66, v.b + 0.14 * (raw - 0.42)); near = 5.0 * exp(-r2 * 1.3) + 2.2 * exp(-r2 * 0.40); cleft = (0.26 * smoothstep(1.0, 0.25, v.b) + core * core * (0.18 + 0.85 * smoothstep(0.34, 0.60, raw))) * (0.35 + 0.65 * through) * smoothstep(-0.9, 0.35, p.y / up); dim = 0.36 * exp(-r2 * 0.16);
			}
			li = mix(li, mix(body * 0.45 + li * 0.10, dot(li, vec3(0.3, 0.6, 0.1)) * mix(vec3(0.11, 0.13, 0.30), vec3(0.055, 0.150, 0.120), within) * own + body * 0.22, sky), min(dim * flash.w * (1.0 + sky), 0.94)) + bolt * own * flash.w * near * cleft; // against the light in it the sunlit heads turn to blue dusk (to green dusk round a light that never goes out)
		}
#ifndef NO_FIRE_LIGHT
		if (through > 0.4) { // the light its own flash throws on the ships must not paint it flat, nor the flash of a ship that breaks: strong light is held back, and it falls on the heads and hardly between them
			vec3 f = fire_light(p.xz); float strong = max(f.r, max(f.g, f.b)); f *= mix(1.0, 0.35 + 1.5 * smoothstep(0.30, 0.62, raw), smoothstep(1.0, 8.0, strong)) / (1.0 + strong * 0.16); f = mix(f, vec3(dot(f, vec3(0.3, 0.6, 0.1))), pale);
			li += (body * 6.0 + lit) * f * (sky > 0.0 ? 0.40 * v.b * v.b * (1.0 - min(flash.w * 5.0, 1.0)) : 0.55 - 0.50 * min(flash.w, 1.0));
		}
#endif
		li = mix(li * (1.0 + 0.05 * rim), li * 0.10 + body * mix(0.12, 0.75, smoothstep(0.28, 0.62, raw + 1.2 * tiny)), 0.86 * bared); // what the hull has laid bare never saw the sun: the deeper it lay, the darker
		float al = 1.0 - exp(-q * ds * thick);
		c += through * al * li;
		through *= 1.0 - al;
		if (through < 0.06) { c /= 1.0 - through; through = 0.0; break; } // what is left of it nobody sees
	}
	float k = 1.0 - through; if (k < 0.004) return vec4(0.0);
	float clear = 0.0; // over a ship one sees it thins out softly, so that its hull can be read
	for (int i = 0; i < ship_count; i++) { vec3 e = ships[i].xyz - eye; float r = length(cross(e, d)) / ships[i].w; clear = max(clear, 1.0 - smoothstep(0.45, 1.25, r)); }
	return vec4(c / k, k * (1.0 - 0.66 * clear));
}
