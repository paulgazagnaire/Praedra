# Job: Lore Master's new Collective paintings (Paul approved 2026-12-21): Brother Nail REPLACED, Nikan Sev / Ives Hart / Ry Bastow / Tavi Varsk NEW; Oti RENAMED Oti Varsk (Paul 2026-12-21)
preview.png = the four dithered portraits (top) beside their paintings (bottom). Game: PR on branch m5/leader-portraits-4 (same art).
1. Back up the LeaderIllustration (Ca3) and CardLeader (Ca4) component code to ~/Repos/paper-exports/2026-12-21-collective-four/before/;
   export the roster frame "leader-illustration-roster-hand" and every CardLeader card on the page at 1x.
2. LeaderIllustration, BY SCRIPT (never retype): replace ONLY ART.leader.BrotherNail with the object in BrotherNail.json, ART.leader.IdaHush with IdaHush.json and ART.leader.PipOkkel with PipOkkel.json (both repainted 2026-12-21). Then, reading
   new-leaders.json in order, append option `key` (label = label) at the END of the `leader` union type and its @option doc line (after the
   current last option), and add ART.leader.<key> = art after the current last ART.leader entry.
3. CardLeader, by the same script: append the same four options at the end of its `leader` type and @option line, and the name entries
   <key>: '<card>' in its name map after the current last entry, writing the newline as \n like the existing two-line entries.
4. Check: export again; the roster frame and every CardLeader card 0 px changed (Display P3 -> sRGB) unless it shows Brother Nail
   (then only that picture changes; same for Ida Hush and Pip Okkel). Make ONE temporary CardLeader per new leader (NikanSev, IvesHart, RyBastow, TaviVarsk, setting Office) and one with
   BrotherNail, export at 1x, push them, then DELETE the temporary cards. Code search in both components: 0 data:/http/<img/url(.
   Report the dropdown count (previous + 4).
5. Push before/after + temporary exports to design-ref/leader-illustration-2026-12-16/pixel-code/collective-2026-12-21/after/ on any
   claude/ branch; report the branch and commit in 3 lines.
6. (Added 2026-12-21) RENAME Oti in both components, by script: option key Oti -> OtiVarsk (label "Oti Varsk") in the `leader` type and
   @option line of LeaderIllustration and CardLeader; ART.leader.Oti -> ART.leader.OtiVarsk (same art, unchanged); CardLeader name map
   entry Oti -> OtiVarsk: 'Oti\nVarsk'. Any card on the page set to Oti gets leader OtiVarsk (its pixels change only in the name).
   Dropdown count after all steps: 56 + 4 = 60.
