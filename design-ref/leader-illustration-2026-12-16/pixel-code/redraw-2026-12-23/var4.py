import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
from dec import dec
ks=sys.argv[3:]; V=eval(sys.argv[2]); O=json.load(open('old-pictures.json'))['leader']; bg=dec(json.load(open('old-pictures.json'))['setting']['Office'])[...,:3]
def comp(v): g=bg.copy(); m=v[...,3]>0; g[m]=v[m][:,:3]; return Image.fromarray(g)
W,H,Z=44,54,5; n=len(V)+2; o=Image.new('RGB',(3*(n*W*Z+12),-(-len(ks)//3)*(H*Z+4)),(12,15,23))
def f(a): k,q=a; return comp(draw(k,**{**OPT.get(k,{}),**q}))
with Pool(4) as p: res=p.map(f,[(k,q) for k in ks for q in V])
for i,k in enumerate(ks):
    r=R[k]; cx=np.mean([(q[0]-r['left'])*120/r['W'] for q in r['lm']]) if r['lm'] else 58; x0=int(cx-W/2)
    c=[comp(dec(O[k]))]+res[i*len(V):(i+1)*len(V)]+[crop(k).resize((120,72),Image.BOX)]
    for j,g in enumerate(c): o.paste(g.crop((x0,0,x0+W,H)).resize((W*Z-2,H*Z),0),(i%3*(n*W*Z+12)+j*W*Z,i//3*(H*Z+4)))
o.save(sys.argv[1])
