# Paul 2026-12-06: "In the 'All game icons - calm colours - 2026-11-28' frame ... I need two more pixel-art icons same as those"
# (Heroicons arrow-down-right and arrow-up-right). Adds two cells after 'cell-Arrow left, off' in the section
# 'Window buttons, seals and pixel arrows', exactly as write.py built the other cells. Backs the frame up first.
# Only ever creates nodes inside that one row; nothing else is moved or changed.
import json, os, re, sys, shutil
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from mcp import C
F = '01M4XB1NAX45Y7V9FT3DQMTQK1'; PAGE = 'root_node_p-3-1'
J = json.load(open(os.path.join(HERE, 'job.json'))); c = C(); log = {}
def call(n, a):
    r = c.rpc('tools/call', {'name': n, 'arguments': a})
    t = [x.get('text', '') for x in r['content'] if x.get('type') == 'text']
    if r.get('isError'): raise RuntimeError(n + ': ' + '\n'.join(t)[:1500])
    return t
def last(n, a): return json.loads(call(n, a)[-1])
def info(n): return last('get_node_info', {'fileId': F, 'nodeId': n})
def kids(n): return info(n).get('childIds') or []
def name(n): i = info(n); return i.get('name') or i.get('layerName') or ''
def save(): json.dump(log, open(os.path.join(HERE, 'add-log.json'), 'w'), indent=1)
def export(node, out):
    ex = last('export', {'fileId': F, 'nodes': {node: [{'format': 'png', 'scale': '2x'}]}}).get('exports', [])
    if ex and ex[0].get('filePath') and os.path.exists(ex[0]['filePath']): shutil.move(ex[0]['filePath'], os.path.join(HERE, out)); return 'ok'
    return 'no file'

# 1. the board, by name (get_tree_summary: get_children stops at 100 artboards)
tops = last('get_tree_summary', {'fileId': F, 'nodeId': PAGE, 'depth': 1})['summary']
ids = re.findall(r'^  (.*?) \(([^()\s]+)\) [\d.?]+×', tops, re.M)
board = [i for n, i in ids if J['board_name'] in n]
if len(board) != 1: raise RuntimeError(f'board found {len(board)} times')
board = board[0]; log['board'] = board

# 2. backup: export before anything changes, and the section's JSX
log['backup_png'] = export(board, 'before-sheet@2x.png')
sec = [k for k in kids(board) if name(k) == J['section']]
if len(sec) != 1: raise RuntimeError(f'section found {len(sec)} times')
sec = sec[0]
open(os.path.join(HERE, 'before-section-jsx.txt'), 'w').write('\n'.join(call('get_jsx', {'fileId': F, 'nodeId': sec, 'format': 'inline-styles', 'includeNodeIds': True})))
head, body = kids(sec)
row = None
for r in kids(body):
    if any(name(k) == J['after_cell'] for k in kids(r)): row = r
if not row: raise RuntimeError('row with ' + J['after_cell'] + ' not found')
cells_before = kids(row); log['row'] = row; log['cells_before'] = len(cells_before); save()
if any(name(k) in [x['cell_name'] for x in J['cells']] for k in cells_before): raise RuntimeError('arrows already there')
if name(cells_before[-1]) != J['after_cell']: raise RuntimeError('last cell is ' + name(cells_before[-1]))

# 3. each new cell, appended at the end of the row; then its pixels placed and its layers named (as write.py)
for cl in J['cells']:
    before = kids(row)
    call('write_html', {'fileId': F, 'targetNodeId': row, 'mode': 'insert-children', 'html': cl['html']})
    after = kids(row); new = [k for k in after if k not in before]
    if len(new) != 1 or after[-1] != new[0]: raise RuntimeError(f'append: {new}')
    cell = new[0]; tile, label = kids(cell); root = kids(tile)[0]; px = kids(root)
    if len(px) != len(cl['runs']): raise RuntimeError(f"{len(px)} pixel layers for {len(cl['runs'])}")
    ups = [{'nodeIds': [root], 'styles': {'position': 'relative', 'width': f"{cl['w']}px", 'height': f"{cl['h']}px", 'overflow': 'visible', 'flexShrink': 0}}]
    for pid, (x, y, w, h, col) in zip(px, cl['runs']):
        ups.append({'nodeIds': [pid], 'styles': {'position': 'absolute', 'left': f'{x}px', 'top': f'{y}px', 'width': f'{w}px', 'height': f'{h}px', 'backgroundColor': col}})
    call('update_styles', {'fileId': F, 'updates': ups})
    call('rename_nodes', {'fileId': F, 'updates': [{'nodeId': root, 'name': cl['icon_name']}, {'nodeId': cell, 'name': cl['cell_name']}, {'nodeId': tile, 'name': 'tile'}]})
    jsx = '\n'.join(call('get_jsx', {'fileId': F, 'nodeId': cell, 'format': 'inline-styles', 'includeNodeIds': True}))
    log[cl['cell_name']] = {'cell': cell, 'pixels': len(px), 'absolute': jsx.count("position: 'absolute'")}; save()

# 4. check: the row grew by two, the rest of the row is as before; fresh exports
log['cells_after'] = len(kids(row)); log['first_cells_same'] = kids(row)[:len(cells_before)] == cells_before
log['after_section_png'] = export(sec, 'after-section@2x.png'); log['after_sheet_png'] = export(board, 'after-sheet@2x.png')
try: call('finish_working_on_nodes', {'fileId': F})
except Exception as e: log['finish'] = str(e)[:200]
save(); print(json.dumps(log, indent=1))
