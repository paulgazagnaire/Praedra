# Creates 3 new artboards from the fragments. Never touches existing nodes.
from common import *
from html.parser import HTMLParser
if os.path.exists('state.json'): raise SystemExit('state.json exists: already ran')
IDX=json.load(open('index.json')); POS=[(1185,8424),(1665,8424),(2145,8424),(2625,8424)]
log={'top_count_before':len(tops()),'new':{}}
def save(): json.dump(log,open('state.json','w'),indent=1)
save()
def css(style):
    st={}
    for kv in style.split(';'):
        if ':' in kv: k,v=kv.split(':',1); st[re.sub(r'-(\w)',lambda q:q.group(1).upper(),k.strip())]=v.strip()
    return st
class PX(HTMLParser):
    def __init__(s): super().__init__(); s.px=[]
    def handle_starttag(s,tag,a):
        a=dict(a)
        if a.get('layer-name')=='px': s.px.append(css(a.get('style','')))
for e,(x,y) in zip(IDX,POS):
    html=open(e['file']).read(); m=re.match(r'<div layer-name="([^"]*)" style="([^"]*)">',html); assert m and html.rstrip().endswith('</div>')
    import html as H; name=H.unescape(m.group(1)); assert name==e['name'],(name,e['name'])
    st=css(m.group(2)); st.pop('height',None); st['width']='400px'
    inner=html[m.end():html.rstrip().rfind('</div>')]
    a=last('create_artboard',{'fileId':F,'pageId':PAGE,'name':name,'styles':{**st,'height':'1000px'}})
    aid=a.get('id') or a.get('nodeId') or a.get('artboardId'); assert aid, a
    log['new'][e['file']]={'id':aid}; save()
    call('update_styles',{'fileId':F,'updates':[{'nodeIds':[aid],'styles':{'left':f'{x}px','top':f'{y}px'}}]})
    call('write_html',{'fileId':F,'targetNodeId':aid,'mode':'insert-children','html':inner})
    call('update_styles',{'fileId':F,'updates':[{'nodeIds':[aid],'styles':{'height':'fit-content'}}]})
    p=PX(); p.feed(html)
    order=[]; nodes={}
    def walk(n):
        i=infos([n])[n]; nodes[n]=i; order.append(n)
        for ch in i.get('childIds') or []: walk(ch)
    walk(aid)
    pxn=[n for n in order if nodes[n]['name']=='px']
    log['new'][e['file']].update({'px_html':len(p.px),'px_paper':len(pxn),'nodes':len(order)}); save()
    assert len(pxn)==len(p.px),(len(pxn),len(p.px))
    ups=[{'nodeIds':[n],'styles':{k:s[k] for k in ('position','left','top','width','height','backgroundColor') if k in s}} for n,s in zip(pxn,p.px)]
    for i in range(0,len(ups),50): call('update_styles',{'fileId':F,'updates':ups[i:i+50]})
    print(e['file'],aid,log['new'][e['file']],flush=True)
call('finish_working_on_nodes',{'fileId':F})
print('DONE')
