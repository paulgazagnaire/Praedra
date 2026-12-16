# Paul's leader-illustration shade (2026-12-16)

Source: frame "test-gradient" on page UIs---V2--human, file Praedra. Read with get_jsx and get_computed_styles; layers not changed.

## Paul's frame (120x72)
Bottom to top:
1. LeaderIllustration instance, setting **Office**, portrait Cassia (background + portrait).
2. Rectangle with the gradient.
3. LeaderIllustration instance, setting None, portrait Cassia (portrait again, on top of the gradient).

## Gradient, exact values
- Type: linear, `linear-gradient(in oklab 180deg, #00000000 0%, #00000066 100%)`
- Direction: 180deg (top to bottom), interpolated in oklab.
- Stops: 0% black alpha 0 (#00000000); 100% black alpha 0x66 = 102/255 = 0.40 (#00000066). No other stops.
- Size and position in the 120x72 illustration: left 0, top 40, width 120, height 32 (the bottom 32 px, full width).
- Blend mode: normal (none set). Opacity: none set.
- Sits on: the Office background (and Cassia's portrait, which is then drawn again above it).

## In the component LeaderIllustration
New layer "Shade" between "Background" and "Portrait", drawn only when the setting has a background (every setting except None).
Same values, sized in percent so the 2x instance scales: top 55.5556% (40/72), height 44.4444% (32/72), left 0, width 100%.
No new prop. None stays portrait only.

## Checks (after-gradient/pixel-checks.txt)
- cassia-office (same setting as Paul's frame) vs Paul's frame: 0 of 8640 px differ (max 0), tolerance 12.
- cassia-no-background (None): 0 px changed.
- Ship window, moving, city, office: changes only in the bottom 32 rows (0 px changed in the top 40 rows), max 42-50 per channel.
- Cassia's card: 2090 px changed, all in rows 48-79 of its illustration (the bottom 32 rows).
- 2x instance: Shade renders 240x64.
- Paul's test-gradient frame: 0 px changed. Its Office instance would have got the new Shade too (doubling his gradient, 191 px off by >12), so the new Shade layer is hidden on that one instance (override display none).
