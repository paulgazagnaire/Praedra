# Job: replace the 14 economy-card artboards with FLEX versions (2026-12-06)

Paul, 14:11Z: "why are you using groups and not the wrap in flex feature?" The first set (this morning) was absolutely positioned groups.
This set is the same 14 artboards built as flex: every card is a flex column, sections and rows are flex columns and rows with
gaps, numbers sit in a fixed 52 px right column, labels hug or fill. Only the chart's marks stay absolutely positioned, inside one
fixed 416x150 frame named "Chart" (position:relative), as before.

Paper: file Praedra 01M4XB1NAX45Y7V9FT3DQMTQK1, page UIs---V2--human (p-3-1), local MCP http://127.0.0.1:29979/mcp. Font: use
'Pixel Operator' (the fragments list it first).

## The 14 artboards to replace (ours, made this morning; nothing else on the page may change)
notes 1QV8-0; Refined before 1QWQ-0, before / yards waiting 1R0D-0, after 1R41-0, after / hover 1R81-0, after / yards start to
wait 1RC2-0, after / yards waiting 1RG5-0, after / idle, over 1000 1RK5-0, after / no yard building 1RLY-0; Upkeep before 1RNR-0,
after 1RPT-0, after / near the limit 1RRI-0, after / over the limit 1RT8-0, after / mine coming 1RUZ-0.
They sit at origin x 21491, y 1261 (notes top-left), offsets as in layout.json (unchanged).

## Steps
1. Read each old artboard's position (it must still be origin + layout.json offset; if Paul moved any, keep his position for its
   replacement). Note the bounds of every OTHER top-level node (get_tree_summary depth 1) to check later.
2. For each entry in layout.json: create the new artboard from the fragment. The fragment's ROOT is the artboard: same layer-name,
   width 436 (520 for notes), height fit-content (hug), and its own flex styles (display flex, column, align-items flex-start).
   Then write the root's children into it. Put it at the old artboard's position, offset 0 (it replaces it), at once.
3. Make sure Paper kept the flex: the card frame, sections and rows must be flex (not absolute) with the gaps in the HTML,
   flex:1 1 0px children set to fill, fixed widths on the 52 px number labels. If write_html dropped or changed a style, set it
   with update_styles. Keep every layer-name; rename after write_html if Paper ignored it.
4. Export each new artboard at 2x and compare with check/<file>.png (same size, pixel diff). Expected: identical except anti-aliasing
   on the chart lines and the 24 px numbers. A known risk: the before cards' two-line labels use margin-top/bottom -1.5px; if Paper
   drops negative margins, those cards come out 3 px taller per two-line label. Report it, don't hack around it.
5. Only when all 14 new artboards are verified: delete the 14 OLD artboards listed above (by id; they are ours, superseded). Then
   check that the page holds the same number of top-level nodes as at the start and that every other node kept its bounds.
6. Export the 14 new ones at 2x into ~/Repos/paper-exports/2026-12-06-economy-cards-flex/paper/ plus overview.png at 1x, and
   push paper/ back to this branch as design-ref/economy-cards-flex-2026-12-06/paper/ (normal push). Delete the temporary clone.
7. Report: new node ids, what Paper changed or dropped, diff numbers, and the node-count check.
