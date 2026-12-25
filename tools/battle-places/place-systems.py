#!/usr/bin/env python3
"""Which system has which place of the space battle: writes data/design/system-battle-place.csv.

    python3 tools/battle-places/place-systems.py          writes the file and says how it came out
    python3 tools/battle-places/place-systems.py --look   says it only

Run it again when the lore, the planets or the places change. The same input gives the same file; there is no chance in it.

THE RULES (order 98 on the board of the big night, and 78-the-campaign-fights.md, rule 10)

 1. A place that has the name of a system belongs to that system and to no other (Charter, as soon as data/design/space-maps/charter.csv is there).
 2. A world harvested before the game is The Harvested World, and no other world is. A world harvested during a game becomes one then; that is the game's business, not this file's.
 3. The Drain only where the lore has a dead star: The Lantern and nowhere else (the Lore Master, 2026-12-25).
 4. Everything else goes by signs, the table SIGNS: each sign gives a place points at a system. A sign is a word of the lore (data/design/system-lore.csv) or something the planet's picture has
    (godot/art/planets/planets-live.json). 10 points: the lore says that this very thing is there. 6 to 8: it says so in other words. 1 to 5: it goes with that kind of world, or (1 and 2) it can be anywhere. Of the signs for one place
    the strongest counts, and it stands in the column `why`. A place without any sign at a system is never given to it.
    What the lore denies does not count: no ring where it says "no rings", no Night Side for its lights where they are few or faint (the Lore Master, 2026-12-25).
 5. A world that starts with an Orbital Shipyard is not The Yard here: it is The Yard as long as its owner holds the shipyard, and this file says what it is without one. Where a moon was its dockyard, the
    moon went with the yard: The Broken Moon (the Lore Master, 2026-12-25).
 6. Neighbours have different places. Neighbours are two systems with a lane between them, and each system and the three nearest to it. Two neighbours with the same place cost 12 points,
    more than any sign gives: it happens only where nothing else fits. But two worlds with rings side by side both have The Rings (the Lore Master, 2026-12-25): the ring hangs in the sky of both.
 7. A place has 20 systems at least and 72 at most (The Harvested World, The Drain and a place with a system's name: as many as rules 1 to 3 give).
 8. The best sum of points under rules 6 and 7 wins. It is looked for by moving one system at a time, one together with the neighbours in its way, or two in exchange, in the order of their names, until no such move makes the sum better.
 9. TURNS says how each place may be turned (to the right, seen from above) and mirrored (left and right first). The fleets keep their edges, the place turns under them. Half round everywhere. A quarter
    round only in Night Side, The Storm and The Veil: everywhere else rock lies where a fleet would start, eight ships stand scattered over up to 6 km instead of 4, an Edict gets no nearer to the enemy's
    start than 0.2 to 1.7 km, and in The Ice Field it cannot move at all (measured with the game's own way finder, 2026-12-25; the test EveryViewCanBeFought holds it). What somebody built is never
    mirrored: The Yard, The Graveyard, The Harvested World (the seal of the Hand is a RIGHT hand; the Admiral, 2026-12-25). A place that only one system has stays as it was drawn.
10. Two systems with the same place that lie less than 100 apart on the map (a lane is 29 in the middle) see it in different ways, as long as there is a way left; else the one is taken that keeps them
    farthest apart. Which way a system tries first hangs on its name alone, so that a change at one end of the galaxy turns nothing round at the other.
"""
import csv, json, math, os, re, sys, zlib

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
DESIGN = os.path.join(ROOT, "data", "design")
OUT = os.path.join(DESIGN, "system-battle-place.csv")
LEAST, MOST, SAME_NEIGHBOUR = 20, 72, 12
NEAREST, APART = 3, 100

ALL_FOUR, ALL_EIGHT, BUILT = [(0, 0), (180, 0), (0, 1), (180, 1)], [(t, m) for m in (0, 1) for t in (0, 90, 180, 270)], [(0, 0), (180, 0)]
TURNS = {"night": ALL_EIGHT, "storm": ALL_EIGHT, "veil": ALL_EIGHT, "yard": BUILT, "graveyard": BUILT, "harvested": BUILT}

# place, points, where to look (w world, f from_space, m moons, s story, h history, r resources), words
WORDS = [
    ("drain", 10, "h", r"\bdead star\b"),
    ("graveyard", 10, "wfm", r"ring of (wrecked ships|fresh wreckage|dumped|wreckage)|wreck fields|wrecks of the last war|ring of (?!satellite)[a-z ]*wreckage|hulls? lie broken|breakers' yards|dead hulls"),
    ("graveyard", 9, "f", r"orbit of dark hulls"),
    ("graveyard", 8, "wfm", r"\bwrecks?\b|wreckage|\bhulks?\b|breakers?\b"),
    ("graveyard", 7, "wsr", r"breaking yard|old hulls|salvage camps|ship salvage|hull salvage"),
    ("graveyard", 5, "wsr", r"\bsalvage[a-z]*\b|\bscrap\b|\bwrecks\b|wreckage"),
    ("graveyard", 4, "h", r"\bwrecks\b|wreckage"),
    ("moon", 10, "wm", r"shattered moon|broken moon|broken stump of rock|half shot away|half mined away|mined to rubble|cracked moon"),
    ("moon", 7, "m", r"volcanic moon|lava moon|cut into pits|vast open pit|old open pits|stepped pits|scarred by|hollowed|quarries|all mined|cut by (dark|brown|black) cracks|cracked"),
    ("belt", 10, "wmfs", r"asteroid belt|belt of (grey )?rocks?\b|hollow (airless )?asteroid|hundreds of moonlets|drawn in from the belt|\basteroids?\b"),
    ("belt", 8, "wfm", r"band of (grey )?rubble|ring of rubble|debris ring|moonlets"),
    ("belt", 6, "m", r"captured rocks|captured lumps|(three|four|five) more small"),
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
    ("yard", 8, "wfms", r"dry ?docks?|refit|repair docks|dock frames|docking ring|dock ring|toll ring|orbital ring|slipways|ring of docks|parking rows?"),
    ("yard", 5, "wfm", r"\bdocks\b|toll stations?|\bslips\b|shipyards?"),
    ("shallows", 7, "wf", r"\blagoons?\b|\breefs?\b|\bshallows\b"),
    ("shallows", 5, "wf", r"scattered (white )?cloud|light cloud|clear skies|blue sea|green and gold"),
]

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
    if best.get("night", (9,))[0] < 7 and any(re.search(r"\bnights?\b", x, re.I) and re.search(FEW_LIGHTS, x, re.I) for x in re.split(r"[.;:]\s", lore["from_space"])): best.pop("night")
    if planet["kind"] == "ocean" and best.get("yard", (0,))[0] == 5: best.pop("yard") # docks for boats
    if re.search(r"\bno (natural )?rings?\b|\b(n?or) rings", lore["moons"] + " " + lore["from_space"], re.I) and best.get("rings", (0,))[0] < 10: best.pop("rings", None)
    if shipyard:
        best.pop("yard", None)
        if found := re.search(r"dry docks?|dock frames", lore["moons"], re.I): add("moon", 8, f"its moon was a dockyard, and went with the yard: \"{around(lore['moons'], found)}\"")
    return best


def neighbours(names):
    at = {r["name"]: (float(r["map_x"]), float(r["map_y"])) for r in read("extended-galaxy-v6-planets.csv")}
    near = {n: set() for n in names}
    for r in read("extended-galaxy-v6-lanes.csv"): near[r["from"]].add(r["to"]); near[r["to"]].add(r["from"])
    lanes = {n: set(s) for n, s in near.items()}
    for n in names:
        for other in sorted((o for o in names if o != n), key=lambda o: (math.dist(at[n], at[o]), o))[:NEAREST]: near[n].add(other); near[other].add(n)
    return at, near, lanes


def share_out(free, signs, near, given):
    """Rules 6 to 8: a place for every system of `free`."""
    places = sorted({p for n in free for p in signs[n]})
    has = dict(given); count = {p: 0 for p in places}
    def crowd(p, more): return -1000 * max(0, LEAST - count[p] - more) - 1000 * max(0, count[p] + more - MOST)
    def ringed(n): return signs[n].get("rings", (0,))[0] == 10
    def alone(n, p, but=None): return signs[n][p][0] - SAME_NEIGHBOUR * sum(1 for o in near[n] if o != but and has.get(o) == p and not (p == "rings" and ringed(n) and ringed(o)))
    def gain(n, p): return alone(n, p) - alone(n, has[n]) + crowd(p, 1) - crowd(p, 0) + crowd(has[n], -1) - crowd(has[n], 0)
    def move(n, p): count[has[n]] -= 1; count[p] += 1; has[n] = p
    for n in free: has[n] = max(sorted(signs[n]), key=lambda p: signs[n][p][0]); count[has[n]] += 1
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


def turn(names, has, at):
    """Rules 9 and 10: how each system sees its place."""
    view = {}
    for n in names:
        place = has[n]
        ways = [(0, 0)] if list(has.values()).count(place) == 1 else TURNS.get(place, ALL_FOUR)
        ways = sorted(ways, key=lambda w: zlib.crc32(f"{n} {w[0]} {w[1]}".encode()))
        def room(w): return min((math.dist(at[n], at[o]) for o in view if has[o] == place and view[o] == w), default=math.inf)
        view[n] = next((w for w in ways if room(w) >= APART), None) or max(ways, key=room)
    return view


def main():
    lore = {r["system"]: r for r in read("system-lore.csv")}
    with open(os.path.join(ROOT, "godot", "art", "planets", "planets-live.json"), encoding="utf-8") as f: live = json.load(f)
    names = sorted(lore)
    planets = {n: {**live["base"], **live["systems"][n]} for n in names}
    grounds = {f[:-4] for f in os.listdir(os.path.join(DESIGN, "space-maps")) if f.endswith(".csv")}
    shipyards = {r["system"] for r in read("starting-facilities.csv") if r["facility"] == "Orbital Shipyard"}
    signs = {n: signs_of(lore[n], planets[n], n in shipyards) for n in names}
    at, near, lanes = neighbours(names)

    given, why = {}, {}
    for r in read("harvested-before-game.csv"): given[r["system"]], why[r["system"]] = "harvested", f"harvested {r['harvested']}"
    for n in names:
        if n.lower() in grounds: given[n], why[n] = n.lower(), "its own place"
        elif "drain" in signs[n]: given[n], why[n] = "drain", signs[n]["drain"][1]
    free = [n for n in names if n not in given]
    has = share_out(free, signs, near, given)
    for n in free: why[n] = signs[n][has[n]][1]
    view = turn(names, has, at)
    if missing := sorted(set(has.values()) - grounds): sys.exit(f"no such place in space-maps: {missing}")

    if "--look" not in sys.argv:
        with open(OUT, "w", newline="", encoding="utf-8") as f:
            w = csv.writer(f, lineterminator="\n")
            w.writerow(["system", "place", "turned", "mirrored", "why", "source"])
            for n in names: w.writerow([n, has[n], view[n][0], "yes" if view[n][1] else "no", why[n], "78-the-campaign-fights.md 10 (rules: tools/battle-places/place-systems.py)"])

    pairs = [(a, b) for a in names for b in sorted(near[a]) if a < b]
    same = [(a, b) for a, b in pairs if has[a] == has[b]]
    print(f"{len(names)} systems; {len(pairs)} pairs of neighbours, {len(same)} with the same place" + "".join(f"\n  {a} and {b}: {has[a]}" for a, b in same))
    for p in sorted(set(has.values())):
        those = [n for n in names if has[n] == p]; points = [10 if n in given else signs[n][p][0] for n in those]
        alike = min(((math.dist(at[a], at[b]), a, b) for i, a in enumerate(those) for b in those[i + 1:] if view[a] == view[b]), default=None)
        print(f"{p:10}{len(those):4} systems; the lore or the picture says so (6 points or more) at {sum(x >= 6 for x in points)}; nearest two that see the same: " + (f"{alike[1]} and {alike[2]}, {alike[0]:.0f} apart" if alike else "none"))


if __name__ == "__main__": main()
