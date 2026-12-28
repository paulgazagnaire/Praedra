// The Plume: the night edge of a lava world far below the field. Black crust in the last low light, thin cracks that still glow dark red, ash that has come down in long fans; out of it a column of ash climbs up to the foot of the plume.
shader_type canvas_item;
render_mode unshaded;
#include "res://Scripts/Battle/Space/Maps/sky_common.gdshaderinc"
uniform sampler2D crust_map : repeat_disable, filter_linear_mipmap; // r height, g how hot (its root), b fallen ash, a how dark the sheet of lava is (Plume.Crust)
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform sampler2D heads_map : repeat_enable, filter_linear_mipmap; // the skin of the column, once round it and WRAP kilometres of its height: how far its heads stand out (Plume.Heads)
uniform vec3 middle = vec3(0.0, -203.0, 0.0); // kilometres
uniform float radius = 176.0;
uniform float reach = 120.0;
uniform vec2 root_at = vec2(-6.0, -3.0); uniform vec2 foot_at = vec2(-1.75, 0.05); uniform float grown = 1.0; uniform vec2 wind = vec2(0.96, 0.28); // the column, on the compass of the field
uniform vec3 flashes[3]; // how deep, how far to one side, how bright
uniform vec3 crust_0 = vec3(0.0010, 0.0011, 0.0022); uniform vec3 crust_1 = vec3(0.0620, 0.0560, 0.0580); uniform vec3 fallen = vec3(0.1050, 0.0920, 0.0820); // its black, its lit slopes, the ash on it
uniform vec3 ember = vec3(0.270, 0.0150, 0.0085); // never orange, never bright: orange is the enemy
uniform vec3 dusk_ink = vec3(0.360, 0.270, 0.225); uniform vec3 air_ink = vec3(0.060, 0.046, 0.052);
const float KM = 22.2222;
const float WRAP = 15.0, STEP = 0.11; // kilometres
// How near a line passes a stretch of another one: x how near, y where on the stretch, 0 to 1.
vec2 passes(vec3 from, vec3 way, vec3 a, vec3 b) { vec3 ab = b - a, w = a - from, e = ab - way * dot(ab, way); w -= way * dot(w, way); float u = clamp(-dot(w, e) / max(dot(e, e), 1e-4), 0.0, 1.0); return vec2(length(w + e * u), u); }
// The column at a height (0 the ground, 1 the foot of the plume): its middle, and how wide it is: thin where it leaves the ground, thicker as it climbs, and thick and thin by turns, as the mountain threw it out in blows: a pipe has straight sides, smoke has none. It stays much thinner than the plume: nobody can hide in it, so it has to look as far below as it is.
vec3 column(float high) { return vec3(mix(root_at, foot_at, pow(high, 0.72) + 0.06 * sin(high * 5.0) * high * (1.0 - high) * 4.0 + 0.035 * sin(high * 15.0 + 0.6) * (1.0 - high)), mix(0.56, 1.16, smoothstep(0.0, 0.70, high)) * (1.0 + 0.20 * sin(high * 21.0 + 1.1) + 0.10 * sin(high * 47.0)) * grown); }
void vertex() { VERTEX = half_place(UV); }

vec2 on_map(vec3 n, vec3 pole, vec3 ax, vec3 ay) { float c = dot(n, pole); vec2 s = vec2(dot(n, ax), dot(n, ay)); float l = max(length(s), 1e-5); return s / l * atan(l, c) * radius; }

void fragment() {
	vec3 eye0 = look_from / UNIT / KM, d0 = half_ray(SCREEN_UV); d0 = normalize(d0); vec3 eye = sky_from * eye0, d = sky_from * d0, to = middle - eye, to_sun = normalize(sky_from * sun_dir);
	float along = dot(to, d), near2 = dot(to, to) - along * along, near = sqrt(near2), over = near - radius;
	vec3 pole = -normalize(middle), ax = normalize(vec3(1.0, 0.0, 0.0) - pole * pole.x), ay = cross(ax, pole); vec3 far = star_way(d.xz / -d.y); float px = 0.7071 * length(fwidth(far.xy));
	vec3 out_way = d * along - to; out_way = normalize(out_way - pole * dot(out_way, pole)); float sunny = exp(-max(0.0, 1.0 - dot(out_way, normalize(to_sun - pole * dot(to_sun, pole)))) * 0.95);
	vec3 below = transpose(sky_from) * middle; vec2 to_root = root_at - below.xz; float root_deep = -(below.y + sqrt(radius * radius - dot(to_root, to_root))), ray = 0.7071 * length(fwidth(d0)); vec3 root = vec3(root_at.x, -root_deep, root_at.y), top = vec3(foot_at.x, -0.3, foot_at.y);
	vec3 c;
	{ vec2 q = far.xy; float many = far.z * crowd(q); c = stars(q * 26.0, px * 26.0, 0.55, 0.8, 1.0, many) + stars(q * 61.0 + 7.3, px * 61.0, 0.5, 0.3, 0.8, many) + stars(q * 9.0 + 3.1, px * 9.0, 0.35, 4.5, 1.5, many); vec4 g = texture(gas_map, q * 0.45 + 0.3); c += vec3(0.013, 0.010, 0.013) * g.x * g.x; }
	if (over >= 0.0) c *= smoothstep(0.5, 9.0, over);
	else {
		float t = along - sqrt(radius * radius - near2); vec3 g = eye + d * t, n = (g - middle) / radius; vec2 p = on_map(n, pole, ax, ay); float slant = max(-dot(n, d), 0.03);
		vec2 uv = p / reach * 0.5 + 0.5; vec4 m = texture(crust_map, uv), f = texture(gas_map, p * 0.19), f2 = texture(gas_map, p * 0.047 + 0.4);
		float px_ground = 0.7071 * ray * t / slant;
		// the low sun rakes over the ground: long slopes towards it are grey, everything else is black; to the right it has gone down
		vec2 s = normalize(vec2(dot(to_sun, ax), dot(to_sun, ay))); float e = max(0.13, 0.8 * px_ground) / reach * 0.5; float up1 = texture(crust_map, uv + s * e).r, up2 = texture(crust_map, uv + s * e * 4.0).r;
		float day = smoothstep(-0.34, 0.30, dot(n - pole, vec3(0.0)) + dot(n, normalize(to_sun - pole * dot(to_sun, pole))) + 0.02), lean = clamp(0.12 + 9.0 * (m.r - up1) + 1.2 * (m.r - up2) + 0.10 * (f.x - 0.5), 0.0, 2.4);
		c = mix(crust_0, crust_1, clamp(lean * day, 0.0, 1.8)) * (0.80 + 0.35 * f2.x) * mix(0.45, 1.75, m.a);
		c = mix(c, fallen * (0.10 + 0.90 * day) * (0.80 + 0.20 * lean), smoothstep(0.10, 1.0, m.b) * 0.70);
		// the cracks: a dull red line with a little more light in its middle; ash lies over many of them, and away from the fissure they are nearly cold: red may not lie there as loud as an enemy's ring
		vec3 q = eye0 + d0 * t; vec2 o = q.xz - root_at; float hot = m.g * m.g * (1.0 - 0.75 * m.b); float cold = smoothstep(3.0, 9.0, length(o)); vec3 glow = ember * mix(1.0, 0.42, cold) * (1.0 * smoothstep(0.03, 0.55, hot) + mix(0.9, 0.35, cold) * smoothstep(0.55, 1.0, hot)); float around = textureLod(crust_map, uv, 5.0).g; c += glow * (0.45 + 0.75 * f.x) + ember * 0.085 * around;
		// the mountain is gone: a long torn fissure, and the column's shadow, far over the ground. It falls 27 degrees more to the north than the sun says: over the pale ash the player looks at, and not under his own ships
		{ float a = dot(o, vec2(0.80, -0.60)), b = dot(o, vec2(0.60, 0.80)) + 3.4 * (textureLod(gas_map, vec2(a * 0.030, 0.37), 3.0).x - 0.5), w = 0.17 * sqrt(max(0.0, 1.0 - a * a / 42.0)) * (0.35 + 1.3 * f.x) + 1e-3; c += ember * (1.0 * (1.0 - smoothstep(w * 0.25, w, abs(b))) * step(a * a, 42.0) + 0.07 * exp(-abs(b) * 0.55) * exp(-a * a / 30.0)); }
		vec2 from = mat2(vec2(0.891, -0.454), vec2(0.454, 0.891)) * sun_dir.xz; vec2 cast = passes(q, normalize(vec3(from.x, max(sun_dir.y, 0.30), from.y)), root, top); float wide = column(cast.y).z; c *= 1.0 - 0.72 * smoothstep(1.5, 0.6, cast.x / wide + 0.8 * (f2.y - 0.5)) * smoothstep(1.0, 0.75, cast.y);
		// thin smoke that crawls over the ground
		vec4 k = texture(gas_map, p * vec2(0.012, 0.034) + vec2(now * 0.00025, 0.0)); float smoke = smoothstep(0.58, 0.90, k.x * 0.7 + k.y * 0.4) * 0.10; c = mix(c, vec3(0.0150, 0.0138, 0.0160) + fallen * 0.22 * day, smoke);
		float air = 1.0 - exp(-0.13 / slant); c = mix(c, air_ink * (0.10 + 0.55 * sunny) + dusk_ink * 0.16 * sunny * smoothstep(0.32, 0.04, slant), air);
	}
	float up = max(over, 0.0), down = max(-over, 0.0); c += (dusk_ink * 1.7 * exp(-up * 1.1) + dusk_ink * vec3(0.9, 0.62, 0.62) * 0.55 * exp(-up * 0.32)) * sunny * exp(-down * 0.9) + air_ink * 0.35 * exp(-up * 0.35) * exp(-down * 0.5);

	// the column: from the mountain that is gone up to the foot of the plume. It hangs on the field and not on the sky, for the plume does. The line of sight leaps to its skin of round heads and then goes through the ash in short steps, until nothing shines through any more
	if (d0.y < -0.05 && passes(eye0, d0, root, top).x < 4.6 * grown) {
		vec3 start = eye0 + d0 * ((eye0.y + 0.3) / -d0.y); vec2 sun2 = normalize(sun_dir.xz), lee_way = normalize(wind); float blown = mix(1.0, 0.25, smoothstep(-0.2, 0.4, dot(lee_way, sun2))), s = 0.0, clear = 1.0; vec3 sum = vec3(0.0);
		for (int i = 0; i < 96; i++) {
			vec3 at = start + d0 * s; float deep = -at.y, high = 1.0 - deep / root_deep; if (high < 0.0 || clear < 0.03) break; vec3 m = column(high); vec2 o = at.xz - m.xy; float r = length(o), drawn = dot(o, lee_way) / m.z, lee = blown * smoothstep(0.10, 1.25, drawn) /* where the place lies turned, the sun stands on this side: there the ash keeps its lit heads */, gap = r - 1.42 * m.z * (1.0 + 0.55 * lee);
			if (gap < 0.3) {
				float lod = clamp(log2(ray * length(at - eye0) * 60.0) + 0.1, 0.0, 5.0); vec2 rise = vec2(0.0, now * 0.012 / WRAP); vec2 where = vec2(atan(o.y, o.x) / 6.28318, (deep + 0.45 * r) / WRAP + 0.41) + rise; float h = textureLod(heads_map, where, lod).r, rag = 0.0; if (lee > 0.0) { float fall = deep - 1.5 * drawn + 0.35 * h; rag = 0.6 * textureLod(gas_map, vec2(drawn * 0.045 - now * 0.0004, fall * 0.085), 1.0).x + 0.4 * textureLod(gas_map, vec2(drawn * 0.11 - now * 0.0008 + 0.3, fall * 0.26), 1.0).x; } gap = r - m.z * (0.42 + 1.02 * h) * (1.0 + lee * (1.9 * rag - 0.95)); // in the lee the wind draws it out into rags that hang down as they fall
				if (gap < 0.0) {
					float thins = exp(-5.5 * smoothstep(0.38, 0.98, high + 0.50 * (0.45 - h) + 0.45 * (0.5 - textureLod(gas_map, at.xz * 0.11 + vec2(deep * 0.05, 0.3), 1.0).x))); // slowly: it comes apart in shreds, kilometres below the plume
					float much = 1.0 - exp(-STEP * 11.0 * mix(1.0, 0.16 * smoothstep(0.50, 0.62, rag) * smoothstep(1.30, 0.25, drawn), lee) * smoothstep(0.0, -0.16 - 0.9 * lee, gap) * thins); vec3 p2 = at + sun_dir * 0.34; vec2 o2 = p2.xz - column(high).xy; float h2 = textureLod(heads_map, vec2(atan(o2.y, o2.x) / 6.28318, (0.45 * length(o2) - p2.y) / WRAP + 0.41) + rise, lod + 0.5).r, in_sun = smoothstep(-0.34, 0.26, length(o2) - m.z * (0.42 + 1.02 * h2)), broad = textureLod(heads_map, where, 4.5).r, fold = smoothstep(-0.13, 0.17, h - broad), side = smoothstep(-0.55, 0.85, dot(o / max(r, 1e-3), sun2)); in_sun *= 1.0 - lee; fold = mix(fold, smoothstep(0.36, 0.70, rag), lee);
					vec3 ash = mix(vec3(0.0012, 0.0014, 0.0028), vec3(0.0310, 0.0320, 0.0420) * mix(vec3(1.0), vec3(1.00, 0.84, 0.62), smoothstep(0.0, 0.5, lee)) * (1.0 + 0.6 * (1.0 - side) * (1.0 - lee)), fold) + vec3(0.100, 0.085, 0.072) * in_sun * in_sun * in_sun * mix(0.04, 1.0, fold * fold) * side * mix(0.06, 0.85, smoothstep(0.12, 0.85, high)) * (1.0 - 0.45 * smoothstep(0.90, 1.0, high)); // dark, or it is taken for the cloud one can hide in; right under the plume it lies in the plume's shadow
					ash += ember * (1.1 * exp(-high * 11.0) + 0.55 * exp(-high * 5.0) * (1.0 - fold) * (1.0 - fold)) * (1.0 - 0.7 * in_sun) * (1.0 - 0.6 * lee); // the dull red comes from within: strongest at the root, higher up only between the heads
					for (int k = 0; k < 3; k++) if (flashes[k].z > 0.0) { float w = (deep - flashes[k].x) / 2.4; ash += vec3(0.62, 0.58, 0.68) * flashes[k].z * 0.34 * exp(-w * w) * (0.15 + 0.85 * fold); }
					sum += clear * much * mix(ash, air_ink * 0.26, 0.26 + 0.24 * (1.0 - high)); clear *= 1.0 - much; // so much air lies over it
				}
				s += gap < 0.0 ? STEP : max(gap * 0.62, 0.08);
			} else s += gap * 0.62;
		}
		c = c * clear + sum;
	}
	COLOR = sky_out(c);
}
