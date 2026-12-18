# Job: replace Lethe's art with the Lore Master's better take (2026-12-18, same path)
preview.png = Cassia, Lethe (first take, now in Paper), Lethe (new take).
1. Back up the LeaderIllustration (Ca3) code to ~/Repos/paper-exports/2026-12-18-lethe-v2/before/; export the roster frame and the 4 CardLeader cards at 1x.
2. Replace ONLY ART.leader.Lethe in LeaderIllustration with the object in Lethe.json (script, never retype). Nothing else changes; CardLeader unchanged.
3. Export again: roster and 4 cards 0 px changed. Export one temporary Lethe + Office instance at 1x, then delete it. Code search: 0 data:/http/<img/url(.
4. Push before/after + the temporary export to design-ref/leader-illustration-2026-12-16/pixel-code/lethe-v2/after/ on any claude/ branch; report branch and commit in 3 lines.
