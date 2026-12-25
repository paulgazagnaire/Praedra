// The ground of the page before the battle: the dark of the page, and in the middle a glow in the place's two colours. Both end in dots of two points, in the pattern of 8 by 8. rule: 78-before-and-after-the-battle A
shader_type canvas_item;
uniform vec2 page = vec2(1440.0, 900.0); uniform float dot = 2.0; uniform float per = 1.0; uniform vec3 gas = vec3(0.4); uniform vec3 solid = vec3(0.6);

float pattern(ivec2 c) { int v = 0; for (int k = 0; k < 3; k++) { int x = (c.x >> k) & 1, y = (c.y >> k) & 1; v += (y == 0 ? (x == 0 ? 0 : 2) : (x == 0 ? 3 : 1)) << (2 * (2 - k)); } return (float(v) + 0.5) / 64.0; }
float hash(vec2 p) { p = fract(p * vec2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y); }

void fragment()
{
	ivec2 cell = ivec2(floor(FRAGCOORD.xy / dot)); vec2 p = (vec2(cell) + 0.5) * dot / per, mid = vec2(page.x * 0.5, page.y * 0.46), q = (p - mid) / vec2(460.0, 400.0);
	float far = length(q), cloud = noise(p * 0.006 + 7.0) * 0.6 + noise(p * 0.015) * 0.3 + noise(p * 0.04) * 0.1, glow = clamp(1.05 - far, 0.0, 1.0) * (0.35 + 0.9 * cloud);
	vec3 c = vec3(0.018, 0.022, 0.034); float n = pattern(cell); if (glow * 0.62 > n) c = mix(gas, solid, smoothstep(0.55, 0.75, cloud)) * (0.10 + 0.13 * glow); else c += gas * 0.03 * glow; COLOR = vec4(c, 1.0);
}
