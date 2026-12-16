import sys, glob, os; sys.path.insert(0,'/tmp/cassia'); sys.path.insert(0,'/tmp/bg')
import numpy as np
from PIL import Image
import color as C, color2 as K
os.makedirs('/tmp/leaders/out', exist_ok=True)
tone=dict(shadow=(0.78,0.92,1.30),light=(1.03,1.0,0.95))
for f in sorted(glob.glob('/tmp/leaders/cutref/*.png')):
    slug=os.path.basename(f)[:-4]
    a=np.array(Image.open(f))[...,3]>140
    cols=a.sum(0); xr=None
    for x in range(150, a.shape[1]):
        if cols[x]==0: xr=x; break
    ys=np.nonzero(a[:, :xr].any(1))[0]; xs=np.nonzero(a[:, :xr].any(0))[0]
    crop=(int(xs.min()), int(max(0, ys.min()-12)), int(xs.max()+1), a.shape[0])
    C.SRC=f; C.CROP=crop
    im,pal=K.render(n=14,gamma=0.8,sat=1.15,tone=tone)
    im.save(f'/tmp/leaders/out/leader-portrait-{slug}.png'); print(slug, crop, len(pal))
