# ui-update-dec-14-columns — measures (2026-12-15)

Frame 1440 × 810. Top bar 40 tall. Windows start at y = 56 (16 below the top bar).
Source: Paper JSX rendered in headless Chrome; 10 nodes spot-checked against Paper get_node_info, all match.

## Columns (3 fleet windows, "fleet-new-frame-1-new-colors")

| # | holds | x | width | right edge | gap to next | height |
|---|-------|---|-------|-----------|-------------|--------|
| 1 | FLEET 1, tab Command | 16 | 459 | 475 | 16 | 1309 (runs past the 810 frame, clipped) |
| 2 | FLEET 1, tab Ships 3 | 491 | 459 | 950 | 16 | 707 |
| 3 | FLEET 2, tab Ships 3 (6 ships) | 966 | 459 | 1425 | 15 to frame edge | 707 |

Left margin 16, column gap 16, right margin 15. Window border 1 px #182139, so inner width 457.

## Inside one fleet window (same in all 3)

- Header "fleet": 457 × 126, flex column, gap 16, padding 16 top / 24 sides / 24 bottom, bg #10141E. Content width 409.
  - Title row 409 × 40 (title 92 wide, controls group 80 × 25: drag 26, fold 24, close 24).
  - Status block 409 × 30: line 409 × 20 (gap 8), bar 409 × 2 split 286.3 (70 %) + 122.7.
- Tab bar: 457 × 41, flex row, gap 1, space-between, bg #182139. Tabs: Command 101, Ships 96, Fighters 128.5, Troops 128.5. Tab padding 10 / 24 (Command, Ships) and 10 / 16 (Fighters, Troops); each tab has a 1 px #182139 border.
- Body: flex column, gap 24, padding 16, bg #090B11. Content width 425. Height 538 in columns 2-3, 1140 in column 1.
- Ships tab grid: rows 425 × 144, row gap 16, row = flex row, gap 8, space-between. Ship card 136 × 144 (flex column, gap 4); cards at x 0 / 144.5 / 289 inside the row, so the gutter is 8.5.
- Command tab (column 1):
  - Fleet actions: label 20, gap 8, button row 40 tall, gap 8 (buttons 130 / 86 / 64 × 40, padding 10 / 16, border 1 px).
  - Fleet behavior: 296 × 68; toggle 169 × 40 (padding 2, gap 2, bg #05060A).
  - Fleet command: label + gap 16 + row 425 × 160 (gap 8): leader slots 136 × 160.
  - Passengers: 2 rows 425 × 124, row gap 16, space-between (cards 136 wide).
  - Special forces: 3 rows 425 × 104, row gap 16, space-between (cards 136 wide).
  - Sections 24 apart.
