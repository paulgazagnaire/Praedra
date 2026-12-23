#!/usr/bin/env python3
"""compare.py OLD_DIR NEW_DIR [OUT_DIR]: compares two sets of screens from shoot.sh dot by dot.

Prints, for every screen, how many dots differ by more than 2 of 255 and where the largest patch of them is. With OUT_DIR it also writes, for
every screen that differs, that patch as old | new | difference. Exit code 1 when a screen is missing, has another size, differs in more than LIMIT of its
dots, or is the same picture as another screen of its set: then an option of screens.txt probably did nothing.

LIMIT is 0 unless given: between two versions in one drawing mode every difference is real. Between two modes take LIMIT=0.003: Compatibility against
Mobile gave 0.21% at most, all of it dither dots and line edges (#683)."""
import collections
import os
import sys

import numpy as np
from PIL import Image

OVER, CELL, LIMIT = 2, 30, float(os.environ.get("LIMIT", 0))


def load(path):
    return np.asarray(Image.open(path).convert("RGB")).astype(int)


def main(old, new, out=None):
    names = sorted({f for d in (old, new) for f in os.listdir(d) if f.endswith(".png")})
    bad = 0
    if out:
        os.makedirs(out, exist_ok=True)
    for name in names:
        if not all(os.path.exists(os.path.join(d, name)) for d in (old, new)):
            print(f"{name:28} MISSING in one of the two"); bad += 1; continue
        a, b = load(os.path.join(old, name)), load(os.path.join(new, name))
        if a.shape != b.shape:
            print(f"{name:28} SIZE {a.shape[1]}x{a.shape[0]} against {b.shape[1]}x{b.shape[0]}"); bad += 1; continue
        d = np.abs(a - b).max(2); m = d > OVER
        if not m.any():
            print(f"{name:28} same"); continue
        ys, xs = np.nonzero(m); cells = np.zeros((m.shape[0] // CELL + 1, m.shape[1] // CELL + 1), int)
        np.add.at(cells, (ys // CELL, xs // CELL), 1)
        cy, cx = np.unravel_index(cells.argmax(), cells.shape)
        over = m.mean() > LIMIT; bad += over
        print(f"{name:28} {m.sum():7} dots {100 * m.mean():6.3f}%  largest {d.max():3}  fullest {CELL}x{CELL} square: {cells.max():3} dots at {cx * CELL},{cy * CELL}{'  TOO MANY' if over else ''}")
        if out:
            y, x = max(0, cy * CELL - CELL), max(0, cx * CELL - CELL); e = np.repeat(np.clip(d * 4, 0, 255)[:, :, None], 3, 2)
            cut = np.concatenate([i[y:y + 3 * CELL, x:x + 3 * CELL] for i in (a, b, e)], 1).astype("uint8")
            Image.fromarray(cut).resize((cut.shape[1] * 4, cut.shape[0] * 4), 0).save(os.path.join(out, name))
    for d in (old, new):
        twins = collections.defaultdict(list)
        for f in names:
            if os.path.exists(os.path.join(d, f)):
                twins[load(os.path.join(d, f)).tobytes()].append(f[:-4])
        for same in twins.values():
            if len(same) > 1:
                print(f"{d}: ONE PICTURE for {', '.join(same)}: did their options do anything?"); bad += 1
    print(f"{len(names)} screens, {bad} to look at")
    return 1 if bad or not names else 0


if __name__ == "__main__":
    if len(sys.argv) not in (3, 4):
        sys.exit(__doc__)
    sys.exit(main(*sys.argv[1:]))
