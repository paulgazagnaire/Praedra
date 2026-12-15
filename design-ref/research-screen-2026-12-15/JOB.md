# Job: put the new Research screen into Paper (2026-12-15)

Paul asked for a new full-screen Research screen, drawn in Paper on the page "UIs---V2--human".
This folder holds it as ONE new artboard, 1440 x 860 (the game's 1440 x 900 screen under the 40 px top bar).
Only CREATE that one artboard. Nothing already on the page may change.

Paper: file "Praedra" 01M4XB1NAX45Y7V9FT3DQMTQK1, page "UIs---V2--human" (p-3-1), local MCP http://127.0.0.1:29979/mcp.
Font: the fragments ask for 'PixelOperator','Pixel Operator', the same stack as Paul's frames.

## Files
- `artboard.html`: the whole artboard in one fragment (for reference; about 2,540 divs, too big for one write).
- `parts/NN-*.html` + `parts/index.json`: the same artboard cut in 7 pieces, in write order, each with its parent:
  00 artboard shell (root styles, no children) / 01 head -> artboard / 02 body shell -> artboard /
  03 left, 04 centre, 05 ships -> body / 06 picker -> artboard.
- `check.png`: the artboard rendered at 2x in Chromium with Pixel Operator (2880 x 1720).
- `layout.json`: measured boxes (picker at left 578, top 356).

## Rules
1. Never modify, move, rename or delete any existing node.
2. Never touch Paul's clones in ~/Repos (Praedra, PraedraV2, V3, V4). Work in a temporary clone and in
   ~/Repos/paper-exports/2026-12-15-research-screen/ only.
3. Real editable layers: every element's data-name is its Paper layer name (rename after write_html if Paper ignores it).

## Where
Paul's row of screens sits at y 1261. Read the page's top-level nodes and bounds (get_tree_summary depth 1; get_children
stops at 100). Put the artboard at y 1261, x = right edge of the rightmost top-level node whose box crosses y 1261..2121, + 80.
Check that the box plus 40 px margin overlaps nothing; if it does, step x right by 80 until free. Paper drops new artboards
at x 0, so move it at once. Report where it went.

## Steps
1. Copy this folder to ~/Repos/paper-exports/2026-12-15-research-screen/. Note the page's top-level node count and bounds.
2. Create the artboard from parts/00 (name "Research - the Hand - full screen - 2026-12-15", 1440 x 860, background #090B11,
   flex column, overflow hidden, position relative). Place it (see Where).
3. Write parts 01..06 in order into their parents. If one part is still too big for write_html, write its shell first and
   then its children one by one (the ships column has 4 "branch" children plus a header row).
4. Make sure Paper kept the layout:
   - Flex frames stay flex with their gaps, padding, widths and align values (head, body, the three columns, branches,
     nodes, the researcher rows, the picker rows).
   - The "left" column uses flex-direction row-reverse inside its branches so they run outward; keep it.
   - Pixel icons are flex rows of runs (no absolute positioning); they must keep their exact widths and heights.
   - The picker (last child of the artboard) must be position absolute, left 578, top 356, width 282. write_html is known
     to drop position:absolute: re-apply it with update_styles.
   - 2 px progress bars: the empty divs become rectangles; that is fine if their size and colour hold.
5. Export the artboard at 2x and compare with check.png (size and pixel diff). Expect only font anti-aliasing to differ.
   Fix your own artboard if Paper misread something, then check again.
6. Check the page now holds exactly 1 more top-level node and that every other node kept its bounds.
7. Save the 2x export as ~/Repos/paper-exports/2026-12-15-research-screen/paper/research-2x.png. Delete the temporary clone.
8. Report: the spot used, the new node id, what Paper changed or dropped, the diff numbers, and the node-count check.
