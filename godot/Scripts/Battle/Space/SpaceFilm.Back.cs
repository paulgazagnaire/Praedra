using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The second sight: --space-trial back [goes=0|1 seeds=1,1 | setup=river-of-stone seeds=8,15 for=500 shots=DIR]: without a fight a small battle of its own, in which a Rake is seen, goes out of sight and comes again (who comes back in the fights of the game changes whenever they are weighed anew); with one, from the first of the starts on, until one has a second sight. "The Rake is back" stops the battle: then that Rake stands in the free part of the picture, whole, not under the ship's panel (the critic of build 28, 26 December, 22:50)
public partial class SpaceFilm
{
    IEnumerable<int> Backs()
    {
        string setup = Opt("setup", ""); var made = setup != "" ? null : new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Mandate+Decree*2")), Rules.SpaceFleet.Parse(Opt("foe", "Rake"))] }; var seeds = Opt("seeds", made != null ? "1,1" : "8,15").Split(',').Select(int.Parse).ToArray(); int backs = 0; for (int seed = seeds[0]; seed <= seeds[1] && backs == 0; seed++)
        {
            RemoveChild(_c); _c.QueueFree(); var sent = made == null ? null : new Sent(); int way = 0; float turned = -99; AddChild(_c = new SpaceCommand { ByHand = Dt, Led = made == null, Idle = made != null, Against = sent, Choice = made, Setup = made == null ? setup : "back", Seed = (ulong)seed, StopsForDying = false }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 20; i++) yield return 0; Hit(Key.Space); while (_c.Opening) yield return 0; foreach (int i in Wait(0.5f)) yield return i; if (_c.Paused) Hit(Key.Space);
            float until = F("for", 500); int asked = -1; while (View.Result == null && _c.Clock < until && Mine().Any())
            {
                if (!_c.Paused) _c.Hurry(_c.Clock + 0.2f); yield return 0; if (!Mine().Any()) break;
                if (sent?.Seen?.Ship(sent.Who) != null) { bool seen = View.Ship(sent.Who) != null; int to = way % 2 == 0 ? seen && _c.Clock - turned > 4 ? way + 1 : way : !seen && _c.Clock - turned > 62 ? way + 1 : way; /* it is seen, goes for a minute, and comes */ if (seen && way % 2 == 0 && turned < 0) turned = _c.Clock; if (to != way || sent.Next == null && sent.Seen.Ship(sent.Who).Order == null && !_c.Paused) { if (to != way) { way = to; turned = way % 2 == 0 ? -99 : _c.Clock; } sent.Next = way % 2 == 0 ? Comes(sent) : Goes(sent); } } int big = Mine().MaxBy(i => _c.Log.Ships[i].Length); if (_c.Chosen.Count == 0 && asked != big) { asked = big; foreach (int i in Choose(big)) yield return i; if (F("goes", 1) > 0) Hit(_c.KeyOf(big)); /* twice: the camera goes with it */ } if (!_c.Paused) continue;
                string says = _c.WaitsSays ?? ""; if (Foes().FirstOrDefault(f => says.StartsWith($"The {View.Ship(f).Class.Name} is back"), -1) is >= 0 and int foe)
                {
                    foreach (int i in Wait(1.7f)) yield return i; backs++; var those = Foes().Where(f => says.StartsWith($"The {View.Ship(f).Class.Name} is back")).ToArray(); string where = $"seed {seed}, {_c.Clock:0} s, \"{says}\": {string.Join(", ", those.Select(f => $"{Spot(f)}"))}, the {_c.Log.Ships[big].Class} {Spot(big)}, {_c.Eye.Across:0} m across, follows {_c.Eye.Follows}, panel {_c.Chosen.Count == 1}"; GD.Print($"     {where}");
                    Check("whoever is back is whole in the free part of the picture", those.Any(_c.Whole), where); Check("and its hull is under no panel", those.Any(_c.HullFree), where); Check("nor half gone in the shade beside one", those.Any(f => !_c.Shades().Any(q => q.Intersects(HullBox(f)))), where); Check("the biggest ship of the player is not under one either", _c.HullFree(big) || !new Rect2(Vector2.Zero, Size).HasPoint(Spot(big)), where); if (backs <= 6) foreach (int i in Keep($"back-{seed:00}-{_c.Clock:0}")) yield return i;
                }
                else foreach (int i in Wait(1)) yield return i; Hit(Key.Space); yield return 0; yield return 0;
            }
        }
        Check("somebody came back", backs > 0, "nobody");
    }

    /// <summary>--space-trial helpless [own=Writ*2 foe=Rake]: ships that can hurt nobody. The news says so, says it until the end and counts the seconds down; the list does not go on with "Attacking"; and the battle is lost in the very second it told; while they are being hit it says that instead of a number, and it is lost when the hits have stopped (QA-238) (the critic of build 29: "You lost" came out of nothing). part=won own=Decree foe=Barge*2: the same for the winner, who was not told when it ends (the critic of build 31).</summary>
    IEnumerable<int> Helpless1()
    {
        bool won = Opt("part", "") == "won"; string begins = won ? "Nothing they have left can hurt you." : "You have nothing left that can hurt them."; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "helpless", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", won ? "Decree" : "Writ*2")), Rules.SpaceFleet.Parse(Opt("foe", won ? "Barge*2" : "Rake"))] } }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.4f)) yield return i; if (!_c.Paused) Hit(Key.Space); foreach (int i in All1()) yield return i; bool hunts = !won && View.Marks.Any(); if (hunts) { int lost = View.Marks[0].Id; bool seen1() => new Rect2(60, 60, 1160, 560).HasPoint(MarkOn(lost)); if (!seen1()) { Hit(Key.O); foreach (int i in Wait(2)) yield return i; } foreach (int i in Go(() => MarkOn(lost) + new Vector2(2, 2), 0.2f)) yield return i; string seen = $"{_c.TagSays} at {_at:0}, the mark at {MarkOn(lost):0}"; int gave = _c.Given; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; yield return 0; Check("the order to hunt was given", _c.Given > gave, $"{seen}; {string.Join(", ", Mine().Select(_c.RowSays))}"); } Hit(Key.Space); int before = 99, pictures = 0, first = -1, hit = 0; bool rows = won; string last = ""; while (View.Result == null && _c.Clock < 150)
        {
            yield return 0; if (_c.Paused) Hit(Key.Space); if (View.Helpless != (won ? 1 - _c.Side : _c.Side) || View.Result != null) continue; if (first < 0) first = View.Tick; pictures++; string line = _c.News.FirstOrDefault(n => n.StartsWith(begins)) ?? ""; Check("the line stands until the end", line != "", $"{_c.Clock:0.0} s: {string.Join(" / ", _c.News)}"); var told = System.Text.RegularExpressions.Regex.Match(line, won ? @"You win in (\d+) s" : @"You lose in (\d+) s"); if (View.HelplessShot) { hit++; Check("no number while they are being hit", !told.Success && (won ? line.Contains(" s after your last hit.") : line.EndsWith("s after their last hit.")), $"{_c.Clock:0.0} s: {line}"); if (hit == 30) foreach (int i in Keep("helpless-hit")) yield return i; continue; } Check("with the seconds", told.Success, $"{_c.Clock:0.0} s: {line}"); if (!told.Success) continue;
            int now = int.Parse(told.Groups[1].Value); Check("they only go down, one by one", now == before || now == before - 1 || before == 99, $"{_c.Clock:0.0} s: {before}, {now}"); before = now; last = line; if (pictures == 90) foreach (int i in Keep("helpless")) yield return i; if (hunts && pictures > 10) { rows = true; foreach (int m in Mine()) Check("the list says why it does not attack", View.Ship(m)?.Order is { Kind: Rules.SpaceOrderKind.Attack } ? _c.RowSays(m).StartsWith("Cannot hurt the ") : View.Ship(m)?.Class.LongReachMm == 0 && !_c.RowSays(m).Contains("ttack") && !_c.RowSays(m).Contains("Hunting") /* a troop ship has nothing to attack with and simply goes there */, $"{_c.Clock:0.0} s: {_c.RowSays(m)}"); }
        }
        Check("it was seen", pictures > 100 && rows, $"{pictures}, a mark to hunt: {hunts}"); Check("lost in the second it told", View.Result != null && (hit > 0 || View.Result.Reason == Rules.SpaceEndReason.Helpless && before == 1), $"{View.Result?.Reason} at {_c.Clock:0.0} s, \"{last}\", helpless from {first / 10f:0.0} s");
    }

    /// <summary>--space-trial taking [setup=burn-the-books]: he sends his ships away from the place he guards, and one of theirs begins to take it. Once, with a minute or less to go, the battle stops: the clock says why and what ends it, the place stands free in the picture and so does the ship that takes it, if it is in sight. part=count many=24: without pictures, in how many battles that the script leads for him it would speak, and how long before the end.</summary>
    IEnumerable<int> Takings()
    {
        string setup = Opt("setup", "burn-the-books"); if (Opt("part", "") == "count")
        {
            int seeds = (int)F("many", 24), begun = 0, lost = 0, afterStop = 0; var when = new List<float>(); for (int seed = 1; seed <= seeds; seed++) { int first = -1; var (_, _, end) = Foretold(setup, (ulong)seed, tock => { var v = tock.View; if (first < 0 && v.TaskHeld.Ship is >= 0 and int h && !v.TaskStops && v.Ship(h)?.Side != v.Side) first = v.Tick; }); bool took = end.Reason == Rules.SpaceEndReason.Task && end.Winner == 1; if (first >= 0) { begun++; when.Add(end.Tick * SpaceLog.Tenth - first * SpaceLog.Tenth); if (took) afterStop++; } if (took) lost++; GD.Print($"COUNT {setup} {seed}: begins at {(first < 0 ? "never" : $"{first * SpaceLog.Tenth:0} s")}, {end.Reason}, {(end.Winner == 0 ? "won" : "lost")} at {end.Tick * SpaceLog.Tenth:0} s"); yield return 0; }
            when.Sort(); GD.Print($"COUNT {setup}: of {seeds} battles they begin in {begun}, he loses the place in {lost} ({afterStop} with a stop before it); from the stop to the end {(when.Count == 0 ? 0 : when[when.Count / 2]):0} s in the middle"); Check("they begin in some battle", begun > 0, setup); yield break;
        }
        foreach (int i in Fresh(setup, (ulong)F("seed", 1), false, true)) yield return i; var place = View.Scene.Task.Place.Value; var mid = SpaceLog.Place(place.X, place.Y) with { Y = 0 }; if (_c.Paused) Hit(Key.Space); yield return 0;
        foreach (int i in All1()) yield return i; var far = Mine().Select(i => _c.Scene.Ships[i].Flight.Place(_c.Clock)).Aggregate((a, b) => a + b) / Mine().Count(); var off = (far - mid) with { Y = 0 }; var to = far + (off.Length() > 100 ? off.Normalized() : Vector3.Right) * F("away", 9000); foreach (int i in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(i, ((long)(to.X * 1000), (long)(-to.Z * 1000))));
        int stops = 0, was = 0; float left = 999; while (View.Result == null && _c.Clock < F("for", 420))
        {
            yield return 0; int now = _c.PlaceStops; if (now == was) { if (_c.Paused) Hit(Key.Space); continue; }
            was = now; stops++; int who = View.TaskHeld.Ship; left = (View.Scene.Task.Ready - View.TaskHeld.Ticks) * SpaceLog.Tenth; Check("the battle stands", _c.Paused, $"{_c.Clock:0.0} s"); Check("nobody of his stops it there", !View.TaskStops && who >= 0 && !Mine().Contains(who), $"{who}, stops {View.TaskStops}"); foreach (int i in Wait(1.8f)) yield return i; Check("the clock says why", (_c.WaitsSays.Contains($"They are taking the {place.Name}.") || _c.WaitsSays.Contains($"The {place.Name} is lost in ")) && _c.TakesSays != "", $"{_c.WaitsSays} / {_c.TakesSays}");
            var at = _c.Scene.Cam.UnprojectPosition(mid); var frame = new Rect2(Vector2.Zero, Size); Check("the place stands free in the picture", frame.HasPoint(at) && !_c.Shades().Any(b => b.HasPoint(at)), $"{at:0}, {_c.Eye.Wanted:0} m across"); if (View.Ship(who) != null) { var hull = HullBox(who); Check("and so does the ship that takes it", frame.Encloses(hull) && !_c.Shades().Any(b => b.Intersects(hull)), $"{_c.Log.Ships[who].Class} at {hull}"); }
            GD.Print($"     {setup}: stops at {_c.Clock:0.0} s for {_c.Log.Ships[who].Class}, {(View.Ship(who) == null ? "out of sight" : "in sight")}, {_c.Eye.Wanted:0} m across, {Mine().Count(_c.InPicture)} of {Mine().Count()} of his ships in the picture; the clock: {_c.WaitsSays}; under it: {_c.TaskSays}"); foreach (int i in Keep($"taking-{setup}")) yield return i; Hit(Key.Space);
        }
        Check("one stop, and only one", stops == 1, $"{stops} stops, {View.Result?.Reason} at {_c.Clock:0} s"); Check("in the last minute", left is > 55 and <= 60, $"{left:0} s to go");
    }

    /// <summary>--space-trial first: whoever has never sent a ship. At every stop the words at the pointer say how (QA-244); a click with one finger does not let the ship go but says it again, the second one does; after three orders the words are short. And no words at the pointer over a ship, a ring or a name as long as one of the four sides is free.</summary>
    IEnumerable<int> Firsts()
    {
        while (_c.Opening) { Hit(Key.Space); yield return 0; } if (!_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; int own = Mine().First(); if (_c.Chosen.Count > 0) Hit(Key.Escape); yield return 0; yield return 0;
        int clean = 0; for (int n = 0; n < 60; n++)
        {
            int ship = Mine().ElementAt(n % Mine().Count()); var p = Spot(ship) + new Vector2(Any(-120, 120), Any(-90, 60)); if (!Clear(p)) continue; foreach (int i in Go(() => p, 0.1f)) yield return i; foreach (int i in Wait(0.5f)) yield return i; if (!_c.TagShows || _c.Pointed >= 0) continue; var tag = _c.HelpBox; var over = Mine().Where(s => tag.Intersects(HullBox(s))).Select(s => _c.Log.Ships[s].Class).ToArray(); int names = _c.NamesAt.Count(b => b.Intersects(tag)); clean++;
            Check("the words at the pointer lie on no ship and no name", over.Length == 0 && names == 0, $"\"{_c.TagSays}\" at {tag.Position:0} for {_at:0}: on {string.Join(", ", over)}, {names} names"); if (n < 4) foreach (int i in Keep($"first-{n}")) yield return i;
        }
        Check("words were seen beside ships", clean > 10, $"{clean}"); bool hunted = false;
        for (int k = 0; k < 4; k++)
        {
            foreach (int i in Choose(own)) yield return i; if (!_c.Paused) Hit(Key.Space); if (k < 3 && !hunted && View.Marks.Where(m => m.Class.LengthMm > 0 && View.Ship(own).Class.LongReachMm > 0).Select(m => m.Id).FirstOrDefault(-1) is >= 0 and int gone && Clear(MarkOn(gone))) { foreach (int i in Go(() => MarkOn(gone) + new Vector2(2, 2), 0.3f)) yield return i; foreach (int i in Wait(1.2f)) yield return i; hunted = true; Check("over the place where an enemy was seen it says how to hunt him", _c.TagSays.StartsWith("Two-finger tap hunt the "), $"\"{_c.TagSays}\""); foreach (int i in Keep("first-mark")) yield return i; } var p = FreeSpot(); foreach (int i in Go(() => p, 0.3f)) yield return i; foreach (int i in Wait(1.2f)) yield return i; string says = _c.TagSays; GD.Print($"     after {k} orders: \"{says}\""); if (k < 3) { Check("at a stop it says how to send a ship", says.StartsWith("Two-finger tap it goes there") || says.StartsWith("Two-finger tap cover") || says.Contains("form"), $"after {k} orders: \"{says}\""); foreach (int i in Wait(3)) yield return i; Check("and it stays while the pointer rests", _c.TagShows, $"after {k} orders"); } else Check("after three orders it is short", !says.StartsWith("Two-finger"), says); if (k == 0) foreach (int i in Keep("first-how")) yield return i;
            foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; if (k < 3) { Check("one finger keeps the ship and says how", _c.Chosen.Contains(own) && _c.TagSays.StartsWith("Two fingers:"), $"after {k}: {_c.Chosen.Count} chosen, \"{_c.TagSays}\""); if (k == 0) foreach (int i in Keep("first-one-finger")) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; }
            Check("and is let go with the next one", _c.Chosen.Count == 0, $"after {k}: {_c.Chosen.Count}"); foreach (int i in Choose(own)) yield return i; foreach (int i in Wait(2.6f)) yield return i; int before = _c.Given; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; Check("two fingers send it", _c.Given == before + 1, $"after {k}: {_c.Given - before}"); foreach (int i in Wait(1)) yield return i; if (k < 2) Check("and then it says how time goes on", _c.TagSays.StartsWith("Space bar"), $"after {k + 1} orders: \"{_c.TagSays}\""); if (_c.TagShows) { var beside = _c.Others.Where(o => o.Box.Intersects(_c.HelpBox.GrowIndividual(20, 0, 20, 0))).Select(o => o.Text).ToArray(); Check("no other words run into those at the pointer", beside.Length == 0, $"\"{_c.TagSays}\" and \"{string.Join("\", \"", beside)}\""); } Hit(Key.Space); foreach (int i in Wait(2)) yield return i; Hit(Key.Space); yield return 0; yield return 0;
        }
    }
    /// <summary>--space-trial first part=tag (the critic): the words at the pointer stay on their side of it while the hand goes about its ships as a hand does, they do not hop round it; and one order for all his ships is one order learnt, not five.</summary>
    IEnumerable<int> Tagged()
    {
        while (_c.Opening) { Hit(Key.Space); yield return 0; } if (!_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; int own = Mine().First(); foreach (int i in Choose(own)) yield return i;
        int hops = 0, sides = 0, pictures = 0, unseen = 0; bool glides = false; float most = 0, whole = 0; Vector2 was = new(9999, 0); string where = ""; for (int n = 0; n < 24; n++)
        {
            int ship = Mine().ElementAt(n % Mine().Count()); Vector2 p = default; for (int k = 0; k < 50; k++) { p = Spot(ship) + new Vector2(Any(-190, 190), Any(-140, 130)); if (Clear(p)) break; } if (!Clear(p)) continue;
            var hand = Go(() => p, Any(0.4f, 1.1f)).Concat(Wait(0.35f)); foreach (int i in hand)
            {
                yield return i; pictures++; if (!_c.TagShows) { unseen++; was = new(9999, 0); continue; } var off = _c.TagOff; if (was.X < 9000 && off.DistanceTo(was) is > 12 and var hop) { if (!glides) sides++; glides = true; hops++; whole += hop; most = Math.Max(most, hop); if (where.Length < 700) where += $" {n}:{was:0}->{off:0} calm {_c.Calm:0.00};"; } else glides = false; was = off;
            }
        }
        GD.Print($"TAG {pictures} pictures, {pictures * Dt:0} s of a hand among his ships: the words change sides {sides} times, in {hops} pictures, {whole / Math.Max(1, hops):0} pixels in one picture, {most:0} at most, not shown in {unseen};{where}"); Check("the words glide round the pointer, they do not hop", most < 90 * Dt * 60, $"{most:0} pixels in one picture of {Dt * 1000:0} ms");
        foreach (float often in new[] { 1, 0.6f }) foreach (int i in Restless(own, often)) yield return i;
        GD.Print($"TAG orders learnt before: {SpaceCommand.SentSoFar}, ships {Mine().Count()}"); _ctrl = true; Hit(Key.A); _ctrl = false; foreach (int i in Wait(0.3f)) yield return i; var q = FreeSpot(); foreach (int i in Go(() => q, 0.3f)) yield return i; foreach (int i in Wait(1)) yield return i; string says = _c.TagSays; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; yield return 0;
        q = FreeSpot(); foreach (int i in Go(() => q, 0.3f)) yield return i; foreach (int i in Wait(1)) yield return i; GD.Print($"TAG {_c.Chosen.Count} ships, one tap: orders learnt {SpaceCommand.SentSoFar}; the words before \"{says}\", after \"{_c.TagSays}\""); Check("one tap is one order learnt", SpaceCommand.SentSoFar == 1, $"{SpaceCommand.SentSoFar}");
    }
    /// <summary>The critic's hand: quick and slow strokes among his ships and stops between them, with events that come when they like. Where is the ghost, does its way go out, do the rings flicker?</summary>
    string _placed = "", _placing1 = "";
    IEnumerable<int> Restless(int own, float events)
    {
        int pictures = 0, off60 = 0, dark = 0, gone = 0, flips = 0, moves = 0; float worst = 0, clear1 = 0, bow = 0, hop = 0, calm = 1, dir = 0; string where = "", after = ""; int late = 0; float lateMost = 0, free = 99999; var episodes = new List<string>(); var sent = new Queue<Vector2>(); (Vector3 At, float Nose) was = default; Vector3 hand = default; float length = View.Ship(own).Class.LengthMm / 1000f;
        for (int n = 0; n < 24; n++)
        {
            int ship = Mine().ElementAt(n % Mine().Count()); Vector2 p = default; for (int k = 0; k < 50; k++) { p = Spot(ship) + new Vector2(Any(-190, 190), Any(-140, 130)); if (Clear(p)) break; } if (!Clear(p)) continue; var a = _at; int steps = (int)(Any(0.25f, 1.1f) / Dt);
            for (int k = 1; k < steps + 15; k++)
            {
                var at = a.Lerp(p, Mathf.SmoothStep(0, 1, Math.Min(1, k / (float)steps))); if (Any(0, 1) < events || k == steps) { Send(new InputEventMouseMotion { Position = Window(at), GlobalPosition = Window(at), Relative = Window(at - _at) }); _at = at; } sent.Enqueue(_at); yield return 0; if (sent.Count < 2) continue; var now = _c.FieldAt(sent.Dequeue()); pictures++;
                float c = _c.Calm, d = c - calm; if (Math.Abs(d) > 0.02f) { if (dir != 0 && Math.Sign(d) != Math.Sign(dir)) flips++; dir = d; } calm = c; var g = _c.GhostNow; _placed = _placing1; _placing1 = _c.Placing; if (!_c.Placing.StartsWith("Move") && !_c.Placing.StartsWith("Escort")) { was = default; continue; } if (g == default) { gone++; was = default; continue; } if (_c.WayLit < 0.1f) dark++;
                if (_c.Placing.StartsWith("Move")) { moves++; float o = g.At.DistanceTo(now); if (o > 60) off60++; float rock = View.Scene.RockCircles.Select(r => SpaceLog.Place(r.X, r.Y) with { Y = now.Y } is var q ? q.DistanceTo(now) - r.R / 1000f : 0).DefaultIfEmpty(99999).Min(); if (o > 200) { free = Math.Min(free, rock); if (late == 0) after = _placed; late++; lateMost = Math.Max(lateMost, o); } else { if (late > 0) episodes.Add($"{n}:{k} {late} pictures, {lateMost:0} m, after \"{after}\", rock {free:0} m"); late = 0; lateMost = 0; free = 99999; } if (rock > length * 0.75f) clear1 = Math.Max(clear1, o); if (o > worst) { worst = o; where = $"stroke {n}, picture {k} of {steps}, calm {c:0.00}, the pointer {rock:0} m from the edge of a rock"; } } if (was != default) { bow = Math.Max(bow, Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(was.Nose), Mathf.DegToRad(g.Nose)))) / Dt); hop = Math.Max(hop, g.At.DistanceTo(was.At) - now.DistanceTo(hand)); } (was, hand) = (g, now);
            }
        }
        GD.Print($"TAG restless hand, an event in {events * 100:0} of 100 pictures, {pictures} pictures, {moves} of them a move, a ship of {length:0} m: the ghost over 60 m off in {off60}, {worst:0} m at most ({where}), {clear1:0} m where no rock is near; farther than 200 m: {string.Join("; ", episodes.Take(14))}; {hop:0} m in one picture, bow {bow:0} degrees a second, gone in {gone}, its way dark in {dark}, the rings turn round between brighter and darker {flips} times ({flips / (pictures * Dt):0.0} a second)");
    }
    Rect2 HullBox(int ship) { var s = _c.Scene.Ships[ship]; var (at, bow) = (Spot(ship), s.Long / 2 / (_c.Eye.Across / Size.X)); return new Rect2(at - new Vector2(bow, bow * 0.6f), new Vector2(bow, bow * 0.6f) * 2); }
}
