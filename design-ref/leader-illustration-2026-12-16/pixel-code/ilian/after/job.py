import json, sys, shutil
import mcp
mcp.READ_ONLY |= {"get_jsx_component","write_jsx_component"}
F="01M4XB1NAX45Y7V9FT3DQMTQK1"; P="p-3-1"
NODES={"a2OS6":"roster","a2OSA":"card-leader-a2OSA","a2OSC":"card-leader-a2OSC","a2OSD":"card-leader-a2OSD","a2OSE":"card-leader-a2OSE"}
c=mcp.C()
def text(r): return "".join(x.get("text","") for x in r["content"] if x.get("type")=="text")
def code():
    t=text(c.tool("get_jsx_component",{"fileId":F,"componentId":"Ca3"})); return t[t.index("// Drawn entirely"):]
def export(stage):
    t=text(c.tool("export",{"fileId":F,"pageId":P,"nodes":{k:[{"format":"png","scale":"1x"}] for k in NODES}}))
    for e in json.loads(t[t.index('{"exports"'):])["exports"]: shutil.copy(e["filePath"], f"{stage}/{NODES[e['nodeId']]}.png")
def block(key,obj): return '  "%s": '%key + "\n".join("  "+l.lstrip() if l.strip() else l for l in json.dumps(obj,indent=1).splitlines()).lstrip()+",\n"
st=sys.argv[1]
if st=="before": open("before/Ca3-LeaderIllustration.tsx","w").write(code()); export("before")
elif st=="apply":
    src=open("before/Ca3-LeaderIllustration.tsx").read(); assert code()==src, "live code changed since backup"
    new=json.load(open("IlianVenia.json")); assert list(new)==["IlianVenia"]
    a=src.index('  "IlianVenia": {'); b=src.index('  "QuintusFerro": {')
    out=src[:a]+block("IlianVenia",new["IlianVenia"])+src[b:]
    open("after/Ca3-LeaderIllustration.tsx","w").write(out)
    print(text(c.tool("write_jsx_component",{"fileId":F,"componentId":"Ca3","jsx":out}))[:300])
    assert code()==out; print("readback identical")
elif st=="reapply":
    src=open("after/Ca3-LeaderIllustration.tsx").read(); assert code()==src, "live code is not the first swap"
    new=json.load(open("IlianVenia.json")); assert list(new)==["IlianVenia"]
    a=src.index('  "IlianVenia": {'); b=src.index('  "QuintusFerro": {')
    out=src[:a]+block("IlianVenia",new["IlianVenia"])+src[b:]
    open("after/Ca3-LeaderIllustration.tsx","w").write(out)
    print(text(c.tool("write_jsx_component",{"fileId":F,"componentId":"Ca3","jsx":out}))[:200])
    assert code()==out; print("readback identical")
elif st=="after": export("after")
