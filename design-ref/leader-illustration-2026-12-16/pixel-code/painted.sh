#!/bin/bash
# usage: painted.sh <slug> <ArtKey>   e.g. ilian-venia IlianVenia
set -e; S=$1; K=$2; D=/tmp/p-$S; mkdir -p $D
cp /mnt/project-files/praedra/art/portraits/painted-2026-12-17/$S-portrait.jpg $D/src.img
/tmp/rbg/bin/python -c "
from rembg import remove,new_session; from PIL import Image
remove(Image.open('$D/src.img').convert('RGB'),session=new_session('birefnet-portrait')).save('$D/cut.png')" 2>&1 | tail -1
/tmp/rbg/bin/python - <<PY
import sys; sys.path[:0]=['/tmp/pxcode','/tmp/cassia','/tmp/bg','/tmp/leaders']
import numpy as np
from PIL import Image
import color as C, color2 as K, crop as CR, fade as F
tone=dict(shadow=(0.78,0.92,1.30),light=(1.03,1.0,0.95)); C.SRC='$D/cut.png'
def render(c):
    C.CROP=c; im,pal=K.render(n=14,gamma=0.8,sat=1.15,tone=tone); return im
c,im,m=CR.crop_for('$D/cut.png',render); print('crop',c,m)
im.save('$D/v.png'); a=np.array(im)[...,3]>0; xs=np.nonzero(a.any(0))[0]
F.fade('$D/v.png',xs.min()==0,xs.max()==119)
PY
