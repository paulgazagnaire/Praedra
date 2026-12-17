# Shared crop for painted leader portraits: 5:3 box around the leader's own head, 620 px tall on the 864x1152 painting,
# 60 px of air above the head, centred on the head. Same scale for every leader; nothing cut at the sides.
import numpy as np
from PIL import Image
def crop_for(cut_png, h=620, above=60):
    a = np.array(Image.open(cut_png))[..., 3] > 140; ys, xs = np.nonzero(a); t = ys.min()
    cx = int(np.mean(np.nonzero(a[t:t + 180])[1])); w = round(h * 120 / 72)
    return (cx - w // 2, t - above, cx - w // 2 + w, t - above + h)
