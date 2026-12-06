from common import *
from PIL import Image, ImageChops
S=json.load(open('state.json')); B0=json.load(open('bounds-before.json'))
t=tops(); new=[v['id'] for v in S['new'].values()]
print('tops before',S['top_count_before'],'after',len(t),'added',sorted(set(t)-set(B0)),'removed',sorted(set(B0)-set(t)))
b=bounds(list(B0)); moved={k:(B0[k],b.get(k)) for k in B0 if b.get(k)!=B0[k]}; print('others changed:',moved)
res={}
for f,v in S['new'].items():
    i=infos([v['id']])[v['id']]; print(f,v['id'],i['name'],i['worldX'],i['worldY'],i['width'],i['height'])
    out=f"paper/{f[:-5]}@2x.png"; export(v['id'],out)
    a=Image.open(out).convert('RGB'); c2=Image.open(f"check/{f[:-5]}.png").convert('RGB')
    if a.size!=c2.size: print('  SIZE',a.size,c2.size); w,h=min(a.size[0],c2.size[0]),min(a.size[1],c2.size[1]); a2,c3=a.crop((0,0,w,h)),c2.crop((0,0,w,h))
    else: a2,c3=a,c2
    d=ImageChops.difference(a2,c3).convert('L'); px=sum(1 for p in d.getdata() if p>24); tot=a2.size[0]*a2.size[1]
    bb=d.point(lambda p:255 if p>24 else 0).getbbox()
    print('  size',a.size,'check',c2.size,'diff px >24:',px,f'{100*px/tot:.2f}%','bbox',bb)
    d.point(lambda p:255 if p>24 else 0).save(f"paper/{f[:-5]}-diff.png")
