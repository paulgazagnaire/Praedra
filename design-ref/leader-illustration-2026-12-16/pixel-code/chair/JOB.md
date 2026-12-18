# Job: add a NEW Hand leader, The Chair, to the leader dropdowns (Lore Master 2026-12-18: Paul approved the painted portrait)
Source: praedra/art/portraits/painted-2026-12-17/the-chair-portrait.jpg, same pipeline (B 14 tones, code art), fitted on the MASK width
(the crown makes the head taller), crown top at row 1. preview.png = Cassia on Office, then The Chair on Office, Ship window, City.
1. Back up the LeaderIllustration (Ca3) and CardLeader component code to ~/Repos/paper-exports/2026-12-18-the-chair/before/;
   export the roster frame "leader-illustration-roster-hand" and the 4 CardLeader cards at 1x.
2. LeaderIllustration, by script: add option `TheChair` (label "The Chair") at the END of the `leader` union type and its
   @option doc line, and add ART.leader.TheChair = the object in TheChair.json, after Pignus. Nothing else changes.
3. CardLeader, by script: add the same option at the end of its `leader` type and @option line, and the name entry
   TheChair: 'The Chair' (one line) in its name map, after Pignus. Nothing else changes.
4. Check: export again; the roster frame and the 4 cards must be 0 px changed. Then make ONE temporary LeaderIllustration
   instance with leader TheChair, setting Office, export it at 1x and push the export; then DELETE that temporary instance.
   Code search in both components: 0 data:/http/<img/url(.
5. Push before/after + the temporary export to design-ref/leader-illustration-2026-12-16/pixel-code/chair/after/ on any
   claude/ branch and report the branch and commit in 3 lines.
