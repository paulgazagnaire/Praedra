# Praedra.Sim: command-line runner

Runs the core headless and prints what happened, day by day. It reads the core's event list and nothing else, and draws no
random numbers. It finds the repository's `data/` folder by walking up to `Praedra.sln`, so run it from inside the repo.

## `mission`: N seeded missions against a defended system

```
dotnet run --project sim -- mission --kind <MissionKind> --agent "<Name>" [--agent ...] [--side Collective|Hand] [--skills "esp=60,com=50"] \
    [--sf "<Class>:<n>"] [--ships "<Class>:<n>"] [--troops "<Class>:<n>"] [--officer "<Name>" [--officer-esp <n>]] \
    [--target-agent "<Name>"] [--facility Mine] [--at Charter] [--owner Collective|Hand|neutral] [--support 50] [--missions 1000] [--seed 1]
```

Mission k runs in a fresh game with seed (seed + k - 1), incidents off. The team stands at the target, so it lands at once. Agents keep
their record's base skills unless `--skills` sets them. `--ships` is one enemy fleet at the target (`--officer` its Admiral), `--troops`
are landed enemy regiments, fighters or special forces. It prints how often the first iteration succeeded, failed or was foiled, and the
mean detection and success chances the core rolled. The success tables are only the sheet's anchor rows until the importer reads them, so
the success chances are coarse.

```
$ dotnet run --project sim -- mission --kind Espionage --agent "Midwife" --troops "Pacifiers:2" --missions 300
300 Espionage missions by the Collective at Charter (owner Hand, Collective support 50), seeds 1..300
  team: Midwife
  defenders: 2 x Pacifiers
  first iteration: succeeded 294 (98.0%), failed 6 (2.0%), foiled 0 (0.0%)
  detection rolls 0, detections 0, mean chance per detection roll -; success rolls 300, mean success chance 99.0%
  mission 1: no detection rolls; mean end day 12.1
```

## `campaign`: the scripted two-sided test campaign, 1000 days

```
dotnet run --project sim -- campaign [--days 1000] [--seed 1] [--ruleset Classic|New]
```

Builds `core/Setup/TestCampaign.cs` through the composition root (`GameHost`, which loads the data and attaches fleets, economy,
support, construction and control in order) and runs it. This is a TEST scenario, not the real game start: about 17 systems per side in two
regions with support values, mines, refineries, yards (the starting-facilities rows that fall inside the regions), garrisons, a standing
one reserve fleet of real ships per side (they pay upkeep) and a few fleets; then fixed scripted orders by day (periodic build orders, fleet moves, a Subpoena fleet
parked on Annavori from day 60 for a blockade) and one scripted capture (Hand takes Fiducia on day 400, a stand-in for the M3 assault).
It prints a summary per side on day 0 and every 365 days (systems held, raw, refined, free maintenance with capacity and load, facilities,
ships, fighters, regiments, uprisings active, items built, objects scrapped), then the event totals, the final state hash, the random
draws and a runtime line (the runner's own clock). Same seed and ruleset, same output except the runtime. `--ruleset` is the support
garrison ruleset (default Classic).

## `space`: the space battle in free flight

```
dotnet run --project sim -- space run    [--scene first] [--seed 1] [--starts fixed] [--hand script] [--late <s>] [--set <Name>=<value>,...] [--log <file>]
dotnet run --project sim -- space run    --ground shallows --fleets Mandate:40,Writ/Rake,Wasp [--attacker hand|collective|none] [--orders 0:0:keepaway:2,30:1:retreat] [...]
dotnet run --project sim -- space run    --ground shallows --fleets Mandate,Decree/Ark,Rake --wrecks Mandate:100:-150:200:-144,Ark:-150:-60:60:100   (old wrecks; the line "leaves behind" of one battle is the list for the next)
dotnet run --project sim -- space fights [--scene first,...] [--hand nearest] [--late <s>] [--battles 100] [--seed 1] [--starts moved] [--without <class>] [--set <Name>=<value>,...] [--threads <n>]
dotnet run --project sim -- space pick   [--seed 1] [--battles 30]
dotnet run --project sim -- space raid   [--battles 100] [--seed 1] [--row 1..4] [--set <Name>=<value>,...]
dotnet run --project sim -- space chase  [--battles 30] [--seed 1] [--set <Name>=<value>,...]
dotnet run --project sim -- space battle [--scene first] [--seeds 1,2,...] [--hand script] [--set <Name>=<value>,...] [--out space-battle-film.html]
dotnet run --project sim -- space admirals --versus <first>:<second>,... [--ground shallows,night] [--battles 48] [--pairs 0,3 | --hand <fleet> --coll <fleet>] [--seed 1] [--threads <n>] [--list 1]
dotnet run --project sim -- space admirals --leads <hand>:<collective> --ground night --hand Mandate+Writ*2 --coll Rake*2+Wasp [--battles 40] [--ships 1] [--trace one.csv]
dotnet run --project sim -- space worth  [--battles 400] [--leads normal:normal] [--out worth.csv]
dotnet run --project sim -- space film   [--out space-film.html] [--only <part of a run's name>]
```

`admirals` sets one leader against another (m7-space-battle §30): `easy`, `normal` and `hard` are the computer admiral's grades, `simple` the simple enemy, `raid` the raid's, `idle` nobody. A
grade may have some of its numbers changed: `"hard;AheadS=60;Plans=off"`. With `--versus` each start is fought twice with the seats changed, so only what the first leader does better counts; without fleets it uses
six pairs that are about even. `worth` writes down battles between fleets drawn at random, from which the worth of each class is worked out (§31).

`run` fights one battle of a scene of `data/design/space-scenes.csv` (m7-space-battle: `first`, `three-wasps`, `five-wasps`, `two-rakes`, `raid`) to its end and writes
its log (§16). The Collective is led by the simple enemy (§18), in `raid` by the raid's own head (§19.7). `--hand` says who leads the Hand: `idle` gives no orders, `nearest` attacks the nearest enemy
with every ship, `big` sends what can break a shield at the biggest enemy as soon as that one is in sight (or `--late` seconds after) and leaves the escorts to escort,
`once` gives every ship one attack order at first contact and nothing after it, `hunt` is `big` with small ships that go for the enemies behind the Mandate, `script` is the simple enemy on the Hand's side. `five-wasps` is the first fight a player gets; its marks are the tests T136 and T137. With `--starts moved` it is battle
number `--seed` of `fights`: every ship starts a little beside its place and turned a little (`SpaceScene.Start`, the game's "Another start"). `--set` changes numbers and switches of `space-battle.csv` for this run, for example
`PressPercent=0,VolleyFire=true`.

`fights` fights many battles, each from slightly different places (`--starts fixed`: all from the start in the data, with other dice; `--without Writ`: without our Writs), and prints who won, how long they took, the longest silence, the damage of each side, ships
lost, laps, slowed attacks, how often a ship stood still, how much a big ship flew away from its own target or astern, how much a small ship drifted and
how often an escort changed its place, how well the bow-on ships kept their nose on the target, and the slowest tick (true only with
`--threads 1`).

`pick` looks for a new exact start of the first fight a player gets. Every change to how ships fly or hurt can throw the old one out: then the test T136 fails, and as long as T137
(the same fight from varied starts) passes, the fight is as good as before and only its showcase has to be picked again. It counts the start in the data and then `--battles` others
round it, the first with the number `--seed`, and prints the best one as rows for `data/design/space-scenes.csv`. About 10 seconds for a start that is far off, two minutes for one
that is not.

`chase` fights battles between two computer players at every place in turn, lets the winner go after those who got away (m7-pursuit §C), and counts how many of the hunted ships are
destroyed. `HotDriveTicks` is set so that it is about half; measure again when ships, guns or the retreat have changed. About a minute for 30 battles.

`battle` writes one web page that plays battles of `fights` from above, one for each seed: shells, shields, damage, and what each side sees. `film` writes one with the movement
alone: the duel of the first scene without guns, and a set of single manoeuvres folded away below it.
