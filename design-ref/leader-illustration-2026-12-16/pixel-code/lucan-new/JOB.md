# Job: Lucan Mordant's new official portrait in the leader components (Paul 2026-12-17 23:47 Paris, via the Lore Master thread:
# "send the image to the ui designer so it can update the components")

1. Back up the LeaderIllustration component code to ~/Repos/paper-exports/2026-12-17-lucan-new/before/ and export the roster frame
   leader-illustration-roster-hand + the CardLeader test card (Lucan Mordant + City) at 1x.
2. In LeaderIllustration's code, replace ONLY the value of ART.leader.LucanMordant with the object in LucanMordant.json (script reads
   the file; never retype). Nothing else changes (other leaders, settings, Shade, shade prop, comment).
3. Export again; Lucan's roster cell and the CardLeader test card must show the new Lucan; every other cell 0 changed pixels.
4. Code search: 0 hits for data:, http, <img, url(. Push before/after to design-ref/leader-illustration-2026-12-16/pixel-code/lucan-new/after/.
