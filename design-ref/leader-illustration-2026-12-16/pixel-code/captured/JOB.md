# Job: add a NEW background setting, Captured (Paul 2026-12-19 18:20 Paris picked the middle row, B, of the Lore Master's cell-v1 sheet)
Shown when a leader is captured: the Hand's interview cell (matte black, one overhead light, locked door with a small red light).
Source: praedra/specs/ui/leader-illustration-2026-12-16/cell-v1/cell-picked.png (= cell-B.png), 120x72, 13 tones (keep the red #9E1A17),
encoded as code art in Captured.json. preview.png = Paul's sheet (row 1 the hospital, rows 2-4 A/B/C; B is the pick).
Same as the Hospital job (../hospital/JOB.md), one option later:
1. Back up the LeaderIllustration (Ca3) and CardLeader (Ca4) code to ~/Repos/paper-exports/2026-12-19-captured/before/; export at 1x the
   CardLeader instances, the roster frame "leader-illustration-roster-hand" and the frame fleet-new-frame-1-new-colors.
2. LeaderIllustration, by script: add option `Captured` (label "Captured") at the END of the `setting` union type and its @option doc line
   (after Hospital), and add ART.setting.Captured = the object in Captured.json, after Hospital. The Shade layer must apply to Captured as
   to the other settings (only None has no shade). Nothing else changes.
3. CardLeader, by script: add the same `Captured` option at the end of its `setting` union type and @option line. Nothing else changes.
4. Export again: every existing instance 0 px changed. Place ONE temporary CardLeader (leader CassiaRavilla, setting Captured), export it at
   1x and 2x, then DELETE it. Code search in both: 0 data:/http/image tags/url(.
5. Push before/after + the temporary export to design-ref/leader-illustration-2026-12-16/pixel-code/captured/after/ on any claude/ branch
   and report the branch and commit in 3 lines.
