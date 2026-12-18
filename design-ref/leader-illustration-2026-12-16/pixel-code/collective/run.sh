#!/bin/bash
for s in $(python3 -c "import json;print(' '.join(o['slug'] for o in json.load(open('/tmp/coll/list.json'))))"); do
  f=$(ls /tmp/coll/src/$s.* | head -1)
  [ -f /tmp/p-c-$s/v.png ] && continue
  SRC=$f bash /tmp/pxcode/painted-src.sh c-$s X > /tmp/coll/log-$s.txt 2>&1 && echo "$s $(tail -1 /tmp/coll/log-$s.txt)" >> /tmp/coll/done.txt || echo "$s FAIL" >> /tmp/coll/done.txt
done
echo ALLDONE >> /tmp/coll/done.txt
