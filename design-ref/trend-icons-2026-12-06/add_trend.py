# Paul 2026-12-06 14:54Z: "give me 16px variants of the arrows AND I need something to visually represent a stable trend
# (in both 32 and 16 px". In "All game icons - calm colours - 2026-11-28", section "Window buttons, seals and pixel arrows":
#   - "Stable trend" (16x16 at 2x) goes at the end of the row that ends with "cell-Arrow up-right" (13 -> 14 cells; the frame is 15 wide)
#   - a NEW row under it, the 16 px ones (8x8 at 2x): "Arrow down-right, 16 px", "Arrow up-right, 16 px", "Stable trend, 16 px"
# Built exactly as write.py/add_arrows.py build cells. Backs the section up first. Writes only inside that section; refuses to run twice.
import json, os, re, sys, shutil
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from mcp import C
F = '01M4XB1NAX45Y7V9FT3DQMTQK1'; PAGE = 'root_node_p-3-1'
J = json.load(open(os.path.join(HERE, 'trend-job.json'))); c = C(); log = {}
def call(n, a):
    r = c.rpc('tools/call', {'name': n, 'arguments': a})
    t = [x.get('text', '') for x in r['content'] if x.get('type') == 'text']
    if r.get('isError'): raise RuntimeError(n + ': ' + '\n'.join(t)[:1500])
    return t
def last(n, a): return json.loads(call(n, a)[-1])
def info(n): return last('get_node_info', {'fileId': F, 'nodeId': n})
def kids(n): return info(n).get('childIds') or []
def name(n): i = info(n); return i.get('name') or i.get('layerName') or ''
def save(): json.dump(log, open(os.path.join(HERE, 'trend-log.json'), 'w'), indent=1)
def export(node, out):
    ex = last('export', {'fileId': F, 'nodes': {node: [{'format': 'png', 'scale': '2x'}]}}).get('exports', [])
    if ex and ex[0].get('filePath') and os.path.exists(ex[0]['filePath']): shutil.move(ex[0]['filePath'], os.path.join(HERE, out)); return 'ok'
    return 'no file'

def finish_cell(cell, cl):
    tile, label = kids(cell); root = kids(tile)[0]; px = kids(root)
    if len(px) != len(cl['runs']): raise RuntimeError(f"{cl['cell_name']}: {len(px)} pixel layers for {len(cl['runs'])}")
    ups = [{'nodeIds': [root], 'styles': {'position': 'relative', 'width': f"{cl['w']}px", 'height': f"{cl['h']}px", 'overflow': 'visible', 'flexShrink': 0}}]
    for pid, (x, y, w, h, col) in zip(px, cl['runs']):
        ups.append({'nodeIds': [pid], 'styles': {'position': 'absolute', 'left': f'{x}px', 'top': f'{y}px', 'width': f'{w}px', 'height': f'{h}px', 'backgroundColor': col}})
    call('update_styles', {'fileId': F, 'updates': ups})
    call('rename_nodes', {'fileId': F, 'updates': [{'nodeId': root, 'name': cl['icon_name']}, {'nodeId': cell, 'name': cl['cell_name']}, {'nodeId': tile, 'name': 'tile'}]})
    jsx = '\n'.join(call('get_jsx', {'fileId': F, 'nodeId': cell, 'format': 'inline-styles', 'includeNodeIds': True}))
    log[cl['cell_name']] = {'cell': cell, 'pixels': len(px), 'absolute': jsx.count("position: 'absolute'")}; save()

def append(parent, html_):
    before = kids(parent)
    call('write_html', {'fileId': F, 'targetNodeId': parent, 'mode': 'insert-children', 'html': html_})
    after = kids(parent); new = [k for k in after if k not in before]
    if len(new) != 1 or after[-1] != new[0]: raise RuntimeError(f'append: {new}')
    return new[0]

# 1. find the board, the section and the row
tops = last('get_tree_summary', {'fileId': F, 'nodeId': PAGE, 'depth': 1})['summary']
board = [i for n, i in re.findall(r'^  (.*?) \(([^()\s]+)\) [\d.?]+×', tops, re.M) if J['board_name'] in n]
if len(board) != 1: raise RuntimeError(f'board found {len(board)} times')
board = board[0]
sec = [k for k in kids(board) if name(k) == J['section']]
if len(sec) != 1: raise RuntimeError(f'section found {len(sec)} times')
sec = sec[0]; head, body = kids(sec)
rows = kids(body); row = [r for r in rows if any(name(k) == J['after_cell'] for k in kids(r))]
if len(row) != 1: raise RuntimeError('row with ' + J['after_cell'] + f' found {len(row)} times')
row = row[0]
every = [name(k) for r in rows for k in kids(r)]
if any(cl['cell_name'] in every for cl in J['append_to_row'] + J['new_row']): raise RuntimeError('already there')
if name(kids(row)[-1]) != J['after_cell']: raise RuntimeError('last cell is ' + name(kids(row)[-1]))
log.update({'board': board, 'section': sec, 'row': row, 'rows_before': len(rows), 'cells_before': len(kids(row))})

# 2. backup of the section (PNG + JSX) before any change
log['backup_png'] = export(sec, 'trend-before-section@2x.png')
open(os.path.join(HERE, 'trend-before-section-jsx.txt'), 'w').write('\n'.join(call('get_jsx', {'fileId': F, 'nodeId': sec, 'format': 'inline-styles', 'includeNodeIds': True})))
cells_before = kids(row); save()

# 3. the 32 px stable trend, at the end of the row
for cl in J['append_to_row']:
    finish_cell(append(row, cl['html']), cl)

# 4. a new row with the 16 px ones, appended to the section body
new_row = append(body, J['row_html_open'] + ''.join(cl['html'] for cl in J['new_row']) + '</div>')
call('rename_nodes', {'fileId': F, 'updates': [{'nodeId': new_row, 'name': 'row-16px'}]})
nk = kids(new_row)
if len(nk) != len(J['new_row']): raise RuntimeError(f'new row has {len(nk)} cells')
for cell, cl in zip(nk, J['new_row']): finish_cell(cell, cl)

# 5. checks and exports
log['cells_after'] = len(kids(row)); log['first_cells_same'] = kids(row)[:len(cells_before)] == cells_before
log['rows_after'] = len(kids(body)); log['old_rows_same'] = kids(body)[:len(rows)] == rows
log['after_png'] = export(sec, 'trend-after-section@2x.png')
try: call('finish_working_on_nodes', {'fileId': F})
except Exception as e: log['finish'] = str(e)[:200]
save(); print(json.dumps(log, indent=1))
