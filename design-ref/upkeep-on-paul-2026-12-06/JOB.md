# Job: put the Upkeep card, in the look of the Refined card on Paul's frame, into Paper (2026-12-06)

Paul, 15:44Z, about the 3 Refined cards placed under his "Refined card - test paul": "better. update the upkeep one now".
This folder holds 4 Upkeep cards in the same look (plain, near the limit, over the limit, mine coming), from the game's numbers.
Only CREATE 4 new artboards. Nothing that is already on the page may change. Same method as refined-on-paul-2026-12-06
(its build.py / verify.py in ~/Repos/paper-exports/2026-12-06-refined-on-paul/ can be reused).

Paper: file "Praedra" 01M4XB1NAX45Y7V9FT3DQMTQK1, page "UIs---V2--human" (p-3-1), local MCP http://127.0.0.1:29979/mcp.

## Files
- `u-plain.html`, `u-near.html`, `u-over.html`, `u-coming.html`: one fragment per artboard; the ROOT div is the artboard
  (layer-name = artboard name, width 400, height fit-content, flex column, gap 16, padding 16/24/24/24, #10141E, no border).
- `index.json`: file, artboard name, note. `check/<file>.png`: each fragment at 2x in Chromium with Pixel Operator
  (800x1090, 800x1162, 800x1106, 800x1146).

## Rules
1. Never modify, move, rename or delete any existing node, in particular Paul's 1S0M-0 and 1RWN-0 and the 3 Refined cards
   1SNT-0, 1SWK-0, 1T4H-0 (row at y 8424, x -255 / 225 / 705).
2. Never touch Paul's clones in ~/Repos (Praedra, PraedraV2, V3, V4). Work in a temporary clone and in
   ~/Repos/paper-exports/2026-12-06-upkeep-on-paul/ only.
3. Real editable layers; keep every layer-name (rename after write_html if Paper ignores it).

## Where
Paul must find them beside the Refined cards. Heights after writing: 545, 581, 553, 573.
- First choice: continue the Refined row: x 1185, 1665, 2145, 2625 at y 8424.
- If any box (plus 40 px margin) overlaps another top-level node: a new row under the Refined row, x -255, 225, 705, 1185 at
  y 9120 (the Refined row's bottom 9040 + 80); if that is blocked, step down 80 px at a time, same x. Report where they went.
Move each new artboard to its spot at once (Paper drops them at x 0).

## Steps
1. Copy this folder to ~/Repos/paper-exports/2026-12-06-upkeep-on-paul/. Note the page's top-level node count and bounds.
2. For each entry in index.json, in order: create the artboard from the fragment's root, write its children, place it.
3. Keep the layout: flex frames stay flex with their gaps; each bar is a flex column of fixed-height pieces (Over / Free / Used)
   at 8 px wide, in a row aligned to the bottom; pixel icons (today marker, info icons) need position:absolute re-applied per
   pixel with update_styles if write_html drops it.
4. Export each at 2x, compare with check/<file>.png (size + pixel diff). Fix your own artboards if Paper misread something.
5. Check the page holds exactly 4 more top-level nodes and every other node kept its bounds.
6. Export the 4 at 2x into ~/Repos/paper-exports/2026-12-06-upkeep-on-paul/paper/, plus one stitched 1x image of the 3 Refined
   cards and the 4 Upkeep cards side by side, and push paper/ to this branch as design-ref/upkeep-on-paul-2026-12-06/paper/
   (normal push). Delete the temporary clone.
7. Report: the spot used, the 4 new node ids, what Paper changed or dropped, the diff numbers, the node-count check.
