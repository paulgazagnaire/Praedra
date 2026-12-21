import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, crop as CR, fade as F
D='/tmp/p-captain-sunday'
orig=C.palette
RED=[0x9E,0x1A,0x17]; STEEL=[[0xDD,0xE2,0xE8],[0xB0,0xB7,0xC0],[0x84,0x8C,0x96],[0x55,0x5C,0x66],[0x31,0x15,0x0C],[0x4D,0x29,0x1A],[0x74,0x43,0x2B],[0x95,0x60,0x42]]
mode={'red':True}
def palette(a,mask,n):
    ex=STEEL+([RED] if mode['red'] else [])
    p=orig(a,mask,n-len(ex)+2)
    return np.vstack([p,np.array(ex)/255.])
C.palette=palette
tone=dict(shadow=(0.97,0.97,1.04),light=(1.02,1.0,0.97)); C.SRC=D+'/cut.png'
cx,top,W,g=float(sys.argv[1]),int(sys.argv[2]),float(sys.argv[3]),float(sys.argv[4])
left=round(cx-58*W/120); c=(left,top,left+round(W),top+round(W*72/120)); C.CROP=c
def rend():
    im,pal=K.render(n=int(sys.argv[5]) if len(sys.argv)>5 else 14,gamma=g,sat=1.05,tone=tone); return np.array(im)
A=rend(); mode['red']=False; B=rend()
def box(x0,y0,x1,y1):
    s=120/W; return (int((x0-left)*s),int((y0-top)*s),int((x1-left)*s)+1,int((y1-top)*s)+1)
allowed=np.zeros((72,120),bool)
for b in [box(165,280,370,510),box(550,150,608,255),box(465,150,515,265)]:
    allowed[max(0,b[1]):b[3],max(0,b[0]):b[2]]=True
isred=(A[...,0]==RED[0])&(A[...,1]==RED[1])&(A[...,2]==RED[2])&(A[...,3]>0)
out=A.copy(); sel=isred&~allowed; out[sel]=B[sel]
print('crop',c,'red kept',(isred&allowed).sum(),'red removed',sel.sum())
Image.fromarray(out).save(D+'/v.png'); a=out[...,3]>0; xs=np.nonzero(a.any(0))[0]
F.fade(D+'/v.png',xs.min()==0,xs.max()==119)
v=Image.open(D+'/v.png').convert('RGBA'); bg=Image.new('RGBA',(120,72),(12,15,23,255)); bg.alpha_composite(v)
src=Image.open(D+'/src.img').crop(c).resize((480,288))
o=Image.new('RGB',(480,580)); o.paste(bg.resize((480,288),Image.NEAREST),(0,0)); o.paste(src,(0,292)); o.save('/tmp/sun-prev.png')
print('colours',len({tuple(p) for p in np.array(v).reshape(-1,4) if p[3]>0}))
