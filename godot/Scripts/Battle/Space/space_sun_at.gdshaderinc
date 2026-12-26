// For things with a mesh of their own (SpaceKit, SpacePlate): how much of the sun a spot sees past everything solid. Needs space_shade.gdshaderinc before it.
float sun_at(vec3 p, vec3 n) {
#ifdef NO_SHADE
	return 1.0;
#else
	float up = p.y - gas_y; if (up < -9.0) return 1.0; if (up < 0.0) return shade_on_gas(p.xz);
	vec2 size = vec2(textureSize(shade_top, 0)), u = ((p.xz - sun_dir.xz * (up / sun_dir.y)) / shade_span + 0.5) * size - 0.5, f = fract(u);
	ivec2 at = ivec2(floor(u)); if (at.x < 1 || at.y < 1 || at.x > int(size.x) - 4 || at.y > int(size.y) - 4) return 1.0;
	float nl = max(dot(n, sun_dir), 0.04), free = 0.10 + 1.6 * shade_span / size.x * length(n.xz) * sun_dir.y / nl; free = min(free, 1.2);
	float lit = 0.0; vec3 wx = vec3(1.0 - f.x, 1.0, f.x), wy = vec3(1.0 - f.y, 1.0, f.y);
	for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++) lit += wx[x] * wy[y] * step(texelFetch(shade_top, at + ivec2(x, y), 0).r * shade_high, up + free);
	return lit * 0.25 * under_clouds((u + 0.5) / size, up);
#endif
}
