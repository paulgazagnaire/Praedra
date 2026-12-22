"""Vessa Lisk v3 (Paul 2026-12-22: "wtf is wrong with her eyes"). Face, hair and neck redone from the painting's own
colours; eyes on the painting's exact spots. Gloves, jacket and outline stay as in v2 (read from the game data)."""
import sys; sys.path.insert(0,'/tmp')
from dec import *
from PIL import ImageFilter
A='/mnt/project-files/praedra/art/portraits/painted-2026-12-17/vessa-lisk-portrait.jpg'
CROP=(88,82,799,509)
def hx(s): return [int(s[i:i+2],16) for i in (1,3,5)]
v=load(sys.argv[1] if len(sys.argv)>1 else 'VessaLisk')
im=Image.open(A).convert('RGB').crop(CROP).resize((120,72),Image.LANCZOS)
S=np.array(im.filter(ImageFilter.UnsharpMask(0.8,70,0))).astype(float)
S=np.clip((S-128)*1.10+134,0,255)                     # a touch more contrast, like the other cards
S=S.mean(2,keepdims=True)*0.12+S*0.88
raw=np.array(im).astype(int); R,G,B=raw[...,0],raw[...,1],raw[...,2]
al=v[...,3]>0; yy,xx=np.mgrid[0:72,0:120]
old=v[...,:3].astype(int); blood=(old[...,0]>old[...,1]*2.6)
head=al&(yy<=43)&(xx>=38)&(xx<=79)&~((yy>=42)&((xx<=47)|(xx>=68)))
neck=al&(yy>43)&(xx>=46)&(xx<=70)&(G-B>18)&(~blood)
m=head|neck
# jacket from the painting too: v2's lapels had gone cream
jk=al&(yy>41)&(xx>=35)&(xx<=80)&~neck&~head&~blood
J=raw.astype(float)*[1.02,0.985,0.985]+2; J=np.clip((J-190)*1.1+190,0,255)   # keep it blush, not beige
px=J[jk].astype(np.uint8); q=Image.fromarray(px[None]).quantize(9,method=Image.MEDIANCUT,kmeans=8,dither=0)
PJ=np.array(q.getpalette()[:27]).reshape(-1,3).astype(float)
for y,x in zip(*np.nonzero(jk)): v[y,x,:3]=PJ[((PJ-J[y,x])**2).sum(1).argmin()]
px=S[m].astype(np.uint8)
N=19
q=Image.fromarray(px[None]).quantize(N,method=Image.MEDIANCUT,kmeans=8,dither=0)
P=np.array(q.getpalette()[:N*3]).reshape(-1,3).astype(float)
B4=np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])/16-0.47
for y,x in zip(*np.nonzero(m)):
    c=S[y,x]+3*B4[y%4,x%4]; v[y,x,:3]=P[((P-c)**2).sum(1).argmin()]
BROWN='7A5240 5A3A28 38241C 9A7058 1E1410'.split()
def row(y,x0,cs):
    for i,h in enumerate(cs.split()):
        c=np.array(hx('#'+h),float)
        if h in BROWN: c=P[((P-c)**2).sum(1).argmin()]     # lids, brows and shadows use the face's own browns
        v[y,x0+i,:3]=c
# brows
row(23,49,'5A3A28 5A3A28 5A3A28 5A3A28 7A5240')
row(23,61,'5A3A28 38241C 38241C 38241C 5A3A28')
# eyes: iris centres at x 51.5 and 64.3 in the painting; lash line, grey-green iris, dark pupil, muted whites
row(25,49,'7A5240 38241C 38241C 38241C 5A3A28 7A5240')
row(26,48,'7A5240 38241C B8AC9C 6B7F78 14100E 6B7F78 B8AC9C 7A5240')
row(27,49,'9A7058 B8AC9C 6B7F78 4C5C56 6B7F78 9A7058')
row(25,62,'5A3A28 38241C 1E1410 1E1410 38241C 5A3A28')
row(26,61,'5A3A28 A89C8E 5E716B 14100E 5E716B A89C8E 38241C')
row(27,62,'7A5240 5E716B 4C5C56 5E716B 7A5240 38241C')
# lips: muted rose, dark line between
row(39,56,'A8605A A8605A A8605A A8605A 8A443E 7A3830')
row(40,55,'7A3830 5E2622 5E2622 5E2622 5E2622 5E2622 5E2622 5E2622')
row(41,56,'B87068 C88078 C88078 B87068 A8605A')
# blood drops on her cheek, at the painting's spots
for y,x,h in [(35,67,'#6A0E0C'),(34,67,'#8E1512'),(36,67,'#8E1512'),(33,68,'#8E1512'),(32,69,'#6A0E0C'),(36,65,'#8E1512'),(38,66,'#6A0E0C'),(34,64,'#8E1512'),(43,65,'#8E1512')]:
    v[y,x,:3]=hx(h)
# gloves keep v2's colours, down to 10
gl=al&(yy>41)&~jk&~neck&~head
c,n=np.unique(v[gl][:,:3],axis=0,return_counts=True); keep=c[np.argsort(-n)[:10]].astype(int)
for y,x in zip(*np.nonzero(gl)): v[y,x,:3]=keep[((keep-v[y,x,:3].astype(int))**2).sum(1).argmin()]
print('colours',len(np.unique(v[al][:,:3],axis=0)))
Image.fromarray(v).save('/tmp/vv/v.png')
o=Image.new('RGB',(1500,900),(12,15,23))
for i,q in enumerate([flat(load('VessaLisk')),flat(v),Image.open(A).convert('RGB').crop(CROP).resize((120,72),Image.BOX)]): o.paste(q.crop((38,2,79,51)).resize((492,588),0),(i*500,0))
o.paste(flat(load('VessaLisk')).resize((480,288),0),(0,600)); o.paste(flat(v).resize((480,288),0),(500,600)); o.paste(flat(v),(1050,620)); o.paste(flat(v).resize((240,144),0),(1200,620))
o.save('/tmp/vv/prev.png'); print(m.sum(),neck.sum(),len({tuple(c) for c in v[al][:,:3]}))

z=Image.new('RGB',(1400,760)); z.paste(flat(v).crop((44,20,72,45)).resize((840,750),0),(0,0)); z.paste(Image.open(A).convert('RGB').crop(CROP).resize((480,288)),(860,0)); z.paste(flat(v).resize((480,288),0),(860,300)); z.save('/tmp/vv/z.png')
