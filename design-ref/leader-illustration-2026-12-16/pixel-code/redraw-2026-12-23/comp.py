import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
from dec import P
d=json.load(open(P)); st={k:dec(v) for k,v in d['setting'].items()}; print(list(st))
ks=['CassiaRavilla','LucanMordant','TulliaCinnabar','Nobody','Jackdaw','Gran','Ledger','VessaLisk']; ss=['ShipWindow','City','Office','Hospital']
o=Image.new('RGB',(8*242,4*146))
for j,b in enumerate(ss):
    for i,k in enumerate(ks):
        g=st[b][...,:3].astype(float).copy(); a=np.zeros(72); a[40:]=np.linspace(0,.6,32); g*=1-a[:,None,None]
        v=np.load(f'/tmp/all/v-{k}.npy') if k!='VessaLisk' else load(k); m=v[...,3]>0; g[m]=v[m][:,:3]
        o.paste(Image.fromarray(g.astype(np.uint8)).resize((240,144),0),(i*242,j*146))
o.save('/tmp/all/comp.png')
