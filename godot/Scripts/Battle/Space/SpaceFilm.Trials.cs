using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The checks of the player's screen (order 38, part 2), with real events on a running battle: `-- --space-trial orders|choose|way|unseen|open|contact|last|fell [seed=N] [from=SECONDS]`. Every line says what was tried and what came of it.
public partial class SpaceFilm
{
    int _tried, _good; readonly SortedDictionary<string, (int Good, int Of)> _rows = new(StringComparer.Ordinal); RandomNumberGenerator _dice; bool _over;
    void Check(string row, bool good, string what) { _tried++; if (good) _good++; var r = _rows.GetValueOrDefault(row); _rows[row] = (r.Good + (good ? 1 : 0), r.Of + 1); if (!good) GD.Print($"no   {row}: {what}"); }

    void Try()
    {
        if (_over) return; if (_play == null) { Draws(false); _dice = new RandomNumberGenerator { Seed = (ulong)F("dice", 1) }; _play = (Trial switch { "place" => Places(), "flow" => Flows(), "back" => Backs(), "taking" => Takings(), "burnt" => Burnts(), "ward" => Wards(), "giveback" => GivesBack(), "with" => GoesWith(), "latehome" => LateHomes(), "killers" => Killers(), "sights" => Sights(), "inside" => Inside(), "small" => Smalls(), "cannot" => Cannots(), "skull" => Skulls(), "letgo" => LetsGo(), "roll" => Rolls(), "bombs" => BombRuns(), "first" => Opt("part", "") == "tag" ? Tagged() : Firsts(), "helpless" => Helpless1(), "groups" => Groups(), "behind" => Behinds(), "beside" => Besides(), "shut" => ShutsIn(), "short" => StopsShort(), "kept" => Kepts(), "speaks" => Speaks(), "edges" => Edges(), "taken" => Taken(), "along" => Alongs(), "hunt" => Hunting(), "director" => Directs(), "ring" => RingMenu(), "cover" => CoverTrial(), "orders" => Orders(), "choose" => Choosing(), "way" => Ways(), "unseen" => Unseen(), "grab" => Grabs(), "blink" => Blinks(), "quick" => Quick(), "seen" => Seen(), "contact" => Contact(), "open" => Opened(), "faces" => Faces(), "words" => Worded(), "fell" => Fallen(), "wing" => Winged(), "strays" => StraysLed(), "home" => ComesHome(), "last" => Lasts(), "broke" => Broke(), "leave" => Leaving(), "close" => Closely(), "ciws" => Streams(), "yours" => Player(), "live" => Live(), "sound" => Sounded(), "speed" => Speeds(), "dying" => Dyings(), "real" => Running(), "steady" => Steady(), "shells" => Shells(), "laid" => Laid(), _ => throw new ArgumentException("no such trial") }).GetEnumerator(); }
        _now += Real ? (float)GetProcessDeltaTime() : Dt; if (Trial != "broke" && _c.Host?.Broken is { } broken) Check("the battle goes on", false, broken.Message); /* else it waits half an hour for a clock that stands */ else if (_play.MoveNext()) return; _over = true; foreach (var (row, (good, of)) in _rows) GD.Print($"{(good == of ? "ok  " : "no  ")} {row}: {good} of {of}"); GD.Print($"{_good} of {_tried}. {_c.Costs}"); GetTree().Quit(_good == _tried && _tried > 0 ? 0 : 1);
    }

    // the loading picture: how long the window stands still, from the first picture to the tenth of the battle. Software drawing makes the battle's own pictures slow here; what counts is until it is there.
    ulong _then; int _after; readonly List<(double Ms, string At)> _stood = new();
    void Loads()
    {
        ulong now = Time.GetTicksUsec(); if (_then > 0) _stood.Add(((now - _then) / 1000.0, _c.Stage)); _then = now; if (!_c.Raised || _after++ < 3 || _over) return; _over = true; var load = _stood.Take(_stood.Count - 4).ToArray();
        foreach (var (ms, at) in load.OrderByDescending(s => s.Ms).Take(12)) GD.Print($"     {ms:0} ms: {at}"); GD.Print($"     the first pictures of the battle: {string.Join(", ", _stood.TakeLast(4).Select(s => $"{s.Ms:0} ms"))}"); double most = load.Max(s => s.Ms);
        GD.Print($"{(most <= 200 ? "ok  " : "no  ")} loading: {load.Length} pictures in {load.Sum(s => s.Ms) / 1000:0.0} s, the longest took {most:0} ms (200 allowed)"); GetTree().Quit(most <= 200 ? 0 : 1);
    }

    float Any(float a, float b) => _dice.RandfRange(a, b);
    Rules.SpaceView View => _c.View;
    IEnumerable<int> Mine() => View.Ships.Where(s => s.Side == _c.Side).Select(s => s.Id);
    IEnumerable<int> Foes() => View.Ships.Where(s => s.Side != _c.Side).Select(s => s.Id);
    Vector2 Spot(int ship) => _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[ship].Node.Position);
    bool Clear(Vector2 p) => p.X > 30 && p.Y > 60 && p.X < Size.X - 30 && p.Y < Size.Y - 30 && !_c.Covered(p);
    /// <summary>Free ground in the picture: no ship near it, no panel over it, on the field.</summary>
    Vector2 FreeSpot() { for (int i = 0; i < 4000; i++) { var p = new Vector2(Any(60, Size.X - 60), Any(80, Size.Y - 60)); if (Clear(p) && _c.FieldAt(p).Length() < _c.Scene.Radius - 700 && _c.Nearest(p) < 0 && _c.MeantAt(p) < 0 && _c.MarkUnder(p) < 0 && _c.EdgeUnder(p) < 0 /* where one of them was seen last, and on the line of news that speaks of it, a click means that one */ && _c.Scene.Ships.All(s => !s.Node.Visible || Spot(s.Index).DistanceTo(p) > 60) && Open(_c.FieldAt(p))) return p; } return Size / 2; }
    /// <summary>Room to stand there: the rules move an end that lies in a rock or too near another ship, and the picture shows that; here it would only blur what is checked.</summary>
    bool Open(Vector3 at) => View.Scene.Rocks.All(r => r.Circles.All(c => SpaceLog.Place(c.X, c.Y).DistanceTo(at) > c.R / 1000f + 700)) && View.Ships.All(s => SpaceLog.Place(s.Motion.Xmm, s.Motion.Ymm).DistanceTo(at) > 1200 && (s.Order == null || s.Order.Points.All(q => SpaceLog.Place(q.X, q.Y).DistanceTo(at) > 1200)));
    static float Apart((long X, long Y) p, Vector3 at) => SpaceLog.Place(p.X, p.Y).DistanceTo(at with { Y = 0 });

    /// <summary>The camera so many metres across over a place, by itself: the checks are about the hands.</summary>
    void Over(Vector3 at, float across, float turn) => _c.Eye.Set(at, across, turn);
    Vector3 Middle() { var all = View.Ships.Select(s => _c.Scene.Ships[s.Id].Flight.Place(_c.Clock)).ToArray(); return all.Aggregate(Vector3.Zero, (a, b) => a + b) / all.Length; }

    IEnumerable<int> Choose(int ship) { if (_c.Chosen.Count > 0) Hit(Key.Escape); yield return 0; Hit(_c.KeyOf(ship)); yield return 0; yield return 0; }
    int Own(int n) => Mine().ElementAtOrDefault(n);
    IEnumerable<int> Press(string button) { foreach (int i in Go(() => _c.ButtonAt(button), 0.15f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; }

    /// <summary>Forty orders with the mouse and forty with a trackpad, every row of the table of order 38, the battle standing still and running by turns, from 5 to 14 km across and from all sides.</summary>
    IEnumerable<int> Orders()
    {
        string[] rows = ["move", "attack", "escort", "waypoint more", "waypoint gone", "facing", "end dragged", "waypoint dragged", "stop", "back up", "behaviour"];
        foreach (bool pad in F("pads", 2) switch { 0 => [false], 1 => [true], _ => new[] { false, true } }) for (int n = (int)F("first", 0); n < (int)F("last", 40); n++)
        {
            string row = rows[n % rows.Length], name = (pad ? "trackpad, " : "mouse, ") + row; bool running = n / rows.Length % 2 == 1; yield return 0; yield return 0; if (_c.Paused == running) Hit(Key.Space); yield return 0; yield return 0; // the last space bar has to have arrived before this one is thought about
            int ship = Own(n % 2), other = Own(1 - n % 2); if (Mine().Count() < 2) { Check(name, false, "a ship of the player is gone: take another seed"); yield break; }
            if (row == "attack" && !Foes().Any()) { Check(name, false, "no enemy in sight: take another moment"); continue; }
            int on = row == "attack" ? Foes().ElementAt(n % Foes().Count()) : row == "escort" ? other : -1; for (int k = 0; k < 30; k++) { Over(Middle(), Any(6000, 14000), Any(-180, 180)); foreach (int i in Wait(0.2f)) yield return i; if (on < 0 || Clear(Spot(on)) && _c.Nearest(Spot(on)) == on) break; } // a ship under a panel or behind another one is no fair target
            if (pad && on < 0) { foreach (int i in Pinch(Any(0.8f, 1.25f), 0.2f)) yield return i; foreach (int i in Pan(new Vector2(Any(-6, 6), Any(-6, 6)), 0.2f)) yield return i; foreach (int i in Wait(0.4f)) yield return i; }
            foreach (int i in Choose(ship)) yield return i; if (_c.Chosen.Count != 1 || _c.Chosen[0] != ship) { Check(name, false, "the ship was not chosen by its number"); continue; }
            Vector3 goal = default; Rules.SpaceBehaviour? was = View.Ship(ship).Behaviour, how = null; int count = 0; int foe = -1;
            if (row is "waypoint more" or "waypoint gone" or "facing" or "end dragged" or "waypoint dragged") // these need a way to work on
            {
                var a = FreeSpot(); foreach (int i in Go(() => a, 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i;
                if (row is "waypoint gone" or "waypoint dragged") { Shift(true); var b = FreeSpot(); for (int k = 0; k < 40 && b.DistanceTo(a) < 80; k++) b = FreeSpot(); foreach (int i in Go(() => b, 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; Shift(false); }
                foreach (int i in Wait(0.3f)) yield return i; if (row == "facing" && !Clear(_c.ChevronAt(ship))) { Over(_c.FieldAt(_c.EndAt(ship)), _c.Eye.Across, _c.Eye.Turn); foreach (int i in Wait(0.2f)) yield return i; } // nobody can take hold of it outside the picture
            }
            float go = n / 2 % 2 == 0 ? 0.3f : 0; // half of the taps come in the picture in which the pointer arrives (57, point 1)
            switch (row)
            {
                case "move": { var p = FreeSpot(); foreach (int i in Go(() => p, go)) yield return i; foreach (int i in Seen(MouseButton.Right, () => goal = _c.FieldAt(p))) yield return i; break; }
                case "attack": { foe = on; foreach (int i in Go(On(foe), go)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; break; }
                case "escort": foreach (int i in Go(On(other), go)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; break;
                case "waypoint more": { count = _c.PointsAt(ship).Length; Shift(true); var p = FreeSpot(); foreach (int i in Go(() => p, go)) yield return i; foreach (int i in Seen(MouseButton.Right, () => goal = _c.FieldAt(p))) yield return i; Shift(false); break; }
                case "waypoint gone": count = _c.PointsAt(ship).Length; foreach (int i in Go(() => _c.PointsAt(ship)[0], go)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; break;
                case "facing" when pad: { var to = FreeSpot(); foreach (int i in Go(() => _c.ChevronAt(ship), 0.3f)) yield return i; Mouse(MouseButton.Left, true); yield return 0; foreach (int i in Go(() => to, 0.3f)) yield return i; goal = _c.FieldAt(to); Mouse(MouseButton.Left, false); break; }
                case "facing": { var p = FreeSpot(); foreach (int i in Go(() => p, 0.3f)) yield return i; Mouse(MouseButton.Right, true); yield return 0; var to = FreeSpot(); foreach (int i in Go(() => to, 0.3f)) yield return i; goal = _c.FieldAt(to); Mouse(MouseButton.Right, false); break; }
                case "end dragged": { var to = FreeSpot(); foreach (int i in Go(() => _c.EndAt(ship), 0.3f)) yield return i; Mouse(MouseButton.Left, true); yield return 0; foreach (int i in Go(() => to, 0.3f)) yield return i; goal = _c.FieldAt(to); Mouse(MouseButton.Left, false); break; }
                case "waypoint dragged": { count = _c.PointsAt(ship).Length; var to = FreeSpot(); foreach (int i in Go(() => _c.PointsAt(ship)[0], 0.3f)) yield return i; Mouse(MouseButton.Left, true); yield return 0; foreach (int i in Go(() => to, 0.3f)) yield return i; goal = _c.FieldAt(to); Mouse(MouseButton.Left, false); break; }
                case "stop": if (pad) foreach (int i in Press("Stop")) yield return i; else Hit(Key.X); break;
                case "back up": { if (pad) foreach (int i in Press("Back up")) yield return i; else Hit(Key.B); yield return 0; var p = FreeSpot(); foreach (int i in Go(() => p, go)) yield return i; foreach (int i in Seen(n % 4 < 2 ? MouseButton.Left : MouseButton.Right, () => goal = _c.FieldAt(p))) yield return i; break; }
                case "behaviour": for (int k = 0; k <= n / rows.Length % 3; k++) // up to three presses in a row: the button answers each of them in the next picture, also while the battle stands, and the next one goes on from there
                    {
                        how = Next(how ?? was.Value); if (pad) foreach (int i in Press("Defensive")) yield return i; else Hit(Key.V); yield return 0; yield return 0; Check("the button answers at once", _c.Says("Defensive").StartsWith($"{how}"), $"{(running ? "running" : "standing still")}, press {k + 1}: wanted {how}, it says {_c.Says("Defensive").Replace("\n", " ")}");
                    }
                    break;
            }
            yield return 0; bool paused = _c.Paused; if (paused) Hit(Key.Space); foreach (int i in Wait(0.3f)) yield return i; if (paused) Hit(Key.Space); // the battle has to take it: that is what counts
            var s = View.Ship(ship); if (s == null) { Check(name, false, "the ship is gone"); continue; } var o = s.Order; float near = 2.5f * _c.Metres + 15; string told = o == null ? "no order" : $"{o.Kind} to {string.Join(" ", o.Points.Select(q => $"({q.X / 1000},{q.Y / 1000})"))} target {o.Target} facing {o.Facing / 1e6f}";
            bool good = row switch
            {
                "move" => o?.Kind == Rules.SpaceOrderKind.Move && o.Points.Length == 1 && Apart(o.Points[0], goal) < near,
                "attack" => o?.Kind == Rules.SpaceOrderKind.Attack && o.Target == foe,
                "escort" => o?.Kind == Rules.SpaceOrderKind.Escort && o.Target == other,
                "waypoint more" => o?.Kind == Rules.SpaceOrderKind.Move && o.Points.Length == count + 1 && Apart(o.Points[^1], goal) < near,
                "waypoint gone" => o?.Kind == Rules.SpaceOrderKind.Move && o.Points.Length == count - 1,
                "facing" => o?.Kind == Rules.SpaceOrderKind.Move && o.Facing is int f && Math.Abs(Mathf.AngleDifference(Mathf.DegToRad(SpaceLog.Nose(f)), Toward(SpaceLog.Place(o.Points[^1].X, o.Points[^1].Y), goal))) < 0.2f,
                "end dragged" => o?.Kind == Rules.SpaceOrderKind.Move && Apart(o.Points[^1], goal) < near,
                "waypoint dragged" => o?.Kind == Rules.SpaceOrderKind.Move && o.Points.Length == count && Apart(o.Points[0], goal) < near,
                "stop" => o == null || o.Kind == Rules.SpaceOrderKind.Move && o.Points.Length == 1 && Apart(o.Points[0], _c.Scene.Ships[ship].Flight.Place(_c.Clock)) < 300, // it may already make way for a friend by itself, to come back to this place
                "back up" => o?.Kind == Rules.SpaceOrderKind.Back && Apart(o.Points[^1], goal) < near,
                _ => s.Behaviour == how,
            };
            Check(name, good, $"{(running ? "running" : "standing still")}, {_c.Eye.Across:0} m across, ship {ship}: wanted ({goal.X:0},{-goal.Z:0}), got {told}; refused: {_c.Refused ?? "no"}");
        }
        // what lies under the pointer in the picture in which he presses: this check runs before the player's screen, so in its own turn the view still stands where it stood one picture earlier, and while the game leads it that is up to 100 m
        IEnumerable<int> Seen(MouseButton button, Action looks) { int k = 0; foreach (int i in Click(button)) { yield return i; if (k++ == 0) looks(); } }
        static float Toward(Vector3 a, Vector3 b) => Mathf.Atan2(b.X - a.X, -(b.Z - a.Z));
        static Rules.SpaceBehaviour Next(Rules.SpaceBehaviour b) => b switch { Rules.SpaceBehaviour.Defensive => Rules.SpaceBehaviour.Aggressive, Rules.SpaceBehaviour.Aggressive => Rules.SpaceBehaviour.Passive, _ => Rules.SpaceBehaviour.Defensive };
    }

    /// <summary>
    /// Forty orders in the pause, tapped in the moment the pointer arrives, as everybody does it; in real time, with the battle's own thread (57-played-by-hand, point 1). The outline stands at the place of the tap in the picture of the tap,
    /// the way is there within a second, and both are still there after five.
    /// </summary>
    IEnumerable<int> Quick()
    {
        string[] rows = ["move", "attack", "escort", "waypoint more", "back up"]; Hit(Key.Space); yield return 0; float slowest = 0; while (!Foes().Any() && _now < 200) yield return 0; // on until the first enemy is in sight, so that attacks are among them
        for (int n = 0; n < 40; n++)
        {
            string row = rows[n % rows.Length]; if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(Any(0.3f, 1.5f))) yield return i; Hit(Key.Space); yield return 0; if (Mine().Count() < 2 || !_c.Paused) { Check(row, false, "a ship of the player is gone, or the battle did not stop: take another seed"); yield break; }
            int ship = Own(n / rows.Length % 2), other = Own(1 - n / rows.Length % 2), on = row == "escort" ? other : row == "attack" ? Foes().FirstOrDefault(-1) : -1; if (row == "attack" && on < 0) { row = "move"; }
            for (int k = 0; k < 30; k++) { Over(Middle(), Any(6000, 14000), Any(-180, 180)); foreach (int i in Wait(0.2f)) yield return i; if (on < 0 || Clear(Spot(on)) && _c.Nearest(Spot(on)) == on) break; } foreach (int i in Choose(ship)) yield return i;
            if (row == "waypoint more") { var first = FreeSpot(); foreach (int i in Tap(first, false)) yield return i; foreach (int i in Wait(0.2f)) yield return i; } if (row == "back up") { Hit(Key.B); yield return 0; }
            var p = on >= 0 ? Spot(on) : FreeSpot(); var goal = _c.FieldAt(p); if (row == "waypoint more") Shift(true); foreach (int i in Tap(p, true)) yield return i; if (row == "waypoint more") Shift(false); float then = _now, came = -1; bool lies = on >= 0 || Lies(), stays = true; string trace = null; string no = _c.Refused; if (no != null) { Check("refused with a word", true, no); continue; }
            while (_now - then < 5) { yield return 0; if (Opt("trace", "") != "") { string l = string.Join(" ", _c.Lying) + " order " + (_c.WayOf(ship) is { } w ? $"rest ({w.Rest.X / 1000},{w.Rest.Y / 1000}) in {(w.Arrive - View.Tick) / 10f}" : "no way") + " points " + string.Join(" ", _c.PointsAt(ship)); if (l != trace) GD.Print($"  {_now - then:0.00} {trace = l}"); } bool way = _c.WayOf(ship) != null; if (way && came < 0) came = _now - then; if (stays && (came >= 0 && !way || on < 0 && !Lies())) { stays = false; no = $"after {_now - then:0.00} s: way {way}, outline {Lies()}, {string.Join(" ", _c.Lying.Select(l => l.ToString()))}"; } }
            slowest = Math.Max(slowest, came); Check(row, lies && came is >= 0 and <= 1 && stays, $"ship {ship} to ({goal.X:0},{-goal.Z:0}): outline in the picture of the tap: {lies}; way after {came:0.00} s; both stay: {stays} {no}");
            bool Lies() => _c.Lying.Any(l => l.Ship == ship && l.At.DistanceTo(goal) < 60 + 4 * _c.Metres);
        }
        Check("attacks among them", _rows.TryGetValue("attack", out var hit) && hit.Of >= 4, "too few: no enemy was in sight"); GD.Print($"the slowest way came after {slowest:0.00} s");
        // the pointer jumps there and taps in the same picture; slow: one picture later
        IEnumerable<int> Tap(Vector2 p, bool quick) { Send(new InputEventMouseMotion { Position = Window(p), GlobalPosition = Window(p), Relative = Window(p - _at), ShiftPressed = _shift }); _at = p; if (!quick) yield return 0; Mouse(MouseButton.Right, true); Mouse(MouseButton.Right, false); int taken = _c.Given; for (int i = 0; i < 5 && _c.Given == taken && _c.Refused == null; i++) yield return 0; yield return 0; } // the order arrives before this picture is worked out, and this check runs before the player's screen: one more turn and it sees that same picture
    }

    /// <summary>
    /// Sixty views of a running fight, near and far, from all sides (57-played-by-hand, points 2, 4 and 5). Every ship in sight that the picture does not show has one mark at the edge, the others have none; no mark lies under a panel or on another one;
    /// a click on it brings the ship into the picture; every hurt enemy whose name can be read has its bars; and choosing a ship by number or in the list never moves the camera.
    /// </summary>
    IEnumerable<int> Seen()
    {
        Hit(Key.O); foreach (int i in Wait(1.5f)) yield return i; Lost(); Check("before the start the marks say what they are", _c.LostWords.Any() && _c.LostWords.All(l => l.Text.EndsWith("came out of the Deep here") || l.Text.EndsWith("lies here")), string.Join(" / ", _c.LostWords.Select(l => l.Text))); // (64-played-a-third-time, point 1)
        foreach (var m in View.Marks) { foreach (int i in Go(() => _c.Scene.Cam.UnprojectPosition(SpaceLog.Place(m.Motion.Xmm, m.Motion.Ymm)), 0.4f)) yield return i; foreach (int i in Wait(1.2f)) yield return i; Check("the way to a mark shows its seconds", _c.Others.Select(o => o.Text).Append(_c.Helps).Any(s => System.Text.RegularExpressions.Regex.IsMatch(s, @"\d s\b")), string.Join(" / ", _c.Others.Select(o => o.Text).Append(_c.Helps))); Lost(); }
        Hit(Key.Space); yield return 0; int windows = 0, more = 0; for (int n = 0; n < 60 || n < 300 && _lostOnes < 20; n++)
        {
            foreach (int i in Wait(Any(0.2f, 1.2f))) yield return i; if (View.Result != null || Mine().Count() < 2) { if (_lostOnes >= 20 || more == 4) break; more++; foreach (int i in Fresh(_c.Setup, _c.Seed + 100, true, false)) yield return i; Hit(Key.Space); yield return 0; continue; } /* one in ten of nine is none at all: the next battle, until twenty have been out of sight */ Over(Middle() + new Vector3(Any(-3000, 3000), 0, Any(-3000, 3000)), Any(2000, 14000), Any(-180, 180)); foreach (int i in Wait(0.4f)) yield return i;
            if (windows < 12 && Mine().FirstOrDefault(i => View.Ship(i)?.Order is { Kind: Rules.SpaceOrderKind.Attack } o && View.Ship(o.Target) != null, -1) is >= 0 and var fights) foreach (int i in Choose(fights)) yield return i; // with that the window of its enemy is up
            var marks = _c.EdgeMarks.ToArray(); foreach (int s in View.Ships.Select(s => s.Id))
            {
                // a ship is in the picture while any part of its ring is (64-played-a-third-time, point 4); rings that only a panel covers are left out here
                int here = marks.Count(m => m.Ship == s); var ring = Ringed(s).Where(new Rect2(Vector2.Zero, Size).HasPoint).ToArray(); bool far = ring.Length == 0, near = ring.Any(q => Rim(q) > 4 && !_c.Panelled.Any(r => r.Grow(4).HasPoint(q))); if (far || near) Check("marks at the edge", (_c.MarkOf(s) is var one && one != s ? marks.Count(m => m.Ship == one) : here) == (far ? 1 : 0), $"{View.Ship(s).Class.Name} at {Spot(s)}: {here} marks");
            }
            if (_c.FoeWords.HasArea()) { windows++; Check("no mark lies on the words of the enemy's window", !marks.Any(m => m.Box.Intersects(_c.FoeWords)), $"{_c.FoeSays} {_c.FoeWords}: {string.Join(" ", marks.Where(m => m.Box.Intersects(_c.FoeWords)).Select(m => $"{_c.WordsOn(m.Ship)} {m.Box}"))}"); }
            foreach (var m in marks) Check("nothing lies on a mark", !_c.Panelled.Any(r => r.Intersects(m.Box)) && marks.All(o => o.Ship == m.Ship || !o.Box.Intersects(m.Box)) && new Rect2(Vector2.Zero, Size).Encloses(m.Box), $"{m.Box}: under {string.Join(" ", _c.Panelled.Concat(marks.Where(o => o.Ship != m.Ship).Select(o => o.Box)).Where(r => r.Intersects(m.Box)))}, help: {_c.Helps}");
            foreach (int s in Foes().Where(_c.NamesSeen.Contains)) { var v = View.Ship(s); bool hurt = v.Hull < v.Class.HullMilli || v.Shield < v.Class.ShieldMilli; bool marked = _c.EdgeMarks.Any(e => e.Ship == s); Check(marked ? "a marked enemy has its mark and nothing else" : "bars of a hurt enemy", _c.Barred.ContainsKey(s) == (hurt && !marked && !_c.BarsUnder.Contains(s)), $"{v.Class.Name}, hull {v.Hull} of {v.Class.HullMilli}, shield {v.Shield}: bars {_c.Barred.ContainsKey(s)}"); if (_c.Barred.TryGetValue(s, out var bars)) Check("bars cover no other ship", View.Ships.Where(o => o.Id != s).All(o => !Spots(o.Id).Any(bars.HasPoint)), $"{v.Class.Name}: {bars}"); }
            Lost();
            // a two-finger tap on it is a tap on the ship, not on the field behind it (59-played-again, point 4)
            if (marks.Length > 0 && Own(n / 3 % 2) is var own && View.Ship(own) != null) { var m = marks.FirstOrDefault(q => q.Ship != own, (-1, default, default)); if (m.Ship >= 0) { foreach (int i in Choose(own)) yield return i; foreach (int i in Go(() => _c.EdgeMarks.Any(e => e.Ship == m.Ship) ? _c.EdgeMarks.First(e => e.Ship == m.Ship).At : m.At, 0.2f)) yield return i; if (_c.EdgeMarks.Any(e => e.Ship == m.Ship) && !_c.Grips(_at)) { string on = _c.PointerOn; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Wait(0.3f)) yield return i; var o = View.Ship(own)?.Order; bool enemy = View.Scene != null && _c.Scene.Ships[m.Ship].You == false; if (View.Ship(m.Ship) != null && View.Ship(own) != null) Check("a two-finger tap on it means the ship", o != null && o.Target == m.Ship && o.Kind == (enemy ? Rules.SpaceOrderKind.Attack : Rules.SpaceOrderKind.Escort), $"ship {own} on the mark of {m.Ship}: {o?.Kind} {o?.Target}, {_c.Given} given, refused \"{_c.Refused}\"; {on}, pointer {_at}, mark {m.At}"); } marks = _c.EdgeMarks.ToArray(); } }
            if (marks.Length > 0 && n % 2 == 0) { var m = marks[n / 2 % marks.Length]; var was = _c.Eye.Look; foreach (int i in Go(() => _c.EdgeMarks.Any(e => e.Ship == m.Ship) ? _c.EdgeMarks.First(e => e.Ship == m.Ship).At : m.At, 0.2f)) yield return i; for (int k = 0; k < 20 && _c.TooSoon(_at); k++) { foreach (int i in Wait(0.05f)) yield return i; foreach (int i in Go(() => _c.EdgeMarks.Any(e => e.Ship == m.Ship) ? _c.EdgeMarks.First(e => e.Ship == m.Ship).At : m.At, 0.05f)) yield return i; } /* a line of news stood there a third of a second ago: the click would be dropped on purpose, whoever looks clicks later */ bool grips = _c.Grips(_at); /* the end of a way lies on the mark: the hand means that */ bool seen = View.Ship(m.Ship) != null; /* it may have gone out of sight on the way there, and its mark with it */ string on = _c.PointerOn; foreach (int i in Click(MouseButton.Left)) yield return i; foreach (int i in Wait(1.4f)) yield return i; if (seen && View.Ship(m.Ship) != null && !grips) Check("a click on it goes there", _c.Shows(_c.Scene.Ships[m.Ship].Flight.Place(_c.Clock)), $"ship {m.Ship} at {Spot(m.Ship)}; mark at {m.At} box {m.Box}, pointer {_at}, the camera looks at {_c.Eye.Look} {_c.Eye.Across:0}, ship at {_c.Scene.Ships[m.Ship].Flight.Place(_c.Clock)}, it was at {was}; {on}"); }
            else
            {
                int a = Own(n / 2 % 2), b = Own(1 - n / 2 % 2); foreach (int i in Choose(a)) yield return i; Hit(_c.KeyOf(a)); foreach (int i in Wait(1.4f)) yield return i; if (View.Ship(a) == null || View.Ship(b) == null) continue; bool row = n % 4 == 1; if (row) { foreach (int i in Go(() => _c.RowAt(b), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; } else { Hit(_c.KeyOf(b)); yield return 0; }
                float off = 0; for (int i = 0; i < 40; i++) { yield return 0; if (View.Result != null) break; var (who, at) = _c.Following; off = Math.Max(off, who.Length != 1 || who[0] != a || at == null ? 1e6f : _c.Eye.Look.DistanceTo(at.Value with { Y = 0 })); } if (View.Result == null && View.Ship(a) != null && View.Ship(b) != null) Check("choosing leaves the camera", _c.Chosen.Count == 1 && _c.Chosen[0] == b && off < 60, $"{(row ? "in the list" : "by number")}: chosen {string.Join(",", _c.Chosen)}, the camera went {off:0} m away from the ship it follows and whom that one fights");
            }
        }
        Check("the enemy's window was up in some of them", windows >= 5, $"{windows}");
        GD.Print($"     {_wordless} of {_lostOnes} lost ones without words"); Check("the words for a lost one find room, but for one time in ten", _lostOnes > 0 && _wordless * 10 <= _lostOnes, $"{_wordless} of {_lostOnes}");
    }
    int _lostOnes, _wordless;

    Vector2[] Spots(int ship) => Outline(ship).ToArray();

    /// <summary>The close-in guns (order 60): how wide the slugs spread, how smoothly each gun aims once it is on its target, that no gun fires twice at once.</summary>
    IEnumerable<int> Streams()
    {
        Hit(Key.Space); foreach (int i in Wait(F("for", 60))) yield return i; var (circle, jump, twice, many) = _c.Scene.Streams(); GD.Print($"{many} streams: 80% of the slugs within {circle:0.0} m a kilometre away, the aim jumps by {jump:0.00} degrees at most, two turns of one gun at once for {twice:0.00} s");
        Check("80% within 8 m, give or take 1", circle is > 7 and < 9, $"{circle}"); Check("the aim never jumps by more than 2 degrees from one tick to the next", many > 0 && jump <= 2, $"{jump}, {many} streams; {_c.Scene.WorstAim}"); Check("no gun fires two turns at once", twice < 0.01f, $"{twice}");
    }

    /// <summary>
    /// Battles played out by the script with the camera left anywhere, or following a ship (59-played-again, point 1): `seeds=FIRST,LAST`. Whatever ends the battle, the biggest ship that fell in the last quarter of a minute is shown (68-camera-and-last-points, A7): from a second and a half after the end until the card comes, it stands in the middle of the picture, and in the last one in the part the card leaves free,
    /// and is a fifth of the picture wide. Then the player moves the picture, and it is his. shots=DIR keeps three pictures of each.
    /// </summary>
    IEnumerable<int> Lasts()
    {
        string setup = _c.Setup; var seeds = Opt("seeds", "1,5").Split(',').Select(int.Parse).ToArray(); string shots = Opt("shots", ""); for (int seed = seeds[0]; seed <= seeds[1]; seed++)
        {
            var (_, ends, whose) = Fate(setup, (ulong)seed); RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Idle = Idles, Fought = Math.Max(1, ends - (whose < 0 ? 5 : 17)), Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
            Over(new Vector3(Any(-4000, 4000), 0, Any(-4000, 4000)), Any(2000, 16000), Any(-180, 180)); bool follows = seed % 3 == 0 && Mine().Any(); if (follows) { int with1 = Mine().First(); Hit(_c.KeyOf(with1)); Hit(_c.KeyOf(with1)); } _at = new Vector2(Any(100, Size.X - 100), Any(100, Size.Y - 100)); Hit(Key.Space); bool said = false; for (int i = 0; i < 60 / Dt && View.Result == null; i++) { yield return 0; said |= _c.News.Any(n => whose == 0 ? n.StartsWith("You have nothing left") : n.StartsWith("Nothing they have left can hurt you.") && n.Contains(" The ") /* and who runs, after "You win in 60 s." (#1093) */); }
            Check("the battle ends", View.Result != null, $"seed {seed}: it should be over after {ends:0} s"); if (View.Result == null) continue; yield return 0; yield return 0; if (seed % 2 == 0) _c.Host.Paused = true; /* somebody stopped it in that very moment */ float over = View.Result.Tick * SpaceLog.Tenth; int ship = _c.LastShip, fell = _c.Log.Deaths.Where(d => over - d.At < 16).OrderByDescending(d => _c.Log.Ships[d.Ship].Length).Select(d => d.Ship).FirstOrDefault(-1); Check("the biggest that has just fallen is shown", ship < 0 ? fell < 0 : fell >= 0 && _c.Log.Ships[ship].Length == _c.Log.Ships[fell].Length, $"seed {seed}: {ship}, not {fell}"); if (ship < 0) { for (int turns = 0; !_c.Ended && turns < 30 / Dt; turns++) yield return 0; GD.Print($"     seed {seed}: nobody has fallen just before the end ({View.Result.Reason})"); Check("then the card", _c.Ended, $"seed {seed}"); if (whose >= 0) Helpless(); continue; }
            int pictures = 0, bad = 0; string first = ""; float least = 1e9f, wide = _c.CardAt - EndWaits; bool grabs = seed % 5 == 4; for (int turns = 0; !_c.Ended && _c.Clock < _c.CardAt + 2 && turns < 60 / Dt; turns++)
            {
                bool shoot = shots != "" && new[] { over + 1.5f, wide + 0.4f, _c.CardAt - 0.1f }.Any(t => Math.Abs(_c.Clock - t) < Dt * 0.51f); if (shoot) { Draws(true); yield return 0; yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{shots}/{seed:00}-{_c.Clock - over:00.0}.png"); Draws(false); }
                yield return 0; if (_c.Clock < over + 1.55f || _c.Ended) continue; pictures++; var p = _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[ship].Flight.Pose(_c.Clock).Origin); var line = SpaceOutline.Of(_c.Scene.Ships[ship].Kind, _c.Scene.Ships[ship].Flight.Pose(_c.Clock), _c.Scene.Cam.Position - _c.Scene.Ships[ship].Flight.Pose(_c.Clock).Origin).Select(q => _c.Scene.Cam.UnprojectPosition(q)).ToArray(); least = Math.Min(least, line.Max(q => line.Max(o => o.DistanceTo(q))) / Size.X);
                if (p.X < 0.2f * Size.X || p.X > 0.8f * Size.X || p.Y < 0.08f * Size.Y || p.Y > (_c.Clock < _c.CardAt - 1.5f * Dt ? 0.6f * Size.Y : _c.CardTop - 0.08f * Size.Y)) { /* the whole picture is free until the card comes */ bad++; if (first == "") first = $"at {p} after {_c.Clock - over:0.0} s"; }
            }
            GD.Print($"     seed {seed}: {_c.Scene.Ships[ship].Kind.Name} dies after {_c.Log.Deaths.First(d => d.Ship == ship).At:0} s, {View.Result.Reason} after {over:0} s, camera {(follows ? "with a ship" : "anywhere")}, {_c.Eye.Across:0} m across, shows {least:0.00} of the width, card {_c.CardAt - over:0.0} s later"); Check("the last ship is in the free part", pictures > 20 && bad == 0, $"seed {seed}: {bad} of {pictures} pictures without it, first {first}"); Check("it is a fifth of the picture long", least >= 0.195f, $"seed {seed}: {least:0.000}"); Check("then the card", _c.Ended, $"seed {seed}"); if (whose >= 0) Helpless();
            if (shots != "") { Draws(true); yield return 0; yield return 0; yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{shots}/{seed:00}-card.png"); Draws(false); }
            foreach (int i in Go(() => new Vector2(30, (_c.Card.Top - 40) * Size.Y / _c.Size.Y), 0.2f)) yield return i; /* beside the card: what lies on it is its own */ var was = _c.Eye.Look; foreach (int i in Pan(new Vector2(40, 10), 0.3f)) yield return i; foreach (int i in Wait(0.5f)) yield return i; Check("the camera is the player's again", !_c.Eye.Follows && _c.Eye.Look.DistanceTo(was) > 50, $"seed {seed}: it went {_c.Eye.Look.DistanceTo(was):0} m, follows {_c.Eye.Follows}");
            // a side that could hurt nobody any more: said when it happens, and the card does not claim that none of its ships is left. rule: m7-space-battle §15.3
            void Helpless()
            {
                string card = _c.CardSays; int runs = View.Data == null ? 0 : _c.Log.Ships.Count(s => s.Hand == (whose == 0) && !_c.Log.Deaths.Any(d => d.Ship == s.Id)); GD.Print($"     seed {seed}: {card}"); Check("it is said when a side can hurt nobody any more", said, $"seed {seed}, side {whose}"); Check("the card knows who got away", runs > 0 && card.StartsWith(whose == 0 ? "You lost" : _c.Saved(whose) ? "You drove them off" : "You won") && card.Contains("got away. It took") && !card.Contains(" is left") && card.Split(" | ").Count(w => w.Contains(": got away, ")) == runs, $"seed {seed}, {runs} ships: {card}");
            }
        }
    }
    /// <summary>The clock says that this class is in sight, one of it, or how many when there are more ("2 Writs are in sight").</summary>
    static bool Names1(string says, string cls) => says.StartsWith($"The {cls} is in sight") || System.Text.RegularExpressions.Regex.IsMatch(says, $"^\\d+ {cls}s? are in sight");
    /// <summary>The battle's own thread breaks while a battle runs: one message in the middle with the way back, and nothing after it.</summary>
    IEnumerable<int> Broke()
    {
        int left = 0; _c.Leave += () => left++; Hit(Key.Space); foreach (int i in Wait(1)) yield return i; typeof(SpaceHost).GetField("_broken", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(_c.Host, new InvalidOperationException("made up by the check, with a text as long as those of the computer can be, so that it has to go on in a second line of the window"));
        foreach (int i in Wait(1)) yield return i; var says = _c.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.Text.Contains("Click to go back")).ToArray(); Check("one message", says.Length == 1 && says[0].Text.StartsWith("The battle broke off: made up"), $"{says.Length}: {string.Join(" / ", says.Select(b => b.Text))}"); if (says.Length != 1) yield break;
        var box = says[0].GetGlobalRect(); Check("all of it is in the picture", GetViewportRect().Encloses(box), $"{box}"); foreach (int i in Keep("broke")) yield return i;
        foreach (int i in Go(() => box.GetCenter(), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; Check("a click leads back", left == 1, $"{left} times");
    }

    /// <summary>The same battle fought without a screen: when its first ship dies and when it ends, in seconds, and the side that had nothing left that could hurt an enemy, or -1.</summary>
    static (float Falls, float Ends, int Helpless) Fate(string setup, ulong seed) { var (falls, _, result) = Foretold(setup, seed); return (falls, result.Tick * SpaceLog.Tenth, result.Reason == Rules.SpaceEndReason.Helpless ? 1 - result.Winner : -1); }
    /// <summary>The same battle without a screen: when the player's side sees the first enemy, in seconds.</summary>
    static float Sight(string setup, ulong seed)
    {
        string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"); var rules = Rules.SpaceData.Load(data); var scene = SpaceGroundFile.Scene(System.IO.Path.Combine(data, "design"), setup, rules).Start(0, rules); using var host = new SpaceHost(Rules.SpaceBattle.Create(scene, rules, seed, false, true), 0, Rules.SpaceFight.Enemy(scene, 1, Rules.AdmiralGrade.Normal, seed), true) { Paused = false }; var lead = new Rules.SimpleEnemy(0); var view = host.First;
        while (view.Result == null && view.Ships.All(s => s.Side == 0)) { if (view.Tick > 0) foreach (var o in lead.Think(view)) host.Give(o); host.Work(true); while (host.Next(out var tock)) view = tock.View; } return view.Tick * SpaceLog.Tenth;
    }
    static (float Falls, Rules.SpaceStory Told, Rules.SpaceResult Result) Foretold(string setup, ulong seed, Action<SpaceHost.Tock> each = null, SpaceChoice made = null)
    {
        string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"); var rules = Rules.SpaceData.Load(data); var scene = made?.Scene(System.IO.Path.Combine(data, "design"), rules, 0) ?? SpaceGroundFile.Scene(System.IO.Path.Combine(data, "design"), setup, rules).Start(0, rules); using var host = new SpaceHost(Rules.SpaceBattle.Create(scene, rules, seed, false, true), 0, Rules.SpaceFight.Enemy(scene, 1, Rules.AdmiralGrade.Normal, seed), true) { Paused = false }; var lead = new Rules.SimpleEnemy(0); var view = host.First; int falls = 0; _beatenAt = [-1, -1];
        while (view.Result == null) { if (Idles) foreach (var o in view.Ships.Where(q => q.Side == 0 && q.Behaviour != Rules.SpaceBehaviour.Passive)) host.Give(Rules.SpaceOrder.Behave(o.Id, Rules.SpaceBehaviour.Passive)); else if (view.Tick > 0) foreach (var o in lead.Think(view)) host.Give(o); host.Work(true); while (host.Next(out var tock)) { view = tock.View; each?.Invoke(tock); if (view.Broken is { } side && _beatenAt[side] < 0) _beatenAt[side] = view.Tick; if (tock.Events.Any(e => e is Rules.ShipDestroyed)) { if (falls == 0) falls = view.Tick; _lastFall = view.Tick; } } } return (falls * SpaceLog.Tenth, view.Result.Winner == 0 ? host.GoodMove : host.Mistake, view.Result);
    }
    /// <summary>The same battle once more: when, in seconds, the longest time begins in which nothing but CIWS holds down the shield of a ship of the player's; -1: never for eight seconds.</summary>
    static float KeptDown(string setup, ulong seed)
    {
        var fired = new Dictionary<int, Rules.GunKind>(); var hits = new Dictionary<int, List<(int Tick, Rules.GunKind Gun)>>(); var since = new Dictionary<int, int>(); int from = -1, most = 79; Foretold(setup, seed, tock =>
        {
            foreach (var e in tock.Events) if (e is Rules.TurnFired t) fired[t.N] = t.Gun; else if (e is Rules.TurnLanded { Hits: > 0 } l && fired.TryGetValue(l.N, out var gun)) { if (!hits.TryGetValue(l.Target, out var those)) hits[l.Target] = those = new(); those.Add((l.Tick, gun)); }
            var v = tock.View; int pause = v.Data.Params.VolleyFire ? v.Data.Params.ShieldPauseVolleyTicks : v.Data.Params.ShieldPauseTicks; foreach (var s in v.Ships.Where(s => s.Side == 0)) if (s is { Shield: <= 0, ShieldBackAt: >= 0 } && hits.TryGetValue(s.Id, out var had) && had.Where(h => v.Tick - h.Tick < pause).ToArray() is { Length: > 0 } late && late.All(h => h.Gun == Rules.GunKind.Ciws)) { since.TryAdd(s.Id, v.Tick); if (v.Tick - since[s.Id] > most) (from, most) = (since[s.Id], v.Tick - since[s.Id]); } else since.Remove(s.Id);
        }); return from < 0 ? -1 : from * SpaceLog.Tenth;
    }
    static int _lastFall; // the tick in which the last ship of the battle that was foretold fell
    static int[] _beatenAt = [-1, -1]; // the tick in which next to nothing was left of a side of that battle for the first time, or -1
    const float EndWaits = 4; static bool Idles => Opt("idle", "0") == "1"; // nobody leads the player's side: battles that are lost

    /// <summary>
    /// The battle stops once by itself when the first enemy comes into sight, and it does not stop again. All ships of the player and the enemies in sight are then in the free part of the picture (59-played-again, point 3), wherever the camera was: as the battle
    /// opened, near or far and turned, or following a ship; then it goes on following. `seeds=FIRST,LAST`; soon=1: from ten seconds before the first sight on, for=SECONDS: so long it is watched afterwards (many fights in a short time)
    /// </summary>
    int _traced1; IEnumerable<int> Contact()
    {
        string setup = _c.Setup; var seeds = Opt("seeds", "1,6").Split(',').Select(int.Parse).ToArray(); for (int seed = seeds[0]; seed <= seeds[1]; seed++)
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { ByHand = Dt, Led = true, Setup = setup, Seed = (ulong)seed, Fought = Opt("soon", "0") == "1" ? Math.Max(1, Sight(setup, (ulong)seed) - 10) : 0 }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 20; i++) yield return 0; Hit(Key.Space); while (_c.Opening) yield return 0; foreach (int i in Wait(0.5f)) yield return i; // from the wide view a battle opens on
            string how = (seed % 3) switch { 0 => "with the Mandate", 1 => "as it opened", _ => "anywhere" }; int with = Own(0); if (seed % 3 == 0) { Hit(Key.Escape); yield return 0; foreach (int i in Choose(with)) yield return i; Hit(_c.KeyOf(with)); } else if (seed % 3 == 2) Over(new Vector3(Any(-3000, 3000), 0, Any(-3000, 3000)), Any(2000, 13000), Any(-180, 180));
            for (int k = 0; k < 3 && _c.Paused; k++) { Hit(Key.Space); yield return 0; yield return 0; yield return 0; } float since = -1; var come = new HashSet<int>(); foreach (int i in Wait(300)) { yield return i; if (!Foes().Any()) { since = -1; come.Clear(); } foreach (int f in Foes()) if (come.Add(f)) since = _now; if (_c.Paused) break; } /* whoever comes just before it stops is to stand there as well: it counts from the last one */ Check("it stops", _c.Paused && since >= 0 && _now - since < 1.3f, $"seed {seed}: stopped {_c.Paused}, {_now - since:0.0} s after the last of {come.Count} enemies came into sight, {_c.Clock:0} s, \"{_c.Helps}\", {string.Join(" / ", _c.News)}");
            var rung = new HashSet<int>(); foreach (int i in Wait(1.7f)) { yield return i; rung.UnionWith(_c.Closing.Keys); } var foes = Foes().ToArray(); foreach (int f in foes) Check("a ring closes onto every new enemy", rung.Contains(f), $"seed {seed}: {View.Ship(f).Class.Name} {f}"); var all = Mine().Concat(foes).ToArray(); float spread = all.Max(a => all.Max(b => _c.Scene.Ships[a].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[b].Flight.Place(_c.Clock)))); if (spread > Fits) { Check("the enemy and one of the player's are in the free part", foes.Any(_c.Whole) && Mine().Any(_c.Whole), $"seed {seed}, camera {how}: {spread:0} m apart"); all = all.Where(_c.Whole).ToArray(); } foreach (int s in all) Check("everybody is in the free part", _c.Whole(s) && _c.Scene.Ships[s].Shown > 0.95f, $"seed {seed}, camera {how}: {_c.Scene.Ships[s].Kind.Name} at {Spot(s)}, {_c.Eye.Across:0} m across");
            if (spread <= Fits) { int big = Mine().MaxBy(i => _c.Log.Ships[i].Length); Check("the hull of his biggest ship is free, between the clock and the buttons", _c.HullFree(big), $"seed {seed}, camera {how}: {_c.Scene.Ships[big].Kind.Name} at {Spot(big)}"); }
            bool Seen1(int m) => _c.Scene.Cam.UnprojectPosition(_c.LeadsTo(m)) is var p && new Rect2(Vector2.Zero, Size).HasPoint(p) && !_c.UnderPanel(p); /* the "?" of its engines, where the arrow would lead, stands in the picture itself */ foreach (int m in _c.Slipped) Check("who has dropped out of the picture has an arrow at its edge, or its \"?\" stands in it", Seen1(_c.MarkOf(m)) ? View.Contacts.Any(c => SpaceLog.Place(c.X, c.Y).DistanceTo(_c.LeadsTo(_c.MarkOf(m))) < 100) : _c.EdgeMarks.Any(e => e.Ship == _c.MarkOf(m)) && _c.WordsOn(_c.MarkOf(m)).EndsWith("out of sight"), $"seed {seed}, camera {how}: {_c.Log.Ships[m].Class}, {_c.WordsOn(_c.MarkOf(m))}"); // (the critic of 28 December)
            foreach (int m in _c.Slipped.Where(m => _c.MarkOf(m) == m)) if (View.Contacts.Any(c => _c.Thought(c) == m)) /* a "?" that may be this one, and not the Wasp beside it (River of Stone, seed 2) */ Check("and the arrow leads to where engines burn now", View.Contacts.Min(c => SpaceLog.Place(c.X, c.Y).DistanceTo(_c.LeadsTo(m))) < 2000, $"seed {seed}: {_c.Log.Ships[m].Class}, {View.Contacts.Min(c => SpaceLog.Place(c.X, c.Y).DistanceTo(_c.LeadsTo(m))):0} m from the nearest");
            GD.Print($"     seed {seed}, camera {how}: {all.Length} ships, {_c.Eye.Across:0} m across, turned {_c.Eye.Turn:0}: {string.Join(", ", all.Select(s => $"{_c.Scene.Ships[s].Kind.Name} {Spot(s)}"))}"); Check("no farther than 15.5 km", _c.Eye.Across <= 15510, $"{_c.Eye.Across:0}"); Middled($"seed {seed}, camera {how}");
            // the picture has moved under a pointer that rests: nothing shows what a click there would do until the pointer has moved (order 140)
            Check("nothing is shown of a click nobody means", _c.Placing == "" && _c.TagSays == "" && !_c.WayShown, $"seed {seed}: \"{_c.Placing}\", \"{_c.TagSays}\", way {_c.WayShown}"); if (seed % 3 == 0) { var free = FreeSpot(); foreach (int i in Go(() => free, 0.2f)) yield return i; foreach (int i in Wait(0.4f)) yield return i; Check("and once it has moved everything is", _c.Placing != "" && _c.TagSays != "", $"seed {seed}: \"{_c.Placing}\", \"{_c.TagSays}\""); }
            if (Opt("shots", "") is { Length: > 0 } shots) { Draws(true); yield return 0; yield return 0; yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{shots}/contact-{seed:00}.png"); Draws(false); }
            Check("the news says it", _c.News.Any(n => n.Contains("in sight")), string.Join(" / ", _c.News)); bool parted = seed % 3 == 0 && foes.All(f => _c.Scene.Ships[f].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[with].Flight.Place(_c.Clock)) > Fits); /* the followed one is so far off that no picture holds both */ var bigs = new Dictionary<int, float>(); var inSight = Foes().ToDictionary(f => f, _ => _c.Clock); var here = Foes().ToHashSet(); bool begun = false, hurt = false; var stood = (_c.Eye.Look, _c.Eye.Across); void Stood() { stood = (_c.Eye.Look, _c.Eye.Across); foreach (int f in Foes().Where(f => !View.Ship(f).Class.Small && _c.InPicture(f))) bigs[f] = 0; } Stood(); string fled = "", unseen = ""; var outs = new Dictionary<int, float>(); Hit(Key.Space); bool again = false, follows = true, second = false, could = foes.All(f => View.Ship(f).Class.Small); int gone = 0, breaker = -1, looks = 0, beside = 0; float met = -1, first = _c.SightStop; bool soon = false, rang = false, dearer = false, aimed = false; var heard = new HashSet<string>(); float stands = -1, came = 0; var worths = Foes().ToDictionary(f => f, f => (View.Ship(f).Class.Worth, At: _c.Clock)); /* it came within five seconds after the first stop: news and a ring, no second stop (the critic of build 30) */ foreach (int i in Wait(F("for", 60)))
            {
                yield return i; foreach (int f in Foes()) { worths.TryAdd(f, (View.Ship(f).Class.Worth, _c.Clock)); if (!here.Contains(f)) inSight[f] = _c.Clock; } here = Foes().ToHashSet(); if (++gone <= 5) continue; foreach (int f in bigs.Keys.ToArray()) if (View.Ship(f) == null) bigs.Remove(f); /* out of sight: nobody can keep that one in the picture. When it comes back the four seconds count */ if (!_c.Paused && _c.Keeps && _c.Wreck < 0) foreach (int f in bigs.Keys.ToArray()) if (View.Ship(f) != null && !_c.InPicture(f) && new Rect2(Vector2.Zero, Size).HasPoint(_c.SeenFrom(stood.Look, stood.Across, f)) && (bigs[f] += Dt) > 1 && fled == "") fled = $"{View.Ship(f).Class.Name} at {Spot(f)} after {_c.Clock:0} s, {_c.Eye.Across:0} m across; the picture has {string.Join(", ", _c.Fight.Select(k => $"{_c.Scene.Ships[k].Kind.Name} {Spot(k)}"))}, and {string.Join(", ", Mine().Select(k => $"the {_c.Scene.Ships[k].Kind.Name} is {_c.Scene.Ships[k].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[f].Flight.Place(_c.Clock)):0} m from it"))}";
                if (gone % 25 == 0) foreach (string line in _c.News.Where(n => n.StartsWith("Engines")).Where(heard.Add).ToArray()) { GD.Print($"     seed {seed}, {_c.Clock:0} s: {line}"); Check("nobody is called unseen who was in sight a moment ago", !line.Contains("Nobody sees") || !View.Marks.Any(m => View.Tick - m.Tick < 100 && line.Contains(Rules.SpaceBattle.SizeOf(m.Class) switch { Rules.ContactSize.Large => "a big ship", Rules.ContactSize.Medium => "a medium ship", _ => "a small ship" })), $"seed {seed}, {_c.Clock:0} s: {line} Seen: {string.Join(", ", View.Marks.Select(m => $"{m.Class.Name} {(View.Tick - m.Tick) / 10} s ago"))}"); }
                if (gone % 25 == 0 && !_c.Paused && Foes().Where(f => new Rect2(Vector2.Zero, Size).HasPoint(Spot(f))).ToArray() is { Length: > 0 } shown) { looks++; if (shown.Any(f => Spot(f).Y < SpaceCommand.TopRow * Size.Y / 810)) { beside++; string of = string.Join(", ", View.Ships.Select(s => $"{s.Class.Name} {(s.Side == _c.Side ? "own" : "enemy")} {Spot(s.Id)}")); GD.Print($"     beside the clock after {_c.Clock:0} s, {_c.Eye.Across:0} m across, the camera {(_c.Keeps ? "keeps" : "does not keep")} {string.Join(" ", _c.Fight.Select(i => _c.Scene.Ships[i].Kind.Name))}: {of}"); } } if (View.Ship(with) != null) follows &= _c.Eye.Follows && _c.Shows(_c.Scene.Ships[with].Flight.Place(_c.Clock));
                if (Opt("trace", "") != "" && ((int)(_c.Clock * 2) != _traced1)) { _traced1 = (int)(_c.Clock * 2); GD.Print($"T {_c.Clock:0.0} {(_c.Paused ? "stands" : "runs")} keeps {_c.Keeps} leads {_c.FightOf} {_c.Seeks} | {string.Join(" ", Foes().Select(i => $"{_c.Log.Ships[i].Class}{(_c.InPicture(i) ? "" : "!")}"))}"); } if (!_c.Paused && _c.Keeps && _c.Wreck < 0) foreach (var f in View.Ships.Where(s => s.Side != _c.Side && !s.Class.Small)) { float far = View.Ships.Where(s => s.Side == _c.Side && !s.Class.Small).Select(s => _c.Scene.Ships[s.Id].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[f.Id].Flight.Place(_c.Clock))).DefaultIfEmpty(1e9f).Min(); outs[f.Id] = far < 7900 && !_c.InPicture(f.Id) && _c.Eye.Across < 15000 ? outs.GetValueOrDefault(f.Id) + Dt : 0; if (outs[f.Id] > 4 && unseen == "") unseen = $"{f.Class.Name} at {Spot(f.Id)} after {_c.Clock:0} s, {far:0} m from a big ship, {_c.Eye.Across:0} m across; the picture has {string.Join(", ", _c.Fight.Select(k => $"{_c.Scene.Ships[k].Kind.Name} {Spot(k)}"))}; it looks {_c.Seeks}"; }
                if (breaker >= 0 && !second && !soon /* one that came within the five seconds has had its line and its ring: whoever comes after it is the second, and stops the battle only when it is worth much more */ && !_c.Paused && View.Ship(breaker) == null) { GD.Print($"     seed {seed}: the {_c.Log.Ships[breaker].Class} was gone again after {_now - met:0.0} s, the next one counts as the first"); come.Remove(breaker); breaker = -1; } // the game does not stop for one that nobody sees any more
                if (could && breaker < 0 && View.Ships.FirstOrDefault(s => s.Side != _c.Side && !s.Class.Small) is { } big) { (breaker, met) = (big.Id, _now); soon = _c.Clock + 0.9f - first < 5; came = _c.Clock; } if (soon && breaker >= 0) { rang |= _c.Closing.ContainsKey(breaker); if (stands < 0 && _c.Clock - came > 0.2f && !_c.News.Any(n => n.Contains(_c.Log.Ships[breaker].Class) && n.EndsWith("in sight"))) stands = _c.Clock - came; } come.RemoveWhere(f => View.Ship(f) == null); /* whoever goes and comes back is the last that came, too */ foreach (int f in Foes()) if (come.Add(f) && !second) met = _now; if (!_c.Paused) continue; if (second || soon || breaker < 0)
                {
                    // once in a battle for the first of the ships he came to stop, whoever was seen before it (Out of the Dust, 27 December)
                    if (!aimed && View.Scene.Task is { Kind: Rules.SpaceTaskKind.Escort } want && want.Side != _c.Side && want.Ships.Where(f => View.Ship(f) != null && _c.Helps.StartsWith($"The {View.Ship(f).Class.Name} is in sight")).DefaultIfEmpty(-1).First() is >= 0 and int prey)
                    {
                        aimed = true; bool ringed = false; foreach (int k in Wait(1.7f)) { yield return k; ringed |= _c.Closing.ContainsKey(prey); } Check("it waits for the ship he came to stop, and shows it", _c.InPicture(prey) && ringed && _c.Clock - first >= 5, $"seed {seed}: {_c.Helps}, at {Spot(prey)}, ring {ringed}, {_c.Clock - first:0.0} s after the first stop"); Stood(); Hit(Key.Space); yield return 0; yield return 0; continue;
                    }
                    // once in a battle when one of theirs begins to take the place he guards (#1097; Among the Dead, seed 2)
                    if (!begun && View.Scene.Task is { Kind: Rules.SpaceTaskKind.Hold } guards && guards.Side == _c.Side && (_c.Helps.Contains(" is lost in ") || _c.Helps.Contains("They are taking "))) { begun = true; Hit(Key.Space); yield return 0; yield return 0; continue; }
                    // and once when somebody does harm to the ship he brings home (The Convoy; order 223)
                    if (!hurt && View.Scene.Task is { Kind: Rules.SpaceTaskKind.Escort } brings && brings.Side == _c.Side && _c.Helps.Contains(" at your ") && brings.Ships.Any(w => View.Ship(w) is { } ward && _c.Helps.Contains($" at your {ward.Class.Name}"))) { hurt = true; Hit(Key.Space); yield return 0; yield return 0; continue; }
                    // once more in a battle for one that is worth at least half as much again as the dearest seen before him (the Admiral, 27 December, 04:49); any other stop is without a reason
                    var dear = Foes().Where(f => Names1(_c.Helps, View.Ship(f).Class.Name) && _c.Clock - inSight[f] < 2.5f /* 0.9 s after it, or a little later when somebody else came in between and the stop names the dearer one (Among the Dead, seed 1). Since it is in sight, and not since it was seen for half a second and was gone again before the battle could stop for it */).OrderByDescending(f => worths[f].Worth).DefaultIfEmpty(-1).First(); int before = worths.Where(w => dear >= 0 && w.Key != dear && w.Value.At <= worths[dear].At).Select(w => w.Value.Worth).DefaultIfEmpty(0).Max(); if (dearer || dear < 0 || before == 0 || worths[dear].Worth * 100 < before * 150) { if (!again) GD.Print($"     seed {seed}, {_c.Clock:0} s: it stopped again: {_c.Helps}, {_c.Clock - first:0.0} s after the first, dearer {dearer}, worth {worths.GetValueOrDefault(dear).Worth} after {before}; seen: {string.Join(", ", Foes().Select(f => $"{View.Ship(f).Class.Name} {_c.Clock - worths[f].At:0.0} s ago, in sight for {_c.Clock - inSight[f]:0.0} s"))}"); again = true; continue; }
                    dearer = true; if (seed % 3 == 0 && View.Ship(with) != null) { var apart = (_c.Scene.Ships[dear].Flight.Place(_c.Clock) - _c.Scene.Ships[with].Flight.Place(_c.Clock)).Rotated(Vector3.Up, Mathf.DegToRad(-_c.Eye.Turn)); parted |= apart.Length() > Fits || Math.Abs(apart.Z) > 6900; } /* here too: no picture holds both, one above the other even less, and the fight goes first */ bool rings = false; foreach (int k in Wait(1.7f)) { yield return k; rings |= _c.Closing.ContainsKey(dear); } Check("it waits once more for one that is worth much more, and shows it", _c.HullFree(dear) /* its ring may touch the strip of ships beside the clock when the Edict is to be in the picture too */ && rings && _c.Clock - first >= 5, $"seed {seed}: {_c.Helps}, {worths[dear].Worth} after {before}, at {Spot(dear)}, ring {rings}, {_c.Clock - first:0.0} s after the first stop"); int most1 = Mine().MaxBy(i => _c.Log.Ships[i].Length); Check("nor does his biggest ship lie under a panel then", _c.MostlyFree(most1) || !_c.GetViewportRect().HasPoint(Spot(most1)) /* outside it has its mark at the edge */, $"seed {seed}: {View.Ship(most1)?.Class.Name} at {Spot(most1)}, {_c.Eye.Across:0} m across"); GD.Print($"     seed {seed}: once more for the {View.Ship(dear)?.Class.Name}, {worths[dear].Worth} after {before}, {_c.Clock - first:0.0} s after the first stop");
                    if (Opt("shots", "") is { Length: > 0 } three) { Draws(true); for (int k = 0; k < 3; k++) yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{three}/contact-{seed:00}-c.png"); Draws(false); } Stood(); Hit(Key.Space); yield return 0; yield return 0; continue;
                }
                // the first one that can break a shield: the battle waits once more, says so, shows it and closes a ring onto it (65-first-fight-without-fighters, C8)
                second = true; string says = _c.Helps; float waited = _now - met; bool ring = false; breaker = View.Ships.FirstOrDefault(b => b.Side != _c.Side && !b.Class.Small && Names1(says, b.Class.Name))?.Id ?? breaker; /* two big ones in the same second: the one that the clock names */ foreach (int k in Wait(1.7f)) { yield return k; ring |= _c.Closing.ContainsKey(breaker); } string name = View.Ship(breaker)?.Class.Name; Check("it waits again for the first that can break a shield", waited < 1.3f && Names1(says, name) && says.EndsWith(" in sight. Space goes on"), $"seed {seed}: {waited:0.0} s after the last that came, \"{says}\"");
                Check("and shows it", _c.Whole(breaker) && ring, $"seed {seed}: {Spot(breaker)}, {_c.Eye.Across:0} m across, ring {ring}"); Middled($"seed {seed}, the second time"); if (Opt("shots", "") is { Length: > 0 } two) { Draws(true); for (int k = 0; k < 3; k++) yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{two}/contact-{seed:00}-b.png"); Draws(false); } Stood(); Hit(Key.Space); yield return 0; yield return 0;
            }
            if (outs.Count > 0) Check("a big enemy nearer than 8 km is in the picture after 4 s at the most", unseen == "", $"seed {seed}: {unseen}"); if (bigs.Count > 0) Check("no big enemy leaves the picture because the view moves away from it", fled == "", $"seed {seed}: {fled}");
            GD.Print($"     seed {seed}, the minute after it: in {beside} of {looks} looks an enemy beside the clock"); Check("and not without a reason", !again, $"seed {seed}: it stopped again"); if (could && breaker >= 0 && _now - met > 1.5f) if (soon) Check("it has its ring, and its line for eight seconds", rang && (stands < 0 || stands >= 7.8f), $"seed {seed}: the {_c.Log.Ships[breaker].Class}, ring {rang}, line {stands:0.0} s"); if (could && breaker >= 0 && _now - met > 1.5f) Check("it did wait for it, unless it had just stopped", second != soon, $"seed {seed}"); if (seed % 3 == 0 && !parted) Check("it goes on following", follows, $"seed {seed}: follows {_c.Eye.Follows}");
        }
    }

    /// <summary>A stranger sees who stands against whom (order 140): the middle of all ships in sight is no farther than a fifth of the picture's width from the picture's middle, and no enemy stands beside the clock. The rows of both fleets, the clock and the two lines under it reach down to <see cref="SpaceCommand.TopRow"/>.</summary>
    void Middled(string where)
    {
        var all = Mine().Concat(Foes()).ToArray(); if (all.Length == 0 || !Foes().Any()) return; if (all.Max(a => all.Max(b => _c.Scene.Ships[a].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[b].Flight.Place(_c.Clock)))) > Fits) all = all.Where(_c.Whole).ToArray(); if (all.Length == 0) return; var mean = all.Aggregate(Vector2.Zero, (sum, i) => sum + Spot(i)) / all.Length; float off = mean.DistanceTo(Size / 2) / Size.X, top = SpaceCommand.TopRow * Size.Y / 810, highest = all.Where(i => !Mine().Contains(i)).Select(f => Spot(f).Y).DefaultIfEmpty(Size.Y).Min();
        GD.Print($"     {where}: the middle of the fight is {off * 100:0} hundredths of the width off, the highest enemy at {highest / Size.Y * 810:0} of 810, {_c.Eye.Across:0} m across, {all.Length} ships, found in {_c.MeetMs:0.0} ms"); Check("the fight is in the middle of the picture", off <= SpaceCommand.OffMiddle + 0.01f, $"{where}: {off:0.00} of the width, {_c.Eye.Across:0} m across"); Check("no enemy stands beside the clock", highest >= top, $"{where}: at {highest:0}, the row ends at {top:0}");
    }
    const float Fits = 7500; // metres: ships that are farther apart do not go into one picture, whichever way they lie

    /// <summary>Every enemy out of sight has words of its own or shares them, no words lie on others, and its name is gone.</summary>
    void Lost()
    {
        var words = _c.LostWords.ToArray(); Check("words for the lost ones do not touch", words.All(a => words.All(b => ReferenceEquals(a.Ships, b.Ships) || !a.Box.Intersects(b.Box))), string.Join(" / ", words.Select(w => $"{w.Text} {w.Box}"))); Check("words for the lost ones keep off seconds and names of guns", !words.Any(w => _c.Others.Any(o => o.Box.Intersects(w.Box))), string.Join(" / ", words.Select(w => $"{w.Text} {w.Box}")) + " and " + string.Join(" / ", _c.Others.Select(o => $"{o.Text} {o.Box}"))); Check("words for the lost ones keep off the line of help", _c.Helps == "" || !words.Any(w => _c.HelpBox.Intersects(w.Box)), string.Join(" / ", words.Select(w => $"{w.Text} {w.Box}")) + $" and {_c.HelpBox}"); Check("words for the lost ones keep off names", !words.Any(w => _c.NamesAt.Any(n => n.Intersects(w.Box))), string.Join(" / ", words.Select(w => $"{w.Text} {w.Box}")) + " and names " + string.Join(" ", _c.NamesAt)); foreach (var o in _c.Others.Where(o => o.Text.Length == 1)) Check("the attackers' number keeps off names", !_c.NamesAt.Any(n => n.HasPoint(o.Box.GetCenter())), $"{o.Text} {o.Box} and names {string.Join(" ", _c.NamesAt)}"); bool alone = words.Length > 0 && words.Any(w => w.Ships.Length == 1 && _c.Scene.Cam.UnprojectPosition(SpaceLog.Place(View.Marks.First(m => m.Id == w.Ships[0]).Motion.Xmm, View.Marks.First(m => m.Id == w.Ships[0]).Motion.Ymm)).DistanceTo(_at) < 400);
        foreach (var m in View.Marks) { Check("a lost ship has no name", !_c.NamesSeen.Contains(m.Id), $"{m.Class.Name} {m.Id}"); var on = _c.Scene.Cam.UnprojectPosition(SpaceLog.Place(m.Motion.Xmm, m.Motion.Ymm)); if (!_c.Scene.Ships[m.Id].Node.Visible && !alone && Rim(on) > 1) { int said = words.Count(w => w.Ships.Contains(m.Id)); _lostOnes++; if (said == 0) _wordless++; Check("no lost one has words twice", said < 2, $"{m.Class.Name} {m.Id}: {string.Join(" / ", words.Select(w => w.Text))}"); } } // with the pointer on one of them only that one's own words stand there
    }
    /// <summary>A made-up wing in the middle of a fight (62-work-order-one-fighter, points 5, 8 and 9): it comes out one after the other through the bow; every fighter answers 14 points around it from 3 to 15 km across and from all sides, and not farther out; a ship under the pointer goes first;
    /// a burst is 5 to 7 dots, and torpedoes go in pairs, one right after the other.</summary>
    IEnumerable<int> Winged()
    {
        Hit(Key.Escape); Hit(Key.Space); yield return 0; int foe = Array.FindIndex(_c.Scene.Ships.ToArray(), s => s.Kind.Name == "Rake");
        for (int n = 0; n < 400 && View.Result == null && (_c.Scene.Ships[foe].Flight.Shield(_c.Clock) > 0 || _c.Scene.Ships[foe].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[Own(0)].Flight.Place(_c.Clock)) > 6000); n++) { if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; } // torpedoes go only for a ship whose shield is down, and from near by; when that is so changes with every rule
        float began = _c.Clock; var made = new SpaceMadeUpWing(_c.Scene, Own(0), foe, -1, began + 0.5f, "Sickle", "Gleaner", "Thresher", "Thresher", "Winnower", "Winnower"); var all = made.Squadrons; int first = 0, ships = 0;
        for (int n = 0; n < 130 || n < 260 && !all.Any(q => q.Torpedoes.Count > 0); n++)
        {
            if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(n < 12 ? 0.3f : 0.2f)) { yield return i; Bow(); } if (n < 12) continue; Hit(Key.Space); yield return 0; yield return 0; yield return 0; var here = all.Where(q => q.Flies(_c.Clock)).ToArray(); if (here.Length == 0) break;
            var q = here[n % here.Length]; bool onto = n % 5 == 4; if (onto && here.MinBy(o => On(o).DistanceTo(Spot(foe))) is { } near) q = near; Over(q.Way(_c.Clock) with { Y = 0 } + new Vector3(Any(-0.25f, 0.25f), 0, Any(-0.12f, 0.12f)) * 8000, new[] { 3000, 5500, 8000, 15000 }[n / 3 % 4], Any(-180, 180)); foreach (int i in Wait(0.1f)) yield return i;
            foreach (bool inside in new[] { true, false }) for (int k = 0; k < 4; k++)
            {
                float half = q.Drawn / 2 * Size.X / _c.Eye.Across, points = Size.X / 1280, room = Math.Max(14 * points, half); var p = On(q) + Vector2.FromAngle(Any(0, Mathf.Tau)) * (inside ? Any(0, 14 * points - 0.5f) : Any(room * 1.12f + 2, room * 1.6f + 4)); if (!Clear(p)) continue; foreach (int i in Go(() => p, 0.05f)) yield return i; yield return 0; int ship = _c.Nearest(p); var under = here.MinBy(o => On(o).DistanceTo(p)); string where = $"{p.DistanceTo(On(q)) / points:0.0} points from a {q.Kind.Name}, {_c.Eye.Across:0} m across: {_c.Fighter?.Kind.Name ?? "nobody"}, ship {ship}, handle {_c.Grips(p)}, at {p}, marks {string.Join(" ", _c.EdgeMarks.Select(e => e.Box))}, news {string.Join(" ", _c.NewsLines.Where(l => l.Ship >= 0).Select(l => l.Box))}";
                if (_c.NewsLines.Any(l => l.Ship >= 0 && l.Box.HasPoint(p)) || _c.EdgeMarks.Any(e => e.Box.Grow(6 * Size.Y / 810).HasPoint(p))) Check("a mark or a line of news over it goes first", _c.Fighter == null, where); else if (ship >= 0) { ships++; Check("a ship under the pointer goes first", _c.Fighter == null, where); } else if (inside) Check("it answers 14 points around it", _c.Fighter == under, where); else if (under == q) Check("and not farther out", _c.Fighter == null, where);
            }
        }
        Check("a ship and a fighter lay under the pointer together", ships > 3, $"{ships} times"); for (int i = 0; i < all.Count; i++) { if (i > 0) Check("one comes out after the other", Math.Abs(all[i].Since - all[i - 1].Since - 0.5f) < 0.01f, $"{all[i].Since - all[i - 1].Since:0.00} s"); var t = all[i].Torpedoes.GroupBy(o => o.At).OrderBy(g => g.Key).ToArray(); if (t.Length > 0) Check("torpedoes in pairs, one right after the other", t.All(g => g.Count() == 2 && g.Sum(o => o.Side) == 0) && t.Zip(t.Skip(1)).All(g => g.Second.Key - g.First.Key < 0.3f), string.Join(" ", t.Select(g => $"{g.Key:0.00}x{g.Count()}"))); }
        Check("torpedoes were dropped", all.Any(q => q.Torpedoes.Count > 0), "none");
        Vector2 On(SpaceSquadron q) => _c.Scene.Cam.UnprojectPosition(q.Way(_c.Clock));
        void Bow()
        {
            foreach (var q in all) foreach (var b in q.Fired(_c.Clock)) Check("a burst is 5 to 7 dots", b.Dots is >= 5 and <= 7, $"{b.Dots}"); for (; first < all.Count && _c.Clock >= all[first].Since + 0.3f; first++) { var q = all[first]; float t = q.Since + 0.3f; var (bow, way) = made.Bow(t); var from = q.Way(t); Check("through the bow", (from - bow).Cross(way).Length() < 25 && Math.Abs((from - bow).Dot(way)) < 150 && q.Nose(t).Dot(way) > 0.98f, $"{q.Kind.Name}: {(from - bow).Cross(way).Length():0} m beside its middle, {(from - bow).Dot(way):0} m ahead of it"); }
        }
    }
    IEnumerable<Vector2> Ringed(int ship) { var at = _c.Scene.Ships[ship].Flight.Place(_c.Clock); float r = _c.Scene.Ships[ship].Long * 0.6f; return Enumerable.Range(0, 72).SelectMany(i => new[] { 1, 0.5f, 0 }.Select(f => _c.Scene.Cam.UnprojectPosition(at + new Vector3(MathF.Cos(i * Mathf.Tau / 72), 0, MathF.Sin(i * Mathf.Tau / 72)) * (r * f)))); }
    float Rim(Vector2 p) => Math.Min(Math.Min(p.X, p.Y), Math.Min(Size.X - p.X, Size.Y - p.Y));

    float _minds = -9; int _mindsTo = 1;
    /// <summary>The next picture, with a finger on the pad every two seconds: the view stays the player's. A hand that rests for five seconds over empty space gives it back to the game (the Admiral, 26 December, 15:21), and then the wreck is in the picture and needs no mark.</summary>
    IEnumerable<int> Mind() { if (Math.Abs(_now - _minds) < 2) { yield return 0; yield break; } _minds = _now; _mindsTo = -_mindsTo; foreach (int i in Pan(new Vector2(_mindsTo * 8 /* less than two hundredths of the picture's width is a tap that slipped, and no hand */, 0), Dt * 1.5f)) yield return i; }

    /// <summary>A ship dies where the camera does not look (59-played-again, point 2): its mark says so for eight seconds; a click on the mark or on the line of news brings the camera to the wreck. Four battles from `seed=N` on, those that the first death does not end.</summary>
    IEnumerable<int> Fallen()
    {
        int seed = (int)F("seed", 1), many = 0; for (; many < 4; seed++)
        {
            var (falls, ends, _) = Fate("first", (ulong)seed); if (ends - falls < 15) { GD.Print($"     seed {seed}: the first ship to die ends the battle, not used"); continue; }
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Fought = falls - 5, Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; Hit(Key.Escape);
            var mid = Middle(); Over(mid.Length() < 500 ? new Vector3(6000, 0, 0) : mid.Normalized() * -4500, 2600, 0); Hit(Key.Space); for (int n = 0; n < 8 / Dt && _c.Fell.Count == 0; n++) yield return 0; Check("a ship dies out of the picture", _c.Fell.Count > 0, $"seed {seed}: it should at {falls:0.0} s"); if (_c.Fell.Count == 0) { many++; continue; }
            int ship = _c.Fell.Keys.First(); bool mine = !_c.Scene.Ships[ship].You; string words = _c.WordsOn(ship); yield return 0; yield return 0; bool Marked() => _c.EdgeMarks.Any(e => e.Ship == ship); Vector2 On() => _c.EdgeMarks.Where(e => e.Ship == ship).Select(e => e.At).DefaultIfEmpty(_at).First(); Vector2 Line() => _c.NewsLines.Where(l => l.Ship == ship).Select(l => l.Box.GetCenter()).DefaultIfEmpty(_at).First();
            Check("it has a mark", Marked() && words.EndsWith(mine ? "destroyed" : "lost"), $"seed {seed}, ship {ship}: {words}, marked {Marked()}"); bool byMark = many++ % 2 == 1; if (!byMark) { while (Marked() && _c.Clock - _c.Fell[ship] < 12) foreach (int i in Mind()) yield return i; float stood = _c.Clock - _c.Fell[ship]; Check("for eight seconds", stood is > 7.8f and < 8.3f, $"seed {seed}: {stood:0.0} s, {(View.Result != null ? "the battle is over" : _c.InPicture(ship) ? "the wreck is in the picture" : "it is still outside")}, {(_c.Keeps ? "the camera is the game's" : "the view is the player's")}, {(_c.LeansTo >= 0 ? $"it leans to the {_c.Log.Ships[_c.LeansTo].Class}" : "")}, {_c.Eye.Across:0} m across"); } else foreach (int i in Wait(2)) yield return i;
            int given = _c.Given; foreach (int i in Go(byMark ? On : Line, 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; Check("a two-finger tap there orders nothing", _c.Given == given, $"seed {seed}: {_c.Given - given} orders"); foreach (int i in Go(byMark ? On : Line, 0.1f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; foreach (int i in Wait(1.4f)) yield return i; Check(byMark ? "a click on the mark goes to the wreck" : "a click on the news goes to the wreck", _c.Shows(_c.Scene.Ships[ship].Flight.Place(_c.Clock)) && !Marked(), $"seed {seed}: the wreck is at {Spot(ship)}");
            // a line of news stays while the pointer is on it, and a click that comes just too late does nothing (64-played-a-third-time, point 3)
            if (View.Result != null || !_c.NewsLines.Any()) continue; var line = _c.NewsLines.Last(); int row = _c.NewsLines.Count() - 1; string text = _c.News[row]; var on = line.Box.GetCenter(); foreach (int i in Go(() => on, 0.1f)) yield return i; bool still = true; for (int i = 0; i < 14 / Dt && View.Result == null; i++) { yield return 0; still &= _c.News.Length > row && _c.News[row] == text; } if (View.Result != null) continue; Check("a line under the pointer stays", still, $"seed {seed}: {text}");
            foreach (int i in Go(() => on + new Vector2(0, 300), 0.1f)) yield return i; for (int i = 0; i < 20 / Dt && _c.News.Contains(text) && View.Result == null; i++) foreach (int k in Mind()) yield return k; if (View.Result != null || _c.NewsLines.Any(l => l.Box.HasPoint(on))) continue; Check("it goes when the pointer has left", !_c.News.Contains(text), $"seed {seed}: {text}"); foreach (int i in Choose(Own(0))) yield return i; var looks = _c.Eye.Aims; foreach (int i in Go(() => on, 0)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; Check("a click on a line that has just gone does nothing", _c.Chosen.Count == 1 && _c.Eye.Aims.DistanceTo(looks) < 1, $"seed {seed}: chosen {_c.Chosen.Count}, the camera goes {_c.Eye.Aims.DistanceTo(looks):0} m away");
        }
    }

    /// <summary>
    /// The way in: once nobody touches anything, then a key, a click, a tap and both gestures at any moment of it. It shows the player's ships, then every place where enemies come out of the Deep, the biggest ship's first. However it ends, the camera ends in the same place,
    /// from where every ship of the player's and every one of those places can be seen (65-first-fight-without-fighters, C1 and C2), and what skipped it has done nothing else.
    /// part=view [fights=a,b]: only untouched, from the side that the list gives the player, and no ship of his may stand half in the shade of a panel; also where nobody is known yet and nothing flies.
    /// </summary>
    IEnumerable<int> Opened() { if (Opt("part", "") == "place") { foreach (string f in Opt("fights", _c.Setup).Split(',')) foreach (int i in PlaceFirst(f)) yield return i; yield break; } foreach (string f in Opt("fights", _c.Setup).Split(',')) foreach (int i in Opened(f)) yield return i; }
    /// <summary>Order 188, a place shows itself before the fight: --space-trial open part=place fights=thunderheads,night-shift. For two seconds its best side, without a name, a ring or a line; then in one calm move to the very view the fight opens with anyway. A key, a click or two fingers end it at once.</summary>
    IEnumerable<int> PlaceFirst(string setup)
    {
        SpaceCommand.AsListed = true; ulong start = _c.Start; IEnumerable<int> New(bool shows) { RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Opens = true, ShowsPlaces = shows, ByHand = Dt, Setup = setup, Start = start, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; }
        foreach (int i in New(false)) yield return i; while (_c.Opening) yield return 0; var last = (_c.Eye.Aims, _c.Eye.Wanted, Turn: _c.Eye.Turns); bool Home1() => _c.Eye.Aims.DistanceTo(last.Aims) < last.Wanted * 0.01f && Math.Abs(_c.Eye.Wanted / last.Wanted - 1) < 0.01f && Math.Abs(Mathf.Wrap(_c.Eye.Turns - last.Turn, -180, 180)) < 0.1f && _c.Eye.Heading == SpaceLook.Slant;
        foreach (string how in new[] { "nobody touches it", "a key", "click", "slide" })
        {
            foreach (int i in New(true)) yield return i; float took = 0, bare = 0, turned = 0, fastest = 0, lastShot = 0, was = _c.Eye.Turn; bool shot = false, late = false; string drawn = ""; float free = float.PositiveInfinity; void Rocks1() { var eye = _c.Scene.Cam.GlobalPosition; foreach (var r in View.Scene.RockCircles) free = Math.Min(free, eye.DistanceTo(SpaceLog.Place(r.X, r.Y) with { Y = 0 }) - r.R / 1000f); } Check("the place shows itself first", _c.PlaceStands, setup); if (!_c.PlaceStands) yield break; float from = _c.Eye.Slant;
            if (how[0] == 'n') while (_c.Opening && took < 20) { Rocks1(); if (took > 1 && !shot) { shot = true; Draws(true); yield return 0; took += Dt; foreach (int i in Keep($"place-{setup}-1")) yield return i; } if (_c.PlaceStands) { bare += Dt; late |= _c.Eye.Rides; if (took > 0.2f && drawn == "") drawn = _c.Overlaid; } if (Opt("way", "") != "" && !_c.PlaceStands && took < 6 && took - lastShot > 0.4f) { lastShot = took; foreach (int i in Keep($"place-{setup}-way{(int)(took * 10):00}")) yield return i; was = _c.Eye.Turn; /* a picture of its own takes three more steps */ } float turn = _c.Eye.Turn; fastest = Math.Max(fastest, Math.Abs(turn - was) / Dt); turned += Math.Abs(turn - was); was = turn; if (bare > 0 && !_c.PlaceStands && _c.Bareness < 0.5f && shot && !File1($"place-{setup}-2")) { foreach (int i in Keep($"place-{setup}-2")) yield return i; was = _c.Eye.Turn; } yield return 0; took += Dt; }
            else { foreach (int i in Wait(0.6f)) yield return i; if (how == "a key") Hit(Key.Space); else if (how == "click") foreach (int i in Click(MouseButton.Left)) yield return i; else foreach (int i in Pan(new Vector2(12, 8), 0.2f)) yield return i; while (_c.Opening && took < 9) { yield return 0; took += Dt; } }
            foreach (int i in Wait(0.5f)) yield return i; Check("it ends in the very view the fight opens with", Home1(), $"{setup}, {how}: {_c.Eye.Aims:0} {_c.Eye.Wanted:0} {_c.Eye.Turns:0}, else {last.Aims:0} {last.Wanted:0} {last.Turn:0}"); Check("names and rings are back", _c.Bareness == 0 && _c.Scene.NamedBy == 1, $"{setup}, {how}: {_c.Bareness:0.00}");
            if (how[0] == 'n') { Check("two seconds, and it stands still", bare is > 1.8f and < 2.3f && !late, $"{setup}: {bare:0.0} s"); Check("never through a rock", free > 1000, $"{setup}: {free:0} m from the nearest"); Check(_c.Fetches ? "its ring and its name are drawn over it" : "nothing is drawn over it meanwhile", _c.Fetches ? drawn.Contains("dotted rings") : drawn == "", $"{setup}: {drawn}"); Check("a calm move", fastest < 70, $"{setup}: {fastest:0} degrees a second"); GD.Print($"     {setup}: {bare:0.0} s from {from:0} degrees high, {turned:0} degrees round, {fastest:0} a second at most, {free:0} m from the nearest rock, over after {took:0.0} s"); foreach (int i in Keep($"place-{setup}-3")) yield return i; Draws(false); }
            else Check("it is over at once", took < 0.9f && _c.Paused, $"{setup}, {how}: {took:0.0} s, stands {_c.Paused}");
        }
    }
    readonly HashSet<string> _kept1 = new(); bool File1(string name) => !_kept1.Add(name);
    IEnumerable<int> Opened(string setup)
    {
        ulong start = _c.Start; SpaceCommand.AsListed = Opt("part", "") == "view"; /* from the side that the list gives the player */ IEnumerable<int> New() { RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Opens = true, ByHand = Dt, Setup = setup, Start = start, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; yield return 0; }
        (Vector3 Look, float Across)? home = null; float lasts = 0; foreach (string how in Opt("part", "") == "view" ? new[] { "nobody touches it" } : new[] { "nobody touches it", "space bar", "Escape", "a letter", "a number", "a number and then another", "Cmd or Ctrl and A", "Tab", "the space bar, twice", "click", "two-finger tap", "slide", "pinch" }) for (int n = 0; n < (how[0] == 'n' ? 1 : 2); n++)
        {
            foreach (int i in New()) yield return i; if (Opt("part", "") == "view" && !_c.Opening) { Draws(true); foreach (int i in Wait(0.5f)) yield return i; foreach (int i in Mine()) { Check("every ship of the player's is in the last view", _c.Whole(i), $"{setup}: {_c.Scene.Ships[i].Kind.Name}, {_c.Eye.Across:0} m across"); Check("and none half gone in the shade beside a panel", !_c.Shades().Any(q => q.Intersects(HullBox(i))) && _c.HullFree(i), $"{setup}: {_c.Scene.Ships[i].Kind.Name} at {Spot(i):0}, {_c.Eye.Across:0} m across, shades {string.Join(" ", _c.Shades())}"); } PlaceSeen(setup); GD.Print($"     {setup}: nobody seen yet, {_c.Eye.Across:0} m across"); foreach (int i in Keep($"open-{setup}")) yield return i; yield break; } var chosen = _c.Chosen.ToArray(); var foes = View.Marks.Select(m => m.Id).ToArray(); var whole = foes.ToDictionary(f => f, _ => -1f); var named = new HashSet<int>(); bool counts = n == 1 && how is "space bar" or "Escape" or "a letter" or "a number" or "Cmd or Ctrl and A" or "Tab"; /* pressed while the view flies home: then the key does what it says */ float at = how[0] == 'n' ? 0 : n == 1 ? Any(lasts - 1.2f, lasts - 0.25f) : Any(0.05f, lasts - 1.6f), took = 0, ours = -1; Check("it begins", _c.Opening, how); if (how[0] != 'n') { foreach (int i in Wait(at)) yield return i; } var p = new Vector2(Any(40, Size.X - 40), Any(90, Size.Y - 90)); foreach (int i in Go(() => p, 0.01f)) yield return i;
            switch (how) { case "space bar": Check("the view flies home", _c.FliesHome == counts, $"{at:0.0} of {lasts:0.0} s"); Hit(Key.Space); break; case "Escape": Hit(Key.Escape); break; case "a letter": Hit(Key.O); break; case "a number": Hit(Key.Key2); break; case "Cmd or Ctrl and A": (_ctrl, _cmd) = Any(0, 1) < 0.5f ? (true, false) : (false, true); Hit(Key.A); _ctrl = _cmd = false; break; case "Tab": Hit(Key.Tab); break; case "the space bar, twice": Hit(Key.Space); foreach (int i in Wait(0.2f)) yield return i; Hit(Key.Space); break; case "a number and then another": Hit(Key.Key1); foreach (int i in Wait(0.2f)) yield return i; Hit(Key.Key2); break; case "click": foreach (int i in Click(MouseButton.Left)) yield return i; break; case "two-finger tap": foreach (int i in Click(MouseButton.Right)) yield return i; break; case "slide": foreach (int i in Pan(new Vector2(12, 8), 0.2f)) yield return i; break; case "pinch": foreach (int i in Pinch(1.4f, 0.2f)) yield return i; break; }
            while (_c.Opening && took < 9)
            {
                yield return 0; took += Dt; if (how[0] != 'n') continue; named.UnionWith(_c.NamesSeen); if (ours < 0 && Mine().All(i => _c.Shows(_c.Scene.Ships[i].Node.Position))) ours = took;
                foreach (int f in foes) if (whole[f] < 0 && _c.Scene.Ships[f] is { } s && s.Node.Visible && s.Shown > 0.99f && _c.Eye.Across < 11000 && _c.Shows(s.Node.Position)) whole[f] = took;
            }
            if (how[0] == 'n')
            {
                lasts = took; string when = $"ours {ours:0.0} s, {string.Join(", ", foes.Select(f => $"{_c.Scene.Ships[f].Kind.Name} {whole[f]:0.0} s"))}"; GD.Print($"     {setup}: {when}, over after {took:0.0} s"); Check("the player's ships come first", ours is >= 0 and < 0.3f, when); Check("every enemy stands in the picture, whole", whole.Values.All(w => w > 0), when); Check("and every kind of them has its name there", foes.All(f => foes.Any(g => named.Contains(g) && _c.Log.Ships[g].Class == _c.Log.Ships[f].Class)), $"{setup}: named {string.Join(", ", foes.Where(named.Contains).Select(f => _c.Log.Ships[f].Class))} of {when}");
                Check("the biggest one's place comes first", whole.Values.Min() == whole[foes.MaxBy(f => _c.Scene.Ships[f].Long)], when); Check("it takes 5 to 7 seconds", took is > 5 and < 7, $"{took:0.0} s");
            }
            else Check($"{how}: over in 0.8 s", took < 0.8f, $"{took:0.00} s, {at:0.0} s after the start");
            yield return 0; yield return 0; yield return 0;
            if (counts || how == "a number and then another")
            {
                foreach (int i in Wait(0.3f)) yield return i; var second = Mine().ElementAt(1); Check("a key counts while the view flies home", how switch { "space bar" => !_c.Paused, "Escape" => _c.Chosen.Count == 0, "a letter" => Math.Abs(_c.Eye.Wanted - _c.Eye.Whole.Across) < 1, "Cmd or Ctrl and A" => _c.Chosen.Count == Mine().Count(), "Tab" => _c.Chosen.SequenceEqual([Mine().Where(i => i > chosen[0]).Concat(Mine().Where(i => i <= chosen[0])).First(i => View.Ship(i).Order == null && View.Scene.Ships[i].Escorts is not >= 0)]) /* the next one that has nothing to do */, _ => _c.Chosen.SequenceEqual([second]) }, $"{how}, {at:0.0} of {lasts:0.0} s: paused {_c.Paused}, page {_c.Reading}, chosen {string.Join(",", _c.Chosen)}, {_c.Eye.Wanted:0} m of {_c.Eye.Whole.Across:0}"); continue;
            }
            home ??= (_c.Eye.Look, _c.Eye.Across); Check("the camera ends in the same place", _c.Eye.Look.DistanceTo(home.Value.Look) < 1 && Math.Abs(_c.Eye.Across - home.Value.Across) < 1, $"{how}: {_c.Eye.Look}, {_c.Eye.Across:0} m across instead of {home}"); Check("nothing else has happened", _c.Paused && View.Tick == 0 && _c.Given == 0 && !_c.Reading && _c.Chosen.SequenceEqual(chosen), $"{how}: tick {View.Tick}, {_c.Given} orders, chosen {string.Join(",", _c.Chosen)}, page {_c.Reading}");
            foreach (int i in Mine()) { Check("every ship of the player's is in the last view", _c.Whole(i), $"{how}: {_c.Scene.Ships[i].Kind.Name}, {_c.Eye.Across:0} m across"); if (how[0] == 'n') Check("and none half gone in the shade beside a panel", !_c.Shades().Any(q => q.Intersects(HullBox(i))) && _c.HullFree(i), $"{setup}: {_c.Scene.Ships[i].Kind.Name} at {Spot(i):0}, {_c.Eye.Across:0} m across, shades {string.Join(" ", _c.Shades())}"); } if (how[0] == 'n') { foreach (int i in Keep($"open-{setup}")) yield return i; foreach (var m in View.Marks) if (_c.TooShort(m.Id)) Check("where its outline is only a few points long its icon stands", _c.MarkIcons.ContainsKey(m.Id), $"{setup}: {m.Class.Name}, {_c.Eye.Across:0} m across"); foreach (var (ship, icon) in _c.MarkIcons) Check("and the icon means the ship", _c.MarkUnder(icon.GetCenter()) == ship, $"{setup}: {_c.Log.Ships[ship].Class}, {_c.MarkUnder(icon.GetCenter())} instead of {ship}"); } foreach (var m in View.Marks) Check("and every place where an enemy came out", _c.Holds(SpaceLog.Place(m.Motion.Xmm, m.Motion.Ymm), m.Class.LengthMm / 1000f), $"{how}: {m.Class.Name}, {_c.Eye.Across:0} m across");
            PlaceSeen(setup); Check("no enemy is left standing there", foes.All(f => !_c.Scene.Ships[f].Node.Visible) && View.Marks.Length == foes.Length, how); Check("the news says it", _c.News.Any(l => l.Contains("out of the Deep") || l.Contains(" in the docks.")), string.Join(" / ", _c.News));
        }
        if (home is { } h) GD.Print($"     {setup}: the last view is {h.Across:0} m across, the whole field {_c.Eye.Whole.Across:0}");
    }

    /// <summary>The place that the fight is about is in the first view, and no button and no panel lies over it: the Tabularium stood under the order buttons (the Admiral, 27 December, 08:37). Measured by the rocks of the map that lie around its middle.</summary>
    void PlaceSeen(string setup)
    {
        if (View.Scene.Task?.Place is not { } p) return; var mid = SpaceLog.Place(p.X, p.Y); float reach = View.Scene.RockCircles.Select(r => (Off: SpaceLog.Place(r.X, r.Y).DistanceTo(mid), Radius: r.R / 1000f)).Where(r => r.Off < p.ReachMm / 2000f).Select(r => r.Off + r.Radius).DefaultIfEmpty(300).Max(); Check("the place the fight is about is in the first view, free of buttons and panels", _c.Holds(mid, reach / SpaceCommand.RingWide), $"{setup}: {p.Name}, {reach:0} m around {_c.Scene.Cam.UnprojectPosition(mid)}, {_c.Eye.Across:0} m across");
    }

    /// <summary>
    /// What is written about shields (65-first-fight-without-fighters, C3 and C4): every few seconds of a battle the pointer goes on every enemy in sight, with either ship chosen, and the line says what that one is good for, in two lines at most and beside list and panel;
    /// and the panel says who holds a shield down exactly when nothing but CIWS has hit the ship for as long as a shield needs to come back. (Hits of a ship that is nearly gone can be too weak to do anything; the log ends them with Missed, but they hold a shield down like any other.)
    /// </summary>
    IEnumerable<int> Worded()
    {
        if (F("from", 0) == 0) // the moment it is about: from three seconds before CIWS alone holds down the shield of a ship of his
        {
            string setup = _c.Setup; int seed = (int)F("seed", 1); float at = -1; _words ??= new(new[] { setup, "night-shift", "no-cover", "rose-weather", "burn-the-books", "between-the-floes" }.SelectMany(f => Enumerable.Range(0, 6).Select(n => (f, seed + 10 * n)))); while (at < 0 && _words.TryDequeue(out var next)) at = KeptDown(setup = next.Fight, (ulong)(seed = next.Seed)); /* a fight in which it happens: The Convoy has none any more since its new enemies (#1170) */ GD.Print($"     {setup}, seed {seed}: from {at:0} s on"); RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Fought = Math.Max(1, at - 3), Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        }
        float pause = View.Data.Params is { VolleyFire: true } q ? q.ShieldPauseVolleyTicks / 10f : View.Data.Params.ShieldPauseTicks / 10f; int held = 0, lines = 0, rounds = _wordsTries > 0 ? 3 : (int)F("rounds", 18); Hit(Key.Space); for (int n = 0; n < rounds && View.Result == null; n++)
        {
            for (int k = 0; k < (int)F("runs", 80) && View.Result == null; k++)
            {
                foreach (int i in Wait(0.1f)) yield return i; if (_c.Paused) Hit(Key.Space); if (k % 10 == 9 && Mine().Where(id => _c.Chosen.All(c => c != id) && Peppered(id)).FirstOrDefault(-1) is var other and >= 0 && !_c.Chosen.Any(Peppered)) foreach (int i in Choose(other)) yield return i; // the one that nothing but CIWS holds down is the one to look at
                if (_c.Chosen.Count != 1 || View.Ship(_c.Chosen[0]) is not { } on || on.Shield > 0 || on.ShieldBackAt < 0) continue; int tick = View.Tick;
                var hits = _c.Log.Shots.Where(s => s.At == on.Id && s.Lands <= tick * 0.1f + 0.01f && s.Lands > tick * 0.1f - pause + 0.01f && s.End is not (SpaceLog.End.Flying or SpaceLog.End.Rock or SpaceLog.End.Gone or SpaceLog.End.Own) && s.Shells.Any(h => h.Hit)).ToArray(); var by = hits.Select(h => h.From).Where(f => f >= 0).Distinct().ToArray();
                bool holds = by.Length > 0 && hits.All(h => h.Gun == SpaceLog.Gun.Ciws); string want = !holds ? "Shield " : by.Length == 1 ? $"kept down by the {_c.Log.Ships[by[0]].Class}" : by.Select(b => _c.Log.Ships[b].Class).Distinct().Count() == 1 ? $"kept down by {by.Length} {_c.Log.Ships[by[0]].Class}s" : $"kept down by {by.Length} ships"; if (holds) held++;
                Check("who holds the shield down", _c.ShieldSays.Contains(want) && _c.ShieldSays.Contains("kept") == holds, $"\"{_c.ShieldSays}\" instead of \"{want}\", tick {tick}: {string.Join(", ", _c.Log.Shots.Where(h => h.At == on.Id && h.Lands > tick * 0.1f - pause - 0.3f && h.Lands < tick * 0.1f + 0.3f).GroupBy(h => (h.From, h.Gun, h.End)).Select(g => $"{g.Key.Gun} of {g.Key.From} {g.Key.End}, hits {g.Count(h => h.Shells.Any(q => q.Hit))} of {g.Count()}, {g.Min(h => h.Lands):0.0} to {g.Max(h => h.Lands):0.0}"))}"); Check("the panel has room for it", _c.ShieldRoom >= 0, $"\"{_c.ShieldSays}\": {_c.ShieldRoom:0} too few");
            }
            if (View.Result != null) break; Hit(Key.Space); foreach (int own in Mine().ToArray()) foreach (int foe in Foes().ToArray())
            {
                foreach (int i in Choose(own)) yield return i; Over(_c.Scene.Ships[foe].Flight.Place(_c.Clock) + new Vector3(Any(-1500, 1500), 0, Any(-1500, 500)), Any(5000, 12000), 0); yield return 0; yield return 0; foreach (int i in Go(() => Spot(foe), 0.05f)) yield return i; yield return 0; yield return 0; if (_c.Pointed != foe || View.Ship(foe) is not { } v || !Mine().Any(_c.InPicture)) continue; lines++; // with none of his ships in the picture the line says how to get back to them
                var with = View.Ship(own); string hounds = !with.Class.Small || !v.Class.Armoured || !with.Guns.Any(g => g.ShellsLeft > 0) ? "" : v.Systems[(int)Rules.SpaceSystem.Engines] >= Rules.Flight.EnginesOut ? "its engines are dead" : v.Shield > 0 ? "until its shield is down" : "for its engines"; /* what a small one does at a big one (order 220): its hull is too thick */ string says = _c.Helps, card = _c.FoeSays; var line = _c.HelpBox;
                bool attacks = View.Ship(own).Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == foe; Check($"a {v.Class.Name} for a {View.Ship(own).Class.Name}", says.StartsWith(attacks ? "Attacking " : "Attack ") && (hounds == "" ? !says.Contains("its engines") : says.Contains(hounds)), says); Check("its card says what the class is for", card.StartsWith(v.Class.Name + ". ") && card.Contains(_c.AboutClass(v.Class.Name)), card);
                Check("beside list and panel, in the picture", new Rect2(Vector2.Zero, Size).Encloses(line) && !line.Intersects(_c.ListBox) && !line.Intersects(_c.PanelBox), $"{line}, list {_c.ListBox}, panel {_c.PanelBox}: {says}");
                if (Opt("shots", "") is { Length: > 0 } shots && lines % 7 == 1) { Draws(true); for (int i = 0; i < 3; i++) yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{shots}/words-{lines:000}.png"); Draws(false); }
            }
            foreach (int i in Choose(Own(n % Math.Max(1, Mine().Count())))) yield return i;
        }
        bool Peppered(int id) => View.Ship(id) is { Shield: <= 0, ShieldBackAt: >= 0 } && _c.Log.Shots.Where(s => s.At == id && s.Lands <= View.Tick * 0.1f && s.Lands > View.Tick * 0.1f - pause && s.Shells.Any(h => h.Hit)).ToArray() is { Length: > 0 } hits && hits.All(h => h.Gun == SpaceLog.Gun.Ciws);
        GD.Print($"     {lines} times an enemy under the pointer, {held} tenths of a second with a shield held down"); _wordsHeld += held; _wordsLines += lines; if (_wordsHeld <= 20 && _words?.Count > 0 && _wordsTries++ < 5) { foreach (int i in Worded()) yield return i; yield break; } /* it runs a little differently once it is played: then the next one */ Check("enough was seen", _wordsLines > 20 && _wordsHeld > 20, $"{_wordsLines}, {_wordsHeld}");
    }
    Queue<(string Fight, int Seed)> _words; int _wordsTries, _wordsHeld, _wordsLines;

    /// <summary>Fifty clicks on hulls in flight from 2, 10 and 15 km, up to 20 pixels beside them. An enemy cannot be chosen: there the pointer has to be on it.</summary>
    IEnumerable<int> Choosing()
    {
        Hit(Key.Space); foreach (float across in new[] { 2000f, 10000, 15000 }) for (int n = 0; n < 50; n++)
        {
            string row = $"{across / 1000:00} km"; var all = View.Ships.Select(s => s.Id).ToArray(); int ship = all[n % all.Length]; Over(_c.Scene.Ships[ship].Flight.Place(_c.Clock), across, Any(-180, 180)); yield return 0; yield return 0; if (_c.Chosen.Count > 0) Hit(Key.Escape); /* with nobody chosen it opens the page with the ways out */ yield return 0; if (View.Ship(ship) == null) { n--; foreach (int i in Wait(1)) yield return i; continue; }
            float side = n % 3 == 0 ? 0 : Any(4, 18); var way = Vector2.FromAngle(Any(0, Mathf.Tau)); Vector2 At() // a point on the hull, or so many pixels beside its outline
            {
                var at = Spot(ship); if (side == 0) return at; var line = Outline(ship); float far = 0; while (far < 900 && SpaceOutline.Off(line, at + way * far) < side) far += 1; return at + way * far;
            }
            if (!Clear(At()) || _c.Scene.Ships.Any(s => s.Index != ship && s.Node.Visible && View.Ship(s.Index) != null && SpaceOutline.Off(Outline(s.Index), At()) < 24)) { way = -way; if (!Clear(At())) side = 0; }
            foreach (int i in Go(At, 0.25f)) yield return i; var on = At(); bool mine = Mine().Contains(ship); if (mine) { foreach (int i in Click(MouseButton.Left)) yield return i; } else yield return 0; yield return 0; if (View.Ship(ship) == null) { n--; continue; } // it went out of sight on the way
            Check(row, mine ? _c.Chosen.Count == 1 && _c.Chosen[0] == ship : _c.Pointed == ship, $"{View.Ship(ship)?.Class.Name} {side:0} pixels beside it at {on}: chosen {string.Join(",", _c.Chosen)}, pointer on {_c.Pointed}");
        }
    }

    /// <summary>
    /// Fifty times the arrow at the end of a given way is taken hold of, and fifty times the outline there (review 56, point 1), at 2, 10 and 15 km, with a hand that moves in small steps. From the tap on, no picture may show a second
    /// outline while the pointer is on the first one, on its arrow or between the two.
    /// </summary>
    IEnumerable<int> Grabs()
    {
        float[] far = [2000, 10000, 15000]; for (int n = (int)F("first", 0); n < (int)F("last", 100); n++)
        {
            bool arrow = n % 2 == 0; int ship = Own(n / 2 % 2); float across = far[n / 2 % 3]; string row = arrow ? "the arrow" : "the outline"; var home = _c.Scene.Ships[ship].Flight.Place(_c.Clock); Vector3 site = home;
            for (int k = 0; k < 4000; k++) { site = home + new Vector3(Any(-4000, 4000), 0, Any(-4000, 4000)); if (site.Length() < _c.Scene.Radius - 1000 && Open(site)) break; } Over(site, across, Any(-180, 180)); yield return 0; yield return 0;
            foreach (int i in Choose(ship)) yield return i; foreach (int i in Go(() => Size / 2 + new Vector2(0, -20), 0.3f)) yield return i; foreach (int i in Wait(0.5f)) yield return i; if (_c.Pointed >= 0) { n--; continue; } /* an enemy has flown there: a tap would send it at that one */ foreach (int i in Click(MouseButton.Right)) yield return i; int second = 0;
            // the tap has been answered: from here on the hand is on its way to the arrow, or goes away and comes back to the outline
            if (!_c.HasEnd(ship)) { Check("the tap is answered with a way", false, $"{_c.Log.Ships[ship].Class}, {site.DistanceTo(home):0} m off, pointer on {_c.Pointed}, {_c.PointerOn}, \"{_c.TagSays}\", refused {_c.Refused}, chosen {string.Join(",", _c.Chosen)}, order {View.Ship(ship)?.Order?.Kind}, stands {_c.Paused}"); continue; }
            if (!arrow) { foreach (int i in Go(() => Size / 2 + new Vector2(-330, 120), 0.4f)) yield return i; } var line = _c.OutlineOf(ship); var on = arrow ? default : line[_dice.RandiRange(0, line.Length - 1)].Lerp(_c.EndAt(ship), Any(0.15f, 1)); Vector2 To() => arrow ? _c.ChevronAt(ship) : on;
            bool Free() => _c.Pointed < 0 || _c.Pointed == ship; /* else the order at another ship is shown, and rightly */ foreach (int i in Go(To, 0.6f)) { yield return i; if (arrow && _c.Ghosts > 0 && Free()) second++; } for (int i = 0; i < 14; i++) { yield return 0; if (i * Dt > 0.2f && _c.Ghosts > 0 && Free()) second++; } // a hand that comes from outside brings its ghost with it, and that goes as soon as the hand rests (order 171: across an end it does not flicker)
            var end = _c.EndAt(ship); float turned = _c.WayOf(ship) is { } w ? SpaceLog.Nose(w.Rest.H) : 0; var from = _at; Vector2 by = default; for (int k = 0; k < 60; k++) { by = Vector2.FromAngle(Any(0, Mathf.Tau)) * 120; if (Open(_c.FieldAt(from + by) - _c.FieldAt(from) + _c.FieldAt(end))) break; } Mouse(MouseButton.Left, true); yield return 0; foreach (int i in Go(() => from + by, 0.4f)) yield return i; var goal = _c.FieldAt(from + by); var foot = _c.FieldAt(end); /* now: the view goes on with his ships as soon as the battle runs */ var moved = _c.FieldAt(from + by) - _c.FieldAt(from) + _c.FieldAt(end); Mouse(MouseButton.Left, false); foreach (int i in Wait(0.3f)) yield return i;
            Hit(Key.Space); foreach (int i in Wait(0.25f)) yield return i; Hit(Key.Space); yield return 0; var o = View.Ship(ship).Order; bool good = o?.Kind == Rules.SpaceOrderKind.Move && (arrow ? o.Facing is int f && Math.Abs(Mathf.Wrap(SpaceLog.Nose(f) - Mathf.RadToDeg(Mathf.Atan2(goal.X - foot.X, -(goal.Z - foot.Z))), -180, 180)) < 4 : Apart(o.Points[^1], moved) < 12 * _c.Metres);
            Check(row, good, $"{across:0} m across, ship {ship}: from {from} by {by}: got {(o == null ? "nothing" : $"{o.Kind} to {string.Join(" ", o.Points.Select(p => $"({p.X / 1000},{p.Y / 1000})"))} facing {o.Facing / 1e6f}")}, wanted ({moved.X:0},{-moved.Z:0})"); Check("no second outline", second == 0, $"{row}, {across:0} m across, ship {ship}: {second} pictures with a second outline");
        }
    }

    /// <summary>A hand that looks for a place in the order view: once a way is on the screen, it is not gone again before half a second without an answer has passed, and nothing but a way from the rules engine turns the outline.</summary>
    IEnumerable<int> Blinks()
    {
        Rules.SpaceView v = View; float until = _now + F("for", 60), shown = -9, was = 0, before = 0; int gone = 0, turns = 0, pictures = 0, flips = 0; int ship = Own(0); string kind = ""; foreach (int i in Choose(ship)) yield return i; Over(Middle(), 10000, 0); yield return 0;
        while (_now < until)
        {
            var p = FreeSpot(); foreach (int i in Go(() => p, Any(0.3f, 1.2f)).Concat(Wait(Any(0.1f, 0.6f))))
            {
                yield return i; if (_c.Ghosts == 0 || kind != _c.Placing) { kind = _c.Placing; shown = -9; was = before = 0; if (_c.Ghosts == 0) continue; } pictures++; bool way = _c.WayShown; if (way) shown = _now; else if (_now - shown < 0.45f && _c.AnswerAge < 0.5f) { gone++; GD.Print($"gone at {_now:0.00}, last way {shown:0.00}: {_c.WhyGone}"); }
                float nose = _c.GhostNose; if (Math.Abs(Mathf.Wrap(nose - was, -180, 180)) > 1 && was != 0) { if (!way) { turns++; GD.Print($"turned at {_now:0.00} from {was:0} to {nose:0}: {_c.WhyGone}"); } if (Math.Abs(Mathf.Wrap(nose - before, -180, 180)) < 5) flips++; } before = was; was = nose;
            }
        }
        Check("the way does not blink", gone == 0, $"{gone} pictures without it"); Check("only a way turns the outline", turns == 0, $"{turns} times"); GD.Print($"{pictures} pictures with an outline under the pointer; {flips} times the ways themselves turned it there and back");
    }
    Vector2[] Outline(int ship) { var s = _c.Scene.Ships[ship]; var pose = s.Node.Transform; return SpaceOutline.Of(s.Kind, pose, _c.Scene.Cam.Position - pose.Origin).Select(p => _c.Scene.Cam.UnprojectPosition(p)).ToArray(); }

    /// <summary>The way that was on the screen, against the way that is flown: in every tick the ship is where the picture before it said (10 m at most), or the picture after it shows another way that starts where the ship is.</summary>
    IEnumerable<int> Ways()
    {
        Hit(Key.Space); var shown = new Dictionary<int, Rules.Plan>(); var click = new Dictionary<int, (Rules.Plan Way, int Tick)>(); int tick = View.Tick, orders = 0; float worst = 0, next = 0; int again = 0, ticks = 0; var kept = new List<float>();
        while (_now < F("for", 120) && View.Result == null && Mine().Any())
        {
            if (_now > next) { next = _now + 6; int ship = Own(orders++ % Mine().Count()); foreach (int i in Choose(ship)) yield return i; Over(Middle(), 10000, 0); yield return 0; var p = FreeSpot(); foreach (int i in Go(() => p, 0.3f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; if (_c.WayOf(ship) is { } w) click[ship] = (w, 0); }
            yield return 0; if (View.Tick == tick) { foreach (int i in Mine()) shown[i] = _c.WayOf(i); continue; }
            tick = View.Tick; foreach (int i in Mine())
            {
                var m = View.Ship(i).Motion; var was = shown.GetValueOrDefault(i); if (was != null && tick - was.Start - 1 is >= 0 and int k && k < was.Frames.Length) { float off = Rules.SpaceMath.Length(m.Xmm - was.Frames[k].M.Xmm, m.Ymm - was.Frames[k].M.Ymm) / 1000f; ticks++; if (off > 10 && !ReferenceEquals(_c.WayOf(i), was)) again++; else worst = Math.Max(worst, off); Check("in the next tick", off <= 10 || _c.WayOf(i) is { } now && !ReferenceEquals(now, was), $"ship {i} tick {tick}: {off:0.0} m beside the way shown"); }
                if (click.TryGetValue(i, out var c) && tick - c.Way.Start - 1 is >= 0 and int j) { float off = j < c.Way.Frames.Length ? Rules.SpaceMath.Length(m.Xmm - c.Way.Frames[j].M.Xmm, m.Ymm - c.Way.Frames[j].M.Ymm) / 1000f : 0; if (off > 10) { kept.Add((tick - c.Way.Start) / 10f); click.Remove(i); } }
                shown[i] = _c.WayOf(i);
            }
        }
        GD.Print($"{ticks} ticks, worst {worst:0.0} m beside the way in the picture; {again} times the ship had laid out another way and the next picture showed it; {orders} orders, {kept.Count} of them were flown differently later on, after {string.Join(" ", kept.Select(k => k.ToString("0.0")))} s");
    }

    /// <summary>The running game from any moment of a battle (from=SECONDS), for whoever plays it by hand.</summary>
    IEnumerable<int> Player() { Draws(true); _c.Led = false; GD.Print("yours"); while (true) yield return 0; }

    /// <summary>
    /// The battle at its real speed on its own thread, 3 minutes with 20 orders, pointing, looking at enemies and pauses (review 53, point 1). The picture itself is not drawn here (this computer draws it by program, a second and more
    /// each), so what is measured is everything else the player's screen does in a picture, and whether it ever has to wait for the battle.
    /// </summary>
    IEnumerable<int> Live()
    {
        if (Opt("bare", "0") == "1") _c.Bare(); Engine.MaxFps = 60; var pictures = new List<double>(); var way = new List<double>(); int orders = 0, first = View.Tick; float clock = _c.Clock; double worstJump = 0, ran = 0; var gc = GC.GetTotalPauseDuration(); int g2 = GC.CollectionCount(2), g0 = GC.CollectionCount(0); long made = GC.GetTotalAllocatedBytes(); float from = _now, until = _now + F("for", 180); ulong clicked = 0; int clickedShip = -1;
        IEnumerator<int> hand = Hand().GetEnumerator(); while (_now < until)
        {
            if (!hand.MoveNext()) hand = Hand().GetEnumerator(); pictures.Add(_c.LastPicture); float dt = (float)GetProcessDeltaTime(), went = _c.Clock - clock; clock = _c.Clock; if (!_c.Paused && View.Result == null) ran += dt; if (!_c.Paused && _now - _toggled > 0.5f && View.Result == null) { worstJump = Math.Max(worstJump, Math.Abs(went - dt)); Check("the battle's moment never goes back", went >= 0, $"{went:0.000} s at {_now:0.0}"); }
            if (clicked > 0 && _c.WayOf(clickedShip) != null) { way.Add((Time.GetTicksUsec() - clicked) / 1000.0); clicked = 0; } yield return 0;
        }
        pictures.Sort(); way.Sort(); var h = _c.Host; double At(List<double> l, double p) => l.Count == 0 ? 0 : l[Math.Min(l.Count - 1, (int)(l.Count * p))];
        GD.Print($"{pictures.Count} pictures in {_now - from:0} s; what the screen does in one: middle {At(pictures, 0.5):0.00} ms, one in a hundred over {At(pictures, 0.99):0.00}, longest {pictures[^1]:0.00}"); GD.Print($"longest wait of a picture for the battle's thread {h.LongestWait:0.000} ms; longest step {h.LongestStep:0} ms, longest answer {h.LongestAnswer:0} ms");
        GD.Print($"{View.Tick - first} ticks in {ran:0.0} s of running battle; the moment that is drawn was never more than {worstJump * 1000:0} ms off an even pace"); GD.Print($"{orders} orders; the way was on the screen after {At(way, 0.5):0} ms, longest {At(way, 1):0} ms; memory clean-ups stopped everything for {(GC.GetTotalPauseDuration() - gc).TotalMilliseconds:0} ms in all, {GC.CollectionCount(2) - g2} of them full ones; {GC.CollectionCount(0) - g0} in all, {(GC.GetTotalAllocatedBytes() - made) / 1048576.0 / (_now - from):0.0} MB made a second");
        GD.Print("longest pictures (news scene pointer question lines lists): " + string.Join("; ", _c.Slowest.OrderByDescending(s => s.Took).Take(8).Select(s => $"{s.Took:0} ms at {s.At:0.0} s ({s.Of})"))); Check("no picture waits a millisecond for the battle", h.LongestWait < 1, $"{h.LongestWait:0.0} ms"); Check("the battle keeps its pace", Math.Abs((View.Tick - first) / 10.0 - ran) < 3 || View.Result != null, $"{(View.Tick - first) / 10.0:0.0} s of battle in {ran:0.0}"); Kept();
        IEnumerable<int> Hand()
        {
            if (!Mine().Any()) { yield return 0; yield break; } int n = orders; if (_c.Paused) { Hit(Key.Space); _toggled = _now; } foreach (int i in Wait(n % 4 == 0 ? 3 : 5)) yield return i; if (n % 3 == 0) { Hit(Key.Space); _toggled = _now; foreach (int i in Wait(0.5f)) yield return i; } if (!Mine().Any()) yield break;
            int ship = Own(n % Mine().Count()); foreach (int i in Choose(ship)) yield return i; Over(Middle(), n % 2 == 0 ? 10000 : 6000, 0); if (Foes().FirstOrDefault(-1) is >= 0 and int foe) { foreach (int i in Go(On(foe), 0.6f)) yield return i; foreach (int i in Wait(0.4f)) yield return i; }
            var p = FreeSpot(); foreach (int i in Go(() => p, 0.7f)) yield return i; Mouse(MouseButton.Right, true); foreach (int i in Wait(0.4f)) yield return i; Mouse(MouseButton.Right, false); int rings = _c.Rings; yield return 0; orders++; clicked = Time.GetTicksUsec(); clickedShip = ship; Check("the ring is there in the picture of the click", _c.Rings > rings, $"order {orders}"); foreach (int i in Wait(0.8f)) yield return i; if (_c.Paused) { Hit(Key.Space); _toggled = _now; }
        }
    }
    float _toggled = -9;
    /// <summary>Whoever leaves a battle leaves its file behind, and fought again from there it is the same battle to the last tick (65-first-fight-without-fighters, C6).</summary>
    void Kept() { _c.Host.Dispose(); var (same, what) = Again(_c.Host.Keeps); Check("the battle that was written down is the same one", same, what); GD.Print("     " + what); }
    public static (bool Same, string What) Again(string file)
    {
        if (!System.IO.File.Exists(file)) return (false, $"no file {file}"); string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"); var read = Rules.SpaceRecord.Read(file); var clock = System.Diagnostics.Stopwatch.StartNew(); var b = read.Again(System.IO.Path.Combine(data, "design"), Rules.SpaceData.Load(data));
        return (read.PartsAt == null && b.Tick == read.Ticks && read.Version != "", $"{System.IO.Path.GetFileName(file)}, {new System.IO.FileInfo(file).Length / 1024.0:0.0} KB, game {read.Version}, start {read.Start}: {read.Ticks} ticks fought again in {clock.Elapsed.TotalSeconds:0.0} s, {(read.PartsAt is int at ? $"another battle from tick {at}" : "the same battle")}");
    }

    /// <summary>
    /// The game as it runs, with pauses (the Admiral, 2026-12-24: after a pause the picture was minutes ahead of the battle, and the whole fight invisible). 3 minutes of battle with ten pauses of 1 to 40 seconds: the moment that is drawn is never
    /// more than 0.2 s away from the battle, and every shot and every hit in sight is in at least one picture.
    /// </summary>
    IEnumerable<int> Running()
    {
        Engine.MaxFps = 60; float[] pauses = [20, 1, 5, 40, 2, 8, 1, 12, 3, 9]; var drawn = new HashSet<(string, int)>(); _c.Scene.Drawn = new(); float worst = 0, each = F("for", 180) / pauses.Length; int pictures = 0;
        foreach (float pause in pauses)
        {
            foreach (int i in Watch(pause)) yield return i; Hit(Key.Space); foreach (int i in Watch(0.2f)) yield return i; Check("the space bar starts it", !_c.Paused, $"at {_c.Clock:0.0} s"); int from = View.Tick; foreach (int i in Watch(each - 0.2f)) yield return i;
            Check("the battle goes on", View.Tick - from > (each - 0.2f) * 10 - 5 || View.Result != null, $"{View.Tick - from} ticks in {each:0} s"); if (View.Result != null) break; Hit(Key.Space); foreach (int i in Watch(0.2f)) yield return i;
        }
        var (fires, noFlash, lands, noHit) = _c.Scene.Missing(drawn, _c.Clock - 1); GD.Print($"{pictures} pictures, {View.Tick} ticks; the picture was at most {worst:0.000} s away from the battle; {fires} shots and {lands} hits in sight");
        Check("there was a fight", fires > 20 && lands > 20, $"{fires} shots, {lands} hits"); Check("every shot in sight flashes", noFlash.Count == 0, $"{noFlash.Count} of {fires} do not: {string.Join(" ", noFlash.Take(8))}"); Check("every hit in sight shows", noHit.Count == 0, $"{noHit.Count} of {lands} do not: {string.Join(" ", noHit.Take(8))}"); Kept();
        IEnumerable<int> Watch(float seconds)
        {
            foreach (int i in Wait(seconds)) { yield return i; pictures++; foreach (var (what, shot, _, _) in _c.Scene.Drawn) drawn.Add((what, shot)); _c.Scene.Drawn.Clear(); if (View.Result != null) continue; float off = Math.Abs(_c.Clock - View.Tick * 0.1f); worst = Math.Max(worst, off); Check("the picture stays with the battle", off <= 0.2f, $"{_c.Clock:0.00} s drawn, {View.Tick * 0.1f:0.0} s fought"); }
        }
    }

    /// <summary>Nothing gives an unseen enemy away: no name, no node, no answer to the pointer, no line, no mark but the last sighting. One that dies in sight is drawn until it has broken up.
    /// Its icon at the top shows where it was seen last with one click, and with two fingers the chosen ships hunt it (orders 128, 143).</summary>
    IEnumerable<int> Unseen()
    {
        Hit(Key.Space); bool sent = false; int written = 0; var gone = new Dictionary<int, float>(); while ((_now < F("for", 60) || !sent && _now < 300 /* in some fights nobody is lost from sight in the first minute */) && View.Result == null)
        {
            if (!sent && !_c.Paused && View.Marks.FirstOrDefault(m => m.Tick > 0 && gone.TryGetValue(m.Id, out float since) && _now - since > 1.5f) is { } lost && Mine().Any()) { sent = true; foreach (int i in Send(lost)) yield return i; foreach (int i in Go(() => new Vector2(Size.X * 0.5f, 90), 0.2f)) yield return i; }
            yield return 0; foreach (var s in _c.Scene.Ships.Where(s => !s.You))
            {
                if (View.Ship(s.Index) != null) { gone.Remove(s.Index); continue; } gone.TryAdd(s.Index, _now); bool faded = _now - gone[s.Index] > 1.3f; var there = _c.Scene.Cam.UnprojectPosition(s.Node.Position);
                Check("no answer to the pointer", _c.Nearest(there) != s.Index, $"ship {s.Index} at {_now:0.0} s"); if (faded && !_c.Log.Deaths.Any(d => d.Ship == s.Index)) Check("not drawn", !s.Node.Visible, $"ship {s.Index} at {_now:0.0} s"); if (faded) Check("no name", !_c.Scene.Names().Any(n => n.Item1 == s.Index), $"ship {s.Index} at {_now:0.0} s");
            }
            foreach (var (of, text, box) in _c.LostWords) { written++; int over = _c.Scene.Ships.FirstOrDefault(s => s.Node.Visible && View.Ship(s.Index) != null && box.Grow(s.Long * 0.25f * Size.X / _c.Eye.Across).HasPoint(_c.Scene.Cam.UnprojectPosition(s.Node.Position)))?.Index ?? -1; Check("words of an old mark lie over no ship", over < 0, $"\"{text}\" over ship {over} at {_now:0.0} s"); }
        }
        Check("an enemy went out of sight", sent, $"in {_now:0} s"); GD.Print($"     words of old marks: {written} times");
        IEnumerable<int> Send(Rules.MarkView lost)
        {
            Hit(Key.Space); int own = Mine().First(); foreach (int i in Choose(own)) yield return i; foreach (int i in Go(() => _c.IconAt(lost.Id), 0.2f)) yield return i; foreach (int i in Wait(0.4f)) yield return i; string name = _c.Scene.Ships[lost.Id].Kind.Name, tag = _c.TagSays; Check("the pointer says what the icon does", tag == "Look there two fingers: hunt it", $"{name}: {tag}");
            int before = _c.Given; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; Check("two fingers give an order", _c.Given == before + 1, $"{name}: {_c.Given - before} orders"); foreach (int i in Click(MouseButton.Left)) yield return i; foreach (int i in Wait(1.5f)) yield return i;
            var at = SpaceLog.Place(lost.Motion.Xmm, lost.Motion.Ymm); Check("one click shows the place", _c.Shows(at), $"{name}: {_c.Eye.Look.DistanceTo(at):0} m from the middle"); Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; var order = View.Ship(own)?.Order;
            Check("the ship hunts it", order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == lost.Id, $"{name}: {order?.Kind} {order?.Target}, refused \"{_c.Refused}\"");
        }
    }
}
