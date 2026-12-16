# Dissolve the straight cuts where a reference-sheet panel chopped the shoulders: Bayer 4x4 fade over 8 px.
import sys, glob, os, numpy as np
from PIL import Image
B=np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])/16+1/32
def fade(path, left, right, width=8):
    a=np.array(Image.open(path).convert('RGBA')); m=a[...,3]>0
    xs=np.nonzero(m.any(0))[0]; L,R=xs.min(),xs.max()
    for y in range(a.shape[0]):
        for side,edge,on in ((1,L,left),(-1,R,right)):
            if not on or not m[y,edge]: continue
            for k in range(width):
                x=edge+side*k; t=(k+0.5)/width
                if m[y,x] and B[y%4,x%4]>t: a[y,x,3]=0
    Image.fromarray(a).save(path)
if __name__=='__main__':
    for p,l,r in [l.split() for l in sys.stdin.read().strip().splitlines()]: fade(p,l=='1',r=='1')
