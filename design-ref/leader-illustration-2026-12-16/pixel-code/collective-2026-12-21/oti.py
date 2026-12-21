import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, crop as CR, fade as F
D='/tmp/p-oti'
cx,top,W=float(sys.argv[1]),int(sys.argv[2]),float(sys.argv[3]); spread=float(sys.argv[4])
left=round(cx-58*W/120); c=(left,top,left+round(W),top+round(W*72/120)); C.CROP=c
tone=dict(shadow=(0.97,0.97,1.04),light=(1.02,1.0,0.97)); C.SRC=D+'/cut.png'
im,pal=K.render(n=14,gamma=1.0,sat=1.05,tone=tone); v=np.array(im)
print('crop',c,CR.head_metrics(v[...,3]>0))
S=np.array(Image.open(D+'/src.img').convert('RGB').crop(c).resize((120,72),Image.BOX)).astype(float)
R,G,B=S[...,0],S[...,1],S[...,2]; alpha=v[...,3]>0
B8=np.array([[0,32,8,40,2,34,10,42],[48,16,56,24,50,18,58,26],[12,44,4,36,14,46,6,38],[60,28,52,20,62,30,54,22],[3,35,11,43,1,33,9,41],[51,19,59,27,49,17,57,25],[15,47,7,39,13,45,5,37],[63,31,55,23,61,29,53,21]])/64-0.5
def hx(s): return [int(s[i:i+2],16) for i in (1,3,5)]
def quant(mask,pal,sp):
    pal=np.array([hx(p) for p in pal],float)
    for y,x in zip(*np.nonzero(mask)):
        col=S[y,x]+sp*B8[y%8,x%8]; v[y,x,:3]=pal[((pal-col)**2).sum(1).argmin()]
def s2o(x0,y0,x1,y1):
    s=120/W; return max(0,int((x0-left)*s)),max(0,int((y0-top)*s)),int((x1-left)*s)+1,int((y1-top)*s)+1
# hook first (steel), box
hook=np.zeros((72,120),bool); b=s2o(195,260,360,450); hook[b[1]:b[3],b[0]:b[2]]=True
mx=S.max(2); mn=S.min(2)
steel=hook&alpha&(mx-mn<40)
quant(steel,['#DDE2E8','#B0B7C0','#84909A','#555C66','#33383F'],spread)
# blood: dark saturated red
bb=np.zeros((72,120),bool)
for b in [s2o(395,270,500,360),s2o(370,340,560,600)]: bb[b[1]:b[3],b[0]:b[2]]=True
blood=bb&alpha&~steel&(R>G*2.0)&(R<float(sys.argv[5]))
# skin: reddish
skin=alpha&~steel&~blood&(R>G*1.3)&(R>B*1.25)&(R>70)
RAMP=['#4D120D','#80342D','#AD3729','#B54D41','#DA523B','#D6624D','#ED6045','#F16F53','#FC8564']
quant(skin,RAMP,spread)
quant(blood,['#1C0706','#3A0E0B'],10)
eb=np.zeros((72,120),bool); b=s2o(385,205,495,240); eb[b[1]:b[3],b[0]:b[2]]=True
eye=eb&alpha&(S.sum(2)>float(sys.argv[6]))&(R-G<70)
quant(eye,['#EECBA2','#E19F7D'],8); print('eye',eye.sum())
# EYE2: his left eye (viewer's right) sits in shadow and is too dim for the mask; Paul 2026-12-21 'looks fucked'
for (x,y,h) in [(67,24,'#EECBA2'),(68,24,'#E19F7D'),(66,24,'#4D120D'),(69,24,'#4D120D'),(67,25,'#80342D'),(68,25,'#80342D')]: v[y,x,:3]=hx(h)
print('steel',steel.sum(),'blood',blood.sum(),'skin',skin.sum())
Image.fromarray(v).save(D+'/v.png'); xs=np.nonzero(alpha.any(0))[0]
F.fade(D+'/v.png',xs.min()==0,xs.max()==119)
vv=Image.open(D+'/v.png').convert('RGBA'); bg=Image.new('RGBA',(120,72),(12,15,23,255)); bg.alpha_composite(vv)
t=json=None
import json
tv=json.load(open('/home/user/praedra/godot/art/leaders/leader-pictures.json'))['leader']['TaviVarsk']
import re
L='abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ'; ti=Image.new('RGBA',(120,72),(12,15,23,255)); px=ti.load()
for y,row in enumerate(tv['rows'].split('/')):
    x=0
    for m in re.finditer(r'([A-Za-z_])(\d*)',row):
        n=int(m.group(2) or 1)
        if m.group(1)!='_':
            for i in range(n): px[x+i,y]=tuple(hx(tv['pal'][L.index(m.group(1))]))+(255,)
        x+=n
o=Image.new('RGB',(968,580)); o.paste(bg.resize((480,288),Image.NEAREST),(0,0)); o.paste(ti.resize((480,288),Image.NEAREST),(488,0)); o.paste(Image.open(D+'/src.img').crop(c).resize((480,288)),(0,292)); o.save('/tmp/oti-prev.png')
print('colours',len({tuple(p) for p in np.array(vv).reshape(-1,4) if p[3]>0}))
