import numpy as np
from PIL import Image
D='/tmp/p-captain-sunday'; left,top,W=93,86,742
src=Image.open(D+'/src.img').convert('RGB').crop((left,top,left+W,top+round(W*0.6))).resize((120,72),Image.BOX)
S=np.array(src).astype(float)
v=np.array(Image.open(D+'/v.png').convert('RGBA'))
B8=np.array([[0,32,8,40,2,34,10,42],[48,16,56,24,50,18,58,26],[12,44,4,36,14,46,6,38],[60,28,52,20,62,30,54,22],[3,35,11,43,1,33,9,41],[51,19,59,27,49,17,57,25],[15,47,7,39,13,45,5,37],[63,31,55,23,61,29,53,21]])/64-0.5
def quant(mask,pal,spread):
    pal=np.array(pal,float); out=0
    for y,x in zip(*np.nonzero(mask)):
        c=S[y,x]+spread*B8[y%8,x%8]
        i=((pal-c)**2).sum(1).argmin(); v[y,x,:3]=pal[i]
def s2o(x0,y0,x1,y1):
    s=120/W; return int((x0-left)*s),int((y0-top)*s),int((x1-left)*s)+1,int((y1-top)*s)+1
R,G,Bc=S[...,0],S[...,1],S[...,2]
alpha=v[...,3]>0
# skin: head box + hand box, brownish dark
skin=np.zeros((72,120),bool)
for b in [s2o(350,90,560,340),s2o(60,430,230,560)]:
    skin[max(0,b[1]):b[3],max(0,b[0]):b[2]]=True
brown=(R>G)&(G>=Bc-5)&(R+G+Bc<420)&(R-Bc>25)
skinm=skin&brown&alpha
SK=[[0x1E,0x0C,0x07],[0x31,0x15,0x0C],[0x3F,0x1F,0x13],[0x4D,0x29,0x1A],[0x60,0x36,0x22],[0x74,0x43,0x2B],[0x85,0x52,0x37],[0x95,0x60,0x42],[0xAE,0x80,0x64],[0x9E,0x1A,0x17]]
quant(skinm,SK,14)
sm=skinm&(R>G*2.3)&(R>90)&(Bc<G*1.1)
v[sm,:3]=[0x9E,0x1A,0x17]; print('smear',sm.sum())
# blade: saw boxes, low saturation or red
blade=np.zeros((72,120),bool)
for b in [s2o(165,280,370,510),s2o(550,150,608,255)]:
    blade[max(0,b[1]):b[3],max(0,b[0]):b[2]]=True
mx=S.max(2); mn=S.min(2)
grey=(mx-mn<45)&(mx>70); red=(R>G*1.6)&(R>90)
bm=blade&(grey|red)&alpha&~skinm
ST=[[0xDD,0xE2,0xE8],[0xB0,0xB7,0xC0],[0x84,0x8C,0x96],[0x55,0x5C,0x66],[0x9E,0x1A,0x17],[0x6A,0x14,0x10]]
quant(bm,ST,18)
print('skin px',skinm.sum(),'blade px',bm.sum())
Image.fromarray(v).save(D+'/v2.png')
bg=Image.new('RGBA',(120,72),(12,15,23,255)); bg.alpha_composite(Image.fromarray(v))
o=Image.new('RGB',(480,580)); o.paste(bg.resize((480,288),Image.NEAREST),(0,0)); o.paste(Image.open(D+'/src.img').crop((left,top,left+W,top+445)).resize((480,288)),(0,292)); o.save('/tmp/sun-prev.png')
print('colours',len({tuple(p) for p in v.reshape(-1,4) if p[3]>0}))
