# Job: add a NEW Hand leader, Nine (street informant, a boy of twelve), to the leader dropdowns (Lore Master 2026-12-18: approved painted portrait)
Source: praedra/art/portraits/painted-2026-12-17/nine-portrait.jpg, same pipeline (fit, B 14 tones, code art); hair top at row 4, 2 px lower than the adults, because he is shorter.
preview.png = Cassia, Daedala Voss, Nine on the office background.
1. Back up the LeaderIllustration (Ca3) and CardLeader component code to ~/Repos/paper-exports/2026-12-18-nine/before/;
   export the roster frame "leader-illustration-roster-hand" and the 4 CardLeader cards at 1x.
2. LeaderIllustration, by script: add option `Nine` (label "Nine", his only name) at the END of the `leader` union type and its
   @option doc line, and add ART.leader.Nine = the object in Nine.json, after DaedalaVoss. Nothing else changes.
3. CardLeader, by script: add the same option at the end of its `leader` type and @option line, and the name entry
   Nine: 'Nine' (one line, he has a single name) in its name map, after DaedalaVoss. Nothing else changes.
4. Check: export again; the roster frame and the 4 cards must be 0 px changed. Then make ONE temporary LeaderIllustration
   instance with leader Nine, setting Office, export it at 1x, compare with preview.png's third cell is not needed:
   just push the export; then DELETE that temporary instance. Code search in both components: 0 data:/http/<img/url(.
5. Push before/after + the temporary export to design-ref/leader-illustration-2026-12-16/pixel-code/nine/after/ on any
   claude/ branch and report the branch and commit in 3 lines.
