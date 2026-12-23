import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
V=eval(sys.argv[3]); k=sys.argv[2]; bg=dec(json.load(open('old-pictures.json'))['setting']['Office'])[...,:3]
def comp(v): g=bg.copy(); m=v[...,3]>0; g[m]=v[m][:,:3]; return Image.fromarray(g)
c=[comp(load(k))]+[comp(draw(k,**{**OPT.get(k,{}),**q})) for q in V]+[crop(k).resize((960,576),Image.LANCZOS)]
o=Image.new('RGB',(len(c)*400,730),(12,15,23))
for i,g in enumerate(c):
    f=g.width//120; o.paste(g.crop((36*f,4*f,80*f,54*f)).resize((396,450),0 if f==1 else 3),(i*400,0)); o.paste(g.resize((360,216),0 if f==1 else 3),(i*400,460))
o.save(sys.argv[1])
