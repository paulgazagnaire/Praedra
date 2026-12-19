# CardLeader: every card the same height, 2026-12-19

CardLeader (Ca4) in Paper now carries what Paul did in card-leader-reference: 1px #182139 border, 3px top padding,
and a fixed 40px name area with the name centred. Every card is 128 x 133. LeaderIllustration (Ca3) and all instance
overrides are untouched.

- The stored code matches the scripted edit byte for byte. It has no data URIs, http links, image tags or url().
- Pixel comparison at 1x, Display P3 converted to sRGB: the 8 cards that already had the border, and the whole frame
  fleet-new-frame-1-new-colors, changed by 0 px.
- a2OWP (plain Cassia Ravilla) went from 128 x 132 to 128 x 133 and gained the border, as expected.
- Temporary cards Nobody and Ledger (one line) and Sister Wake (two lines): all 128 x 133. Deleted from Paper after export.
- a2GSY, the 128 x 132 parent of Hostilia Saxa's card, is unchanged. It does not clip: the card sticks out 1px below it, as before.

`before/` and `after/` hold the code and the exports. To undo, write `before/CardLeader.Ca4.jsx` back to Ca4.
