import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
ks=sys.argv[2:]; W,H,Z=34,13,9; n=2; o=Image.new('RGB',(n*(3*W*Z+12),-(-len(ks)//n)*(H*Z+6)),(12,15,23)); R=json.load(open('reg.json'))
for i,k in enumerate(ks):
    r=R[k]; cx=np.mean([(q[0]-r['left'])*120/r['W'] for q in [r['lm'][468],r['lm'][473]]]); g=draw(k,**OPT.get(k,{})); 
    f=crop(k); s=f.width/120; ys=[q[1] for q in [r['lm'][468],r['lm'][473]]]; y=int((np.mean(ys)-r['top'])*120/r['W'])-7 if 'top' in r else 18; x=int(cx-W/2)
    X=i%n*(3*W*Z+12); Y=i//n*(H*Z+6)
    o.paste(Image.fromarray(g[...,:3]).crop((x,y,x+W,y+H)).resize((W*Z,H*Z),0),(X+W*Z,Y)); u=draw(k,**{**OPT.get(k,{}),'set':False}); o.paste(Image.fromarray(u[...,:3]).crop((x,y,x+W,y+H)).resize((W*Z,H*Z),0),(X,Y)); o.paste(f.crop((int(x*s),int(y*s),int((x+W)*s),int((y+H)*s))).resize((W*Z,H*Z),3),(X+2*W*Z,Y))
o.save(sys.argv[1])
