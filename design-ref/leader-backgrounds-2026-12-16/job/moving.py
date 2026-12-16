import sys; sys.path.insert(0, '/tmp/bg')
from window import *
TRAIL = ['#1E2438', '#2C3550', '#54638A', '#8E9BC0', '#B8C2E0', '#EEF1F8']
LOOP = 4.0; SPAN = W + 24
def base(seed=3, dim=0.45):
    img, glass = frame_layer()
    sky = nebula(seed) * dim
    pal = np.array([hexc(c) for c in VOID]); q = atkinson(sky, pal, glass)
    img[glass] = pal[q][glass]
    return img, glass
def streaks(seed=3, n=26):
    r = rng(seed + 5); out = []
    for _ in range(n):
        y = int(r.integers(WIN[1], WIN[3])); x = float(r.integers(0, SPAN))
        k = int(r.choice([1, 2, 3], p=[.5, .35, .15]))           # speed class: far stars slow, short, dim
        L = int(r.integers(2, 5)) + 4 * (k - 1) + int(r.integers(0, 3))
        top = min(5, 2 + k - (1 if r.random() < .4 else 0))
        out.append((x, y, k, L, top))
    return out
def frame_at(img0, glass, S, t):
    img = img0.copy(); tp = [hexc(c) for c in TRAIL]
    for x, y, k, L, top in S:
        hx = int((x - t * k * SPAN / LOOP) % SPAN) - 12           # moves right to left, loops every LOOP s
        for j in range(L):                                          # head at hx, tail to the right fading out
            xx = hx + j
            lvl = top - (j * (top + 1)) // L
            if lvl < 0 or not (0 <= xx < W) or not glass[y, xx]: continue
            img[y, xx] = tp[lvl]
    return (img * 255).round().astype(np.uint8)
