# Job: put the 65 redrawn leader portraits in Paper (Paul asked 2026-12-23, "Redo a complete update of the dithered portraits for all leaders")
Paper file "Praedra", fileId 01M4XB1NAX45Y7V9FT3DQMTQK1, page p-3-1. Use the LOCAL Paper MCP (127.0.0.1:29979) from a script, so no pixel data is ever retyped.
Touch only components Ca3 (LeaderIllustration) and Ca4 (CardLeader), plus one temporary artboard that you delete.
1. Back up: get_jsx_component of Ca3 and Ca4, save the code (only the module text, from its first line to the last `}`) as before/Ca3.jsx and before/Ca4.jsx in
   ~/Repos/paper-exports/2026-12-23-leader-redraw/. Export node a2PBC and the frame "fleet-new-frame-1-new-colors" at 1x png to before/.
2. `python3 paper_update.py before/Ca3.jsx before/Ca4.jsx after/Ca3.jsx after/Ca4.jsx` (needs leaders.json beside it). It must print "ok". If an assert fails, stop and report the text.
3. By script: write_jsx_component componentId Ca3 with after/Ca3.jsx FIRST, then componentId Ca4 with after/Ca4.jsx. If Paper refuses the size of Ca3 (about 273 KB), change nothing else and report the error.
4. Check: create_artboard "temp-leader-redraw" on page p-3-1, width 1096, height 1277, padding 4, gap 8, backgroundColor #000000, flexDirection row, flexWrap wrap,
   alignContent flex-start. write_jsx test-cards.jsx into it (65 cards, 8 a row). Export it at 1x png as after/all-65.png. Then DELETE that artboard.
   Export a2PBC and the fleet frame again to after/. Call finish_working_on_nodes.
5. Push before/ and after/ into design-ref/leader-illustration-2026-12-16/pixel-code/redraw-2026-12-23/ on a new branch claude/paper-leader-redraw-2026-12-23 made from
   this branch (work in a temporary clone or worktree, never in ~/Repos/Praedra or PraedraV2-V4). Report the commit, and the dropdown count of both components (65 each), in 3 lines.
Do not delete components Cb5-CbC: they become unused and Paul can remove them.
