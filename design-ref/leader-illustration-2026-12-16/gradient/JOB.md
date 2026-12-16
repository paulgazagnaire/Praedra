# Job: Paul's gradient into LeaderIllustration (Paul 2026-12-16 23:56 Paris)

Paul: "Check the "test-gradient" frame. I added a small gradient behind the leader and above the background to make the character
illustration pop a bit more. replicate this to other backgrounds"

1. READ (no changes): find the frame "test-gradient" on page UIs---V2--human (file Praedra 01M4XB1NAX45Y7V9FT3DQMTQK1). Export it at 1x
   and 2x and its JSX/computed styles to ~/Repos/paper-exports/2026-12-16-leader-illustration/test-gradient/. Write down the gradient
   exactly: type (linear/radial), angle or centre, every colour stop with alpha and position, size and position relative to the
   120x72 illustration, blend mode, and which background it sits on.
2. Back up the component code and the test frame a2OQN + Cassia's card exports to .../before-gradient/.
3. Edit the component LeaderIllustration (Ca3): add Paul's gradient as a layer BETWEEN the background and the portrait, with his exact
   values, for every setting except None (None stays portrait only). No new prop. Same layer order in all settings.
4. Do NOT change Paul's "test-gradient" frame.
5. Check: export a2OQN, Cassia's card and "test-gradient" at 1x to .../after-gradient/. The instance with the same setting as Paul's
   frame must match his frame's illustration area within 12 per channel (report the count). The None instance must be unchanged.
6. Push all exports (test-gradient/, before-gradient/, after-gradient/) and the gradient values as gradient.md to this branch under
   design-ref/leader-illustration-2026-12-16/gradient/. Report the gradient values and the checks.
