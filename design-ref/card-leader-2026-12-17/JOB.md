# Job: make Paul's "card-leader" frame a Paper component (Paul 2026-12-17 23:40 Paris: "Make the "card-leader" frame a component.")

File Praedra 01M4XB1NAX45Y7V9FT3DQMTQK1, page UIs---V2--human. Earlier components here: CardCharacter, CardShip (built 2026-12-16
from Paul's card frames, swapped in place, 0 px diff) and LeaderIllustration (Ca3, art as code, no images).

1. READ: find the frame "card-leader". Export it at 1x and 2x plus its JSX/tree to ~/Repos/paper-exports/2026-12-17-card-leader/before/.
   Note every child, text, size, colour, and where (if anywhere) a LeaderIllustration instance sits inside it.
2. Build component CardLeader (no hyphens in the name) that reproduces the frame exactly. Props, from what varies between leaders:
   - name (text), plus any other visible text in the frame as text props;
   - leader and setting: if the frame holds a LeaderIllustration instance, NEST that component and pass these two dropdowns through
     (same options as LeaderIllustration: leader 10 names default CassiaRavilla; setting None/ShipWindow/ShipWindowMoving/City/Office).
     If the frame holds something else in the picture box, nest LeaderIllustration there anyway only if it is the same 120x72 box;
     otherwise keep a slot and report.
   - Any other part that clearly varies (a number, an icon) as a prop; report what you chose.
   ABSOLUTE RULE (Paul): no images anywhere. No <img>, no URL, no data: URI, no background-image. Icons must be shapes/code.
3. Swap: replace the original "card-leader" frame's content in place with one CardLeader instance set to what the frame shows today
   (same name/position/size on the canvas; keep the layer name "card-leader"). Back up first (step 1).
4. Check: export again and diff against before/: 0 changed pixels expected at 1x (Paper exports in Display P3: compare like with like).
   Also place a test instance beside it with another leader (e.g. LucanMordant + City) and screenshot it.
5. Search the CardLeader code for "data:", "http", "<img", "url(": zero hits.
6. Push before/after exports, the component code and a short report.md to this branch under design-ref/card-leader-2026-12-17/.
   Report: component id, props as Paper shows them, the diff result, and anything you could not do.
