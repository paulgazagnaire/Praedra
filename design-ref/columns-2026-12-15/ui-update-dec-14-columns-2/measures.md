# ui-update-dec-14-columns-2 — measures (2026-12-15)

Frame 1440 × 810. Top bar 40 tall. Windows start at y = 56.
Source: Paper JSX rendered in headless Chrome; spot-checked against Paper get_node_info (all match).

## Windows

| window | x | width | right edge | gap to next | height |
|--------|---|-------|-----------|-------------|--------|
| CHARTER: INFRASTRUCTURE ("infrastructure-new-frame-1-new-colors") | 16 | 929 | 945 | 21 | 837 (runs 83 px past the 810 frame, clipped) |
| FLEET 2, tab Ships 3 ("fleet-new-frame-1-new-colors") | 966 | 459 | 1425 | 15 to frame edge | 707 |

- 929 is not 2 × 459 + 16 = 934: the infrastructure window ends 5 px short of where a 2-column span would (945 vs 950), so the gap to the fleet window is 21, not 16.
- The infrastructure window has no outer border (the fleet window has a 1 px #182139 border).

## Infrastructure window (929 wide)

- Header "infrastructure": 929 × 176, flex column, gap 32, padding 24 top / 24 sides / 40 bottom, bg #10141E. Content width 881.
  - Title row 881 × 40 (title "CHARTER: INFRASTRUCTURE" 308 wide; controls 80 × 25).
  - Gauges + buttons row 881 × 40, space-between: gauges group 337 × 37 (System energy 159, divider 1 × 36, Raw material 129, gap 24); buttons group 285 × 40, gap 8 ("Ground and military" 180, "Fleets" 97; padding 10 / 16; border 1 px).
- Yard strip: 929 × 99, flex row, gap 1, space-between, bg #182139.
  - 3 yard tiles 292.67 × 99 each (Construction yards, Orbital shipyards, Training facilities), padding 16, gap 16, border 1 px; content 260.67 wide (title row 20, status 30 with a 2 px bar).
  - Arrow column 48 × 99 (two buttons 48 × 48.5, padding 8).
- Body: 929 × 562 (visible), flex column, gap 24, padding 16, bg #090B11. Content width 897.
  - BUILDINGS 3: label 20, gap 16, tile row gap 8: tiles 114 × 56 (padding 8 / 16, border 1 px, icon 32).
  - BUILD: label 20, gap 8, grid 897 × 386 = 3 rows × 4 cards, 1 px gaps on a #182139 ground (gap 1 both ways).
    - Build card 223.5 × 128, flex column, space-between, gap 4, padding 16, bg #0C0F17; content 191.5 wide.

## Fleet window (unchanged design, 459 wide)

Same as in ui-update-dec-14-columns: header 457 × 126 (gap 16, padding 16 / 24 / 24), tab bar 41 (Command 101, Ships 96, Fighters 128.5, Troops 128.5), body padding 16 gap 24, ship cards 136 × 144 in rows of 3 (space-between, 8.5 gutter), rows 16 apart.
