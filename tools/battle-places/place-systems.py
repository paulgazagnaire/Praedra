#!/usr/bin/env python3
"""Which system has which place of the space battle: writes data/design/system-battle-place.csv.

    python3 tools/battle-places/place-systems.py          writes the file and says how it came out
    python3 tools/battle-places/place-systems.py --look   says it only

Run it again when the lore, the planets or the places change. The same input gives the same file; there is no chance in it.

THE RULES (order 98 on the board of the big night, and 78-the-campaign-fights.md, rule 10)

 1. A place that has the name of a system belongs to that system and to no other (Charter, as soon as data/design/space-maps/charter.csv is there).
 2. A world harvested before the game is The Harvested World, and no other world is. A world harvested during a game becomes one then; that is the game's business, not this file's.
 3. The Drain only where the lore has space that pulls ships in. No system of the lore has a dead star. The Lantern has "a knot of gravity wells that wrecked any ship that tried to cut through".
 4. Everything else goes by signs, the table SIGNS: each sign gives a place points at a system. A sign is a word of the lore (data/design/system-lore.csv) or something the planet's picture has
    (godot/art/planets/planets-live.json). 10 points: the lore says that this very thing is there. 6 to 8: it says so in other words. 1 to 5: it goes with that kind of world. Of the signs for one place
    the strongest counts, and it stands in the column `why`. A place without any sign at a system is never given to it.
 5. A world that starts with an Orbital Shipyard is not The Yard here: it is The Yard as long as its owner holds the shipyard, and this file says what it is without one.
 6. Neighbours have different places. Neighbours are two systems with a lane between them, and each system and the three nearest to it. Two neighbours with the same place cost 12 points,
    more than any sign gives: it happens only where nothing else fits.
 7. A place has 20 systems at least and 72 at most (The Harvested World, The Drain and a place with a system's name: as many as rules 1 to 3 give).
 8. The best sum of points under rules 6 and 7 wins. It is looked for by moving one system at a time, or two in exchange, in the order of their names, until no such move makes the sum better.
 9. TURNS says how each place may be turned (to the right, seen from above) and mirrored (left and right first). Every place may be mirrored. Halfway round looks the same in The Yard and The Harvested
    World, so they are only mirrored; a place that belongs to one system stays as it was built. A quarter round only in Night Side, The Storm and The Veil. Everywhere else rock lies where a fleet would start: eight ships stand scattered over up to
    6 km instead of 4, an Edict gets no nearer to the enemy's start than 0.2 to 1.7 km, and in The Ice Field it cannot move at all (measured with the game's own way finder, 2026-12-25; the test
    EveryViewCanBeFought holds it).
10. Of the systems with the same place, those that see it the same way lie as far from each other as possible.
"""
import csv, json, math, os, re, sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
DESIGN = os.path.join(ROOT, "data", "design")
OUT = os.path.join(DESIGN, "system-battle-place.csv")
LEAST, MOST, SAME_NEIGHBOUR = 20, 72, 12
NEAREST = 3

ALL_FOUR, ALL_EIGHT, MIRROR = [(0, 0), (180, 0), (0, 1), (180, 1)], [(t, m) for m in (0, 1) for t in (0, 90, 180, 270)], [(0, 0), (0, 1)]
TURNS = {"night": ALL_EIGHT, "storm": ALL_EIGHT, "veil": ALL_EIGHT, "yard": MIRROR, "harvested": MIRROR}

# place, points, where to look (w world, f from_space, m moons, s story, h history, r resources), words
WORDS = [
    ("drain", 10, "h", r"knot of gravity wells that wrecked any ship"),
    ("graveyard", 10, "wfm", r"ring of (wrecked ships|fresh wreckage|dumped|wreckage)|wreck fields|wrecks of the last war|ring of [a-z ]*wreckage|hulls? lie broken|breakers' yards|dead hulls"),
    ("graveyard", 8, "wfm", r"\bwrecks?\b|wreckage|\bhulks?\b|breakers?\b"),
    ("graveyard", 7, "wsr", r"breaking yard|old hulls|salvage camps|ship salvage|hull salvage"),
    ("graveyard", 5, "wsr", r"\bsalvage[a-z]*\b|\bscrap\b|\bwrecks\b|wreckage"),
    ("graveyard", 4, "h", r"\bwrecks\b|wreckage"),
    ("moon", 10, "wm", r"shattered moon|broken moon|broken stump of rock|half shot away|half mined away|mined to rubble|cracked moon"),
    ("moon", 7, "m", r"volcanic moon|lava moon|cut into pits|open pits?|stepped pits|scarred by|hollowed|quarries|all mined|cut by (dark|brown|black) cracks|cracked"),
    ("belt", 10, "wmfs", r"asteroid belt|belt of (grey )?rocks?\b|hollow (airless )?asteroid|hundreds of moonlets|drawn in from the belt|\basteroids?\b"),
    ("belt", 8, "wfm", r"band of (grey )?rubble|ring of rubble|debris ring|moonlets"),
    ("belt", 6, "m", r"captured rocks|captured lumps|(three|four|five) more small"),
    ("belt", 5, "m", r"captured (rock|lump)"),
    ("ice", 8, "wfm", r"\bcomet\b|icebergs?|pack ice|ice sheets?|glaciers?|drifting ice"),
    ("ice", 6, "m", r"ice moons|dark ice-rocks|two [a-z ]*ice"),
    ("ice", 4, "m", r"ice moon|ice-rock|frozen moon"),
    ("ice", 3, "wf", r"\b(frozen|snow|frost)\b"),
    ("storm", 10, "wf", r"\blightning\b|thunder"),
    ("night", 10, "f", r"no dark side"),
    ("night", 9, "wf", r"never dark|one city covers|whole world is lit|city-world"),
    ("night", 7, "f", r"(nearly|almost) (black|dark)|night side (is )?(black|dark)|without a single light|not a single light|blaze|carpet of light|grid of lights|sea of light"),
    ("night", 4, "f", r"(at|by) night[^.;]*\b(cit(y|ies)|towns?|lights?|lit)\b"),
    ("veil", 8, "wf", r"\bfog\b|\bmists?\b|\bsmog\b|aurora"),
    ("veil", 7, "f", r"\b(violet|mauve|purple|pink|rose|magenta|lilac|crimson|plum)\b"),
    ("veil", 5, "wf", r"\bhaz[ey]\b|dust storms?"),
    ("yard", 8, "wfms", r"dry ?docks?|refit|repair docks|dock frames|docking ring|dock ring|toll ring|orbital ring|slipways|ring of docks|parking rows?"),
    ("yard", 5, "wfm", r"\bdocks\b|toll stations?|\bslips\b|shipyards?"),
    ("shallows", 5, "wf", r"scattered (white )?cloud|light cloud|clear skies|blue sea|green and gold"),
]


def picture(p):
    """The signs of a planet's picture: (place, points, words for the column `why`)."""
    kind, moons, ring = p["kind"], [m["type"] for m in p.get("moonList") or []], p["ring"].get("type") if p["ring"].get("on") else None
    signs = []
    if ring in ("broad", "narrow", "moonfed", "dusty"): signs.append(("rings", 10, f"a ring round it ({ring})"))
    if ring == "wreck": signs.append(("rings", 6, "a ring round it (broken pieces)"))
    if kind == "gas": signs += [("storm", 7, "a giant with storms"), ("rings", 3, "a giant, and the lore says nothing against a ring"), ("veil", 3, "a giant's coloured clouds")]
    if kind == "ice": signs.append(("ice", 7, "a world of ice"))
    if kind == "city": signs.append(("night", 9, "a city-world"))
    if kind == "locked": signs.append(("night", 6, "one side of it never sees the sun"))
    if kind in ("ring", "shell"): signs += [("yard", 7, "built, not grown"), ("night", 5, "built, not grown")]
    if kind == "lava": signs += [("moon", 5, "a world of fire"), ("belt", 3, "bare rock")]
    if kind == "rock": signs += [("belt", 4, "bare rock"), ("moon", 4, "bare rock"), ("graveyard", 2, "bare rock")]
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
    if "rock" in moons: signs.append(("moon", 4, "a cratered moon"))
    if p.get("craters", 0) >= 0.4: signs.append(("moon", 5, "covered with craters"))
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
    if re.search(r"\bno (natural )?rings?\b|\b(n?or) rings", lore["moons"], re.I) and best.get("rings", (0,))[0] < 10: best.pop("rings", None)
    if shipyard: best.pop("yard", None)
    return best


def own(place, names):
    """Rule 1: the system this place belongs to, or None."""
    return next((n for n in names if n.lower() == place), None)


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
    def alone(n, p, but=None): return signs[n][p][0] - SAME_NEIGHBOUR * sum(1 for o in near[n] if o != but and has.get(o) == p)
    for n in free: has[n] = max(sorted(signs[n]), key=lambda p: signs[n][p][0]); count[has[n]] += 1
    better = True
    while better:
        better = False
        for n in free:
            now = has[n]
            for p in sorted(signs[n]):
                if p == has[n]: continue
                old = has[n]
                gain = alone(n, p) - alone(n, old) + crowd(p, 1) - crowd(p, 0) + crowd(old, -1) - crowd(old, 0)
                if gain > 0: has[n] = p; count[old] -= 1; count[p] += 1
            better |= has[n] != now
        for i, a in enumerate(free):
            for b in free[i + 1:]:
                pa, pb = has[a], has[b]
                if pa == pb or pb not in signs[a] or pa not in signs[b]: continue
                if alone(a, pb, b) + alone(b, pa, a) > alone(a, pa, b) + alone(b, pb, a): has[a], has[b] = pb, pa; better = True
    return has


def turn(names, has, at):
    """Rule 10: how each system sees its place."""
    view = {}
    for place in sorted(set(has.values())):
        those = [n for n in names if has[n] == place]
        ways = [(0, 0)] if own(place, names) else TURNS.get(place, ALL_FOUR)
        def room(n, w): return min((math.dist(at[n], at[o]) for o in those if o != n and view.get(o) == w), default=1e9)
        for n in those: view[n] = max(ways, key=lambda w: room(n, w))
        for _ in range(50):
            moved = False
            # the two that lie closest and see the same: one of them turns, if that gives it more room and takes nobody else's below what these two have
            for n in sorted(those, key=lambda n: (room(n, view[n]), n)):
                best = max(ways, key=lambda w: room(n, w))
                if room(n, best) > room(n, view[n]): view[n] = best; moved = True
            if not moved: break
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
