import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, crop as CR, fade as F
D,cx,headtop,W=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),float(sys.argv[4])
orig=C.palette
def palette(a,mask,n):
    p=orig(a,mask,n)
    return np.vstack([p,np.array([[0x3E,0x44,0x4C],[0x6E,0x76,0x80]])/255.])
if len(sys.argv)>5: C.palette=palette
tone=dict(shadow=(0.78,0.92,1.30),light=(1.03,1.0,0.95)); C.SRC=D+'/cut.png'
left=round(cx-58*W/120); top=headtop-12
c=(left,top,left+round(W),top+round(W*72/120)); C.CROP=c
im,pal=K.render(n=14,gamma=0.8,sat=1.15,tone=tone); print('crop',c)
im.save(D+'/v.png'); a=np.array(im)[...,3]>0; xs=np.nonzero(a.any(0))[0]
F.fade(D+'/v.png',xs.min()==0,xs.max()==119)
