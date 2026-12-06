# READ ONLY export of Paul's frame "Refined card - test paul" (1S0M-0, page UIs---V2--human) and the "Refined card / after"
# frames for comparison. Only read-only Paper tools (mcp.C.tool asserts it). Nothing in Paper is changed.
import json,os,sys,shutil,re
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
from mcp import C
F="01M4XB1NAX45Y7V9FT3DQMTQK1"; P="p-3-1"
OUT=os.path.dirname(HERE)
c=C()
def texts(r): return [x["text"] for x in r["content"] if x.get("type")=="text"]
def pl(r): return json.loads(texts(r)[-1])
def raw(r): return "\n".join(texts(r)[1:])
def w(p,s): open(p,"w").write(s)
def export(nid,scale,dest,fmt="png"):
    r=c.tool("export",{"fileId":F,"pageId":P,"nodes":{nid:[{"format":fmt,"scale":scale}]}})
    ex=pl(r).get("exports",[])
    if ex and ex[0].get("filePath") and os.path.exists(ex[0]["filePath"]):
        shutil.move(ex[0]["filePath"],dest); return "ok"
    return raw(r)[:300]
TARGETS=[("1S0M-0","refined-test-paul",("2x","4x")),("1RWN-0","compare-refined-after-1RWN-0",("2x",)),("1R41-0","compare-refined-after-1R41-0",("2x",))]
os.makedirs(f"{OUT}/img",exist_ok=True); os.makedirs(f"{OUT}/compare",exist_ok=True)
for ROOT,FR,scales in TARGETS:
    D=OUT if ROOT=="1S0M-0" else f"{OUT}/compare"
    nodes={}; order=[]
    def walk(nid,dep):
        ni=pl(c.tool("get_node_info",{"fileId":F,"nodeId":nid})); ni["_depth"]=dep; nodes[nid]=ni; order.append(nid)
        for ch in ni.get("childIds") or []: walk(ch,dep+1)
    walk(ROOT,0)
    cs={}
    for i in range(0,len(order),40): cs.update(pl(c.tool("get_computed_styles",{"fileId":F,"nodeIds":order[i:i+40]}))["styles"])
    imgs={}
    for n in order:
        m=re.search(r'url\(([^)]+)\)',json.dumps(cs.get(n,{})))
        if m: imgs[n]=m.group(1).strip('"\'')
    def build(n):
        x=nodes[n]; s=cs.get(n,{})
        return {"id":n,"name":x["name"],"type":x["component"],"x":x["x"],"y":x["y"],"worldX":x["worldX"],"worldY":x["worldY"],
            "width":x["width"],"height":x["height"],"visible":x["isVisible"],"text":x.get("textContent"),
            "imageFill":imgs.get(n),"styles":s,"children":[build(ch) for ch in x.get("childIds") or []]}
    pre=FR if ROOT!="1S0M-0" else ""
    nm=lambda b: f"{D}/{pre+'-' if pre else ''}{b}"
    w(nm("tree.json"),json.dumps(build(ROOT),indent=1,ensure_ascii=False))
    w(nm("styles.json"),json.dumps({n:{"name":nodes[n]["name"],**cs.get(n,{})} for n in order},indent=1,ensure_ascii=False))
    w(nm("text-styles.json"),json.dumps({n:{"name":nodes[n]["name"],"text":nodes[n].get("textContent"),**cs.get(n,{})} for n in order if nodes[n]["component"]=="Text"},indent=1,ensure_ascii=False))
    w(nm("jsx.txt"),raw(c.tool("get_jsx",{"fileId":F,"nodeId":ROOT,"format":"inline-styles","includeNodeIds":True})))
    ts=pl(c.tool("get_tree_summary",{"fileId":F,"nodeId":ROOT,"depth":30}))
    w(nm("tree.txt"),ts.get("summary","")+("\n[TRUNCATED] "+ts.get("truncatedMessage","") if ts.get("truncated") else ""))
    for sc in scales: print(FR,sc,export(ROOT,sc,f"{D}/{FR}@{sc}.png"),flush=True)
    for n in imgs: print("img",n,export(n,"4x",f"{OUT}/img/{n}@4x.png"),flush=True)
    if ROOT=="1S0M-0":
        svgs=[n for n in order if nodes[n]["component"] in ("SVG","Svg","Vector") or nodes[n]["name"].startswith("icon-")]
        for n in svgs:
            w(f"{OUT}/img/{n}-{nodes[n]['name']}.jsx.txt",raw(c.tool("get_jsx",{"fileId":F,"nodeId":n,"format":"inline-styles","includeNodeIds":True})))
            print("icon",n,nodes[n]["name"],export(n,"8x",f"{OUT}/img/{n}-{nodes[n]['name']}@8x.png"),flush=True)
        info={k:nodes[ROOT].get(k) for k in ("id","name","width","height","worldX","worldY","parentId")}
        w(f"{OUT}/node.json",json.dumps(info,indent=1))
    json.dump({"order":order,"nodes":nodes,"imgs":imgs},open(f"{HERE}/{FR}-raw.json","w"),indent=1,ensure_ascii=False)
    print(FR,len(order),"nodes",len(imgs),"image fills",flush=True)
print("DONE",flush=True)
