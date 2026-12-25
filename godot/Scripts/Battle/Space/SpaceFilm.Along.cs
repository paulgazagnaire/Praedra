using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of the view that goes with a chase (order 114): --space-trial along [first=0 last=12] [dice=N] [hand=1: a hand on the view too] [real=1: the first of these chases as in the game, for somebody to play] [shots=DIR: a picture every fifteen seconds and one of the last moment of every ship that runs]
public partial class SpaceFilm
{
    /// <summary>The battles the chases come from: where they are fought, both fleets, whom the player leads, and whether he is the one who runs. The place he flees to is another one every time.</summary>
    static readonly (string Place, string Hand, string Collective, int Side, bool Runs)[] Flights =
    [
        ("shallows", "Decree+Writ", "Dodger+Dodger", 0, false), ("shallows", "Mandate+Mandate+Writ+Writ", "Rake+Grudge+Wasp+Wasp", 1, true), ("ice", "Mandate+Writ+Writ", "Rake+Wasp+Wasp+Wasp+Wasp", 0, false), ("belt", "Statute+Injunction+Writ", "Ark+Shiv+Wasp", 0, false),
        ("storm", "Mandate+Writ+Writ", "Rake+Wasp+Wasp", 1, true), ("rings", "Decree+Injunction+Writ", "Rake+Shiv+Dodger", 1, true), ("night", "Mandate+Statute+Injunction", "Ark+Rake+Shiv+Wasp+Wasp", 0, false), ("veil", "Statute+Statute+Injunction+Writ", "Ark+Shiv+Dodger+Dodger", 1, true),
        ("graveyard", "Writ+Writ+Injunction", "Rake+Rake+Grudge+Wasp", 1, false), ("yard", "Injunction+Writ", "Rake+Grudge+Shiv+Wasp", 0, true), ("moon", "Decree+Mandate+Writ+Writ", "Ark+Rake+Rake+Wasp+Wasp+Wasp", 0, false), ("charter", "Mandate+Writ+Writ+Injunction", "Rake+Shiv+Shiv+Wasp", 1, true),
    ];

    /// <summary>One key to begin, and then no hand on the view until the end. Never a second in which neither the hunted nor the hunter is in the picture; both in its middle 70 of 100, two seconds after it has changed from one to the other; whoever jumps is in it for the last six seconds and as it goes; it never jerks.</summary>
    IEnumerable<int> Alongs()
    {
        string root = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"), design = System.IO.Path.Combine(root, "design"); var data = Rules.SpaceData.Load(root); var grounds = Rules.SpaceGround.All(design).OrderBy(g => g.Id != "moon").ThenBy(g => g.Id, StringComparer.Ordinal).ToArray(); bool hands = Opt("hand", "") != "";
        for (int n = (int)F("first", 0); n < Math.Min((int)F("last", Flights.Length), Flights.Length); n++)
        {
            var (place, hand, collective, side, runs) = Flights[n]; var choice = new SpaceChoice { Place = place, Side = side, Fleets = [Rules.SpaceFleet.Parse(hand), Rules.SpaceFleet.Parse(collective)], Comes = SpaceChoice.Role.Defend }; string name = $"{n}: {hand} and {collective}, the {(side == 0 ? "Hand" : "Collective")} {(runs ? "runs" : "hunts")}";
            Rules.ISpaceCommander Me(bool chase) => !runs ? new Rules.SimpleEnemy(side) : chase ? new Rules.HuntedEnemy(side, new Rules.SimpleEnemy(side)) : new Rules.RaidEnemy(side);
            Rules.SpaceBattle Play(ulong seed) { var scene = choice.Scene(design, data, seed); var me = Me(false); var foe = choice.Enemy(scene, seed); var b = Rules.SpaceBattle.Create(scene, data, seed, false, true); while (b.Result == null) { b.Step(); foreach (int s in new[] { 0, 1 }) foreach (var o in (s == side ? me : foe).Think(b.View(s))) b.Submit(o); } return b; }
            ulong from0 = (ulong)F("dice", 1); var look = Task.Run(() => { for (ulong from = from0; from < from0 + 90; from += 3) { var all = Enumerable.Range(0, 3).AsParallel().AsOrdered().Select(i => Play(from + (ulong)i)).ToArray(); var one = all.FirstOrDefault(b => runs ? Rules.SpaceChase.Comes(b, 1 - side, choice.Grade) : Rules.SpaceChase.Can(b, side)); if (one != null) return one; } return null; }); while (!look.IsCompleted) yield return 0;
            if (look.Result is not { } first) { GD.Print($"     {name}: nobody got away in ninety battles"); continue; } var chase = Rules.SpaceChase.Start(first, runs ? 1 - side : side, grounds[n % grounds.Length], first.Seed);
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "along", Choice = choice, Chase = chase, Side = side, Seed = chase.Dice, ByHand = Real ? 0 : Dt, Led = !Real, Leader = Me(true) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; if (Real) { Draws(true); GD.Print($"     {name}, at {chase.Scene.Name}: yours"); while (true) yield return 0; } for (int i = 0; i < 20; i++) yield return 0; Hit(Key.Space); while (_c.Opening) yield return 0; foreach (int i in Wait(0.4f)) yield return i;
            Check("the view is the game's from the start", _c.GoesAlong && !_c.CanFollow, name); if (_c.Paused) Hit(Key.Space); yield return 0; if (hands) foreach (int i in Handed()) yield return i;
            // the whole chase
            bool Hunted(int ship) => _c.Log.Ships[ship].Hand == (chase.Hunter != 0); bool Within(Vector2 p, float share) => p.X >= Size.X * (1 - share) / 2 && p.X <= Size.X * (1 + share) / 2 && p.Y >= Size.Y * (1 - share) / 2 && p.Y <= Size.Y * (1 + share) / 2; var ships = Enumerable.Range(0, _c.Log.Ships.Length).ToArray(); var seen = ships.ToDictionary(i => i, _ => new List<(float At, bool In, bool Clear)>());
            float nobody = 0, longest = 0, apart = 0, all1 = 0, middle = 0, was = _c.Clock, stops = 0, fastest = 0, jerk = 0, changed = -9, wide = 0, nextShot = was + 5; var before = (_c.Eye.Look, _c.Eye.Across); Vector3 speed = default; int runner = _c.Pair.Runner; var told = new HashSet<int>(); string worst = "";
            while (View.Result == null && _c.Clock < 420)
            {
                yield return 0; if (_c.Paused) { if ((stops += Dt) > 1) { stops = 0; Hit(Key.Space); } before = (_c.Eye.Look, _c.Eye.Across); speed = default; continue; } float dt = _c.Clock - was; was = _c.Clock; if (dt <= 0 || View.Result != null) continue; all1 += dt;
                foreach (int i in ships) if (_c.ToSee(i)) { var p = Spot(i); seen[i].Add((_c.Clock, new Rect2(Vector2.Zero, Size).HasPoint(p), !_c.Covered(p))); }
                bool any = ships.Any(i => _c.ToSee(i) && seen[i].Count > 0 && seen[i][^1].At == _c.Clock && seen[i][^1].In); nobody = any ? 0 : nobody + dt; longest = Math.Max(longest, nobody); if (_c.Pair.Runner != runner) { runner = _c.Pair.Runner; changed = _c.Clock; }
                if (_c.Pair is { Runner: >= 0, Hunter: >= 0 } pair && View.Ship(pair.Runner) != null && View.Ship(pair.Hunter) != null && _c.Clock - changed > 2 && all1 > 2) { apart += dt; if (Within(Spot(pair.Runner), 0.7f) && Within(Spot(pair.Hunter), 0.7f)) middle += dt; else worst = $"at {_c.Clock:0.0} s {_c.Log.Ships[pair.Runner].Class} at {Spot(pair.Runner)}, {_c.Log.Ships[pair.Hunter].Class} at {Spot(pair.Hunter)}, {_c.Eye.Across:0} m wide"; }
                // how the picture moves: pictures a second, and how much that changes from one picture to the next
                var now = new Vector3((_c.Eye.Look.X - before.Look.X) / _c.Eye.Across, MathF.Log(_c.Eye.Across / before.Across), (_c.Eye.Look.Z - before.Look.Z) / _c.Eye.Across) / dt; if (all1 > 3 * dt) { fastest = Math.Max(fastest, now.Length()); jerk = Math.Max(jerk, (now - speed).Length()); } speed = now; before = (_c.Eye.Look, _c.Eye.Across); wide = Math.Max(wide, _c.Eye.Across);
                if (Opt("shots", "") != "" && _c.Clock > nextShot) { nextShot += 15; foreach (int i in Keep($"along-{n}-{_c.Clock:000}")) yield return i; }
                foreach (int i in ships.Where(Hunted)) if (_c.LeaveSeconds(i) < 1 && told.Add(i) && Opt("shots", "") != "") foreach (int k in Keep($"along-{n}-{_c.Clock:000}-{_c.Log.Ships[i].Class}-jumps")) yield return k;
            }
            // whoever is gone: was it in the picture?
            int gone = 0, seenGone = 0; var jumps = new List<(int Ship, float At, float Share, Vector3 Where)>(); float lastAt = -1; int lastOne = -1; foreach (int i in ships.Where(Hunted))
            {
                bool died = _c.Log.Deaths.Any(d => d.Ship == i); float at = died ? _c.Log.Deaths.First(d => d.Ship == i).At : _c.Log.Jumps.TryGetValue(i, out float j) ? j : _c.Log.Lefts.Where(l => l.Ship == i).Select(l => l.At).FirstOrDefault(-1); if (at < 0 || seen[i].Count == 0) continue; gone++; if (at > lastAt) (lastAt, lastOne) = (at, i); var end = seen[i].Where(s => s.At > at - 6 && s.At <= at + 0.05f).ToArray(); float share = end.Length == 0 ? 0 : end.Count(s => s.In) / (float)end.Length; bool there = end.Length > 0 && end[^1].In; if (there) seenGone++;
                if (!died) jumps.Add((i, at, share, _c.Scene.Ships[i].Flight.Place(at))); GD.Print($"     {_c.Log.Ships[i].Class} {i} {(died ? "dies" : "jumps")} at {at:0.0} s, its last six seconds {share * 100:0} of 100 in the picture{(there ? "" : ", NOT at the end")}, {end.Count(s => !s.Clear)} of {end.Length} pictures under something written");
            }
            if (lastOne >= 0 && !_c.Log.Deaths.Any(d => d.Ship == lastOne) && jumps.Count(j => j.At > lastAt - 3) == 1) { var where = _c.Scene.Ships[lastOne].Flight.Place(lastAt); foreach (int i in Wait(1.2f)) yield return i; var p = _c.Scene.Cam.UnprojectPosition(where); Check("the last one is seen to go, to the end of its ring of light", new Rect2(Vector2.Zero, Size).HasPoint(p), $"{name}: {p}, last {_c.LastShip}"); }
            // two that jump in the same moment at two ends of the field do not fit into one picture: then it is one of them
            foreach (var j in jumps) Check("whoever jumps is in the picture for its last six seconds", j.Share > 0.999f || jumps.Any(o => o.Share > 0.999f && Math.Abs(o.At - j.At) < 3 && o.Where.DistanceTo(j.Where) > 9000), $"{name}: {_c.Log.Ships[j.Ship].Class} {j.Ship} jumps at {j.At:0.0} s, {j.Share * 100:0} of 100; the others {string.Join(", ", jumps.Where(o => o.Ship != j.Ship).Select(o => $"{o.Ship} at {o.At:0.0} s, {o.Share * 100:0} of 100, {o.Where.DistanceTo(j.Where):0} m away"))}");
            if (lastOne >= 0) { var end = seen[lastOne].Where(s => s.At > lastAt - 6 && s.At <= lastAt + 0.05f).ToArray(); Check("the one that goes last is in the picture for its last six seconds", end.Length > 0 && end.All(s => s.In) || jumps.Any(j => j.At > lastAt - 0.5f && j.Share > 0.999f), $"{name}: {_c.Log.Ships[lastOne].Class} at {lastAt:0.0} s, {end.Count(s => s.In)} of {end.Length} pictures"); }
            Check("never a second without anybody", longest < 1, $"{name}: {longest:0.0} s"); Check("both in the middle 70 of 100", middle > apart * 0.97f, $"{name}: {middle / Math.Max(0.1f, apart) * 100:0} of 100 of the time, the last time not {worst}"); Check("softly", fastest < 1.5f && jerk < 0.2f, $"{name}: {fastest:0.00} pictures a second, {jerk:0.000} from one picture to the next");
            GD.Print($"     {name}, at {chase.Scene.Name}, dice {first.Seed}: {all1:0} s, {View.Result?.Reason}, {seenGone} of {gone} seen to go, both in the middle {middle / Math.Max(0.1f, apart) * 100:0} of 100, {wide:0} m at the widest, {fastest:0.00} pictures a second, {jerk:0.000} at a time");
        }
    }

    /// <summary>A slide with two fingers takes the view and it stays where it was put; F gives it back, and so does a click on the word, which is there only as long as it is needed.</summary>
    IEnumerable<int> Handed()
    {
        foreach (int i in Wait(2)) yield return i; foreach (bool click in new[] { false, true })
        {
            foreach (int i in Go(() => Size * new Vector2(0.55f, 0.5f), 0.2f)) yield return i; Check("no word while it goes along", _c.ButtonAt("follow").X < 0, $"{_c.ButtonAt("follow")}"); foreach (int i in Pan(new Vector2(12, 5), 0.4f)) yield return i; foreach (int i in Wait(0.5f)) yield return i; Check("a slide takes it", !_c.GoesAlong && _c.CanFollow, ""); if (!_c.CanFollow) yield break;
            var stood = (_c.Eye.Look, _c.Eye.Across); foreach (int i in Wait(5)) yield return i; Check("it stays where the hand has put it", _c.Eye.Look.DistanceTo(stood.Look) < 5 && Math.Abs(_c.Eye.Across - stood.Across) < 5, $"{_c.Eye.Look.DistanceTo(stood.Look):0} m"); Check("the word stands under the clock", _c.ButtonAt("follow") is { X: > 0, Y: < 140 }, $"{_c.ButtonAt("follow")}"); if (Opt("shots", "") != "") foreach (int i in Keep($"follow-{(click ? "click" : "key")}")) yield return i;
            if (click) { foreach (int i in Press("follow")) yield return i; } else Hit(Key.F); foreach (int i in Wait(2.2f)) yield return i; Check(click ? "a click on it gives it back" : "F gives it back", _c.GoesAlong, ""); var (r, h) = _c.Pair; Check("and it is there in two seconds", r >= 0 && h >= 0 && new Rect2(Vector2.Zero, Size).HasPoint(Spot(r)) && new Rect2(Vector2.Zero, Size).HasPoint(Spot(h)), $"{Spot(Math.Max(0, r))} {Spot(Math.Max(0, h))}");
        }
    }
}
