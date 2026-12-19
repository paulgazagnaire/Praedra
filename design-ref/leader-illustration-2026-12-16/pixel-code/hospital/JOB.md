# Job: add a NEW background setting, Hospital (Paul 2026-12-19 16:17 Paris picked the middle row, "B dim .85", of the Lore Master's hospital-v1 sheet)
Shown when a leader is injured. Source: praedra/specs/ui/leader-illustration-2026-12-16/hospital-v1/hospital-picked.png (= hospital-B.png),
120x72, 12 tones, encoded as code art. preview.png = the sheet (row 1 the office, rows 2-4 A/B/C; B is the pick).
1. Back up the LeaderIllustration (Ca3) and CardLeader (Ca4) code to ~/Repos/paper-exports/2026-12-19-hospital/before/; export at 1x the
   9 CardLeader instances, the roster frame "leader-illustration-roster-hand" and the frame fleet-new-frame-1-new-colors.
2. LeaderIllustration, by script: add option `Hospital` (label "Hospital") at the END of the `setting` union type and its @option doc line
   (after Office), and add ART.setting.Hospital = the object in Hospital.json, after Office. The Shade layer must apply to Hospital as to
   the other settings (only None has no shade): check how the code decides and make sure Hospital gets it. Nothing else changes.
3. CardLeader, by script: add the same `Hospital` option at the end of its `setting` union type and @option line. Nothing else changes.
4. Export again: every existing instance 0 px changed. Place ONE temporary CardLeader (leader CassiaRavilla, setting Hospital), export it at
   1x and 2x, then DELETE it. Code search in both: 0 data:/http/<img/url(.
5. Push before/after + the temporary export to design-ref/leader-illustration-2026-12-16/pixel-code/hospital/after/ on any claude/ branch
   and report the branch and commit in 3 lines.
