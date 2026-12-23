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
_O=json.load(open('/tmp/all/old-pictures.json'))['leader']
OLD0=lambda k:dec(_O[k])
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
        C.append(X[(d*w).argmax()] if _%2 else X[rs.choice(len(X),p=np.nan_to_num(d*w+1e-12)/np.nan_to_num(d*w+1e-12).sum())]); d=np.minimum(d,((X-C[-1])**2).sum(1))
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
    hi=warp(im,l,t,s); hi0=hi
    ez=np.zeros((72,120),np.float32)
    ST=bool(o.get('set',False) and R[k]['lm'] and o.get('eyes',True)); EI={}
    if R[k]['lm'] and o.get('eyes',True) and not ST: hi,ez,EI=eyewarp(hi,k,pix,o)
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
    S=C+o.get('sharp',.9)*(C-blur(.8))
    L=lab(np.clip(S,0,255))
    # tone: open the shadows so black cloth reads on a dark card, keep the lights
    face=np.zeros((72,120),bool); hd=None
    if R[k]['lm']:
        P=np.array([pix(i) for i in range(468)]); x0,y0=P.min(0); x1,y1=P.max(0); hd=(x0,y0,x1,y1)
        poly=cv2.convexHull(P.astype(np.float32)).astype(np.int32); q=np.zeros((72,120),np.uint8); cv2.fillConvexPoly(q,poly,1); face=q.astype(bool)&A
    l0=L[...,0]; fl=np.median(l0[face]) if face.any() else .6
    con=o.get('con',.6)                                  # contrast (Paul 2026-12-23: "push the contrast more")
    def curve(x,ref,k,lo_,hi_):
        a_,m_,b_=np.percentile(x[ref],[2,50,98]); m2=lo_+(hi_-lo_)*np.clip((m_-a_)/(b_-a_+1e-6),.3,.7)
        u=np.where(x<m_,(x-a_)/(m_-a_+1e-6)*.5,.5+(x-m_)/(b_-m_+1e-6)*.5); u=np.clip(u,0,1.04); u=u*(1-k)+np.clip(u,0,1)**2*(3-2*np.clip(u,0,1))*k
        mm=m_*.75+m2*.25; return np.where(u<.5,lo_+(mm-lo_)*u*2,mm+(hi_-mm)*(u-.5)*2)
    ov_=OLD0(k); oa=ov_[...,3]>0; ol=lab(ov_[...,:3])[...,0]; of_=oa&face if face.any() else oa; ob=oa&~face
    op2=lambda m,f: tuple(np.percentile(ol[m],[2,98])) if m.sum()>50 else f
    body=A&~face; a_,b_=np.percentile(l0[body],[2,98]) if body.any() else (.2,.8)
    l1=curve(l0,body if body.any() else A,con*.7,max(.13,min(a_,.17,op2(ob,(1,0))[0])),min(.96,max(b_+.10*con,op2(ob,(1,0))[1])))
    fm=cv2.GaussianBlur(face.astype(np.float32),(0,0),1.2)
    if face.any():
        a_,b_=np.percentile(l0[face],[2,98]); lf=curve(l0,face,con,max(.13,min(a_-.12*con,op2(of_,(1,0))[0])),min(.97,max(b_+.07*con,min(b_+(0 if o.get('hold') else .09),op2(of_,(1,0))[1]))))
        if o.get('soft'):                                   # smooth faces: open the shadow side, keep the light side bright
            u_=np.clip((lf-.2)/(np.median(lf[face])-.2),0,1); lf=lf+o['soft']*u_*(1-u_)*4*.12+o['soft']*.02
        if o.get('hold'): lf=lf-np.clip(np.median(lf[face])-np.median(l0[face])+.02,0,1)*np.clip((lf-.2)/.3,0,1)   # dark skin stays as dark as painted
    else: lf=l1
    om=o.get('om',.35 if o.get('hold') else 1)                                        # the first card's light: give the new drawing its spread of tones
    if om:
        def match(x,ref,oref,k):
            if ref.sum()<60 or oref.sum()<60: return x
            q_=np.linspace(0,100,201); a_=np.percentile(l0[ref],q_)+np.arange(201)*1e-6; b_=nd.gaussian_filter1d(np.percentile(ol[oref],q_),9,mode='nearest'); return x*(1-k)+np.interp(l0,a_,b_)*k
        if face.any(): lf=match(lf,face,oa&face,om)
        l1=match(l1,A&~face,oa&~face,om*.6)
    if o.get('hair',1.7) and hd is not None:                     # dark hair: near-black mass with lighter strands
        hh=A&~face&(l0<.42)&(np.arange(72)[:,None]<hd[3]+8); hb=cv2.GaussianBlur(np.where(hh,l0,0),(0,0),1.6)/np.maximum(cv2.GaussianBlur(hh.astype(np.float64),(0,0),1.6),1e-3)
        l1=np.where(hh,np.clip(hb*.85+(l0-hb)*o.get('hair',1.7),.12,.55),l1)
    L[...,0]=l1*(1-fm)+lf*fm
    L[...,1:]*=o.get('sat',1.06); L[...,1:][face]*=o.get('fsat',1.1)
    sp=o.get('split',.8)                                     # cream lights, cool shadows (what gave the first cards their edge)
    if sp:
        l_=L[...,0]; hi_=np.clip((l_-.68)/.2,0,1)*face; sh_=np.clip((.42-l_)/.2,0,1)
        L[...,1]+=sp*(-.012*hi_-.006*sh_); L[...,2]+=sp*(.010*hi_-np.where(face,.012,.014)*sh_)
    for bx0,by0,bx1,by1,sc_,da,db in o.get('tint',[]):    # recolour a box (skin that the painting's light turned warm)
        q=np.zeros((72,120),np.float32); q[by0:by1,bx0:bx1]=1; q=q*A if o.get('hard') else cv2.GaussianBlur(q,(0,0),.8)*np.clip((l0-o.get('tmin',0))/.1,0,1)
        L[...,1]=L[...,1]*(1-q+q*sc_)+q*da; L[...,2]=L[...,2]*(1-q+q*sc_)+q*db
    PM=np.zeros((72,120),bool)                           # pupils: single pixels the palette must not swallow
    if ez.any():                                         # eyes: the painting's own pixels, unsharpened, then a light touch
        q=np.clip(ez*1.3,0,1)[...,None]; P_=lab(np.clip(C+o.get('esharp',1.15)*(C-blur(.8)),0,255)); P0=lab(np.clip(C,0,255)); P_[...,1:]=P0[...,1:]*1.15   # sharpen lightness only: colour sharpening turned brown eyes blue
        PU=[]; P_[...,1:]*=o.get('esat',1)
        IB=[lab(np.median([raw(dict(im=im,l=l,t=t,s=s),g_['c'][0]+dx*g_['rad'],g_['c'][1]+dy*g_['rad'],.12) for dx,dy in ((-.62,.1),(.62,.1),(-.4,.45),(.4,.45),(0,.6))],axis=0)) for g_ in EI.values()]
        ib=np.mean(IB,axis=0)                               # both eyes share one iris colour
        for sd,g_ in EI.items():                            # brown irises: keep the darks warm
            wz=np.clip(1.6-np.hypot(np.arange(120)[None]-g_['cx'],np.arange(72)[:,None]+.5-(g_['row']+g_['rows']/2)),0,1)   # the iris pixels
            if ib[2]<=.018 and ib[0]>.3 and 'esat' not in o:      # pale grey, blue or green iris: let its own colour show, and a pupil
                P_[...,1:]=P_[...,1:]*(1-.7*wz[...,None])+ib[1:]*[2.5,2.8]*.7*wz[...,None]
                px_=(np.arange(72)[:,None]==max(g_["py"],g_["row"]))&(np.arange(120)[None]==g_['cx']); PU.append(px_)
            elif ib[0]>.42 and 'esat' not in o: PU.append((np.arange(72)[:,None]==max(g_["py"],g_["row"]))&(np.arange(120)[None]==g_['cx']))
            if ib[2]>.018:
                z_=(np.abs(np.arange(120)[None]+.5-g_['cx']-.5)<4)&(P_[...,0]<.5); P_[...,2]=np.where(z_,np.maximum(P_[...,2],.012),P_[...,2]); P_[...,1]=np.where(z_,np.maximum(P_[...,1],.008),P_[...,1])
        P_[...,0]=o.get('emix',.35)*np.interp(P_[...,0],np.sort(l0[face]),np.sort(lf[face]))+(1-o.get('emix',.35))*(P_[...,0]+.02) if face.any() else P_[...,0]
        if o.get('lid',.6) and face.any():                  # a dark upper lid, one pixel, only where the painting's own lid came out pale
            t_=max(.17,np.percentile(lf[face],4))
            for g_ in EI.values():
                y_=g_['row']-1; x_=np.arange(120)+.5; w_=np.clip(np.minimum(x_-g_['x0']+.6,g_['x1']+.6-x_),0,1)*np.clip(1.25-np.abs(x_-g_['cx']-.5)/5.5,.3,1)*o.get('lid',.6)
                P_[y_,:,0]=np.where(P_[y_,:,0]>t_,P_[y_,:,0]*(1-w_)+t_*w_,P_[y_,:,0])
        for i_,px_ in enumerate(PU):
            y_,x_=np.argwhere(px_)[0]
            if y_+1>=max(g_['row']+g_['rows'] for g_ in EI.values() if abs(g_['cx']-x_)<1): continue
            side=lambda r_:(P_[r_,x_-1,0]+P_[r_,x_+1,0])/2
            if side(y_)<side(y_+1)-.08 and side(y_)<.42: PU[i_]=np.roll(px_,1,0)
        for px_ in PU: PM|=px_; P_[px_,1:]*=.4; P_[px_,0]=np.minimum(P_[px_,0],P_[px_,0]*.3+.19*.7)
        if face.any() and o.get('wcap',True):               # no eye white brighter than the skin around it
            cap=np.median(lf[face])+.01; zz=ez>.6; P_[...,0]=np.where(zz&(P_[...,0]>cap)&(np.hypot(P_[...,1],P_[...,2])<.045),cap,P_[...,0])
        if o.get('nored',True) and face.any():              # no sore red rims
            am=np.median(L[face][:,1])+.004; P_[...,1]=np.where(P_[...,1]>am,am+(P_[...,1]-am)*.25,P_[...,1])
        L[...]=L*(1-q)+P_*q
        for sd,g_ in (EI.items() if o.get('paint',False) else ()): paint_eye(L,A,im,l,t,s,g_,o.get('eye'+sd,{}))
    for m_,g_ in ((face&A,o.get('fgain',1)),(A&~face,o.get('ggain',1))):      # make up what the palette rounds off, so the card is as bold as the first one
        if g_!=1 and m_.any(): c_=np.median(L[m_][:,0]); L[m_,0]=np.clip(c_+(L[m_][:,0]-c_)*g_,.09,.97)
    if ST: ez=set_eyes(L,A,l0,im,face,pix,l,t,s,o)
    # palette: the face gets a third of it
    CW=[1,2.0,2.0]; dith=o.get('dith',.02)*B4[np.arange(72)[:,None]%4,np.arange(120)[None]%4]
    fz=cv2.dilate(face.astype(np.uint8),np.ones((3,3))).astype(bool)&A
    if hd is not None and fz.sum()>60:                    # forehead, scalp, ears and neck in skin tones use the face's palette too
        x0,y0,x1,y1=hd; h_=y1-y0; yy,xx=np.mgrid[0:72,0:120]; md=np.median(L[fz][:,1:],axis=0)
        near=np.hypot(L[...,1]-md[0],L[...,2]-md[1])<.034
        fz|=A&near&(L[...,0]>.3)&(xx>x0-4)&(xx<x1+5)&(yy>y0-h_*.5)&(yy<y1+5)
        fz=(nd.median_filter(fz.astype(np.uint8),3)>0)&A
    if hd is not None and fz.sum()>60:                      # pale highlights inside the skin belong to the skin, not to the clothes' greys
        fz2=nd.binary_fill_holes(nd.binary_closing(fz,iterations=1)|fz)&A&(np.arange(72)[:,None]<hd[3]+3); new=fz2&~fz&(L[...,0]>np.median(L[fz][:,0])); md=np.median(L[fz&(L[...,0]>np.percentile(L[fz][:,0],70))][:,1:],axis=0)
        L[new,1:]=L[new,1:]*.3+md*.7; fz|=new
        gl=fz&(L[...,0]>.72)&(np.hypot(L[...,1],L[...,2])<np.hypot(*md)*.62) if o.get('noglare',True) else np.zeros_like(fz)
        L[gl,1:]=L[gl,1:]*.35+md*.65
    ey=(ez>.45)&A; fz&=~ey
    parts=[(A&~fz&~ey,o.get('n',19)),(ey,o.get('ne',16)),(fz,o.get('nf',17))] if ey.any() else [(A&~fz,o.get('n',22)),(fz,o.get('nf',20))] if fz.sum()>60 else [(A,38)]
    v=np.zeros((72,120,4),np.uint8); Cn=[]
    for m,kn in parts:
        W1=np.ones((72,120)); W1[PM]=8; X=L[m]*CW; c=kmeans(X,W1[m],kn); D=X.copy(); D[:,0]+=dith[m]*(0 if m is ey else .6 if m is fz else 1)
        v[m,:3]=np.round(rgb(c/CW))[((D[:,None]-c[None])**2).sum(2).argmin(1)]; Cn.append(c)
    Cn=Cn[-1]; palr=np.round(rgb(Cn/CW)); v[...,3]=np.where(A,255,0)      # Cn/palr: the face's own colours, used by eyes and mouth
    info=dict(ez=ez,im=im,l=l,t=t,s=s,snapP=Cn,pix=pix,pal=palr,A=A,L=L,hi=hi,face=face,hd=hd)
    if R[k]['lm'] and o.get('eyes',True):
        for side in ('l','r'):
            if side in o.get('noeye',''): continue
            if o.get('eye'+side,{}).get('rule'): eye(v,info,side,o)
    if R[k]['lm'] and o.get('mouth',True): mouth(v,info,o)
    if o.get('post'): o['post'](v,info)
    for x0,y0,x1,y1 in o.get('patch',[]):                # a scrap of a prop cut by the bottom edge: cover it with the cloth above
        v[y0:y1,x0:x1]=v[y0-(y1-y0):y0,x0:x1][::-1]
    for y,x,c in o.get('px',[]):
        for i,h in enumerate(c.split()):
            if h!='.': v[y,x+i,:3]=hx(h); v[y,x+i,3]=255
    v[v[...,3]==0]=0
    return (v,info) if dbg else v
def set_eyes(L,A,l0,im,face,pix,l,t,s,o):
    """Each eye built on whole pixels: lash line, three-pixel iris with a pupil, eye corners, lower lid.
    Where things sit and every colour is read from the painting at full size, then given the face's own light."""
    ez=np.zeros((72,120),np.float32); IM=lab(im.clip(0,255)); f=face&A
    x_=l0[f]; y_=L[...,0][f]; i_=np.argsort(x_); x_=x_[i_]+np.arange(len(x_))*1e-7; y_=np.maximum.accumulate(nd.gaussian_filter1d(y_[i_],max(4,len(y_)*.03),mode='nearest'))
    lo_,hi_=x_[int(len(x_)*.03)],x_[int(len(x_)*.97)]
    def M(v): return np.interp(v,x_,y_)+min(0,v-lo_)*.9+max(0,v-hi_)*.5
    skin=np.median(L[f],axis=0); cs=o.get('esat',1.0)
    H,W=im.shape[:2]; yy,xx=np.mgrid[0:H,0:W]; X=(xx+.5-l)*s; Y=(yy+.5-t)*s
    def med(m,p=50):
        if m.sum()<6: return None
        q=IM[m]; c=np.median(q,axis=0); c[0]=np.percentile(q[:,0],p); return c
    def col(c,lmin=.1,lmax=.9,sat=1): return np.array([np.clip(M(c[0]),lmin,lmax),c[1]*sat,c[2]*sat])
    UP=dict(l=[33,246,161,160,159,158,157,173,133],r=[362,398,384,385,386,387,388,466,263]); LO=dict(l=[33,7,163,144,145,153,154,155,133],r=[362,382,381,380,374,373,390,249,263]); RI=dict(l=[469,470,471,472],r=[474,475,476,477]); CC=dict(l=468,r=473)
    for sd in 'lr':
        if sd in o.get('noeye',''): continue
        e=o.get('eye'+sd,{}); up=np.array([pix(i) for i in UP[sd]]); lo=np.array([pix(i) for i in LO[sd]]); cx,cy=pix(CC[sd]); rad=np.mean([np.hypot(pix(i)[0]-cx,pix(i)[1]-cy) for i in RI[sd]])
        cx+=e.get('dx',0); cy+=e.get('dy',0); up=up[np.argsort(up[:,0])]; lo=lo[np.argsort(lo[:,0])]; xL,xR=up[0,0],up[-1,0]
        T=lambda x:np.interp(x,up[:,0],up[:,1]); B=lambda x:np.interp(x,lo[:,0],lo[:,1])
        poly=(Y>T(X))&(Y<B(X))&(X>xL)&(X<xR); R_=np.hypot(X-cx,Y-cy)
        iris=med(poly&(R_<rad*.85)&(R_>rad*.45)); pup=med(poly&(R_<rad*.35),30); wh=med(poly&(R_>rad*1.15),60); lash=med((np.abs(Y-T(X)+.12)<.35)&(X>xL)&(X<xR),25); under=med((Y>B(X)+.2)&(Y<B(X)+1)&(X>xL+.6)&(X<xR-.6))
        if iris is None: iris=lash.copy()
        if pup is None: pup=lash.copy()
        if wh is None: wh=under.copy()
        h=B(cx)-T(cx); n=e.get('n',int(np.clip(round(h*1.05),1 if h<1.05 else 2,3))); c0=int(np.floor(cx)); r0=int(round(cy-n/2+.12)); r0=e.get('row',r0)
        w=e.get('w',3); half=(w-1)//2; xl=int(round(xL-.15)); xr=int(round(xR+.15))-1; xl=min(xl,c0-half-(1 if xL<cx-rad*.8 else 0)); xr=max(xr,c0+half+(1 if xR>cx+rad*.8 else 0))
        LA=col(lash,.13,.4,.8); LA[0]=np.clip(LA[0]-.06,.13,skin[0]*.42); LA[1]=min(LA[1],skin[1]*.9)
        sk=np.clip(skin[0]/.8,.62,1.05); shade=np.clip(M(under[0])/skin[0],.72,1); IR=iris*[1,cs*1.05,cs*1.05]; IR[0]=np.interp(iris[0],[.22,.28,.33,.38,.5],e.get('ir',[.29,.385,.49,.56,.62]))*sk*(.55+.45*shade); IR[1]=min(IR[1],.03); PU=col(pup,.1,.24,.5); PU[0]=min(PU[0],.2,IR[0]-.1)
        info_=(round(float(iris[0]),2),round(float(shade),2),n); o.get('log',{}).setdefault(sd,info_)
        WH=col(wh,.3,.86,.8); WH[0]=np.clip(WH[0]+.06,(skin[0]-.1)*(.35+.65*shade),(skin[0]-.02)*(.5+.5*shade)); WH[1]=min(WH[1],skin[1]*.6); WH[2]=min(WH[2],skin[2]*.75)
        UN=col(under,.25,.9); UN[1]=min(UN[1],skin[1]+.006)
        def put(y,x,c,k=1.0):
            if 0<=y<72 and 0<=x<120 and A[y,x]: L[y,x]=L[y,x]*(1-k)+np.asarray(c)*k; ez[y,x]=1
        off=lambda x: int(np.clip(round((T(np.clip(x+.5,xL,xR))-T(cx))*1.0),-1,n)); offb=lambda x:int(np.clip(round((B(np.clip(x+.5,xL,xR))-B(cx))*1.0),-n,1))
        for x in range(xl,xr+1):
            ir=abs(x-c0)<=half; end=x in (xl,xr); t0=r0-1+(0 if ir else max(0,off(x))); b0=r0+n+(0 if ir else min(0,offb(x)))
            if end: t0=min(max(t0,r0-1+(1 if n>1 else 0)),r0+n-1); b0=max(b0,t0+1)
            put(t0,x,LA+(skin-LA)*(.42 if end else 0 if ir else .1)*shade)
            for y in range(t0+1,b0):
                if ir:
                    d=(y-r0)/(max(n-1,1)); c=IR.copy(); c[0]+=.07*d-(.03 if n==1 else .02)
                    if x==c0: c=PU.copy() if y==r0+(n-1)//2 else IR-[.07,0,0]
                    put(y,x,c)
                elif not end: put(y,x,WH-[.04*(y==t0+1),0,0])
                else: put(y,x,WH*.55+LA*.45)
            if not end: put(b0,x,UN*.72+LA*.28 if ir else UN*.85+LA*.15)
        # the lid between brow and lashes, as light as it is painted
        for x in range(xl+1,xr):
            y=r0-2+(max(0,off(x)) if abs(x-c0)>half else 0); m=(np.abs(X-x-.5)<.5)&(np.abs(Y-(T(np.clip(x+.5,xL,xR))-.85))<.4); c=med(m)
            if c is not None: c=col(c,.15,.9); c[1]=min(c[1],skin[1]+.006); c[0]=max(c[0],LA[0]+.16*shade); put(y,x,c,.9)
    return ez
def eyewarp(hi,k,pix,o):
    """enlarge each eye a little and shift it so the iris lands squarely on whole pixels, then let the downscale do the drawing"""
    H,W=hi.shape[:2]; sc=W//120; yy,xx=np.mgrid[0:H,0:W].astype(np.float32); X=(xx+.5)/sc; Y=(yy+.5)/sc; mx,my=X.copy(),Y.copy(); EI={}; ez=np.zeros((72,120),np.float32)
    E={}
    for sd,e in EYE.items():
        if sd in o.get('noeye',''): continue
        c=np.array(pix(e['c'])); up=np.mean([pix(i)[1] for i in e['up']]); lo=np.mean([pix(i)[1] for i in e['lo']]); rad=np.mean([np.hypot(*(np.array(pix(i))-c)) for i in e['ring']])
        w=abs(pix(e['o'])[0]-pix(e['i'])[0]); mid=(pix(e['o'])[0]+pix(e['i'])[0])/2; E[sd]=(c,up,lo,rad,w,mid)
    if not E: return hi,ez,EI
    z=o.get('zoom',1.25)
    for sd,(c,up,lo,rad,w,mid) in E.items():
        ov=o.get('eye'+sd,{}); d=2*rad*z; op=(lo-up)*z; cy=(up+lo)/2
        tx=np.floor(c[0])+.5; ty=np.round(cy) if op>=1.6 else np.floor(cy)+.5
        tx+=ov.get('dx',0); ty+=ov.get('dy',0)
        rx,ry=max(3.6,w*.95),max(3.0,w*.62); r=np.sqrt(((X-tx)/rx)**2+((Y-ty)/ry)**2); f=np.clip(1-r,0,1); f=f*f*(3-2*f); f=np.clip(f*1.6,0,1)
        sx,sy=c[0]+(X-tx)/z,cy+(Y-ty)/z; mx+=f*(sx-X); my+=f*(sy-Y)
        x0,x1=tx+(mid-w/2-c[0])*z,tx+(mid+w/2-c[0])*z; EI[sd]=dict(cx=int(tx),row=int(ty-1) if op>=1.6 else int(ty),rows=2 if op>=1.6 else 1,x0=x0,x1=x1,c=c/1.0,rad=rad,cy=cy,py=int(np.floor(ty+(c[1]-cy)*z)),xs=(mid-w/2,mid+w/2),op=op)
        yc,xc=np.mgrid[0:72,0:120]+.5; ez=np.maximum(ez,np.clip(1.5-np.sqrt(((xc-(tx+(mid-c[0])*z))/(w*z*.5+.6))**2+((yc-ty)/(op*.5+1.3))**2),0,1).astype(np.float32))
    return cv2.remap(hi,mx*sc-.5,my*sc-.5,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE),ez,EI
def paint_eye(L,A,im,l,t,s,g,ov):
    """on top of the downscaled painting: lid line, iris with pupil, a hint of white. Colours come from the painting."""
    if ov.get('none'): return
    info=dict(im=im,l=l,t=t,s=s); c,rad,cx,row,rows=g['c'],g['rad'],g['cx'],g['row'],g['rows']
    iris=lab(np.median([raw(info,c[0]+dx*rad,c[1]+dy*rad,.12) for dx,dy in ((-.62,.1),(.62,.1),(-.4,.45),(.4,.45),(0,.6))],axis=0)); cool=iris[2]<.022
    if 'iris' in ov: iris=lab(hx(ov['iris']))
    else: iris[0]=np.clip(iris[0]+(.07 if cool else .03),.42 if cool else .33,.62); iris[1:]*=1.7 if cool else 1.3
    skin=lab(raw(info,c[0],g['cy']+g['op']*.5+1.4,.5)); lash=np.array([min(.27,skin[0]-.22),.012,.012]); lash[0]=max(.14,lash[0]); pu=np.array([max(.12,min(.19,lash[0]-.03)),.004,.004])
    def mix(y,x,col,k):
        if 0<=y<72 and 0<=x<120 and A[y,x]: L[y,x]=L[y,x]*(1-k)+np.asarray(col)*k
    for dx,k in ((-2,.35),(-1,.7),(0,.75),(1,.7),(2,.35)):
        if g['x0']-.3<=cx+dx+.5<=g['x1']+.3: mix(row-1,cx+dx,lash,k)
    dk=iris*[.82,1,1]
    if rows==2:
        for dx,col in ((-1,iris*[.9,1,1]),(0,pu),(1,iris*[.9,1,1])): mix(row,cx+dx,col,.85)
        for dx,col in ((-1,iris),(0,dk),(1,iris)): mix(row+1,cx+dx,col,.8 if dx==0 else .55)
    else:
        for dx,col in ((-1,dk),(0,pu),(1,dk)): mix(row,cx+dx,col,.8)
    wl=ov.get('wl',min(.80,skin[0]+.07)); 
    for sx in (-2,2):
        x=cx+sx
        if g['x0']<=x+.5<=g['x1']:
            q=lab(raw(info,c[0]+np.sign(sx)*rad*1.35,c[1]+.1*rad,.15)); mix(row,x,[np.clip(q[0]+.05,wl-.12,wl),q[1]*.6,q[2]*.6],.75)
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
