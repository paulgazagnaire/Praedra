"""The game's icon as dots: python draw.py SKY.png OUT.json [LOOK.png]      (needs numpy and Pillow; OUT.json is godot/art/app-icon.json)
The Chair in front of space (Paul 2026-12-25: "putting the Chair's face with a space background"; "A but center the Chair and push the dither a bit more"). The face comes from godot/art/leaders/two-sides.json, lit again: warm from the dawn at the left, blue from
the gas at the right. SKY.png is the home screen's own sky without ships, ring and name, before it is put into dots, 720 by 720 points (project folder, specs/ui/game-icon-2026-12-25/code). make-icns.py makes the Mac app's icon file out of the dots."""
import base64, json, os, sys, zlib
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__)); N, S = 103, 6; M = N * S  # so many dots wide, drawn so many times finer
STEPS, CONTRAST = 3, 1.06  # fewer steps of brightness than on the home screen (5): the dots show more
yy, xx = np.mgrid[0:M, 0:M]; X, Y = (xx + .5) / M, (yy + .5) / M
ink = lambda h: np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], float) / 255
def smooth(a, b, v): t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def blur(a, dots): return np.asarray(Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(dots * S)), float) / 255
def ramp(t, *c): a, b, d, e = (ink(h) for h in c); return np.where(t < .33, a + (b - a) * t * 3, np.where(t < .66, b + (d - b) * (t * 3 - 1), d + (e - d) * (t * 3 - 2)))


def noise(freq, seed):
    r = np.random.default_rng(seed); out, amp, total = np.zeros((M, M)), 1, 0
    for o in range(5): n = int(freq * 2 ** o) + 2; k = M + 2 * M // n; out += amp * np.asarray(Image.fromarray(r.random((n + 1, n + 1)).astype(np.float32)).resize((k, k), Image.BICUBIC))[:M, :M]; total += amp; amp *= .5
    return out / total


def space(sky):
    c = np.asarray(Image.open(sky).convert("RGB").resize((M, M), Image.LANCZOS, box=(0, 60, 660, 720)), float)[:, ::-1] / 255 * 1.1  # turned round: the painting is lit from the left, so the sun belongs there
    c = c + ink("1f4bb8") * (np.exp(-(np.hypot(X - .72, Y - .36) / .5) ** 2 * 1.6) * (.40 + .8 * smooth(.3, .7, noise(3, 3))))[..., None]; r = np.random.default_rng(5)
    for _ in range(34):
        x, y = r.integers(0, N, 2); b = r.random() ** 2.2 * .8 + .2
        if y < .62 * N - .5: c[y * S:(y + 1) * S, x * S:(x + 1) * S] += np.array([.9, .95, 1.]) * b
    return c


def chair(wide, top):
    """The Chair, the middle of the head in the middle of the icon, the hair's top at `top`; `wide` is the whole painting's width. All in shares of the icon."""
    d = json.load(open(os.path.join(HERE, "../../godot/art/leaders/two-sides.json")))["hand"]; w, h = d["w"], d["h"]; inks = np.frombuffer(bytes.fromhex(d["inks"]), np.uint8).reshape(-1, 3); read = lambda k: np.frombuffer(zlib.decompress(base64.b64decode(d[k])), np.uint8).reshape(h, w)
    grey = np.asarray(Image.fromarray(inks[read("points")]).convert("L"), float); solid = (np.cumsum(read("cover").astype(int), 1) & 255).astype(np.uint8)
    broad = np.asarray(Image.fromarray(grey.astype(np.uint8)).filter(ImageFilter.GaussianBlur(9)), float); fine = np.clip((grey - broad) * 1.5 + 128 + (broad - 190) * .9, 0, 255)  # the cuts of the mask deeper, the broad light flatter
    gy, gx = np.mgrid[0:h, 0:w]; oval = lambda ex, ey, rx, ry: np.clip(.5 - 4 * (np.hypot((gx - ex) / rx, (gy - ey) / ry) - 1), 0, 1)
    for ex, ey in ((225.6, 162), (285, 162)):  # the eyes are blank marble under heavy lids
        ball = oval(ex, ey + .8, 13.5, 4.8); lid = oval(ex, ey - 1.9, 16.5, 7.2) * (gy < ey + 1) * (1 - ball); low = oval(ex, ey + 2.6, 14.5, 7.5) * (gy >= ey + 1) * (1 - ball); fine = fine * (1 - lid) * (1 - low) * (1 - ball) + lid * 34 + low * 88 + ball * 250
    cut = Image.fromarray(np.dstack([fine] * 3 + [solid]).astype(np.uint8), "RGBA"); cut = cut.convert("RGBa").resize((int(wide * M), int(int(wide * M) * h / w)), Image.LANCZOS).convert("RGBA")
    flat = Image.new("RGBA", (M, M)); flat.paste(cut, (int((.5032 - wide / 2) * M), int((top - wide * 50 / 512) * M))); a = np.asarray(flat, float) / 255; cover = a[..., 3]; light = np.clip((a[..., 0] - .19) / .53, 0, 1) ** 1.08
    on = cover > .5; any_ = on.any(1); left = np.where(any_, on.argmax(1), M / 2); right = np.where(any_, M - 1 - on[:, ::-1].argmax(1), M / 2); across = np.clip((xx - ((left + right) / 2)[:, None]) / np.maximum((right - left) / 2, 1)[:, None], -1, 1); across = blur(across * .5 + .5, 3) * 2 - 1
    t = np.clip(light, 0, .999)[..., None]; k = smooth(.55, -.35, across)[..., None]; c = ramp(t, "0a145a", "1d49b8", "5b97f4", "d2e6ff") * (1 - k) + ramp(t, "030409", "4b4a72", "d9c8b4", "fffdf6") * k
    edge = np.clip(cover - blur(cover, 1.4), 0, 1) * cover; c = c + edge[..., None] * (ink("ffe9c8") * (smooth(-.2, -.9, across) * 1.6)[..., None] + ink("6aa4ff") * (smooth(.1, .9, across) * 2.6)[..., None])
    return np.clip(c, 0, 1.2) * (1 - .60 * smooth(.82, 1.02, Y))[..., None], cover


def picture(sky, wide, top): c, (f, m) = space(sky), chair(wide, top); return c * (1 - m)[..., None] + f * m[..., None]


def dots(c):
    """As godot/Scripts/Home/dot_picture.gdshader: the brightness in steps, a pattern of 8 by 8 between two steps, the colour as it is."""
    b = np.array([[0]])
    while len(b) < 8: b = np.block([[4 * b, 4 * b + 2], [4 * b + 3, 4 * b + 1]])
    c = np.clip((c.reshape(N, S, N, S, 3).mean((1, 3)) - .5) * CONTRAST + .5, 0, 1); l = np.maximum(c.max(2), 1e-4); q = np.floor(l * STEPS + np.tile(b / 64, (N // 8 + 1,) * 2)[:N, :N] * .98 + 1 / 128) / STEPS; return np.clip(c / l[..., None] * q[..., None], 0, 1)


def pack(a):
    q = Image.fromarray((a * 255 + .5).astype(np.uint8)).quantize(255, method=Image.Quantize.MEDIANCUT, kmeans=3, dither=Image.Dither.NONE); return {"w": len(a), "inks": bytes(q.getpalette()[:765]).hex(), "points": base64.b64encode(zlib.compress(np.asarray(q).tobytes(), 9)).decode()}


if __name__ == "__main__":
    big = dots(picture(sys.argv[1], 1.62, .075)); near = Image.fromarray((np.clip((picture(sys.argv[1], 2.05, .02) - .5) * 1.15 + .5, 0, 1) * 255).astype(np.uint8)); sizes = {"128": pack(big)}  # 64 points and less: closer, and smooth
    for px, b in ((64, 52), (32, 26), (16, 14)): sizes[str(px)] = pack(np.asarray(near.resize((b, b), Image.LANCZOS), float) / 255)
    json.dump({"_about": "The game's icon as dots, no image file: drawn by tools/app-icon/draw.py, made into the Mac app's icon by tools/app-icon/make-icns.py when the app is built. For each size: inks = up to 255 colours, points = one ink for each dot, row by row, zlib in base64.", "sizes": sizes}, open(sys.argv[2], "w"), indent=0)
    if len(sys.argv) > 3: Image.fromarray((big * 255 + .5).astype(np.uint8)).resize((824, 824), Image.NEAREST).save(sys.argv[3])
