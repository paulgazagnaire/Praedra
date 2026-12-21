import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, crop as CR, fade as F
D='/tmp/p-wick'
cx,top,W=440.0,86,759.0
left=round(cx-58*W/120); c=(left,top,left+round(W),top+round(W*72/120)); C.CROP=c; C.SRC=D+'/cut.png'
tone=dict(shadow=(0.97,0.97,1.04),light=(1.02,1.0,0.97))
im,pal=K.render(n=14,gamma=1.0,sat=1.05,tone=tone); v=np.array(im)
S=np.array(Image.open(D+'/src.img').convert('RGB').crop(c).resize((120,72),Image.BOX)).astype(float)
R,G,B=S[...,0],S[...,1],S[...,2]; L=S.sum(2); alpha=v[...,3]>0
B8=np.array([[0,32,8,40,2,34,10,42],[48,16,56,24,50,18,58,26],[12,44,4,36,14,46,6,38],[60,28,52,20,62,30,54,22],[3,35,11,43,1,33,9,41],[51,19,59,27,49,17,57,25],[15,47,7,39,13,45,5,37],[63,31,55,23,61,29,53,21]])/64-0.5
def hx(s): return [int(s[i:i+2],16) for i in (1,3,5)]
def quant(mask,pal,sp,src=S):
    P=np.array([hx(p) for p in pal],float)
    for y,x in zip(*np.nonzero(mask)):
        col=src[y,x]+sp*B8[y%8,x%8]; v[y,x,:3]=P[((P-col)**2).sum(1).argmin()]
k=120/W
def o(x,y): return (x-left)*k,(y-top)*k
def box(x0,y0,x1,y1):
    m=np.zeros((72,120),bool); a,b=o(x0,y0); cc,d=o(x1,y1); m[max(0,int(b)):int(d)+1,max(0,int(a)):int(cc)+1]=True; return m
# suit: clean tan quilting, dark only where the painting is scorched
suit=alpha&box(0,300,2000,2000)&(L>float(sys.argv[5]))&(R-B<75)
quant(suit,['#C9B48E','#B09A74','#968060','#7A6650','#DCC9A2','#5E4E3E'],10)
# burn: pinkish-red scar tissue around the patch, a touch redder than skin
burn=box(430,165,520,330)&alpha&(R-G>float(sys.argv[1]))&(L>250)
quant(burn,['#B5655A','#C87B6C','#9A4C43','#DE9A86','#7A3B34'],14)
# hair: dark warm grey-brown, never as black as the patch
hair=alpha&(L<170)&~box(418,208,505,282)&box(300,90,600,330)
quant(hair,['#2B2421','#3A302B','#4D413A','#1E1A18'],10)
# patch: solid black, darkest shape on the face, one faint sheen
patch=box(420,212,500,278)&alpha&(L<float(sys.argv[2]))
quant(patch,['#060607','#121215','#24242A'],8)
print('burn',burn.sum(),'hair',hair.sum(),'patch',patch.sum())
Image.fromarray(v).save(D+'/v0.png')
from scipy.ndimage import binary_fill_holes, binary_opening
pm=box(420,212,500,278)&(L<float(sys.argv[3])); pm=binary_fill_holes(pm)
quant(pm,['#060607','#101013','#1C1C21'],6,src=S*0.35)
# one faint sheen pixel row where the painting has its highlight cut
sh=pm&(L>float(sys.argv[4])); v[sh,:3]=hx('#2C2C33')
def line(x0,y0,x1,y1,col):
    n=int(max(abs(x1-x0),abs(y1-y0)))+1
    for t in np.linspace(0,1,n):
        x=int(round(x0+(x1-x0)*t)); y=int(round(y0+(y1-y0)*t))
        if not pm[y,x]: v[y,x,:3]=hx(col); v[y,x,3]=255
a=o(355,203); b=o(425,226); line(a[0],a[1],b[0],b[1],'#141416')
a=o(497,232); b=o(532,236); line(a[0],a[1],b[0],b[1],'#141416')
# her one eye: hand-set so it stays readable with a clear light (Lore Master)
EYE=[(47,23,'#3A2418'),(48,23,'#2A1A12'),(49,23,'#2A1A12'),(50,23,'#3A2418'),
     (47,24,'#BFA894'),(48,24,'#5A3522'),(49,24,'#F2E8DC'),(50,24,'#A88C78'),
     (48,25,'#3A2216'),(49,25,'#4A2C1C')]
for x,y,h in EYE: v[y,x,:3]=hx(h)
print('patch',pm.sum(),'sheen',sh.sum())
Image.fromarray(v).save(D+'/v.png'); xs=np.nonzero((v[...,3]>0).any(0))[0]
F.fade(D+'/v.png',xs.min()==0,xs.max()==119)
