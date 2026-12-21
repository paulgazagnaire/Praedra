import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, fade as F
from scipy.ndimage import white_tophat
D='/tmp/p-ansel-batten'
left,top,W=119,72,659.0
c=(left,top,left+round(W),top+round(W*72/120)); C.CROP=c; C.SRC=D+'/cut.png'
tone=dict(shadow=(0.97,0.97,1.04),light=(1.02,1.0,0.97))
im,pal=K.render(n=14,gamma=1.0,sat=1.0,tone=tone); v=np.array(im)
full=np.array(Image.open(D+'/src.img').convert('RGB')).astype(float)
S=np.array(Image.open(D+'/src.img').convert('RGB').crop(c).resize((120,72),Image.BOX)).astype(float)
R,G,B=S[...,0],S[...,1],S[...,2]; L=S.sum(2); alpha=v[...,3]>0
B8=np.array([[0,32,8,40,2,34,10,42],[48,16,56,24,50,18,58,26],[12,44,4,36,14,46,6,38],[60,28,52,20,62,30,54,22],[3,35,11,43,1,33,9,41],[51,19,59,27,49,17,57,25],[15,47,7,39,13,45,5,37],[63,31,55,23,61,29,53,21]])/64-0.5
def hx(s): return [int(s[i:i+2],16) for i in (1,3,5)]
def quant(mask,pal,sp,src=S):
    P=np.array([hx(p) for p in pal],float)
    for y,x in zip(*np.nonzero(mask)):
        col=src[y,x]+sp*B8[y%8,x%8]; v[y,x,:3]=P[((P-col)**2).sum(1).argmin()]
k=120/W
def box(x0,y0,x1,y1):
    m=np.zeros((72,120),bool); a=(x0-left)*k; b=(y0-top)*k; cc=(x1-left)*k; d=(y1-top)*k
    m[max(0,int(b)):int(d)+1,max(0,int(a)):int(cc)+1]=True; return m
# dark skin: face, ears and neck, own deep brown ramp
skinpal=['#1E120C','#2C1A12','#3C2418','#4E3020','#603C28','#744A32','#8A5A3E','#A06C4C','#B8845E','#C89A74']
fr,fg,fb=full[...,0],full[...,1],full[...,2]
skinzone=box(330,95,600,470)
sk=alpha&((box(330,95,575,318)&(G>=B))|(skinzone&(G<R*0.8)&(G>B*1.02)))
quant(sk,skinpal,float(sys.argv[1]))
# scar tones pulled towards brown, same lightness (Lore Master 2026-12-21: rosy read as paint)
# scars: thin light pink lines found at full size (white top-hat), pooled to the card grid
th=white_tophat(full.sum(2),size=9)
reg=np.zeros(th.shape,bool); reg[140:465,452:575]=True
reg[180:265,540:600]=False
reg[185:256,503:545]=False   # ear (Lore Master 2026-12-21: plain brown skin, no scar tones)
sm=reg&(th>float(sys.argv[2]))&(fr-fg>15)&(fb>fg*0.68)
cell=np.zeros((72,120))
ys,xs=np.nonzero(sm)
for y,x in zip(ys,xs):
    oy=int((y-top)*k); ox=int((x-left)*k)
    if 0<=oy<72 and 0<=ox<120: cell[oy,ox]+=1
area=(1/k)**2
scar=(cell/area>float(sys.argv[3]))&sk
v[scar,:3]=hx('#936F5D')
strong=(cell/area>float(sys.argv[3])*2.0)&sk
v[strong,:3]=hx('#AF8875')
# crater: sunken round scar on his left temple, pink rim and dark hollow
cx,cy=(482-left)*k,(168-top)*k; rr=float(sys.argv[4])
for y in range(72):
    for x in range(120):
        d=((x+0.5-cx)**2+(y+0.5-cy)**2)**0.5
        if d<rr-0.9: v[y,x,:3]=hx('#3E2219') if d<rr*0.55 else hx('#5A3428')
        elif d<rr+0.4: v[y,x,:3]=hx('#A57E6B')
print('skin',sk.sum(),'scar',scar.sum(),'strong',strong.sum(),'crater r',rr)
Image.fromarray(v).save(D+'/v.png'); xs=np.nonzero((v[...,3]>0).any(0))[0]
F.fade(D+'/v.png',xs.min()==0,xs.max()==119)
vv=Image.open(D+'/v.png').convert('RGBA'); bg=Image.new('RGBA',(120,72),(12,15,23,255)); bg.alpha_composite(vv)
o=Image.new('RGB',(968,580)); o.paste(bg.resize((480,288),Image.NEAREST)); o.paste(bg.crop((40,4,84,30)).resize((480,288),Image.NEAREST),(488,0)); o.paste(Image.open(D+'/src.img').crop(c).resize((480,288)),(0,292)); o.save('/tmp/ansel-prev.png')
