# Sounds of the new space battle

Only what Paul gives goes in here (order 131). The files as Paul sent them stay untouched in the project folder, `praedra/sounds/from-paul/`, with the same list. `data/design/space-sounds.csv` says which event plays which file.

| File | Paul's file | What was done to it | Source and licence |
|---|---|---|---|
| big-gun.wav | 2026-12-25-big-gun.wav ("This is the big gun firing sound in space") | cut after 1.75 s with a fade of 0.06 s (a click sat in the last 5 thousandths of a second), nothing else: it begins with the knock it begins with in Paul's file | NOT KNOWN YET, Paul was asked on 2026-12-25. Must be known before the game is sold |

A new sound: `python3 -I tools/space-sounds/cut.py PAULS.wav godot/audio/space/NAME.wav SECONDS`, its row in the table, its line here. In the `.import` file `compress/mode=0` keeps it as it is.
How to measure the mix: the head of `godot/Scripts/Battle/Space/SpaceFilm.Sound.cs` and of `tools/space-sounds/measure.py`.
