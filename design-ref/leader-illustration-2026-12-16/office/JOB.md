# Job: add the Hand office background (Paul sent the reference 2026-12-16 23:32 Paris)

Prerequisite: the LeaderIllustration component and the frame "leader-illustration-component-test" from ../JOB.md exist.
1. Copy img/leader-bg-hand-office.png to ~/Repos/paper-exports/leader-art/backgrounds/.
2. In "leader-illustration-component-test", append a sixth instance "cassia-office" (portrait Cassia, background leader-bg-hand-office.png),
   after "cassia-city" and before the 2x one. Change nothing else; widen the frame to fit (keep padding 8, gap 16).
3. Export the frame at 1x and compare "cassia-office" with expected/cassia-office-1x.png (tolerance 12). Push the export to this branch
   under design-ref/leader-illustration-2026-12-16/after-office/. Report the instance id and the match count.
