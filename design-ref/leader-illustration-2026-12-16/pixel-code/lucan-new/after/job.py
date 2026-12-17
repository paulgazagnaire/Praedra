import json, sys, re, shutil, os
import mcp
mcp.READ_ONLY |= {"get_jsx_component","write_jsx_component"}
F="01M4XB1NAX45Y7V9FT3DQMTQK1"; P="p-3-1"
c=mcp.C()
def text(r): return "".join(x.get("text","") for x in r["content"] if x.get("type")=="text")
def code():
    t=text(c.tool("get_jsx_component",{"fileId":F,"componentId":"Ca3"}))
    i=t.index("// Drawn entirely"); return t[i:]
def export(stage):
    r=c.tool("export",{"fileId":F,"pageId":P,"nodes":{"a2OS6":[{"format":"png","scale":"1x"}],"a2OS9":[{"format":"png","scale":"1x"}]}})
    t=text(r); print(t)
    d=json.loads(t[t.index('{"exports"'):])
    for e in d["exports"]:
        n={"a2OS6":"roster","a2OS9":"card-lucan-city"}[e["nodeId"]]
        shutil.copy(e["filePath"], f"{stage}/{n}.png")
stage=sys.argv[1]
if stage=="before":
    open("before/Ca3-LeaderIllustration.tsx","w").write(code()); export("before")
elif stage=="apply":
    src=open("before/Ca3-LeaderIllustration.tsx").read()
    assert code()==src, "live code changed since backup"
    new=json.load(open("LucanMordant.json"))
    a=src.index('  "LucanMordant": {'); b=src.index('  "DecimusVaro": {')
    old=src[a:b]
    body=json.dumps(new,indent=2).replace("\n  ","\n  ")
    # match the file's flat 2-space style
    body="\n".join("  "+l.lstrip() if l.strip() else l for l in json.dumps(new,indent=1).splitlines())
    rep='  "LucanMordant": '+body.lstrip()+",\n"
    out=src[:a]+rep+src[b:]
    open("after/Ca3-LeaderIllustration.tsx","w").write(out)
    r=c.tool("write_jsx_component",{"fileId":F,"componentId":"Ca3","jsx":out}); print(text(r)[:500])
    assert code()==out, "readback differs"
    print("readback identical")
elif stage=="after":
    export("after")
