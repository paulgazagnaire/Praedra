# CardLeader and CardShip component updates in Paper, 2026-12-19

- **CardLeader (Ca4):** new boolean prop `injured` (label "Injured", default off). On: the icon from the `CardLeaderUpdated` frame, 32 x 32 at (84, 36) in the picture.
- **CardShip (Ca2):** look rewritten to match the `CardShip` frame (128 x 173, picture 120 x 72). Same prop names and defaults.
- `before/` and `after/` hold the component code and 1x exports (temporary cards also at 2x). Writing the `before/` code back restores the old components.
- `pixel-checks.txt` holds every comparison. Both components match their frames with 0 px difference; all 8 CardLeader instances are 0 px changed.
- The three `tmp-*` cards were temporary and are deleted from Paper.
- On `ui-update-dec-14-columns` only the Edict card is a CardShip instance. Decree beside it is plain layers and keeps the old look.
