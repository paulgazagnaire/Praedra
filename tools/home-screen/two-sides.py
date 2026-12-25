"""The two faces of the page where you choose your side, as data (no image file in the game): python two-sides.py CHAIR-CUT.png TAVI-CUT.png OUT.json
Each cut-out (the painting without its ground) is made as small as the picture in dots needs it, 512 by 640 points, in 255 colours of its own; colour and cover are written row by row, squeezed (zlib) and in base64."""
import sys, json, zlib, base64
import numpy as np
from PIL import Image
W, H = 512, 640
def one(f):
    im = Image.open(f).convert('RGBA'); a = np.asarray(im, np.float32); cover = a[..., 3:] / 255
    im = Image.fromarray(np.dstack([(a[..., :3] * cover), a[..., 3]]).clip(0, 255).astype(np.uint8), 'RGBA').resize((W, H), Image.LANCZOS)  # colours weighed by cover, or the old ground shines at the edge
    a = np.asarray(im, np.float32); cover = a[..., 3:4] / 255; rgb = np.where(cover > 0.02, a[..., :3] / np.maximum(cover, 0.02), 0).clip(0, 255).astype(np.uint8); alpha = a[..., 3].astype(np.uint8)
    ink, on = rgb.astype(np.float32), alpha > 140  # past the edge the colour of the edge goes on, or a dark seam would show round the head
    for _ in range(4):
        n, s = np.zeros((H, W)), np.zeros((H, W, 3))
        for d in ((0, 1), (0, -1), (1, 0), (-1, 0)): m = np.roll(on, d, (0, 1)); n += m; s += np.roll(ink, d, (0, 1)) * m[..., None]
        new = ~on & (n > 0); ink[new] = (s / np.maximum(n, 1)[..., None])[new]; on = on | new
    seen = Image.fromarray(np.where(on[..., None], ink, 0).clip(0, 255).astype(np.uint8)); pal = seen.quantize(255, method=Image.Quantize.MEDIANCUT, kmeans=3, dither=Image.Dither.NONE)
    ix = np.asarray(pal); ink = pal.getpalette()[:255 * 3]; pack = lambda b: base64.b64encode(zlib.compress(b.tobytes(), 9)).decode()
    up = lambda m: np.diff(m.astype(np.int16), axis=1, prepend=0).astype(np.uint8)  # the cover changes slowly along a row: its steps squeeze better
    return {'w': W, 'h': H, 'inks': ''.join('%02x' % v for v in ink), 'points': pack(ix), 'cover': pack(up((alpha >> 3 << 3)))}
out = {'_about': 'The Chair and Tavi Varsk for the page where you choose your side: pixel data made by tools/home-screen/two-sides.py from the approved paintings, no image file. inks = up to 255 colours; points = one ink for each point, row by row; cover = how solid each point is, as steps along the row; both zlib in base64.', 'hand': one(sys.argv[1]), 'collective': one(sys.argv[2])}
open(sys.argv[3], 'w').write(json.dumps(out, indent=0)); print({k: (len(v['points']), len(v['cover'])) for k, v in out.items() if k != '_about'})
