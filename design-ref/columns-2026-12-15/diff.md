# Diff: 2026-12-14 export → 2026-12-15 export

Old export: `~/Repos/paper-exports/2026-12-14-columns/` (frame "ui-update-dec-14-columns" in full; "ui-update-dec-14-columns-2" only as top-level positions in notes.md).

## Frame "ui-update-dec-14-columns"

**No width, height, gap or padding changed.**

- The 2x PNG is byte-identical to the 2026-12-14 one (same MD5, 5df6303c…).
- All 2311 nodes compared by path (child index): 0 differences in gap, padding, border or background; the only numeric differences are 18 sub-pixel ones from rounding in the old tree (old sizes came rounded from get_tree_summary):
  - status bar "You 70%" 286 → 286.297 and "Enemy" 123 → 122.703 (× 3 windows)
  - Fighters and Troops tabs 129 → 128.5, their inner row 97 → 96.5 (× 3 windows)
- Node identity changed, not the design: the frame exported on 2026-12-14 (id a22VK) is now named "ui-update-dec-14", sits at world y 10408 and no longer has the 3 columns (it has a "fleet" frame at x 829, y 378 instead). The frame now named "ui-update-dec-14-columns" (id a28RV) is a copy at the old place (-935, 8851) with the same 3 columns.

## Frame "ui-update-dec-14-columns-2"

Compared against the 2026-12-14 notes (only top-level positions were recorded then):

| node | 2026-12-14 | 2026-12-15 |
|---|---|---|
| frame children | 23 | 21 |
| fleet column 1 (FLEET 1 Command, x 16, w 459, h 1309) | present | **removed** |
| fleet column 2 (FLEET 1 Ships, x 491, w 459, h 707) | present | **removed** |
| fleet column 3 (FLEET 2 Ships) x / width / height | 966 / 459 / 707 | 966 / 459 / 707 (unchanged) |
| infrastructure window x | 80 | **16** |
| infrastructure window y | 56 | 56 |
| infrastructure window width | 760 | **929** |
| infrastructure window height | 837 | 837 |
| gap infrastructure → fleet column | (overlapped columns 1-2) | **21** (945 → 966) |

### Inside the infrastructure window: 760 → 929

The 2026-12-14 export did not record the infrastructure window's insides. As a stand-in for "before" I rendered the loose frame on the same page with the same name ("infrastructure-new-frame-1-new-colors", 760 × 837). This is a lead, not the old export. Same structure node for node; **only widths changed**, no height, gap or padding:

| property | 760 frame | 929 window | count | example path |
|---|---|---|---|---|
| width | 760 | 929 | 5 | `infra` |
| width | 712 | 881 | 2 | `infra/0:infrastructure/0:Frame` |
| width | 236.33 | 292.66 | 1 | `infra/1:Frame/0:Frame/0:Frame` |
| width | 204.33 | 260.66 | 4 | `infra/1:Frame/0:Frame/0:Frame/0:Frame` |
| width | 143.02 | 182.45 | 1 | `infra/1:Frame/0:Frame/0:Frame/1:Frame/1:Frame/0:You 70%` |
| width | 61.31 | 78.2 | 1 | `infra/1:Frame/0:Frame/0:Frame/1:Frame/1:Frame/1:Enemy` |
| width | 236.34 | 292.67 | 1 | `infra/1:Frame/0:Frame/1:Frame` |
| width | 204.34 | 260.67 | 5 | `infra/1:Frame/0:Frame/1:Frame/0:Frame` |
| width | 236.33 | 292.67 | 1 | `infra/1:Frame/0:Frame/2:Frame` |
| width | 204.33 | 260.67 | 5 | `infra/1:Frame/0:Frame/2:Frame/0:Frame` |
| width | 728 | 897 | 6 | `infra/1:Frame/1:Frame/1:Frame` |
| width | 181.25 | 223.5 | 12 | `infra/1:Frame/1:Frame/1:Frame/1:Frame/0:Frame/0:Frame` |
| width | 149.25 | 191.5 | 24 | `infra/1:Frame/1:Frame/1:Frame/1:Frame/0:Frame/0:Frame/0:Frame` |

Summary: header content 712 → 881; yard tiles 236.33 → 292.67 (content 204.33 → 260.67); arrow column stays 48; body content 728 → 897; build cards 181.25 → 223.5 (content 149.25 → 191.5); still 4 cards per row, 128 tall.
