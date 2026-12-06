# Job: put the economy cards into Paper (2026-12-06)

Paul asked: "Put all of that in Paper using the mcp. I want the before and after as well as the different states. All editable." and "in the UIs---V2--human page".

This folder is temporary. The cloud thread removes it from the branch once Paper has the frames.

## What is here

- `*.html`: 14 HTML fragments, one per artboard. 13 are game cards, built from the game's own layout dump, so every word, row and chart mark is its own absolutely positioned element with a `layer-name`. Charts are divs and inline SVG paths, never images. There are no image files.
- `notes.html`: one notes artboard (a flex column, hugs its height).
- `index.json`: each card's file, artboard name, note, width and height.
- `layout.json`: where each artboard goes, as x, y relative to one origin in free space. Width 4528 in all, two rows (Refined at y 0, Upkeep at y 821).
- `check/*.png`: each fragment rendered at 2x in Chromium with Pixel Operator. Paper should look the same.

## Paper

- File "Praedra", id `01M4XB1NAX45Y7V9FT3DQMTQK1`, page "UIs---V2--human" (page id `p-3-1`). The other file also named "Praedra" is the wrong one.
- Paper's local MCP: `http://127.0.0.1:29979/mcp`. Call it from a script that reads each fragment from disk, so nothing is retyped by hand.
- Font: the fragments ask for `'PixelOperator','Pixel Operator'`. Use whichever name Paper knows for Pixel Operator, as Paul's frames do.

## Rules

1. Never modify, move, rename or delete any existing node on the page. Read the existing top-level frames only to find their bounds.
2. Never touch Paul's clones in ~/Repos (Praedra, PraedraV2, V3, V4). Work in a temporary clone and in ~/Repos/paper-exports/2026-12-06-economy-cards/ only.
3. Real editable layers. Keep the `layer-name` of every element as the Paper layer name. Each artboard is named exactly as in `layout.json` (for example "Refined card / after / yards waiting").
4. Avoid an extra wrapper if you can: the fragment's root div is the artboard (same name and size). If Paper can only write the fragment inside an artboard, make the artboard the same size and accept one wrapper.

## Steps

1. Copy this folder to `~/Repos/paper-exports/2026-12-06-economy-cards/`.
2. List the page's top-level nodes and their bounds. Pick an origin in free space: 600 px right of the rightmost existing frame, at the top of the topmost existing frame. If that row would overlap anything, go 600 px below the lowest frame instead, at its left edge.
3. For each entry in `layout.json`, in order: create the artboard, write the fragment's HTML into it, then put it at origin + (x, y). Paper drops new artboards at x 0, over Paul's frames, so move each one at once.
4. Check each new artboard with a Paper screenshot or export at 2x. Compare it with `check/<same name>.png`. Note any difference: wrong font, missing chart line, text cut or wrapped differently, colours off. Fix your own artboards if Paper misread something, then check again.
5. Export each new artboard at 2x into `~/Repos/paper-exports/2026-12-06-economy-cards/paper/<file name>.png` (move it out of ~/Downloads if Paper saves there), plus one overview of the whole group at 1x as `paper/overview.png`.
6. Push `paper/` back from the temporary clone to the same branch, as `design-ref/economy-cards-2026-12-06/paper/`. Then delete the temporary clone.
7. Report: the origin you used, each artboard's node id, what you compared and any difference you could not fix.
