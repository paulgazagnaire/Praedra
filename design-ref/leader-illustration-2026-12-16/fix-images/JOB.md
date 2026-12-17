# Job: the LeaderIllustration images show as broken in Paper (Paul 2026-12-17 23:28 Paris, screenshot: every instance in
# leader-illustration-component-test, the roster frame and Cassia's card show a broken-image icon)

## 1. Diagnose (read only)
Read the LeaderIllustration component code (id Ca3). List every image URL it uses. For each, check whether it loads (curl -I or
fetch from the Mac) and note the answer. Say in the report why they broke (expired upload links, local file links, etc.).

## 2. Fix so it cannot break again: embed the art in the component
images.json (this folder) holds every image as a data: URI (PNG, 120x72): `leader` options -> portrait, `setting` options ->
background. Total about 70 KB. Replace each option's URL in the component code with its data URI, read from the file by a script
(never retyped). Keep everything else as is: prop names, option order, defaults, the Shade, nearest-neighbour scaling. CassiaRavilla
now uses her NEW portrait (Lore Master replaced her official one; this file already has it). Update the comment at the top: adding a
leader = add one option + one data-URI line (the UI Designer generates it).
Do NOT upload anything to Paper's asset store this time.

## 3. Check
Look at the page in Paper (screenshot or export, whichever works): every instance in leader-illustration-component-test, the roster
frame leader-illustration-roster-hand and Cassia's card must show pictures, no broken icon. If exports work, export the roster frame
at 1x and push it under design-ref/leader-illustration-2026-12-16/fix-images/after/. If exports still hang, take a macOS screenshot
of the Paper window (screencapture) instead and push that. Report what you saw.
