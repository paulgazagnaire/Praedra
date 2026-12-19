# CardLeaderUpdated, read from Paper on 2026-12-19

**The CardLeader component (Ca4) was not changed.** Its live code is byte-identical to the newest backup
(`paper-exports/2026-12-19-captured/after`). So is LeaderIllustration (Ca3). Against the older `before/` backup the only
difference is the `Captured` option, which was already added earlier that day (`Ca4-diff.txt`).

The top-level frame `CardLeaderUpdated` (128 x 133) is plain layers, not an instance of CardLeader. Its picture is still an
instance of LeaderIllustration (CassiaRavilla, setting Hospital, shade 60). Border, padding, gap and name styles match Ca4.
The differences from Ca4 are the added icon layer and `position: relative` on the card.

## Injured icon: layer `icon-leaders-injured-good`
- Drawn as 14 plain rectangles (no image, URL or SVG). Heartbeat line on a 2 px grid, all `#6DBA8D`. See `icon.jsx`.
- Box 32 x 32, background `#0C0F17B3` (card colour, 70% opacity), radius 1 px, no border.
- Absolute, left 87 / top 39 inside the card's 1 px border = (88, 40) from the card's outer corner = (84, 36) in the 120 x 72 picture.
  That leaves 4 px to the picture's right and bottom edges. It sits above the picture.
- No prop or condition shows it. Neither component knows about "injured".
- Same 14 rectangles as the icon sheet `All game icons - calm colours - 2026-11-28 > Leaders > row-leader-status > Injured`
  (there without a background). The sheet also has a separate 16 x 16 drawing, `icon-leaders-injured8-good`. See `icon-sheet-row.jsx`.

## Captured
No card on the frame uses it (the frame has one card, Hospital). A temporary CardLeader instance (CassiaRavilla, Captured) was
placed, exported and deleted; a lookup confirmed it is gone. It rendered byte-identical to the earlier Captured export.
- `CardLeader-CassiaRavilla-Captured@2x.png`: real Paper export, no icon.
- `captured-with-icon-COMPOSITE@2x.png`: NOT a Paper export. The icon export pasted on the Captured export at Paul's position.

PNGs carry an embedded colour profile, so raw pixel values differ from the hex codes. Take colours from the JSX.
