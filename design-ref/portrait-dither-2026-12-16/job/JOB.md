# Job: Cassia Ravilla's dithered portrait into "illustration-portrait-dither-test" (Paul 2026-12-16)

Paul: create a dithered portrait of a Hand character (Cassia Ravilla) in the frame "illustration-portrait-dither-test". Portrait only, no
background (backgrounds will change with the character's assignment).

Paper: file "Praedra" 01M4XB1NAX45Y7V9FT3DQMTQK1, page "UIs---V2--human". The frame sits inside "card-component-test" (136x136 at
world x -2297, y 10331): a 120x72 box, bg #090B11, content centred, holding today "game-icon-leader-civil" (32x32 icon).

## Files (this folder)
- portrait-A.html: the portrait as pixel layers, 120x72 at 1 px per pixel, transparent outside the figure (flex rows of runs, no absolute
  positioning). Colours: the game's calm "you" ramp #2D5188 / #70A8DA / #A9CFE5 / #C5DDE7. Atkinson dither.
- A-atkinson-1x.png: the same picture as a PNG (1x), for comparison only. sheet.png: the three options shown to Paul.

## Steps
1. Back up the frame first: export "card-component-test" at 2x to ~/Repos/paper-exports/2026-12-16-portrait-dither/before/ (and its JSX).
2. Inside "illustration-portrait-dither-test": hide "game-icon-leader-civil" (set it invisible, do NOT delete it, so Paul can switch back),
   then write portrait-A.html as a child of the box. Its root layer is named "portrait-cassia-ravilla-dither" (rename it after writing,
   Paper ignores data-name). It must stay 120x72 and centred in the box (the box is exactly 120x72, so it fills it).
3. Check: export "card-component-test" at 1x and 2x to ~/Repos/paper-exports/2026-12-16-portrait-dither/after/, and compare the 1x box
   area (x 8..128, y 8..80 of the card) with A-atkinson-1x.png composited on #090B11: expect identical pixels.
4. Nothing else on the page changes: top-level node count before/after, and the card's other children (the name text) keep their bounds.
5. Report: node ids, the pixel check numbers, anything Paper changed. Commit nothing.
