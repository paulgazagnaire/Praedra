#!/bin/bash
# shoot.sh OUT_DIR [WIDTHxHEIGHT]: photographs the screens of screens.txt, all at the same moment, into OUT_DIR/NAME.png.
# Needs xvfb-run, mesa-vulkan-drivers and GODOT (the Godot 4.7.1 mono binary). MODE=gl_compatibility draws in the older mode. REPO=... photographs another
# copy of the game (its C# must be built). LIST=... takes another list, SAVE=... another save.
set -u
G=${GODOT:?set GODOT to the Godot 4.7.1 mono binary}
O=$(realpath -m "$1"); SIZE=${2:-1440x810}; M=${MODE:-mobile}; HERE=$(cd "$(dirname "$0")" && pwd); LIST=$(realpath "${LIST:-$HERE/screens.txt}")
SAVE=${SAVE:-/mnt/project-files/praedra/qa/saves/ui-playthrough-day487.json}
[ -f "$SAVE" ] || { echo "no save at $SAVE"; exit 1; }
mkdir -p "$O"; ls "$O"/*.png >/dev/null 2>&1 && { echo "$O already holds pictures, take an empty folder"; exit 1; }
export XDG_DATA_HOME; XDG_DATA_HOME=$(mktemp -d) # its own settings folder: the default ones, and two runs side by side do not disturb each other
trap 'rm -rf "$XDG_DATA_HOME"' EXIT
cd "${REPO:-$HERE/../..}/godot" || exit 1
xvfb-run -a -s "-screen 0 ${SIZE}x24" "$G" --path . --rendering-method "$M" --resolution "$SIZE" --fixed-fps 30 -- --tour "$LIST" "$O" "$SAVE" >"$O/log.txt" 2>&1
code=$?
grep "^TOUR\|SCRIPT ERROR\|SHADER ERROR" "$O/log.txt"
# without a Vulkan driver Godot quietly draws in Compatibility, and a comparison would then prove nothing
# the game says "no lane A to B" when an option finds nothing, and then shows the plain map: that picture is not the screen its name promises
awk '/^no /{m=$0} /^shot /{if(m!=""){print $2": "m;n=1} m=""} END{exit n}' "$O/log.txt" || code=1
grep -q "^TOUR in $M " "$O/log.txt" || { echo "NOT drawn in $M, see $O/log.txt"; exit 1; }
exit $code
