# Job: replace Mora's art with the Lore Master's replaced painting (2026-12-18, same path, warm backdrop)
preview.png = Mora first take (now in Paper) left, Mora new take right, both on Office with 60% shade.
1. Back up the LeaderIllustration (Ca3) code to ~/Repos/paper-exports/2026-12-18-mora-v2/before/; export the roster frame and the 4 CardLeader cards at 1x.
2. Replace ONLY ART.leader.Mora in LeaderIllustration with the object in Mora.json (script, never retype). Nothing else changes; CardLeader unchanged.
3. Export again: roster and 4 cards 0 px changed (P3 to sRGB). Export one temporary Mora + Office instance at 1x, then delete it. Code search: 0 data:/http/<img/url(.
4. Push before/after + the temporary export to design-ref/leader-illustration-2026-12-16/pixel-code/mora-v2/after/ on any claude/ branch; report branch and commit in 3 lines.
