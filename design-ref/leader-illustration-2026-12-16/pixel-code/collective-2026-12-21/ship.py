import sys; sys.path.insert(0,'/tmp')
from dec import *
from itertools import groupby
v=np.array(Image.open('/tmp/vv/v.png')); d=json.load(open(P)); e=d['leader']['VessaLisk']
pal=[]; rows=[]
for y in range(72):
    cs=[]
    for x in range(120):
        if v[y,x,3]==0: cs.append('_'); continue
        h='#%02X%02X%02X'%tuple(v[y,x,:3])
        if h not in pal: pal.append(h)
        cs.append(AL[pal.index(h)])
    rows.append(''.join(k+(str(n) if n>1 else '') for k,n in ((k,len(list(g))) for k,g in groupby(cs))))
new=dict(e,pal=pal,rows='/'.join(rows)); assert (dec(new)[...,:3][v[...,3]>0]==v[...,:3][v[...,3]>0]).all() and ((dec(new)[...,3]>0)==(v[...,3]>0)).all()
raw=open(P).read(); end='\n' if raw.endswith('\n') else ''
assert json.dumps(d,separators=(',',':'),ensure_ascii='\\u' in raw or raw.isascii())+end==raw
d['leader']['VessaLisk']=new
open(P,'w').write(json.dumps(d,separators=(',',':'),ensure_ascii='\\u' in raw or raw.isascii())+end)
J='/tmp/jobwt2/design-ref/leader-illustration-2026-12-16/pixel-code/collective-2026-12-21/PortraitVessaLisk.CbA.jsx'
L=open(J).read().split('\n'); print(L[0]); print(L[1]); print(L[4:8])
i=[n for n,l in enumerate(L) if l.startswith('const PIC')][0]
L[i]="const PIC = {pal: ["+','.join("'%s'"%c for c in pal)+'],'; L[i+1]='  rows: "'+new['rows']+'"};'
L.insert(i,'// v3 (Paul 2026-12-22, "wtf is wrong with her eyes"): face, hair, neck and jacket redone from the painting\'s own colours; eyes on their real spots.')
open(J,'w').write('\n'.join(L))
