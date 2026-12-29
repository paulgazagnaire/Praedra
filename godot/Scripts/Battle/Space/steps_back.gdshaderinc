// The ground steps back behind the ships while the camera is high (SpaceMap.StepsBack). All of it gives up a part of its light, and what is lighter than BACK_FROM gives up
// more, up to `most` times that: so white ice comes close to a hull instead of outshining it, and a splinter in the ring still glitters. The shade gives up least: it is to
// stay a colour with its streams in it, and the edge of the world's shadow the strongest line.
const float BACK_FROM = 0.06;
uniform float steps_back = 1.0;
vec3 stepped_back(vec3 c, float all, float white, float most) { return c * pow(steps_back, all) * pow(clamp(dot(c, vec3(0.30, 0.55, 0.15)) / BACK_FROM, 1.0, most), white * (steps_back - 1.0)); }
