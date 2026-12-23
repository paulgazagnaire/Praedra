import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
import json; from dec import dec
OJ=json.load(open('old-pictures.json')); OLD=lambda k:dec(OJ['leader'][k])
from functools import partial
# eyes and face, 8 px per pixel: now | painting, 4 leaders a row
ks=list(R) if sys.argv[2]=='all' else sys.argv[2:]; pg=int(sys.argv[3]) if sys.argv[2]=='all' else None
if pg is not None: ks=ks[pg*16:pg*16+16]
W,H,Z=32,30,7; C=4; o=Image.new('RGB',(C*(2*W*Z+10),-(-len(ks)//C)*(H*Z+4)),(40,40,44))
with Pool(4) as p: res=p.map(partial(one,force=True),ks)
for i,(k,v,_) in enumerate(res):
    np.save(f'w-{k}.npy',v); r=R[k]; s=120/r['W']; q=np.array([[(r['lm'][q][0]-r['left'])*s,(r['lm'][q][1]-r['top'])*s] for q in (468,473)]).mean(0) if r['lm'] else np.array([58,22]); x0=int(q[0]-W/2); y0=max(0,int(q[1]-11)); X,Y=i%C*(2*W*Z+10),i//C*(H*Z+4)
    b=Image.composite(flat(v),Image.new('RGB',(120,72),(92,92,90)),Image.fromarray(v[...,3])); o.paste(b.crop((x0,y0,x0+W,y0+H)).resize((W*Z,H*Z),0),(X,Y)); o.paste(crop(k).resize((120*Z,72*Z),3).crop((x0*Z,y0*Z,(x0+W)*Z,(y0+H)*Z)),(X+W*Z,Y))
o.save(sys.argv[1]); print(ks)
