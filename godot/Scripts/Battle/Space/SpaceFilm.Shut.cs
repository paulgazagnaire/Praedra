using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of a carrier whose squadrons cannot come out (order 132): --space-trial shut setup=burn-the-books, setup=thunderheads free=1 (everybody comes out)
public partial class SpaceFilm
{
    string ShutSays(int c) => $"Its {(View.Fighters.Count(f => f.Carrier == c) == 1 ? "squadron" : "squadrons")} cannot get out. Turn it";
    /// <summary>
    /// All squadrons are sent out. A carrier that stands with something before its bow says so after 3 seconds in which none came out, the button keeps its mark, and one whose squadrons come out never says it.
    /// Turned by hand to a free side it says so no more, and the mark goes with the last one that comes out.
    /// </summary>
    IEnumerable<int> ShutsIn()
    {
        while (!_c.Raised || _c.Opening) { if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; } if (F("free", 0) == 0) foreach (int i in Boxed()) yield return i; if (!_c.Paused) Hit(Key.Space); yield return 0;
        _ctrl = true; Hit(Key.A); _ctrl = false; yield return 0; Check("all are chosen", _c.Chosen.Count == Mine().Count(), $"{_c.Chosen.Count}"); Hit(Key.L); yield return 0; yield return 0; Hit(Key.Space);
        var last = new Dictionary<int, (int In, float At)>(); var carriers = Mine().Where(c => In(c) > 0).ToArray(); var said = new HashSet<int>(); foreach (int c in carriers) last[c] = (In(c), _c.Clock);
        for (float until = _c.Clock + 14; _c.Clock < until;)
        {
            yield return 0; int all = carriers.Sum(In); foreach (int c in carriers)
            {
                if (In(c) != last[c].In) last[c] = (In(c), _c.Clock); float stands = In(c) == 0 ? 0 : _c.Clock - last[c].At; bool says = _c.RowSays(c) == ShutSays(c); if (says) said.Add(c); if (Math.Abs(stands - 3) < 0.25f) continue;
                Check(stands > 3 ? "shut in for 3 seconds, the list says so" : "nobody else says it", says == stands > 3, $"{_c.Clock:0.0} s, {_c.Log.Ships[c].Class}: {In(c)} aboard for {stands:0.0} s, \"{_c.RowSays(c)}\"");
            }
            if (Math.Abs(_c.Clock * 10 % 5) < 1) Check(all > 0 ? "the button keeps its mark until they are out" : "and loses it then", _c.WingsWork >= 0 == all > 0, $"{all} aboard, {_c.WingsWork:0.00}");
        }
        GD.Print($"     {_c.Setup}: {string.Join(", ", carriers.Select(c => $"{_c.Log.Ships[c].Class} {In(c)} of {View.Fighters.Count(f => f.Carrier == c)} shut in"))}"); if (Opt("shots", "") != "") foreach (int i in Keep("shut")) yield return i;
        bool free = F("free", 0) > 0; Check(free ? "nobody is shut in here" : "somebody is shut in here", said.Count > 0 != free, $"{said.Count}: choose another battle"); foreach (int own in said.Where(c => In(c) > 0).ToArray())
        {
            Hit(Key.Space); foreach (int i in Choose(own)) yield return i; foreach (int i in Go(() => _c.ButtonAt("Come home"), 0.2f)) yield return i; foreach (int i in Wait(0.4f)) yield return i; if (!View.Fighters.Any(f => f.Carrier == own && f.State != Rules.FighterState.Aboard)) Check("the button says why", _c.Helps.Contains("shut"), _c.Helps);
            // to the freest side there is, as far as its squadrons need
            var m = View.Ship(own).Motion; var at = SpaceLog.Place(m.Xmm, m.Ymm); var way = Enumerable.Range(0, 24).Select(k => new Vector3(Mathf.Sin(k * Mathf.Tau / 24), 0, Mathf.Cos(k * Mathf.Tau / 24))).MaxBy(d => Room(at, d, own)); Over(at, 9000, 0); yield return 0; yield return 0; var goal = _c.Scene.Cam.UnprojectPosition(at + way * 1800);
            foreach (int i in Go(() => goal, 0.2f)) yield return i; Hit(Key.T); yield return 0; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; yield return 0; Check("told to turn it says so no more", _c.RowSays(own) != ShutSays(own), _c.RowSays(own)); Hit(Key.Space); bool nags = false; float t0 = _c.Clock;
            while (_c.Clock - t0 < 90 && In(own) > 0) { yield return 0; nags |= View.Ship(own) is { } now && (now.Plan != null || now.Motion.W != 0 && _c.Clock - t0 > 0.5f) && _c.RowSays(own) == ShutSays(own); } Check("nor while it turns", !nags, ""); Check("then all of them come out", In(own) == 0, $"{In(own)} aboard after {_c.Clock - t0:0} s, \"{_c.RowSays(own)}\""); foreach (int i in Wait(0.5f)) yield return i;
            Check("the mark is gone", _c.WingsWork < 0 && _c.RowSays(own) != ShutSays(own), $"{_c.WingsWork:0.00}, \"{_c.RowSays(own)}\""); GD.Print($"     {_c.Log.Ships[own].Class}: all out {_c.Clock - t0:0} s after the click"); if (Opt("shots", "") != "") foreach (int i in Keep($"out-{own}")) yield return i;
        }
        int In(int c) => View.Fighters.Count(f => f.Carrier == c && f.State == Rules.FighterState.Aboard && !(View.Data.Params.BombersStartPercent < 100 && f.Class.Fighter.Bomber)); // the bombers of a deck stay aboard until a shield falls, nothing shuts them in. rule: m7-space-battle §14.17
        float Room(Vector3 at, Vector3 d, int own) => View.Scene.Rocks.SelectMany(r => r.Circles).Select(c => (P: SpaceLog.Place(c.X, c.Y) with { Y = 0 }, R: c.R / 1000f)).Concat(View.Ships.Where(s => s.Id != own).Select(s => (P: SpaceLog.Place(s.Motion.Xmm, s.Motion.Ymm) with { Y = 0 }, R: s.Class.LengthMm / 2000f))).Min(o => { float along = Mathf.Clamp((o.P - at).Dot(d), 0, 6000); return (at + d * along).DistanceTo(o.P) - o.R; });
    }

    /// <summary>No fleet stands like that by itself any more (order 129): a player's click behind a rock and one with T turn a carrier until the rock lies right before its bow.</summary>
    IEnumerable<int> Boxed()
    {
        foreach (int i in Again(new Nobody(), false)) yield return i; int own = Mine().Where(c => View.Fighters.Any(f => f.Carrier == c)).DefaultIfEmpty(-1).First(); if (own < 0) { Check("there is a carrier", false, _c.Setup); yield break; } var me = View.Ship(own).Class; if (!_c.Paused) Hit(Key.Space); yield return 0;
        var rock = View.Scene.Rocks.SelectMany(r => r.Circles).Where(c => c.R > me.LengthMm / 3 && Mine().All(m => m == own || _c.Scene.Ships[m].Flight.Place(_c.Clock).DistanceTo(SpaceLog.Place(c.X, c.Y) with { Y = 0 }) > c.R / 1000f + 1500) /* a tap beside a friend would escort it */).OrderBy(c => (SpaceLog.Place(c.X, c.Y) with { Y = 0 }).DistanceTo(_c.Scene.Ships[own].Flight.Place(_c.Clock))).FirstOrDefault(); if (rock.R == 0) { Check("there is a rock", false, _c.Setup); yield break; } var at = SpaceLog.Place(rock.X, rock.Y) with { Y = 0 };
        foreach (int i in Choose(own)) yield return i; Over(at, 9000, 0); yield return 0; yield return 0; foreach (int i in Go(() => _c.Scene.Cam.UnprojectPosition(at + (_c.Scene.Ships[own].Flight.Place(_c.Clock) - at).Normalized() * (rock.R / 1000f + 60)), 0.2f)) yield return i; foreach (int i in Wait(0.5f)) yield return i; Check("nobody stands beside the rock", _c.Pointed < 0, $"ship {_c.Pointed}"); foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Lies1()) yield return i;
        Hit(Key.Space); yield return 0; Over(at, 9000, 0); yield return 0; yield return 0; foreach (int i in Go(() => _c.Scene.Cam.UnprojectPosition(at), 0.2f)) yield return i; Hit(Key.T); yield return 0; foreach (int i in Click(MouseButton.Left)) yield return i; foreach (int i in Lies1()) yield return i;
        var m = View.Ship(own).Motion; var to = at - SpaceLog.Place(m.Xmm, m.Ymm) with { Y = 0 }; GD.Print($"     {me.Name}: {to.Length() - rock.R / 1000f:0} m from a rock, its bow {Mathf.Abs(Mathf.Wrap(SpaceLog.Nose(m.H) - Mathf.RadToDeg(Mathf.Atan2(to.X, -to.Z)), -180, 180)):0} degrees off it, after {_c.Clock:0} s");
        IEnumerable<int> Lies1()
        {
            Hit(Key.Space); yield return 0; foreach (int i in Wait(1)) yield return i; float since = -1, still = 0; int said = 0, first = 0; for (float t0 = _c.Clock; _c.Clock - t0 < 200 && still < 2 && View.Result == null;)
            {
                if (_c.Paused) Hit(Key.Space); yield return 0; var s = View.Ship(own); bool turns = s.Plan == null && s.Motion.Speed == 0 && s.Motion.W != 0 && s.Order is { Facing: not null }; if (turns) { string row = _c.RowSays(own); bool told = row.StartsWith("Turning, ") && int.TryParse(row[9..].TrimEnd('s', ' '), out said); Check("the list says that it turns, and how long", told, row); if (since < 0 && told) { since = _c.Clock; first = said; } } still = s.Plan == null && s.Motion.Speed == 0 && s.Motion.W == 0 ? still + Dt : 0;
            }
            if (since >= 0) Check("it turns as long as the list said", Math.Abs(_c.Clock - since - still - first) < 3 + first * 0.2f, $"{first} s said, {_c.Clock - since - still:0} s taken");
        }
    }

    // --space-trial kept
    /// <summary>All that is left of the enemy can hurt nobody, and the player's own field lets none of it go: the line under the clock says so, as long as both are true and never else (QA-216).</summary>
    IEnumerable<int> Kepts()
    {
        if (Opt("only", "") != "wreck") foreach (var (theirs, armed) in new[] { ("Mule,Mule", false), ("Barge", false), ("Mule,Rake", true) })
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "kept", Opens = false, StopsAtContact = false, ByHand = Dt, Against = new Nobody(), Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = "storm", Fleets = [Rules.SpaceFleet.Of("Subpoena", "Warrant"), Rules.SpaceFleet.Of(theirs.Split(','))] } }); MoveChild(_c, 0);
            while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(5)) yield return i; Check("no field, no line", _c.KeepsWho == "", _c.KeepsWho);
            int own = _c.Log.Ships.First(s => s.Class == "Subpoena").Id, n = theirs.Split(',').Length; foreach (int i in Choose(own)) yield return i; Hit(Key.F); int wrong = 0, said = 0; float t0 = _c.Clock; while (_c.Clock - t0 < 60 && said < 20) { yield return 0; bool holds = View.Ship(own).Field is { Holds: true }; if (_c.KeepsWho != "") said++; if (_c.KeepsWho != "" && !holds) wrong++; }
            string must = armed ? "" : $"Your Subpoena's field keeps the last {(n == 1 ? "one" : "two")} here\n{(Foes().Count() == n ? "Destroy" : "Find")} {(n == 1 ? "it" : "them")}, or switch the field off"; Check("never before it holds", wrong == 0, $"{wrong} pictures"); Check(armed ? "one that can still shoot is no such rest" : "their harmless rest is kept: it says so", _c.KeepsWho == must, $"{theirs}, {_c.Clock - t0:0} s: \"{_c.KeepsWho}\""); if (Opt("shots", "") != "") foreach (int i in Keep($"kept-{theirs}")) yield return i;
            Hit(Key.F); foreach (int i in Wait(1)) yield return i; Check("switched off it is gone", _c.KeepsWho == "", _c.KeepsWho); GD.Print($"     {theirs}: said {_c.Clock - t0:0} s after the key, \"{must}\"");
        }
        if (Opt("wreck", "1") != "0") foreach (var (field, quiet) in new[] { (true, false), (false, true), (false, false) }) foreach (int i in LastOne(field, quiet)) yield return i;
    }
    /// <summary>The last enemy that could hurt anybody falls while a troop ship is left. The camera shows it breaking up. With the player's field on the battle goes on: then the camera goes back to his ships by itself (QA-221). When he switches it off and lets the rest go, the battle is over soon after, and the wreck stays in the picture until the card. When his ships go on shooting at that rest, the battle goes on for it (QA-238), and the camera goes back to them here too.</summary>
    IEnumerable<int> LastOne(bool field, bool quiet)
    {
        string how = field ? "with the field" : quiet ? "field off, guns silent" : "field off, shoots on"; int rake = -1; GoesFor leads = null; for (ulong seed = (ulong)F("seed", 1), tries = 0; tries < 6; tries++, seed += 7) // often its guns are shot out before it falls: then it was harmless already, and its end decides nothing
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "kept", Opens = false, ByHand = Dt, Led = true, Leader = leads = new GoesFor(5, 0, field || quiet ? -1 : 3), Against = new Nobody(), Fought = 120, Seed = seed, Choice = new SpaceChoice { Place = "night", Fleets = [Rules.SpaceFleet.Of("Subpoena", "Edict", "Mandate", "Mandate"), Rules.SpaceFleet.Of("Mule", "Rake", "Barge", "Mule")] } }); MoveChild(_c, 0);
            while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (_c.Paused) Hit(Key.Space); rake = _c.Log.Ships.First(s => s.Class == "Rake").Id; float from = _c.Clock; while (_c.Clock - from < 150 && _c.Wreck < 0 && View.Result == null && (View.Ship(rake) != null || _c.Clock - from < 5 || !_c.Log.Deaths.Any(d => d.Ship == rake && _c.Clock - d.At > 5))) { if (_c.Paused) Hit(Key.Space); yield return 0; }
            GD.Print($"     {how}, seed {seed}: {(_c.Wreck >= 0 ? "its end decides it" : "it was harmless before")} at {_c.Clock:0} s, own {string.Join(" ", View.Ships.Where(s => s.Side == View.Side).Select(s => s.Class.Name))}"); if (_c.Wreck >= 0 && (field || quiet || InReach())) break; // nobody shoots at a rest that is out of reach: that start says nothing about it
        }
        bool InReach() => View.Ships.Any(s => s.Side == View.Side && View.Ships.Any(r => r.Side != View.Side && r.Id != rake && Rules.SpaceMath.Length(r.Motion.Xmm - s.Motion.Xmm, r.Motion.Ymm - s.Motion.Ymm) < s.Class.LongReachMm * 0.9f));
        float since = _c.Clock; Check("its end is shown", _c.Wreck == rake, $"{how}: {_c.Wreck} at {since:0} s"); if (_c.Wreck < 0) yield break; if (Opt("shots", "") != "") foreach (int i in Keep($"wreck-{(field ? "kept" : quiet ? "ends" : "shot")}-1")) yield return i;
        leads.Off = !field; leads.Quiet = quiet; while (_c.Clock - since < 30 && _c.Wreck >= 0 && View.Result == null) yield return 0; float stood = _c.Clock - since;
        if (quiet) { Check("it stays in the picture until the end", View.Result != null && _c.Shows(_c.Scene.Ships[rake].Flight.Place(_c.Clock)), $"{stood:0.0} s, wreck {_c.Wreck}, {View.Result?.Reason}"); yield break; }
        if (field) Check("the field keeps the other one", View.Result == null && _c.KeepsWho != "", $"{View.Result?.Reason} {_c.KeepsWho}"); else Check("they shoot at what is left, and the battle goes on for it", View.Result == null && View.Helpless == 1 - View.Side, $"{View.Result?.Reason}, helpless {View.Helpless}, under fire {View.HelplessShot}");
        Check("the camera goes back by itself", _c.Wreck < 0 && (field ? stood is > 5 and < 9 : stood is > 10 and < 26), $"{how}: {stood:0.0} s"); int there = 0; for (float t0 = _c.Clock; _c.Clock - t0 < 6 && View.Result == null;) { yield return 0; if (View.Result == null) there = Mine().Count(_c.InPicture); } /* the last of them may fall meanwhile: then the view goes to that wreck */ Check("and shows his ships", there > 1, $"{there} of {Mine().Count()} are in the picture"); if (Opt("shots", "") != "") foreach (int i in Keep($"wreck-{(field ? "kept" : "shot")}-2")) yield return i;
        GD.Print($"     {how}: the wreck stood there {stood:0.0} s");
    }

    /// <summary>Leads the player's side in that check: every ship at that enemy, or to where it is seen or was seen last, and the field of that one of its own on.</summary>
    sealed class GoesFor(int foe, int field, int waits = -1) : Rules.ISpaceCommander
    {
        const int Rest = 4; // the first troop ship: one of his ships lies in reach of it with silent guns until the foe has fallen, and then shoots at it
        public bool Off, Quiet;
        public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v)
        {
            var all = new List<Rules.SpaceOrder>(); var mark = v.Marks.FirstOrDefault(m => m.Id == foe);
            foreach (var s in v.Ships.Where(s => s.Side == v.Side))
                if (Quiet && s.Behaviour != Rules.SpaceBehaviour.Passive) all.Add(Rules.SpaceOrder.Behave(s.Id, Rules.SpaceBehaviour.Passive));
                else if (s.Id == waits && v.Tick >= 1)
                {
                    bool now = v.Ship(foe) == null && v.Tick > 50 && mark == null; var must = now ? Rules.SpaceBehaviour.Aggressive : Rules.SpaceBehaviour.Passive; if (s.Behaviour != must) all.Add(Rules.SpaceOrder.Behave(s.Id, must)); var t = v.Scene.Ships[Rest]; long dx = s.Motion.Xmm - t.X, dy = s.Motion.Ymm - t.Y, far = Rules.SpaceMath.Length(dx, dy);
                    if (now && v.Ship(Rest) != null) { if (s.Order?.Target != Rest) all.Add(Rules.SpaceOrder.Attack(s.Id, Rest)); } else if (s.Order == null && far > 4_500_000) all.Add(Rules.SpaceOrder.Move(s.Id, (t.X + dx * 4_000 / (far / 1000), t.Y + dy * 4_000 / (far / 1000))));
                }
                else if (s.Id == field) { var to = Off ? Rules.FieldSwitch.Off : Rules.FieldSwitch.On; if (v.Tick >= 30 && s.Field?.Switch != to) all.Add(Rules.SpaceOrder.Field(s.Id, to)); }
                else if (v.Ship(foe) != null) { if (s.Order is not { Kind: Rules.SpaceOrderKind.Attack }) all.Add(Rules.SpaceOrder.Attack(s.Id, foe)); }
                else if (s.Order == null && mark != null) all.Add(Rules.SpaceOrder.Move(s.Id, (mark.Motion.Xmm, mark.Motion.Ymm)));
            return all;
        }
    }

    /// <summary>
    /// A battle from a record (again=FILE side=0|1): a ship that lies still far from its place, with no way there, says after five seconds that it has stopped short of it; every other one with an order to go somewhere never says so (QA-224).
    /// </summary>
    IEnumerable<int> StopsShort()
    {
        const string words = "Stopped short of its place"; int side = (int)F("side", 0); var since = new Dictionary<int, float>(); var said = new HashSet<int>(); while (!_c.Raised) yield return 0;
        while (View.Result == null && _c.Clock < F("for", 150))
        {
            yield return 0; foreach (var s in View.Ships.Where(s => s.Side == side && s.Order is { Kind: Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Back }))
            {
                bool lies = s.Motion.Speed == 0 && s.Plan == null && !s.Turning && (s.WaitsFor ?? s.MakesWayFor) == null && Rules.SpaceMath.Length(s.Order.Points[^1].X - s.Motion.Xmm, s.Order.Points[^1].Y - s.Motion.Ymm) > 600_000; if (!lies) since.Remove(s.Id); else since.TryAdd(s.Id, _c.Clock);
                float stands = lies ? _c.Clock - since[s.Id] : 0; string row = _c.RowSays(s.Id); if (Math.Abs(stands - 5) < 0.3f) continue; if (stands > 5 && said.Add(s.Id)) GD.Print($"     {_c.Clock:0} s, {s.Class.Name} {s.Id}: \"{row}\"");
                Check(stands > 5 ? "a ship that has stopped short says so" : "nobody else says it", row == words == stands > 5, $"{_c.Clock:0.0} s, {s.Class.Name} {s.Id}, still for {stands:0.0} s: \"{row}\"");
            }
        }
        Check("somebody stopped short in this battle", said.Count > 0, $"until {_c.Clock:0} s");
    }
}
