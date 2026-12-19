# Paul 2026-12-19 18:05 Paris: "I need a 16px and a 32px icon for injured leaders. Add it to the global board of icons in Paper."
# Reference: a heartbeat (ECG) line. 18:05 Paris: "make it green so it's visible" -> the calm Good ramp, flat mid tone #6DBA8D.
# Board convention (trend arrows, info8): "32 px" = a 16x16 grid at 2x, "16 px" = an 8x8 grid at 2x; 1 px stroke, flat like Info.
# Writes injured-job.json (the cells for add_injured.py) and injured-preview.png. Nothing here talks to Paper.
import json, os
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__))
INJURED = [
    "................",
    "................",
    ".........2......",
    ".........2......",
    ".........2......",
    "........2.2.....",
    ".....2..2.2.....",
    "....22..2.2.....",
    "....2.2.2.2.....",
    ".222..22..2.222.",
    ".......2..2.2...",
    ".......2...22...",
    "...........2....",
    "...........2....",
    "...........2....",
    "................",
]
INJURED_8 = [
    "........",
    "...2....",
    "...2....",
    "..2.2...",
    "22..2..2",
    "....2.2.",
    ".....2..",
    "........",
]
for g, n in ((INJURED, 16), (INJURED_8, 8)):
    assert len(g) == n and all(len(r) == n for r in g), g
GOOD = {1: '#396A54', 2: '#6DBA8D', 3: '#A6D3B4', 4: '#CCE1D1'}   # PixelIconData.Ramps["good"], the calm one
Z = 2
def rects(grid):
    rs = []
    for y, row in enumerate(grid):
        x = 0
        while x < len(row):
            if row[x] == '.': x += 1; continue
            col = GOOD[int(row[x])]; x0 = x
            while x < len(row) and row[x] != '.' and GOOD[int(row[x])] == col: x += 1
            rs.append([x0, y, x - x0, 1, col])
    out = []
    for r in rs:
        m = next((o for o in out if o[0] == r[0] and o[2] == r[2] and o[4] == r[4] and o[1] + o[3] == r[1]), None)
        if m: m[3] += 1
        else: out.append(list(r))
    return [[x * Z, y * Z, w * Z, h * Z, c] for x, y, w, h, c in out]
FONT = "font-family:'PixelOperator','Pixel Operator',system-ui,sans-serif;font-weight:400"
QUIET, TILE_BG, CELL = '#54638A', '#0C0F17', 88
def cell(label, cell_name, icon_name, g):
    runs = rects(g); w = h = len(g) * Z
    px = ''.join('<div style="width:%dpx;height:%dpx;background:%s;flex-shrink:0"></div>' % (rw, rh, c) for x, y, rw, rh, c in runs)
    html = (f'<div style="display:flex;flex-direction:column;align-items:center;gap:8px;width:{CELL}px;flex-shrink:0">'
            f'<div style="width:48px;height:48px;background:{TILE_BG};display:flex;align-items:center;justify-content:center;flex-shrink:0">'
            f'<div style="position:relative;width:{w}px;height:{h}px;flex-shrink:0;overflow:visible">{px}</div></div>'
            f'<div style="{FONT};font-size:16px;line-height:20px;color:{QUIET};text-align:center;width:{CELL}px">{label}</div></div>')
    return {'label': label, 'cell_name': cell_name, 'icon_name': icon_name, 'w': w, 'h': h, 'runs': runs, 'html': html, 'grid': g}
job = {'board_name': 'All game icons - calm colours - 2026-11-28', 'section': 'Leaders',
       'row_html_open': '<div style="display:flex;gap:8px;align-items:flex-start">',
       'new_row': [cell('Injured', 'cell-Injured', 'icon-leaders-injured-good', INJURED),
                   cell('Injured, 16 px', 'cell-Injured, 16 px', 'icon-leaders-injured8-good', INJURED_8)]}
json.dump(job, open(os.path.join(HERE, 'injured-job.json'), 'w'), indent=1)
# preview: the two cells as on the board, then actual size, 2x
S = 2; img = Image.new('RGB', (2 * 96 + 24, 100), '#090B11'); d = ImageDraw.Draw(img)
for i, c in enumerate(job['new_row']):
    ox = 12 + i * 96; d.rectangle([ox + 20, 12, ox + 67, 59], fill=TILE_BG)
    bx = ox + 20 + (48 - c['w']) // 2; by = 12 + (48 - c['h']) // 2
    for x, y, w, h, col in c['runs']: d.rectangle([bx + x, by + y, bx + x + w - 1, by + y + h - 1], fill=col)
    d.text((ox + 4, 70), c['label'], fill=QUIET)
img.resize((img.width * 4, img.height * 4), Image.NEAREST).save(os.path.join(HERE, 'injured-preview.png'))
print({c['cell_name']: len(c['runs']) for c in job['new_row']})
