# Job: metal wall for the two Hand ship backgrounds (Paul 2026-12-16 23:00 Paris: "the background of the ship is too dark, make it metal")

Paper: file "Praedra" 01M4XB1NAX45Y7V9FT3DQMTQK1, page "UIs---V2--human", frame "leader-backgrounds-hand" (a2JJT, x -2137, y 10331,
272x88) with children "bg-hand-ship-window" (a2JJU) and "bg-hand-ship-window-moving" (a2KNF). Change nothing else on the page.

## Files
- bg-hand-ship-window-part1..6.html and bg-hand-ship-window-moving-part1..6.html: same structure as the first job (part1 = the 120x72
  root with rows 0-11, parts 2-6 = 12 rows each to append into that root in order).
- the two -1x.png files: expected pictures.

## Steps
1. Back up: export a2JJT at 2x to ~/Repos/paper-exports/2026-12-16-leader-backgrounds/before-metal/.
2. Replace the two children with the new ones, keeping order and names: delete a2JJU and a2KNF (Paul asked for this change; the backup
   and the branch hold the old pictures), write bg-hand-ship-window part1 into the frame, rename, append its parts 2-6; then the same for
   bg-hand-ship-window-moving after it. The frame stays 272x88, padding 8, gap 16.
3. Check: export a2JJT at 1x and 2x to ~/Repos/paper-exports/2026-12-16-leader-backgrounds/after-metal/; compare boxes x 8..128 and
   x 144..264, y 8..80 with the PNGs, tolerance 12 per channel. Report matches out of 8,640 each and the worst difference.
4. Page top-level count unchanged (209). Push the exports to this branch under design-ref/leader-backgrounds-2026-12-16/after-metal/.
   Report new node ids.
