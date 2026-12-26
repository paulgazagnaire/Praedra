#!/usr/bin/env bash
# Plays the new space battle by hand from a shell: every line is one thing a hand does (tap, drag, key, run 10), and after each there is a picture. What the lines can say is at the top of Scripts/Battle/Space/SpaceFilm.Hand.cs.
#   godot/space-play.sh setup                         once in a fresh container: .NET, the drawing driver, Godot, the first import and build (about four minutes)
#   godot/space-play.sh start DIR [setup=first] [seed=1] [side=0]   a new battle (setup: a scene or a fight by its id; side=1 leads the Collective, its fleet at the near end as in the game); its pictures go to DIR/NNN.png (DIR/000.png is the beginning)
#   godot/space-play.sh do DIR "tap 640 300" "key Space" "run 10"   does these and says where the picture after each is
#   godot/space-play.sh stop DIR
#   godot/space-play.sh film DIR FILE.mp4 [FIRST,LAST]     films the same battle from DIR/orders.txt, 30 pictures a second (about a second of work for each picture without a graphics chip)
# GODOT, NUPKGS: where Godot and its packages are (setup puts them in /tmp/godot). SIZE: 1440x900, the shape of a MacBook's screen.
set -eu
root=$(cd "$(dirname "$0")/.." && pwd); tools=/tmp/godot; size=${SIZE:-1440x900}
godot=${GODOT:-$(ls $tools/ed/*/Godot_v4*_linux.x86_64 2> /dev/null | head -1 || true)}; packages=${NUPKGS:-$tools/nupkgs}; what=${1:-help}; [ $# -gt 0 ] && shift
screen() { if [ -z "${DISPLAY:-}" ]; then xvfb-run -a -s "-screen 0 ${size}x24" "$@"; else "$@"; fi; }
build() { dotnet build "$root/godot" -p:RestoreAdditionalProjectSources="$packages" -v q --nologo > /tmp/space-play-build.log 2>&1 || { grep -E "error" /tmp/space-play-build.log | sort -u | head; exit 1; }; }
case $what in
  setup)
    command -v dotnet > /dev/null && command -v xvfb-run > /dev/null && command -v ffmpeg > /dev/null || { sed -i 's#http://#https://#g' /etc/apt/sources.list.d/ubuntu.sources 2> /dev/null || true; apt-get update -qq; apt-get install -y -qq dotnet-sdk-8.0 mesa-vulkan-drivers xvfb ffmpeg unzip > /dev/null; }
    if [ -z "$godot" ]; then
      mkdir -p $tools/ed $tools/nupkgs; curl -fsSL -o $tools/ed.zip https://github.com/godotengine/godot/releases/download/4.7.1-stable/Godot_v4.7.1-stable_mono_linux_x86_64.zip
      unzip -q -o $tools/ed.zip -d $tools/ed; find $tools/ed -name '*.nupkg' -exec cp {} $tools/nupkgs/ \; ; godot=$(ls $tools/ed/*/Godot_v4*_linux.x86_64 | head -1)
    fi
    build; "$godot" --headless --path "$root/godot" --import > /tmp/space-play-import.log 2>&1 || true; echo "ready: godot/space-play.sh start DIR" ;;
  start)
    dir=$(mkdir -p "$1" && cd "$1" && pwd); shift; [ -f "$dir/orders.txt" ] && { echo "$dir already holds a battle"; exit 1; }
    build; mkdir "$dir/built"; cp -r "$root/godot" "$root/core" "$root/data" "$dir/built/"; : > "$dir/orders.txt"; echo "$*" > "$dir/with.txt" # its own copy, so that work can go on beside it
    (cd "$dir/built/godot" && screen "$godot" --path . --rendering-method mobile --resolution "$size" -- --space-film x.png play=lines live=1 "orders=$dir/orders.txt" "$@") > "$dir/log.txt" 2>&1 < /dev/null &
    for i in $(seq 300); do [ -f "$dir/000.png" ] && { echo "$dir/000.png"; exit 0; }; sleep 1; done; tail -5 "$dir/log.txt"; exit 1 ;;
  do)
    dir=$(cd "$1" && pwd); shift; for line in "$@"; do
      echo "$line" >> "$dir/orders.txt"; case $line in '#'* | '') continue ;; end) exit 0 ;; esac
      n=$(printf %03d "$(wc -l < "$dir/orders.txt")"); for i in $(seq 1200); do [ -f "$dir/$n.png" ] && break; sleep 0.25; done
      [ -f "$dir/$n.png" ] || { echo "no picture after: $line"; tail -5 "$dir/log.txt"; exit 1; }; echo "$dir/$n.png  $(grep "^$n " "$dir/said.txt" | tail -1 | cut -c5-)"
    done ;;
  stop) echo end >> "$1/orders.txt" ;;
  film)
    dir=$(cd "$1" && pwd); out=$2; pipe=$(mktemp -u); mkfifo "$pipe"; ffmpeg -y -loglevel error -f rawvideo -pix_fmt rgb24 -s "$size" -r 30 -i "$pipe" -c:v libx264 -crf 20 -pix_fmt yuv420p -movflags +faststart "$out" & maker=$!
    # shellcheck disable=SC2046
    (cd "$dir/built/godot" && screen "$godot" --path . --rendering-method mobile --resolution "$size" -- --space-film "$pipe" play=lines "orders=$dir/orders.txt" ${3:+cut=$3} $(cat "$dir/with.txt") > "$dir/film.txt" 2>&1); wait $maker; rm -f "$pipe"; echo "$out" ;;
  *) sed -n 2,9p "$0" ;;
esac
