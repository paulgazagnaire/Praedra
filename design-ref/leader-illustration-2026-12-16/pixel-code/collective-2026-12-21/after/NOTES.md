# Done through Paper's remote connector (2026-12-21, no Mac)
- New component LeaderPortraitsDec21 (Cb5): Brother Nail, Ida Hush, Pip Okkel (repainted) + Nikan Sev, Ives Hart, Ry Bastow, Tavi Varsk (new). Code: LeaderPortraitsDec21.Cb5.jsx (same pixel data as the game's leader-pictures.json).
- CardLeader (Ca4): 4 new options, Oti -> OtiVarsk ('Oti\nVarsk', draws LeaderIllustration's Oti art); for the 7 leaders above it asks LeaderIllustration for the setting only (leader 'None') and draws Cb5's portrait on top (absolute, left 3 top 3 in the padding box, radius 1). Dropdown 56 -> 60.
- Checks: fleet frame + card a2PBC 0 px changed vs before/; 16 temporary cards (None + Office) exported (after/temp-srgb.png, P3 -> sRGB), all 7 portraits within 1 level of the game data at every pixel; temporary artboard deleted.
- NOT done: LeaderIllustration (Ca3) itself is 216 KB of pixel data (before/LeaderIllustration.Ca3.jsx) and can't be rewritten through the connector, so its own dropdown still has the OLD Brother Nail / Ida Hush / Pip Okkel, no new four, and "Oti". Steps 2 and 6 of JOB.md still apply to Ca3 only, by script on the Mac; after that, CardLeader's NEWER list can go and Cb5 can be retired.
- 2026-12-21 later: Mat Thistle (Lore Master, Paul approved) as component PortraitMatThistle (Cb6), CardLeader option 61 'Mat\nThistle' (NEWER list). Game PR #674. Pixel check: fleet frame 0 px changed; his card within 1 level of the game data. (A temp artboard can render half a pixel low: compare at the offset where Brother Nail also matches.) Script: ../mat-thistle.py (fixed crop cx 425 top 82 W 742, forced red #8A2C24 + 3 salt greys).
- Rule from here: each new leader = one small Portrait<Key> component + a CardLeader option; never rewrite LeaderIllustration remotely.
- Sunday (Captain Sunday, rank dropped; key Sunday): component PortraitSunday (Cb7), CardLeader option 62, label 'Sunday'. Game: same PR #674. Fleet frame 0 px changed; her card exact (max 1 level). Scripts ../sun.py (render, crop cx 452 top 86 W 742, neutral tone, gamma 1.1, n 20) then ../sun2.py (re-quantise skin to 9 dark browns, saw to cool steel + 2 reds; red only in teeth/smear).

## Oti Varsk repainted (2026-12-21)
- Source: praedra/art/portraits/painted-2026-12-17/oti-portrait.jpg (new picture, same path). Lore Master's brief: same people as Tavi Varsk (scarlet, hairless, blank eyes).
- Script oti.py: `oti.py 435 88 700 14 95 430` (face centre x 435, top 88, width 700, dither spread 14, blood R<95, eye brightness >430).
  Skin re-quantised to Tavi's scarlet ramp (9 reds, lightest #FC8564); blood on mouth/chin/neck -> #1C0706/#3A0E0B (darker than any skin);
  hook box (195,260)-(360,450) -> cool steel; eye box -> #EECBA2/#E19F7D.
- Game: OtiVarsk replaced in leader-pictures.json on PR #674 (5c00a0a8), playtest PASSED 1609.
- Paper: new component PortraitOtiVarsk (Cb8); CardLeader (Ca4) adds OtiVarsk to NEWER, overlay branch $id "D"; ILLUSTRATION_KEY now empty (Ca3's old Oti art unused).
  Check: temp artboard, rows 0-70 within 3 levels; row 71 cut by the half-pixel render, same on Brother Nail. Artboard deleted.
- Fix (Paul 2026-12-21 23:24 Paris, 'check his left eye'): his left eye (viewer's right, output x 66-69 y 24-25) was too dim for the eye mask and dithered into a dark smear; now set by hand (EYE2 in oti.py). Game commit on #674, Cb8 updated, Paper check rows 0-70 max diff 1.

## Wick (2026-12-21, first painting for her)
- Source wick-portrait.jpg 864x1152. wick.py args `45 260 300 330`: crop cx 440 top 86 W 759; neutral tone, n 14.
  Burn box (430,165)-(520,330) R-G>45 -> pink-red ramp; hair (dark, top 40 rows) -> warm greys #1E1A18..#4D413A; patch box (420,212)-(500,278) L<300, holes filled, quantised from src*0.35 to #060607/#101013/#1C1C21; cord drawn 1 px #141416 both sides; eye hand-set (x47-50, y23-25) with catchlight #F2E8DC.
- Game: key Wick on PR #674, playtest PASSED (63 portraits). Paper: PortraitWick Cb9; CardLeader option Wick (single-line label), NEWER, overlay $id "E". Check rows 0-70 max diff 1.
- Wick v2 (my own fix): suit re-quantised to clean tans (rows from src y300, L>170, R-B<75) so only the shoulder reads scorched; hair box limited to the head. Args `45 260 300 330 170`. Paper Cb9 updated, max diff 1.

## Vessa Lisk (2026-12-21, first painting for her)
- vessa.py `82 711 340 48 61 12 40` (top, width, -, eye x left, eye x right, face spread, mouth row). Crop (88,82)-(799,509).
  Blood = red & (glove boxes | cheek drops (470,262)-(510,320) | collar drops (470,400)-(545,470)) -> #8E1512/#6A0E0C/#A31B16/#4A0807.
  Face box (330,90)-(540,330) fully re-quantised from source with porcelain skin + brown darks (no red); neck box skin + blush; jacket blush pinks.
  Eyes hand-set on rows 26-27 (pale grey-green); closed smile hand-set at row 40.
- Game key VessaLisk on #674 (64 portraits), playtest PASSED. Paper PortraitVessaLisk CbA; CardLeader option, overlay $id "F". Check max diff 1.
- Wick: the Lore Master later swapped in a sharper source; not redone (eye hand-set, patch solid fill: no gain).

## Ushe (2026-12-21, last Collective leader, first painting)
- ushe.py `8 32 48 62 8 2` (skin spread, eye row, eye x left/right, rope R-B, rope R-G). Crop (113,98)-(761,487) = painted.sh auto fit.
  Head+neck re-quantised from a GREY copy of the source to 10 slate tones (no beige); eyes 3 px #050506 each on row 32;
  rope = rope zones (shoulder coils + behind the neck) & brown -> rope browns; red knots dark crimson; coat olive greys.
- Game key Ushe on #674 (65 portraits), playtest PASSED. Paper PortraitUshe CbB; CardLeader option (one-line label), overlay $id "G". Max diff 1.
- Vessa v2 (Lore Master: no jaw): face box to src y372 (args ... 40 372), neck top band gets skin darks for the under-chin shadow.
- Ushe v2 (coordinator: smooth the scalp): scalp above src y240 quantised from a blurred grey copy (sigma 0.8, spread 4); args `8 32 48 62 8 2 240 0.8 4`.

## Ansel Batten (repainted, key AnselBatten, Paper CbC) 2026-12-21
- painted.sh ansel-batten AnselBatten (auto crop 119,72,778,467), then `/tmp/rbg/bin/python ansel.py 10 90 0.22 3.4`.
- Skin: own 10-tone brown palette #1E120C..#C89A74 inside the sk mask (head box 330,95-575,318 with G>=B, plus neck zone with G<R*0.8 to keep the collar out).
- Scars: white top-hat (size 9) > 90 in src 140:465 x 452:575 minus the ear, R-G>15, B>G*0.68; pooled per cell, >0.22 #96625A, >0.44 #B27C72; only on skin.
- Temple crater: src (482,168), r 3.4 px: hollow #3E2219, inner #5A3428, rim #A87268.
- CardLeader: 'AnselBatten' added to NEWER, overlay branch $id H. Paper export vs game rows 0-70: max diff 1. Playtest PASSED (1609 checks). Game commit 589aaae8 on PR #674.
- v2 (Lore Master): ear box src rows 185:256, cols 503:545 masked off the scars; scar tones #936F5D / #AF8875, crater rim #A57E6B (hue 20, saturation x0.9, same lightness). Paper max diff 1, playtest PASSED.

## Vessa Lisk v3 2026-12-22 (Paul: "wtf is wrong with her eyes")
- vessa2.py (reads v2 from the game JSON through dec.py) then ship.py. Head/neck 19 tones from the painting, 3-level dither; jacket 9; gloves 10. No forced porcelain palette.
- v2's faults: eyes were 5 px bars of near-white, 1 row tall, 1-1.5 px off the painting; skin forced to ashen tones; lips lost.
- LESSON: always put a plain downscale of the painting beside the card; if the plain downscale looks better, the card is wrong. Measure eye centres in the painting before hand-setting pixels.
