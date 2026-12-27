// What first_light and the moment before it (dot_picture) share: the stars over Charter, and the air along its edge.
vec3 air_hash(vec2 p) { vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return fract((q.xxy + q.yzz) * q.zyx); }
// over: how many kilometres over the edge of the globe we look past it
vec3 stars(vec2 at, float over) { vec3 h = air_hash(at); float big = h.y * h.y * h.y * h.y; return step(0.9965, h.x) * mix(vec3(1.0, 0.90, 0.80), vec3(0.75, 0.86, 1.0), h.z) * (0.16 + 3.0 * big) * smoothstep(2.0, 14.0, over); }
// side: 1 where the dawn stands on the edge, less and less away from it
float dawn(float side) { return exp(-(1.0 - side) * 26.0) + 0.35 * exp(-(1.0 - side) * 7.0); }
vec3 dawn_air(float up) { return vec3(6.0, 4.9, 3.5) * exp(-up * 1.1) + vec3(0.128, 0.069, 0.035) * exp(-up * 0.36) + vec3(0.192, 0.128, 0.218) * exp(-up * 0.13); }
vec3 night_air(float up) { return vec3(0.20, 0.17, 0.12) * exp(-up * 1.2) + vec3(0.050, 0.085, 0.150) * exp(-up * 0.35); }
vec3 air(float up, float down, float side) { return dawn_air(up) * dawn(side) * exp(-down * 1.1) + night_air(up) * exp(-down * 0.5) * (0.6 + 0.9 * exp(-(1.0 - side) * 3.0)); } // the thin line of the night air: ivory, slate blue over it
