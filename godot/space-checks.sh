#!/usr/bin/env bash
# The checks of the new space battle's player screen (order 38 part 2, review 56), all of them with one command:
#   GODOT=/path/to/godot godot/space-checks.sh [quick]
# It builds, copies the built project (so that work can go on meanwhile), plays with real mouse, trackpad and key events, and prints one line for each check. Leaves with 1 if a line failed.
# quick: one run of everything instead of three, about six minutes on four cores.
set -u
root=$(cd "$(dirname "$0")/.." && pwd); godot=${GODOT:-godot}; runs=3; [ "${1:-}" = quick ] && runs=1
work=$(mktemp -d); trap 'rm -rf "$work/godot" "$work/core" "$work/data"' EXIT
dotnet build "$root/godot" ${NUPKGS:+-p:RestoreAdditionalProjectSources=$NUPKGS} -v q --nologo || exit 1
cp -r "$root/godot" "$root/core" "$root/data" "$work/"
screen() { if command -v xvfb-run > /dev/null && [ -z "${DISPLAY:-}" ]; then xvfb-run -a -s "-screen 0 1280x720x24" "$@"; else "$@"; fi; }
# trial NAME options...: one run, its log in $work/NAME.log
trial() { local name=$1; shift; (cd "$work/godot" && screen timeout 900 "$godot" --path . --rendering-method mobile --resolution 1280x720 -- --space-trial "$@" > "$work/$name.log" 2>&1; echo "left with $?" >> "$work/$name.log"); }
# up to three at a time, five seconds apart: two copies of Godot that start in the same second get in each other's way
beside() { while [ "$(jobs -rp | wc -l)" -ge 3 ]; do wait -n; done; trial "$@" & sleep 5; }
for r in $(seq $runs); do
  beside "orders-$r" orders from=86 "dice=$r"
  beside "choose-$r" choose "dice=$r"
  beside "grab-$r-a" grab from=60 first=0 last=34 "dice=${r}1"; beside "grab-$r-b" grab from=60 first=34 last=67 "dice=${r}2"; beside "grab-$r-c" grab from=60 first=67 last=100 "dice=${r}3"
  beside "blink-$r" blink from=86 "dice=$r"
  beside "way-$r" way "dice=$r"
  beside "unseen-$r" unseen from=60 "seed=$r"
done
wait
# what is measured in real time runs alone
for r in $(seq $runs); do trial "live-$r" live "dice=$r"; trial "bare-$r" live for=60 bare=1; trial "lines-$r" live for=60 bare=0; done
bad=0; for f in "$work"/*.log; do
  name=$(basename "$f" .log); if grep -q "left with 0" "$f"; then said="passed"; else said="FAILED"; bad=1; fi
  printf '%-12s %s  %s\n' "$name" "$said" "$(grep -E '^[0-9]+ of [0-9]+\.' "$f" | sed 's/\. .*//')"; grep '^no ' "$f" | head -3 | cut -c1-240
  grep -E '^longest wait|what the screen does' "$f" | cut -c1-200
done
echo "logs: $work"; exit $bad
