import io, json, mcp
from PIL import Image, ImageCms
F="01M4XB1NAX45Y7V9FT3DQMTQK1"
srgb=ImageCms.createProfile("sRGB")
def load(p):
    im=Image.open(p); prof=ImageCms.ImageCmsProfile(io.BytesIO(im.info["icc_profile"]))
    return ImageCms.profileToProfile(im.convert("RGB"),prof,srgb,outputMode="RGB"), im.getchannel("A")
def diff(n,box=None):
    (a,aa),(b,ba)=load(f"before/{n}.png"),load(f"after/{n}.png")
    if box: a,b,aa,ba=[x.crop(box) for x in (a,b,aa,ba)]
    pa,pb,qa,qb=a.load(),b.load(),aa.load(),ba.load()
    return sum(1 for y in range(a.size[1]) for x in range(a.size[0]) if pa[x,y]!=pb[x,y] or qa[x,y]!=qb[x,y])
for n in ["card-leader-a2OSA","card-leader-a2OSC","card-leader-a2OSD","card-leader-a2OSE","roster"]: print(n, diff(n))
c=mcp.C(); t=lambda r:"".join(x.get("text","") for x in r["content"] if x.get("type")=="text")
def info(i): s=t(c.tool("get_node_info",{"fileId":F,"nodeId":i})); return json.loads(s[s.index('}}{')+2:])
r=info("a2OS6"); tot=0; W,H=r["width"],r["height"]; mask=Image.new("L",(int(W),int(H)),0)
for cid in r["childIds"]:
    d=info(cid); x0,y0=int(round(d["worldX"]-r["worldX"])),int(round(d["worldY"]-r["worldY"]))
    box=(x0,y0,x0+int(d["width"]),y0+int(d["height"])); mask.paste(255,box)
    n=diff("roster",box); tot+=n; print(cid,d["name"],box,n)
print("cells total",tot)
(a,aa),(b,ba)=load("before/roster.png"),load("after/roster.png")
pa,pb,qa,qb,m=a.load(),b.load(),aa.load(),ba.load(),mask.load()
print("outside cells", sum(1 for y in range(a.size[1]) for x in range(a.size[0]) if not m[x,y] and (pa[x,y]!=pb[x,y] or qa[x,y]!=qb[x,y])))
