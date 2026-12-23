import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
O=json.load(open('old-pictures.json'))['leader']
def rng(v,k):
    a=v[...,3]>0; l=lab(v[...,:3])[...,0]; f=np.zeros((72,120),bool)
    if R[k]['lm']:
        s=120/R[k]['W']; P=np.array([[(x-R[k]['left'])*s,(y-R[k]['top'])*s] for x,y in R[k]['lm'][:468]],np.float32); q=np.zeros((72,120),np.uint8); cv2.fillConvexPoly(q,cv2.convexHull(P).astype(np.int32),1); f=q.astype(bool)&a
    g=a&~f; r=lambda m:np.ptp(np.percentile(l[m],[5,95])) if m.any() else 1
    return r(f),r(g)
def one_(k):
    o=OPT.get(k,{}); cap=1.12 if o.get('hold') else 1.3; a=rng(dec(O[k]),k); f=g=1.
    for _ in range(3):
        b=rng(draw(k,**{**o,'fgain':f,'ggain':g}),k); f=float(np.clip(f*max(.9,a[0]/b[0]),1,cap)); g=float(np.clip(g*max(.9,a[1]/b[1]),1,1.25))
    return k,round(f,2),round(g,2),[round(float(x),2) for x in (*a,*b)]
if __name__=='__main__':
    with Pool(4) as p: r=p.map(one_,list(O))
    json.dump({k:(f,g) for k,f,g,_ in r},open('gains.json','w')); [print(*x) for x in r]
