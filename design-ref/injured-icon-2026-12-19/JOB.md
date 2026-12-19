# Job: add the injured-leader icon to Paper's icon board (2026-12-19)

Paul: "I need a 16px and a 32px icon for injured leaders. Add it to the global board of icons in Paper." then "make it green so it's visible".

Board: "All game icons - calm colours - 2026-11-28" (page UIs---V2--human, file Praedra). Section "Leaders".
Adds ONE new row at the end of that section: "Injured" (16x16 grid at 2x = 32 px) and "Injured, 16 px" (8x8 grid at 2x),
pixel layers only, colour #6DBA8D (calm Good ramp). No images, no URLs, no data: URIs.

Steps on the Mac (Paper open on that file):
1. cd into this folder (design-ref/injured-icon-2026-12-19) of the branch claude/portrait-dither-1797455000.
2. Check the Paper MCP answers on 127.0.0.1:29979 (as for earlier jobs).
3. python3 add_injured.py   (refuses to run twice; backs the section up first)
4. Expected in injured-log.json: rows_after = rows_before + 1, old_rows_same true, old_cells_same true,
   cell-Injured pixels 14 absolute 14 no_images true, "cell-Injured, 16 px" pixels 7 absolute 7 no_images true.
5. Commit injured-log.json, injured-before-section@2x.png, injured-before-section-jsx.txt, injured-after-section@2x.png,
   injured-row@2x.png to this folder and push to this branch (or a side claude/ branch if refused).
Do not touch anything else on the page.
