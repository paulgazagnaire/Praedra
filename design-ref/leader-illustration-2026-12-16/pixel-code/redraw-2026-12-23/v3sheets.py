import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
R=json.load(open('reg.json')); O=json.load(open('old-pictures.json')); bg=dec(O['setting']['Office'])[...,:3]
def comp(v): g=bg.copy(); m=v[...,3]>0; g[m]=v[m][:,:3]; return Image.fromarray(g)
ks=list(R); W,H,Z=44,52,5; n=5; o=Image.new('RGB',(n*(2*W*Z+14),-(-len(ks)//n)*(H*Z+8)),(12,15,23))
for i,k in enumerate(ks):
    r=R[k]; cx=np.mean([(q[0]-r['left'])*120/r['W'] for q in r['lm']]) if r['lm'] else 58; x0=int(cx-W/2)
    for j,v in enumerate((dec(O['leader'][k]),load(k))): o.paste(comp(v).crop((x0,0,x0+W,H)).resize((W*Z-2,H*Z),0),(i%n*(2*W*Z+14)+j*W*Z,i//n*(H*Z+8)))
o.save('v3faces.png')
