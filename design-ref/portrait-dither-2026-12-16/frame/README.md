# illustration-portrait-dither-test (Paper export, 2026-12-16)

Source: Paper file "Praedra", page "UIs---V2--human", inside frame "card-component-test". Read only; nothing changed in Paper.

- `illustration-portrait-dither-test.png` / `@2x.png`: the portrait box, 120x72 (240x144).
- `card-component-test.png` / `@2x.png`: the parent card, 136x136, for context.
- `game-icon-leader-civil.png`: the 32x32 pixel icon placed in the box, at 1x.
- `layer-tree.json`: every layer with position, size, fill, text.
- `computed-styles.json`: Paper computed styles per node.
- `*.jsx`: Paper JSX of the box and of the card.

No image layers: the box holds only a 32x32 icon drawn from 46 solid 2px-tall rectangles
(effective 16x16 grid at 2px per pixel), centred in the box (x 44, y 20).
