# LeaderIllustration (Ca3): background is now a variant dropdown

Props, in panel order:
- `portrait`: image (unchanged). Drop a 120x72 transparent PNG of the leader.
- `setting`: dropdown, options None, Ship window, Ship window moving, City, Office. Default: Ship window.

The old `background` image prop is gone. Each setting maps to the image URL the matching test instance used before.
Instances now set: a2OQQ None, a2OQR ShipWindow, a2OQS ShipWindowMoving, a2ORA City, a2ORB Office, a2OQT ShipWindow, card a2OR2 ShipWindow.

Check: `before/` and `after/` exports at 1x of the test frame, the card artboard and every instance are byte-identical (0 changed pixels).
`before/Ca3-LeaderIllustration-before.tsx` is the component code before the change.

To add a setting: upload the 120x72 opaque PNG to the Paper file, add one option to the `setting` type and one `Name: '<url>',` line to SETTINGS (the comment at the top of the component says the same).
