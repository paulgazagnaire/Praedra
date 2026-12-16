# Job: leader backgrounds for the Hand, first two (Paul 2026-12-16)

Paul: make backgrounds for ALL leaders (the Hand first), in another frame on the side of Cassia's card. Only the backgrounds.
Paper: file "Praedra" 01M4XB1NAX45Y7V9FT3DQMTQK1, page "UIs---V2--human". Cassia's card "card-component-test" is 136x136 at
world x -2297, y 10331. DO NOT change that card or anything else on the page.

## Files (this folder)
- frame-part1.html: the new top-level frame "leader-backgrounds-hand" (272x88, bg #0C0F17, padding 8, gap 16, a row) holding its first
  child, "bg-hand-ship-window" with rows 0-11.
- bg-hand-ship-window-part2..6.html: rows 12-71 of that child, 12 row divs each, to APPEND in order into "bg-hand-ship-window".
- bg-hand-ship-window-moving-part1.html: the second child "bg-hand-ship-window-moving" with rows 0-11, to APPEND into the frame after the
  first child. Then its part2..6.html append in order into it.
- Every child root is 120x72, every row 120x1. Paper ignores data-name: rename the frame and both children after writing.
- bg-hand-ship-window-1x.png, bg-hand-ship-window-moving-1x.png: the expected pictures (1x, fully opaque).

## Steps
1. Note the page's top-level node count. Find free space just to the right of "card-component-test" (around x -2137, y 10331); move it
   further right or down if anything is there. Nothing may overlap.
2. Write frame-part1.html as a new top-level artboard, move it to that spot, rename it, then append the parts as above (scripted, read
   from disk, never retyped).
3. Check: export "leader-backgrounds-hand" at 1x to ~/Repos/paper-exports/2026-12-16-leader-backgrounds/after/ and compare the two boxes
   (x 8..128 and x 144..264, y 8..80) with the two PNGs. Tolerance 12 per channel (Paper's colour profile shift). Report matches out of
   8,640 for each and the worst difference.
4. Page top-level count is exactly one more than before. Cassia's card unchanged (same bounds).
5. Push the 1x and a 2x export to this branch under design-ref/leader-backgrounds-2026-12-16/after/ (scratch clone under /tmp, never
   ~/Repos/Praedra*). Report node ids and the frame's world position.
