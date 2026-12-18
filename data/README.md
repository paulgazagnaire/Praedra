# Data

| Folder | What | Edited by hand? |
|---|---|---|
| `classic/` | Our tables of the Classic numbers, copied once from the Classic files (B1) and since renamed and cut on purpose. See "Classic data" below. | Yes, with the rule sheet that owns the number |
| `design/` | Our own numbers: the extended galaxy (v6, the two-arm spiral: 555 systems, 553 of them in 64 sectors, plus Glasswood and Frostholm; 394 lanes), pinned slot values, the blockade numbers T and E (`blockade.csv`, m1-forced-stop-and-blockade), the placeholder garrison weights (`garrison-weights.csv`, m2-uprisings-and-garrison), later per-weapon stats and new content. Each file is copied from the spec that owns it. | Only through the owning spec |

`design/system-population.csv` (system, people, source) holds how many people live in each of the 555 systems, copied from the lore (`specs/creative/08-planet-presets.json` popB, as whole people) on 2026-11-03. The harvest report (m5-harvester §7) and the harvest yield when the switch YieldByPopulation is on (m5-harvester §2 effect 8; DEFAULT off: every harvest pays in full) read it.

`design/system-lore.csv` (system, world, from_space, moons, people, resources, story, history, source) holds each of the 555 systems' lore text, copied from `specs/creative/08-planet-presets.json` (text) on 2026-11-04. Only the Lore tab of a system window reads it (screens only); no rule uses it. history is empty where the Lore Master has not written one yet. When the lore changes, run `python3 tools/lore/copy-system-lore.py` (it rewrites this file and system-population.csv from 08) and commit both.

`design/unit-descriptions.csv` (name, role, description, source) holds a short role and description for every class the player can build or train (ships, fighters, regiments, special forces, facilities, defences), is a copy of the Lore Master's `specs/creative/unit-descriptions.csv` (the master; each row's source names the lore file and section). Never edit it in the repo: the Lore Master changes the master and asks the Dev lead to re-copy it. Only the build cards' hover card reads it (screens only); no rule uses it.

`design/starting-facilities.csv` is the data list of m2-construction §Starting yards (seven Orbital Shipyards: four Hand, three neutral), written from that sheet's table.

Sources (project folder `praedra/specs/`): `economy/data/slot-values-draft.csv`. Copied 2026-10-12.

`design/extended-galaxy-v6-planets.csv` and `design/extended-galaxy-v6-lanes.csv` are copied from `planets/data/` (planets/16, the two-arm spiral Paul approved on 2026-10-24; they replace the v5 files, same 555 names and columns). Charter is at 500,500 in the middle of the disc. The lanes file holds 394 links (106 great routes, kind `route`, factor 300; 288 minor, kinds `official` and `bridge`, factor 150; no generated lanes); 359 systems lie on a route. QA-40 fixes (2026-10-25, Planets `fix_v6_qa40.py`, end of spec 16): Dry Reef moved 12 units west (it sat 1 unit from The Notch), no two links cross without a junction, and no link grazes a system that is not on it (390 -> 394 links). Ships fly anywhere; a link only makes travel along it faster (m1-galaxy-data, m1-travel). `design/lane-tiers.csv` maps each link kind to its tier and factor, and `design/expected-galaxy-counts.csv` holds the v6 counts the loader checks. The five `design/day-one/` files were replaced with the v6 deal at the same time, and the `sector` and `group` columns of `design/slot-values-draft.csv` were rewritten from the v6 planets file (the energy, raw and populated values are unchanged). 56 systems changed region: the core is 43 systems, down from 60.

`classic/defense-facilities.csv` (the six `DEFFACSD` classes, m3-planetary-defenses) and `classic/bombardment-defense.csv` (regiment bombardment defense from `TROOPSD`, m3-bombardment B7; since batch B7 also the manufacturing and production facilities from `MANFACSD`/`PROFACSD` word 12 and the Hearth from `ALLFACSD` word 12, row kind `hq`, B7-bombardment §7) come from the importer. Only the Sensor Station row stays in `design/bombardment-defense.csv`.

`design/lane-tolls.csv` (key, value, source) holds the numbers of the lane tolls (m6-lane-tolls §Numbers: room per paying great-route link, the cap per side, the capital bonus of each side, the capital join hops, the raid cut delay and reach, and the raid ramp: `ramp_step_days` is a list of days separated by `;`, `4;7;10;12`), copied from the lane tolls page Paul approved on 2026-12-03 (`specs/economy/lane-tolls.html`) and the ramp he decided on 2026-12-04 (m6-lane-tolls §T-5 Ramp); each row carries its tag (Decided or DEFAULT). `TollParams` reads it, and a test pins it to the record's defaults.

`design/price-changes.csv` (name, cost, maint, source) holds the new refined cost and maintenance of classes too weak for their Classic price (m3-ships-and-fighters §Price changes: Decree II 63/51 and Gleaner 2/2, Paul 2026-12-09 "All A"); each row carries its tag. `PriceChanges` reads it and lays it over the cost table when GameSettings.PriceChanges is on (DEFAULT); the Classic cost file is untouched.

`design/repair-rules.csv` is the data table `RepairRules` of m4-retreat-damage-repair section 5 (strategic repair, slot 6.8: yard needed, cadence, hull divisor, hits per call).

`design/weapons.csv` (one row per ship, arc and weapon type; guns, shot damage, reload, exact DAT range) and `design/combat-ship-stats.csv` (one row per ship: cost, hull, shield pool, regen, deflection, size class, sublight, maneuver, hyperdrive, berths, gravity well) are copied from `praedra/specs/ships/data/` (ships/11 per-weapon stats, Proposal values except the DAT columns; unverified vs Classic) and read by the New battle (m4-battle-new §1) and by CombatStrength (§12). `design/battle-new-tables.csv` is the weapon table of m4-battle-new §2 (damage multipliers and hit chances by target size). Copied 2026-10-12.

`design/combat-ship-stats.csv` column `sublight` (New battle only: closing and kiting speed, m4-battle-new §5) was changed on 2026-10-17 for 17 classes to a lore fit (a lore speed table fitted onto the game's 1-11 scale, higher = faster; Decided Paul 2026-10-17 "correct that"). Not original-game numbers. The original values stay in `classic/capital-ships.csv` `sub_light_engine` and the Classic battle never reads sublight. Fighter rows changed too but the New battle reads only capital-ship sublight, so they have no effect yet. On 2026-12-10 the Wasp's `sublight` went back from the lore fit's 6 to its Classic value 10 (Decided Paul 2026-12-10: "I want this initial value. If this ship is slow it is dead"): it is the fastest hull in the game in both battles.

`design/day-one/day-one-<preset>-seed1.csv` (presets easy, med_a, med_e, hard_a, hard_e) are copied unchanged from `praedra/specs/setup-victory/data/` (setup-victory/09-day-one-state-360, written by `deal_day_one.py`; owners, starting Collective support, explored flags, the Hearth system; PROPOSAL values, 2026-10-12). Read by `NewGame.Create` (m5). Replaced with the v5 versions (555 rows) on 2026-10-16 and the v6 versions on 2026-10-24 (seed 1 file-mode HQ: Atuun). The two rows Glasswood and Frostholm are outside sectors and are skipped.

`design/new-game-forces.csv` holds the starting forces of the playable slice (yards, mines and refineries per side, garrison, fleets, stockpile). Every row is DEFAULT (playable slice 2026-10-12): the setup-victory specs give no starting force numbers, so these are choices to tune, not rules from the original. The ships of a `fleet` row get their ids in the order listed (not by class name), so a rename does not change the game: the AI splits a fleet's highest ids off first, so the order decides which ship leaves home. The lists keep the order the Classic names gave (2026-10-25).

`design/fixed-owners.csv` is the seven Decided fixed owners of m5-setup-and-victory (planets/07), applied on top of the day-one CSVs, which ignore them (sheet Contradictions 6). Fixed owners are strong holders (Hand support 60 to 90).

`design/day-one-anchors.csv` (system, owner, collective_support, source) is the anchor list of `DealMode = Anchored` (m5-setup-and-victory §Mode Anchored; setup-victory/10): 23 Hand anchors, The Thaw, Fallow and The Moorings for the Collective, and 11 locked-neutral systems that are never dealt. `collective_support` is blank except Lenitas 57 and Caminus 58 (Hand-held, Collective sympathy). In Anchored mode it replaces `fixed-owners.csv` (which only `DealMode = File` still applies). Decided by Paul 2026-10-16.

`design/blocs-totals.csv` (preset, collective_total, hand_total, collective_strong, collective_weak, hand_strong, hand_weak, source) holds the five rows of the Anchored totals table (anchors, Charter, The Shoal and the HQ included) and the strong/weak shares. Read by `AnchoredDealer`. Decided by Paul 2026-10-16; the numbers are setup-victory/10 section 5 proposals to tune with the sim.

`classic/research-unlocks.csv` (the research ladders of m5-research: track, research order and difficulty per class) was copied from the Classic files; its row order (capital ships, fighters, regiments, special forces, MANFACSD, PROFACSD, DEFFACSD, then the rows of `design/research-unlocks.csv`) is the catalogue order of the level check. The loader checks that every class of `unit-and-facility-costs.csv` has one row with the same research order.

`design/research-rules.csv` is the data table `ResearchRules` of m5-research (facility tick delay and random span, points per yard, mission point roll, Sensor Station tier 2 rung and cost); each row carries its source tag.

Characters (m5-characters-and-talent, m5-setup-and-victory P9), copied 2026-10-12:
- `classic/characters.csv` holds the 60 original records of `MJCHARSD` and `MNCHARSD` (ids 576-579, 640-641, 832-857, 896-923) (copied from the Classic files). Since B1 Shenir Doran (918) is Talent 10 +- 40 and Noval Vance (919) 30 +- 20, as in the file (the old spec copy had them swapped).
- `design/character-changes.csv` (id, name, skill, base, variance, source) holds Praedra's own skill numbers over a Classic record; `classic/characters.csv` keeps the Classic values. Applied in a game only when `GameSettings.CharacterChanges` is on (DEFAULT; off = the Classic records; saves from before 2026-12-18 load off). The name must match the record or the load fails. So far: Nine (920) combat 10 + 20 and espionage 110 + 10 (Paul 2026-12-18; Classic 80 + 20 each).
- `design/added-heroes.csv` holds the 16 heroes Paul added (heroes/added-heroes: 8 Collective, 4 Hand, 4 Hand Repossessors), Proposal stats, ids after each side's minor block (858-865, 924-931). Skills the source leaves blank are 0+0 and loyalty is 100+0 (DEFAULT, as the 60 originals); each row says so.
- `design/roster.csv` lists the 65 characters in the game, all with `in_game` 1 (Decided, heroes/refined-roster). The 11 cut Classic characters (ids 844, 854, 857, 904-907, 911, 913-915) have no Praedra name, so they are left out of the roster and of `classic/characters.csv` (the importer drops every character not in the roster); only the raw files keep them.
- `design/navigator_speed.csv` is the Navigator table of m5-characters-and-talent (Midwife 50 Traced, the rest Proposal); unlisted characters are 100.
- `design/start-cast.csv` is the fixed start cast of m5-setup-and-victory P9 in placement order (Traced, setup-victory/03), with the two extras rows.
- `design/victory-rules.csv` is the victory rule table of m5-setup-and-victory (subjects by character id); only the `CharacterCaptured` rows are read so far (standard victory is a switch, off by default).

Missions (m5-missions):
- `classic/mission-records.csv` holds the 25 `MISSNSD` records (kind and success table names are ours, missions/01).
- `classic/mission-tables.csv` holds every row of `FOILTB`, the ten `*MSTB` success tables and the decoy table (written as `FDECOYTB`; `TDECOYTB` was identical). Decoys are accepted. The lookup mode stays `Step` (DEFAULT) until B2.
- `mission-numbers.csv`: the rows that are one GNPRTB value are in `classic/` (detection constant, officer percentages, incite support, leadership divisor, research skill gain, group speed, Runner lines speed); the rest (die size, diplomacy and subdue ranges, Midwife's record id; FOILTB below its first row uses the common lookup since B2a) are in `design/mission-numbers.csv`. Each row keeps its source tag.
- `design/mission-foilable.csv` says which kinds a detection can foil (DEFAULT per the sheet).
- `design/assassination-key-targets.csv` lists the key characters (Nobody 578, Mae Abara 576, Cassia Ravilla 641, The Chair 640) and their success cap in percent for Assassination and Abduction (m5-missions section 6a; Decided Paul 2026-10-16, numbers Proposal), plus Ledger 577 and Midwife 579 for Assassination only (column `kinds` = `assassination`; Decided Paul 2026-11-28, card "Kill, but hard"). Tune the caps here, no code change.

Sensor Station (m5-fog-and-hq N4, economy/15 §2; designed, not in Classic; Paul 2026-10-16): its rows are in `design/unit-and-facility-costs.csv` (cost 10, maintenance 5, research order 0), `design/research-unlocks.csv` (level 0, start yes/yes) and `design/bombardment-defense.csv` (DEFAULT 5, the value every facility had before B7), each with its tag.

## Classic data

These tables were copied once from the Classic files (formats: `specs/reverse/02-gdata-formats.md`). The converter and the raw copy were deleted on 2026-10-25 (Paul): our tables are the only source now, and they no longer match Classic (renamed, cut, rebalanced). The converter is in git history before that date.

Loaders read `classic/<file>` and, for `unit-and-facility-costs.csv`, `research-unlocks.csv`, `bombardment-defense.csv` and `mission-numbers.csv`, merge the rows of `design/<file>` (rows not in the game files, each with its own `source` or `tag` column). `gnprtb.csv` (key, v0..v7) and `sdprtb.csv` (key, v0..v15) hold the two parameter tables; a test pins every named GNPRTB/SDPRTB constant in core to them.

## Praedra names (`design/name-migrations.csv`)

`design/name-migrations.csv` (kind, old, new) lists every Classic placeholder name that has a Praedra name: 555 systems, 65 sectors, 29 capital ships, 10 regiments, 9 special forces, 8 fighters, 5 defenses and 65 characters (characters by their short in-game name: the nickname, else the name without its title or epithet, so "Isvet Nib, called Ledger" is Ledger; Lore Master's table `praedra/specs/engine/names/praedra-names.csv`, approved by Paul 2026-10-25). Two things use it:
- `tools/names/apply_names.py` rewrote the CSVs here and the strings and comments of the C# code. Files copied in later from the shared specs may still carry the old names: run `python3 -I tools/names/apply_names.py` from the repository root after copying (it leaves renamed files alone; `--check` only reports). It skips every `kind` column (mission kinds are not places).
- A save written before the rename loads with every old name replaced (`core/Setup/NameMigrations.cs`, called by `GameHost.Load`).

The `canon_region`, `canon_x` and `canon_y` columns (the Classic map's regions and coordinates, carried but never used) were dropped from the planets and slot-values files at the same time.

Words inside identifiers and prose (side names, the harvester, the Hold beam, Talent, character, system and ship words) are in `design/word-migrations.csv`, applied by `tools/names/rename_words.py` and by the save loader. Cut classes are in `design/cut-classes.csv`.
