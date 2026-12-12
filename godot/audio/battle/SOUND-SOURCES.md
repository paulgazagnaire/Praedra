# Battle sounds: where every file comes from

Every file in this folder is **made in code** by [`tools/sounds/make_sounds.py`](../../../tools/sounds/make_sounds.py). The sounds are built from
sine waves, noise and filters with fixed seeds: there are no recordings, no samples and no material from any library. We wrote all of it, so it
can be sold on Steam with no conditions and no credit line.

Rule (screen brief, step 4): a sound goes in only if we made it or its licence allows sale on Steam with no strings (public-domain grade).
Write the source and licence of every new file here. Nothing with an unclear licence goes in. Music comes later.

To change a sound: edit its recipe in the script, run `python3 tools/sounds/make_sounds.py` (needs numpy and ffmpeg with libvorbis), listen,
and commit the .ogg files. Godot makes the `.import` files the next time the editor or `godot --headless --path godot --import` runs.
Re-running with no change writes the same bytes.

| File | Length | Plays for | Source | Licence |
|---|---|---|---|---|
| `alarm-closing.ogg` | 0.75 s | Your edge of the field starts closing (ClosingWarning) or a row closed (RowClosed) | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `alarm-interdiction.ogg` | 1.40 s | Interdiction on (wired in step 3, when the special exists) | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `alarm-ship-lost.ogg` | 0.94 s | One of your ships destroyed | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `alarm-sighted.ogg` | 0.50 s | Enemy sighted (EnemySighted; one ping per 2.5 s) | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `engine-loop.ogg` | 4.00 s | Engine hum, 4 s seamless loop, louder with more ships moving on screen | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `explosion-large.ogg` | 4.20 s | Large or huge ship destroyed (UnitDestroyed) | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `explosion-small.ogg` | 1.60 s | Small or medium ship destroyed (UnitDestroyed) | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `fighter-pass-1.ogg` | 1.60 s | Fighter pass (wired in step 3, when squadrons fly), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `fighter-pass-2.ogg` | 1.60 s | Fighter pass (wired in step 3, when squadrons fly), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `gun-heavy-1.ogg` | 0.75 s | Heavy cannon salvo (WeaponKind.HeavyCannon), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `gun-heavy-2.ogg` | 0.75 s | Heavy cannon salvo (WeaponKind.HeavyCannon), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `gun-ion-1.ogg` | 0.45 s | Ion cannon salvo (WeaponKind.IonCannon), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `gun-ion-2.ogg` | 0.45 s | Ion cannon salvo (WeaponKind.IonCannon), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `gun-laser-1.ogg` | 0.22 s | Laser cannon salvo (Salvo, WeaponKind.LaserCannon), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `gun-laser-2.ogg` | 0.22 s | Laser cannon salvo (Salvo, WeaponKind.LaserCannon), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `gun-torpedo-1.ogg` | 0.90 s | Torpedo launch (WeaponKind.Torpedo), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `gun-torpedo-2.ogg` | 0.90 s | Torpedo launch (WeaponKind.Torpedo), two takes | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `hit-hull-1.ogg` | 0.70 s | Hit on a hull (Damage with HullLost), when the bolts land | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `hit-hull-2.ogg` | 0.70 s | Hit on a hull (Damage with HullLost), when the bolts land | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `hit-shield-1.ogg` | 0.60 s | Hit on a shield (Damage with ShieldLost), when the bolts land | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `hit-shield-2.ogg` | 0.60 s | Hit on a shield (Damage with ShieldLost), when the bolts land | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `jump-out.ogg` | 1.30 s | Ship jumps out (UnitRetreated, ForcedOut) | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `ui-attack.ogg` | 0.16 s | Attack order given | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `ui-move.ogg` | 0.14 s | Move or place order given | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `ui-refused.ogg` | 0.26 s | Order refused (OrderRejected) | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
| `ui-select.ogg` | 0.05 s | You pick one of your ships | made in code: `tools/sounds/make_sounds.py` | our own, no third-party material |
