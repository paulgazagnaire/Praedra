// Charter: what the air at the edge of its world does to things that go down behind it (ring, houses on it, lifts). Needs: middle, radius, day_from.
// at: the point, kilometres; returns the light of the air and how much of it lies before the point; w 2: behind the world.
vec4 charter_air(vec3 at, vec3 eye) {
	vec3 d = at - eye; float far = length(d); d /= far; vec3 to = middle - eye; float along = dot(to, d), near2 = dot(to, to) - along * along, up = max(sqrt(near2) - radius, 0.0);
	if (near2 < radius * radius && along - sqrt(radius * radius - near2) < far - 0.4) return vec4(0.0, 0.0, 0.0, 2.0);
	vec3 rim = normalize(d * along - to); float day = smoothstep(-0.34, 0.42, dot(rim, day_from)), before = smoothstep(-22.0, 6.0, far - along);
	vec3 halo = (vec3(0.95, 0.84, 0.66) * exp(-up * 1.9) * 0.95 + vec3(0.26, 0.40, 0.62) * exp(-up * 0.62) * 0.55 + vec3(0.10, 0.17, 0.30) * exp(-up * 0.17) * 0.22) * (0.05 + day);
	return vec4(halo, before * clamp(exp(-up * 0.75) * 1.25, 0.0, 1.0));
}
