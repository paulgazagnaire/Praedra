# Leader portrait backgrounds (Hand): ship window with nebula + stars, drawn in code. 120x72, 1 px.
import numpy as np
from PIL import Image
W, H = 120, 72
def rng(seed): return np.random.default_rng(seed)
def vnoise(w, h, cell, r):
    gx, gy = w // cell + 2, h // cell + 2
    g = r.random((gy, gx))
    y, x = np.mgrid[0:h, 0:w] / cell
    x0, y0 = x.astype(int), y.astype(int); fx, fy = x - x0, y - y0
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = g[y0, x0] * (1 - fx) + g[y0, x0 + 1] * fx
    b = g[y0 + 1, x0] * (1 - fx) + g[y0 + 1, x0 + 1] * fx
    return a * (1 - fy) + b * fy
def fbm(w, h, r, cells=(40, 20, 10, 5), amps=(1, .5, .25, .12)):
    n = sum(a * vnoise(w, h, c, r) for c, a in zip(cells, amps)); return (n - n.min()) / (n.max() - n.min())
def hexc(s): return np.array([int(s[i:i+2], 16) for i in (1, 3, 5)], float) / 255
def atkinson(a, pal, mask=None):
    a = a.copy(); h, w, _ = a.shape; out = np.zeros((h, w), int)
    for y in range(h):
        for x in range(w):
            if mask is not None and not mask[y, x]: continue
            c = a[y, x]; i = int(np.argmin(((pal - c) ** 2 * [.3, .59, .11]).sum(1))); out[y, x] = i
            e = (c - pal[i]) / 8
            for dx, dy in ((1,0),(2,0),(-1,1),(0,1),(1,1),(0,2)):
                xx, yy = x + dx, y + dy
                if 0 <= xx < w and yy < h and (mask is None or mask[yy, xx]): a[yy, xx] += e
    return out
