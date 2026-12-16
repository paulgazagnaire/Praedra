# Job: nine Hand leaders + a leader dropdown in LeaderIllustration (Paul 2026-12-17 00:07 Paris)

Paul: "now do [9 leaders] And add them to the component so i can change the leader and their backgrounds."
Component LeaderIllustration (id Ca3) today: `portrait` (image) + `setting` (dropdown) + Shade layer. File Praedra
01M4XB1NAX45Y7V9FT3DQMTQK1, page UIs---V2--human.

## Files
- img/leader-portrait-<name>.png: the 9 new portraits, 120x72, transparent around the figure. Cassia's portrait is the one already in
  the component (leader-portrait-cassia-ravilla.png in ~/Repos/paper-exports/leader-art/portraits/).
- table.md: dropdown option -> file -> the setting each one shows in the new roster frame.
- expected/<name>-<setting>-1x.png: what each roster instance must look like (shade approximated in plain sRGB: allow some rows to
  differ by a few points in the bottom 32 rows; report the worst).

## Steps
1. Copy the 9 PNGs to ~/Repos/paper-exports/leader-art/portraits/. Back up the component code and export a2OQN + Cassia's card to
   ~/Repos/paper-exports/2026-12-16-leader-illustration/before-roster/.
2. Upload the 9 images to Paper and WAIT until each is online before using it (same workaround as before: off-screen, then delete).
3. Edit the component: replace the `portrait` image prop with a dropdown prop `leader`, options in table.md order (Cassia Ravilla
   first, default), each mapped in the code to its image URL. Keep `setting` and the Shade exactly as they are. Update the comment at
   the top of the code: how to add a leader (upload a 120x72 PNG, add one option + one URL line).
4. Set `leader` = CassiaRavilla on every existing instance (test frame a2OQN, Cassia's card a2OR2, Paul's test-gradient frame) so they
   look exactly as before: re-export and diff with before-roster/: 0 changed pixels expected.
5. New top-level frame "leader-illustration-roster-hand" in free space next to the test frame (nothing may overlap): a wrapping grid,
   5 per row, padding 8, gap 16, bg #0C0F17; 10 instances named after the leader (e.g. "lucan-mordant"), leader + setting as table.md.
6. Export that frame at 1x and 2x; compare each instance with expected/ (tolerance 12; report matches per instance and worst).
7. Push all exports to this branch under design-ref/leader-illustration-2026-12-16/roster/after/. Report the component's props as Paper
   shows them, the roster frame id + position, and the checks. Top-level count: +1 only.
