import sys;sys.path.insert(0,'/tmp/all')
from draw import *
O=json.load(open('old-pictures.json'))['leader'];N=json.load(open('/tmp/pr/godot/art/leaders/leader-pictures.json'))['leader']
def st(e,k):
    v=dec(e); a=v[...,3]>0; l=lab(v[...,:3])[...,0]; f=np.zeros((72,120),bool)
    if R[k]['lm']:
        s=120/R[k]['W']; P=np.array([[(x-R[k]['left'])*s,(y-R[k]['top'])*s] for x,y in R[k]['lm'][:468]],np.float32); q=np.zeros((72,120),np.uint8); cv2.fillConvexPoly(q,cv2.convexHull(P).astype(np.int32),1); f=q.astype(bool)&a
    f=f if f.any() else a
    return np.ptp(np.percentile(l[f],[5,95])),np.ptp(np.percentile(l[a],[5,95]))
r=[(k,*st(O[k],k),*st(N[k],k)) for k in N if k!='VessaLisk']
m=np.array([x[1:] for x in r]); print('median face old %.2f new %.2f | whole old %.2f new %.2f'%(np.median(m[:,0]),np.median(m[:,2]),np.median(m[:,1]),np.median(m[:,3])))
print('face flatter than old:',[(x[0],round(x[1],2),round(x[3],2)) for x in r if x[3]<x[1]-.04]); print('whole flatter:',[(x[0],round(x[2],2),round(x[4],2)) for x in r if x[4]<x[2]-.04])
