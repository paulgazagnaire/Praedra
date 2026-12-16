import sys; sys.path.insert(0, '/tmp/bg')
from window import *
import window as Wm
# Gunmetal wall: brushed panels, light from the window falling off, seams + rivets. Neutral steel so her slate suit still separates.
METAL = ['#1A1D23', '#252930', '#30353E', '#3D434D', '#4C535E', '#5E6672', '#747C88']
def metal_wall(seed=3, lift=1.0):
    r = rng(seed + 31); y, x = np.mgrid[0:H, 0:W]
    brush = vnoise(W, H, 1, r) * 0  # placeholder
    streak = np.repeat(r.random((H, 1)), W, 1) * 0.5 + vnoise(W, H, 6, r) * 0.5   # horizontal brushing
    x0, y0, x1, y1 = WIN; cx = (x0 + x1) / 2
    glow = np.clip(1 - np.abs(x - cx) / 75, 0, 1) * 0.35 + np.clip((y - y1) / 16, 0, 1) * -0.10 + 0.40
    v = np.clip(glow + (streak - 0.5) * 0.12, 0, 1) * lift
    lo, hi = hexc('#1A1D23'), hexc('#5E6672')
    a = lo + v[..., None] * (hi - lo)
    pal = np.array([hexc(c) for c in METAL])
    img = pal[atkinson(a, pal)]
    # panel seams (dark line + lit edge under it) and rivets
    for sx in (2, 40, 80, 117):
        img[:, sx] = hexc('#14171C'); 
        if sx + 1 < W: img[:, sx + 1] = hexc('#4C535E')
    for sy in (y1 + 6,):
        img[sy, :] = hexc('#14171C'); img[sy + 1, :] = hexc('#4C535E')
    for sx in (5, 37, 43, 77, 83, 114):
        for ry in (2, y1 + 9, H - 3):
            if 0 <= ry < H: img[ry, sx] = hexc('#747C88'); 
            if 0 <= ry + 1 < H: img[ry + 1, sx] = hexc('#1A1D23')
    return img
def frame_metal(seed=3, lift=1.0):
    img = metal_wall(seed, lift)
    x0, y0, x1, y1 = WIN
    for d, c in ((3, '#101318'), (2, '#3A4150'), (1, '#8A93A3')):
        m = inside(x0 - d, y0 - d, x1 + d, y1 + d, CH + d); img[m] = hexc(c)
    m = inside(x0 - 1, y0 - 1, x1 + 1, y1 + 1, CH + 1); 
    # lower/right inner edge in shade
    yy, xx = np.mgrid[0:H, 0:W]; shade = m & ~inside(x0, y0, x1, y1, CH) & ((yy >= y1) | (xx >= x1))
    img[shade] = hexc('#3A4150')
    img[y1 + 1:y1 + 3, x0 - 1:x1 + 1] = hexc('#5E6672'); img[y1 + 3, x0 - 1:x1 + 1] = hexc('#1A1D23')
    return img, inside(x0, y0, x1, y1, CH)
