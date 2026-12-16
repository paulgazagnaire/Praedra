# Job: add the city background (Paul picked "Dusk", 2026-12-16 23:18 Paris)

Prerequisite: the LeaderIllustration component and the frame "leader-illustration-component-test" from ../JOB.md exist.
1. Copy img/leader-bg-hand-city.png to ~/Repos/paper-exports/leader-art/backgrounds/.
2. In "leader-illustration-component-test", append a fifth instance "cassia-city" (portrait Cassia, background leader-bg-hand-city.png),
   after "cassia-ship-window-moving" and before the 2x one. Change nothing else; widen the frame to fit (keep padding 8, gap 16).
3. Export the frame at 1x and compare "cassia-city" with expected/cassia-city-1x.png (tolerance 12). Push the export to this branch
   under design-ref/leader-illustration-2026-12-16/after-city/. Report the instance id and the match count.
