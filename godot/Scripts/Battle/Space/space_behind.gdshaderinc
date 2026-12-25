// What lies behind the battle, out of its finished picture (SpaceBehind): one look. Its light is multiplied with its cover (w).
uniform sampler2D behind_view : repeat_disable, filter_linear;
uniform vec2 behind_px = vec2(1920.0, 1080.0); // how many pixels of the big picture it covers
vec4 behind_at(vec2 px) { return textureLod(behind_view, px / behind_px, 0.0); }
