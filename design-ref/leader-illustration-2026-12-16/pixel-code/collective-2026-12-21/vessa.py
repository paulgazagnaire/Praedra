import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, fade as F
D='/tmp/p-vessa-lisk'
cx,top,W=432.0,int(sys.argv[1]),float(sys.argv[2])
left=round(cx-58*W/120); c=(left,top,left+round(W),top+round(W*72/120)); C.CROP=c; C.SRC=D+'/cut.png'
tone=dict(shadow=(0.97,0.97,1.04),light=(1.02,1.0,0.97))
im,pal=K.render(n=14,gamma=1.0,sat=1.0,tone=tone); v=np.array(im)
S=np.array(Image.open(D+'/src.img').convert('RGB').crop(c).resize((120,72),Image.BOX)).astype(float)
R,G,B=S[...,0],S[...,1],S[...,2]; L=S.sum(2); alpha=v[...,3]>0
B8=np.array([[0,32,8,40,2,34,10,42],[48,16,56,24,50,18,58,26],[12,44,4,36,14,46,6,38],[60,28,52,20,62,30,54,22],[3,35,11,43,1,33,9,41],[51,19,59,27,49,17,57,25],[15,47,7,39,13,45,5,37],[63,31,55,23,61,29,53,21]])/64-0.5
def hx(s): return [int(s[i:i+2],16) for i in (1,3,5)]
def quant(mask,pal,sp):
    P=np.array([hx(p) for p in pal],float)
    for y,x in zip(*np.nonzero(mask)):
        col=S[y,x]+sp*B8[y%8,x%8]; v[y,x,:3]=P[((P-col)**2).sum(1).argmin()]
k=120/W
def box(x0,y0,x1,y1):
    m=np.zeros((72,120),bool); a=(x0-left)*k; b=(y0-top)*k; cc=(x1-left)*k; d=(y1-top)*k
    m[max(0,int(b)):int(d)+1,max(0,int(a)):int(cc)+1]=True; return m
red=(R>G*1.7)&(R>B*1.6)
gloves=box(165,300,300,600)|box(565,300,700,600)
drops=box(470,262,510,320)|box(470,400,545,470)
blood=alpha&red&(gloves|drops)
area=box(320,90,550,520)
body=alpha&~blood&(L>=230)
face=box(330,90,540,int(sys.argv[8]))
skin=body&area&(G-B>20)&(G>R*0.76)&~face
fs=face&alpha&~blood
quant(fs,['#FBEBDD','#F2DCCB','#E6C6B2','#D2AE98','#B9917C','#9C7766','#7E5F52','#5E4234','#3E2A20','#2A1C16','#C99A8C'],float(sys.argv[6]))
quant(skin,['#F2DCCB','#E6C6B2','#D2AE98','#B9917C','#FBEBDD','#9C7766','#7E5F52'],14)
pink=body&~skin&~face&(G<R*0.9)
quant(pink,['#F0CFCB','#E2B8B4','#D3A29E','#C28C88','#FADCD8','#A97470','#8C5E5B'],14)
neck=box(360,int(sys.argv[8])+4,520,470)
necktop=box(360,int(sys.argv[8])+4,520,int(sys.argv[8])+40)
quant(neck&~necktop&alpha&~blood,['#FBEBDD','#F2DCCB','#E6C6B2','#D2AE98','#B9917C','#E2B8B4','#D3A29E','#C28C88'],12)
quant(necktop&alpha&~blood,['#F2DCCB','#E6C6B2','#D2AE98','#B9917C','#9C7766','#7E5F52','#5E4234'],12)
shade=alpha&~blood&(L<230)&~face&~neck
quant(shade,['#8C5E5B','#A97470','#C28C88','#6E4846'],10)
# no stray red outside the blood
vv=v[...,:3].astype(int); stray=alpha&~blood&(vv[...,0]>vv[...,1]*1.6)&(vv[...,0]>110)
quant(stray&area,['#D2AE98','#B9917C','#9C7766','#7E5F52','#5A3E30'],10)
quant(stray&~area,['#C28C88','#A97470','#8C5E5B'],10)
quant(blood,['#8E1512','#6A0E0C','#A31B16','#4A0807'],12)
# eyes: pale and cold
eyes=np.zeros((72,120),bool)&(box(372,232,408,250)|box(450,232,488,250))&(L>float(sys.argv[3]))&~skin
quant(eyes,['#C9D2CC','#A9B5AE','#E2E6E0'],8)
vv=v[...,:3].astype(int); dr=alpha&~blood&face&(vv[...,0]>vv[...,1]*1.6)
quant(dr,['#9C7766','#B9917C','#D2AE98','#7E5F52','#5A3E30'],8)
# eyes hand-set, pale and cold (row 27), dark lid above
for x0 in (int(sys.argv[4]),int(sys.argv[5])):
    for i,h in enumerate(['#6B4C3E','#4A3428','#4A3428','#4A3428','#6B4C3E']): v[26,x0+i,:3]=hx(h)
    for i,h in enumerate(['#D9DDD6','#9AA8A2','#5E6E6A','#C9D2CC','#E2E6E0']): v[27,x0+i,:3]=hx(h)
# small closed smile: lip line with the corners lifted
my=int(sys.argv[7])
for x in range(56,62): v[my,x,:3]=hx('#7A4A44')
for x in range(57,61): v[my-1,x,:3]=hx('#B98278')
for x in (55,62): v[my-1,x,:3]=hx('#7A4A44')
for x in range(57,61): v[my+1,x,:3]=hx('#C99A8C')
print('dr',dr.sum(),'stray',stray.sum(),'skin',skin.sum(),'pink',pink.sum(),'blood',blood.sum(),'eyes',eyes.sum(), 'crop',c)
Image.fromarray(v).save(D+'/v.png'); xs=np.nonzero((v[...,3]>0).any(0))[0]
F.fade(D+'/v.png',xs.min()==0,xs.max()==119)
vv=Image.open(D+'/v.png').convert('RGBA'); bg=Image.new('RGBA',(120,72),(12,15,23,255)); bg.alpha_composite(vv)
o=Image.new('RGB',(968,580)); o.paste(bg.resize((480,288),Image.NEAREST)); o.paste(bg.crop((40,8,80,32)).resize((480,288),Image.NEAREST),(488,0)); o.paste(Image.open(D+'/src.img').crop(c).resize((480,288)),(0,292)); o.save('/tmp/vessa-prev.png')
