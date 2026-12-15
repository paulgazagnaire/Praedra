# Research screen, draft 2 (Paul 2026-12-15 22:35 Paris: draft 1 was "the spec poured into boxes"; he picked "redo it as a real tree").
# A real tree: each track is a trunk, each branch a chain of small icon nodes joined by lines, growing outward from the centre.
# State by bar + one word, no key. One detail panel for the selected tech. Researchers: free and to-recruit only (lab ones sit in
# their slot). Folds in review-1.md (contrast, no star at all (Paul 22:38 Paris: yard points shared out automatically), honest gates, plain-button slots, game skill names).
# Reuses build.py's icon writer, look tokens and the day-412 Hand state. Usage: python3 build2.py <godot/> <out dir> [picker]
import os, sys, json
HERE = os.path.dirname(os.path.abspath(__file__))
_src = open(os.path.join(HERE, 'build.py')).read().split("if __name__ == '__main__':")[0]
exec(_src)
PICKER = len(sys.argv) > 3 and sys.argv[3] == 'picker'

PAD, GAP = 24, 32
CELL, TW, TH, LINK, SLOT, GUT = 104, 72, 48, 24, 48, 20
SIDE = GUT + SLOT + 3 * (LINK + CELL)            # 452
MID = W - 2 * PAD - 2 * SIDE - 2 * GAP            # 424
TOTAL = {'ships': 1332, 'facs': 323, 'troops': 192}
SELECTED = 'Decree II'
SKILL = {'ships': 'ship design', 'facs': 'facility design', 'troops': 'troop training'}
FEEDS = {'ships': 'Escorts', 'facs': 'Planet defences', 'troops': 'Commandos'}
YARDS = {'ships': '×2.2 from 22 shipyards', 'facs': '×1.0 from 6 construction yards', 'troops': '×1.0 from 4 training facilities'}

def caret():
    return icon('Ui', ["3333333", ".33333.", "..333..", "...3..."], flat=MUTED, z=2, name='icon-caret')

def plus():
    return icon('Ui', ["...3...", "...3...", "...3...", "3333333", "...3...", "...3...", "...3..."], flat=SOFT, z=2, name='icon-plus')

def bar(width, frac, col=YOU):
    fill = max(0, min(width, round(width * frac)))
    return (f'<div style="width:{width}px;height:2px;background:{LINE};display:flex;flex-shrink:0">'
            + (f'<div style="width:{fill}px;height:2px;background:{col};flex-shrink:0"></div>' if fill else '') + '</div>')

def gated(n, key):
    return n[4] != 'done' and n[7] > TOTAL[key]

def node(n, key, tail=None, mirror=False):
    set_name, k, name, role, state, have, cost, gate = n
    g = gated(n, key)
    ramp = 'words' if set_name == 'Buildings' else 'you'
    ic = icon(set_name, k, flat=OFF if g else None, ramp=None if g else ramp)
    sel = name == SELECTED
    pic = (f'<div style="width:{TW}px;height:{TH}px;background:{TILE};display:flex;align-items:center;justify-content:center;flex-shrink:0;'
           f'box-sizing:border-box;{"border:1px solid " + TEXT if sel else ""}">{ic}</div>')
    words = t('Done', MUTED) if state == 'done' else t(f'{have * 100 // cost}%', TEXT)
    need = t(f'needs {fmt(gate)}', MUTED) if g else ''
    al = 'align-items:flex-end;' if mirror else ''
    line = (f'<div style="width:{CELL - TW}px;height:{TH}px;display:flex;align-items:center;flex-shrink:0">'
            f'<div style="width:{CELL - TW}px;height:2px;background:{tail}"></div></div>') if tail else ''
    top = f'<div style="display:flex;{"flex-direction:row-reverse;" if mirror else ""}">{pic}{line}</div>'
    return (f'<div data-name="tech {name}" style="width:{CELL}px;display:flex;flex-direction:column;gap:6px;flex-shrink:0;{al}">'
            f'{top}{bar(TW, have / cost, MUTED if state == "done" else YOU)}'
            f'<div style="display:flex;flex-direction:column;{al}">{wrap(name, TEXT, CELL, "text-align:right" if mirror else "")}{words}{need}</div></div>')

def link(done):
    # the line between two techs, at the tile's middle
    return (f'<div style="width:{LINK}px;height:{TH}px;display:flex;align-items:center;flex-shrink:0">'
            f'<div style="width:{LINK}px;height:2px;background:{MUTED if done else LINE}"></div></div>')

def slot(person, role_icon=None):
    if person is None:
        return (f'<div data-name="slot empty" style="width:{SLOT}px;height:{TH}px;border:1px solid {LINE};display:flex;align-items:center;'
                f'justify-content:center;flex-shrink:0;box-sizing:border-box">{plus()}</div>')
    name, skill, role = person
    return (f'<div data-name="slot {name}" style="width:{SLOT}px;height:{TH}px;background:{TILE};display:flex;align-items:center;'
            f'justify-content:center;flex-shrink:0">{icon("Leaders", "hand-" + role, ramp="you")}</div>')

def who(person, key, feeds):
    if person:
        name, skill, role = person
        return t(f'{name} · {SKILL[key]} {skill.split()[-1]}', MUTED)
    return t('Nobody researching', SOFT)

def gutter(last, mirror, y):
    # the trunk: a 2 px line down the inner edge, a stub out to the slot; the last branch's trunk stops at its stub
    side = 'right' if mirror else 'left'
    return (f'<div style="width:{GUT}px;display:flex;flex-direction:column;flex-shrink:0;align-self:stretch;{"align-items:flex-end" if mirror else ""}">'
            f'<div style="width:2px;height:{y}px;background:{LINE};flex-shrink:0"></div>'
            f'<div style="width:{GUT}px;height:2px;background:{LINE};flex-shrink:0"></div>'
            + (f'<div style="width:2px;flex:1;background:{LINE}"></div>' if not last else '') + '</div>')

def branch(b, key, last, mirror):
    name, person, _, _, nodes = b
    feeds = FEEDS[key] == name
    rev = 'flex-direction:row-reverse;' if mirror else ''
    label = (f'<div style="display:flex;gap:12px;align-items:baseline;{rev}height:20px">{t(name.upper())}{who(person, key, feeds)}</div>')
    chain = slot(person)
    def lit(i):   # the line into node i is lit when it and the one before are done
        return nodes[i][4] == 'done' and (i == 0 or nodes[i - 1][4] == 'done')
    for i, n in enumerate(nodes):
        tail = None if i == len(nodes) - 1 else (MUTED if lit(i + 1) else LINE)
        chain += link(lit(i)) + node(n, key, tail, mirror)
    row = f'<div style="display:flex;align-items:flex-start;{rev}">{chain}</div>'
    body = f'<div style="display:flex;flex-direction:column;gap:8px;padding-bottom:20px;{"align-items:flex-end" if mirror else ""}">{label}{row}</div>'
    # stub at the slot's middle: label 20 + gap 8 + half the tile
    return (f'<div data-name="branch {name}" style="display:flex;{rev}">{gutter(last, mirror, 20 + 8 + TH // 2 - 1)}{body}</div>')

def track_bar(key, branches, width):
    gates = sorted({n[7] for b in branches for n in b[4] if n[7] > 0})
    top = max(gates + [TOTAL[key]])
    fill = round(width * TOTAL[key] / top)
    ticks = ''
    x = 0
    for g in gates:
        gx = min(width - 2, round(width * g / top))
        if gx <= x: continue
        ticks += f'<div style="width:{gx - x}px;flex-shrink:0"></div><div style="width:2px;height:6px;background:{MUTED if g <= TOTAL[key] else SOFT};flex-shrink:0"></div>'
        x = gx + 2
    return (f'<div style="display:flex;flex-direction:column;gap:2px;width:{width}px">'
            f'<div style="display:flex;height:6px;align-items:flex-end">{ticks}</div>{bar(width, TOTAL[key] / top)}</div>')

def track_head(key, branches, width, mirror=False):
    title = TRACKS[key][0].upper()
    row = t(title)
    pts = t(fmt(TOTAL[key]) + ' points · ' + YARDS[key], MUTED)
    return f'<div data-name="head {key}" style="display:flex;flex-direction:column;gap:4px;width:{width}px">{row}{pts}<div style="height:4px"></div>{track_bar(key, branches, width)}</div>'

def side(key, branches, mirror):
    bs = ''.join(branch(b, key, i == len(branches) - 1, mirror) for i, b in enumerate(branches))
    return (f'<div data-name="track {TRACKS[key][0]}" style="width:{SIDE}px;display:flex;flex-direction:column;gap:12px;flex-shrink:0;'
            f'{"align-items:flex-end" if mirror else ""}">{track_head(key, branches, SIDE, mirror)}'
            f'<div style="display:flex;flex-direction:column;{"align-items:flex-end" if mirror else ""}">{bs}</div></div>')

def troops():
    # two short branches side by side: label, then slot - tech
    cols = ''
    for b in TROOPS:
        name, person, _, _, nodes = b
        feeds = FEEDS['troops'] == name
        chain = slot(person) + link(False) + node(nodes[0], 'troops')
        cols += (f'<div data-name="branch {name}" style="display:flex;flex-direction:column;gap:8px;width:{(MID - 16) // 2}px">'
                 f'{t(name.upper())}{who(person, "troops", feeds)}<div style="display:flex;align-items:flex-start">{chain}</div></div>')
    return (f'<div data-name="track Troops" style="display:flex;flex-direction:column;gap:12px;width:{MID}px">'
            f'{track_head("troops", TROOPS, MID)}<div style="display:flex;gap:16px">{cols}</div></div>')

def detail():
    n = SHIPS[0][4][0]   # Decree II
    set_name, k, name, role, state, have, cost, gate = n
    pic = (f'<div style="width:{TW}px;height:{TH}px;background:{TILE};display:flex;align-items:center;justify-content:center;flex-shrink:0">'
           f'{icon(set_name, k, ramp="you")}</div>')
    lines = [('Branch', 'Ships · Line ships'),
             ('Researcher', 'Tullia Cinnabar, ship design 78'),
             ('Progress', f'{have} of {cost} points'),
             ('Track', f'needs {fmt(gate)} in Ships: reached ({fmt(TOTAL["ships"])})'),
             ('When done', 'you can build it at any shipyard')]
    rows = ''.join(f'<div style="display:flex;gap:12px"><div style="width:96px;flex-shrink:0">{t(a, SOFT)}</div>{wrap(b, MUTED, MID - 108 - 32)}</div>' for a, b in lines)
    return (f'<div data-name="selected tech" style="width:{MID}px;border:1px solid {LINE};padding:16px;display:flex;flex-direction:column;gap:12px;box-sizing:border-box">'
            f'<div style="display:flex;gap:16px;align-items:center">{pic}<div style="display:flex;flex-direction:column">'
            f'<div style="{FONT};font-size:32px;line-height:40px;color:{TEXT}">{name.upper()}</div>{t(role, MUTED)}</div></div>'
            f'<div style="display:flex;gap:12px;align-items:center">{bar(MID - 32 - 52, have / cost)}{t(f"{have * 100 // cost}%")}</div>'
            f'<div style="display:flex;flex-direction:column;gap:4px">{rows}</div></div>')

def roster():
    def row(name, role, skill, where, out):
        pic = tile(icon('Leaders', 'hand-' + role, flat=OFF if out else None, ramp=None if out else 'you'), 40, 40)
        return (f'<div data-name="researcher {name}" style="width:{MID}px;display:flex;gap:12px;align-items:center">{pic}'
                f'<div style="display:flex;flex-direction:column;flex:1">'
                f'<div style="display:flex;justify-content:space-between">{t(name, MUTED if out else TEXT)}{t(where, SOFT if out else MUTED)}</div>'
                f'{t(skill, SOFT if out else MUTED)}</div></div>')
    return (f'<div data-name="researchers" style="display:flex;flex-direction:column;gap:8px;width:{MID}px">'
            + t("FREE RESEARCHERS")
            + row('Constans Ordo', 'general', 'troop training 70', 'at Charter', False)
            + row('Daedala Voss', 'civil', 'facility design 40 to 100', 'not recruited', True)
            + wrap("Click a branch's + to put a free researcher on it.", SOFT, MID) + '</div>')

def picker(left, top):
    def row(name, role, line, on, extra=''):
        return (f'<div data-name="pick {name}" style="width:{MID - 64 - 18}px;border:1px solid {SOFT if on else HEAD};padding:7px;display:flex;gap:8px;align-items:center;box-sizing:border-box;{extra}">'
                f'{tile(icon("Leaders", "hand-" + role, ramp="you"), 40, 40)}<div style="display:flex;flex-direction:column">{t(name)}{t(line, MUTED)}</div></div>')
    return (f'<div data-name="picker" data-abs="1" style="position:absolute;left:{left}px;top:{top}px;width:{MID - 64}px;background:{HEAD};border:1px solid {SOFT};padding:8px;'
            f'display:flex;flex-direction:column;gap:4px;box-sizing:border-box">'
            f'{t("COMMANDOS: PICK A RESEARCHER")}'
            + row('Constans Ordo', 'general', 'troop training 70 · free, at Charter', True)
            + f'<div style="height:4px"></div>{t("IN OTHER LABS (moving keeps both)", SOFT)}'
            + row('Tullia Cinnabar', 'civil', 'troop training 75 · in Line ships', False)
            + row('Eighty-Eight', 'general', 'troop training 70 · in Line robots', False)
            + t('Esc or a click outside closes the list.', SOFT) + '</div>')

def board(pick=None):
    head = (f'<div data-name="head" style="width:{W}px;height:64px;background:{HEAD};padding:12px {PAD}px;display:flex;align-items:center;justify-content:space-between;box-sizing:border-box">'
            f'<div style="display:flex;gap:16px;align-items:baseline"><div style="{FONT};font-size:32px;line-height:40px;color:{TEXT}">RESEARCH</div>'
            f'{t("The Hand · day 412 · 4 researchers in labs, 1 free, 1 to recruit", MUTED)}</div>'
            f'<div style="height:40px;border:1px solid {LINE};padding:0 16px;display:flex;align-items:center;box-sizing:border-box">{t("Close (Esc)", SOFT)}</div></div>')
    centre = (f'<div data-name="centre" style="width:{MID}px;display:flex;flex-direction:column;gap:24px;flex-shrink:0;align-self:stretch">'
              f'{troops()}{detail()}<div style="flex:1"></div>{roster()}</div>')
    body = (f'<div data-name="body" style="display:flex;gap:{GAP}px;padding:20px {PAD}px 24px;align-items:flex-start;flex:1;box-sizing:border-box">'
            + side('facs', FACS, True) + centre + side('ships', SHIPS, False) + '</div>')
    name = 'Research v2 - the Hand - ' + ('picking a researcher' if pick else 'tree') + ' - 2026-12-15'
    return (f'<div data-name="{name}" style="width:{W}px;height:{H}px;background:{PAGE};display:flex;flex-direction:column;overflow:hidden;position:relative">'
            + head + body + (picker(*pick) if pick else '') + '</div>')

if __name__ == '__main__':
    lay = os.path.join(OUT, 'layout2.json')
    # the list opens under the Commandos +, kept inside the centre column so it never covers a tree
    pick = None
    if PICKER:
        L = json.load(open(lay)); x, y = L['picker']; right = L['boxes']['troops'][2]
        pick = (min(x, right - (MID - 64)), y)
    html = board(pick)
    ttf = os.path.join(GODOT, 'fonts/PixelOperator.ttf')
    page = (f'<!DOCTYPE html><html><head><meta charset="utf-8"><style>@font-face{{font-family:"PixelOperator";src:url("file://{ttf}")}}'
            f'body{{margin:0;background:#000}}*{{-webkit-font-smoothing:none}}</style></head><body>{html}</body></html>')
    tag = 'v2-picker' if PICKER else 'v2'
    open(os.path.join(OUT, f'artboard-{tag}.html'), 'w').write(html)
    open(os.path.join(OUT, f'check-{tag}.html'), 'w').write(page)
    print('ok', tag, 'side', SIDE, 'mid', MID)
