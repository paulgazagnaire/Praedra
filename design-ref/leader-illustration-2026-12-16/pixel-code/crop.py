# Crop for painted leader portraits, matched to the roster: hair top at row 2, head about 30.5 px wide
# (mean figure width 7-20 rows under the top), head centred at x 58, in the 120x72 box.
import numpy as np
from PIL import Image
def head_metrics(alpha):
    ys, xs = np.nonzero(alpha); t = ys.min()
    w = np.mean([alpha[y].sum() for y in range(t + 7, t + 20)]); cx = np.mean(np.nonzero(alpha[t:t + 20])[1])
    return t, w, cx
def crop_for(cut_png, render, target_w=30.5, top=2, cx_out=58):
    a = np.array(Image.open(cut_png))[..., 3] > 140; ys, xs = np.nonzero(a); t = ys.min()
    cx = int(np.mean(np.nonzero(a[t:t + 180])[1]))
    h = 500.0
    for _ in range(6):
        s = 72 / h; c = (round(cx - cx_out / s), round(t - top / s), round(cx - cx_out / s) + round(120 / s), round(t - top / s) + round(h))
        im = render(c); tt, w, ccx = head_metrics(np.array(im)[..., 3] > 0)
        h *= w / target_w
    return c, im, (tt, w, ccx)
