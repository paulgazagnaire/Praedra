import sys;sys.path.insert(0,'/tmp/all')
from sheet import *
ks=sys.argv[2:]
if __name__=='__main__':
    with Pool(3) as p: res=p.map(one,ks)
    o=Image.new('RGB',(3*660,((len(ks)+2)//3)*(2*0+182)),(40,40,44))
    for i,(k,v,e) in enumerate(res):
        np.save(f'/tmp/all/v-{k}.npy',v)
        P=[((R[k]['lm'][j][0]-R[k]['left'])*120/R[k]['W'],(R[k]['lm'][j][1]-R[k]['top'])*120/R[k]['W']) for j in (468,473)]
        cx,cy=np.mean(P,0); bx,by=int(cx-13),int(cy-7); x,y=(i%3)*660,(i//3)*182
        o.paste(flat(v).crop((bx,by,bx+27,by+15)).resize((324,180),0),(x,y))
        o.paste(crop(k).resize((1440,864),3).crop((bx*12,by*12,bx*12+324,by*12+180)),(x+328,y)); print(i,k,[(q["w"],q["op"],q["dia"]) for q in e.values()],len(np.unique(v[v[...,3]>0][:,:3],axis=0)))
    o.save(sys.argv[1])
