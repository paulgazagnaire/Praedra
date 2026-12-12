# Battle sounds: where every file comes from

Every file in this folder is cut, pitched, layered, filtered and levelled by [`tools/sounds/from_recordings.py`](../../../tools/sounds/from_recordings.py)
from **public-domain recordings (CC0 1.0)** made by Kenney (www.kenney.nl) and published on opengameart.org. CC0 allows sale on Steam with no
conditions and no credit line (a "Sounds by Kenney" credit is kind, not required). The Admiral allowed CC0 from opengameart only (2026-12-12).
The first set, made in code by `tools/sounds/make_sounds.py`, was rejected by Paul on 2026-12-12 ("omg the sounds... That's awful!!").

Sources (download each zip, unzip into its own folder under one directory, see the script's header):
- Sci-Fi Sounds 1.0 by Kenney, CC0: https://opengameart.org/content/sci-fi-sounds (zip https://opengameart.org/sites/default/files/sci-fi_sounds.zip; its License.txt says "Creative Commons Zero, CC0 ... free to use in personal, educational and commercial projects")
- Interface Sounds 1.0 by Kenney, CC0: https://opengameart.org/content/interface-sounds (zip https://opengameart.org/sites/default/files/kenney_interfaceSounds.zip, same License.txt)
- 63 Digital sound effects by Kenney, CC0: https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc (zip https://opengameart.org/sites/default/files/Digital_SFX_Set.zip; licence CC0 on the page)

Rule (screen brief, step 4): a sound goes in only if we made it or its licence allows sale on Steam with no strings (public-domain grade).
Write the source and licence of every new file here. Nothing with an unclear licence goes in. Music comes later.

To change a sound: edit its recipe in the script, run `python3 tools/sounds/from_recordings.py SRC --mixes DIR`, listen, and commit the
.ogg files. Same inputs give the same bytes.

| File | Length | Plays for | Made from | Licence |
|---|---|---|---|---|
| `gun-heavy-1.ogg` | 1.00 s | Heavy cannon salvo | `laserSmall_004.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `lowFrequency_explosion_001.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `gun-heavy-2.ogg` | 1.11 s | Heavy cannon salvo | `laserSmall_000.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `lowFrequency_explosion_001.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `gun-laser-1.ogg` | 0.24 s | Laser cannon salvo | `laserSmall_001.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `gun-laser-2.ogg` | 0.28 s | Laser cannon salvo | `laserSmall_002.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `gun-ion-1.ogg` | 0.33 s | Ion cannon salvo | `laserRetro_004.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `gun-ion-2.ogg` | 0.29 s | Ion cannon salvo | `laserRetro_001.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `gun-torpedo-1.ogg` | 0.92 s | Torpedo launch | `thrusterFire_000.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `impactMetal_001.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `gun-torpedo-2.ogg` | 0.92 s | Torpedo launch | `thrusterFire_002.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `impactMetal_002.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `hit-shield-1.ogg` | 0.50 s | Shield hit | `forceField_002.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `hit-shield-2.ogg` | 0.50 s | Shield hit | `forceField_003.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `hit-hull-1.ogg` | 0.63 s | Hull hit | `impactMetal_000.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `explosionCrunch_000.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `hit-hull-2.ogg` | 0.78 s | Hull hit | `impactMetal_003.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `explosionCrunch_000.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `explosion-small.ogg` | 1.36 s | Small or medium ship destroyed | `explosionCrunch_001.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `lowFrequency_explosion_001.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `explosion-large.ogg` | 3.99 s | Large or huge ship destroyed | `lowFrequency_explosion_000.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `explosionCrunch_004.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `explosionCrunch_002.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds); `explosionCrunch_001.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `engine-loop.ogg` | 4.00 s | Engine bed, 4 s seamless loop | `spaceEngineLow_000.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `fighter-pass-1.ogg` | 1.60 s | Fighter fly-by | `spaceEngineSmall_000.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `fighter-pass-2.ogg` | 1.60 s | Fighter fly-by | `spaceEngineSmall_002.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `jump-out.ogg` | 1.38 s | A ship jumps out | `phaseJump1.mp3` (63 Digital sound effects by Kenney, https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc); `lowFrequency_explosion_001.ogg` (Sci-Fi Sounds 1.0 by Kenney, https://opengameart.org/content/sci-fi-sounds) | CC0 1.0 |
| `alarm-closing.ogg` | 0.96 s | Your edge starts closing / a row closed | `lowThreeTone.mp3` (63 Digital sound effects by Kenney, https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc) | CC0 1.0 |
| `alarm-interdiction.ogg` | 1.13 s | Interdiction on | `threeTone2.mp3` (63 Digital sound effects by Kenney, https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc) | CC0 1.0 |
| `alarm-ship-lost.ogg` | 0.73 s | One of your ships destroyed | `lowDown.mp3` (63 Digital sound effects by Kenney, https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc) | CC0 1.0 |
| `alarm-sighted.ogg` | 0.49 s | Enemy sighted | `question_001.ogg` (Interface Sounds 1.0 by Kenney, https://opengameart.org/content/interface-sounds) | CC0 1.0 |
| `ui-select.ogg` | 0.10 s | Order given (other) | `click_001.ogg` (Interface Sounds 1.0 by Kenney, https://opengameart.org/content/interface-sounds) | CC0 1.0 |
| `ui-move.ogg` | 0.38 s | Move order accepted | `select_003.ogg` (Interface Sounds 1.0 by Kenney, https://opengameart.org/content/interface-sounds) | CC0 1.0 |
| `ui-attack.ogg` | 0.29 s | Attack order accepted | `confirmation_001.ogg` (Interface Sounds 1.0 by Kenney, https://opengameart.org/content/interface-sounds) | CC0 1.0 |
| `ui-refused.ogg` | 0.10 s | Order refused | `error_004.ogg` (Interface Sounds 1.0 by Kenney, https://opengameart.org/content/interface-sounds) | CC0 1.0 |
