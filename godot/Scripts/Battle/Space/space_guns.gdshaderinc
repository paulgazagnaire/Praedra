// A ship's turrets turn and their barrels kick back (checks G1 and G3; SpaceGuns.cs): which turret a corner belongs to stands in the alpha of its colour.
uniform vec4 gun_at[20];   // metres: what it turns around (x, z), then the cosine and the sine of how far it has turned
uniform vec2 gun_kick[20]; // metres: how far its barrels have slid back
uniform int gun_n = 0;
void swing(inout vec3 p, inout vec3 n, float mark) {
	int code = int(mark * 255.0 + 0.5); if (code >= gun_n * 2) return;
	vec4 g = gun_at[code / 2]; if (code % 2 == 1) p.xz -= gun_kick[code / 2];
	mat2 turn = mat2(vec2(g.z, -g.w), vec2(g.w, g.z)); p.xz = g.xy + turn * (p.xz - g.xy); n.xz = turn * n.xz;
}
