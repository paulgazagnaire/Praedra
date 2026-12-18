# Leader cards: Paper export, 2026-12-18

Source: Paper file "Praedra", page "UIs---V2--human", frame "fleet-new-frame-1-new-colors". Read only; nothing was changed in Paper.

## Components

### CardLeader (the card)
Picture on top, name below. Code: `code/CardLeader.paper.jsx` (as in Paper), `code/CardLeader.export.jsx` (standalone, includes LeaderIllustration).

| Prop | Values | Default |
|---|---|---|
| `leader` | 30 leaders, listed below | `CassiaRavilla` |
| `setting` | `None`, `ShipWindow`, `ShipWindowMoving`, `City`, `Office` | `ShipWindow` |
| `name` | text; a line break splits it in two lines | the leader's name |

### LeaderIllustration (the picture inside the card)
Code: `code/LeaderIllustration.paper.jsx`, `code/LeaderIllustration.export.jsx`.

| Prop | Values | Default |
|---|---|---|
| `leader` | same 30 leaders | `CassiaRavilla` |
| `setting` | same 5 values | `ShipWindow` |
| `shade` | 0 to 100 (%), step 5 | 40; **CardLeader passes 60** |

Layers, bottom to top: Background, Shade, Portrait. With `None` there is no background and no shade.

The frame also uses CardCharacter (special forces). It is not a leader card and is not exported as its own component.

## Which background means what

| `setting` | Use | Source of the meaning |
|---|---|---|
| `ShipWindow` | on board a ship / in a fleet | Paul |
| `City` | on the ground at a system | Paul |
| `Office` | holding a post at a system, such as General | Paul |
| `ShipWindowMoving` | same window with star streaks; probably a fleet in transit | INFERRED: option label "Ship window, moving" and the streaks. Paul did not describe it |
| `None` | transparent, portrait only | component code |

Open point: in the frame the fleet status reads "Moving", yet only the Admiral card (Hostilia Saxa) uses `ShipWindowMoving`. The six Passengers use `ShipWindow`. The design does not say whether that is intended.

## Cards placed in the frame

| Place | Leader | `setting` |
|---|---|---|
| Admiral | HostiliaSaxa | ShipWindowMoving |
| General | empty slot, "Drop a leader here" | - |
| Passengers, row 1 | ClementiaNoll, LucanMordant, DecimusVaro | ShipWindow |
| Passengers, row 2 | PythiaKallos, IlianVenia, AureliaQuell | ShipWindow |

**Override on every placed card, not in the component code:** border 1px solid `#182139`, and padding-top 3px instead of 4px. A build from the component code alone misses the border.
An eighth card (Mora, name "Mora\n.") sits outside the frame on the canvas.

## Sizes (px, at 1x)

- Card: 128 wide, 133 high with a two-line name and the border override. Padding: top 4 (3 with the override), sides 4, bottom 8. Gap picture to name 8. Radius 2.
- Picture: 120 x 72, radius 1, clipped. Pixel art is drawn on a 120 x 72 grid; scale it by whole numbers with nearest-neighbour.
- Shade: bottom 32 of the 72 px, linear top to bottom, black 0% to black 60% (`#00000000` to `#00000099`, in oklab). It sits behind the portrait, so it does not darken the leader.
- Empty slot: 136 x 132, 1px dashed `#182139` (outline, offset -1), padding 8 / 12, centred text.
- Passenger row: 425 wide, cards spread with space-between, min gap 8.
- Frame: 459 x 1327.

## Colours

Card fill `#0C0F17`; card border and slot outline `#182139`; name text `#B8C2E0`. The file defines no design tokens.

Background palettes:
- ShipWindow: #3D434D #14171C #4C535E #747C88 #30353E #1A1D23 #101318 #3A4150 #8A93A3 #05060A #0A0C16 #121528 #1C1B36 #2A2248 #173040 #B8C2E0 #54638A #8E9BC0 #EEF1F8 #3A2C58 #22485A #4B3F72 #5E6672
- ShipWindowMoving: #3D434D #14171C #4C535E #747C88 #30353E #1A1D23 #101318 #3A4150 #8A93A3 #05060A #8E9BC0 #54638A #2C3550 #1E2438 #0A0C16 #121528 #B8C2E0 #1C1B36 #EEF1F8 #173040 #5E6672
- City: #585E6D #646874 #5D606A #282E37 #484F5D #5E687B #78808E #6A778E #67738A #5F636F #606E86 #666E80 #E8C86A #B8923A
- Office: #33373B #272A2E #15171A #3B4148 #45484C #4E5257 #6F8899 #B5BDC8 #646667 #5C5B5A #696866 #636261

Portrait palettes are per leader, in `code/pixel-data.json`.

## Font

Name: `"PixelOperator", "Pixel Operator", system-ui`, 16px, line height 20px, centred. Regular weight (none is set).

## The 30 leaders

CassiaRavilla, LucanMordant, DecimusVaro, IlianVenia, QuintusFerro, JuniaArca, SpuriusCato, HostiliaSaxa, FidelisCensor, AureliaQuell, Colonel8812, ConstansOrdo, TerminusRade, PerpetuaStabil, CyprianGalena, TulliaCinnabar, PlacidaRen, PythiaKallos, MantisDoran, DaedalaVoss, Nine, LucrioVance, ClementiaNoll, Lethe, Obol, Usura, Mora, Damnum, Pignus, TheChair

Paul says only the Hand's leaders are done so far. The code does not tag a side.

## Files

- **No image assets exist in Paper.** Backgrounds and portraits are pixel data in the component code. `code/pixel-data.json` is that data: `pal` = colours; `rows` = run-length rows split by `/`; letter = palette index (a-z then A-Z), `_` = clear, number = run length.
- `backgrounds/`: each background decoded at native 120x72, at 2x, and at 2x with the 60% shade.
- `png/frame_*`, `png/card_*`, `png/illustration_*`: exported by Paper at 2x. They carry a Display P3 profile, so raw pixel values differ from the hex codes; convert to sRGB before sampling.
- `png/all-leaders/`: all 150 combinations (30 leaders x 5 settings), picture only, 240 x 144, sRGB. **Rendered by script from the pixel data, not exported by Paper**, because Paper exports only placed instances. Checked against 13 Paper exports converted to sRGB: within 2/255 per channel, except the 4 rounded corner pixels on cards (radius not drawn here).
- `png/contact-sheet_all-leaders_1x.png`: overview of those 150. Its labels are not part of the design.
- `code/`: also the frame's JSX and layer tree, the placed cards' props, node info and computed styles.
- City and Office are not used on any card in the frame; they appear in Paper only on LeaderIllustration test instances.
