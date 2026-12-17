# CardLeader: report (2026-12-17)

Paul: "Make the "card-leader" frame a component." Done in Paper file Praedra, page UIs---V2--human.

## Result
- New component **CardLeader** (id `Ca4`). It nests **LeaderIllustration** (`Ca3`) for the 120x72 picture and has live text for the name.
- The original `card-leader` frame is now one CardLeader instance, same layer name, same place (-2293, 10116), same size 128x132.
- Diff: after/ vs before/ PNG exports are **byte-identical** at 1x and 2x, so 0 changed pixels (same Display P3 profile on both sides).
- Test instance `card-leader-test-LucanMordant-City` sits 52 px under it (after/card-leader-test-LucanMordant-City@2x.png).
- No images: CardLeader and LeaderIllustration export code has 0 hits for `data:`, `http`, `<img`, `url(`.

## Props, as Paper shows them
1. `leader`: dropdown, 10 leaders, default Cassia Ravilla. Also sets the default name.
2. `setting`: dropdown None / Ship window / Ship window, moving / City / Office, default Ship window.
3. `name`: text. Defaults to the leader's name on two lines ("Cassia\nRavilla"); type your own to override.

## What the frame held, and how it is reproduced
- Card: #0C0F17, radius 2, column, gap 8, padding 4/4/8/4, width 128.
- Picture: a LeaderIllustration instance (CassiaRavilla, ShipWindow) carrying two overrides Paul made by hand:
  radius 1 px, and a darker shade (bottom edge 60% black, #00000099, instead of the default 40%).
  - Radius: CardLeader passes `style={{ borderRadius: 1px }}` to the nested LeaderIllustration.
  - Shade: I added a non-breaking `shade` number prop (0-100 %, default 40) to LeaderIllustration; CardLeader passes 60.
    Default 40 keeps every other LeaderIllustration instance exactly as before (diff in code/LeaderIllustration-shade-prop.diff).
- Name: Pixel Operator 16/20, #B8C2E0, centred, pre-wrap.

## Notes
- The shade is a CSS linear-gradient (code, not an image). It was already in LeaderIllustration before this job.
- Paul's screenshot of broken-image icons ("leader-illustration-component-test", "card-compon...") showed the old image-based
  LeaderIllustration. That frame now renders the code-drawn art correctly (checked by screenshot today).
- Elsewhere on the page, older hand-made layers still use uploaded images (background-image url(...)), e.g. "Space control panel",
  "Pixelated Earth". Not touched here; out of scope.
- Backup of the original frame: before/card-leader.jsx (+ PNGs), also in ~/Repos/paper-exports/2026-12-17-card-leader/before/.
