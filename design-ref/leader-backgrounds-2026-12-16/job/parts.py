import re, sys, os
def split(path, outprefix, per=12):
    h = open(path).read()
    head = re.match(r'(<div data-name="[^"]+" style="[^"]+">)', h).group(1)
    body = h[len(head):-6]; rows = []; depth = 0; start = 0
    for m in re.finditer(r'<div|</div>', body):
        if m.group() == '<div':
            if depth == 0: start = m.start()
            depth += 1
        else:
            depth -= 1
            if depth == 0: rows.append(body[start:m.end()])
    assert len(rows) == 72, len(rows)
    parts = [rows[k:k + per] for k in range(0, 72, per)]
    open(f'{outprefix}-part1.html', 'w').write(head + ''.join(parts[0]) + '</div>')
    for n, p in enumerate(parts[1:], 2): open(f'{outprefix}-part{n}.html', 'w').write(''.join(p))
    return len(parts)
