import json,sys,numpy as np,onnxruntime as ort,os,time,resource
from PIL import Image
R=json.load(open('/tmp/all/reg.json'))
so=ort.SessionOptions(); so.enable_cpu_mem_arena=False; so.enable_mem_pattern=False; so.intra_op_num_threads=4
s=ort.InferenceSession('/tmp/all/birefnet.onnx',so,providers=['CPUExecutionProvider']); print('loaded',flush=True)
for k in R:
    f=f'/tmp/all/m-{k}.png'
    if os.path.exists(f): continue
    t=time.time(); im=Image.open(R[k]['f']).convert('RGB'); a=np.asarray(im.resize((1024,1024),Image.LANCZOS),np.float32)/255
    a=((a-[0.485,0.456,0.406])/[0.229,0.224,0.225]).transpose(2,0,1)[None].astype(np.float32)
    o=s.run(None,{s.get_inputs()[0].name:a})[0][0,0]; o=1/(1+np.exp(-o)) if o.min()<-0.01 or o.max()>1.01 else o
    o=(o-o.min())/(o.max()-o.min()); Image.fromarray((o*255).astype(np.uint8)).resize(im.size,Image.LANCZOS).save(f); print(k,round(time.time()-t),resource.getrusage(resource.RUSAGE_SELF).ru_maxrss//1024,flush=True)
print('ALLDONE',flush=True)
