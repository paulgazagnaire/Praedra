# Job: put Research screen DRAFT 2 into Paper (2026-12-15, after Paul's "redo it as a real tree")

Two NEW artboards, 1440 x 860 each, on page "UIs---V2--human" (p-3-1) of the Paper file "Praedra" (01M4XB1NAX45Y7V9FT3DQMTQK1),
local MCP http://127.0.0.1:29979/mcp. Only CREATE these two. Nothing already on the page may change, including draft 1
("Research - the Hand - full screen - 2026-12-15", node a2B73 at x 26099, y 1261): leave it exactly as it is.

## Files (parts-v2/)
- Board A "Research v2 - the Hand - tree - 2026-12-15": v2-00 .. v2-04, order and parents in v2-index.json. Render: check-v2.png.
- Board B "Research v2 - the Hand - picking a researcher - 2026-12-15": v2-picker-00 .. 05, index v2-picker-index.json.
  Render: check-v2-picker.png. B is A plus the open list ("picker", last child of the artboard).
- Full fragments for reference: artboard-v2.html, artboard-v2-picker.html.

## Rules
1. Never modify, move, rename or delete any existing node. Never touch ~/Repos/Praedra, PraedraV2, V3, V4.
2. Every data-name is a Paper layer name: Paper ignores them on write, so rename afterwards (as for draft 1: about 90 named layers).

## Known Paper behaviours (from draft 1 today)
- An empty div becomes a Rectangle that can't hold children. That is why part 02 is the body WITH its first column
  (Facilities) inside. Write 03 (centre) and 04 (ships) into that body frame.
- write_html drops position:absolute: on board B re-apply on "picker": position absolute, left 572, top 270, width 360.
- Pixel icons and lines are flex rows of small empty divs; they become rectangles; fine if sizes and colours hold.

## Where
Row y 1261. A at x 27619 (draft 1's right edge 27539 + 80), B at x 29139 (A's right edge + 80). Check that each box plus
40 px margin is free; if not, step right by 80 until free. Paper drops new artboards elsewhere: move each at once.
If Paper can duplicate a node, you may build B by duplicating A, renaming it, and writing the picker; otherwise write all of B's parts.

## Checks
1. Export A and B at 2x; compare with check-v2.png / check-v2-picker.png (2880 x 1720). Expect only font anti-aliasing.
   Fix your own artboards if Paper misread something.
2. The page holds exactly 2 more top-level nodes, and every other node (draft 1 included) kept its bounds.
3. Save the exports as ~/Repos/paper-exports/2026-12-15-research-screen/paper/research-v2-2x.png and research-v2-picker-2x.png.
4. Report: positions, the two node ids, what Paper changed and what you fixed, the diff numbers, the node-count check.
