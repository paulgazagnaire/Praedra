import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
R=json.load(open('reg.json')); O=json.load(open('old-pictures.json')); bg=dec(O['setting']['Office'])[...,:3]
def comp(v): g=bg.copy(); m=v[...,3]>0; g[m]=v[m][:,:3]; return Image.fromarray(g)
ks=[k for k in R if OPT.get(k,{}).get('set',True) and OPT.get(k,{}).get('eyes',True)]; p=int(sys.argv[2]); ks=ks[p*20:p*20+20]; print(ks)
def f(k): return comp(draw(k,**{**OPT.get(k,{}),'set':False})),comp(draw(k,**OPT.get(k,{})))
with Pool(4) as q: res=q.map(f,ks)
W,H,Z=36,34,6; n=5; o=Image.new('RGB',(n*(2*W*Z+12),-(-len(ks)//n)*(H*Z+8)),(12,15,23))
for i,k in enumerate(ks):
    r=R[k]; e=[r['lm'][468],r['lm'][473]]; x0=int(np.mean([(q[0]-r['left'])*120/r['W'] for q in e])-W/2); y0=max(0,int(np.mean([(q[1]-r['top'])*120/r['W'] for q in e])-16))
    for j,g in enumerate(res[i]): o.paste(g.crop((x0,y0,x0+W,y0+H)).resize((W*Z-2,H*Z),0),(i%n*(2*W*Z+12)+j*W*Z,i//n*(H*Z+8)))
o.save(sys.argv[1])
