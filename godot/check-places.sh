#!/usr/bin/env bash
# Can the new battle be fought at every place? Starts it at each place of data/design/space-maps and lets it run for a minute of battle, with the rules, the screen and the drawing together, and keeps pictures of each:
# The minute is fought over a system that has this place (the first one in data/design/system-battle-place.csv), so the system's own planet is painted too: a black one is a fault.
# Before that the place is turned to all four sides, with the usual field and with the wide one of an Edict, and every rock, cloud and ship of the rules has to be where the screen draws it (SpaceTurnCheck).
# ID-fight.png and ID-field.png as they look with four ships in them, near and whole; ID-battle.png with an order being given (grey, as the game is while it waits for one).
#   GODOT=/path/to/godot godot/check-places.sh PICTURES [ID...]      without ids: every place. The project has to be built and imported.
#   GAME=/path/to/Praedra.x86_64 godot/check-places.sh PICTURES      the packed game instead (check-packed.sh does this)
# Needs xvfb-run and mesa-vulkan-drivers. Leaves with 1 when a place does not open, an error is written (any but the engine's word that there is no sound card) or a picture is missing.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; pictures="$(mkdir -p "${1:?where do the pictures go}" && cd "$1" && pwd)"; shift; code=0
[ $# -gt 0 ] || set -- $(cd "$here/../data/design/space-maps" && ls *.csv | sed 's/\.csv$//')
if [ -n "${GAME:-}" ]; then game=("$GAME"); else game=("${GODOT:?set GODOT to the Godot 4.7.1 mono binary}" --path "$here"); fi
# Which game is this? A copy with an old build in it says "ok" to anything (it happened, 2026-12-26): the first line names the commit, and a game that is older than what it was made of is not looked at.
if [ -z "${GAME:-}" ]; then
  dll=$(ls -t "$here"/.godot/mono/temp/bin/*/PraedraViewer.dll 2> /dev/null | head -1); [ -n "$dll" ] || { echo "no: the project is not built (dotnet build godot)"; exit 1; }
  echo "the game of $(git -C "$here" log -1 --format='%h %s' 2> /dev/null || echo 'a copy without git')$([ -z "$(git -C "$here" status --porcelain 2> /dev/null | head -1)" ] || echo ', with changes of its own'), built $(date -r "$dll" '+%Y-%m-%d %H:%M')"
  newer=$(find "$here/Scripts" "$here/../core" -name '*.cs' -newer "$dll" -not -path '*/obj/*' -not -path '*/bin/*' | head -3); [ -z "$newer" ] || { echo "no: built before these were changed, build it again: $newer"; exit 1; }
fi
play() { timeout 600 xvfb-run -a -s "-screen 0 1440x900x24" "${game[@]}" --rendering-method mobile --resolution 1440x900 -- "$@"; }
for id in "$@"; do
  log="$pictures/$id.txt"; left=0; home=$(awk -F, -v id="$id" '$2 == id { print $1; exit }' "$here/../data/design/system-battle-place.csv")
  { play --space-still "$pictures/$id.png" "turns=$id" && play --space-still "$pictures/$id.png" "map=$id" view=fight,field && play --space-film "$pictures/$id-battle.png" play=view "setup=map:$id" "over=$home" stills=20 from=60 across=9000 ship=0; } > "$log" 2>&1 || left=$?
  mv "$pictures/$id-fight-0.png" "$pictures/$id-fight.png" 2> /dev/null; mv "$pictures/$id-field-0.png" "$pictures/$id-field.png" 2> /dev/null; mv "$pictures/$id-battle-20.png" "$pictures/$id-battle.png" 2> /dev/null
  wrong=$(grep -v '"status < 0"' "$log" | grep -m3 'Exception:\|SHADER ERROR\|SCRIPT ERROR\|^ERROR\|^no  '); [ $left = 0 ] || wrong="left with $left. $wrong"
  grep -q '^world .* painted, light 0\.00[0-2]' "$log" && wrong="$wrong the world of $home is black."
  for p in fight field battle; do [ -f "$pictures/$id-$p.png" ] || wrong="$wrong no picture $id-$p.png."; done
  if [ -z "$wrong" ]; then echo "ok $id over $home: $(grep -m1 -o 'ready after.*' "$log")"; else echo "no $id: $wrong"; code=1; fi
done
exit $code
