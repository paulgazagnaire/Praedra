# Job: LeaderIllustration, background as a variant (Paul's card, 2026-12-16)

Component LeaderIllustration (id Ca3) today: props portrait (image) and background (image). Paul asked for variants "like in Figma".
Change ONLY the background prop into a choice prop named `setting` (Paper variants = a choice prop), options in this order:
  None, ShipWindow, ShipWindowMoving, City, Office
Each option maps, in the component's code, to the image URL already used today by the matching test instance (read them from
a2OQR ship window, a2OQS moving, a2ORA city, a2ORB office; None = no background layer). Default: ShipWindow.
Keep `portrait` as an image prop (Paul drops new leaders in himself). Keep nearest-neighbour scaling and the 120x72 size.
At the top of the component code, one comment: how to add a setting (upload the 120x72 PNG, add one option + one URL line).

Steps
1. Back up: export the test frame a2OQN and Cassia's card at 1x to ~/Repos/paper-exports/2026-12-16-leader-illustration/before-variants/.
2. Edit the component. Set each instance's `setting` to what it shows today (a2OQQ None, a2OQR ShipWindow, a2OQS ShipWindowMoving,
   a2ORA City, a2ORB Office, a2OQT ShipWindow, card instance a2OR2 ShipWindow).
3. Export again to after-variants/ and diff against before-variants/: every instance must be identical (0 changed pixels).
4. Push both exports to this branch under design-ref/leader-illustration-2026-12-16/after-variants/. Report the prop list as Paper
   shows it and what Paul sees in the right panel.
