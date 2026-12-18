#!/bin/bash
# usage: newleader.sh <slug> <Key> <First> <Last> <PrevKey> <prev-slug> <TitleWithRank> <folder> <tmpl-folder> <TmplKey> <TmplFirst> <TmplLast>
set -e; S=$1; K=$2; F=$3; L=$4; PK=$5; PS=$6; T=$7; N=$8; TN=$9; TK=${10}; TF=${11}; TL=${12}
/tmp/pxcode/painted.sh $S $K; D=/tmp/p-$S; cd /tmp/pxcode
python3 - <<PY
from PIL import Image
import numpy as np
I='/mnt/project-files/praedra/specs/ui/leader-illustration-2026-12-16/img/'
bg=Image.open(I+'leader-bg-hand-office.png').convert('RGBA'); a=np.array(bg).astype(float)
for y in range(40,72): a[y,:,:3]*=1-0.6*(y-40)/32
bg=Image.fromarray(a.astype('uint8')); out=Image.new('RGBA',(3*124,72),(30,30,30,255))
for i,p in enumerate([I+'leader-portrait-cassia-ravilla.png',I+'leader-portrait-$PS.png','$D/v.png']):
    t=bg.copy(); t.alpha_composite(Image.open(p).convert('RGBA')); out.paste(t,(i*124,0))
out.resize((out.width*3,216),Image.NEAREST).save('$D/prev.png')
PY
python3 swap.py $D/v.png $K $D/$K.json; node test.js
python3 -c "
import json;from PIL import Image
g=json.load(open('grids.json'))['leader/$K'];px=Image.open('$D/v.png').convert('RGBA').load()
b=sum(g[y][x]!=(None if px[x,y][3]<128 else '#%02X%02X%02X'%px[x,y][:3]) for y in range(72) for x in range(120)); print('bad',b); assert b==0"
I=/mnt/project-files/praedra/specs/ui/leader-illustration-2026-12-16
cp $D/v.png $I/img/leader-portrait-$S.png; cp $D/prev.png $I/$S-new-portrait-preview.png
W=/tmp/claude-0/-home-user/479b698a-5f88-5373-a4a0-5399d9e0d33a/scratchpad/wt-portrait/design-ref/leader-illustration-2026-12-16/pixel-code
cd $W/../../..; git fetch -q origin claude/portrait-dither-1797455000; git merge -q --ff-only FETCH_HEAD
mkdir -p $W/$N; cp /tmp/pxcode/art.js $W/; cp $D/$K.json $W/$N/; cp $D/prev.png $W/$N/preview.png
python3 - <<PY
import re
s=open('$W/$TN/JOB.md').read()
s=re.sub(r'^# Job: .*', '# Job: add a NEW Hand leader, $T, to the leader dropdowns (Lore Master 2026-12-18: approved painted portrait)', s, count=1, flags=re.M)
s=re.sub(r'preview.png = .* on the office', 'preview.png = Cassia, previous leader, $F $L on the office', s)
s=s.replace('$TK','$K').replace('$TF\\\\n$TL','$F\\\\n$L').replace('label "$TF $TL"','label "$F $L"')
s=re.sub(r"after [A-Za-z0-9]+[.]","after $PK.",s)
s=s.replace('2026-12-18-$TN','2026-12-18-$N').replace('pixel-code/$TN/','pixel-code/$N/')
import os
slug_t=[l for l in s.splitlines() if l.startswith('Source:')][0]
s=re.sub(r'painted-2026-12-17/[a-z0-9-]+-portrait.jpg','painted-2026-12-17/$S-portrait.jpg',s)
open('$W/$N/JOB.md','w').write(s)
PY
grep -n "after\|label\|\\\\n\|Source\|Job" $W/$N/JOB.md
git add -A design-ref/leader-illustration-2026-12-16/pixel-code; git commit -qm "Leader illustration: new Hand leader $F $L (design reference)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01RwVwUS24nZcz9fmgeb6wTB"
for i in 1 2 3 4; do git push -q origin HEAD:claude/portrait-dither-1797455000 2>/dev/null && break; sleep $((i*2)); done; git log --oneline -1
