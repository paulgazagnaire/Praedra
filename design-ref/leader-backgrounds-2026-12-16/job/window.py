import sys; sys.path.insert(0, '/tmp/bg')
from bg import *
VOID = ['#05060A', '#0A0C16', '#121528', '#1C1B36', '#2A2248', '#3A2C58', '#173040', '#22485A', '#4B3F72']
WALL = {'wall': '#0C0F17', 'seam': '#090B11', 'frameD': '#141925', 'frame': '#232A3A', 'frameL': '#3A4458', 'sill': '#2C3446'}
STAR = ['#54638A', '#8E9BC0', '#B8C2E0', '#EEF1F8']
WIN = (8, 6, 112, 56)  # x0, y0, x1, y1 (inner glass)
CH = 4                  # chamfer
def inside(x0, y0, x1, y1, ch):
    y, x = np.mgrid[0:H, 0:W]
    m = (x >= x0) & (x < x1) & (y >= y0) & (y < y1)
    for cx, cy, sx, sy in ((x0, y0, 1, 1), (x1 - 1, y0, -1, 1), (x0, y1 - 1, 1, -1), (x1 - 1, y1 - 1, -1, -1)):
        m &= ~(((x - cx) * sx + (y - cy) * sy) < ch)
    return m
def nebula(seed):
    r = rng(seed)
    n1 = fbm(W, H, r); n2 = fbm(W, H, r, cells=(30, 15, 7, 4)); band = fbm(W, H, r, cells=(60, 30, 12, 6))
    y, x = np.mgrid[0:H, 0:W]
    # a diagonal drift of gas, brightest upper right, away from her face
    lane = np.exp(-(((x - 0.9 * y) - 70) / 38.0) ** 2)
    v = np.clip((n1 * 0.7 + band * 0.5) * lane - 0.25, 0, 1) ** 1.3 * 1.6
    tint = np.clip(n2 * 1.4 - 0.3, 0, 1)  # violet vs teal mix
    vio, tea, base = hexc('#3A2C58'), hexc('#22485A'), hexc('#05060A')
    col = base + v[..., None] * ((1 - tint[..., None]) * vio + tint[..., None] * tea) * 1.25
    return np.clip(col, 0, 1)
def stars(seed, n=70):
    r = rng(seed + 7); out = []
    for _ in range(n):
        x, y = r.integers(0, W), r.integers(0, H); b = r.choice(4, p=[.55, .27, .13, .05]); out.append((x, y, b))
    return out
def frame_layer():
    img = np.zeros((H, W, 3)); img[:] = hexc(WALL['wall'])
    # flat ceramic panels: faint seams
    for sx in (0, 40, 80): img[:, sx] = hexc(WALL['seam'])
    x0, y0, x1, y1 = WIN
    for d, key in ((3, 'frameD'), (2, 'frame'), (1, 'frameL')):
        m = inside(x0 - d, y0 - d, x1 + d, y1 + d, CH + d)
        img[m] = hexc(WALL[key])
    # sill below the glass, lit from the window
    img[y1 + 1:y1 + 3, x0 - 1:x1 + 1] = hexc(WALL['sill'])
    return img, inside(x0, y0, x1, y1, CH)
def space_window(seed=3, moving=False, t=0.0, streak_frac=0.35):
    img, glass = frame_layer()
    sky = nebula(seed) * (0.55 if moving else 1.0)
    pal = np.array([hexc(c) for c in VOID])
    q = atkinson(sky, pal, glass)
    img[glass] = pal[q][glass]
    starpal = [hexc(c) for c in STAR]
    r = rng(seed + 99)
    for i, (x, y, b) in enumerate(stars(seed)):
        if moving and r.random() < streak_frac:
            L = int(r.integers(4, 13)); speed = 60 + 10 * L
            hx = int((x - t * speed) % (W + 20)) - 10
            for k in range(L):
                xx = hx + k
                if 0 <= xx < W and glass[y, xx]:
                    lvl = b if k == 0 else max(0, b - 1 - (k * 3) // L)
                    if k > 0 and (k + y) % 2 and k > L // 2: continue   # dithered fading tail
                    img[y, xx] = starpal[lvl]
        elif glass[y, x]:
            img[y, x] = starpal[b]
    return (img * 255).round().astype(np.uint8)
def compose(bgimg, portrait):
    im = Image.fromarray(bgimg, 'RGB').convert('RGBA'); im.alpha_composite(portrait); return im
