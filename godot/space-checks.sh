#!/usr/bin/env bash
# The checks of the new space battle's player screen (order 38 part 2, review 56), all of them with one command:
#   GODOT=/path/to/godot godot/space-checks.sh [quick]
# It builds, copies the built project (so that work can go on meanwhile), plays with real mouse, trackpad and key events, and prints one line for each check. Leaves with 1 if a line failed.
# quick: one run of everything instead of three, about an hour and a half on four cores. ONE=2 with quick: the second of the three runs, other seeds and places. Run nothing beside its last part, which measures real time.
set -u
root=$(cd "$(dirname "$0")/.." && pwd); godot=${GODOT:-godot}; runs=3; [ "${1:-}" = quick ] && runs=1; rows=$(seq $runs); [ $runs = 1 ] && rows=${ONE:-1}
work=$(mktemp -d); trap 'rm -rf "$work/godot" "$work/core" "$work/data"' EXIT
dotnet build "$root/godot" ${NUPKGS:+-p:RestoreAdditionalProjectSources=$NUPKGS} -v q --nologo || exit 1
cp -r "$root/godot" "$root/core" "$root/data" "$work/"
screen() { if command -v xvfb-run > /dev/null && [ -z "${DISPLAY:-}" ]; then xvfb-run -a -s "-screen 0 ${XRES:-1280x720}x24" "$@"; else "$@"; fi; }
# trial NAME options...: one run, its log in $work/NAME.log. Without a screen nothing is drawn, and it takes one to three minutes instead of six; words, places and who has the view are reckoned all the same.
# Only `back` reads the finished picture, and `real` and `live` measure what it costs. PICTURES=DIR draws all of them and keeps their pictures there.
trial() {
  local name=$1; shift; if [ -z "${PICTURES:-}" ] && [[ " back real live " != *" $1 "* ]]; then ahead "$name" "$@"; return; fi
  [ -z "${PICTURES:-}" ] || mkdir -p "$PICTURES/$name"
  (cd "$work/godot" && screen timeout 1800 "$godot" --path . --rendering-method mobile --resolution 1280x720 -- --space-trial "$@" ${PICTURES:+"shots=$PICTURES/$name"} > "$work/$name.log" 2>&1; echo "left with $?" >> "$work/$name.log")
}
# without a screen; for `steady` only so are as many pictures a second drawn as asked for, with the game's own clock, which runs a little ahead of the battle
ahead() { local name=$1; shift; (cd "$work/godot" && timeout 1800 "$godot" --headless --path . --resolution 1280x720 -- --space-trial "$@" > "$work/$name.log" 2>&1; echo "left with $?" >> "$work/$name.log"); }
# up to four at a time, five seconds apart: two copies of Godot that start in the same second get in each other's way; with pictures each wants 4 GB, then three
beside() { while [ "$(jobs -rp | wc -l)" -ge $([ -z "${PICTURES:-}" ] && echo 4 || echo 3) ]; do wait -n; done; trial "$@" & sleep 5; }
fight=$(sed -n 2p "$root/data/design/space-fights.csv" | cut -d, -f1) # the first fight a player is offered
for r in $rows; do
  beside "orders-$r-a" orders from=86 pads=0 "dice=$r"; beside "orders-$r-b" orders from=86 pads=1 "dice=$r"
  beside "choose-$r" choose "dice=$r"
  beside "grab-$r-a" grab from=60 first=0 last=34 "dice=${r}1"; beside "grab-$r-b" grab from=60 first=34 last=67 "dice=${r}2"; beside "grab-$r-c" grab from=60 first=67 last=100 "dice=${r}3"
  beside "blink-$r" blink from=86 "dice=$r"
  beside "way-$r" way "dice=$r"
  beside "flow-$r" flow fps=60 seconds=6 place=$(echo graveyard yard graveyard | cut -d' ' -f$r) from=$(echo 0 20 30 | cut -d' ' -f$r) "dice=$r"; beside "flow-$r-b" flow part=hand fps=60 "dice=$r"
  beside "back-$r" back "seeds=$r,$r" goes=$((r < 3)); beside "first-$r" first setup=$(echo five-wasps two-lamps no-way-out | cut -d' ' -f$r) "dice=$r"; beside "helpless-$r" helpless "own=$(echo Writ*2 Writ+Bond Bond*2 | cut -d' ' -f$r)" "foe=$(echo Rake Homeward Grudge | cut -d' ' -f$r)" "seed=$r"; beside "first-$r-b" first part=tag fps=60 setup=five-wasps "dice=$r"
  beside "unseen-$r" unseen from=60 "seed=$r"
  beside "seen-$r" seen "seed=$r" "dice=$r"; beside "seen-$r-b" seen "setup=$fight" "seed=$r" "dice=$r"
  beside "contact-$r" contact "seeds=$((r * 2)),$((r * 2 + 1))"; beside "contact-$r-b" contact "setup=$fight" "seeds=$((r * 3)),$((r * 3 + 2))"; beside "contact-$r-c" contact setup=$(echo the-convoy among-the-dead no-cover | cut -d' ' -f$r) "seeds=$((r * 2 - 1)),$((r * 2))"
  beside "contact-$r-d" contact own=1 setup=$(echo rose-weather among-the-dead night-shift | cut -d' ' -f$r) "seeds=$((r * 2 - 1)),$((r * 2 + 1))"; beside "close-$r-e" close own=1 setup=$(echo among-the-dead what-the-hand-left rose-weather | cut -d' ' -f$r) part=battle "seeds=$((r * 2)),$((r * 2))" # own=1: led from the side that the list gives, the Collective's too; even numbers: by the script, for whoever attacks and does nothing meets nobody
  beside "front-$r" close part=front seeds=1 fights=$(echo five-wasps,two-lamps,no-cover,river-of-stone,the-convoy rose-weather,between-the-floes,no-way-out,thunderheads,the-canyon among-the-dead,night-shift,what-the-hand-left,burn-the-books | cut -d" " -f$r); beside "front-$r-b" close part=front order=one for=60 "seeds=$((r * 2 - 1)),$((r * 2))" fights=what-the-hand-left; beside "contact-$r-e" contact setup=what-the-hand-left "seeds=$((r * 3 - 2)),$((r * 3 - 1))" soon=1 for=30
  beside "open-$r" open "dice=$r" "seed=$r"; beside "open-$r-b" open "setup=$fight" "dice=$r" "seed=$r"; beside "open-$r-c" open part=view fights=$(echo five-wasps,two-lamps,no-cover,river-of-stone,the-convoy rose-weather,between-the-floes,no-way-out,thunderheads,the-canyon among-the-dead,night-shift,what-the-hand-left,burn-the-books | cut -d" " -f$r)
  beside "words-$r" words setup=the-convoy rounds=12 "seed=$r" "dice=$r"
  beside "fell-$r" fell "seed=$((r * 10 - 9))"
  beside "last-$r-a" last "seeds=$((r * 2 + 10)),$((r * 2 + 11))" "dice=$r"; beside "last-$r-b" last idle=1 "seeds=$((r * 2 + 20)),$((r * 2 + 21))" "dice=$r"; beside "last-$r-c" last "setup=$fight" "seeds=$((r * 4 + 3)),$((r * 4 + 6))" "dice=$r"
  beside "ciws-$r" ciws "seed=$r" from=$((r * 40 + 80)) for=60
  beside "ring-$r" ring setup=no-way-out from=60 "dice=$r"; beside "groups-$r" groups setup=what-the-hand-left "dice=$r"; beside "groups-$r-b" groups part=lost setup=what-the-hand-left led=1 "dice=$r"; beside "cover-$r" cover setup=the-convoy "dice=$r"; beside "cover-$r-c" cover setup=what-the-hand-left part=friend from=110 "dice=$r"; beside "cover-$r-b" cover setup=$(echo first what-the-hand-left first | cut -d' ' -f$r) from=$((r == 2 ? 130 : 70)) led=1 heavy=1 "dice=$r"; beside "place-$r" place setup=the-convoy "dice=$r"; beside "leave-$r" leave part=own setup=two-lamps "dice=$r"; beside "leaves-$r" leave part=theirs "dice=$r"
  beside "behind-$r-a" behind part=panel setup=what-the-hand-left "dice=$r"; beside "behind-$r-b" behind part=ride setup=two-lamps from=100 "dice=$r"; beside "behind-$r-c" behind part=rest setup=what-the-hand-left "dice=$r"; beside "behind-$r-d" behind part=once setup=$(echo what-the-hand-left the-canyon river-of-stone | cut -d" " -f$r) "seed=$r"; beside "behind-$r-e" behind part=small $([ $r = 2 ] && echo setup=out-of-the-dust own=1) "seed=$r"
  beside "along-$r-a" along first=$((r * 4 - 4)) last=$((r * 4 - 2)); beside "along-$r-b" along first=$((r * 4 - 2)) last=$((r * 4)) hand=1
  beside "director-$r" director setup=$(echo what-the-hand-left no-cover night-shift | cut -d' ' -f$r) from=40 "dice=$r"
  beside "beside-$r-a" beside part=click setup=the-convoy "dice=$r"; beside "beside-$r-b" beside part=strike setup=the-convoy from=80 "dice=$r"; beside "beside-$r-c" beside part=still setup=what-the-hand-left from=$((r * 10 + 50)) "dice=$r"
  beside "shut-$r" shut setup=burn-the-books "seed=$r"; beside "shut-$r-b" shut setup=thunderheads free=1 "seed=$r"
  beside "kept-$r" kept "seed=$r"
  beside "taking-$r" taking setup=$(echo burn-the-books among-the-dead burn-the-books | cut -d' ' -f$r) own=$((r == 2)) for=600 "seed=$r"; beside "stood-$r" taking part=stood "seed=$r"; beside "lost-$r" leave part=lost setup=white-lie seeds=$r,$((r + 3)); beside "skull-$r" skull setup=$(echo what-the-hand-left no-way-out the-canyon | cut -d" " -f$r) "seed=$r"
  beside "letgo-$r" letgo setup=$(echo no-cover black-morning rose-weather | cut -d' ' -f$r) seed=1 after=$((r == 2 ? 100 : 70)) click=$((r == 2)) own=$((r == 3)) # all of theirs run: one key ends it (order of 28 December, 18:27)
  beside "wreck-$r" dying part=wreck setup=the-roll-call own=1 "seeds=1,$((r + 1))" # who takes the place is dying: both answers speak of the count
  beside "burnt-$r" burnt part=$(echo home click stay | cut -d' ' -f$r) # what he came for burns: nobody starts a new fight by himself, and the battle stops once and asks (order 223)
  beside "ward-$r" ward part=fire "seed=$r"; beside "clock-$r" ward part=clock "seed=$(echo 6 2 3 | cut -d" " -f$r)" # the ship he has to bring home: who shoots at it stops the battle once, and its clock counts to the jump itself (order 223); other starts of The Convoy are over before anybody can jump
  beside "killers-$r" killers setup=$(echo the-roll-call river-of-stone rose-weather | cut -d' ' -f$r) "seed=$r" $([ $r != 2 ] && echo own=1) # the news and the end card name the same one for a ship that is lost
  beside "sights-$r" sights setup=$(echo night-shift night-shift rose-weather | cut -d' ' -f$r) own=1 "seeds=$r" # it stops for the first of theirs who can break a shield, and for the one he came for
  beside "cannot-$r" cannot setup=$(echo out-of-the-dust rose-weather out-of-the-dust | cut -d' ' -f$r) own=$((r == 2)) "seeds=$(echo 1 1 2 | cut -d' ' -f$r)" for=480 # "cannot catch the Shiv any more": one line for each enemy, and it is true
  beside "giveback-$r" giveback setup=$(echo first river-of-stone the-convoy | cut -d' ' -f$r) "seed=$r" # 0 shows the whole field, 0 again (or "To the fight" under the clock, or F) gives the view back to the game
  beside "small-$r-a" small part=empty "seed=$r"; beside "small-$r-b" small part=wall "seed=$r"; beside "small-$r-c" small part=pointer "seed=$r" # a bomber without torpedoes says so; one line at a time says who goes on to whom; the pointer on another enemy is no order
  beside "view-$r-a" small part=gone "seed=$r"; beside "view-$r-b" small part=first "seed=$r"; beside "view-$r-c" small part=held "seed=$r"; beside "view-$r-d" small part=corner "seed=$((4404 + r))"; beside "view-$r-e" small part=once "seed=$r"; beside "view-$r-f" small part=home "seed=$r"; beside "view-$r-g" small part=sent "seed=$r" # the view stays with the fight as long as nobody has touched it (order 233)
  beside "two-$r" leave part=two $([ $r != 1 ] && echo fleet=Bond*3 place=rings) "seed=$r"; beside "inside-$r" inside setup=$(echo the-roll-call burn-the-books the-roll-call | cut -d' ' -f$r) "seed=$r"; beside "both-$r" letgo setup=$(echo rose-weather the-canyon rose-weather | cut -d' ' -f$r) "seed=$(echo 1 3 1 | cut -d' ' -f$r)" after=40 own=$((r != 2)) together=1 # the seconds of ships that leave side by side; one click on the wreck puts every big ship inside; two ships together can still destroy one that runs
  beside "with-$r" with setup=$(echo the-roll-call river-of-stone the-roll-call | cut -d' ' -f$r) "seed=$r"; beside "with-$r-b" with fleet=Mandate "foe=Rake*2+Wasp*3" lasts=240 "seed=$r"; beside "ahead-$r" with part=ahead setup=$(echo the-roll-call what-the-hand-left between-the-floes | cut -d' ' -f$r) own=$((r == 1)) sent=$((r != 3)) "seed=$r"; beside "stop-$r" with part=stop setup=$(echo the-canyon burn-the-books the-canyon | cut -d' ' -f$r) "seed=$((r + 3))"; beside "any-$r" with part=any setup=$(echo the-canyon river-of-stone between-the-floes | cut -d' ' -f$r) "seed=$r" "dice=$r"; beside "hand-$r" with part=hand setup=$(echo burn-the-books river-of-stone the-canyon | cut -d' ' -f$r) "seed=$((r + 1))" # who shoots at the ship the view goes with is not under a panel; until the first enemy is in sight the picture goes with his ships; after a stop for another ship it goes back to the one he was with; nothing slides aside under a pointer that rests on an enemy
  beside "latehome-$r" latehome setup=$(echo rose-weather river-of-stone black-morning | cut -d' ' -f$r) "seed=$r" # a hurt ship sent home that will hardly live that long: its row says so
  beside "bombs-$r" bombs setup=$(echo what-the-hand-left thunderheads what-the-hand-left | cut -d' ' -f$r) "seed=$r" stop=$((r == 3)); beside "bombs-$r-b" bombs setup=burn-the-books "seed=$r" at=Ark speaks=0
  beside "speaks-$r" speaks "place=$(echo belt rings ice | cut -d' ' -f$r)" "seed=$r"; beside "speaks-$r-b" speaks part=small "seed=$r"; beside "joins-$r" behind setup=river-of-stone part=joins "seed=$r" home=$((r != 3)); beside "came-$r" behind setup=what-the-hand-left part=came "seed=$r" $([ $r = 2 ] && echo click=1); beside "lame-$r" leave part=lame "seed=$r"; beside "jail-$r" dying part=field "seeds=$r,$((r + 3))"
  beside "taken-$r" taken "seed=$r"; beside "taken-$r-b" taken part=field "seed=$r"; beside "taken-$r-c" taken part=held "seed=$r"; beside "taken-$r-d" taken part=lets "seed=$r" "own=Subpoena+Decree*3"; beside "taken-$r-e" taken part=bombers "seed=$r"; beside "taken-$r-f" taken part=asks "seed=$r"; beside "taken-$r-g" taken part=decks "seed=$r"; beside "taken-$r-h" taken part=shot "seed=$r"
  beside "hunt-$r" hunt setup=no-cover part=lost "seeds=$r"; beside "hunt-$r-b" hunt setup=no-cover part=back "seeds=$r"; beside "hunt-$r-c" hunt setup=the-convoy part=start "seeds=$r"
  beside "late-$r" leave part=late led=1 setup=$(echo among-the-dead rose-weather among-the-dead | cut -d' ' -f$r) from=$((r == 2 ? 170 : 110)) times=30 "dice=$r"; beside "escort-$r" leave part=escort many=1 "seed=$((r * 10 - 9))"; beside "named-$r" leave part=named setup=white-lie led=1 "seed=$r"; beside "title-$r" leave part=title setup=$(echo what-the-hand-left black-morning thunderheads | cut -d' ' -f$r)
  beside "sound-$r" sound setup=what-the-hand-left led=1 from=$((r * 30 + 90)) for=20 fps=60 "seed=$r"
  beside "speed-$r" speed "seed=$r"; beside "dying-$r" dying setup=$(echo what-the-hand-left among-the-dead the-canyon | cut -d" " -f$r) part=stops own=1 "seeds=$r"; beside "dying-$r-c" dying setup=$(echo no-cover among-the-dead rose-weather | cut -d" " -f$r) part=told own=1 "seeds=$(echo 1,2,3,6 2,5,8 3,6,9 | cut -d" " -f$r)"; beside "dying-$r-f" dying setup=what-the-hand-left part=undone own=1 seeds=$(echo 1 3 4 | cut -d" " -f$r); beside "dying-$r-g" dying setup=$(echo what-the-hand-left among-the-dead the-canyon | cut -d" " -f$r) part=half own=1 "seeds=$r"; beside "dying-$r-h" dying part=orders hand=quick moves=0.5 click=0.2 own=1 fights=$(echo what-the-hand-left rose-weather no-cover | cut -d" " -f$r) "seeds=$(echo 2 2 1 | cut -d" " -f$r)"; beside "dying-$r-d" dying setup=what-the-hand-left part=both "seeds=$r,$((r + 1))"; beside "dying-$r-e" dying setup=$(echo rose-weather among-the-dead river-of-stone | cut -d" " -f$r) part=space own=1 seeds=1,2,3; beside "dying-$r-i" dying part=lastcall own=1 fights=what-the-hand-left,rose-weather "seeds=$r"; beside "dying-$r-j" dying part=flag fights=made "seeds=$r,$((r + 3))" for=420; beside "dying-$r-k" dying part=flag fights=what-the-hand-left seeds=2 "one=$((r < 3))" "dice=$r" for=420; beside "dying-$r-b" dying setup=what-the-hand-left part=$(echo twice off watched | cut -d" " -f$r) "seeds=$r"
  beside "quick-$r" quick "seed=$r" "dice=$r"
  beside "faces-$r" faces setup=what-the-hand-left "seeds=$r,$r"
  beside "wing-$r" wing from=60 "dice=$r"; beside "strays-$r" strays "seed=$r"; beside "home-$r" home "seed=$r"
  beside "close-$r-a" close "setup=$fight" part=battle "seeds=$((r * 2 - 1)),$((r * 2))"; beside "close-$r-b" close "setup=$fight" part=hand "dice=$r"; beside "close-$r-c" close part=kill foe=Homeward+Mule ways=0,2 "seed=$((r * 40 - 39))"; beside "close-$r-g" close part=kill foe=Homeward+Mule ways=3,5 "seed=$((r * 40 - 19))"; beside "close-$r-h" close own=1 setup=$(echo what-the-hand-left among-the-dead the-canyon | cut -d" " -f$r) part=middle "seeds=$r,$r"; beside "close-$r-i" close $(echo "own=Mandate*2+Decree*2,foe=Rake*3+Dodger*3+Hauler*2;setup=the-canyon;setup=no-cover" | cut -d";" -f$r | tr , " ") part=beaten seeds=1,3 idle=$((r == 3)); beside "close-$r-d" close setup=first part=apart "seed=$r"; beside "close-$r-f" close part=last many=1 "foe=$(echo Rake+Hauler Homeward+Hauler Ark+Rake | cut -d" " -f$r)" "seed=$r"
done
# the six stills of the order view, to be looked at: before the first contact and in the middle of the fight, 2, 10 and 15 km across
still() { local name=$1; shift; (cd "$work/godot" && XRES=1920x1080 screen timeout 900 "$godot" --path . --rendering-method mobile --resolution 1920x1080 -- --space-film "$work/$name.png" play=view stills=60 "$@" > "$work/$name.txt" 2>&1); [ -f "$work/$name-60.png" ] && echo "left with 0" > "$work/$name.log" || echo "no   still $name is not there" > "$work/$name.log"; }
shot() { while [ "$(jobs -rp | wc -l)" -ge 3 ]; do wait -n; done; still "$@" & sleep 5; }
beside "edges" edges
shot still-before-02km from=25 across=2000 ship=0 x=-1400 y=-1500; shot still-before-10km from=25 across=10000 ship=0 x=1500 y=1500; shot still-before-15km from=25 across=15000 ship=1 x=1500 y=-1500
shot still-fight-02km from=86 across=2000 ship=1 x=-330 y=-1000; shot still-fight-10km from=86 across=10000 ship=0 on=2; shot still-fight-15km from=86 across=15000 ship=0 x=1500 y=-2500
wait
# what is measured in real time runs alone
for r in $rows; do trial "real-$r" real "seed=$r"; trial "live-$r" live "setup=$fight" "start=$r" "dice=$r"; trial "bare-$r" live for=60 bare=1; trial "lines-$r" live for=60 bare=0
  ahead "steady-$r" steady rate=60 for=110 setup=$(echo what-the-hand-left burn-the-books thunderheads | cut -d' ' -f$r); done
bad=0; for f in "$work"/*.log; do
  name=$(basename "$f" .log); if grep -q "left with 0" "$f" && ! grep -q "Exception:" "$f"; then said="passed"; else said="FAILED"; bad=1; fi
  printf '%-12s %s  %s\n' "$name" "$said" "$(grep -E '^[0-9]+ of [0-9]+\.' "$f" | sed 's/\. .*//')"; grep '^no \|Exception:' "$f" | head -3 | cut -c1-240
  grep -E '^longest wait|what the screen does' "$f" | cut -c1-200
done
echo "logs and stills: $work"; exit $bad
