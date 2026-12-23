import sys;sys.path.insert(0,'/tmp/all')
from draw import *
import time
from multiprocessing import Pool
try: from leaders import OPT
except ImportError: OPT={}
OPT=dict(OPT)
def one(k,force=False):
    if k=='VessaLisk' and not force: v=load(k); return k,v,{}
    v,i=draw(k,dbg=True,**OPT.get(k,{})); return k,reduce(v),i.get('eyes',{})
def crop(k):
    r=R[k]; im=Image.open(r['f']).convert('RGB'); return im.crop((round(r['left']),round(r['top']),round(r['left']+r['W']),round(r['top']+r['W']*.6)))
if __name__=='__main__':
    ks=[a for a in sys.argv[2:]]; 
    with Pool(3) as p: res=p.map(one,ks)
    n=len(ks); cols=2; Z=8
    # head close-ups: old, new, painting; then full card new at 2x
    hw,hh=41,41
    o=Image.new('RGB',(cols*(3*hw*6+250),((n+1)//2)*(hh*6+6)),(40,40,44))
    for i,(k,v,e) in enumerate(res):
        x,y=(i%2)*(3*hw*6+250),(i//2)*(hh*6+6)
        if R[k]['lm']: cx=np.mean([(q[0]-R[k]['left'])*120/R[k]['W'] for q in R[k]['lm']]); 
        else: cx=58
        bx=int(cx-hw/2); by=1
        for j,q in enumerate([flat(load(k)),flat(v)]): o.paste(q.crop((bx,by,bx+hw,by+hh)).resize((hw*6,hh*6),0),(x+j*hw*6,y))
        o.paste(crop(k).resize((720,432),3).crop((bx*6,by*6,(bx+hw)*6,(by+hh)*6)),(x+2*hw*6,y))
        o.paste(flat(v).resize((240,144),0),(x+3*hw*6+4,y)); o.paste(flat(load(k)).resize((120,72),0),(x+3*hw*6+4,y+150)); o.paste(flat(v),(x+3*hw*6+126,y+150))
        np.save(f'/tmp/all/v-{k}.npy',v); print(k,e)
    o.save(sys.argv[1])
