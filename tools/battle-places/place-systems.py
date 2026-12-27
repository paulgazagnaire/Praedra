#!/usr/bin/env python3
"""Which system has which place of the space battle: writes data/design/system-battle-place.csv.

    python3 tools/battle-places/place-systems.py          writes the file and says how it came out
    python3 tools/battle-places/place-systems.py --look   says it only
    python3 tools/battle-places/place-systems.py --page   the same list for reading, sorted by place (78-which-system-has-which-place.md in the project folder)

Run it again when the lore, the planets or the places change. It starts from the file as it stands, so that a change moves as few systems as possible; there is no chance in it.

THE RULES (order 98 on the board of the big night, 78-the-campaign-fights.md, rule 10, and 82-a-map-for-every-planet.md, order 197)

 1. A place that has the name of a system belongs to that system and to no other (Charter).
 2. A world harvested before the game is The Harvested World, and no other world is. A world harvested during a game becomes one then; that is the game's business, not this file's.
 3. (No black holes: there are none in Praedra. Paul, 2026-12-26.)
 4. A world with a ring has a place in a ring, and no other world has one: ice worlds The Ice Ring, desert worlds The Dust Ring, all others The Rings. Only a ring of wrecks is The Graveyard, a ring that the lore calls an asteroid
    belt is The Belt, and the ring that a broken moon has left on a world without a ring map of its own kind is The Broken Moon.
 5. Otherwise THE KIND OF THE PLANET COMES FIRST: the table OWN says which maps are a kind's own (Paul, 2026-12-27: "We need at least one type of map per type of planet").
    A kind with two maps of its own has the one that its signs speak for. A green world has Night Side where it is full of cities.
 6. A map of another kind stands only where the lore says so in so many words, by the table WORDS: a sign is a word of the lore (data/design/system-lore.csv) or something the planet's picture has
    (godot/art/planets/planets-live.json). 10 points: the lore says that this very thing is there. 8: it says so in other words. Less: it goes with that kind of world. From 8 points on wrecks, docks, broken moons and belts of rock
    come before the kind, and nothing else does: a map of another kind is no way out when a neighbour has the same map (order 197), the place is turned then.
    What the lore denies does not count: no Night Side for its lights where they are few or faint (the Lore Master, 2026-12-25), and a giant without storms, or a violet one, has its coloured clouds, The Veil, instead of The Storm.
 7. A world that starts with an Orbital Shipyard is not The Yard here: it is The Yard as long as its owner holds the shipyard, and this file says what it is without one. Where a moon was its dockyard, the
    moon went with the yard: The Broken Moon (the Lore Master, 2026-12-25).
 8. Neighbours have different places where their own kind or their lore has two for them; else they see the same place turned. Neighbours are two systems with a lane between them, and each system and the three nearest to it.
    The best sum of points wins. It is looked for by moving one system at a time, one together with the neighbours in its way, or two in exchange, in the order of their names, until no such move makes the sum better.
    A place whose ground is not in data/design/space-maps yet is given to nobody: its worlds have the next best until then (LATER). Run this again when it is there.
 9. TURNS says how each place may be turned (to the right, seen from above). The fleets keep their edges, the place turns under them. Half round everywhere. A quarter
    round only in Night Side, The Storm and The Veil: everywhere else rock lies where a fleet would start, eight ships stand scattered over up to 6 km instead of 4, an Edict gets no nearer to the enemy's
    start than 0.2 to 1.7 km, and in The Ice Field it cannot move at all (measured with the game's own way finder, 2026-12-25; the test EveryViewCanBeFought holds it). Nothing is mirrored any more (the Admiral, 2026-12-25; the column says no).
    A place that only one system has stays as it was drawn.
10. Two systems with the same place that lie less than 100 apart on the map (a lane is 29 in the middle) see it in different ways where that is possible, those at the two ends of a lane first, then the nearest two. Which way a system would
    like best hangs on its name alone, and it takes another only for the sake of those near to it, so that a change at one end of the galaxy turns nothing round at the other.
"""
import csv, json, math, os, re, sys, zlib

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
DESIGN = os.path.join(ROOT, "data", "design")
OUT = os.path.join(DESIGN, "system-battle-place.csv")
SAME_NEIGHBOUR, SAME_LANE = 20, 30 # a system on the other end of a lane is more of a neighbour than one that is only near
NEAREST, APART = 3, 100

HALF, QUARTERS = [0, 180], [0, 90, 180, 270]
TURNS = {"night": QUARTERS, "storm": QUARTERS, "veil": QUARTERS}

# the kind of a planet, and the maps of its own (82-a-map-for-every-planet.md, the table told to Paul 2026-12-27 08:43)
OWN = {"gas": ["storm"], "terran": ["shallows", "night"], "desert": ["veil", "belt"], "rock": ["moon", "belt"], "ice": ["ice"], "ocean": ["shallows"], "swamp": ["veil"], "locked": ["night"], "lava": ["plume"], "city": ["night"],
       "ring": ["yard"], "shell": ["yard"]}
KINDS = {"gas": "a gas giant", "terran": "a green world", "desert": "a desert world", "rock": "a world of bare rock", "ice": "a world of ice", "ocean": "an ocean world", "swamp": "a swamp world", "locked": "one side of it never sees the sun",
         "lava": "a world of fire", "city": "a city-world", "ring": "built, not grown", "shell": "built, not grown"}
RINGED = {"ice": "icering", "desert": "dustring"}
LATER = {"plume": ["moon", "belt"], "icering": ["rings"], "dustring": ["rings"]} # as long as the ground is not there
STORY = ("graveyard", "yard", "moon", "belt")
CITIES, LIGHTS, TOWNS = 6, 4, 0.6 # a green world is full of cities from so many points for its nights on; from so many, and with so many towns in its picture, it has enough for Night Side where a neighbour has The Shallows
FIRST, OWN_MAP, WAY_OUT = 120, 90, 75 # points of a map in tenths of a sign: a ring; a map of its own kind; a green world's Night Side that is taken only for a neighbour's sake. A sign of the STORY has its points and 20 on top: 100 to 120

# place, points, where to look (w world, f from_space, m moons, s story, h history, r resources), words
WORDS = [
    ("graveyard", 10, "wfm", r"ring of (wrecked ships|fresh wreckage|dumped|wreckage)|wreck fields|wrecks of the last war|ring of [a-z ]*wreckage|hulls? lie broken|breakers' yards|dead hulls"),
    ("graveyard", 9, "f", r"orbit of dark hulls"),
    ("graveyard", 8, "wfm", r"\bwrecks?\b|wreckage|\bhulks\b|breakers?\b"),
    ("graveyard", 7, "wsr", r"breaking yard|old hulls|salvage camps|ship salvage|hull salvage"),
    ("graveyard", 5, "wsr", r"\bsalvage[a-z]*\b|\bscrap\b|\bwrecks\b|wreckage"),
    ("graveyard", 4, "h", r"\bwrecks\b|wreckage"),
    ("moon", 10, "wm", r"shattered moon|broken moon|broken stump of rock|half shot away|half mined away|mined to rubble|cracked moon"),
    ("moon", 7, "m", r"volcanic moon|lava moon|cut into pits|vast open pit|old open pits|stepped pits|scarred by|hollowed|quarries|all mined|cut by (dark|brown|black) cracks|cracked"),
    ("belt", 10, "wmfs", r"asteroid belt|belt of (grey |smaller )?(rocks?|claims)\b|hollow (airless )?asteroid|hundreds of moonlets|drawn in from the belt|\basteroids?\b"),
    ("belt", 8, "wfm", r"band of (grey )?rubble|ring of rubble|debris ring"),
    ("belt", 6, "m", r"moonlets|captured rocks|captured lumps|(three|four|five) more small"),
    ("belt", 5, "m", r"captured (rock|lump)"),
    ("ice", 8, "wfm", r"\bcomet\b|icebergs?|pack ice|ice sheets?|glaciers?|drifting ice"),
    ("ice", 6, "m", r"ice moons|dark ice-rocks|two [a-z ]*ice"),
    ("ice", 4, "m", r"ice moon|ice-rock|frozen moon"),
    ("ice", 3, "wf", r"\b(frozen|snow|frost(?! lies only))\b"),
    ("storm", 10, "wf", r"\blightning\b|thunder"),
    ("storm", 10, "f", r"\b(vast|great|violet) [a-z ]{0,10}storm\b"),
    ("night", 10, "f", r"no dark side"),
    ("night", 9, "wf", r"never dark|one city covers|whole world is lit|city-world"),
    ("night", 7, "f", r"blaze|carpet of light|grid of lights|sea of light"),
    ("night", 4, "f", r"(at|by) night[^.;]*?\b(cit(y|ies)|towns?|lights?|lit)\b"),
    ("veil", 8, "wf", r"\bfog\b|\bmists?\b|\bsmog\b|aurora"),
    ("veil", 7, "f", r"\b(violet|mauve|purple|pink|rose|magenta|lilac|crimson|plum)\b"),
    ("veil", 5, "wf", r"\bhaz[ey]\b|dust storms?"),
    ("yard", 8, "wfms", r"dry ?docks?|refit|repair docks|dock frames|docking ring|dock ring|toll ring|docking towers|orbital ring|slipways|ring of docks|parking rows?"),
    ("yard", 5, "wfm", r"\bdocks\b|toll stations?|\bslips\b|shipyards?"),
    ("shallows", 7, "wf", r"\blagoons?\b|\breefs?\b|\bshallows\b"),
    ("shallows", 5, "wf", r"scattered (white )?cloud|light cloud|clear skies|blue sea|green and gold"),
]

NO_STORMS = r"\bno great storms\b|\b(almost no|very little) (weather|storms)\b"
ROSE = r"\b(violet|lilac|mauve|rose) gas giant\b" # the coloured nebula as Paul knows it, rose and violet, keeps a home or two (the Skies lead, 2026-12-27)
FEW_LIGHTS = r"\b(faint|few|small|tiny|thin|dim|dimmer)\b[a-z, -]{0,30}\b(lights?|lit|villages?|lamps?|chain|line|sprinkle|towns|clusters)\b|lights are faint|almost dark|nearly black|it is dark|sea is black"


def picture(p):
    """The signs of a planet's picture: (place, points, words for the column `why`)."""
    kind, moons, ring = p["kind"], [m["type"] for m in p.get("moonList") or []], p["ring"].get("type") if p["ring"].get("on") else None
    signs = [("belt", 2, "a belt of rock can lie at any star"), ("veil", 1, "a cloud of gas can drift past any star")]
    if ring in ("broad", "narrow", "moonfed", "dusty"): signs.append(("rings", 10, f"a ring round it ({ring})"))
    if ring == "wreck": signs.append(("rings", 6, "a ring round it (broken pieces)"))
    if kind == "gas": signs += [("storm", 7, "a giant with storms"), ("rings", 1, "a giant, and the lore says nothing against a ring"), ("veil", 3, "a giant's coloured clouds")]
    if kind == "ice": signs.append(("ice", 7, "a world of ice"))
    if kind == "city": signs.append(("night", 9, "a city-world"))
    if kind == "locked": signs += [("night", 6, "one side of it never sees the sun"), ("ice", 4, "the side that never sees the sun is frozen")]
    if kind in ("ring", "shell"): signs += [("yard", 7, "built, not grown"), ("night", 5, "built, not grown")]
    if kind == "lava": signs += [("moon", 5, "a world of fire"), ("belt", 3, "bare rock")]
    if kind == "rock": signs += [("belt", 4, "bare rock"), ("moon", 4, "bare rock")]
    if kind == "swamp": signs += [("veil", 5, "a world under vapour")]
    if kind == "desert": signs += [("belt", 3, "a dry world"), ("veil", 4, "a world of dust"), ("shallows", 3, "a dry world")]
    if kind in ("terran", "ocean"): signs.append(("shallows", 4, "a green or blue world"))
    if p.get("ice", 0) >= 0.55 and kind != "ice": signs.append(("ice", 5, "much ice on it"))
    if p.get("cities", 0) >= 0.67: signs.append(("night", 6, "a night full of lights"))
    if p.get("haze", 0) >= 0.85: signs.append(("veil", 5, "a thick haze"))
    if p.get("oOn"): signs.append(("yard", 9, "a built ring round it"))
    if moons.count("asteroid") >= 2: signs.append(("belt", 6, "small rocks for moons"))
    elif moons.count("asteroid") == 1: signs.append(("belt", 4, "a small rock for a moon"))
    if len(moons) >= 5: signs.append(("belt", 5, f"{len(moons)} moons"))
    if sum(m in ("ice", "frozen", "dirty") for m in moons) >= 2: signs.append(("ice", 5, "moons of ice"))
    if "industrial" in moons: signs.append(("yard", 5, "a moon full of works"))
    if "volcanic" in moons: signs.append(("moon", 6, "a moon of fire"))
    if "rock" in moons: signs.append(("moon", 3, "a cratered moon"))
    if p.get("craters", 0) >= 0.4: signs.append(("moon", 5, "covered with craters") if moons else ("moon", 7, "covered with craters, and no moon in its sky: here is where it fell"))
    return signs


def read(name):
    with open(os.path.join(DESIGN, name), encoding="utf-8") as f: return list(csv.DictReader(f))


def around(text, found):
    """The words of the lore with a few more to both sides, whole words, not over the end of a sentence."""
    a, b = found.span()
    before = re.split(r"[.;:]\s", text[max(0, a - 30):a])[-1]; after = re.split(r"[.;:](\s|$)", text[b:b + 30])[0]
    if a > 30 and len(before) == 30: before = before.split(" ", 1)[-1]
    if b + 30 < len(text) and len(after) == 30: after = after.rsplit(" ", 1)[0]
    return (before + found.group(0) + after).strip(" ,")


def signs_of(lore, planet, shipyard):
    """The strongest sign for each place: {place: (points, why)}."""
    column = dict(w="world", f="from_space", m="moons", s="story", h="history", r="resources")
    best = {}
    def add(place, points, why):
        if place not in best or points > best[place][0]: best[place] = (points, why)
    for place, points, where, words in WORDS:
        for c in where:
            if found := re.search(words, lore[column[c]] or "", re.I): add(place, points, f"the lore: \"{around(lore[column[c]], found)}\" ({column[c]})"); break
    for place, points, why in picture(planet): add(place, points, why)
    if best.get("night", (9,))[0] < 7 and any(re.search(r"\bnights?\b", x, re.I) and re.search(FEW_LIGHTS, x, re.I) for x in re.split(r"[.;]\s", lore["from_space"])): best.pop("night")
    if planet["kind"] == "ocean" and best.get("yard", (0,))[0] == 5: best.pop("yard") # docks for boats
    if re.search(r"\bno (natural )?rings?\b|\b(n?or) rings", lore["moons"] + " " + lore["from_space"], re.I) and best.get("rings", (0,))[0] < 10: best.pop("rings", None)
    if shipyard:
        best.pop("yard", None)
        if found := re.search(r"dry docks?|dock frames", lore["moons"], re.I): add("moon", 8, f"its moon was a dockyard, and went with the yard: \"{around(lore['moons'], found)}\"")
    return best


def ringed(planet): return planet["ring"].get("type") if planet["ring"].get("on") else None


def maps_of(planet, lore, signs, grounds):
    """Rules 4 to 6: the maps a system may have: {place: (points, why)}."""
    kind, ring = planet["kind"], ringed(planet)
    def there(places): return [p for q in places for p in ([q] if q in grounds else LATER.get(q, []))]
    def says(place): return signs[place][0] if signs.get(place, (0, ""))[1].startswith(("the lore", "its moon was", "a built ring")) else 0
    if ring == "wreck" and says("graveyard") >= 9: return {"graveyard": (FIRST, signs["graveyard"][1])}
    if ring == "wreck" and says("belt") == 10: return {"belt": (FIRST, signs["belt"][1])}
    if ring == "wreck" and says("moon") == 10 and kind not in RINGED and kind != "gas": return {"moon": (FIRST, signs["moon"][1])}
    if ring: return {there([RINGED.get(kind, "rings")])[0]: (FIRST, f"{KINDS[kind]} with a ring round it" + (f" ({ring})" if ring != "wreck" else " (broken pieces)"))}
    maps = {}
    told = lore["world"] + " " + lore["from_space"]; calm, rose = (kind == "gas" and re.search(what, told, re.I) for what in (NO_STORMS, ROSE))
    if calm or rose: maps["veil"] = (OWN_MAP, f"a gas giant {'without storms' if calm else 'in violet'}; the lore: \"{around(told, calm or rose)}\"")
    for place in there(OWN[kind]) if not (calm or rose) else []:
        points, why = signs.get(place, (0, ""))
        if kind == "terran" and place == "night":
            if points >= CITIES or points >= LIGHTS and planet.get("cities", 0) >= TOWNS: maps[place] = (OWN_MAP + points if points >= CITIES else WAY_OUT, why)
        else: maps[place] = (OWN_MAP + points // 2, KINDS[kind] + (f"; {why}" if points >= 4 and says(place) else ""))
    for place, (points, why) in signs.items():
        if place == "rings" or says(place) < 8: continue
        if place in STORY: maps[place] = (10 * points + 20, why)
    return maps


def neighbours(names):
    at = {r["name"]: (float(r["map_x"]), float(r["map_y"])) for r in read("extended-galaxy-v6-planets.csv")}
    near = {n: set() for n in names}
    for r in read("extended-galaxy-v6-lanes.csv"): near[r["from"]].add(r["to"]); near[r["to"]].add(r["from"])
    lanes = {n: set(s) for n, s in near.items()}
    for n in names:
        for other in sorted((o for o in names if o != n), key=lambda o: (math.dist(at[n], at[o]), o))[:NEAREST]: near[n].add(other); near[other].add(n)
    return at, near, lanes


def share_out(free, signs, near, lanes, given, stands):
    """Rule 8: a place for every system of `free`. stands: the place each has now."""
    has = dict(given)
    def alone(n, p, but=None): return signs[n][p][0] - sum(SAME_LANE if o in lanes[n] else SAME_NEIGHBOUR for o in near[n] if o != but and has.get(o) == p)
    def gain(n, p): return alone(n, p) - alone(n, has[n])
    def move(n, p): has[n] = p
    for n in free: has[n] = stands[n] if stands.get(n) in signs[n] else max(sorted(signs[n]), key=lambda p: signs[n][p][0])
    better = True
    while better:
        better = False
        for n in free:
            now = has[n]
            for p in sorted(signs[n]):
                if p != has[n] and gain(n, p) > 0: move(n, p)
            better |= has[n] != now
        for n in free: # n moves, and the neighbours that have this place already make room
            for p in sorted(signs[n]):
                if p == has[n]: continue
                before = {n: has[n]}; won = gain(n, p); move(n, p)
                for o in sorted(near[n]):
                    if has[o] != p or o in given or len(signs[o]) < 2: continue
                    q = max((q for q in sorted(signs[o]) if q != p), key=lambda q: gain(o, q)); before[o] = p; won += gain(o, q); move(o, q)
                if won > 0: better = True
                else:
                    for o, old in before.items(): move(o, old)
        for i, a in enumerate(free):
            for b in free[i + 1:]:
                pa, pb = has[a], has[b]
                if pa == pb or pb not in signs[a] or pa not in signs[b]: continue
                if alone(a, pb, b) + alone(b, pa, a) > alone(a, pa, b) + alone(b, pb, a): has[a], has[b] = pb, pa; better = True
    return has


def turn(names, has, at, lanes):
    """Rules 9 and 10: how each system sees its place."""
    alone = {n for n in names if list(has.values()).count(has[n]) == 1}
    ways = {n: [0] if n in alone else sorted(TURNS.get(has[n], HALF), key=lambda w: zlib.crc32(f"{n} {w} 0".encode())) for n in names}
    close = {n: [(o, max(APART - math.dist(at[n], at[o]), 0) + (2 * APART if o in lanes[n] else 0)) for o in names if o != n and has[o] == has[n] and (o in lanes[n] or math.dist(at[n], at[o]) < APART)] for n in names}
    view = {n: ways[n][0] for n in names}
    def alike(n, w): return sum(near ** 4 for o, near in close[n] if view[o] == w)
    better = True
    while better:
        better = False
        for n in names:
            if alike(n, best := min(ways[n], key=lambda w: alike(n, w))) < alike(n, view[n]) - 1e-6: view[n] = best; better = True
    return view


def page(names, has, why, planets):
    print("# Which system has which place\n\nWritten by `tools/battle-places/place-systems.py --page` in the repository (its rules stand in its head); the game's file is `data/design/system-battle-place.csv`. This page is the same list, sorted by place, for reading. "
          "Never correct it here: say what is wrong on the board, the rule gets changed and the list is made again.\n\nThe kind of the planet decides. Where the lore decided, its words stand behind the system.")
    maps = os.path.join(ROOT, "godot", "Scripts", "Battle", "Space", "Maps"); title = {}
    for name in sorted(os.listdir(maps)): # a place says its own name (SpaceMap.Id and Title)
        if not name.endswith(".cs"): continue
        with open(os.path.join(maps, name), encoding="utf-8") as f: text = f.read()
        if t := re.search(r'override string Title => "([^"]+)"', text): title[i[1] if (i := re.search(r'override string Id => "(\w+)"', text)) else name[:-3].lower()] = t[1]
    for p in sorted(set(has.values())):
        those = [n for n in names if has[n] == p]; groups = {}
        for n in those: groups.setdefault(why[n] if "the lore" not in why[n] and "its moon was" not in why[n] else "", []).append(n)
        print(f"\n## {title.get(p, p)}: {len(those)}\n")
        for w in sorted(groups):
            if w: print(f"- *{w}* ({len(groups[w])}): {', '.join(groups[w])}")
        for n in groups.get("", []): print(f"- **{n}** ({KINDS[planets[n]['kind']]}): {why[n]}")


def main():
    lore = {r["system"]: r for r in read("system-lore.csv")}
    with open(os.path.join(ROOT, "godot", "art", "planets", "planets-live.json"), encoding="utf-8") as f: live = json.load(f)
    names = sorted(lore)
    planets = {n: {**live["base"], **live["systems"][n]} for n in names}
    grounds = {f[:-4] for f in os.listdir(os.path.join(DESIGN, "space-maps")) if f.endswith(".csv")}
    shipyards = {r["system"] for r in read("starting-facilities.csv") if r["facility"] == "Orbital Shipyard"}
    signs = {n: maps_of(planets[n], lore[n], signs_of(lore[n], planets[n], n in shipyards), grounds) for n in names}
    at, near, lanes = neighbours(names)

    given, why = {}, {}
    for r in read("harvested-before-game.csv"): given[r["system"]], why[r["system"]] = "harvested", f"harvested {r['harvested']}"
    for n in names:
        if n.lower() in grounds: given[n], why[n] = n.lower(), "its own place"
    free = [n for n in names if n not in given]
    has = share_out(free, signs, near, lanes, given, {r["system"]: r["place"] for r in read("system-battle-place.csv")} if os.path.exists(OUT) else {})
    for n in free: why[n] = signs[n][has[n]][1]
    view = turn(names, has, at, lanes)
    if missing := sorted(set(has.values()) - grounds): sys.exit(f"no such place in space-maps: {missing}")

    if "--page" in sys.argv: return page(names, has, why, planets)
    if "--look" not in sys.argv:
        with open(OUT, "w", newline="", encoding="utf-8") as f:
            w = csv.writer(f, lineterminator="\n")
            w.writerow(["system", "place", "turned", "mirrored", "why", "source"])
            for n in names: w.writerow([n, has[n], view[n], "no", why[n], "78-the-campaign-fights.md 10 (rules: tools/battle-places/place-systems.py)"])

    pairs = [(a, b) for a in names for b in sorted(near[a]) if a < b and has[a] == has[b]]; joined = [(a, b) for a, b in pairs if b in lanes[a]]; twice = [(a, b) for a, b in pairs if view[a] == view[b]]
    print(f"{len(names)} systems. Neighbours with the same map: {len(joined)} at the two ends of a lane, {len(pairs) - len(joined)} that are only near; not even turned: {', '.join(f'{a} and {b} ({has[a]}' + (', A LANE' if b in lanes[a] else '') + ')' for a, b in twice) or 'none'}")
    for p in sorted(set(has.values())):
        those = [n for n in names if has[n] == p]; kinds = [planets[n]["kind"] for n in those]
        print(f"{p:10}{len(those):4}  " + ", ".join(f"{kinds.count(k)} {k}" for k in sorted(set(kinds), key=lambda k: (-kinds.count(k), k))))
    print("Kind by kind, how many have a map of their own:"); good = 0
    for k in OWN:
        those = [n for n in names if planets[n]["kind"] == k and n not in given]; own = [n for n in those if has[n] in (OWN[k] if not ringed(planets[n]) else [RINGED.get(k, "rings")])]; good += len(own)
        others = [f"{n} {has[n]}" for n in those if n not in own]
        print(f"{k:9}{len(own):4} of {len(those):3}" + (f"; others: {', '.join(others)}" if others else ""))
    print(f"together {good} of {len(names) - len(given)}, {100 * good // (len(names) - len(given))} of 100")


if __name__ == "__main__": main()
