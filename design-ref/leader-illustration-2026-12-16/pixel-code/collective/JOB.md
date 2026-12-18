# Job: add 26 NEW Collective leaders to the leader dropdowns (Paul 2026-12-18 23:34 Paris: "update the card-leader component and the dithered illustrations for the new leaders in Paper")
Source: Airtable Characters "Portrait" (painted, 864x1152), same pipeline as the Hand leaders (fit on head, B 14 tones, code art).
Keys and labels follow the GAME's shown names (Isvet Nib = Ledger, Sully Hewer = Foreman, Pell Ashby = Day After, Nell Covey = Gran,
Bram Coyle = Old Debt, Esme Varn = Kettle; ranks dropped as for the Hand). preview.png = all 26 on the office background, in this order.
new-leaders.json = list in dropdown order of {key, label, card, art}; card holds a real newline where the card name breaks.
1. Back up the LeaderIllustration (Ca3) and CardLeader component code to ~/Repos/paper-exports/2026-12-18-collective/before/;
   export the roster frame "leader-illustration-roster-hand" and the 4 CardLeader cards at 1x.
2. LeaderIllustration, BY SCRIPT reading new-leaders.json (never retype): for each entry in order, append option `key` (label = label)
   at the END of the `leader` union type and its @option doc line (after TheChair), and add ART.leader.<key> = art, after TheChair.
   Nothing else changes.
3. CardLeader, by the same script: append the same options at the end of its `leader` type and @option line, and the name entries
   <key>: '<card>' in its name map after TheChair, writing the newline as \n inside the string exactly like the existing two-line entries.
4. Check: export again; the roster frame and the 4 cards must be 0 px changed (Display P3 -> sRGB). Make ONE temporary CardLeader
   with leader MaeAbara (setting Office) and ONE temporary LeaderIllustration with leader Ledger (setting City), export both at 1x, push
   them, then DELETE both temporary instances. Code search in both components: 0 data:/http/<img/url(. Report the dropdown count (should be 56).
5. Push before/after + the temporary exports to design-ref/leader-illustration-2026-12-16/pixel-code/collective/after/ on any claude/
   branch and report the branch and commit in 3 lines.
