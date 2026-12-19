# CardShip, read from Paper on 2026-12-19

The top-level frame `CardShip` (one card) is plain layers, not an instance of the CardShip component (Ca2). Ca2 still holds a different, older design.

## Frame (`frame.jsx`)
- Card 128 x 173, `#0C0F17`, border 1 px solid `#182139`, radius 2. Padding 3 top, 4 sides, 8 bottom. Column, gap 8.
- Picture box 120 x 72 at (4, 4) from the outer corner, `#242424`, no radius. Ship 64 x 32, centred, at (32, 24): 26 rectangles.
- Text block 118 x 80 at (5, 84), side padding 8, so rows are 102 wide starting at x 13. Four 20 px rows, no gap.
- All text: Pixel Operator 16 px, line height 20 px.
- Name row (y 84): arrow 6 x 10 `#A1ADCE` (5 rectangles), gap 8, then `Edict` `#B8C2E0`, left aligned.
- Stat rows, label left `#54638A`, value right `#B8C2E0`, space-between:
  - y 104 `Squadrons` / `12/12`
  - y 124 `Troops` / `4/9`
  - y 144 `Hull` / `5000/5000`
- The frame has no props.

## Component Ca2 (`Ca2-CardShip.tsx`)
Props (default): name ("Edict"), fighters (6), fightersMax (12), troops (4), troopsMax (9), hull (5000), hullMax (5000), picture (slot, Edict ship).

| | Frame | Component |
|---|---|---|
| Size | 128 x 173 | 136 x 144 |
| Card background, border, padding | yes | none |
| Picture | 120 x 72 `#242424` | 136 x 80 `#0C0F17` |
| Gap under picture | 8 | 4 |
| Name | left, with arrow | centred, no arrow |
| Fighters / troops | one labelled row each | one 92 px row, 16 px icons, no labels |
| Values | `#B8C2E0` | `#54638A` |
| Hull | labelled row | centred, no label |
