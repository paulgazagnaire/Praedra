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
# eyes set by hand (Paul 2026-12-23): (row, first x, colours; '.' keeps the pixel)
ISSE=[(25,48,'A8A197 928B82 857D74 857D74 928B82 A8A197'),
 (26,47,'A09A91 5C5349 2A231E 1C1714 2A231E 5C5349 A09A91 B2AFA4'),
 (27,46,'A49F96 6A6057 3A302A 100D0C 040404 5E5E5C 3A302A 6A6057 A49F96'),
 (28,46,'A49F96 4A3F37 8D857B 040404 040404 040404 938C82 4A3F37 B2AFA4'),
 (29,46,'C0BDB1 989187 5C5349 38302A 28211D 38302A 5C5349 989187 C0BDB1'),
 (30,47,'B2AFA4 A09A91 928B82 8A837A 928B82 A09A91 B2AFA4'),
 (24,61,'8A8379 7F776D 7A7167 7A7167 7F776D 7F756B 71695E'),
 (25,61,'6A6057 6A6057 665D54 665D54 6A6057 6A6057 5C5247'),
 (26,60,'5C5349 5C5349 3E352E 221B17 1A1512 221B17 3E352E 5C5349 5C5247'),
 (27,60,'6A6057 4A4138 2D2520 100D0C 040404 545452 2D2520 4A4138 5C5247'),
 (28,60,'6A6057 3A302A 766E64 040404 040404 040404 766E64 3A302A 5C5247'),
 (29,60,'7A7167 7F776D 4F463D 332B26 251E1A 332B26 4F463D 5C5349 5C5247'),
 (30,61,'989187 857D74 7A7167 71695E 71695E 71695E 675E52')]
FORTY=[(24,53,'D2B492 C49C78 C49C78 B58769 A67C60 997358 806046'),
 (25,52,'B58769 6E4D35 452F1E 3A2A1E 3A2A1E 452F1E 603E27 806046'),
 (26,52,'B58769 8B664E B8A08A 63625C 1A1816 63625C B8A08A 806046'),
 (27,52,'E3C4A3 B58769 B39A84 7D7D76 5A5953 7D7D76 B39A84 806046'),
 (28,53,'D2B492 AF896E 8B664E 7C5A44 8B664E AF896E AF896E'),
 (24,66,'8B664E 8B664E 8B664E 806046 7C5A44 704C36'),
 (25,66,'5C4030 332217 2A1C13 2A1C13 332217 5C4030'),
 (26,66,'6E4D35 53514B 161412 53514B 97816E 5C4030'),
 (27,66,'97816E 6B6A63 4B4943 6B6A63 8B7562 6E4D35'),
 (28,66,'704C36 704C36 5C4030 5C4030 704C36 806046')]
PIP=[(26,51,'5E311F 451E0C 451E0C 451E0C 5E311F'),
 (27,50,'6B3B33 351807 280702 280702 280702 351807 6B3B33'),
 (28,49,'5E311F 6B3B33 6B4A40 6E6962 57524C 6E6962 6B4A40 6B3B33'),
 (29,49,'845244 845244 DCCDC0 807B73 120D0B 807B73 C9B9AC 845244'),
 (30,49,'845244 B88D80 93756A C4B7AA 857F77 C4B7AA 8A6C60 93695A'),
 (31,49,'93695A 93695A 845244 6B3B33 6B3B33 6B3B33 845244 93695A'),
 (32,50,'B88D80 93695A 845244 845244 93695A DDB295'),
 (23,61,'451E0C 351807 351807 351807 451E0C'),
 (24,60,'451E0C 391309 280702 1C0B02 1C0B02 280702 391309 451E0C'),
 (25,60,'421F16 6B3B33 5C3D33 655F59 4E4944 655F59 5C3D33 5E311F'),
 (26,60,'421F16 6B3B33 D0C1B4 767169 120D0B 767169 B8A89B 6B3B33'),
 (27,60,'421F16 845244 876A5F B5A89B 7A746D B5A89B 7A5D52 6B3B33'),
 (28,60,'512A1F 6B3B33 845244 6B3B33 6B3B33 6B3B33 845244 6B3B33')]
OBOL=[(23,46,'8A6048 7E5E4A 3A281C 120A06 3A281C 7E5E4A'),
 (24,47,'AF7E61 7A6247 5A4530 7A6247 AF7E61'),
 (22,59,'7E5E4A 3A281C 120A06 3A281C 7E5E4A'),
 (23,59,'AF7E61 7A6247 5A4530 7A6247 966347')]
def vessa(v,info):
    """the blood drops on her cheek and collar, kept from her earlier card"""
    from draw import load,lab
    w=load('VessaLisk'); L=lab(w[...,:3]); m=(w[...,3]>0)&(L[...,1]>.105)&(L[...,0]<.52); m[:, :60]=False; m[:26]=False; m[:,80:]=False; v[m]=w[m]
KIRU=dict(fill=('#DCC8B0','#A98472'),narrow=1)
OPT={
 'FortyOne':dict(px=FORTY),
 'VessaLisk':dict(split=.35,om=.8,post=vessa),
 'Keth':dict(noglare=False),
 'MatThistle':dict(noglare=False),
 'Obol':dict(px=OBOL),
 'LucanMordant':dict(esat=.8,lid=.85,esharp=.8),
 'Foreman':dict(hold=1),
 'MaeAbara':dict(hold=1),
 'Sunday':dict(hold=1),
 'TerminusRade':dict(hold=1),
 'SisterWake':dict(noeye='r'),
 'Wick':dict(noeye='r',tint=[(58,8,72,42,1.15,.026,-.006)]),
 'Sefa':dict(eyes=False),
 'BrotherNail':dict(eyes=False),
 'Isse':dict(noglare=False,split=.4,px=ISSE,om=.6,tint=[(40,2,76,50,1,.001,-.006)]),
 'Ushe':dict(noglare=False,split=0,eyel=dict(fill=('#050506','#0E0E10'),full=1),eyer=dict(fill=('#050506','#0E0E10'),full=1),esat=.12,tint=[(34,0,82,46,.22,-.002,-.008)]),
 'TaviVarsk':dict(nored=False,split=0,wcap=False,esat=1,lid=.3,eyel=KIRU,eyer=KIRU),
 'OtiVarsk':dict(nored=False,split=0,wcap=False,esat=1,lid=.3,eyel=KIRU,eyer=KIRU),
 'Jackdaw':dict(wcap=False,eyel=dict(white='#E6D8C8',rows=2,w3=1),eyer=dict(white='#E6D8C8',rows=2,w3=1),mouth=False),
 'PipOkkel':dict(noglare=False,nored=False,px=PIP,wcap=False,eyel=dict(white='#E8DCD0',rows=2,w3=1),eyer=dict(white='#E8DCD0',rows=2,w3=1),mouth=False),
 'Static':dict(mouth=False),
 'AnselBatten':dict(hold=1,post=ansel,sharp=.5,fcon=1.0,fup=0,tmin=.24,eyel=dict(white='#B7A392'),eyer=dict(white='#B7A392'),tint=[(30,0,84,44,.45,.020,.028)]),
 'JuneHalvey':dict(patch=[(79,68,100,72)]),
 'Gran':dict(patch=[(32,66,50,72)]),
 'TheChair':dict(noglare=False,split=.35,om=.8,sharp=1.4,con=1.0,eyes=False,mouth=False),
}
# eyes built on whole pixels (draw.py set_eyes): better for pale or wide-open eyes; squints and smiles keep the painted ones
for _k in 'CassiaRavilla FidelisCensor AureliaQuell ConstansOrdo CyprianGalena TulliaCinnabar PlacidaRen PythiaKallos MantisDoran Nine ClementiaNoll Lethe Usura Ledger Keth JuneHalvey MaraKeel Static Kettle TayLinnet Gran IvesHart VessaLisk'.split(): OPT.setdefault(_k,{})['set']=True

# contrast made up to the leader's first card (gains.py): face, clothes and hair
GAIN={"LucanMordant": [1.05, 1.0], "DecimusVaro": [1.22, 1.08], "IlianVenia": [1.03, 1.0], "QuintusFerro": [1.2, 1.04], "HostiliaSaxa": [1.0, 1.05], "FidelisCensor": [1.11, 1.02], "AureliaQuell": [1.17, 1.05], "Colonel8812": [1.11, 1.0], "ConstansOrdo": [1.25, 1.14], "TerminusRade": [1.11, 1.12], "PerpetuaStabil": [1.19, 1.04], "CyprianGalena": [1.05, 1.01], "TulliaCinnabar": [1.03, 1.0], "PlacidaRen": [1.0, 1.12], "PythiaKallos": [1.01, 1.07], "MantisDoran": [1.06, 1.0], "DaedalaVoss": [1.04, 1.0], "Nine": [1.02, 1.0], "Lethe": [1.15, 1.05], "Obol": [1.06, 1.0], "Usura": [1.04, 1.0], "Mora": [1.07, 1.0], "MaeAbara": [1.06, 1.0], "Nobody": [1.07, 1.0], "Keth": [1.0, 1.07], "Foreman": [1.07, 1.0], "SisterWake": [1.04, 1.0], "JuneHalvey": [1.08, 1.0], "OzGantry": [1.12, 1.0], "DayAfter": [1.1, 1.0], "Static": [1.03, 1.06], "RowanFurrow": [1.03, 1.0], "TayLinnet": [1.19, 1.0], "Jackdaw": [1.02, 1.1], "Sefa": [1.01, 1.0], "BrotherNail": [1.0, 1.04], "IdaHush": [1.02, 1.0], "PipOkkel": [1.09, 1.0], "NikanSev": [1.07, 1.0], "RyBastow": [1.14, 1.0], "MatThistle": [1.05, 1.0], "Sunday": [1.0, 1.02]}
for _k,(_f,_g) in GAIN.items(): OPT.setdefault(_k,{}).update(fgain=_f,ggain=_g)
