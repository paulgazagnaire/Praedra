# Job: replace the Office background (Paul 2026-12-19 16:11 Paris picked the middle row, "B dim .85", of the Lore Master's office-v3 sheet)
Source: praedra/specs/ui/leader-illustration-2026-12-16/office-v3/office-picked.png (= office-B.png), 120x72, 12 tones, encoded as code art.
preview.png = the sheet: row 1 the old office, rows 2-4 A/B/C; B is the new one.
1. Back up the LeaderIllustration (Ca3) code to ~/Repos/paper-exports/2026-12-19-office-v3/before/; export at 1x the 9 CardLeader
   instances, the roster frame "leader-illustration-roster-hand" and the frame fleet-new-frame-1-new-colors.
2. Replace ONLY ART.setting.Office in LeaderIllustration with the object in Office.json, by script (never retype). Nothing else changes;
   CardLeader unchanged.
3. Export again. Expected: only instances set to Office change (list them with ids). Every instance on ShipWindow, ShipWindowMoving, City
   or None: 0 px changed. Place ONE temporary CardLeader (leader CassiaRavilla, setting Office), export it at 1x and 2x, then DELETE it.
   Code search in Ca3: 0 data:/http/<img/url(.
4. Push before/after + the temporary export to design-ref/leader-illustration-2026-12-16/pixel-code/office-v3/after/ on any claude/
   branch and report the branch, commit and which instances changed in 3 lines.
