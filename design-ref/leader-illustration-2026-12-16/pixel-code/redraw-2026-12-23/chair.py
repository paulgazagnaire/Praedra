import sys,subprocess;sys.path.insert(0,'/tmp/all')
from sheet import *
k=sys.argv[2]; V=eval(sys.argv[3]); O=json.load(open('old-pictures.json')); bg=dec(O['setting']['Office'])[...,:3]
v1=json.loads(subprocess.check_output(['git','-C','/tmp/pr','show','eaf7c86:godot/art/leaders/leader-pictures.json']))['leader']
def comp(v): g=bg.copy(); m=v[...,3]>0; g[m]=v[m][:,:3]; return Image.fromarray(g)
def st(v): L=lab(v[...,:3][v[...,3]>0])[:,0]; return [round(float(x),2) for x in np.percentile(L,[2,10,25,50,75,90,98])]+[round(float(L.std()),3)]
vs=[dec(O['leader'][k]),dec(v1[k]),load(k)]+[draw(k,**{**OPT.get(k,{}),**q}) for q in V]
for n,v in zip(['old','v1','v4']+['try']*9,vs): print(n,st(v))
o=Image.new('RGB',(len(vs)*370+370,72*5+220),(12,15,23))
for i,v in enumerate(vs): g=comp(v); o.paste(g.crop((22,0,95,72)).resize((365,360),0),(i*370,0)); o.paste(g.resize((360,216),0),(i*370,364))
g=crop(k).resize((600,360),Image.LANCZOS); o.paste(g.crop((110,0,475,360)),(len(vs)*370,0)); o.save(sys.argv[1])
