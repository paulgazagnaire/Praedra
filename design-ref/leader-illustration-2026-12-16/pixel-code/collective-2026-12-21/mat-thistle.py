import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, crop as CR, fade as F
D='/tmp/p-mat-thistle'
orig=C.palette
extra=[[0x8A,0x2C,0x24],[0xE4,0xE2,0xDC],[0xB4,0xB2,0xAC],[0x80,0x7E,0x7A]]
def palette(a,mask,n):
    p=orig(a,mask,n-len(extra)+2)
    return np.vstack([p,np.array(extra)/255.])
C.palette=palette
tone=dict(shadow=(0.78,0.92,1.30),light=(1.03,1.0,0.95)); C.SRC=D+'/cut.png'
cx,top,W=float(sys.argv[1]),int(sys.argv[2]),float(sys.argv[3]); g=float(sys.argv[4])
left=round(cx-58*W/120); c=(left,top,left+round(W),top+round(W*72/120))
C.CROP=c; im,pal=K.render(n=14,gamma=g,sat=1.05,tone=tone)
print('crop',c, CR.head_metrics(np.array(im)[...,3]>0))
im.save(D+'/v.png'); a=np.array(im)[...,3]>0; xs=np.nonzero(a.any(0))[0]
F.fade(D+'/v.png',xs.min()==0,xs.max()==119)
v=Image.open(D+'/v.png').convert('RGBA'); bg=Image.new('RGBA',(120,72),(12,15,23,255)); bg.alpha_composite(v)
src=Image.open(D+'/src.img').crop(c).resize((480,288))
out=Image.new('RGB',(480,580)); out.paste(bg.resize((480,288),Image.NEAREST),(0,0)); out.paste(src,(0,292)); out.save('/tmp/mat-prev.png')
print('colours',len(set(map(tuple,np.array(v)[np.array(v)[...,3]>0][:, :3].tolist()))))
