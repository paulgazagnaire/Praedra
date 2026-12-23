import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
from dec import P,AL
from itertools import groupby
from functools import partial
def enc(v):
    pal=[];rows=[]
    for y in range(72):
        cs=[]
        for x in range(120):
            if v[y,x,3]==0: cs.append('_'); continue
            h='#%02X%02X%02X'%tuple(v[y,x,:3])
            if h not in pal: pal.append(h)
            cs.append(AL[pal.index(h)])
        rows.append(''.join(k+(str(n) if n>1 else '') for k,n in ((k,len(list(g))) for k,g in groupby(cs))))
    return pal,'/'.join(rows)
if __name__=='__main__':
    raw_=open(P).read(); end='\n' if raw_.endswith('\n') else ''; d=json.loads(raw_); ks=list(d['leader'])
    with Pool(4) as p: res=p.map(partial(one,force=True),ks)
    for k,v,_ in res:
        assert os.path.exists(f'/tmp/all/m-{k}.png'),k
        pal,rows=enc(v); e=dict(d['leader'][k],pal=pal,rows=rows); assert len(pal)<=52 and (dec(e)==v).all(),k; d['leader'][k]=e; np.save(f'/tmp/all/v-{k}.npy',v)
    open(P,'w').write(json.dumps(d,separators=(',',':'),ensure_ascii=raw_.isascii())+end); print(len(ks),len(raw_),os.path.getsize(P))
