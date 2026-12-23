cd /tmp/all; ks=($(python3 -c "import json;print(*json.load(open('/tmp/all/reg.json')))")); for i in $@; do /tmp/rbg/bin/python sheet.py /tmp/all/b$i.png ${ks[@]:$((i*8)):8} > b$i.txt; done
