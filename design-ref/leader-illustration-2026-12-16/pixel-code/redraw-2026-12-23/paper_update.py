#!/usr/bin/env python3
"""Paper update, all 65 leader portraits redrawn (2026-12-23).
usage: paper_update.py <Ca3 code in> <Ca4 code in> <Ca3 code out> <Ca4 code out>
Reads leaders.json beside this file ({key: {w,h,pal,rows}} = the game's pictures). Never retype the pixel data."""
import json, os, re, sys

here = os.path.dirname(os.path.abspath(__file__))
art = json.load(open(os.path.join(here, 'leaders.json')))
ca3, ca4 = open(sys.argv[1]).read(), open(sys.argv[2]).read()

# CardLeader: the option list is the order and the labels; the overlay components go away.
opts = re.search(r"\* @option CassiaRavilla .*?\*/\n\s*leader\?: [^;]*;", ca4, re.S).group(0)
keys = re.findall(r"@option (\S+) ", opts)
assert len(keys) == 65 and set(keys) == set(art), (len(keys), set(keys) ^ set(art))
new4 = ''.join(l for l in ca4.splitlines(True) if not re.match(r"import \w+ from 'paper:components/Cb", l))
new4 = re.sub(r"// 2026-12-21: leaders painted.*?(?=const NAMES)", "// 2026-12-23: every portrait is in LeaderIllustration again (all redrawn).\n", new4, flags=re.S)
new4 = re.sub(r"const NEWER = .*?;\nconst ILLUSTRATION_KEY = .*?;\n", "", new4)
new4 = re.sub(r"  const newer = .*?;\n  const illustrationLeader = .*?;\n", "", new4)
new4 = new4.replace("onMission || newer ?", "onMission ?").replace("leader={illustrationLeader}", "leader={leader}")
new4 = re.sub(r"      \{newer \? \(\n.*?\n      \) : null\}\n", "", new4, count=1, flags=re.S)
assert not re.search(r"newer|NEWER|ILLUSTRATION_KEY|illustrationLeader|components/Cb", new4)
assert "leader={leader} setting={setting} shade={60}" in new4 and '$id="c">{name}</div>' in new4

# LeaderIllustration: same option list, new pictures, settings untouched.
new3 = re.sub(r"\* @option CassiaRavilla .*?\*/\n\s*leader\?: [^;]*;", lambda m: opts, ca3, count=1, flags=re.S)
a = new3.index("const ART = ") + len("const ART = ")
old, end = json.JSONDecoder().raw_decode(new3, a)
data = "{\n\"leader\": {\n" + ",\n".join(json.dumps(k) + ": " + json.dumps(art[k], separators=(',', ':')) for k in keys)
data += "\n},\n\"setting\": {\n" + ",\n".join(json.dumps(k) + ": " + json.dumps(v, separators=(',', ':')) for k, v in old["setting"].items()) + "\n}\n}"
back = json.loads(data)
assert back["setting"] == old["setting"] and back["leader"] == art and list(back["leader"]) == keys
new3 = new3[:a] + data + new3[end:]
for s in (new3, new4):
    assert not re.search(r"data:|https?:|<img|url\(", s)
open(sys.argv[3], 'w').write(new3); open(sys.argv[4], 'w').write(new4)
print('ok', len(ca3), '->', len(new3), '|', len(ca4), '->', len(new4))
