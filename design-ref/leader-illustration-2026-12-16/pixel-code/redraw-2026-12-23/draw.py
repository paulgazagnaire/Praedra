"""Leader portraits v3 (Paul 2026-12-23: every leader at Vessa Lisk v3's level).
Painting -> 120x72 card in the painting's own colours; eyes drawn by hand rules on the painting's measured spots.
draw(key, **opts) -> 72x120x4 uint8.  Per-leader options live in leaders.py."""
import sys,json,re,os
sys.path[:0]=['/tmp','/tmp/all']
import numpy as np, cv2
from PIL import Image
from scipy import ndimage as nd
from dec import dec,load,flat
R=json.load(open('/tmp/all/reg.json'))
B4=(np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])+.5)/16-.5
def hx(s): s=s.lstrip('#'); return np.array([int(s[i:i+2],16) for i in (0,2,4)],float)
# --- OKLab
M1=np.array([[.4122214708,.5363325363,.0514459929],[.2119034982,.6806995451,.1073969566],[.0883024619,.2817188376,.6299787005]])
M2=np.array([[.2104542553,.7936177850,-.0040720468],[1.9779984951,-2.4285922050,.4505937099],[.0259040371,.7827717662,-.8086757660]])
def lab(c):
    c=np.asarray(c,float)/255; l=np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4); return np.cbrt(np.maximum(l@M1.T,0))@M2.T
def rgb(L):
    l=np.clip((L@np.linalg.inv(M2).T)**3@np.linalg.inv(M1).T,0,1); return np.clip(np.where(l<=.0031308,l*12.92,1.055*l**(1/2.4)-.055),0,1)*255
def kmeans(X,w,k,seed=1):
    rs=np.random.RandomState(seed); C=[X[(w*np.linalg.norm(X-np.average(X,axis=0,weights=w),axis=1)).argmin()]]
    d=((X-C[0])**2).sum(1)
    for _ in range(k-1):
        C.append(X[(d*w).argmax()] if _%2 else X[rs.choice(len(X),p=d*w/(d*w).sum())]); d=np.minimum(d,((X-C[-1])**2).sum(1))
    C=np.array(C)
    for _ in range(25):
        a=((X[:,None]-C[None])**2).sum(2).argmin(1)
        for i in range(k):
            m=a==i
            if m.any(): C[i]=np.average(X[m],axis=0,weights=w[m])
    return C
IR=(468,473)                      # iris centres; subject's right eye (viewer's left) first
EYE=dict(l=dict(o=33,i=133,up=[160,159,158],lo=[144,145,153],ring=[469,470,471,472],c=468),
         r=dict(o=263,i=362,up=[385,386,387],lo=[380,374,373],ring=[474,475,476,477],c=473))
def source(k,o):
    r=R[k]; W=r['W']; l,t=r['left']+o.get('dx',0)*W/120,r['top']+o.get('dy',0)*W/120; s=120/W
    im=np.array(Image.open(r['f']).convert('RGB')).astype(np.float32)
    mp=f'/tmp/all/m-{k}.png'
    a=np.array(Image.open(mp)).astype(np.float32)/255 if os.path.exists(mp) else None
    M=np.array([[s,0,-l*s],[0,s,-t*s]])
    return im,a,l,t,s
def warp(x,l,t,s,sc=4,fill=0):
    """area-true resample to (72*sc,120*sc)"""
    M=np.float32([[1/(s*sc),0,l+.5/(s*sc)-.5],[0,1/(s*sc),t+.5/(s*sc)-.5]])
    return cv2.warpAffine(x,M,(120*sc,72*sc),flags=cv2.INTER_CUBIC|cv2.WARP_INVERSE_MAP,borderMode=cv2.BORDER_CONSTANT,borderValue=fill if isinstance(fill,tuple) else (fill,)*4)
def down(x,sc=4):
    return cv2.resize(x,(120,72),interpolation=cv2.INTER_AREA)
def draw(k,dbg=False,**o):
    im,a,l,t,s=source(k,o); old=load(k)
    pix=lambda i:((R[k]['lm'][i][0]-l)*s,(R[k]['lm'][i][1]-t)*s)
    hi=warp(im,l,t,s)
    if a is None: ah=cv2.resize((old[...,3]>0).astype(np.float32),(480,288),interpolation=cv2.INTER_NEAREST)
    else: ah=np.clip(warp(a,l,t,s),0,1)
    for b in o.get('add',[]): ah[b[1]*4:b[3]*4,b[0]*4:b[2]*4]=np.maximum(ah[b[1]*4:b[3]*4,b[0]*4:b[2]*4],cv2.resize((old[b[1]:b[3],b[0]:b[2],3]>0).astype(np.float32),None,fx=4,fy=4,interpolation=cv2.INTER_NEAREST))
    core=(ah>.6).astype(np.float32)+1e-4
    # figure-only colours: no backdrop bleeding into the outline
    C=down(hi*core[...,None])/down(core)[...,None]
    cov=down(ah); A=cov>=o.get('cut',.5)
    lab_,n=nd.label(A); sz=nd.sum(A,lab_,range(1,n+1)); A=np.isin(lab_,[i+1 for i,z in enumerate(sz) if z>=14])
    holes,n=nd.label(~A)
    for i in range(1,n+1):
        if (holes==i).sum()<=2: A|=holes==i
    # sharpen inside the figure only
    f=np.where(A[...,None],C,0); w=A.astype(np.float32)[...,None]
    def blur(sg): return cv2.GaussianBlur(f,(0,0),sg)/np.maximum(cv2.GaussianBlur(w,(0,0),sg)[...,None] if w.ndim==2 else cv2.GaussianBlur(w,(0,0),sg).reshape(72,120,1),1e-3)
    S=C+o.get('sharp',.75)*(C-blur(.8))
    L=lab(np.clip(S,0,255))
    # tone: open the shadows so black cloth reads on a dark card, keep the lights
    face=np.zeros((72,120),bool); hd=None
    if R[k]['lm']:
        P=np.array([pix(i) for i in range(468)]); x0,y0=P.min(0); x1,y1=P.max(0); hd=(x0,y0,x1,y1)
        poly=cv2.convexHull(P.astype(np.float32)).astype(np.int32); q=np.zeros((72,120),np.uint8); cv2.fillConvexPoly(q,poly,1); face=q.astype(bool)&A
    l0=L[...,0]; fl=np.median(l0[face]) if face.any() else .6
    g=o.get('gamma', 1.0 if fl>.5 else .92)
    lift=o.get('lift',.2)
    l1=np.clip(l0,0,1)**g; l1=(l1**4+lift**4)**.25   # soft floor
    fm=cv2.GaussianBlur(face.astype(np.float32),(0,0),1.2)
    ll=np.clip(l0,0,1)**g; fc=o.get('fcon',1.12); piv=np.median(ll[face]) if face.any() else .6
    lf=np.clip(piv+(ll-piv)*fc+o.get('fup',.03),.12,.97)
    L[...,0]=l1*(1-fm)+lf*fm
    L[...,1:]*=o.get('sat',1.06)
    for bx0,by0,bx1,by1,sc_,da,db in o.get('tint',[]):    # recolour a box (skin that the painting's light turned warm)
        q=np.zeros((72,120),np.float32); q[by0:by1,bx0:bx1]=1; q=q*A if o.get('hard') else cv2.GaussianBlur(q,(0,0),.8)*np.clip((l0-o.get('tmin',0))/.1,0,1)
        L[...,1]=L[...,1]*(1-q+q*sc_)+q*da; L[...,2]=L[...,2]*(1-q+q*sc_)+q*db
    # palette: the face gets a third of it
    CW=[1,2.0,2.0]; dith=o.get('dith',.02)*B4[np.arange(72)[:,None]%4,np.arange(120)[None]%4]
    fz=cv2.dilate(face.astype(np.uint8),np.ones((3,3))).astype(bool)&A
    if hd is not None and fz.sum()>60:                    # forehead, scalp, ears and neck in skin tones use the face's palette too
        x0,y0,x1,y1=hd; h_=y1-y0; yy,xx=np.mgrid[0:72,0:120]; md=np.median(L[fz][:,1:],axis=0)
        near=np.hypot(L[...,1]-md[0],L[...,2]-md[1])<.034
        fz|=A&near&(L[...,0]>.3)&(xx>x0-4)&(xx<x1+5)&(yy>y0-h_*.5)&(yy<y1+5)
        fz=(nd.median_filter(fz.astype(np.uint8),3)>0)&A
    parts=[(A&~fz,o.get('n',22)),(fz,o.get('nf',20))] if fz.sum()>60 else [(A,38)]
    v=np.zeros((72,120,4),np.uint8); Cn=[]
    for m,kn in parts:
        X=L[m]*CW; c=kmeans(X,np.ones(len(X)),kn); D=X.copy(); D[:,0]+=dith[m]*(1 if m is not fz else .6)
        v[m,:3]=np.round(rgb(c/CW))[((D[:,None]-c[None])**2).sum(2).argmin(1)]; Cn.append(c)
    Cn=Cn[-1]; palr=np.round(rgb(Cn/CW)); v[...,3]=np.where(A,255,0)      # Cn/palr: the face's own colours, used by eyes and mouth
    info=dict(im=im,l=l,t=t,s=s,snapP=Cn,pix=pix,pal=palr,A=A,L=L,hi=hi,face=face,hd=hd)
    if R[k]['lm'] and o.get('eyes',True):
        for side in ('l','r'):
            if side in o.get('noeye',''): continue
            eye(v,info,side,o)
    if R[k]['lm'] and o.get('mouth',True): mouth(v,info,o)
    if o.get('post'): o['post'](v,info)
    for x0,y0,x1,y1 in o.get('patch',[]):                # a scrap of a prop cut by the bottom edge: cover it with the cloth above
        v[y0:y1,x0:x1]=v[y0-(y1-y0):y0,x0:x1][::-1]
    for y,x,c in o.get('px',[]):
        for i,h in enumerate(c.split()):
            if h!='.': v[y,x+i,:3]=hx(h); v[y,x+i,3]=255
    v[v[...,3]==0]=0
    return (v,info) if dbg else v
def snap(info,c):
    q=lab(c)*[1,2.0,2.0]; return info['pal'][((info['snapP']-q)**2).sum(1).argmin()]
def raw(info,x,y,r):
    im,s=info['im'],info['s']; X,Y,q=x/s+info['l'],y/s+info['t'],max(1,r/s)
    return np.median(im[int(max(0,Y-q)):int(Y+q)+1,int(max(0,X-q)):int(X+q)+1].reshape(-1,3),axis=0)
def samp(info,x,y,r=.35):
    hi=info['hi']; x0,x1=int(max(0,(x-r)*4)),int((x+r)*4)+1; y0,y1=int(max(0,(y-r)*4)),int((y+r)*4)+1
    return np.median(hi[y0:y1,x0:x1].reshape(-1,3),axis=0)
def tone(c,l=None,s=1.0,mix=None):
    q=lab(c).copy()
    if l is not None: q[0]=l
    q[1:]*=s; return np.round(rgb(q))
def eye(v,info,side,o):
    e=EYE[side]; p=info['pix']; oc=np.array(p(e['o'])); ic=np.array(p(e['i'])); c=np.array(p(e['c']))
    up=np.mean([p(i)[1] for i in e['up']]); lo=np.mean([p(i)[1] for i in e['lo']]); op=lo-up
    rad=np.mean([np.hypot(*(np.array(p(i))-c)) for i in e['ring']])
    xs,xe=sorted((oc[0],ic[0])); w=xe-xs
    ov=o.get('eye'+side,{}); up+=ov.get('dy',0); c=c+[ov.get('dx',0),ov.get('dy',0)]; op=ov.get('op',op)
    # colours from the painting
    iris=np.median([raw(info,c[0]+dx*rad,c[1]+dy*rad,.12) for dx,dy in ((-.62,.1),(.62,.1),(-.4,.45),(.4,.45),(0,.6))],axis=0)
    li=lab(iris)[0]; fl=np.median(info['L'][...,0][info['face']])
    cool=lab(iris)[2]<.022; ir=hx(ov['iris']) if 'iris' in ov else tone(iris,np.clip(li+(.09 if cool else .03),.46 if cool else .33,.62),2.0 if cool else 1.35)
    lash=tone(samp(info,c[0],up-.1,.4),max(.16,min(.24,fl-.3)),.8)
    skin=samp(info,c[0],lo+1.6,.5)
    def sclera():
        q=[raw(info,(c[0]+sx*rad*1.05+ex)/2 if abs(ex-c[0])>rad*1.3 else c[0]+sx*rad*1.1,c[1]+.1*rad,.15) for sx,ex in ((-1,xs),(1,xe))]
        q=max(q,key=lambda z:lab(z)[0]); return tone(q,np.clip(lab(q)[0]+.06,fl-.02,min(.84,fl+.12)),.55)
    wh=hx(ov['white']) if 'white' in ov else sclera()
    pu=np.array([18,15,15.])
    row=int(round(up+op*.42-.5)) if op<1.35 else int(round(up+.15-max(0,2-op)*.25)) # first open row
    rows=ov.get('rows',1 if op<1.35 else 2)
    cx=c[0]-.5; x0=int(np.floor(xs+.35)); x1=int(np.ceil(xe-.35))-1
    lab_l=lab(lash)[0]
    dia=2*rad
    put=lambda y,x,col:(0<=y<72 and 0<=x<120 and v[y,x,3]) and v[y,x].__setitem__(slice(0,3),col)
    # lash line above
    for x in range(x0,x1+1):
        end=x in (x0,x1); cur=v[row-1,x,:3].astype(float)
        put(row-1,x,snap(info,cur*.45+lash*.55) if end else lash)
    if 'fill' in ov:                                      # eyes with no iris: black (Ilmar) or pale (Kiru)
        a,b=[hx(z) for z in ov['fill']]; n0,n1=(x0+(side=='l'),x1-(side=='r')) if not ov.get('narrow') else (int(round(cx))-1,int(round(cx))+1)
        for x in range(n0,n1+1):
            put(row,x,a if not ov.get('narrow') or x==int(round(cx)) else np.round(a*.62+b*.38))
            if rows==2 and n0<x<n1 or (rows==2 and ov.get('full')): put(row+1,x,b)
        info.setdefault('eyes',{})[side]=dict(w=round(float(w),2),op=round(float(op),2),dia=round(float(dia),2)); return
    big=ov.get('w3',w>=4.35 and op>=1.38)
    if big: ci=int(round(cx)); ip=[ci-1,ci,ci+1]
    else: a=int(np.floor(cx)); ip=[a,a+1]; ci=None
    li=lab(ir)[0]
    put(row-1,ip[0],lash); put(row-1,ip[-1],lash)
    for y in range(row,row+rows):
        top=y==row
        for x,far in ((ip[0]-1,x0),(ip[-1]+1,x1)):       # one muted white each side of the iris, no bars
            if x<x0-(.5 if big else 0) or x>x1+(.5 if big else 0): continue
            if top: put(y,x,wh)
            else: put(y,x,snap(info,wh*.45+v[y,x,:3]*.55))
        for x in ip:
            if big: col=(pu if x==ci else ir) if top else (tone(ir,li*.78) if x==ci else tone(ir,li*.95))
            elif rows==1: col=tone(ir,max(.2,li*.68))
            else: col=tone(ir,max(.17,li*.52)) if top else tone(ir,li*1.04)
            put(y,x,col)
    ox=x0 if side=='l' else x1                           # outer corner closes with lash
    if ox not in ip and abs(ox-(ip[0] if side=='l' else ip[-1]))>1: put(row,ox,snap(info,v[row,ox,:3]*.4+lash*.6))
    info.setdefault('eyes',{})[side]=dict(x0=x0,x1=x1,row=row,rows=rows,op=round(float(op),2),dia=round(float(dia),2),w=round(float(w),2),cx=round(float(cx),2))
def mouth(v,info,o):
    """a clean dark line where the lips meet"""
    p=info['pix']; a,b=p(61),p(291); u=np.mean([p(13)[1],p(14)[1]]); gap=p(14)[1]-p(13)[1]
    if gap>1.0 or b[0]-a[0]<4: return
    d=o.get('lip',.5)
    ys={}
    for x in range(int(round(a[0]+.6)),int(round(b[0]-.6))):
        tt=(x+.5-a[0])/(b[0]-a[0]); y=(1-abs(2*tt-1)**1.5)*u+abs(2*tt-1)**1.5*(a[1]*(1-tt)+b[1]*tt); y=int(np.floor(y))
        if not(0<=y<72 and v[y,x,3]): continue
        c=samp(info,x+.5,y+.5,.5); L=lab(c)[0]; t=tone(c,max(.17,L*.72),1.1)
        v[y,x,:3]=snap(info,v[y,x,:3]*(1-d)+t*d)
def reduce(v,n=52):
    al=v[...,3]>0
    while True:
        c,cn=np.unique(v[al][:,:3],axis=0,return_counts=True)
        if len(c)<=n: return v
        q=lab(c)*[1,1.5,1.5]; d=((q[:,None]-q[None])**2).sum(2)*np.minimum(cn[:,None],cn[None])**.35+np.eye(len(c))*9
        i,j=divmod(d.argmin(),len(c)); i,j=(i,j) if cn[i]<cn[j] else (j,i); v[al&(v[...,:3]==c[i]).all(2),:3]=c[j]
