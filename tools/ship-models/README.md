# Ship models (tactical space battle)

Turns the Ship Designer's hulls into the game's model files. The hulls are drawn by code on the design canvas "Praedra ships, dithered"
(`/mnt/project-files/praedra/look-dev/ships-dithered/logic.js`, the same code as `look-dev/ship-kit/logic.js`). This tool runs that
code unchanged in Node with the real three.js (0.147, the canvas's version) and no browser, calls the canvas's own `rebuild()` for
every class, and writes what it built to `godot/art/ships/`. Nothing is redrawn or copied by hand, so a model cannot drift from its
design.

```
cd tools/ship-models
npm install                      # once: three 0.147
node convert.js --pull           # copy the shared folder's current logic.js into source/, then convert every class
node convert.js                  # convert from source/logic.js (the copy this repo's models were made from)
node convert.js --check          # fail if godot/art/ships differs from what source/logic.js makes now
```

After any change on the canvas: `node convert.js --pull`, look at the line-up (below), commit `source/logic.js` and `godot/art/ships/`.
The same input always gives the same bytes (no time stamps), so a re-run with no design change shows no diff.

`--check` is a MANUAL step (CI does not run Node): run it before a PR that touches `source/logic.js` or `godot/art/ships/`.
CI does check that `index.json` lists exactly the classes of `data/design/combat-ship-stats.csv`
(core.tests `ShipModelIndexTests` SM1), so a renamed class cannot leave its model behind. Regenerate in batches, not for every
canvas tweak: the .pship files are committed as they are (no LFS); raise it again if `godot/art/ships/` grows past about 30 MB.

## What it writes

- `godot/art/ships/<id>.pship`: one gzip file per class (layout at the top of `convert.js`). Positions are kept to 1/65,535 of the
  model's box, colours as sRGB bytes (the mid tone of each colour's four-tone ramp, as the canvas stores them). Corners are shared only
  where position and colour both match, so faces keep their flat colours; the game's shader makes flat normals itself.
- Two lower-detail versions per ship for far views: the same mesh with its small parts left out (a part = faces that touch: a box,
  a gun, a plate). Version 1 drops parts under 2% of the ship's length, version 2 under 8%. Nothing is moved or reshaped. The game swaps
  to them by camera distance (`ShipModels.Spawn`).
- `godot/art/ships/index.json`: every class of `data/design/combat-ship-stats.csv` with its model, triangles, size in metres, the lore
  length and a flag when the model is more than 15% off it. The flag is a note, not an error: the converter measures over everything
  (engine bells and bow gear included) while the lore tables give the hull alone, so the Mandate (900 m hull, 1,070 m over everything)
  and the Writ are flagged and correct (Ship Designer, 2026-12-12). Battle footprints come from the rule sheet, never from model size.
  The harvester has no model: `standIn: true`.

## The new battle's own ships (`--battle`)

```
node convert.js --battle           # from source/battle/logic.js into godot/art/ships-battle/
node convert.js --battle --check   # fail if godot/art/ships-battle differs from what that source makes now
```

The new space battle (`godot/Scripts/Battle/Space/`) draws the Ship Designer's rebuilt ships: the Mandate, Writ, Rake and Wasp of the target pictures
(approved by Paul 2026-12-23) and since 2026-12-24 the other 33 (his card: "Yes, all of them"). In these battles only: the map, the windows and the normal game keep
their models, so these have a source and a folder of their own and never touch `godot/art/ships/`. The harvester is never in a battle and is not converted.
`source/battle/logic.js` is the frozen copy from `specs/space-combat/tactical/first-scene-source/approved-ships-2026-12-23/`; do not
refresh it with `--pull`, and show Paul a changed Mandate, Writ, Rake or Wasp before it goes in.

`index.json` there also says, for each ship, read from the same code: `light` = where its engines burn and how big each bell is, the nozzles that turn it (`jets`), which
places see no sky (hangars, gaps) and how its steel is painted; `turrets` = every gun with its box, its barrels, what it turns around (`pivot`), where it points (`ahead`)
and whether it is built into the hull (`fixed`). `SpaceGuns.cs` finds the pieces of each gun in the model by its box and swings them.

```
node battle-guns.js            # which gun fires when: writes the turrets of every class but the first four into data/design/space-turrets.csv
node battle-guns.js --check    # compares each side's shells with data/design/weapons.csv and lists every class
```

It gives each side of a ship the guns of its model that can fire that way past the ship's own hull, and shares out the shells of `weapons.csv` over their barrels, so that
the sum is exactly the data's. The first four classes were done by hand and stay as they are.

A sheet of all of them in the battle's light: `-- --space-still /tmp/s.png sheet=all` (one picture each; `swing=60` turns every turret).

## Sizes

Capital hulls are all built at 45 m a model unit on the canvas, so their true relative sizes come straight from the code (Edict
2,980 m over its engine bells, Mandate 1,070 m, Bond 311 m). Fighters and drones are built at their own working scales, so they are
sized to the lore length (`classes.csv`, from specs/creative/12 §7 and 10 §8). Axes in the files: bow +X, up +Y, starboard +Z; the game
loader turns them to Godot's bow -Z.

## Checking the models in the game

```
cd godot
G=/path/to/Godot_v4.7.1-stable_mono_linux.x86_64
xvfb-run -a $G --path . --resolution 1440x810 -- --ship-lineup /tmp/all.png all              # every capital ship at true relative size
xvfb-run -a $G --path . --resolution 1440x810 -- --ship-lineup /tmp/hand.png gallery-hand    # one cell each: gallery-hand, gallery-collective, gallery-fighters
xvfb-run -a $G --path . --resolution 1440x810 -- --ship-lineup /tmp/far.png gallery-hand --far 2   # the far versions
```

## Illustrations

The hover cards' ship pictures are not files: `godot/Scripts/Ui/ShipPortrait.cs` draws each one from the class's model above, from the
canvas's "Bow 3/4" camera with the dither on (Paul 2026-12-15). So a re-converted model changes its illustration too. To see them all:

```
xvfb-run -a $G --path . --resolution 1440x810 -- --ship-portraits /tmp/p.png hand      # or collective, fighters
```
