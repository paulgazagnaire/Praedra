# Job: Paper component "LeaderIllustration" (Paul 2026-12-16 23:08 Paris)

Paul: "create a component, using the Paper mcp, for the leader illustration portraits. We have enough to create the base (portrait on
transparent background, and two different backgrounds). Later, I'll add other backgrounds and the full roster of leaders. Make sure what
you build is scalable."

Paper: file "Praedra" 01M4XB1NAX45Y7V9FT3DQMTQK1, page "UIs---V2--human". Earlier components on this page: CardCharacter, CardShip
(Paper components are code stored in the file; names cannot contain hyphens; props: text/number/bool/choice/colour/image/slot).

## Design (why it scales)
One component, two IMAGE props, nothing per leader in its code:
- `portrait`: image, the leader on a transparent background, 120x72. Default: leader-portrait-cassia-ravilla.png.
- `background`: image, the setting, 120x72, opaque. Default: leader-bg-hand-ship-window.png. Allowed empty = transparent (portrait only).
Adding a leader or a setting = drop a new 120x72 PNG into the prop of an instance. No code edit, no new variant. (A choice prop per leader
would mean editing the component's code for every one of ~60 leaders: rejected.)
Structure: root 120x72 (no fill, clip content), child 1 = background image filling the root, child 2 = portrait image filling the root on
top. Both images must scale with NEAREST-NEIGHBOUR (CSS image-rendering: pixelated) so an instance resized to 240x144 or 360x216 stays
crisp. If Paper cannot do pixelated scaling, say so in the report (do not fake it).

## Files (this folder)
- img/leader-portrait-cassia-ravilla.png (RGBA), img/leader-bg-hand-ship-window.png, img/leader-bg-hand-ship-window-moving.png (RGB),
  all 120x72. Copy them first to ~/Repos/paper-exports/leader-art/ (portraits/ and backgrounds/ subfolders, same names): that is the
  stable home for all future leader art; use those paths for the images in Paper.
- expected/: what instances must look like (cassia-ship-window-1x.png, cassia-ship-window-moving-1x.png, cassia-none-on-090B11-1x.png,
  and the -2x-size.png versions at 240x144).

## Steps
1. Note the page's top-level count. Back up "card-component-test" at 2x to ~/Repos/paper-exports/2026-12-16-leader-illustration/before/.
2. Create the component LeaderIllustration as designed. Read how CardCharacter/CardShip were built if useful.
3. New top-level frame "leader-illustration-component-test" 24 px right of "leader-backgrounds-hand" (that frame is at x -2137,
   y 10331, 272x88; so about x -1841, y 10331; nothing may overlap). Row, padding 8, gap 16, bg #0C0F17. Four instances, named:
   a) "cassia-no-background" (background empty), b) "cassia-ship-window", c) "cassia-ship-window-moving", d) "cassia-ship-window-2x"
   resized to 240x144.
4. In Cassia's card "card-component-test", box "illustration-portrait-dither-test" (a2HEE): hide the colour run layer
   "portrait-cassia-ravilla-dither-color" (a2I91, display none, do NOT delete), and add instance "leader-illustration" of the component
   (Cassia + ship window) at x 0, y 0 of the box.
5. Check: export the test frame and the card at 1x (and the test frame at 2x) to ~/Repos/paper-exports/2026-12-16-leader-illustration/
   after/; compare each instance with expected/ (tolerance 12 per channel; instance a) on the frame's #0C0F17 or the box's #090B11:
   composite expected portrait on what is actually behind it). Report matches and worst difference per instance, including the 2x one
   (blurry scaling shows up as many mismatches there).
6. Top-level count is exactly +1. Leave the pixel-run frames (leader-backgrounds-hand and the run layers) as they are.
7. Push exports to this branch under design-ref/leader-illustration-2026-12-16/after/ (scratch clone under /tmp, never ~/Repos/Praedra*).
   Report: component id and its prop list as Paper shows it, instance ids, how a new image is set on an instance (what Paul clicks), and
   anything Paper could not do.
