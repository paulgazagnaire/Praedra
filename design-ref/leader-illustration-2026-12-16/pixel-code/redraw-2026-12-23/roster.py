import sys;sys.path.insert(0,'/tmp/all');sys.path.insert(0,'/tmp')
import json,numpy as np
from PIL import Image
from dec import dec
new=json.load(open('/tmp/pr/godot/art/leaders/leader-pictures.json')); old=json.load(open('/tmp/all/old-pictures.json'))
bg=dec(new['setting']['Office'])[...,:3].astype(float); a=np.zeros(72); a[40:]=np.linspace(0,.6,32); bg*=1-a[:,None,None]
def card(d,k):
    v=dec(d['leader'][k]); g=bg.copy(); m=v[...,3]>0; g[m]=v[m][:,:3]; return Image.fromarray(g.astype(np.uint8)).resize((240,144),0)
ks=list(new['leader']); mode=sys.argv[1]; out=sys.argv[2]; ks=sys.argv[3:] or ks
if mode=='new':
    n=8; o=Image.new('RGB',(n*248+8,-(-len(ks)//n)*152+8),(12,15,23))
    for i,k in enumerate(ks): o.paste(card(new,k),(8+i%n*248,8+i//n*152))
else:
    n=4; o=Image.new('RGB',(n*504+8,-(-len(ks)//n)*152+8),(12,15,23))
    for i,k in enumerate(ks): x,y=8+i%n*504,8+i//n*152; o.paste(card(old,k),(x,y)); o.paste(card(new,k),(x+242,y))
o.save(out); print(o.size)
