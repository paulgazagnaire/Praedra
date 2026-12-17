# usage: python3 swap.py <png> <ArtKey> <out-json>: encode a 120x72 RGBA picture into ART.leader.<ArtKey>, write art.json/art.js and <out-json>
import json, sys
from PIL import Image
png, key, outj = sys.argv[1:4]
L='abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ'
im=Image.open(png).convert('RGBA'); w,h=im.size; px=im.load(); pal=[]; rows=[]
k_=lambda p:'_' if p[3]<128 else '#%02X%02X%02X'%p[:3]
for y in range(h):
    toks=[]; prev=None; n=0
    for x in range(w):
        k=k_(px[x,y])
        if k!='_' and k not in pal: pal.append(k)
        if k==prev: n+=1
        else:
            if prev is not None: toks.append((prev,n))
            prev,n=k,1
    toks.append((prev,n)); rows.append(''.join(('_' if k=='_' else L[pal.index(k)])+(str(n) if n>1 else '') for k,n in toks))
assert len(pal)<=52
obj={'w':w,'h':h,'pal':pal,'rows':'/'.join(rows)}
a=json.load(open('art.json')); assert key in a['leader']; a['leader'][key]=obj; json.dump(a,open('art.json','w')); json.dump({key:obj},open(outj,'w'))
old=open('art.js').read(); open('art.js','w').write(old[:old.index('const ART')]+'const ART = '+json.dumps(a,indent=0)+';\n')
