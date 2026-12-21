import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, crop as CR, fade as F
D='/tmp/p-ida-hush'
orig=C.palette
def palette(a,mask,n):
    p=orig(a,mask,n)
    sel=mask&(a[...,0]>1.8*a[...,1])&(a[...,0]>1.8*a[...,2])&(a[...,0]>0.25)
    if sel.sum()>=2:
        blood=np.array([0x9E,0x1A,0x17])/255.; p=np.vstack([p,blood[None,:]])
        print('blood',sel.sum(),(blood*255).round(),file=sys.stderr)
    if len(sys.argv)>2: p=np.vstack([p,(np.array([0xCD,0xD3,0xDA])/255.)[None,:]])
    return p
C.palette=palette
tone=dict(shadow=(0.78,0.92,1.30),light=(1.03,1.0,0.95)); C.SRC=D+'/cut.png'
W=float(sys.argv[1]); c=(round(430-58*W/120), 83, round(430-58*W/120)+round(W), 83+round(W*72/120))
C.CROP=c; im,pal=K.render(n=14,gamma=0.8,sat=1.15,tone=tone)
print('crop',c, CR.head_metrics(np.array(im)[...,3]>0))
im.save(D+'/v.png'); a=np.array(im)[...,3]>0; xs=np.nonzero(a.any(0))[0]
F.fade(D+'/v.png',xs.min()==0,xs.max()==119)
