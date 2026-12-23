import sys,json;sys.path.insert(0,'/tmp')
from dec import *
import cv2, os
import mediapipe as mp
from mediapipe.tasks.python import vision, BaseOptions
D='/mnt/project-files/praedra/art/portraits/painted-2026-12-17/'
AL2={'Ledger':'isvet-nib','Foreman':'sully-hewer','DayAfter':'pell-ashby','Gran':'nell-covey','OldDebt':'bram-coyle','Kettle':'esme-varn','OtiVarsk':'oti','TaviVarsk':'tavi','Sunday':'captain-sunday','Colonel8812':'colonel-8812'}
def slug(k): return AL2.get(k) or re.sub(r'(?<=[a-z])(?=[A-Z])','-',k).lower()
keys=list(json.load(open(P))['leader'])
lm=vision.FaceLandmarker.create_from_options(vision.FaceLandmarkerOptions(base_options=BaseOptions(model_asset_path='/tmp/fl.task'),num_faces=1,min_face_detection_confidence=0.2,min_face_presence_confidence=0.2))
out={}
for k in keys:
    f=D+slug(k)+'-portrait.jpg'
    if not os.path.exists(f): f=f[:-3]+'webp'
    im=np.array(Image.open(f).convert('RGB')); H,Wd=im.shape[:2]
    pad=300; big=cv2.copyMakeBorder(im,pad,pad,pad,pad,cv2.BORDER_REPLICATE)
    g=load(k); t=g[...,:3].astype(np.float32); m=(g[...,3]>0).astype(np.float32)
    ys=70; t=t[:ys]; m=m[:ys]
    best=None
    def tryW(W):
        s=120/W; r=cv2.resize(big,None,fx=s,fy=s,interpolation=cv2.INTER_AREA).astype(np.float32)
        q=cv2.matchTemplate(r,t,cv2.TM_CCOEFF_NORMED,mask=np.repeat(m[...,None],3,2)); q[~np.isfinite(q)]=-1
        _,v,_,loc=cv2.minMaxLoc(q); return v,W,loc[0]/s-pad,loc[1]/s-pad
    for W in range(380,1000,12):
        r=tryW(W); best=max(best,r) if best else r
    for W in np.arange(best[1]-12,best[1]+12,1.0): best=max(best,tryW(W))
    res=lm.detect(mp.Image(image_format=mp.ImageFormat.SRGB,data=im.copy()))
    L=[[p.x*Wd,p.y*H] for p in res.face_landmarks[0]] if res.face_landmarks else None
    out[k]=dict(f=f,size=[Wd,H],corr=round(float(best[0]),3),W=float(best[1]),left=float(best[2]),top=float(best[3]),lm=L)
    print(k,f.split('/')[-1],(Wd,H),'corr',round(best[0],3),'W',best[1],'l %.0f t %.0f'%(best[2],best[3]),'face',bool(L))
json.dump(out,open('/tmp/all/reg.json','w'))
