import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, fade as F
D='/tmp/p-ushe'
left,top,W=113,98,648.0
c=(left,top,left+round(W),top+round(W*72/120)); C.CROP=c; C.SRC=D+'/cut.png'
tone=dict(shadow=(0.97,0.97,1.04),light=(1.0,1.0,1.0))
im,pal=K.render(n=14,gamma=1.0,sat=1.0,tone=tone); v=np.array(im)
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
# cold grey source for skin: drop the warm cast before matching
grey=S.mean(2,keepdims=True).repeat(3,2)
head=box(330,95,540,330)|box(360,330,500,430)
ropezone=box(225,300,350,490)|box(515,300,640,490)|box(320,300,550,372)
rope=alpha&~head&ropezone&(R-B>float(sys.argv[5]))&(R>G+float(sys.argv[6]))
red=alpha&(R>G*1.45)&(R>90)&~head
skin=alpha&head
quant(skin,['#15161A','#25272C','#363940','#4A4E55','#60656C','#7A8086','#979CA1','#B8BCBF','#D6D9DA','#EBECEC'],float(sys.argv[1]),src=grey)
# scalp: smoothed so the painting's highlights don't break into dots (coordinator 2026-12-21)
from scipy.ndimage import gaussian_filter
scalp=skin&box(300,95,560,int(sys.argv[7]))
gb=np.stack([gaussian_filter(grey[...,0],float(sys.argv[8]))]*3,2)
quant(scalp,['#15161A','#25272C','#363940','#4A4E55','#60656C','#7A8086','#979CA1','#B8BCBF'],float(sys.argv[9]),src=gb)
quant(rope&~red,['#2E241B','#47382A','#62503C','#7E6A52','#9C8769'],12)
quant(red,['#5E1A16','#7A2420','#3E1210'],8)
coat=alpha&~head&~rope&~red
quant(coat,['#1C1E1A','#2A2D27','#3A3E35','#4C5045','#62665A','#7A7E70'],12)
# two all-black eyes under the brow
ey=int(sys.argv[2])
for x0 in (int(sys.argv[3]),int(sys.argv[4])):
    for dx in range(3): v[ey,x0+dx,:3]=hx('#050506')
    v[ey-1,x0+1,:3]=hx('#15161A')
print('skin',skin.sum(),'rope',rope.sum(),'red',red.sum(),'coat',coat.sum())
Image.fromarray(v).save(D+'/v.png'); xs=np.nonzero((v[...,3]>0).any(0))[0]
F.fade(D+'/v.png',xs.min()==0,xs.max()==119)
vv=Image.open(D+'/v.png').convert('RGBA'); bg=Image.new('RGBA',(120,72),(12,15,23,255)); bg.alpha_composite(vv)
o=Image.new('RGB',(968,580)); o.paste(bg.resize((480,288),Image.NEAREST)); o.paste(bg.crop((38,14,82,40)).resize((480,288),Image.NEAREST),(488,0)); o.paste(Image.open(D+'/src.img').crop(c).resize((480,288)),(0,292)); o.save('/tmp/ushe-prev.png')
