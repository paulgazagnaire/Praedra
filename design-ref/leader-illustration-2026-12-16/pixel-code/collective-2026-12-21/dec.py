import json,re,numpy as np
from PIL import Image
P='/tmp/pr/godot/art/leaders/leader-pictures.json'
AL='abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ'
def dec(p):
    g=np.zeros((72,120,4),np.uint8)
    for y,row in enumerate(p['rows'].split('/')):
        x=0
        for c,n in re.findall(r'([A-Za-z_])(\d*)',row):
            n=int(n) if n else 1
            if c!='_':
                h=p['pal'][AL.index(c)].lstrip('#'); g[y,x:x+n]=[*(int(h[i:i+2],16) for i in (0,2,4)),255]
            x+=n
    return g
def load(k): return dec(json.load(open(P))['leader'][k])
def flat(g):
    b=Image.new('RGBA',(120,72),(12,15,23,255)); b.alpha_composite(Image.fromarray(g)); return b.convert('RGB')
