# Job: Fidelis Censor's new painted portrait (Lore Master 2026-12-18: "Same treatment as the others")
Source: praedra/art/portraits/painted-2026-12-17/fidelis-censor-portrait.jpg , cut with rembg, fitted with crop.py (hair top row 2,
head ~30.5 px wide, centre x 58), B settings (14 tones), side fade, encoded as code art. preview.png = Cassia, Saxa, old Censor, new Censor.
1. Back up the LeaderIllustration code to ~/Repos/paper-exports/2026-12-18-censor/before/; export the roster frame
   "leader-illustration-roster-hand" and the 4 CardLeader cards that exist at 1x.
2. Replace ONLY ART.leader.FidelisCensor in the component code with the object in FidelisCensor.json (script, never retype).
3. Export again: only Censor's roster cell changes, every other cell and card 0 px. Code search: 0 data:/http/<img/url(.
4. Push before/after to design-ref/leader-illustration-2026-12-16/pixel-code/censor/after/. Report in 3 lines.
5. Push to claude/portrait-dither-1797455000 itself (this thread's own branch; a plain fast-forward push is fine).
