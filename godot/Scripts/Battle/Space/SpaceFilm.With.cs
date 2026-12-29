using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Whoever shoots at the ship the view goes with is to be seen (a stranger, 29 December: his Rake in the middle of the picture, and the two who shot it to pieces under its own card): --space-trial with [setup=first] [seed=1], or [fleet=Mandate foe=Rake*3].
// He presses the number of his biggest ship twice as soon as somebody shoots, and of the next one when it is gone. No enemy who shoots at it, near enough to be in the picture, lies under a panel for longer than 4 s; the ship itself stays free, and the view never runs.
public partial class SpaceFilm
{
    IEnumerable<int> GoesWith()
    {
        if (Opt("part", "") == "ahead") { foreach (int i in GoesAhead()) yield return i; yield break; }
        if (Opt("part", "") == "any") { foreach (int i in AnyHand()) yield return i; yield break; }
        if (Opt("part", "") == "hand") { foreach (int i in HandOnHim()) yield return i; yield break; }
        if (Opt("part", "") == "stop") { foreach (int i in StopsForAnother()) yield return i; yield break; }
        string foe = Opt("foe", ""); bool made = foe != ""; RemoveChild(_c); _c.QueueFree();
        AddChild(_c = new SpaceCommand { Setup = made ? "small" : Opt("setup", "first"), Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Led = true, Seed = (ulong)F("seed", 1), Against = made ? new Rules.SimpleEnemy((int)F("seed", 1)) : null, Choice = made ? new SpaceChoice { Place = Opt("place", "night"), Fleets = [Rules.SpaceFleet.Parse(Opt("fleet", "Mandate")), Rules.SpaceFleet.Parse(foe)] } : null }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        SpaceCommand.AsListed |= Opt("own", "") == "1"; if (_c.Paused) Hit(Key.Space); while (View.Result == null && !View.Ships.Any(s => s.Side != _c.Side && _c.Fires(s.Id))) { if (_c.Paused) Hit(Key.Space); yield return 0; }
        Vector2 At(int i) => _c.SeenFrom(_c.Eye.Look, _c.Eye.Across, i); /* reckoned, not drawn: a hundred times as quick */ bool Lies(int i) => new Rect2(Vector2.Zero, Size).HasPoint(At(i)) && _c.UnderPanel(At(i));
        int with = -1, shot = 0; float corner = 0, all = 0, others = 0, longest = 0, hidden = 0, hides = 0, runs = 0; string whom = ""; var under = new Dictionary<int, float>(); float since = 0; var was = _c.Eye.Look; float width = _c.Eye.Across;
        for (float until = _c.Clock + F("lasts", 150); View.Result == null && _c.Clock < until;)
        {
            if (with < 0 || View.Ship(with) == null)
            {
                with = Mine().OrderByDescending(i => _c.Scene.Ships[i].Long).ThenBy(i => i).DefaultIfEmpty(-1).First(); if (with < 0) break; if (_c.Chosen.Any()) { Hit(Key.Escape); yield return 0; } Hit(_c.KeyOf(with)); yield return 0; Hit(_c.KeyOf(with)); yield return 0; yield return 0; Check("its number twice goes there", _c.Following.Ships.SequenceEqual([with]), string.Join(" ", _c.Following.Ships)); since = 0; under.Clear(); was = _c.Eye.Look; width = _c.Eye.Across;
            }
            if (_c.Paused) { Hit(Key.Space); yield return 0; } float before = _c.Clock; yield return 0; float dt = _c.Clock - before; since += dt; if (dt <= 0 || _c.Following.Ships.Length == 0) continue; all += dt; if (_c.UnderPanel(Size * new Vector2(0.95f, 0.95f))) corner += dt;
            if (since > 1.5f) runs = Math.Max(runs, _c.Eye.Look.DistanceTo(was) / _c.Eye.Across / dt); was = _c.Eye.Look; if (since > 1.5f && (Lies(with) || !new Rect2(Vector2.Zero, Size).HasPoint(At(with)))) hides += dt;
            foreach (int f in Foes().ToArray())
            {
                bool lies = since > 2 && Lies(f); if (lies && _c.Fires(f)) others += dt; lies &= _c.OnIt1(with).Contains(f); under[f] = lies ? under.GetValueOrDefault(f) + dt : 0; if (lies) hidden += dt; if (under[f] > longest) (longest, whom) = (under[f], $"{_c.Scene.Ships[f].Kind.Name} at {At(f)} after {_c.Clock:0} s, the {_c.Scene.Ships[with].Kind.Name} at {At(with)}, {_c.Eye.Across:0} m across");
                if (under[f] > 3 && under[f] - dt <= 3 && shot++ < 6) { GD.Print($"     under a panel: {whom}"); Draws(true); foreach (int i in Keep($"{shot:00}-under")) yield return i; Draws(false); was = _c.Eye.Look; }
            }
        }
        GD.Print($"     {all:0} s with a ship (panels over the lower right corner for {corner:0} s): whoever shoots at it lay under a panel for {hidden:0.0} s together, {longest:0.0} s at the most ({whom}), anybody who shoots for {others:0.0} s; the ship itself for {hides:0.0} s; at the most {runs * 100:0.0} of 100 of the picture a second");
        Check("there was a fight to go with", all > 20, $"{all:0} s"); Check("nobody who shoots at it lies under a panel for more than 4 s", longest <= 4, $"{longest:0.0} s, {whom}"); Check("the ship itself stays free", hides <= 1, $"{hides:0.0} s"); Check("the view never runs", runs < 0.32f, $"{runs * 100:0} of 100 a second");
    }

    /// <summary>
    /// Until the first enemy is in sight the picture goes with his ships and keeps the room before them, as wide as it opened: `with part=ahead [setup=] [seed=]`. It stood still for half a minute until they had come to its upper edge, and the enemy came from beyond it (The Roll Call by hand,
    /// 29 December). `sent=0`: nobody has an order, and the picture stands still.
    /// </summary>
    IEnumerable<int> GoesAhead()
    {
        SpaceCommand.AsListed |= Opt("own", "") == "1"; bool sent = F("sent", 1) == 1; string setup = _c.Setup; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { ByHand = Dt, Setup = setup, Seed = (ulong)F("seed", 1), StopsForDying = false }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 20; i++) yield return 0; Hit(Key.Space); while (_c.Opening) yield return 0; foreach (int i in Wait(2)) yield return i;
        Vector2 At(int i) => _c.SeenFrom(_c.Eye.Look, _c.Eye.Across, i) / Size; Vector2 Mid() { var all = Mine().Select(At).ToArray(); return all.Aggregate(Vector2.Zero, (a, b) => a + b) / Math.Max(1, all.Length); }
        if (sent) { foreach (int i in All1()) yield return i; foreach (int i in Go(() => _c.SeenFrom(_c.Eye.Look, _c.Eye.Across, Mine().First()) + new Vector2(0, -Size.Y * 0.4f), 0.4f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; Check("they are sent", _c.Given > 0, $"{_c.Given}"); foreach (int i in Wait(0.5f)) yield return i; Hit(Key.Escape); }
        foreach (int i in Go(() => Size * new Vector2(0.93f, 0.5f), 0.3f)) yield return i; if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(5)) yield return i; var first = Mid(); var look = _c.Eye.Look; float width = _c.Eye.Across, off = 0, flown = 0, runs = 0; var from = Mine().ToDictionary(i => i, i => _c.Scene.Ships[i].Flight.Place(_c.Clock)); var was = look; float then = _c.Clock;
        while (View.Result == null && !Foes().Any() && _c.Clock < 90) { yield return 0; if (_c.Paused) break; float dt = _c.Clock - then; then = _c.Clock; if (dt > 0) runs = Math.Max(runs, _c.Eye.Look.DistanceTo(was) / _c.Eye.Across / dt); was = _c.Eye.Look; off = Math.Max(off, Mid().DistanceTo(first)); }
        flown = Mine().Where(from.ContainsKey).Select(i => _c.Scene.Ships[i].Flight.Place(_c.Clock).DistanceTo(from[i])).DefaultIfEmpty(0).Average(); GD.Print($"     {setup}: until {_c.Clock:0} s his ships have flown {flown:0} m, their middle went from {first} to {Mid()} of the picture, {off * 100:0} of 100 at the most; the view {look.DistanceTo(_c.Eye.Look):0} m, {width:0} to {_c.Eye.Across:0} m across, at the most {runs * 100:0.0} of 100 a second"); foreach (int i in Keep("ahead")) yield return i;
        if (sent) { Check("they have flown", flown > 1000, $"{flown:0} m"); if (look.DistanceTo(_c.Eye.Look) < flown * 0.1f) Check("it stood still only because the whole field is in the picture", width >= _c.Eye.Whole.Across * 0.98f, $"{width:0} of {_c.Eye.Whole.Across:0} m"); var on = Mine().Where(from.ContainsKey).Aggregate(Vector3.Zero, (sum, i) => sum + _c.Scene.Ships[i].Flight.Place(_c.Clock) - from[i]).Normalized(); bool ends = _c.Eye.Within(_c.Eye.Look + on * 1000, _c.Eye.Across).DistanceTo(_c.Eye.Look) < 100; if (off >= 0.1f && ends) /* the view has come to its end before they did */ Check("the view is at the end of the field: all of them are in the picture, and a third of it lies before them", Mid().Y > 0.33f && Mine().All(_c.InPicture), string.Join(", ", Mine().Select(At))); else Check("they stay where they are in the picture", off < 0.1f, $"{off * 100:0} of 100"); } else Check("and while they lie still it stands", look.DistanceTo(_c.Eye.Look) < width * 0.02f, $"{look.DistanceTo(_c.Eye.Look):0} m"); Check("no nearer and no farther by itself", Math.Abs(_c.Eye.Across - width) < width * 0.03f, $"{width:0} to {_c.Eye.Across:0} m"); Check("it does not hurry", runs < 0.05f, $"{runs * 100:0.0} of 100 a second");
    }

    /// <summary>
    /// While the view goes with a ship and his pointer rests on an enemy, or the ring of orders is open, the picture does not slide aside by itself: `with part=hand [setup=] [seed=]`.
    /// </summary>
    IEnumerable<int> HandOnHim()
    {
        string foe = Opt("foe", ""); bool made = foe != ""; RemoveChild(_c); _c.QueueFree();
        AddChild(_c = new SpaceCommand { Setup = made ? "small" : Opt("setup", "first"), Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Led = true, Seed = (ulong)F("seed", 1), Against = made ? new Rules.SimpleEnemy((int)F("seed", 1)) : null, Choice = made ? new SpaceChoice { Place = Opt("place", "night"), Fleets = [Rules.SpaceFleet.Parse(Opt("fleet", "Mandate")), Rules.SpaceFleet.Parse(foe)] } : null }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        SpaceCommand.AsListed |= Opt("own", "") == "1"; if (_c.Paused) Hit(Key.Space); while (View.Result == null && !View.Ships.Any(s => s.Side != _c.Side && _c.Fires(s.Id))) { if (_c.Paused) Hit(Key.Space); yield return 0; }
        int with = -1, holds = 0, slid = 0, turns = 0; float most = 0, sum = 0, all = 0, away = 0, idle = 0; Vector3 last = Vector3.Zero; string worst = "";
        for (float until = _c.Clock + F("lasts", 200); View.Result == null && _c.Clock < until;)
        {
            if (with < 0 || View.Ship(with) == null) { with = Mine().OrderByDescending(i => _c.Scene.Ships[i].Long).ThenBy(i => i).DefaultIfEmpty(-1).First(); if (with < 0) break; if (_c.Chosen.Any()) { Hit(Key.Escape); yield return 0; } Hit(_c.KeyOf(with)); yield return 0; Hit(_c.KeyOf(with)); yield return 0; yield return 0; foreach (int i in Wait(2)) yield return i; }
            foreach (int f in Free(3)) yield return f; if (View.Ship(with) == null || !Foes().Any(f => _c.InPicture(f) && !_c.UnderPanel(Spot(f)))) continue;
            int on = Foes().Where(f => _c.InPicture(f) && !_c.UnderPanel(Spot(f))).OrderBy(f => _c.Scene.Ships[f].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[with].Flight.Place(_c.Clock))).First(); foreach (int i in Go(() => Spot(on), 0.3f)) yield return i;
            var was = _c.AsideNow.Now; float path = 0, begins = _c.Clock; var before = was; for (float to = _c.Clock + 3; _c.Clock < to && View.Result == null;) { if (_c.Paused) Hit(Key.Space); yield return 0; if (!_c.UnderHisHand) continue; path += _c.AsideNow.Now.DistanceTo(before) / _c.Eye.Across; before = _c.AsideNow.Now; }
            holds++; sum += path; if (path > 0.01f) slid++; if (path > most) (most, worst) = (path, $"{begins:0} s, the pointer on the {_c.Which(on)}, with the {_c.Which(with)}"); foreach (int i in Go(() => new Vector2(Size.X * 0.5f, 4), 0.2f)) yield return i;
        }
        GD.Print($"     {holds} times his pointer lay on an enemy for 3 s; the picture slid aside under it {slid} times, {most * 100:0.0} of 100 of its width at the most ({worst}), {sum * 100:0.0} together; the way aside turned back {turns} times in {all:0} s; it looked aside {away:0} s, of those {idle:0} s while nobody shot");
        Check("his pointer lay on enemies", holds > 4, $"{holds}"); Check("the picture does not slide aside under his hand", most < 0.005f, $"{most * 100:0.0} of 100, {worst}");

        IEnumerable<int> Free(float seconds) { for (float to = _c.Clock + seconds; _c.Clock < to && View.Result == null;) { if (_c.Paused) Hit(Key.Space); float then = _c.Clock; var from = _c.AsideNow.Now; yield return 0; float dt = _c.Clock - then; var step = _c.AsideNow.Now - from; all += dt; if (_c.AsideNow.To.Length() > _c.Eye.Across * 0.02f) { away += dt; if (!Foes().Any(_c.Fires)) idle += dt; } if (step.Length() > _c.Eye.Across * 1e-4f) { if (step.Dot(last) < 0) turns++; last = step; } } }
    }

    /// <summary>
    /// He goes with his biggest ship, the battle stops for another one that is dying, and Space lets it go on: eight seconds later the view is with his ship again. `with part=stop [setup=the-canyon] [seed=]`;
    /// </summary>
    IEnumerable<int> StopsForAnother()
    {
        int moved = 0, back = 0; float without = 0, hides = 0, aims = 0; SpaceCommand.AsListed |= Opt("own", "") == "1"; for (int tries = 0; tries < 5 && moved == 0; tries++) // not in every battle a big one of his is dying in time: then the next one
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = Opt("setup", "the-canyon"), Opens = false, StopsAtContact = false, StopsForDying = true, ByHand = Dt, Led = true, Seed = (ulong)F("seed", 1) + (ulong)tries * 100 }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
            if (_c.Paused) Hit(Key.Space); while (View.Result == null && !View.Ships.Any(s => s.Side != _c.Side && _c.Fires(s.Id))) { if (_c.Paused) Hit(Key.Space); yield return 0; }
            int with = Mine().OrderByDescending(i => _c.Scene.Ships[i].Long).ThenBy(i => i).First(); if (_c.Chosen.Any()) { Hit(Key.Escape); yield return 0; } Hit(_c.KeyOf(with)); yield return 0; Hit(_c.KeyOf(with)); yield return 0; foreach (int i in Go(() => new Vector2(Size.X * 0.5f, 4), 0.2f)) yield return i;
            while (View.Result == null && View.Ship(with) != null && _c.Clock < F("lasts", 420))
            {
                if (!_c.Paused) { yield return 0; continue; } bool dying = _c.DyingOnes.Count > 0 && !_c.DyingOnes.Contains(with); foreach (int i in Wait(1)) yield return i; string whom = dying ? _c.Which(_c.DyingOnes[0]) : ""; float at = _c.Clock; Hit(Key.Space); yield return 0; if (!dying || _c.Following.Ships.Contains(with)) continue; /* the picture that he had holds them both: it stayed */ moved++;
                for (float then = _c.Clock; View.Result == null && View.Ship(with) != null && _c.Clock < at + 30 && !_c.Paused; then = _c.Clock) { yield return 0; float dt = _c.Clock - then; if (_c.Clock < at + 8 || dt <= 0) continue; aims += dt; if (!_c.Following.Ships.Contains(with)) without += dt; if (Foes().Any(f => _c.Fires(f) && _c.UnderPanel(_c.SeenFrom(_c.Eye.Look, _c.Eye.Across, f)) && new Rect2(Vector2.Zero, Size).HasPoint(_c.SeenFrom(_c.Eye.Look, _c.Eye.Across, f)))) hides += dt; }
                bool again = _c.Following.Ships.Contains(with); if (again) back++; GD.Print($"     {at:0} s, for the {whom}: at {_c.Clock:0} s the view goes with [{string.Join(" ", _c.Following.Ships.Select(_c.Which))}], the {_c.Which(with)} at {_c.SeenFrom(_c.Eye.Look, _c.Eye.Across, with) / Size}"); Draws(true); foreach (int i in Keep($"stop-{moved}")) yield return i; Draws(false);
            }
        }
        GD.Print($"     {moved} stops took the view away from his ship, {back} times it went back; from 8 s to 30 s after them it was without his ship for {without:0} of {aims:0} s, and somebody who shoots lay under a panel for {hides:0} s"); Check("a stop took the view away", moved > 0, $"{moved}"); Check("and it goes back to his ship", back == moved, $"{back} of {moved}");
    }

    /// <summary>
    /// A hand that does anything at any second: a ship's number twice, the wheel, everybody, the fight again, a slide; also while the battle stands. Two things are asked: the first stop is at most 15.5 km wide, and somebody has the view, the game, a ship or he himself: `with part=any [setup=] [seed=] [dice=]`.
    /// The critic of 29 December pressed 1 1 before the first enemy came, and the first stop stayed thirty kilometres wide; every check had pressed it at a convenient moment.
    /// </summary>
    IEnumerable<int> AnyHand()
    {
        SpaceCommand.AsListed |= Opt("own", "") == "1"; string setup = _c.Setup; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { ByHand = Dt, Setup = setup, Led = true, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 20; i++) yield return 0; Hit(Key.Space); while (_c.Opening) yield return 0;
        bool his = false, met = false; float nobody = 0, longest = 0, next = _c.Clock + Any(1, 8); string did = "", worst = ""; int stops = 0; var hands = new List<string>(); foreach (int i in Go(() => Size * new Vector2(0.5f, 0.45f), 0.2f)) yield return i;
        while (View.Result == null && Mine().Any() && _c.Clock < F("lasts", 260))
        {
            if (_c.Paused)
            {
                foreach (int i in Wait(1.4f)) yield return i; if (!met && _c.Helps.Contains("in sight")) { met = true; float across = _c.Eye.Across; GD.Print($"     {_c.Clock:0} s: {_c.Helps}: {across:0} m across, before it {string.Join(", ", hands)}"); Check("the first stop is at most 15.5 km wide", across <= 15600, $"{across:0} m, before it {string.Join(", ", hands)}"); Draws(true); foreach (int i in Keep("any")) yield return i; Draws(false); }
                stops++; if (Any(0, 1) < 0.6f) foreach (int i in Does()) yield return i; if (_c.Paused) Hit(Key.Space); yield return 0; continue;
            }
            if (_c.Clock >= next) { foreach (int i in Does()) yield return i; next = _c.Clock + Any(2, 14); } float was = _c.Clock; yield return 0; bool held = _c.Keeps || _c.Eye.Follows || his || _c.Wreck >= 0; nobody = held ? 0 : nobody + _c.Clock - was; if (nobody > longest) (longest, worst) = (nobody, $"{_c.Clock:0} s, after {did}");
        }
        GD.Print($"     {_c.Clock:0} s, {stops} stops, {hands.Count} times a hand: nobody had the view for {longest:0.0} s at the most ({worst}); {string.Join(", ", hands)}"); Check("there was a first stop", met, ""); Check("somebody has the view", longest < 10, $"{longest:0.0} s, {worst}");

        IEnumerable<int> Does()
        {
            int what = (int)Any(0, 6.99f); did = what switch { 0 or 1 or 2 => "its number twice", 3 => "nearer", 4 => "farther", 5 => "everybody", _ => "to the fight" }; if (what == 5 && Any(0, 1) < 0.5f) did = "a slide"; hands.Add($"{_c.Clock:0} s {did}{(_c.Paused ? " (it stands)" : "")}"); if (Any(0, 1) < 0.5f) foreach (int i in Go(() => Size * new Vector2(Any(0.3f, 0.7f), Any(0.3f, 0.6f)), 0.2f)) yield return i;
            switch (did)
            {
                case "its number twice": var all = Mine().ToArray(); int ship = all[(int)Any(0, all.Length - 0.01f)]; Hit(_c.KeyOf(ship)); yield return 0; Hit(_c.KeyOf(ship)); yield return 0; if (_c.Eye.Follows) his = false; break;
                case "nearer" or "farther": var way = did == "nearer" ? MouseButton.WheelUp : MouseButton.WheelDown; for (int n = 0; n < 2; n++) { Mouse(way, true); yield return 0; Mouse(way, false); yield return 0; } if (!_c.Eye.Follows && !_c.Keeps) his = true; break;
                case "everybody": foreach (int i in All1()) yield return i; break;
                case "to the fight": Hit(Key.F); yield return 0; if (_c.Keeps) his = false; break;
                default: foreach (int i in Pan(new Vector2(Any(-160, 160), Any(-120, 120)), 0.3f)) yield return i; if (!_c.Eye.Follows && !_c.Keeps) his = true; break;
            }
        }
    }
}
