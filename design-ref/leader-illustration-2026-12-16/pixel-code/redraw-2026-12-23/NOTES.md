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
