# Character-tooltip-info

Read-only export from Paper on 2026-12-18. File "Praedra", page "UIs---V2--human", frame "Character-tooltip-info" (the only top-level frame with that name on the page).

Positions are in px from the top-left outer corner of the frame (border included). Sizes and positions are Paper's measured values; styles are Paper's computed styles.

## Frame

- Size: 258 x 319. No width or height is set: the frame fits its content.
- Column, gap 8, padding 8, border 1px solid #182139, radius 2, background #10141E. Content is 240 wide.
- All text: Pixel Operator (font stack `"PixelOperator", "Pixel Operator", system-ui`). No font weight or letter spacing is set.
- No component instances (no CardLeader, no LeaderIllustration), no images, no design tokens: every colour is a raw hex.
- No shadow, opacity or hover state in the design.

## Colours

| Colour | Used for |
|---|---|
| #10141E | frame background |
| #182139 | frame border, 3 separator lines |
| #B8C2E0 | name, section titles, values |
| #54638A | row labels and their dots |
| #A1ADCE | section arrow icons |

## Text elements

Layer names are leftovers from copied layers (CHARTER, ADMIRAL), so go by the text. `..N..` stands for N dots.

| Text | Layer name | Font size / line height | Colour | x, y | w x h |
|---|---|---|---|---|---|
| Cassia Ravilla | CHARTER | 24px / 30px | #B8C2E0 | 9, 9 | 240 x 30 |
| Stats | ADMIRAL | 16px / 20px | #B8C2E0 | 23, 56 | 33 x 20 |
| Leadership + 2 spaces + ..27.. | ADMIRAL | 16px / 20px | #54638A | 9, 76 | 211 x 20 |
| 150 | ADMIRAL | 16px / 20px | #B8C2E0 | 228, 76 | 21 x 20 |
| Combat + 2 spaces + ..32.. | ADMIRAL | 16px / 20px | #54638A | 9, 96 | 211 x 20 |
| 148 | ADMIRAL | 16px / 20px | #B8C2E0 | 228, 96 | 21 x 20 |
| Espionage + 2 spaces + ..28.. | ADMIRAL | 16px / 20px | #54638A | 9, 116 | 209 x 20 |
| 59 | ADMIRAL | 16px / 20px | #B8C2E0 | 235, 116 | 14 x 20 |
| Diplomacy + 2 spaces + ..28.. | ADMIRAL | 16px / 20px | #54638A | 9, 136 | 209 x 20 |
| 70 | ADMIRAL | 16px / 20px | #B8C2E0 | 235, 136 | 14 x 20 |
| Talent | ADMIRAL | 16px / 20px | #B8C2E0 | 23, 173 | 39 x 20 |
| Unforcastable + 2 spaces + ..23.. | ADMIRAL | 16px / 20px | #54638A | 9, 193 | 210 x 20 |
| 120 | ADMIRAL | 16px / 20px | #B8C2E0 | 228, 193 | 21 x 20 |
| Can train up to + 2 spaces + ..22.. | ADMIRAL | 16px / 20px | #54638A | 9, 213 | 210 x 20 |
| 120 | ADMIRAL | 16px / 20px | #B8C2E0 | 228, 213 | 21 x 20 |
| Can learn from + 2 spaces + ..7.. | ADMIRAL | 16px / 20px | #54638A | 9, 233 | 134 x 20 |
| The Chair (150) | ADMIRAL | 16px / 20px | #B8C2E0 | 152, 233 | 97 x 20 |
| Command | ADMIRAL | 16px / 20px | #B8C2E0 | 23, 270 | 53 x 20 |
| Available ranks + 2 spaces + ..5.. | ADMIRAL | 16px / 20px | #54638A | 9, 290 | 129 x 20 |
| Admiral, General | ADMIRAL | 16px / 20px | #B8C2E0 | 146, 290 | 103 x 20 |

## Lines and arrow icons

| Element | Colour | x, y | w x h |
|---|---|---|---|
| separator line | #182139 | 9, 47 | 240 x 1 |
| arrow icon | #A1ADCE | 9, 61 | 6 x 10 |
| separator line | #182139 | 9, 164 | 240 x 1 |
| arrow icon | #A1ADCE | 9, 178 | 6 x 10 |
| separator line | #182139 | 9, 261 | 240 x 1 |
| arrow icon | #A1ADCE | 9, 275 | 6 x 10 |

Each arrow icon is 5 stacked bars, 2px tall, left-aligned, widths 2 / 4 / 6 / 4 / 2.

## Layout containers

| Container | Direction | Gap | Align / justify | x, y | w x h |
|---|---|---|---|---|---|
| Stats / Leadership / 150 / Combat / 148 / Espionage / 59 / Diplomacy / 70 | column | 0 | start / - | 9, 56 | 240 x 100 |
| Stats | row | 8 | start / space-between | 9, 56 | 240 x 20 |
| Stats | row | 8 | center / - | 9, 56 | 47 x 20 |
| Leadership / 150 / Combat / 148 / Espionage / 59 / Diplomacy / 70 | column | 0 | start / - | 9, 76 | 240 x 80 |
| Leadership / 150 | row | 8 | start / space-between | 9, 76 | 240 x 20 |
| Combat / 148 | row | 8 | start / space-between | 9, 96 | 240 x 20 |
| Espionage / 59 | row | 8 | start / space-between | 9, 116 | 240 x 20 |
| Diplomacy / 70 | row | 8 | start / space-between | 9, 136 | 240 x 20 |
| Talent / Unforcastable / 120 / Can train up to / 120 / Can learn from / The Chair (150) | column | 8 | start / - | 9, 173 | 240 x 80 |
| Talent / Unforcastable / 120 / Can train up to / 120 / Can learn from / The Chair (150) | column | 0 | start / - | 9, 173 | 240 x 80 |
| Talent | row | 8 | start / space-between | 9, 173 | 240 x 20 |
| Talent | row | 8 | center / - | 9, 173 | 53 x 20 |
| Unforcastable / 120 | row | 8 | start / space-between | 9, 193 | 240 x 20 |
| Can train up to / 120 | row | 8 | start / space-between | 9, 213 | 240 x 20 |
| Can learn from / The Chair (150) | row | 8 | start / space-between | 9, 233 | 240 x 20 |
| Command / Available ranks / Admiral, General | column | 0 | start / - | 9, 270 | 240 x 40 |
| Command | row | 8 | start / space-between | 9, 270 | 240 x 20 |
| Command | row | 8 | center / - | 9, 270 | 67 x 20 |
| Available ranks / Admiral, General | row | 8 | start / space-between | 9, 290 | 240 x 20 |

## Things to know when building it

- The dotted leaders are typed "." characters inside the label text, hand-counted per row, not a border or a fill. In game they need to fill the space between label and value.
- "Unforcastable" is the spelling in the design; it is probably a typo for "Unforecastable" (the Talent row may also be meant to show the character's own talent name).
- The design shows one character (Cassia Ravilla) only. It does not show a character with no talent, no teacher, or no available rank.

## Files

- `tree.json`: full node tree, 61 nodes, with sizes, positions and styles
- `jsx.txt`: the frame as JSX, inline styles
- `jsx-with-layer-names.txt`: same, with Paper ids and layer names
- `frame-1x.png` (258 x 319), `frame-2x.png` (516 x 638)
