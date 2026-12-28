#!/usr/bin/env bash
# Is the packed game whole? Packs it for Linux with the same files as the Mac build, then clicks through it: every page of the home screen (--home-check), every shader (--shader-check), then Space battle, the new battle, two fights to their end card, and back; then it opens every place there is to fight at (check-places.sh).
# What works from the source can still miss a file or a shader in the packed game, and a Mac build cannot be started here. Run it before every Mac build with something new to load.
#   GODOT=/path/to/godot godot/check-packed.sh [PICTURES]      the pictures of every page go to the folder PICTURES
# Needs xvfb-run, mesa-vulkan-drivers and the Linux template (templates/linux_release.x86_64 of Godot's mono export templates) beside macos.zip. Leaves with 1 when a click finds nothing.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; godot=${GODOT:?set GODOT to the Godot 4.7.1 mono binary}; work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
pictures="$(realpath -m "${1:-$work/pictures}")"; mkdir -p "$pictures" "$work/home" "$work/game"
template="${XDG_DATA_HOME:-$HOME/.local/share}/godot/export_templates/4.7.1.stable.mono/linux_release.x86_64"; [ -f "$template" ] || { echo "no Linux template at $template"; exit 1; }
# both presets must pack the same files, or this check says nothing about the Mac build
packs() { awk -v name="name=\"$1\"" '/^\[/{on=0} $0==name{on=1} on && /^(custom_features|export_filter|include_filter|exclude_filter)=/' "$here/export_presets.cfg"; }
[ -n "$(packs macOS)" ] && diff <(packs macOS) <(packs Linux) || { echo "the macOS and the Linux preset in export_presets.cfg do not pack the same files"; exit 1; }
cd "$here"; dotnet build -v q --nologo PraedraViewer.csproj -p:RestoreAdditionalProjectSources="${NUPKGS:-/tmp/godot/nupkgs}" > "$pictures/build.txt" 2>&1 || { grep error "$pictures/build.txt" | sort -u | head; exit 1; }
"$godot" --headless --path . --import > "$pictures/import.txt" 2>&1 || { tail -5 "$pictures/import.txt"; exit 1; }
"$godot" --headless --path . --export-release Linux "$work/game/Praedra.x86_64" > "$pictures/pack.txt" 2>&1; [ -f "$work/game/Praedra.pck" ] || { tail -5 "$pictures/pack.txt"; exit 1; }
# started from another folder and with an empty home, as on a machine that has never seen the project
cd "$work"; code=0; XDG_DATA_HOME="$work/home" timeout 300 xvfb-run -a -s "-screen 0 1440x900x24" "$work/game/Praedra.x86_64" --rendering-method mobile --resolution 1440x900 -- --home-check "$pictures/home" > "$pictures/home.txt" 2>&1 || code=$?
grep -E 'FAIL|HOME CHECK' "$pictures/home.txt" || true
XDG_DATA_HOME="$work/home" timeout 600 xvfb-run -a -s "-screen 0 1440x900x24" "$work/game/Praedra.x86_64" --rendering-method mobile --resolution 1440x900 -- --shader-check > "$pictures/shaders.txt" 2>&1 || code=$?; grep -E '^(ok|no) ' "$pictures/shaders.txt" || code=1 # every shader in the pack, with each of its switches
# closing must not kill it: three times over a heap of thrown-away things (Main._ExitTree). And where the engine never ends (the fourth time it is made to), the game ends itself after five seconds and says so in its log
for n in 1 2 3 stuck; do
  left=0; XDG_DATA_HOME="$work/home" timeout 60 "$work/game/Praedra.x86_64" --headless -- --close-check $n > "$pictures/close-$n.txt" 2>&1 || left=$?
  took=$(( $(date +%s%3N) - $(sed -n 's/^closing at //p' "$pictures/close-$n.txt" | grep . || echo 0) )); guard=no; if grep -q "did not close within" "$pictures/close-$n.txt"; then guard=yes; fi
  echo "closing ($n): $took ms, exit $left, ended by the guard: $guard"
  if [ "$n" = stuck ]; then [ "$left $guard" = "137 yes" ] && [ "$took" -lt 8000 ] || { echo "a game that is stuck while it closes does not end itself"; code=1; }
  elif [ "$left" != 0 ]; then echo "the game died while it closed: exit $left"; code=1; fi
done
XDG_DATA_HOME="$work/home" timeout 900 xvfb-run -a -s "-screen 0 1440x900x24" "$work/game/Praedra.x86_64" --rendering-method mobile --resolution 1440x900 -- --space-door "$pictures/page.png" > "$pictures/log.txt" 2>&1 || code=$?
grep -E '^(ok|no) ' "$pictures/log.txt" || true; XDG_DATA_HOME="$work/home" GAME="$work/game/Praedra.x86_64" "$here/check-places.sh" "$pictures/places" || code=1; if grep -hm5 "Exception:\|SHADER ERROR\|SCRIPT ERROR" "$pictures/home.txt" "$pictures/shaders.txt" "$pictures/log.txt"; then code=1; fi
# what the engine itself complains about (a machine without sound is no fault)
if grep -h '^ERROR' "$pictures/home.txt" "$pictures/shaders.txt" "$pictures/log.txt" "$pictures"/places/*.txt | grep -v '"status < 0"' | sort | uniq -c | head -5 | grep .; then code=1; fi
exit $code
