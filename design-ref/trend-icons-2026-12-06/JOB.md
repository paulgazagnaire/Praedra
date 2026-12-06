# Job: trend icons in "All game icons - calm colours - 2026-11-28" (Paul 2026-12-06 14:54Z)

Paul: "give me 16px variants of the arrows AND I need something to visually represent a stable trend (in both 32 and 16 px".

1. Copy this folder to ~/Repos/paper-exports/2026-12-06-trend-icons/ and run `python3 add_trend.py` there (same MCP helper as add_arrows.py).
   - "Stable trend" (16x16 grid at 2x, 19 pixel layers) goes at the end of row 1K2H-1, after "Arrow up-right": 13 -> 14 cells, about 1344 of 1432 px.
   - A NEW row frame under it in the section's icons column (as "Map marks, yours" does): "Arrow down-right, 16 px", "Arrow up-right, 16 px",
     "Stable trend, 16 px" (8x8 grids at 2x, centred in the 48 px tile like Meter mark).
   It backs the section up first (trend-before-section@2x.png + JSX) and refuses to run twice.
2. If it stops on a mismatch, fix the script, not the frame. Write nothing outside that section.
3. Compare trend-after-section@2x.png with trend-preview.png (third big arrow; the three small ones): same pixels and tones.
4. Push trend-after-section@2x.png and trend-log.json to this branch under design-ref/trend-icons-2026-12-06/paper/ (normal push), delete the temp clone.
