# All 65 leaders redrawn, 2026-12-23
Paul: "Redo a complete update of the dithered portraits for all leaders. What you did for vessa is a good example of the level I'm looking for."
- reg.py: finds each old card's crop in the painting + MediaPipe face landmarks -> reg.json. cut2.py: BiRefNet cutouts (m-<Key>.png, ~20 s each, 8 GB).
- draw.py: figure-only downscale, light sharpen, soft shadow floor, 20 face tones + 22 others in the painting's own colours, eyes and lip line drawn by rule on the measured spots.
- leaders.py: the per-leader exceptions. pack.py writes the game file (VessaLisk is kept as approved v3). sheet.py / roster.py: comparison sheets. Paths expect /tmp/all.
- To add or replace ONE leader: add it to reg.json (reg.py), cut it, look at `sheet.py out.png <Key>`, tune leaders.py, pack.
- Game: PR #674. Paper: JOB.md.

## v2, same day (Paul: "Almost all the eyes are fucked. Check them all" and "Push the contrast more")
- Eyes are no longer drawn by rule: eyewarp() enlarges each painted eye 1.25x onto whole pixels before the downscale; then a dark lid row and one pupil pixel on pale irises. Lightness is sharpened, colour is not (it turned brown eyes blue).
- Contrast: tone curve with the first version's range as the target (con.py measures old vs new). `hold=1` keeps dark skin as dark as painted.
- Always check with h2.py (face beside painting, 7x) for ALL leaders before showing Paul. Needs old-pictures.json (the game file before the redraw) in /tmp/all.

## v3 (2026-12-23, after Paul's pins on v2)
Paul: Placida Ren "doesn't look as good as the previous", Hostilia Saxa "lost a bit of personality", Spurius Cato "face looks bad", Vessa Lisk "her eyes still look bad", Pip Okkel "still fucked", Obol's eye.
- `om` (default 1, .35 with hold): the new drawing takes the spread of light and dark of the leader's first card.
- `split` (.8): cream lights, cool shadows. `hair` (1.7): near-black mass with lighter strands. `nored`: no sore red eye rims. `noglare`: no grey specks on lit skin.
- Pip and Obol have hand-set eyes (`px`). Vessa is now drawn like the rest, her blood drops kept.
- Check with `var4.py out.png "[dict()]" Key Key` (old | new | painting) and `v3sheets.py`.

## v4 (2026-12-23, Paul on Isse "her eyes look soooooooo bad", on Forty-One "redo the eyes")
- `set=True` (`set_eyes`): lash line, 3 px iris with pupil, corners and lower lid on whole pixels; place and colour measured in the painting. At least two rows tall unless the eye is nearly shut. On for 23 leaders with pale or wide eyes (end of leaders.py). Squints and smiles keep the painted eyes: opening them kills the character.
- Isse and Forty-One are hand-set (`px`). Compare with `cmp.py out.png <page>` (without | with) and `near.py`.

## v5 (2026-12-23, Paul on The Chair "you lost the contrast again on this one", pinned on the v1 sheet)
- `gains.py` measures each finished card against the leader's first card (5th to 95th percentile of lightness, face and rest apart) and writes the `fgain`/`ggain` that make up the difference; GAIN at the end of leaders.py. Rerun it after changing a leader's options, then check with con.py: "face flatter than old" must be empty.
- The Chair: sharper grooves (`sharp` 1.4, `om` .8).

- Isse again: always look at 1x too. Pale whites inside a dark lid ring read as round glasses at card size; darker corners and an open lower lid fix it.
- Paper got v5 on 2026-12-23 18:40 Paris (branch claude/paper-leader-redraw-2026-12-23, before/ and after/), without this last Isse fix.
