using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The camera during the fight (68-camera-and-last-points, part A): `-- --space-trial close setup=five-wasps [part=battle|hand|kill|apart] [seeds=FIRST,LAST] [shots=DIR]`.
public partial class SpaceFilm
{
    IEnumerable<int> Keep(string name) { if (Opt("shots", "") is not { Length: > 0 } dir) yield break; Draws(true); yield return 0; yield return 0; GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); Draws(false); }
    /// <summary>A machine without a graphics chip draws slowly: only the pictures that are kept.</summary>
    void Draws(bool on) { GetViewport().Disable3D = !on; if (!Real) RenderingServer.ViewportSetActive(GetViewport().GetViewportRid(), on); }
    IEnumerable<int> Anew(ulong seed, bool led) { string setup = _c.Setup; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, ByHand = Dt, Led = led, Seed = seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 20; i++) yield return 0; Hit(Key.Space); while (_c.Opening) yield return 0; foreach (int i in Wait(0.5f)) yield return i; }
    int Enemy(string name) => Foes().FirstOrDefault(f => View.Ship(f).Class.Name == name, -1);
    const float Widest = 13000; // from here on the picture is as wide as it gets, give or take
    bool Meets(int mine, int foe) => _c.Scene.Ships[mine].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[foe].Flight.Place(_c.Clock)) < Math.Max(3800, Math.Max(View.Ship(mine)?.Class.LongReachMm ?? 0, View.Ship(foe)?.Class.LongReachMm ?? 0) / 1000f);
    float Spread() { var at = Mine().Select(s => _c.Scene.Ships[s].Flight.Place(_c.Clock)).ToArray(); return at.SelectMany(a => at.Select(b => a.DistanceTo(b))).DefaultIfEmpty(0).Max(); }

    IEnumerable<int> Closely()
    {
        string part = Opt("part", ""); if (part is "" or "battle") foreach (int i in Battles()) yield return i; if (part is "" or "hand") foreach (int i in Handled()) yield return i; if (part is "" or "kill") foreach (int i in Kills()) yield return i; if (part is "" or "apart") foreach (int i in Parted()) yield return i; if (part is "last") foreach (int i in LastOnes()) yield return i; if (part is "middle") foreach (int i in Middles()) yield return i; if (part is "beaten") foreach (int i in Beatens()) yield return i; if (part is "front") foreach (int i in Fronts()) yield return i;
    }

    /// <summary>
    /// Whole battles in which the camera is touched only before the first contact. From there to the end no ship of the player's is out of the free part of the picture for more than three seconds, as long as they are less than ten kilometres apart; the picture is from 5 to 12 km across, up to 14 when that keeps one more of his ships in it, and never runs;
    /// the kill that decides is seen; the card stands over the ship that counted. Even numbers are led by the script, odd ones by the hand: the Mandate is sent at the Rake as soon as it is seen.
    /// </summary>
    IEnumerable<int> Battles()
    {
        var seeds = Opt("seeds", "1,3").Split(',').Select(int.Parse).ToArray(); for (int seed = seeds[0]; seed <= seeds[1]; seed++)
        {
            foreach (int i in Anew((ulong)seed, seed % 2 == 0)) yield return i; foreach (int i in Pan(new Vector2(Any(-60, 60), Any(-40, 40)), 0.4f)) yield return i; if (_c.Paused) Hit(Key.Space); /* whoever attacks and is told nothing has no opening to skip: the clock runs already */ while (!_c.Paused || !Foes().Any()) { yield return 0; if (_c.Clock > 120) break; } Check("the battle stops at the first contact", _c.Paused, $"seed {seed}"); if (!_c.Paused) continue; bool sent = false;
            var away = new Dictionary<int, float>(); float worst = 0, near = 1e9f, wide = 0, runs = 0, stands = 0, seconds = 0, sum = 0, shows = -1, since = 0; string where = "", whence = ""; float lost = 0, most = 0; int wreck = -1, kills = 0; bool kept = true, wrong = false, seen = true, quiet = true; var was = _c.Eye.Look; float width = _c.Eye.Across; int shot = 0; bool settled = false; float astray = 0, longest = 0, offs = 0; string cornered = ""; int led = -1; float missing = 0, unseen = 0; string rival = ""; var under = new Dictionary<int, float>(); float hid = 0, longs = 0; string lay = ""; var hides = new Dictionary<int, float>(); int looked = 0, strayed = 0, inWords = 0; string stray = "";
            while (View.Result == null && _c.Clock < 900)
            {
                if (_c.Paused)
                {
                    foreach (int i in Wait(1.4f)) yield return i; int rake = Enemy("Rake"); if (seed % 2 == 1 && rake >= 0 && !sent) { sent = true; foreach (int i in Choose(Own(0))) yield return i; foreach (int i in Go(() => Spot(rake), 0.4f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; Check("the order is given", View.Ship(rake) != null && _c.Given > 0, $"seed {seed}"); foreach (int i in Go(() => Size * new Vector2(0.7f, 0.96f), 0.3f)) yield return i; }
                    Hit(Key.Space); yield return 0; yield return 0; since = 0; settled = false; was = _c.Eye.Look; width = _c.Eye.Across; continue;
                }
                float before = _c.Clock; yield return 0; float dt = _c.Clock - before; since += dt; if (View.Result != null) break; int aim = sent ? Enemy("Rake") : -1; bool holds = aim >= 0 && _c.Wreck < 0 && Mine().All(s => _c.Scene.Ships[s].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[aim].Flight.Place(_c.Clock)) < 5500); lost = holds && !_c.Whole(aim) ? lost + dt : 0; if (lost > most) (most, whence) = (lost, $"at {Spot(aim)} after {_c.Clock:0} s, {_c.Eye.Across:0} m across"); wrong |= !Mine().Any() && _c.News.Any(n => n.StartsWith("You have nothing left"));
                if (_c.Wreck >= 0)
                {
                    if (wreck < 0) { wreck = _c.Wreck; kills++; shows = 0; var fell = _c.Log.Deaths.Where(d => !_c.Log.Ships[d.Ship].Hand && _c.Clock - d.At < 2).Select(d => _c.Log.Ships[d.Ship].Length).DefaultIfEmpty(0).Max(); Check("the biggest that has just fallen is shown", _c.Log.Ships[wreck].Length == fell && !_c.Log.Ships[wreck].Hand, $"seed {seed}: {_c.Log.Ships[wreck].Class}"); }
                    shows += dt; quiet &= _c.Helps == ""; if (shows > 1.6f) { var p = _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[wreck].Flight.Pose(_c.Clock).Origin); seen &= Math.Abs(p.X / Size.X - 0.5f) < 0.1f && p.Y / Size.Y is > 0.2f and < 0.6f; } if (shows - dt < 2 && shows >= 2) foreach (int i in Keep($"{seed:00}-kill")) yield return i; was = _c.Eye.Look; width = _c.Eye.Across; continue;
                }
                kept &= _c.Keeps; float now = _c.Eye.Across, moved = _c.Eye.Look.DistanceTo(was) / now + Math.Abs(MathF.Log(now / width)); was = _c.Eye.Look; width = now; if (dt <= 0) continue; if (since > 1.5f) { runs = Math.Max(runs, moved / dt); if (moved / dt < 0.002f) stands += dt; seconds += dt; sum += now * dt; } settled |= now <= 14000; if (settled) { near = Math.Min(near, now); wide = Math.Max(wide, now); }
                var them = (_c.Fight.Any(i => View.Ship(i) != null) ? _c.Fight.Where(i => View.Ship(i) != null) : Mine()).Select(Spot).ToArray(); float off = them.Length == 0 ? 0 : Math.Min((them.Aggregate(Vector2.Zero, (a, b) => a + b) / them.Length).DistanceTo(Size / 2), (new Vector2(them.Min(p => p.X) + them.Max(p => p.X), them.Min(p => p.Y) + them.Max(p => p.Y)) / 2).DistanceTo(Size / 2)) / Size.X; /* in a corner: neither most of them nor the field they take up is near the middle */ offs += off * dt; astray = off > 0.24f && now < Widest ? astray + dt : 0; /* in the widest picture there is nothing better: they fit only there */ if (astray > longest) (longest, cornered) = (astray, $"after {_c.Clock:0} s, {off * 100:0} of 100 of the picture's width off"); if (astray > 3 && astray - dt <= 3) { GD.Print($"     corner: {cornered}, {now:0} m across, {string.Join(", ", _c.Fight.Where(i => View.Ship(i) != null).Select(i => $"{_c.Scene.Ships[i].Kind.Name} at {Spot(i)}"))}"); foreach (int i in Keep($"{seed:00}-corner-{++shot}")) yield return i; was = _c.Eye.Look; width = _c.Eye.Across; }
                int lead = _c.FightOf; if (lead != led) (led, missing) = (lead, 0); missing = lead >= 0 && Foes().Any(Gone) ? missing + dt : 0; bool Gone(int f) => Meets(lead, f) && !_c.InPicture(f) && now < Widest && !Far(f); bool Far(int i) => _c.Fight.Where(j => View.Ship(j) != null).Any(j => _c.Scene.Ships[j].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[i].Flight.Place(_c.Clock)) > 6000); /* so far from another one in the fight that hardly a picture holds both */ if (missing > unseen) (unseen, rival) = (missing, $"after {_c.Clock:0} s, {string.Join(", ", Foes().Where(Gone).Select(f => $"{_c.Scene.Ships[f].Kind.Name} at {Spot(f)}{(_c.Fight.Contains(f) ? "" : " (not wanted)")}"))} against the {_c.Scene.Ships[lead].Kind.Name} at {Spot(lead)}, {now:0} m across"); if (missing > 3 && missing - dt <= 3) { GD.Print($"     missing: {rival}"); foreach (int i in Keep($"{seed:00}-missing-{++shot}")) yield return i; was = _c.Eye.Look; width = _c.Eye.Across; }
                foreach (int s in Mine()) { float gone = _c.Whole(s) || Spread() > 10000 || lead >= 0 && Far(s) || now >= Widest /* it has gone back as far as it may: the nearest to the biggest ship are in it */ || Foes().Any() && !Foes().Any(f => Meets(s, f)) /* it fights with nobody: the fight goes first */ ? 0 : away.GetValueOrDefault(s) + dt; away[s] = gone; if (gone > worst) { worst = gone; where = $"{_c.Scene.Ships[s].Kind.Name} at {Spot(s)} after {_c.Clock:0} s, {now:0} m across, own ships {Spread():0} m apart"; } if (gone > 3 && gone - dt <= 3) { GD.Print($"     away: {where}"); foreach (int i in Keep($"{seed:00}-away-{++shot}")) yield return i; was = _c.Eye.Look; width = _c.Eye.Across; } }
                foreach (int f in View.Ships.Select(q => q.Id).ToArray()) { bool lies = _c.Fires(f) && new Rect2(Vector2.Zero, Size).HasPoint(Spot(f)) && !_c.InPicture(f); hides[f] = lies ? hides.GetValueOrDefault(f) + dt : 0; longs = Math.Max(longs, hides[f]); under[f] = lies && !_c.NoneFree ? under.GetValueOrDefault(f) + dt : 0; if (under[f] > hid) (hid, lay) = (under[f], $"{_c.Scene.Ships[f].Kind.Name} at {Spot(f)} after {_c.Clock:0} s{(_c.Fight.Contains(f) ? "" : " (not wanted)")}, {now:0} m across"); if ((int)(hides[f] * 2) > (int)((hides[f] - dt) * 2) && hides[f] > 1) GD.Print($"     {_c.Clock:0.0} s, {_c.Scene.Ships[f].Kind.Name} covered for {hides[f]:0.0} s{(_c.NoneFree ? " (no better picture)" : "")}: {_c.Seeks}"); if (under[f] > 3 && under[f] - dt <= 3) { GD.Print($"     under a panel: {lay}"); foreach (int i in Keep($"{seed:00}-under-{++shot}")) yield return i; was = _c.Eye.Look; width = _c.Eye.Across; } }
                if ((int)(_c.Clock * 2) != (int)(before * 2)) { looked++; if (_c.ClockWords is var words && words.HasArea() && _c.EdgeMarks.Any(m => m.Box.Intersects(words))) { if (inWords++ == 0) foreach (int i in Keep($"{seed:00}-words-{++shot}")) yield return i; was = _c.Eye.Look; width = _c.Eye.Across; } foreach (var (whose, other) in _c.Scene.Strays()) { strayed++; if (strayed <= 12) GD.Print($"     stray: {_c.Clock:0.0} s, the name of the {_c.Scene.Ships[whose].Kind.Name} at {Spot(whose)} beside the {_c.Scene.Ships[other].Kind.Name} at {Spot(other)}"); if (stray == "") { stray = $"the name of the {_c.Scene.Ships[whose].Kind.Name} at {Spot(whose)} beside the {_c.Scene.Ships[other].Kind.Name} at {Spot(other)} after {_c.Clock:0} s"; foreach (int i in Keep($"{seed:00}-stray-{++shot}")) yield return i; was = _c.Eye.Look; width = _c.Eye.Across; } } }
                if ((int)(_c.Clock / 25) != (int)(before / 25)) { foreach (int i in Keep($"{seed:00}-{_c.Clock:000}")) yield return i; was = _c.Eye.Look; width = _c.Eye.Across; }
            }
            Check("the battle ends", View.Result != null, $"seed {seed}"); if (View.Result == null) continue; float over = View.Result.Tick * SpaceLog.Tenth; GD.Print($"     seed {seed}: {View.Result.Reason}, winner {View.Result.Winner}, after {over:0} s; {sum / Math.Max(1, seconds):0} m across on average, {near:0} to {wide:0}; at the most {runs * 100:0.0}% of the picture a second, it stood still {stands / Math.Max(1, seconds) * 100:0}% of the time; an own ship was away for {worst:0.0} s at the most {where}; the middle of the fight {offs / Math.Max(1, seconds) * 100:0} of 100 off the middle of the picture, in a corner for {longest:0.0} s at the most {cornered}"); Check("who fights with the biggest ship is not out of the picture for more than 5 s", unseen <= 5, $"seed {seed}: {unseen:0.0} s, {rival}"); Check("nobody who fires lies under a panel for more than 4 s when there is a picture without that", hid <= 4, $"seed {seed}: {hid:0.0} s, {lay}"); Check("and for 8 s at the most when there is none", longs <= 8, $"seed {seed}: {longs:0.0} s"); GD.Print($"     seed {seed}: somebody who fires under a panel for {longs:0.0} s at the most, {hid:0.0} s of them while there was a better picture"); Check("no mark at the edge stands in the words under the clock", inWords == 0, $"seed {seed}: {inWords} times of {looked}"); Check("no name stands nearer to another ship than to its own", strayed == 0, $"seed {seed}: {strayed} in {looked} pictures, first {stray}"); Check("the fight does not stand in a corner for long", longest < 5, $"seed {seed}: {longest:0.0} s, {cornered}");
            Check("the game keeps the camera", kept, $"seed {seed}"); Check("no own ship is out of the free part for more than 3 s", worst <= 3, $"seed {seed}: {worst:0.0} s, {where}"); if (sent) Check("the ship that is attacked is not out of the free part for more than 3 s either", most <= 3, $"seed {seed}: {most:0.0} s, {whence}"); Check("from 5 to 15.5 km across", near >= 4990 && wide <= 15510, $"seed {seed}: {near:0} to {wide:0}"); Check("it never runs", runs < 0.32f, $"seed {seed}: {runs * 100:0}% of the picture a second"); Check("no wrong word for a side without ships", !wrong, $"seed {seed}"); if (kills > 0) { Check("the wreck stays in the middle", seen, $"seed {seed}"); Check("nobody talks meanwhile", quiet, $"seed {seed}: {_c.Helps}"); }
            foreach (int i in Ended(seed, over)) yield return i;
        }
    }

    /// <summary>The end: over which ship, and whether it stands in the part the card leaves free.</summary>
    IEnumerable<int> Ended(int seed, float over)
    {
        yield return 0; yield return 0; int counted = _c.Log.Deaths.Where(d => over - d.At < 16).OrderByDescending(d => _c.Log.Ships[d.Ship].Length).Select(d => d.Ship).FirstOrDefault(-1); Check("the end shows the ship that counted", _c.LastShip == counted, $"seed {seed}, {View.Result.Reason}: {(_c.LastShip < 0 ? "none" : _c.Log.Ships[_c.LastShip].Class)}, not {(counted < 0 ? "none" : _c.Log.Ships[counted].Class)}");
        for (int i = 0; i < 30 / Dt && !_c.Ended; i++) yield return 0; Check("then the card", _c.Ended, $"seed {seed}"); yield return 0; if (_c.LastShip >= 0) { var p = _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[_c.LastShip].Flight.Pose(_c.Clock).Origin); Check("the card stands over the wreck", Math.Abs(p.X / Size.X - 0.5f) < 0.1f && p.Y > 0.05f * Size.Y && p.Y < _c.CardTop, $"seed {seed}: {p}, the card begins at {_c.CardTop:0}"); } GD.Print($"     seed {seed}: the card comes {_c.CardAt - over:0.0} s after the end, over {(_c.LastShip < 0 ? "nobody" : _c.Log.Ships[_c.LastShip].Class)}: {_c.CardSays}"); foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Keep($"{seed:00}-card")) yield return i;
    }

    void Lend(bool game) => typeof(SpaceCommand).GetField("_ours", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(_c, game);

    /// <summary>Whose camera it is: what takes it from the game and what does not, and that it rests under a hand.</summary>
    IEnumerable<int> Handled()
    {
        foreach (int i in Anew(1, true)) yield return i; Hit(Key.Space); while (!_c.Paused && _c.Clock < 120) yield return 0; foreach (int i in Wait(1.5f)) yield return i; _at = Size * new Vector2(0.45f, 0.2f); foreach (int i in Choose(Own(0))) yield return i; Hit(Key.Space); foreach (int i in Wait(3)) yield return i; if (_c.Paused) Hit(Key.Space);
        var hands = new (string Name, bool Takes, Func<IEnumerable<int>> Do)[]
        {
            ("a tap that slides a little", false, () => Pan(new Vector2(1.2f, 0.6f), 0.15f)), ("a pinch of one in a hundred", false, () => Pinch(1.005f, 0.15f)), ("an order", false, Ordered), ("choosing", false, () => Choose(Own(1))), ("the pointer", false, () => Go(() => Size * new Vector2(0.5f, 0.35f), 0.4f)),
            ("two fingers", true, () => Pan(new Vector2(12, 5), 0.3f)), ("a pinch", true, () => Pinch(1.2f, 0.3f)), ("the wheel", true, Wheel), ("W", true, Held), ("plus", true, () => Key1(Key.Equal)), ("Q", true, () => Key1(Key.Q)), ("its number", true, () => Key1(_c.KeyOf(Own(0)))), ("O", true, () => Key1(Key.O)),
        };
        foreach (var (name, takes, act) in hands.Concat(hands))
        {
            if (View.Result != null) break; if (_c.Paused) { foreach (int i in Wait(1.4f)) yield return i; Hit(Key.Space); yield return 0; } _c.Eye.Set(_c.Eye.Look, _c.Eye.Across, 0); Lend(true); foreach (int i in Wait(1.2f)) yield return i; if (_c.Paused || _c.Wreck >= 0) continue; if (!_c.Keeps) GD.Print($"     before {name}: not the game's, after {_c.Clock:0.0} s"); if (name is "F" or "an order" or "its number") foreach (int i in Choose(Mine().First())) yield return i; var was = _c.Eye.Look; float wide = _c.Eye.Across; foreach (int i in act()) yield return i; yield return 0; if (View.Result != null) break;
            Check(takes ? "a hand takes the camera" : "this is no hand on the camera", _c.Keeps == !takes, $"{name} after {_c.Clock:0} s, wreck {_c.Wreck}, follows {_c.Eye.Follows}, chosen {_c.Chosen.Count}"); if (!takes && name.StartsWith("a ")) Check("and moves next to nothing", _c.Eye.Look.DistanceTo(was) < 0.03f * wide && Math.Abs(_c.Eye.Across / wide - 1) < 0.1f, $"{name}: {_c.Eye.Look.DistanceTo(was):0} m, {wide:0} to {_c.Eye.Across:0}");
            if (takes) { foreach (int i in Wait(1.4f)) yield return i; if (_c.Paused || _c.Eye.Follows) continue; was = _c.Eye.Look; wide = _c.Eye.Across; foreach (int i in Wait(2)) yield return i; if (!_c.Paused && _c.Wreck < 0) Check("then it stays the player's", !_c.Keeps && _c.Eye.Look.DistanceTo(was) < 5 && Math.Abs(_c.Eye.Across - wide) < 5, $"{name}: {_c.Eye.Look.DistanceTo(was):0} m"); }
        }
        // under a hand that moves or holds a button nothing slides away
        foreach (string how in new[] { "the pointer moves", "a button is held" })
        {
            if (View.Result != null) break; if (_c.Paused) { foreach (int i in Wait(1.4f)) yield return i; Hit(Key.Space); yield return 0; } Over(new Vector3(3000, 0, 3000), 9000, 0); Lend(true); foreach (int i in Wait(0.8f)) yield return i; bool drove = _c.Keeps; if (how[0] == 'a') Mouse(MouseButton.Left, true); float off = 0; var was = _c.Eye.Look; for (int i = 0; i < 1.5f / Dt; i++) { if (how[0] == 't') { var p = Size * new Vector2(0.45f, 0.3f) + Vector2.FromAngle(i * 0.3f) * 30; foreach (int k in Go(() => p, Dt)) yield return k; } else yield return 0; if (i * Dt > 0.7f) off = Math.Max(off, _c.Eye.Look.DistanceTo(was) / _c.Eye.Across / Dt); was = _c.Eye.Look; }
            if (how[0] == 'a') Mouse(MouseButton.Left, false); yield return 0; if (!_c.Paused) Check("it rests under a hand", drove && off < 0.003f, $"{how}: {off * 100:0.0}% of the picture a second"); was = _c.Eye.Look; foreach (int i in Wait(2.5f)) yield return i; if (!_c.Paused && View.Result == null && _c.Wreck < 0) Check("and goes on after it", _c.Eye.Look.DistanceTo(was) > 100, $"{how}: {_c.Eye.Look.DistanceTo(was):0} m");
        }
        IEnumerable<int> Key1(Key k) { Hit(k); yield return 0; } IEnumerable<int> Wheel() { Mouse(MouseButton.WheelUp, true); yield return 0; Mouse(MouseButton.WheelUp, false); yield return 0; }
        IEnumerable<int> Held() { Send(new InputEventKey { PhysicalKeycode = Key.W, Keycode = Key.W, Pressed = true }); foreach (int i in Wait(0.3f)) yield return i; Send(new InputEventKey { PhysicalKeycode = Key.W, Keycode = Key.W, Pressed = false }); yield return 0; }
        IEnumerable<int> Ordered() { var p = FreeSpot(); foreach (int i in Go(() => p, 0.3f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; }
    }

    /// <summary>The player sends the small ship far away: the picture stays with the fight round the one that is chosen, or round the biggest when nobody is.</summary>
    IEnumerable<int> Parted()
    {
        string setup = _c.Setup; for (int n = 0, tries = 0; n < 2;) // the Writ can fall before the two are far enough apart: then other dice
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, ByHand = Dt, Fought = F("from", 1), Seed = (ulong)(F("seed", 1) + n + 10 * tries) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
            int big = Own(0), small = Own(1); Hit(Key.O); foreach (int i in Wait(2)) yield return i; foreach (var (ship, far) in new[] { (big, new Vector3(n == 0 ? 7300 : -7300, 0, 0)), (small, new Vector3(n == 0 ? -7300 : 7300, 0, 0)) }) // to both sides, where no enemy is
            {
                foreach (int i in Choose(ship)) yield return i; foreach (int i in Go(() => _c.Scene.Cam.UnprojectPosition(far), 0.3f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i;
            }
            Check("both are sent away", _c.Given == 2, $"seed {n}"); if (n == 0) foreach (int i in Choose(big)) yield return i; else Hit(Key.Escape); foreach (int i in Go(() => Size * new Vector2(0.7f, 0.96f), 0.3f)) yield return i; Hit(Key.Space); yield return 0; Lend(true);
            int pictures = 0, whole = 0, foes = 0, seen = 0; for (int i = 0; i < 200 / Dt && View.Result == null && Mine().Count() == 2; i++) { yield return 0; if (Spread() < 10500) continue; pictures++; if (_c.Whole(big)) whole++; foreach (int f in Foes().Where(f => _c.Scene.Ships[f].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[big].Flight.Place(_c.Clock)) < 2500)) { foes++; if (_c.Whole(f)) seen++; } if (pictures == 200) foreach (int k in Keep($"apart-{n}")) yield return k; }
            GD.Print($"     apart {n}: {pictures} pictures, {whole} with the big one, {seen} of {foes} enemies near it; {_c.Eye.Across:0} m across"); if (pictures < 150) { if (++tries < 4) continue; Check("they come far enough apart", false, $"seed {n}: {pictures} pictures, {Spread():0} m at {_c.Clock:0} s, {Mine().Count()} ships, {View.Result?.Reason}, {View.Ship(small)?.Order}, at {_c.Scene.Ships[small].Flight.Place(_c.Clock)}, sent to {(View.Ship(small)?.Order is { Points.IsEmpty: false } o ? SpaceLog.Place(o.Points[0].X, o.Points[0].Y) : default)}"); n++; tries = 0; continue; } Check("the one that fights stays in the picture", whole >= pictures * 0.9f, $"seed {n}: {whole} of {pictures}"); Check("and the enemies near it", foes == 0 || seen >= foes * 0.9f, $"seed {n}: {seen} of {foes}"); n++; tries = 0;
        }
    }

    /// <summary>
    /// The last ships of a beaten fleet (board order 154): battles led by the script, `seeds=1,4`, from ten seconds before one side has next to nothing left. The player looks at an empty corner. Every enemy that is left then has its mark at the edge at once, one click on it
    /// brings the view there, the seconds that stand at one that leaves are right, and one line says what has happened: to him, or to them. idle=1: battles he loses
    /// </summary>
    IEnumerable<int> Beatens()
    {
        string setup = _c.Setup; var seeds = Opt("seeds", "1,4").Split(',').Select(int.Parse).ToArray(); int theirs = 0, ours = 0, told = 0; for (int seed = seeds[0]; seed <= seeds[1]; seed++)
        {
            var (_, _, end) = Foretold(setup, (ulong)seed); var at = _beatenAt.Where(t => t >= 0).DefaultIfEmpty(-1).Min(); if (at < 0) { GD.Print($"     {setup}, seed {seed}: nobody was beaten so far before the end"); continue; }
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Led = true, Idle = Idles, Fought = Math.Max(1, at * SpaceLog.Tenth - 10), Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
            string what = $"{setup}, seed {seed}"; var middle = View.Ships.Aggregate(Vector3.Zero, (a, s) => a + _c.Scene.Ships[s.Id].Flight.Place(_c.Clock)) / Math.Max(1, View.Ships.Length); Over(-middle.Normalized() * 9000, 4000, 0); _at = Size * new Vector2(0.7f, 0.96f); Hit(Key.Space); yield return 0;
            var lines = new int[2]; var stood = new bool[2]; float since = -1, bare = 0, all = 0; string whom = "", off = ""; bool mine = false, clicked = false, shot = false; var gone = new Dictionary<int, (float At, float Says)>(); var last = new HashSet<int>();
            while (View.Result == null && _c.Clock < 900)
            {
                float was = _c.Clock; yield return 0; if (View.Result != null) break; float dt = _c.Clock - was; string[] says = _c.News; bool[] now = [says.Any(l => l.StartsWith("They see your last")), says.Any(l => l.StartsWith("You see their last"))]; for (int k = 0; k < 2; k++) { if (now[k] && !stood[k]) lines[k]++; stood[k] = now[k]; }
                if (View.Broken == _c.Side) { mine = true; if (Mine().Any(_c.IsBeaten)) Check("no mark that beats on his own ships", false, what); } if (View.Broken != 1 - _c.Side) { since = -1; continue; } if (since < 0) since = _c.Clock; var foes = Foes().ToArray();
                foreach (int f in foes) { Check("every enemy that is left beats", _c.IsBeaten(f), $"{what}: {_c.Log.Ships[f].Class}"); if (!_c.InPicture(f) && _c.MarkOf(f) == f) { all += dt; if (!_c.EdgeMarks.Any(m => m.Ship == f)) { bare += dt; whom = $"{_c.Log.Ships[f].Class} at {_c.Clock:0} s"; } } if (View.Ship(f) is { Leaving: true, LeavesAt: >= 0 } && !gone.ContainsKey(f)) gone[f] = (_c.Clock, _c.LeaveSeconds(f)); }
                foreach (int f in last) if (!foes.Contains(f) && gone.Remove(f, out var g) && !_c.Log.Deaths.Any(d => d.Ship == f) && View.Broken == 1 - _c.Side) { told++; float right = g.At + g.Says; off = $"{what}: the {_c.Log.Ships[f].Class} was to leave after {g.Says:0} s and left after {_c.Clock - g.At:0} s"; GD.Print("     " + off); Check("the seconds at one that leaves were right to 5 s", Math.Abs(right - _c.Clock) <= 5, off); }
                last = foes.ToHashSet(); if (!shot && _c.Clock - since > 1.2f) { shot = true; foreach (int i in Keep($"{seed:00}-marks")) yield return i; }
                if (!clicked && _c.Clock - since > 2 && _c.EdgeMarks.FirstOrDefault(m => Foes().Contains(m.Ship), (-1, default, default)) is { Ship: >= 0 } mark)
                {
                    clicked = true; foreach (int i in Go(() => _c.EdgeMarks.Where(m => m.Ship == mark.Ship).Select(m => m.Box.GetCenter()).FirstOrDefault(_at), 0.2f)) yield return i; foreach (int i in Wait(0.2f)) yield return i; if (View.Ship(mark.Ship) == null || !_c.EdgeMarks.Any(m => m.Ship == mark.Ship)) { clicked = false; continue; }
                    foreach (int i in Click(MouseButton.Left)) yield return i; foreach (int i in Wait(1.6f)) yield return i; if (View.Ship(mark.Ship) == null) continue; Check("one click on its mark ends the search", _c.InPicture(mark.Ship), $"{what}: {_c.Log.Ships[mark.Ship].Class} at {Spot(mark.Ship)}"); foreach (int i in Keep($"{seed:00}-found")) yield return i;
                }
            }
            if (since >= 0 || lines[1] > 0) { theirs++; Check("he reads once that he sees them all", lines[1] == 1, $"{what}: {lines[1]} times"); Check("every one outside the picture has its mark", bare <= all * 0.02f + 0.2f, $"{what}: {bare:0.0} of {all:0} s not, {whom}"); }
            if (mine) { ours++; Check("he reads once that they see his", lines[0] == 1, $"{what}: {lines[0]} times"); } GD.Print($"     {what}: {(mine ? "his fleet" : "theirs")} beaten after {at * SpaceLog.Tenth:0} s, over after {_c.Clock:0} s ({View.Result?.Reason}); outside the picture for {all:0} s, without a mark for {bare:0.0} s");
        }
        Check(Idles ? "a battle in which his fleet is beaten" : "a battle in which theirs is", (Idles ? ours : theirs) > 0, $"{ours} and {theirs}"); GD.Print($"     {theirs} times theirs, {ours} times his, {told} times one left with its seconds");
    }

    /// <summary>
    /// The last enemy that can hurt anybody burns out (the Admiral, 26 December, 14:14): the first `many=2` battles from `seed=1` on that the player wins, or with `foe=Rake+Hauler` made-up ones in which nobody runs, because in the named fights the last ones mostly do, each three times from a minute before its end. With the camera in the game's hands, or in the player's who has left it somewhere for more than five seconds, it is in the free part of the picture soon after it begins to die and when it breaks; for a hand that moves the picture every three seconds nothing leans; and for no other kill the player's picture moves.
    /// </summary>
    IEnumerable<int> LastOnes()
    {
        string setup = _c.Setup; int found = 0, first = (int)F("seed", 1), many = (int)F("many", 2); for (int seed = first, had = 0; had < many && seed < first + 12; seed++)
        {
            var made = Opt("foe", "") is { Length: > 0 } foe ? new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Mandate+Decree*2")), Rules.SpaceFleet.Parse(foe)] } : null; float over = 0; if (made == null) { var (_, _, end) = Foretold(setup, (ulong)seed); if (end.Winner != 0 || end.Reason is Rules.SpaceEndReason.Left or Rules.SpaceEndReason.Cap) continue; over = end.Tick * SpaceLog.Tenth; } for (int way = 0; way < 3; way++)
            {
                string what = $"seed {seed}, {new[] { "the game's camera", "the player's", "a hand that does not rest" }[way]}"; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = made == null ? setup : "last", Choice = made, Against = made == null ? null : new Sent() /* it shoots, but it does not run */, Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Led = true, Fought = made == null ? Math.Max(1, over - 60) : 0, Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
                Over(Vector3.Zero, 9000, 0); if (way == 0) Lend(true); _at = Size * new Vector2(0.7f, 0.96f); Hit(Key.Space); yield return 0; while (made != null && View.Result == null && _c.Clock < 600 && !Foes().Any(f => View.Ship(f).Hull * 100 < View.Ship(f).Class.HullMilli * 80)) { _c.Hurry(_c.Clock + 1); yield return 0; } int who = -1; float since = 0, free = 0, all = 0, moved = 0, hand = 0; bool before = false, ending = false, right = true; string wrong = ""; var was = _c.Eye.Look; float wide = _c.Eye.Across;
                while (View.Result == null && _c.Clock < 900 && _c.Wreck < 0)
                {
                    float then = _c.Clock; if (way == 2 && then - hand > 3) { hand = then; foreach (int i in Pan(new Vector2(way * 4 * (((int)(then / 3) & 1) * 2 - 1), 0), 0.1f)) yield return i; foreach (int i in Wait(0.6f)) yield return i; was = _c.Eye.Look; wide = _c.Eye.Across; } else yield return 0; float dt = _c.Clock - then;
                    int now = _c.LeansTo; if (now >= 0 && now != who) { (who, since, free, all, before) = (now, 0, 0, 0, _c.Free(now)); right &= !Foes().Any(f => f != now && !View.Ship(f).Class.Batteries.IsDefaultOrEmpty) || View.Scene.Task is { } t && t.Ships.Contains(now); foreach (int i in Keep($"{seed:00}-{way}-begins")) yield return i; }
                    if (now >= 0) { since += dt; if (since > 3) { all += dt; if (_c.Free(now)) free += dt; } ending = _c.Free(now); }
                    if (way == 1 && now < 0 && who < 0 && !_c.Keeps /* nobody in the middle of his picture for three seconds: the game has the camera again since order 15:21 of 26 December, that has its own check */ || way == 2) { float far = _c.Eye.Look.DistanceTo(was) + Math.Abs(_c.Eye.Across - wide); if (far > moved) (moved, wrong) = (far, $"at {_c.Clock:0} s"); }
                }
                bool died = who >= 0 && _c.Log.Deaths.Any(d => d.Ship == who); GD.Print($"     {what}: {(who < 0 ? "nobody burns out last" : $"the {_c.Log.Ships[who].Class} for {since:0} s, {(before ? "in the picture already" : "out of the picture or under a panel")} when it began, free for {free:0.0} of {all:0.0} s{(died ? "" : ", and it did not die")}")}, over after {_c.Clock:0} s ({View.Result?.Reason})"); foreach (int i in Keep($"{seed:00}-{way}-ends")) yield return i;
                if (way == 0 && who >= 0) had++; if (way > 0) Check(way == 1 ? "for no other kill the player's picture moves" : "nothing leans under a hand that does not rest", moved < 30, $"{what}: {moved:0} m {wrong}"); if (who < 0) { if (way == 0 && seed > first) break; /* the last one ran with broken guns: the next battle. Once that is watched in all three ways, nothing may move then either */ continue; } Check("it is the last one, or the one the fight is about", right, what); if (way == 2) continue; if (died) found++; Check("it is in the free part while it burns", all < 1 || free >= all * 0.9f, $"{what}: {free:0.0} of {all:0.0} s"); if (died && since > 2) Check("and when it breaks", ending, $"{what}: after {since:0.0} s");
            }
        }
        Check("somebody burnt out last", found > 0, $"{found}");
    }

    /// <summary>
    /// The player's biggest ship stays in the picture when the shooting starts (the critic of build 30: What the Hand Left at 1:08, three Writs and the whole enemy, his Edict and his Mandate below the edge). `fights=a,b seeds=1,2`: all ships chosen, the script gives the orders, the
    /// camera is the game's; the two minutes after the first enemy came into sight. It counts as in the picture when its hull is whole and under no panel; its ring may be cut.
    /// </summary>
    IEnumerable<int> Fronts()
    {
        foreach (string fight in Opt("fights", _c.Setup).Split(',')) foreach (ulong seed in Opt("seeds", "1").Split(',').Select(ulong.Parse))
        {
            SpaceCommand.AsListed = true; foreach (int i in Fresh(fight, seed, true, false)) yield return i; foreach (int i in All1()) yield return i; Lend(true); if (_c.Paused) Hit(Key.Space); float met = -1, away = 0, longest = 0, all = 0, seen = 0, foes = 0, time = 0; string worst = ""; bool shot = false; float at = F("at", -1);
            while (View.Result == null && _c.Clock < (met < 0 ? 240 : met + 120))
            {
                float then = _c.Clock; yield return 0; float dt = _c.Clock - then; if (met < 0 && Foes().Any()) met = _c.Clock; if (met < 0 || !Mine().Any()) continue; int big = Mine().OrderByDescending(i => _c.Log.Ships[i].Length).ThenBy(i => i).First(); if (!_c.Keeps || _c.Wreck >= 0 || _c.LeansTo >= 0) { away = 0; continue; }
                if (at >= 0 && _c.Clock >= at) { at = -1; foreach (int i in Keep($"{fight}-{seed}-at-{_c.Clock:000}")) yield return i; } time += dt; foes += dt * Foes().Count(_c.InPicture) / Math.Max(1, Foes().Count()); if (_c.HullFree(big)) { away = 0; shot = false; continue; } all += dt; if ((away += dt) > longest) { longest = away; worst = $"{_c.Clock:0} s, the {_c.Log.Ships[big].Class}, {Mine().Count(_c.Free)} of {Mine().Count()} his and {Foes().Count(_c.Free)} of {Foes().Count()} theirs free, {_c.Eye.Across:0} m across, {_c.Seeks}"; } if (away > 3 && !shot) { shot = true; foreach (int i in Keep($"{fight}-{seed}-{_c.Clock:000}")) yield return i; }
            }
            Check("his biggest ship is in the picture", longest < 4, $"{fight}, start {seed}: away for {longest:0.0} s until {worst}"); GD.Print($"     FRONT {fight} {seed}: first sight {met:0} s; of {time:0} s his biggest ship away {all:0.0}, at a stretch {longest:0.0}; {100 * foes / Math.Max(1, time):0} of 100 enemies in the picture");
        }
    }

    /// <summary>
    /// Never the empty place between (the Admiral, 26 December, 15:21): whole battles from `from=` on, led by the script, `seeds=1,2`, `ways=0,2`, nothing drawn. The camera is the game's, goes with all of his ships, or stands where the player left it at the start; every half minute he chooses the next of his ships. How long nobody stands in the middle of the picture.
    /// </summary>
    IEnumerable<int> Middles()
    {
        string setup = _c.Setup; var seeds = Opt("seeds", "1,2").Split(',').Select(int.Parse).ToArray(); var some = Opt("ways", "0,2").Split(',').Select(int.Parse).ToArray(); for (int seed = seeds[0]; seed <= seeds[1]; seed++) for (int way = some[0]; way <= some[1]; way++)
        {
            string what = $"{setup}, seed {seed}, {new[] { "the game's camera", "it goes with all of them", "where the player left it" }[way]}"; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Led = true, Fought = F("from", 60), Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
            Draws(false); if (way == 0) Lend(true); else { var all = Mine().Select(i => _c.Scene.Ships[i].Flight.Place(_c.Clock)).ToArray(); Over(all.Aggregate(Vector3.Zero, (a, b) => a + b) / all.Length, 10000, 0); } if (way == 1) { _ctrl = true; Hit(Key.A); Hit(Key.Key9); _ctrl = false; yield return 0; Hit(Key.Key9); yield return 0; Hit(Key.Key9); yield return 0; Check("it goes with them", _c.Eye.Follows, what); } _at = Size * new Vector2(0.7f, 0.96f); Hit(Key.Space); yield return 0;
            float empty = 0, longest = 0, sum = 0, all1 = 0, next = _c.Clock + 30; int n = 0; string where = ""; while (View.Result == null && _c.Clock < 900)
            {
                if (_c.Clock > next && Mine().Any()) { next = _c.Clock + 30; int pick = Mine().ElementAt(n++ % Mine().Count()); if (_c.Chosen.Count != 1 || !_c.Chosen.Contains(pick)) Hit(_c.KeyOf(pick)); /* twice would mean: go with it */ }
                float then = _c.Clock; yield return 0; float dt = _c.Clock - then; if (dt <= 0 || _c.Wreck >= 0 || !Mine().Any() || !Foes().Any()) { empty = 0; continue; } all1 += dt; if (!_c.Empty) { empty = 0; continue; } sum += dt; if ((empty += dt) > longest) (longest, where) = (empty, $"{_c.Clock:0} s, {_c.Eye.Across:0} m across, chosen {string.Join(" ", _c.Chosen.Select(i => _c.Log.Ships[i].Class))}: {string.Join(", ", View.Ships.Select(s => $"{(s.Side == 0 ? "" : "enemy ")}{s.Class.Name} {Spot(s.Id).X:0},{Spot(s.Id).Y:0}"))}; {_c.Seeks}");
            }
            Draws(true); GD.Print($"     {what}: nobody in the middle for {sum:0} of {all1:0} s, {longest:0.0} s at the most, at {where}"); Check("the view does not keep an empty place", longest <= F("most", 6), $"{what}: {longest:0.0} s");
        }
    }

    /// <summary>The kill that decides, and what brings back the picture from before: one battle for each way, half of them with the camera in the player's hands. Battles are fought without a screen first and looked at from 4 s before the end of the last ship that could hurt anybody. `seed=` the first one that is tried, `ways=0,5` only some ways</summary>
    IEnumerable<int> Kills()
    {
        string setup = _c.Setup; var some = Opt("ways", "0,5").Split(',').Select(int.Parse).ToArray(); int seed = (int)F("seed", 1) - 1; for (int way = some[0]; way <= some[1]; way++)
        {
            bool Said() => _c.News.Any(n => n.StartsWith("Nothing they have left")); bool restless = way == 5; for (int tries = 0; tries < 20; tries++)
            {
                var (_, ends, whose) = Fate(setup, (ulong)++seed); if (whose != 1 || ends - _lastFall * SpaceLog.Tenth > View.Data.Params.HelplessTicks * SpaceLog.Tenth + 1) { GD.Print($"     {setup}, seed {seed}: over after {ends:0} s, the last ship fell after {_lastFall * SpaceLog.Tenth:0} s, {(whose == 1 ? "they have nothing left that hurts" : "it ends another way")}: the next battle"); continue; } /* they can hurt nobody any more since their last armed ship fell, not because its guns are broken: then there is no kill to be shown */ RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Fought = ends - 19, Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
                Over(new Vector3(Any(-3000, 3000), 0, Any(-3000, 3000)), Any(6000, 14000), 0); if (way is 1 or 3 && _c.Chosen.Count > 0) Hit(Key.Escape); /* the number and the line of a ship that is chosen go to it */ if (way % 2 == 1 && !restless) Lend(true); _at = Size * new Vector2(0.7f, 0.96f); Hit(Key.Space);
                for (float from = _c.Clock; View.Result == null && _c.Clock < from + 9 && _c.Wreck < 0;) if (restless) foreach (int i in Pan(new Vector2(6, 0), Dt * 1.5f)) yield return i; else yield return 0;
                if (_c.Wreck >= 0 || restless && _c.Log.Deaths.Any(d => !_c.Log.Ships[d.Ship].Hand && _c.Log.Ships[d.Ship].Length > 100 && _c.Clock - d.At < 9)) break;
            }
            Check("the battle says it", Said(), $"way {way}, seed {seed}"); Check(restless ? "a hand that does not rest is not disturbed" : "the kill is shown", _c.Wreck < 0 == restless, $"way {way}, seed {seed}"); if (_c.Wreck < 0) continue;
            bool game = way % 2 == 1; var before = _before1(); foreach (int i in Wait(2.5f)) yield return i; if (View.Result != null || _c.Wreck < 0) continue; string how = new[] { "an order", "a ship in the list", "two fingers", "a number", "O" }[way];
            switch (way) { case 0: foreach (int i in Choose(Own(0))) yield return i; if (_c.Wreck >= 0) { var p = FreeSpot(); foreach (int i in Go(() => p, 0.3f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; } break; case 1: foreach (int i in Go(() => _c.RowAt(Mine().First()), 0.3f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; break; case 2: foreach (int i in Pan(new Vector2(15, 5), 0.3f)) yield return i; break; case 3: Hit(Key.Key1); yield return 0; break; case 4: Hit(Key.O); yield return 0; break; }
            foreach (int i in Wait(1.2f)) yield return i; if (View.Result != null) continue; Check("it lets go of the wreck", _c.Wreck < 0 && !_c.Eye.Follows, $"seed {seed}, {how}"); if (way == 4) Check("O shows the whole field", Math.Abs(_c.Eye.Across - _c.Eye.Whole.Across) < 50, $"seed {seed}: {_c.Eye.Across:0}"); else Check("the picture of before is back", _c.Eye.Look.DistanceTo(before.Look) < (game ? 1500 : 60) && Math.Abs(_c.Eye.Across / before.Across - 1) < (game ? 0.3f : 0.02f), $"seed {seed}, {how}: {_c.Eye.Look.DistanceTo(before.Look):0} m off, {before.Across:0} to {_c.Eye.Across:0}"); Check("the camera belongs to whom it did, or to the hand", _c.Keeps == (game && way != 2 && way != 4), $"seed {seed}, {how}: {_c.Keeps}");
        }
        (Vector3 Look, float Across) _before1() { var b = ((Vector3 Look, float Across, bool, bool))typeof(SpaceCommand).GetField("_before", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(_c); return (b.Look, b.Across); }
    }
}
