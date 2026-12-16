# Job: Cassia Ravilla in colour, into "illustration-portrait-dither-test" (Paul 2026-12-16)

Paul asked for the dithered portrait in colour. Same box as before: file "Praedra" 01M4XB1NAX45Y7V9FT3DQMTQK1, page "UIs---V2--human",
card "card-component-test" (136x136 at world x -2297, y 10331), box "illustration-portrait-dither-test" (120x72, bg #090B11).
Inside the box today: "game-icon-leader-civil" (hidden) and "portrait-cassia-ravilla-dither" (the blue portrait, visible).

## Files (this folder)
- color-part1.html: the new root layer (120x72 flex column) with pixel rows 0-11. Its root is the layer to name
  "portrait-cassia-ravilla-dither-color" (Paper ignores data-name: rename after writing).
- color-part2.html .. color-part6.html: rows 12-23, 24-35, 36-47, 48-59, 60-71. Each is 12 row divs to APPEND, in order, as children
  of that root layer (after the rows already there). Every row is exactly 120x1.
- portrait-color.html: the whole thing in one piece, for reference only (too big to write at once).
- B-color-12-1x.png: the expected result (1x, transparent outside the figure). C-color-7-1x.png and sheet-color.png: for Paul, not for Paper.

## Steps
1. Back up first: export "card-component-test" at 2x to ~/Repos/paper-exports/2026-12-16-portrait-color/before/.
2. In "illustration-portrait-dither-test": hide "portrait-cassia-ravilla-dither" (display none, do NOT delete it). Leave the hidden icon as is.
3. Write color-part1.html as a child of the box, rename its root "portrait-cassia-ravilla-dither-color", then append parts 2-6 into that
   root in order. It must sit at x 0, y 0 of the box and stay 120x72 (72 rows).
4. Check: export "card-component-test" at 1x to ~/Repos/paper-exports/2026-12-16-portrait-color/after/ and compare the box area
   (card x 8..128, y 8..80) with B-color-12-1x.png composited on #090B11. Paper exports carry a small colour-profile shift, so compare
   with a tolerance (each channel within 12) and report how many of the 8,640 pixels match, plus the worst difference.
   The 4 box corners may differ (corner radius).
5. Nothing else on the page changes: top-level node count before/after; the card's name text keeps its bounds.
6. Report: node ids, row count of the new root, the pixel check numbers. Push the after/ export PNGs to this same git branch under
   design-ref/portrait-dither-2026-12-16/after-color/ (work in a scratch clone outside ~/Repos/Praedra*, never touch those clones).
