# Job: put the Refined card, redone on Paul's frame, into Paper (2026-12-06)

Paul, 15:15Z: "Look at "Refined card - test paul" in Paper. I started refining the card. It misses a legend, a stock chart, and a
few information you had in your previous version. See what you can infer from what i did and update your design using mine".

This folder holds the result: 3 cards (plain, yards start to wait, yards waiting) in Paul's look, built from the game's own numbers.
Only CREATE 3 new artboards. Nothing that is already on the page may change.

Paper: file "Praedra" 01M4XB1NAX45Y7V9FT3DQMTQK1, page "UIs---V2--human" (p-3-1), local MCP http://127.0.0.1:29979/mcp.
Font: the fragments ask for 'PixelOperator','Pixel Operator', the same stack as Paul's frame.

## Files
- `s-refined.html`, `s-refined-soon.html`, `s-refined-waiting.html`: one fragment per artboard. The fragment's ROOT div is the
  artboard: its layer-name is the artboard name, width 400, height fit-content (hug), flex column, gap 16, padding 16/24/24/24,
  background #10141E, no border (as Paul's frame).
- `index.json`: file, artboard name, note.
- `check/<file>.png`: each fragment rendered at 2x in Chromium with Pixel Operator (800x1120, 800x1232, 800x1232).

## Rules
1. Never modify, move, rename or delete any existing node. Paul's frame "Refined card - test paul" (1S0M-0, x -255 y 7534,
   400x330) and "Refined card / after" (1RWN-0, x 1137 y 7401, 436x489) especially stay as they are.
2. Never touch Paul's clones in ~/Repos (Praedra, PraedraV2, V3, V4). Work in a temporary clone and in
   ~/Repos/paper-exports/2026-12-06-refined-on-paul/ only.
3. Real editable layers: keep every element's layer-name as its Paper layer name (rename after write_html if Paper ignores it).

## Where
Paul must find them next to his own frame. Read the page's top-level nodes and bounds (get_tree_summary depth 1; get_children
stops at 100). Heights after writing: 560, 616, 616.
- First choice: one row 80 px right of Paul's frame, same top: x 225, 705, 1185 at y 7534.
- If any of the three boxes (plus 40 px margin) would overlap another top-level node (1RWN-0 at x 1137 likely blocks the third),
  put the row directly UNDER Paul's frame instead: x -255, 225, 705 at y 7944 (his bottom 7864 + 80), and check again.
- If that is not free either, take the first free y below it, stepping 80 px, same x. Report where they went.
Paper drops new artboards at x 0, so move each to its spot at once.

## Steps
1. Copy this folder to ~/Repos/paper-exports/2026-12-06-refined-on-paul/. Note the page's top-level node count and bounds.
2. For each entry in index.json, in order: create the artboard from the fragment's root (name, width 400, hug height, its flex
   styles), write the root's children into it, then place it (see Where).
3. Make sure Paper kept the layout:
   - Flex frames stay flex with their gaps (Head, Chart, Stock bars, Made bars, Used bars, Days, Legend, Ledger, sections, rows).
   - Pixel icons (the trend arrow, the today marker, the info icons) are a position:relative frame whose "px" children are
     position:absolute with left/top/width/height. write_html is known to DROP position:absolute: re-apply it per pixel with
     update_styles (position absolute, left, top, width, height, backgroundColor) from the fragment.
   - Bars have fixed 8 px widths and their heights; the stock bars sit on the bottom (align-items flex-end), the used bars hang
     from the top (flex-start).
4. Export each new artboard at 2x and compare with check/<file>.png (size and pixel diff). Expect only font anti-aliasing to
   differ. Fix your own artboards if Paper misread something, then check again.
5. Check the page now holds exactly 3 more top-level nodes and that every other node kept its bounds.
6. Export the 3 at 2x into ~/Repos/paper-exports/2026-12-06-refined-on-paul/paper/, plus one 1x image of Paul's frame and the
   3 new ones together if export allows it, and push paper/ back to this branch as design-ref/refined-on-paul-2026-12-06/paper/
   (normal push). Delete the temporary clone.
7. Report: the spot used, each new node id, what Paper changed or dropped, the diff numbers, and the node-count check.
