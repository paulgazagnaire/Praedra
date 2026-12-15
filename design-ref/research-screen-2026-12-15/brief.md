# Brief: the Research screen (Paper, page "UIs---V2--human")

From the research thread, 2026-12-15, on Paul's request ("Give a brief to the UI Designer so it can build a screen in Paper in the UIs---V2--human page").

## Read first
- The spec and a working prototype: https://claude.ai/artifact/98spwbtCgRvwUk1UX7xHFw. The prototype shows the rules and what the screen must show, not the look. Paul's frames and the window look own the look.
- Project notes: praedra-research-system (rules and Paul's calls), praedra-window-look (tokens, Pixel Operator), praedra-paper / praedra-paper-frames (the Paper file "Praedra" and the "UIs---V2--human" page).

## What the screen is
A dedicated Research screen, one per side (the Hand or the Collective, whichever you play). Leaders with a research skill are sent to a "lab": they leave the map and work on one branch of a tech tree. Every yard of that track the side holds multiplies their work. Research missions go away (Classic keeps them behind a switch).

## Layout (Paul's own, from his sketch)
- **Top: Troops.** It is small: the Hand has 2 techs (Proxies, Lictors), the Collective has 3. His sketch shows a hub with two nodes on top.
- **Right: Ships.** 4 branches, 2 or 3 techs each (Hand: Line ships, Escorts, Troopships, Drones; Collective: Raiders, Fighters, Support, Line ships).
- **Left: Facilities ("infra").** 2 branches: Faster yards (3 techs) and Planet defences (2 techs).
- **Centre: the researchers.** Each researcher shows their name, picture, skills, and where they are: free, in the lab (on which branch), or not recruited. You pick a researcher, then a branch.
- Branches run outward from the centre.
- Exact techs, costs and gates for both sides: see "Branches" in the spec page.

## What each part must show (Paul's Steam lesson: progress at a glance, and what each tech unlocks)
- **Tech node:**
  - The unit's own pixel icon from the game, never new art. Icons are code only and stay transparent.
  - Its name, and its role in a few words (from unit-descriptions).
  - A progress bar.
  - Its state: done, in progress, paid but waiting for the track total, or locked with "track needs N points".
- **Branch:**
  - Its name.
  - The researcher slot: one per branch for now. Shows the leader with their skill, or an empty slot to drop a leader on.
  - A star mark: the branch your yards feed when nobody is assigned. One star per track.
- **Track header:**
  - How many techs are done out of the total.
  - Points taken in so far.
  - The yard multiplier and the yard count, e.g. "x2.2 from 22 shipyards". The multiplier is yards / 10, never below x1.
- **Messages:** "Research done: Wasp. You can build it now." and "Ushe finished Raiders."

## Paul's answers (2026-12-15, 22:25 Paris)
- **Full screen.**
- **Opened by a top-bar chip and the R key.**
- **No drag.** Paul: "Drag dont work with a full screen. Select from a list of available." Click an empty researcher slot on a branch: a list opens with the free leaders who have that track's research skill (name, picture, skill). Pick one to assign. Leaders not recruited yet don't appear in the list. Show them greyed only in the centre roster.
- **Enemy research is hidden.**
- **No ETA.** Paul: "maybe we don't have to give an ETA. Would a progress bar work?" Yes: show a progress bar per tech and the track total, and drop the "days to next tech".

## Interactions
- Click an empty slot, then pick from the list of available researchers.
- "Unassign" on a filled slot brings the leader back at the HQ the next day. Switching branch is free and keeps all progress.
- Clicking a tech shows its unit hover card, the same as the build cards.

## Look
- The game's window look:
  - Pixel Operator 16 on a 20 px line; names 32.
  - Colours #10141E, #090B11, #182139, #B8C2E0, #54638A, status #7893C5.
  - Square 40 px buttons.
  - Blue means you, orange means the enemy.
- No fills on tiles.
- One unit per card.

## Open for Paul
None left from this brief. All four calls were answered above.

## Out of scope
The rules, which are in the spec. The AI. Building it in the game, which comes after Paul validates the Paper frames, as usual.
