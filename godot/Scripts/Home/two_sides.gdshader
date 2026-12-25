// Two sides: a face of marble in cold light, a face of blood in the light of a fire, a hard line between them. Blue lies behind the side you play and orange behind the enemy, so the colours change
// places when you change sides: they run outwards from the line.
shader_type canvas_item;
render_mode unshaded;
uniform sampler2D hand : repeat_disable, filter_linear_mipmap;
uniform sampler2D foe : repeat_disable, filter_linear_mipmap;
uniform sampler2D gas_map : repeat_enable, filter_linear_mipmap;
uniform vec2 size = vec2(720.0, 450.0);
uniform float now = 0.0;
uniform float lit_hand = 1.0;
uniform float lit_foe = 0.8;
uniform float pick = 0.0;    // 0 you play the Hand, 1 the Collective
uniform float slant = 0.22;  // how far the line leans, in window heights
uniform vec2 stands = vec2(0.25, 0.75); // where the two stand (shares of the width)
uniform vec2 fall = vec2(0.46, 0.74); // between these heights everything sinks into the dark, for the words (shares of the height)
const float TALL = 1.42, RISE = 0.075; // the pictures' height and how much of it is above the window, in window heights
const vec3 YOU_DEEP = vec3(0.010, 0.030, 0.16), YOU = vec3(0.10, 0.42, 1.0), FOE_DEEP = vec3(0.20, 0.018, 0.008), FOE = vec3(1.0, 0.27, 0.05);
void vertex() { VERTEX = UV * size; }
vec3 lin(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }
vec3 hash3(vec2 p) { vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return fract((q.xxy + q.yzz) * q.zyx); }
vec4 face(sampler2D t, vec2 p, float x, float lod) { vec2 uv = vec2((p.x - x) / (TALL * 0.8) + 0.5, (p.y + RISE) / TALL); if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) return vec4(0.0); return textureLod(t, uv, lod); }
void fragment() {
	vec2 at = floor(UV * size), p = (at + 0.5) / size.y; float wide = size.x / size.y, x0 = wide * 0.5 + (0.5 - p.y) * slant, off = p.x - x0, lod = log2(float(textureSize(hand, 0).y) / (TALL * size.y));
	float theirs = smoothstep(0.0, 0.25, pick * 1.5 - abs(off)), at_hand = stands.x * wide, at_foe = stands.y * wide; vec3 c = vec3(0.0); float dim = 1.0 - smoothstep(fall.x, fall.y, p.y);
	// behind each of them the game's own space: a still cloud full of stars, and one that burns
	vec4 s1 = texture(gas_map, p * vec2(0.50, 0.40) + vec2(off < 0.0 ? 0.42 : 0.13, now * (off < 0.0 ? 0.002 : 0.008))), s2 = texture(gas_map, p * vec2(1.25, 1.0) + vec2(s1.x * 0.12 + (off < 0.0 ? 0.3 : 0.0), now * (off < 0.0 ? 0.003 : 0.018)));
	if (off < 0.0) {
		vec2 q = p - vec2(at_hand + 0.10, 0.26); float glow = exp(-dot(q, q) * 5.5), smoke = smoothstep(0.22, 0.95, s1.x * 0.80 + s2.x * 0.50); vec3 r = hash3(at); float star = step(0.9962, r.x) * (0.15 + 2.2 * pow(r.y, 5.0));
		c = mix(mix(YOU_DEEP, FOE_DEEP, theirs), mix(YOU, FOE, theirs), smoothstep(0.15, 0.95, smoke * glow * 1.7)) * (0.03 + glow * smoke) * (0.4 + 0.6 * lit_hand) + star * vec3(0.8, 0.9, 1.0) * (0.35 + 0.65 * smoothstep(0.5, 0.1, smoke * glow));
	} else {
		vec2 q = p - vec2(at_foe - 0.10, 0.30); float glow = exp(-dot(q, q) * 5.5), smoke = smoothstep(0.25, 0.95, s1.x * 0.75 + s2.x * 0.55);
		c = mix(mix(FOE_DEEP, YOU_DEEP, theirs), mix(FOE, YOU, theirs), smoothstep(0.2, 0.95, smoke * glow * 1.6)) * (0.03 + glow * smoke) * (0.4 + 0.6 * lit_foe);
	}
	// the Chair
	vec4 h = face(hand, p, at_hand, lod); if (h.a > 0.0) {
		vec3 k = lin(h.rgb); float l = dot(k, vec3(0.3, 0.55, 0.15)); l = pow(l * 1.15, 1.6) * 1.12; float turn = smoothstep(0.30, -0.24, p.x - at_hand); l *= 0.22 + 1.0 * turn;
		vec3 ink = mix(mix(vec3(0.10, 0.26, 0.85), vec3(0.72, 0.22, 0.07), theirs), vec3(1.0, 0.98, 0.95), smoothstep(0.02, 0.42, l)) * l; float px = 1.0 / size.y;
		float rim = h.a * (1.0 - face(hand, p + vec2(px * 4.0, -px * 1.5), at_hand, lod + 1.5).a) * smoothstep(0.02, 0.30, dot(lin(h.rgb), vec3(0.33))); ink += mix(vec3(0.10, 0.40, 1.15), vec3(1.5, 0.46, 0.12), theirs) * rim * lit_hand; c = mix(c, ink * (0.45 + 0.55 * lit_hand), h.a);
	}
	// the line between them
	float line = abs(off) * size.y; c = mix(c, vec3(0.0), smoothstep(5.0, 3.0, line)); c += vec3(1.0, 0.93, 0.86) * smoothstep(1.1, 0.4, line) * (0.4 + 0.6 * dim);
	// Tavi Varsk; the blade does not stop at the line
	vec4 f = face(foe, p, at_foe, lod); if (f.a > 0.0) {
		vec3 k = lin(f.rgb); float l = dot(k, vec3(0.45, 0.45, 0.10)); float grey = 1.0 - (max(k.r, max(k.g, k.b)) - min(k.r, min(k.g, k.b))) / max(max(k.r, max(k.g, k.b)), 1e-3); k = mix(k, vec3(l) * vec3(1.05, 0.92, 0.80), grey * 0.5);
		float g = pow(max(max(k.r, max(k.g, k.b)), 1e-4) * 1.35, 1.35) / max(max(k.r, max(k.g, k.b)), 1e-4); k *= g; float turn = smoothstep(-0.42, 0.22, p.x - at_foe); k *= 0.30 + 1.05 * turn; k = mix(k, k * k * vec3(1.6, 0.6, 0.5), 0.25); float px = 1.0 / size.y;
		float rim = f.a * (1.0 - face(foe, p + vec2(-px * 4.0, -px * 1.5), at_foe, lod + 1.5).a) * smoothstep(0.01, 0.20, dot(lin(f.rgb), vec3(0.33))); k += mix(vec3(1.5, 0.46, 0.12), vec3(0.10, 0.40, 1.15), theirs) * rim * lit_foe; c = mix(c, k * (0.45 + 0.55 * lit_foe), f.a);
	}
	if (off > 0.0) for (int i = 0; i < 3; i++) { // sparks
		float n = float(i), cell = 26.0 + 12.0 * n; vec2 g = vec2(at.x + 5.0 * sin(now * 0.8 + at.y * 0.05 + n), at.y + now * (16.0 + 9.0 * n)) / cell + n * 17.3; vec2 id = floor(g); vec3 r = hash3(id); vec2 o = abs(fract(g) - (0.15 + 0.7 * r.xy)) * cell; float hot = step(0.62, r.z) * smoothstep(0.98, 0.25, p.y) * (0.5 + 0.5 * sin(now * 5.0 * r.x + r.y * 40.0)); c += mix(vec3(1.0, 0.50, 0.16), vec3(0.30, 0.66, 1.0), theirs) * step(max(o.x, o.y), 0.5 + 0.5 * step(0.9, r.z)) * hot * (0.35 + 1.5 * r.x) * lit_foe;
	}
	c *= dim;
	COLOR = vec4(pow(clamp(c, 0.0, 1.0), vec3(1.0 / 2.2)), 1.0);
}
