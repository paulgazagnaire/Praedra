# Leader card: read of the Paper file, 2026-12-19

Paper file "Praedra", page UIs---V2--human. Read only, nothing changed in Paper. Node ids are Paper ids.

## Main finding
`card-leader-reference` (a2OSA) is not a separate hand-drawn frame. It is an instance of CardLeader (Ca4)
(`leader="Mora" setting="ShipWindow" name="Mora"`) with Paul's overrides. It is also the first of the "4 existing" instances.

| | Component code (Ca4) | card-leader-reference (a2OSA) | The 7 cards in fleet-new-frame-1-new-colors |
|---|---|---|---|
| Size | 128 x 132 with a two-line name, 112 with one line | 128 x 133 always | 128 x 133 (all have two-line names) |
| Border | none | 1px solid #182139 | 1px solid #182139 (override) |
| Padding top | 4px | 3px | 3px (override) |
| Name height | hug (20px per line) | fixed 40px | hug |
| Name vertical align | top | centred (`align-content: unsafe center`) | top |

So only the fixed, centred 40px name area is unique to the reference. Sizes for one-line names are computed from the
code, not measured: no placed card other than the reference has a one-line name.

## Reference card layers
Full tree: `card-leader-reference.tree.txt`. Positions of every layer: `card-leader-reference.children-positions.json`.
Styles: `computed-styles.json`. Paths with their fills: `card-leader-reference.expanded.jsx`.

- **card-leader-reference** (frame, 128 x 133 at -2293, 10116): column, gap 8, align centre, width fixed 128, height hug,
  padding 3 / 4 / 8 / 4 (top / right / bottom / left), fill #0C0F17, stroke 1px solid #182139, radius 2, border-box.
  - **picture** (a2OSA.b, LeaderIllustration instance, 120 x 72): fixed size, no shrink, radius 1, clips, shade 60.
    The inside of the card is 118 wide (128 - 2 border - 8 padding), so the 120 picture overhangs the padding by 1px each side
    and sits exactly 4px from the card's outer edge on the left, top and right.
    - **Background** (svg, 23 paths, one per colour)
    - **Shade** (rectangle, 120 x 32 at y 40): linear 180deg in oklab, #00000000 to #00000099
    - **Portrait** (svg, 11 paths, one per colour)
  - **name** (a2OSA.c, text "Mora", 118 x 40 at 4, 83): width fill (stretch), height fixed 40, no shrink, centred both ways.
    Pixel Operator 16px, line height 20px, letter spacing not set, #B8C2E0, pre-wrap, overflow-wrap anywhere.
    40px holds two lines; a third line would spill out equally above and below.

Height: 1 + 3 + 72 + 8 + 40 + 8 + 1 = 133.

## CardLeader instances (9 in the whole file, all on this page)
| id | leader | setting | size | parent |
|---|---|---|---|---|
| a2OSA | Mora | ShipWindow | 128 x 133 | page (card-leader-reference) |
| a2OSC | ClementiaNoll | ShipWindow | 128 x 133 | a2GUV, 425 x 133, in fleet-new-frame-1-new-colors (a2GPE) |
| a2OSD | LucanMordant | ShipWindow | 128 x 133 | a2GUV |
| a2OSE | DecimusVaro | ShipWindow | 128 x 133 | a2GUV |
| a2OT9 | PythiaKallos | ShipWindow | 128 x 133 | a2OT6, 425 x 133, in a2GPE |
| a2OT8 | IlianVenia | ShipWindow | 128 x 133 | a2OT6 |
| a2OT7 | AureliaQuell | ShipWindow | 128 x 133 | a2OT6 |
| a2OT4 | HostiliaSaxa | ShipWindowMoving | 128 x 133 | a2GSY, 128 x 132 (1px shorter than the card), in a2GPE |
| a2OWP | CassiaRavilla (default) | ShipWindow (default) | 128 x 132 | page; plain instance, no overrides |

Overrides win over component code. If border, padding or name height move into Ca4, the matching overrides stay on these
instances until they are reset.

## Component code
- `CardLeader.Ca4.jsx`, `LeaderIllustration.Ca3.jsx`: complete code as the MCP returns it.
- Both list the same 56 leaders, and every one has pixel art in Ca3.
- To add a leader: an option in both components, one ART entry in Ca3, one NAMES entry in Ca4.
- `instances.jsx`: JSX of all 9 instances with their overrides.
- `png/`: the reference and the 3 other cards at 1x and 2x.
