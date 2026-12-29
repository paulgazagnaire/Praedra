using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of how squadrons come home (board order 186): --space-trial home [own="Edict(Sickle*4)+Writ|Mandate(Sickle*3)+Writ" side=1 size=65 rounds=6 lead=0.05 resend=1 foe=... | whose=foe own=... foe="Barricade(Fang*3 Ox*3)" [stay=70]]
public partial class SpaceFilm
{
    /// <summary>
    /// A carrier with an enemy near it that can fire at squadrons: its squadrons are called home. They come in from the side that lies away from that enemy, are drawn flying through no engine flame, and land. rule: m7-space-battle §14.3 (Recall)
    /// </summary>
    IEnumerable<int> ComesHome()
    {
        SpaceShipSize.ForFilm((int)F("size", SpaceShipSize.Locked)); if (Opt("whose", "") == "foe") { foreach (int i in FoeHome()) yield return i; yield break; }
        foreach (string own in Opt("own", "Decree(Sickle*2)+Writ|Mandate(Sickle*3 Thresher*3)+Writ").Split('|'))
        {
            var ours = Rules.SpaceFleet.Parse(own); var theirs = Rules.SpaceFleet.Parse(Opt("foe", F("side", 0) > 0 ? "Mandate+Writ" : "Rake+Wasp*2")); bool other = F("side", 0) > 0;
            RemoveChild(_c); _c.QueueFree();
            AddChild(_c = new SpaceCommand { Setup = "home", Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, RunsAhead = F("lead", 0.05f), Against = new Nobody(), Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Side = other ? 1 : 0, Place = Opt("place", "shallows"), Fleets = other ? [theirs, ours] : [ours, theirs] } }); MoveChild(_c, 0);
            while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; var eye = new Landings(_c.Scene);
            int big = _c.Log.Ships.Where(s => s.Hand).OrderByDescending(s => s.Length).First().Id, near = -1; string name = _c.Log.Ships[big].Class; int[] Out() => [.. View.Fighters.Where(f => f.Side == View.Side && f.Motion != null).Select(f => f.Id)];
            // to 4.5 km from the nearest enemy, its bow on it, and everybody out
            foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (s == big ? 0 : 1_200_000, 0))); _c.Host.Give(Rules.SpaceOrder.Launch(big));
            float Far() { var s = View.Ship(big); if (s == null || View.Ships.All(e => e.Side == View.Side)) return 99; var e = View.Ships.Where(e => e.Side != View.Side).MinBy(e => Km(e.Motion, s.Motion)); near = e.Id; return Km(e.Motion, s.Motion); }
            if (_c.Paused) Hit(Key.Space); float wish = F("km", 4.5f); bool sent = false; while (Far() > wish && _c.Clock < 200 && View.Result == null) { if (_c.Paused) Hit(Key.Space); if (!sent && near >= 0) { sent = true; var e = View.Ship(near).Motion; _c.Host.Give(Rules.SpaceOrder.Move(big, (e.Xmm, e.Ymm))); } yield return 0; }
            if (near < 0 || Far() > wish + 1) { Check($"{name}: an enemy is near", false, $"{Far():0.0} km after {_c.Clock:0} s"); continue; }
            // it flies on past the enemy, so that its engines burn
            var foe = View.Ship(near).Motion; var at = View.Ship(big).Motion; var past = new Vector2(foe.Xmm - at.Xmm, foe.Ymm - at.Ymm).Normalized().Rotated(Mathf.DegToRad(F("turn", 60))) * 9e6f; _c.Host.Give(Rules.SpaceOrder.Move(big, (at.Xmm + (long)past.X, at.Ymm + (long)past.Y))); foreach (int i in Wait(F("wait", 6))) yield return i; if (View.Ship(near) is { } there) foe = there.Motion;
            // again and again (rounds): the first time with the enemy ahead, later wherever they fly by then, for how they vanish into their ship
            for (int round = 0; round < (int)F("rounds", 1) && View.Ship(big) != null && View.Result == null; round++)
            {
            if (round > 0) { _c.Host.Give(Rules.SpaceOrder.Launch(big)); for (float until = _c.Clock + F("wait", 6) + round; _c.Clock < until;) { if (_c.Paused) Hit(Key.Space); yield return 0; eye.Look(_c.Clock); } }
            int[] flew = Out(); if (round > 0 && flew.Length == 0) continue; // they take torpedoes aboard
                Check($"{name}: its squadrons are out", flew.Length > 0, $"{flew.Length}"); _c.Host.Give(Rules.SpaceOrder.Recall(big)); var ship = _c.Scene.Ships[big]; var k = ship.Kind; float len = System.Math.Min(0.6f * k.Length, 500) / 0.93f; float called = _c.Clock, late = F("late", 60); int n = 0; var burnt = new List<string>(); var sides = new List<string>(); var seen = new HashSet<int>(); float shot = 0; var again = new HashSet<int>();
            for (float until = called + late; _c.Clock < until && (Out().Length > 0 && View.Result == null || eye.Busy) && View.Ship(big) != null;)
            {
                if (_c.Paused) Hit(Key.Space); Over(ship.Flight.Place(_c.Clock), F("across", 8500), 0); yield return 0; float t = _c.Clock; var pose = ship.Flight.Pose(t); var back = pose.AffineInverse();
                eye.Look(t); if (F("resend", 0) > 0) foreach (var f in View.Fighters.Where(f => f.Side == View.Side && f.State == Rules.FighterState.Docking && again.Add(f.Id))) _c.Host.Give(Rules.SpaceOrder.Move(f.Id, (View.Ship(big).Motion.Xmm + 3_000_000, View.Ship(big).Motion.Ymm))); // sent out again while it lands
                foreach (int f in Out())
                {
                    if (_c.Scene.Squadron(f) is not { } q || !q.Flies(t)) continue; var p = back * q.Way(t); // the ship's own axes: +Z is astern
                    if (round == 0 && ship.Flight.Fire(t).Flame > 0.05f) for (int e = 0; e < k.Engines.Length; e++) if (Mathf.Abs(p.X - k.Engines[e].X) < k.Wide[e] * SpaceLook.Unit * 1.6f + 40 && p.Z > k.Length / 2 && p.Z < k.Length / 2 + len) { burnt.Add($"{View.Fighters.First(x => x.Id == f).Class.Name} {f} at {t - called:0.0} s: {p.X:0} beside, {p.Z - k.Length / 2:0} m behind the stern"); break; }
                    if (View.Fighters.First(x => x.Id == f).State == Rules.FighterState.Docking && seen.Add(f) && round == 0) // later it has flown past the enemy, and with nobody near they come in over the bow
                    {
                        var mine = View.Ship(big).Motion; var guns = View.Ships.Where(e => e.Side != View.Side && e.Class.CiwsReachMm > 0 && Km(e.Motion, mine) - (e.Class.LengthMm + View.Ship(big).Class.LengthMm) / 2e6f - e.Class.CiwsReachMm / 1e6f < 3).OrderBy(e => Km(e.Motion, mine) - e.Class.CiwsReachMm / 1e6f).FirstOrDefault(); if (guns == null) continue; foe = guns.Motion; // only a ship that can shoot them decides the side (WayIn), and where it is now
                        float to = Mathf.RadToDeg(Mathf.Abs(new Vector2(foe.Xmm - mine.Xmm, foe.Ymm - mine.Ymm).AngleTo(new Vector2(Now(f).Xmm - mine.Xmm, Now(f).Ymm - mine.Ymm)))); sides.Add($"{to:0}"); Check($"{name}: it comes in on the side away from the enemy", to > 90, $"{to:0} degrees from the enemy");
                    }
                }
                if (round == 0 && seen.Count > 0 && t >= shot && n < 12) { shot = t + F("every", 0.8f); n++; if (Opt("shots", "") != "") foreach (int i in Keep($"home-{name.ToLowerInvariant().Replace(' ', '-')}-{n:00}")) yield return i; }
            }
            eye.Home += flew.Count(i => View.Fighters.Any(f => f.Id == i && f.Motion == null)); // aboard, for the rules
            if (again.Count == 0 && View.Result == null) Check($"{name}: all of them are home", Out().Length == 0, $"{Out().Length} still out after {_c.Clock - called:0} s: {string.Join("; ", View.Fighters.Where(f => f.Side == View.Side && f.Motion != null).Select(f => $"{f.Class.Name} {f.Id} {f.State}, told {f.Order?.Kind}, {Km(f.Motion.Value, View.Ship(big)?.Motion ?? default):0.0} km"))}"); if (again.Count == 0) Check($"{name}: none flies through the engine flames", burnt.Count == 0, $"{burnt.Count} pictures: {string.Join("; ", burnt.Take(4))}"); GD.Print($"{name}: {flew.Length} squadrons home in {_c.Clock - called:0.0} s, from {string.Join(", ", sides)} degrees off the enemy");
            }
            eye.Told(name, Check);
        }
        Rules.Motion Now(int f) => View.Fighters.First(x => x.Id == f).Motion ?? default;
        static float Km(Rules.Motion a, Rules.Motion b) => new Vector2(a.Xmm / 1e6f - b.Xmm / 1e6f, a.Ymm / 1e6f - b.Ymm / 1e6f).Length();
    }

    /// <summary>
    /// Looks at every squadron in every picture, whoever flies it: whoever vanishes and was not shot down is drawn at the plates of a ship in the last picture, and small; nobody jumps when the picture hears that it is in; none snaps round; none is there twice.
    /// The distance is measured from where it was drawn to the hull as the model has it, seen from above, not to a box round it: an Edict has a dock 216 metres wide. rule: m7-space-battle §14.3 (Recall)
    /// </summary>
    sealed class Landings(SpaceScene scene)
    {
        readonly record struct Was(float T, Vector3 At, Vector3 Nose, bool Lands, float Under); readonly Dictionary<SpaceSquadron, Was> _was = new(); readonly HashSet<(int, float)> _pairs = new(); readonly List<string> _open = new(), _jumps = new(), _snaps = new(), _twice = new(), _through = new(); readonly List<float> _off = new(); float _jump, _snap, _fast; int _lost;
        /// <summary>One of them is on its last metres still.</summary>
        public bool Busy { get; private set; }
        /// <summary>So many came home, as the battle says.</summary>
        public int Home;

        public void Look(float t)
        {
            Busy = false; foreach (var q in scene.Wing.All)
            {
                bool flies = q.Flies(t), seen = _was.TryGetValue(q, out var was); if (!flies && !seen) continue; bool lands = float.IsFinite(q.Home); string who = $"{q.Kind.Name} {q.Id} at {t:0.0} s";
                if (seen && t <= was.T) continue;
                if (!flies)
                {
                    _was.Remove(q); if (t >= q.Dead) continue; if (!lands && !q.You) { _lost++; continue; } // shot down; or an enemy that nobody sees any more
                    float off = scene.Ships.Where(s => s.You == q.You && s.Flight.There(t)).Select(s => Hull(s, was.At, was.T)).DefaultIfEmpty(999).Min(); _off.Add(off); if (off > 30 || q.Size(was.T) > 0.6f) _open.Add($"{who}: {off:0} m from the hull, {q.Size(was.T):0.00} of its size"); continue;
                }
                var at = q.Way(t); var nose = q.Nose(t); if (lands) Busy = true;
                if (seen && lands)
                {
                    float jump = q.Way(was.T).DistanceTo(was.At), snap = Mathf.RadToDeg(nose.AngleTo(was.Nose)), fast = at.DistanceTo(was.At) / (t - was.T); _snap = Mathf.Max(_snap, snap); _fast = Mathf.Max(_fast, fast); if (!was.Lands) _jump = Mathf.Max(_jump, jump); // what was drawn then, and what is said of that moment now
                    if (jump > 3 || fast > 750) _jumps.Add($"{who}: {jump:0} m, {fast:0} m/s, {q.Home - t:0.0} s before it is in"); if (snap > 25) _snaps.Add($"{who}: {snap:0} degrees");
                }
                else if (seen && q.Way(was.T).DistanceTo(was.At) is > 30 and var off) _jumps.Add($"{who}: {off:0} m, out there still"); // a guess of the next tenth of a second is never quite right: up to 19 m
                // under the plates of the ship that takes it in: whoever goes in there does not come out again
                float under = 0; if (lands && q.Size(t) > 0.4f && scene.Ships.Where(s => s.You == q.You && s.Flight.There(t)).OrderBy(s => s.Flight.Place(t).DistanceTo(at)).FirstOrDefault() is { } into) { var on = into.Flight.Pose(t).AffineInverse() * at; under = into.Kind.Above(on.X, on.Z).Y is not 0 and var top && top > on.Y + 5 ? was.Under + (seen ? t - was.T : 0) + 1e-4f : 0; if (under == 0 && was.Under > 0.09f) _through.Add($"{who}: {was.Under:0.0} s inside the hull and out again"); }
                _was[q] = new(t, at, nose, lands, under);
            }
            foreach (var g in scene.Wing.All.Where(q => q.Flies(t)).GroupBy(q => q.Id).Where(g => g.Count() > 1)) if (_pairs.Add((g.Key, g.Max(q => q.Since)))) _twice.Add($"{g.Key} at {t:0.0} s, {g.First().Way(t).DistanceTo(g.Last().Way(t)):0} m apart");
        }

        /// <summary>Metres from a place in the field to the nearest plate of this ship, seen from above.</summary>
        static float Hull(SpaceShip s, Vector3 p, float t)
        {
            var q = s.Flight.Pose(t).AffineInverse() * p; for (float r = 0; r < 900; r += r < 60 ? 4 : 15) for (int i = 0, n = r == 0 ? 1 : 24; i < n; i++) if (s.Kind.Above(q.X + r * Mathf.Sin(i * Mathf.Tau / n), q.Z + r * Mathf.Cos(i * Mathf.Tau / n)).Y != 0) return r * s.Flight.Scale;
            return 900;
        }

        public void Told(string name, System.Action<string, bool, string> check)
        {
            string Few(List<string> l) => $"{l.Count}: {string.Join("; ", l.Take(5))}"; GD.Print($"{name}: {_off.Count} vanished, metres from the plates: {string.Join(", ", _off.Select(o => $"{o:0}"))}; {_lost} of the enemy lost from sight elsewhere; the greatest jump {_jump:0.0} m, turn between two pictures {_snap:0} degrees, speed {_fast:0} m/s");
            check($"{name}: each one is at the plates of its ship and small when it vanishes", _off.Count >= System.Math.Max(1, Home) && _open.Count == 0, $"{_off.Count} seen to land, {Home} are home; {Few(_open)}"); check($"{name}: none flies through its ship", _through.Count == 0, Few(_through)); check($"{name}: none jumps when it is in", _jumps.Count == 0, Few(_jumps)); check($"{name}: none snaps round", _snaps.Count == 0, Few(_snaps)); check($"{name}: none is there twice", _twice.Count == 0, Few(_twice));
        }
    }

    /// <summary>The same for the enemy's squadrons (whose=foe): nobody tells the player that they land, the picture has to see it, and none of them may be drawn inside its own ship. rule: m7-space-battle §14.3 (Recall)</summary>
    IEnumerable<int> FoeHome()
    {
        var led = new Caller(); RemoveChild(_c); _c.QueueFree();
        AddChild(_c = new SpaceCommand { Setup = "home", Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, RunsAhead = F("lead", 0.05f), Against = F("stay", 0) > 0 ? new Rules.ComputerAdmiral(1, Rules.AdmiralGrade.Normal, 501) : led, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Decree+Writ")), Rules.SpaceFleet.Parse(Opt("foe", "Barricade(Fang*3 Ox*3)"))] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        int big = _c.Log.Ships.Where(s => !s.Hand).OrderByDescending(s => s.Length).First().Id, me = Mine().First();
        foreach (int s in Mine().ToArray()) { _c.Host.Give(Rules.SpaceOrder.Behave(s, Rules.SpaceBehaviour.Passive)); _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 0))); }
        bool sent = false; int seen = 0; while (seen < 25 && _c.Clock < 200 && View.Result == null) { if (_c.Paused) Hit(Key.Space); if (View.Ship(big) is { } e) { if (!sent) { sent = true; foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (e.Motion.Xmm, e.Motion.Ymm))); } if (View.Fighters.Any(f => f.Side != View.Side && f.Motion != null) && Far(e.Motion) < F("km", 4)) seen++; } yield return 0; }
        if (F("stay", 0) > 0)
        {
            // nobody calls them home but their own admiral: is an enemy squadron that is not on its last stretch ever drawn away from where it is? The drawn place against the place of the rules, picture for picture
            float until = _c.Clock + F("stay", 60), worst = 0; int jumps = 0, off = 0, of = 0; var last = new Dictionary<int, Vector3>(); var seenAt = new Dictionary<int, float>(); int shots = 0, landing = 0; var docks = new Dictionary<int, float>(); var big2 = _c.Scene.Ships[big];
            while (_c.Clock < until && View.Ship(big) != null)
            {
                if (_c.Paused) Hit(Key.Space); Over(big2.Flight.Place(_c.Clock), F("across", 8500), 0); yield return 0; float t = _c.Clock; bool shows = false;
                foreach (var u in _c.Log.Units.Select((u, i) => (u, i)).Where(x => x.i >= _c.Log.Ships.Length && !x.u.Hand))
                {
                    if (_c.Scene.Squadron(u.i) is not { } q || !q.Flies(t)) { last.Remove(u.i); continue; } var at = q.Way(t); var real = _c.Scene.Flights[u.i].Place(t); float away = new Vector2(at.X - real.X, at.Z - real.Z).Length(); if (View.Fighters.Any(f => f.Id == u.i && f.Docks)) docks[u.i] = t; bool lands = docks.TryGetValue(u.i, out float when) && t - when < 2; if (lands) landing++; else { of++; if (away > 40 && t - q.Since > 3) { off++; shows = true; GD.Print($"squadron {u.i} at {t:0.0} s: drawn {away:0} m from where it is"); } if (t - q.Since > 3) worst = Mathf.Max(worst, away); }
                    if (last.TryGetValue(u.i, out var was) && at.DistanceTo(was) > u.u.TopSpeed * Dt * 1.5f + 25) { jumps++; GD.Print($"squadron {u.i} jumps {at.DistanceTo(was):0} m at {t:0.0} s, drawn {away:0} m from where it is, {t - q.Since:0.0} s after it came out"); } last[u.i] = at;
                }
                if (shows && shots < 6 && Opt("shots", "") != "") { shots++; foreach (int i in Keep($"stay-{shots:00}")) yield return i; }
            }
            Check("no enemy squadron is drawn away from its place unless it lands", of > 0 && off == 0, $"{off} of {of} pictures, at most {worst:0} m; {landing} more on the last stretch, {jumps} jumps"); yield break;
        }
        led.Home = true; float called = _c.Clock, shot = 0; int n = 0; GD.Print($"called home at {called:0}, seen {seen}, the battle {(View.Result == null ? "goes on" : $"is over: {View.Result}")}"); var deep = new Dictionary<int, float>();
        var ship = _c.Scene.Ships[big]; var k = ship.Kind; float half = View.Ship(big)?.Class.WidthMm / 2000f ?? 100; var eye = new Landings(_c.Scene);
        while (_c.Clock < called + 45 && View.Ship(big) != null)
        {
            if (_c.Paused) Hit(Key.Space); Over(ship.Flight.Place(_c.Clock), F("across", 3500), 0); yield return 0; float t = _c.Clock; eye.Look(t); var back = ship.Flight.Pose(t).AffineInverse(); bool near = false;
            foreach (var u in _c.Log.Units.Select((u, i) => (u, i)).Where(x => x.i >= _c.Log.Ships.Length && !x.u.Hand))
            {
                if (_c.Scene.Squadron(u.i) is not { } q || !q.Flies(t)) continue; var p = back * q.Way(t); if (Mathf.Abs(p.X) < half + 500 && Mathf.Abs(p.Z) < k.Length / 2 + 200) near = true;
                if (Mathf.Abs(p.X) < half * 0.9f && Mathf.Abs(p.Z) < k.Length / 2 * 0.9f && k.Above(p.X, p.Z).Y - p.Y is > 5 and var under) { deep[u.i] = Mathf.Max(deep.GetValueOrDefault(u.i), under); GD.Print($"squadron {u.i} at {t - called:0.0} s: {p.X:0} from the middle, {p.Z:0} along, {under:0} m under the deck, half the width is {half:0}"); }
            }
            if (near && t >= shot && n < 24) { shot = t + F("every", 0.2f); n++; if (Opt("shots", "") != "") foreach (int i in Keep($"foe-{n:00}")) yield return i; }
        }
        Check("enemy squadrons were in sight when they were called home", seen > 0, $"{seen}"); Check("no enemy squadron flies into the hull", deep.Count == 0, $"{deep.Count}: {string.Join(", ", deep.Select(d => $"{d.Key} {d.Value:0} m"))}");
        eye.Told("the enemy", Check);
        float Far(Rules.Motion e) => View.Ships.Where(s => s.Side == View.Side).Select(s => new Vector2(s.Motion.Xmm / 1e6f - e.Xmm / 1e6f, s.Motion.Ymm / 1e6f - e.Ymm / 1e6f).Length()).DefaultIfEmpty(99).Min();
    }
    /// <summary>The enemy here: passive, sends its squadrons out, and calls them home when the check says so.</summary>
    sealed class Caller : Rules.ISpaceCommander
    {
        public bool Home; int _step;
        public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v)
        {
            var l = v.Ships.Where(s => s.Side == 1 && s.Behaviour != Rules.SpaceBehaviour.Passive).Select(s => Rules.SpaceOrder.Behave(s.Id, Rules.SpaceBehaviour.Passive)).ToList();
            if (_step == 0 && v.Tick > 5) { _step = 1; foreach (var s in v.Ships.Where(s => s.Side == 1)) { l.Add(Rules.SpaceOrder.Launch(s.Id)); l.Add(Rules.SpaceOrder.Move(s.Id, (0, 0))); } } // both sides to the middle: they have to see one another
            if (_step == 1 && Home) { _step = 2; foreach (var s in v.Ships.Where(s => s.Side == 1)) l.Add(Rules.SpaceOrder.Recall(s.Id)); }
            return l;
        }
    }
}
