using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check that a player who loses a ship reads why (69-the-big-night, reports/silent-powers-collective.md): --space-trial taken
public partial class SpaceFilm
{
    /// <summary>"An Ark" and "a Rake" where there are two of them, "the Barricade" where there is one: part=words, in a fight with two Arks.</summary>
    IEnumerable<int> WordsTold()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "what-the-hand-left", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0;
        foreach (var kind in _c.Log.Ships.GroupBy(s => (s.Class, s.Hand)))
        {
            string says = _c.Called(kind.First().Id), wants = (kind.Count() == 1 ? "The " : "AEIOU".Contains(kind.Key.Class[0]) ? "An " : "A ") + kind.Key.Class; Check($"one of {kind.Count()} is \"{wants}\"", says == wants, says);
        }
    }
    /// <summary>
    /// A Mandate with three squadrons against more bombers than it can stop. When its shield falls the news counts the bombers that are near, when the first torpedoes leave it says so, and "lost" names who took the hull; the list goes on saying what its squadrons do while it is chosen.
    /// Before that: it leaves, and the pointer says that a click on the ground keeps it here.
    /// </summary>
    IEnumerable<int> Taken()
    {
        if (Opt("part", "") == "shot") { foreach (int i in ShotTold()) yield return i; yield break; } if (Opt("part", "") == "words") { foreach (int i in WordsTold()) yield return i; yield break; } if (Opt("part", "") == "decks") { foreach (int i in DecksTold()) yield return i; yield break; } if (Opt("part", "") == "asks") { foreach (int i in StrikeAsks()) yield return i; yield break; } if (Opt("part", "") == "bombers") { foreach (int i in BombersTold()) yield return i; yield break; } if (Opt("part", "") == "field") { foreach (int i in FieldTold()) yield return i; yield break; } if (Opt("part", "") == "held") { foreach (int i in HeldTold()) yield return i; yield break; } if (Opt("part", "") == "lets") { foreach (int i in LetsTold()) yield return i; yield break; } RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "taken", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse("Mandate(Sickle*3)+Writ"), Rules.SpaceFleet.Parse("Homeward(Ox*4)+Ark(Ox*3)+Grudge*2")] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (!_c.Paused) Hit(Key.Space); yield return 0; int ship = _c.Log.Ships.First(s => s.Class == "Mandate").Id;
        // it leaves, and a click on the ground takes that back
        foreach (int i in Choose(ship)) yield return i; Hit(Key.R); yield return 0; yield return 0; Check("it leaves", _c.RowSays(ship).StartsWith("Leav"), _c.RowSays(ship)); var free = FreeSpot(); foreach (int i in Go(() => free, 0.2f)) yield return i; yield return 0; Check("the pointer says that it stays", _c.TagSays.StartsWith("Stay, move here"), _c.TagSays);
        foreach (int i in Shot("stay")) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; yield return 0; Check("and so it does", _c.NewestOf(ship)?.Kind == Rules.SpaceOrderKind.Move, _c.RowSays(ship)); foreach (int i in Go(() => FreeSpot(), 0.2f)) yield return i; Check("now it is a plain move again", !_c.TagSays.StartsWith("Stay"), _c.TagSays);
        // to the middle, and there the enemy comes
        foreach (var s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 0))); Hit(Key.L); yield return 0; Hit(Key.Space); string all = "", wings = null; bool was = true, asked = false; int near = 0, zero = 0; long hull = View.Ship(ship).Hull; float fell = -1;
        for (float t = _c.Clock; _c.Clock - t < 420 && View.Result == null && View.Ship(ship) is { } m;)
        {
            yield return 0; foreach (string line in _c.Corner) if (!all.Contains(line)) all += line + " / "; if (_c.RowSays(ship).EndsWith(", 0 s")) zero++; if (View.Ship(ship) is not { } now) break; hull = now.Hull; if (now.Shield > 0) { was = true; continue; }
            if (was) { was = false; near = Bombers(now); fell = _c.Clock; if (near >= 3 && !asked) { asked = true; for (int i = 0; i < 3; i++) yield return 0; string says = _c.Corner.FirstOrDefault(n => n.Contains("bombers near") || n.Contains(" bombers go for your ") /* the red line of a wave that comes in says more (order 200): then the other one is silent */); Check("the shield falls: the bombers that are near are news", says != null, $"{near} of them, {string.Join(" / ", _c.Corner)}"); foreach (int i in Shot("near")) yield return i; } }
            if (wings == null && now.HeldBy == null /* a beam that holds it is more important, and that line is full */ && View.Fighters.Any(f => f.Carrier == ship && f.State is Rules.FighterState.Flying)) { wings = _c.LineOf(ship); Check("chosen, its shield down: the list still tells of its squadrons", wings.Contains(" out") || wings.Contains(" at ") || wings.Contains("rearm") || wings.Contains("home"), wings); foreach (int i in Shot("list")) yield return i; }
        }
        for (int i = 0; i < 4; i++) { yield return 0; foreach (string line in _c.Corner) if (!all.Contains(line)) all += line + " / "; } foreach (int i in Shot("lost")) yield return i; bool dead = _c.Log.Deaths.Any(d => d.Ship == ship); GD.Print($"     {_c.Clock:0} s, {(dead ? "lost" : "alive")}, {(fell < 0 ? "shield never down" : $"shield last down at {fell:0} s, {near} bombers near")}: {all}");
        Check("the Mandate is lost, or this says nothing", dead, $"hull {hull / 1000}"); Check("lost to whom", all.Contains("Your Mandate: lost to "), all); Check("the bombers were news", all.Contains("bombers"), all); Check("never \"0 s\"", zero == 0, $"{zero} times"); if (wings == null) GD.Print("     its squadrons were never out while its shield was down: nothing said about the list");

        int Bombers(Rules.ShipView s) => View.Fighters.Count(f => f.Side != s.Side && f.Motion is { } m && View.Data[f.Class.Name].Fighter is { Torpedoes: > 0 } && SpaceLog.Place(m.Xmm, m.Ymm).DistanceTo(SpaceLog.Place(s.Motion.Xmm, s.Motion.Ymm)) < 5000);
        IEnumerable<int> Shot(string name) { if (Opt("shots", "") != "") foreach (int i in Keep(name)) yield return i; }
    }

    /// <summary>The Subpoena in No Way Out: with every F the list, the line under the clock and the button say the same, also while the battle stands; left to itself its field is dark until the Homeward could jump, and then it is up in time.</summary>
    IEnumerable<int> FieldTold()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "no-way-out", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (!_c.Paused) Hit(Key.Space); yield return 0; int ship = _c.Log.Ships.First(s => s.Class == "Subpoena").Id; foreach (int i in Choose(ship)) yield return i;
        Says("on", "Field on", "holds the Homeward here"); for (int k = 0; k < 2; k++) // once while it stands, once while it runs
        {
            foreach (var (name, row, task) in new[] { ("off", "Field off", "field is off"), ("by itself", null, "holds the Homeward here"), ("on", "Field on", "holds the Homeward here") }) { Hit(Key.F); for (int i = 0; i < (k == 0 ? 3 : 8); i++) yield return 0; Says(name, row ?? (View.Ship(ship).Field.Power > 0 ? "Field on" : null) /* it goes off with the next tick, not before */, task); }
            Hit(Key.Space); foreach (int i in Wait(1)) yield return i;
        }
        if (_c.Paused) Hit(Key.Space); Hit(Key.F); yield return 0; yield return 0; Hit(Key.F); foreach (int i in Wait(2)) yield return i; Check("left to itself it is dark", View.Ship(ship).Field.Power == 0, $"{View.Ship(ship).Field.Power}"); int ready = View.Scene.Task.Ready;
        while (View.Tick < ready && View.Ship(ship) != null && View.Result == null) yield return 0; if (View.Ship(ship) is { } s && View.Result == null) { Check("and up when the Homeward could jump", s.Field.Holds, $"{s.Field.Power} of 1000 at {View.Tick}"); Says("by itself, up", "Field on", "holds the Homeward here"); } else GD.Print("     the Subpoena was gone before the Homeward could jump: nothing said about that");

        void Says(string when, string row, string task) { string line = _c.LineOf(ship); Check("the list says what the field does", row == null ? !line.Contains("Field") : line.Contains(row), $"{when}: {line}"); Check("so does the line under the clock", _c.TaskSays.Contains(task), $"{when}: {_c.TaskSays}"); }
    }

    /// <summary>Both of ours leave under a Snare's field: the news says once what that means, and neither lies still while the Deep is shut. With own=Warrant foe=Snare nobody catches it, and the field lets it go.</summary>
    IEnumerable<int> HeldTold()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "held", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Decree+Writ")), Rules.SpaceFleet.Parse(Opt("foe", "Snare+Rake"))] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (!_c.Paused) Hit(Key.Space); yield return 0; foreach (var s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Retreat(s)); yield return 0; Hit(Key.Space);
        int told = 0, held = 0, still = 0, most = 0, tick = -1; bool stands = false, lets = false; var heads = new Dictionary<int, int>();
        for (float t = _c.Clock; _c.Clock - t < F("for", 240) && View.Result == null && Mine().Any();)
        {
            yield return 0; if (!lets && _c.Corner.FirstOrDefault(n => n.StartsWith("Nobody has caught them")) is { } free) { lets = true; GD.Print($"     {_c.Clock:0} s: {free}"); if (Opt("shots", "") != "") foreach (int i in Keep("lets")) yield return i; } bool says = _c.Corner.Any(n => n.StartsWith("The Deep is shut: your ")); if (says && !stands) { told++; GD.Print($"     {_c.Clock:0} s: {_c.Corner.First(n => n.StartsWith("The Deep is shut: your "))}"); if (Opt("shots", "") != "") foreach (int i in Keep("held")) yield return i; } stands = says;
            if (View.Tick == tick) continue; tick = View.Tick; var runs = View.Ships.Where(s => s.Side == 0 && s.JumpHeld == Rules.JumpHold.Field && s.HeldBy == null).ToArray(); if (runs.Length == 0) { still = 0; continue; }
            held++; still = runs.Any(s => s.Motion.Speed * 20 < Rules.Flight.TopSpeed(s.Class, s.Systems[(int)Rules.SpaceSystem.Engines]) && heads.GetValueOrDefault(s.Id) == s.Motion.H) ? still + 1 : 0; foreach (var s in runs) heads[s.Id] = s.Motion.H; /* one that turns on the spot is on its way */ most = Math.Max(most, still);
        }
        if (Opt("lets", "") != "") { Check("nobody has caught it: the field lets it go", lets, $"{_c.Clock:0} s"); for (int i = 0; i < 3; i++) yield return 0; Check("and it is gone", !Mine().Any(), string.Join(", ", Mine())); }
        Check("a field held them, or this says nothing", held > 300, $"{held} ticks"); Check("the news says it once", told == 1, $"{told} times"); Check("nobody lies still for twenty seconds", most < 200, $"longest {most} ticks of {held}");
    }

    /// <summary>Night Shift among its docks, everybody at the nearest enemy: whenever a stone lies between a ship and its target and its guns are silent the list soon says "No clear shot" or "Clear shot in 12 s", they are as good as silent as long as it does, and the seconds it names are about right.</summary>
    IEnumerable<int> ShotTold()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = Opt("setup", "night-shift"), Side = (int)F("side", 1), Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (!_c.Paused) Hit(Key.Space); yield return 0; Hit(Key.Space);
        var since = new Dictionary<int, (int Foe, float At)>(); var said = new Dictionary<int, (float At, float Until)>(); var off = new List<float>(); var told = new HashSet<(int Ship, int Foe, float At)>(); var clear = new Dictionary<(int Ship, int Foe), int>(); int says = 0, wrong = 0, missed = 0, tick = -1; float next = 0; bool kept = false; string worst = "";
        for (float t = _c.Clock; _c.Clock - t < F("for", 300) && View.Result == null;)
        {
            yield return 0; if (_c.Paused) Hit(Key.Space); if (_c.Clock > next) { next = _c.Clock + 5; foreach (int m in Mine().ToArray()) if (View.Ship(m) is { Order: not { Kind: Rules.SpaceOrderKind.Attack } } s) { if (View.Ships.Where(f => f.Side != View.Side).OrderBy(f => Far(s, f)).FirstOrDefault() is { } foe) _c.Host.Give(Rules.SpaceOrder.Attack(m, foe.Id)); else if (s.Order == null) _c.Host.Give(Rules.SpaceOrder.Move(m, (0, 2_000_000))); /* where the docks are */ } }
            if (View.Tick == tick) continue; tick = View.Tick; foreach (int m in Mine())
            {
                if (View.Ship(m) is not { Order: { Kind: Rules.SpaceOrderKind.Attack } o } s || View.Ship(o.Target) is not { } foe) { since.Remove(m); said.Remove(m); continue; }
                bool near = Far(s, foe) < s.Class.LongReachMm, open = View.Scene.Open(s.Motion.Xmm, s.Motion.Ymm, s.Class.OverStoneMm, foe.Motion.Xmm, foe.Motion.Ymm, foe.Class.OverStoneMm); string line = _c.Does(m); bool tells = line.StartsWith("No clear shot at the " + foe.Class.Name) || line.StartsWith($"Clear shot at the {foe.Class.Name} in "); if (near && open) clear[(m, foe.Id)] = clear.GetValueOrDefault((m, foe.Id)) + 1;
                if (near && !open) { if (!since.TryGetValue(m, out var from) || from.Foe != foe.Id) { since[m] = from = (foe.Id, _c.Clock); said.Remove(m); } if (_c.Clock - from.At > 7 && line.StartsWith("Attacking") && !_c.Log.Shots.Any(x => x.From == m && x.At == foe.Id && x.Fired > _c.Clock - 7)) { missed++; worst = $"{_c.Clock:0} s {s.Class.Name}: {line}"; } } else { if (near && said.TryGetValue(m, out var was)) off.Add(_c.Clock - was.Until); since.Remove(m); said.Remove(m); }
                if (!tells) continue; says++; if (near && open) { wrong++; worst = $"{_c.Clock:0} s {s.Class.Name}: {line}"; } told.Add((m, foe.Id, _c.Clock));
                if (!said.ContainsKey(m) && line.EndsWith(" s")) { float runs = float.Parse(line.Split(' ')[^2], System.Globalization.CultureInfo.InvariantCulture); said[m] = (_c.Clock, _c.Clock + runs); GD.Print($"     {_c.Clock:0} s, {s.Class.Name}: {line}"); if (!kept && runs > 15 && Opt("shots", "") != "") { kept = true; foreach (int i in Choose(m)) yield return i; foreach (int i in Keep("shot")) yield return i; } }
            }
        }
        var shots = _c.Log.Shots.Where(x => told.Any(w => w.Ship == x.From && w.Foe == x.At && Math.Abs(w.At - x.Fired) < 0.06f)).ToArray(); var pairs = told.Select(w => (w.Ship, w.Foe)).ToHashSet(); float shut = shots.Length * 600f / Math.Max(1, says), usual = (_c.Log.Shots.Count(x => pairs.Contains((x.From, x.At))) - shots.Length) * 600f / Math.Max(1, pairs.Sum(w => clear.GetValueOrDefault(w))); off.Sort(); GD.Print($"     said for {says / 10} s in all, {shots.Length} turns fired at the target meanwhile, that is {shut:0} a minute, and {usual:0} a minute by the same ships with a clear line; {off.Count} times the line came clear again, {string.Join(" ", off.Select(x => $"{x:0}"))} s later than it said first");
        Check("a stone lay between, or this says nothing", says > 30, $"{says} ticks"); Check("the list says so soon", missed == 0, $"{missed} ticks, {worst}"); Check("and never when the line is clear", wrong == 0, $"{wrong} ticks, {worst}"); Check("its guns are as good as silent then", shut * 3 <= usual, $"{shut:0} a minute, else {usual:0}"); Check("half of its seconds are right within ten", off.Count < 3 || Math.Abs(off[off.Count / 2]) <= 10, off.Count == 0 ? "" : $"{off[off.Count / 2]:0} s");

        long Far(Rules.ShipView a, Rules.ShipView b) => Rules.SpaceMath.Length(a.Motion.Xmm - b.Motion.Xmm, a.Motion.Ymm - b.Motion.Ymm);
    }

    /// <summary>The same from the other end: a Subpoena of ours holds a lone Wasp that wants to leave and that nobody catches. For the last 30 of the 90 seconds the list, the ship and once the news say when the field lets it go.</summary>
    IEnumerable<int> LetsTold()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "lets", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Subpoena")), Rules.SpaceFleet.Parse(Opt("foe", "Wasp"))] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (!_c.Paused) Hit(Key.Space); yield return 0; int ship = Mine().First(), foe = _c.Log.Ships.First(s => !Mine().Contains(s.Id)).Id; _c.Host.Give(Rules.SpaceOrder.Field(ship, Rules.FieldSwitch.On)); _c.Host.Give(Rules.SpaceOrder.Move(ship, (0, 0))); yield return 0; Hit(Key.Space);
        string all = "", list = "", at = "", clock = ""; int first = -1;
        for (float t = _c.Clock; _c.Clock - t < F("for", 600) && View.Result == null;)
        {
            yield return 0; foreach (string line in _c.Corner) if (!all.Contains(line)) { all += line + " / "; GD.Print($"     {_c.Clock:0} s: {line}"); }
            if (View.LetsGoAt < 0) continue; if (_c.LeaveWords(foe) is { } now) at = now; if (first < 0) { first = View.LetsGoAt - View.Tick; for (int i = 0; i < 3; i++) yield return 0; list = _c.LineOf(ship); clock = _c.KeepsWho; if (Opt("shots", "") != "") foreach (int i in Keep("hunter")) yield return i; }
        }
        GD.Print($"     list: {list}; ship: {(at == "" ? "never in sight" : at)}; clock: {clock.Replace("\n", " / ")}"); Check("it was let go, or this says nothing", first >= 0, $"{first} ticks before"); Check("the list says it", list.StartsWith("Field lets go in "), list); Check("so does the ship", at == "" || at.StartsWith("Your field lets it go in "), at);
        Check("and the line under the clock", clock.EndsWith(" s") && clock.Contains("\nHit it, or it goes in "), clock.Replace("\n", " / "));
        Check("and the news, once before and once when it is so", all.Contains("Nobody hits them: your field lets them go in ") && all.Contains("Your field lets them go: nobody has hit them for "), all);
    }
}
