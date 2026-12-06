import json, os, re, sys, shutil
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); os.chdir(HERE)
from mcp import C
F='01M4XB1NAX45Y7V9FT3DQMTQK1'; PAGE='p-3-1'; ROOT='root_node_p-3-1'
c=C()
def call(n,a):
    r=c.rpc('tools/call',{'name':n,'arguments':a}); t=[x.get('text','') for x in r['content'] if x.get('type')=='text']
    if r.get('isError'): raise RuntimeError(n+': '+'\n'.join(t)[:1500])
    return t
def last(n,a): return json.loads(call(n,a)[-1])
def infos(ids):
    out={}
    for i in range(0,len(ids),100): out.update({n['id']:n for n in last('get_node_info',{'fileId':F,'nodeIds':ids[i:i+100]})['nodes']})
    return out
def tops():
    r=last('get_tree_summary',{'fileId':F,'nodeIds':[ROOT],'depth':1})['summaries'][0]
    assert not r.get('truncated'), r.get('truncatedMessage')
    return re.findall(r'^  \S+ ".*?" \(([^()\s]+)\)',r['summary'],re.M)
def bounds(ids): return {k:[v['worldX'],v['worldY'],v['width'],v['height']] for k,v in infos(ids).items()}
def export(node,out,scale='2x'):
    ex=last('export',{'fileId':F,'pageId':PAGE,'nodes':{node:[{'format':'png','scale':scale}]}}).get('exports',[])
    shutil.move(ex[0]['filePath'],out); return out
