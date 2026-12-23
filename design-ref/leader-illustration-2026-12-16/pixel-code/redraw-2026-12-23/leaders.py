"""Per-leader notes for draw.py: only what the general rules can't know."""
import numpy as np, cv2
from scipy.ndimage import white_tophat
def ansel(v,info):
    """root scars and the temple crater: light raised lines found in the painting at full size"""
    from draw import hx
    im,l,t,s=info['im'],info['l'],info['t'],info['s']; th=white_tophat(im.sum(2),size=9)
    reg=np.zeros(th.shape,bool); reg[140:465,452:575]=True; reg[185:256,503:545]=False
    m=reg&(th>90)&(im[...,0]-im[...,1]>15)&(im[...,2]>im[...,1]*.68)
    M=np.float32([[1/(s*4),0,l],[0,1/(s*4),t]]); c=cv2.resize(cv2.warpAffine(m.astype(np.float32),M,(480,288),flags=cv2.INTER_LINEAR|cv2.WARP_INVERSE_MAP),(120,72),interpolation=cv2.INTER_AREA)
    sk=info['A']&(v[...,0]>v[...,2]*1.25)&~((np.arange(72)[:,None]>44)&(np.arange(120)[None]>76))
    sk&=(np.arange(72)[:,None]<=38)|(v[...,1]<v[...,0]*.74)      # below the jaw: skin only, not the tan collar
    v[(c>.22)&sk,:3]=hx('#936F5D'); v[(c>.42)&sk,:3]=hx('#AF8875')
    cx,cy=(482-l)*s,(168-t)*s
    for y in range(72):
        for x in range(120):
            d=np.hypot(x+.5-cx,y+.5-cy)
            if d<2.4: v[y,x,:3]=hx('#3E2219') if d<1.7 else hx('#5A3428')
            elif 2.4<=d<3.5 and (y+.5>cy-1 or x+.5<cx): v[y,x,:3]=hx('#936F5D')
KIRU=dict(fill=('#DCC8B0','#A98472'),narrow=1)
OPT={
 'LucanMordant':dict(esat=.8,lid=.85,esharp=.8),
 'Foreman':dict(hold=1),
 'MaeAbara':dict(hold=1),
 'Sunday':dict(hold=1),
 'TerminusRade':dict(hold=1),
 'SisterWake':dict(noeye='r'),
 'Wick':dict(noeye='r',tint=[(60,10,72,38,1.1,.010,.0)]),
 'Sefa':dict(eyes=False),
 'BrotherNail':dict(eyes=False),
 'Isse':dict(eyel=dict(iris='#1C1C20',white='#8E8E8C'),eyer=dict(iris='#1C1C20',white='#8E8E8C')),
 'Ushe':dict(eyel=dict(fill=('#050506','#0E0E10'),full=1),eyer=dict(fill=('#050506','#0E0E10'),full=1),esat=.12,tint=[(34,0,82,46,.22,-.002,-.008)]),
 'TaviVarsk':dict(esat=1,lid=.3,eyel=KIRU,eyer=KIRU),
 'OtiVarsk':dict(esat=1,lid=.3,eyel=KIRU,eyer=KIRU),
 'Jackdaw':dict(eyel=dict(white='#E6D8C8',rows=2,w3=1),eyer=dict(white='#E6D8C8',rows=2,w3=1),mouth=False),
 'PipOkkel':dict(eyel=dict(white='#E8DCD0',rows=2,w3=1),eyer=dict(white='#E8DCD0',rows=2,w3=1),mouth=False),
 'Static':dict(mouth=False),
 'AnselBatten':dict(hold=1,post=ansel,sharp=.5,fcon=1.0,fup=0,tmin=.24,eyel=dict(white='#B7A392'),eyer=dict(white='#B7A392'),tint=[(30,0,84,44,.45,.020,.028)]),
 'JuneHalvey':dict(patch=[(79,68,100,72)]),
 'Gran':dict(patch=[(32,66,50,72)]),
 'TheChair':dict(con=1.0,eyes=False,mouth=False),
}
