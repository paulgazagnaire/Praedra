using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Choosing a destination (Paul, 26 December, 21:13 and 21:15; orders 171 and 172): --space-trial flow [place=graveyard|yard own= foe= from=] fps=60 moves a real pointer round the wrecks, sixty pictures a second with three rounds of the battle's thread in each, fewer than a Mac has time for;
// part=taps: only the clicks. part=lines shots=DIR takes the pictures of the lines
public partial class SpaceFilm
{
    IEnumerable<int> Flows()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "flow", Opens = false, StopsAtContact = false, ByHand = Real ? 0 : Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "graveyard"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Mandate II*3+Writ*2")), Rules.SpaceFleet.Parse(Opt("foe", "Rake*2+Grudge*2+Dodger"))] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; foreach (int i in Opt("part", "") == "lines" ? LinesTaken() : Opt("part", "") == "hand" ? HandTaken() : FlowsRound(Opt("part", "") == "taps")) yield return i;
    }

    /// <summary>One picture with nearly every line of the battle's screen: rings and shields, the chosen ship, ways that are given, the ghost with its bow mark, its way, its reach and its wedges; and one with the pointer on an enemy.</summary>
    IEnumerable<int> LinesTaken()
    {
        int big = Mine().OrderByDescending(s => View.Ship(s).Class.LengthMm).First(); foreach (int i in Choose(big)) yield return i; if (_c.Paused) Hit(Key.Space);
        foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 0))); while (!Foes().Any() && _c.Clock < 200) { _c.Hurry(_c.Clock + 1); yield return 0; } foreach (int i in Wait(3)) yield return i; if (!_c.Paused) Hit(Key.Space); yield return 0;
        var at = _c.Scene.Ships[big].Flight.Place(_c.Clock); foreach (float wide in new[] { 5000f, 9000f })
        {
            Over(at, wide, 0); foreach (int i in Wait(0.3f)) yield return i; var p = Size * new Vector2(0.63f, 0.42f); for (int k = 0; k < 400 && !(Clear(p) && Open(_c.FieldAt(p))); k++) p = Size * new Vector2(Any(0.55f, 0.72f), Any(0.3f, 0.6f)); foreach (int i in Go(() => p, 0.3f)) yield return i; foreach (int i in Wait(2)) yield return i;
            Check("a ghost is in the picture", _c.Lying.Any(l => l.Ship == big), _c.WhyGone); foreach (int i in Keep($"ghost-{wide:0}")) yield return i;
        }
        if (Foes().Any()) { int foe = Foes().First(); Over((at + _c.Scene.Ships[foe].Flight.Place(_c.Clock)) / 2, 11000, 0); foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Go(On(foe), 0.3f)) yield return i; foreach (int i in Wait(2)) yield return i; foreach (int i in Keep("enemy")) yield return i; }
    }

    /// <summary>
    /// The pointer goes slowly round three wrecks, ten seconds each, so far off that the biggest ship has room everywhere. In every picture the ghost lies under it; it never jumps, its bow turns no faster than 400 degrees a second, and its way changes sides at most twice a round. Then it runs across the
    /// field and stops: what needs a quiet hand is quiet meanwhile and there again soon after. Then twenty taps: what lies there afterwards is what was seen. And what all that costs in a picture.
    /// </summary>
    IEnumerable<int> FlowsRound(bool taps)
    {
        float from = F("from", 0); int big = Mine().OrderByDescending(s => View.Ship(s).Class.LengthMm).ThenBy(s => s).First(); if (from > 0) { foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 0))); if (_c.Paused) Hit(Key.Space); yield return 0; yield return 0; while (_c.Clock < from) { _c.Hurry(Math.Min(from, _c.Clock + 1)); yield return 0; } if (!_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.3f)) yield return i; }
        foreach (int i in Choose(big)) yield return i; var c = View.Ship(big).Class; float length = c.LengthMm / 1000f, room = c.RockRoomMm / 1000f; var here = _c.Scene.Ships[big].Flight.Place(_c.Clock); var took = new List<double>(); var asks = new List<double>();
        var rocks = View.Scene.Rocks.SelectMany(r => r.Circles).Select(q => (At: SpaceLog.Place(q.X, q.Y), R: q.R / 1000f)).ToArray(); var some = rocks.Where(r => r.R > 150 && r.At.DistanceTo(here) is > 2000 and < 7000 && r.At.Length() < _c.Scene.Radius - 2500).OrderByDescending(r => r.R).Take(3).ToArray();
        bool Room(Vector3 at) => rocks.All(r => r.At.DistanceTo(at) > r.R + room + 20) && View.Ships.All(s => s.Id == big || _c.Scene.Ships[s.Id].Flight.Place(_c.Clock).DistanceTo(at) > length + s.Class.LengthMm / 1000f + 400); int round = 0;
        if (!taps) foreach (var rock in some)
        {
            round++; Over((here + rock.At) / 2, Math.Max(7000, here.DistanceTo(rock.At) * 2.6f), 0); foreach (int i in Wait(0.4f)) yield return i; float far = rock.R + room + 80; Vector3 On(float t) => rock.At + new Vector3(Mathf.Sin(t * Mathf.Tau), 0, Mathf.Cos(t * Mathf.Tau)) * far; Vector2 Pix(float t) => _c.Scene.Cam.UnprojectPosition(On(t)); if (Enumerable.Range(0, 60).Count(k => Clear(Pix(k / 60f))) < 50) { GD.Print($"     wreck {round} lies too near a panel"); continue; }
            foreach (int i in Go(() => Pix(0), 0.3f)) yield return i; foreach (int i in Wait(1)) yield return i; float began = _now, seconds = F("seconds", 10); Vector3 was = _c.GhostNow.At, hand = _c.FieldAt(_at); float bow = _c.GhostNow.Nose, most = 0, turn = 0, off = 0, side = 0, free = 0; int sides = 0, pictures = 0, jumps = 0, spins = 0, lost = 0; string where = "", how = ""; var sent = new Queue<Vector2>();
            while (_now - began < seconds)
            {
                var p = Pix((_now - began) / seconds); Send(new InputEventMouseMotion { Position = Window(p), GlobalPosition = Window(p), Relative = Window(p - _at) }); _at = p; sent.Enqueue(p); yield return 0; if (sent.Count < 2) continue; var p1 = sent.Dequeue(); float dt = Dt; pictures++; var ghost = _c.GhostNow; if (!_c.Placing.StartsWith("Move -1")) { was = default; free = 0; continue; } /* he is upon another ship: that is another order */ if (ghost == default) { lost++; continue; } var now = _c.FieldAt(p1); // the event arrives with the next picture, and this runs before the screen does
                if (was == default) (was, hand, bow) = (ghost.At, now, ghost.Nose); float jump = ghost.At.DistanceTo(was) - now.DistanceTo(hand), may = length * 0.1f * Math.Max(1, dt / 0.016f); if (jump > most) (most, where) = (jump, $"{(_now - began):0.0} s"); if (jump > may) jumps++; float swing = Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(bow), Mathf.DegToRad(ghost.Nose)))) / dt; if (swing > turn) (turn, how) = (swing, $"{(_now - began):0.0} s"); if (swing > 420) spins++; free = Room(now) ? free + dt : 0; if (free > 0.4f) off = Math.Max(off, ghost.At.DistanceTo(now)); /* beside a rock it lies off the pointer, and glides back to it */ (was, hand, bow) = (ghost.At, now, ghost.Nose); took.Add(_c.LastPicture); asks.Add(_c.Asking);
                var way = _c.WayDrawn(big); if (way.Count > 2) { int k = Enumerable.Range(0, way.Count).MinBy(i => way[i].DistanceTo(rock.At)); var on = way[Math.Min(k + 1, way.Count - 1)] - way[Math.Max(0, k - 1)]; var to = rock.At - way[k]; float cross = (on.X * to.Z - on.Z * to.X) / Math.Max(1, on.Length()); if (k > way.Count / 20 && k < way.Count * 19 / 20 && Math.Abs(cross) > rock.R * 0.8f) { /* only a way that goes on past the wreck has a side */ if (side != 0 && Math.Sign(cross) != Math.Sign(side)) sides++; side = cross; } }
            }
            string what = $"wreck {round}, {rock.R:0} m, {here.DistanceTo(rock.At) / 1000:0.0} km off, {pictures} pictures"; Check("there is a ghost in every picture", lost == 0, $"{what}: none in {lost}"); Check("it lies under the pointer", off < 5, $"{what}: up to {off:0} m off"); Check("it never jumps", jumps == 0, $"{what}: {jumps} times, by {most:0} m at {where}"); Check("its bow turns, it does not flip", spins == 0, $"{what}: {spins} pictures over 420 degrees a second, up to {turn:0} at {how}"); Check("its way changes sides twice a round at most", sides <= 2, $"{what}: {sides} times"); GD.Print($"     {what}: ghost {most:0} m more than the pointer at most, bow up to {turn:0} degrees a second, sides {sides}, off the pointer {off:0.0} m");
        }
        if (!taps) Check("there were wrecks to go round", round > 0, "none"); foreach (int i in Keep("1-round")) yield return i;
        // it runs, and it stops
        Over(here, 9000, 0); foreach (int i in Wait(0.4f)) yield return i; for (int n = 0; n < 6 && !taps; n++) { Vector2 a = Size * new Vector2(0.30f, 0.30f + 0.05f * n), b = Size * new Vector2(0.72f, 0.55f - 0.04f * n); if (n % 2 == 1) (a, b) = (b, a); foreach (int i in Go(() => a, 0.3f)) yield return i; foreach (int i in Wait(0.5f)) yield return i; float least = 1, behind = 0; int without = 0; var ran = new Queue<Vector2>(); foreach (int i in Go(() => b, 0.5f)) { least = Math.Min(least, _c.Calm); if (_c.GhostNow is var g && g == default) without++; else if (ran.Count == 2 && _c.FieldAt(ran.Dequeue()) is var hand && Room(hand)) behind = Math.Max(behind, g.At.DistanceTo(hand)); ran.Enqueue(_at); yield return i; } if (n == 0) foreach (int i in Keep("2-it-runs")) yield return i; Check("the rings step back while it runs", least < 0.5f, $"run {n}: {least:0.00}"); Check("the ghost stays with it", without == 0 && behind < 5, $"run {n}: gone in {without}, {behind:0} m behind"); foreach (int i in Wait(0.6f)) yield return i; Check("and they are there when it rests", _c.Calm > 0.95f, $"run {n}: {_c.Calm:0.00}"); } foreach (int i in Keep("3-it-rests")) yield return i;
        // what he saw is what he gets
        for (int n = 0; n < 20; n++)
        {
            foreach (int i in Choose(big)) yield return i; var p = FreeSpot(); foreach (int i in Go(() => p, Any(0.15f, 0.5f))) yield return i; foreach (int i in Wait(n % 2 == 0 ? 0 : 0.5f)) yield return i; var saw = _c.GhostNow; if (saw == default) { Check("what he saw stays after the tap", false, $"tap {n}: no ghost under the pointer"); continue; }
            Mouse(MouseButton.Right, true); Mouse(MouseButton.Right, false); float tapped = _now, turned = 0, went = 0, hop = 0; int bare = 0; Vector3? lay = null; yield return 0; yield return 0; var on = n % 4 == 0 ? FreeSpot() : p; var hand = Go(() => on, 0.4f).GetEnumerator(); while (_now - tapped < 1.2f) { if (!hand.MoveNext()) yield return 0; else yield return hand.Current; /* every fourth time the hand goes on at once, and another ghost with it */ if (_c.Lying.All(l => l.Ship != big)) { bare++; continue; } var lies = _c.Lying.First(l => l.Ship == big).At; went = Math.Max(went, lies.DistanceTo(saw.At)); hop = Math.Max(hop, lies.DistanceTo(lay ?? lies)); lay = lies; } if (_c.WayOf(big) is { } w) turned = Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(saw.Nose), Mathf.DegToRad(SpaceLog.Nose(w.Rest.H)))));
            Check("what he saw stays after the tap", bare == 0 && hop < length * 0.1f && (n % 2 == 0 || went < 60) /* the even ones come while the hand still moves: what was seen last lay a picture before the click */, $"tap {n}: gone in {bare} pictures, moved by {went:0} m, {hop:0} in one picture"); if (n % 2 == 1) Check("and the bow is the one he saw", turned < 30, $"tap {n}: {turned:0} degrees another way"); GD.Print($"     tap {n}: moved {went:0} m, bow {turned:0} degrees");
        }
        took.Sort(); asks.Sort(); if (asks.Count > 0) GD.Print($"     one move of the pointer costs the picture {asks.Average():0.00} ms (question and lines; half {asks[asks.Count / 2]:0.00}, 95 of 100 {asks[asks.Count * 95 / 100]:0.00}, most {asks[^1]:0.0}), all of the screen's work {took.Average():0.00} ms");
    }

    /// <summary>
    /// A hand as it is (the critic, 26 December): a trackpad does not move the pointer in every picture, and the rings and the names of the guns must not flicker for it. The pointer runs across an own ship and across an enemy: the ghost stays with it and its way does not go out; and it goes across slowly:
    /// then the ghost may lie beside that ship as long as the pointer is upon it, and is back under the pointer at once. When a ship is chosen the first bow comes without a jump. And all ships at once, round a circle that leads across some of them.
    /// </summary>
    IEnumerable<int> HandTaken()
    {
        int big = Mine().OrderByDescending(s => View.Ship(s).Class.LengthMm).ThenBy(s => s).First(); foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 0))); if (_c.Paused) Hit(Key.Space); yield return 0; yield return 0; while (!Foes().Any() && _c.Clock < 200) { _c.Hurry(_c.Clock + 1); yield return 0; } if (!_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Choose(big)) yield return i;
        var at = _c.Scene.Ships[big].Flight.Place(_c.Clock); float length = View.Ship(big).Class.LengthMm / 1000f; Over(at, 9000, 0); foreach (int i in Wait(0.4f)) yield return i;
        void To(Vector2 p) { Send(new InputEventMouseMotion { Position = Window(p), GlobalPosition = Window(p), Relative = Window(p - _at) }); _at = p; }
        Vector2 a = Size * new Vector2(0.32f, 0.30f), b = Size * new Vector2(0.70f, 0.45f); foreach (float speed in new[] { 150f, 250f, 350f }) foreach (int mode in new[] { 1, 2, 3 })
        {
            To(a); foreach (int i in Wait(0.7f)) yield return i; float far = 0, last = 1, sum = 0; int n = 0, words = 0; while (far < a.DistanceTo(b) && n < 90) { far += speed * Dt; n++; if (mode == 1 || mode == 2 && n % 3 != 0 || mode == 3 && n % 2 == 0) To(a.Lerp(b, Math.Min(1, far / a.DistanceTo(b)))); yield return 0; float c = _c.Calm; if (n > 30) { sum += Math.Abs(c - last); if (c > 0.6f != last > 0.6f) words++; } last = c; }
            string how = $"{speed / Tall1:0} pixels a second, {(mode == 1 ? "in every picture" : mode == 2 ? "in two of three pictures" : "in every other picture")}: the rings go up and down by {sum:0.00} together, the names {words} times"; Check("an uneven hand makes nothing flicker", sum / Math.Max(1, n - 30) < 0.02f && words <= 1, how); GD.Print($"     {how}");
        }
        foreach (bool own in new[] { true, false }) foreach (float takes in new[] { 1f, 4f })
        {
            int over = (own ? Mine().Where(s => s != big) : Foes()).OrderBy(s => _c.Scene.Ships[s].Flight.Place(_c.Clock).DistanceTo(at)).FirstOrDefault(-1); if (over < 0) { Check("there was a ship to cross", false, own ? "none of his" : "no enemy"); continue; } var there = _c.Scene.Ships[over].Flight.Place(_c.Clock); Over((at + there) / 2, Math.Max(9000, at.DistanceTo(there) * 2.2f), 0); foreach (int i in Wait(0.4f)) yield return i;
            var side = new Vector2(0, 170); To(Spot(over) - side); foreach (int i in Wait(1)) yield return i; var from = Spot(over) - side; int gone = 0, dark = 0, after = 0, kept = 0; float most = 0, late = 0, hop = 0, bow = 0; var was = _c.GhostNow; var sent = new Queue<Vector2>(); Vector3 hand = default; for (int n = 1; n <= (takes + 0.4f) / Dt; n++)
            {
                To(from.Lerp(from + side * 2, Math.Min(1, n * Dt / takes))); sent.Enqueue(_at); yield return 0; if (sent.Count < 2) continue; var now = _c.FieldAt(sent.Dequeue()); var g = _c.GhostNow; kept = _c.Placing == "" ? (int)(0.25f / Dt) : kept - 1; /* he is on the end of a way that he has given and could take hold of it: no ghost lies over that, by design */ if (g == default) { if (kept <= 0) gone++; continue; } bool free = _c.Placing.StartsWith("Move -1") && Clear1(now); after = free ? after + 1 : 0; float off = g.At.DistanceTo(now); if (_c.Calm < 0.2f) most = Math.Max(most, off); if (after * Dt > 0.25f) late = Math.Max(late, off); if (_c.WayLit < 0.1f && kept <= 0) dark++; if (was != default && hand != default) { hop = Math.Max(hop, g.At.DistanceTo(was.At) - now.DistanceTo(hand)); float q = Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(was.Nose), Mathf.DegToRad(g.Nose)))) / Dt; if (q > 420) GD.Print($"     picture {n}: from {was.Nose:0} to {g.Nose:0}, {_c.Placing}, gone so far {gone}"); bow = Math.Max(bow, q); } (was, hand) = (g, now);
            }
            bool Clear1(Vector3 p) => View.Ships.All(s => s.Id == big || _c.Scene.Ships[s.Id].Flight.Place(_c.Clock).DistanceTo(p) > (length + s.Class.LengthMm / 1000f) / 2 + 250) && View.Scene.RockCircles.All(r => SpaceLog.Place(r.X, r.Y).DistanceTo(p) > r.R / 1000f + View.Ship(big).Class.RockRoomMm / 1000f + 20);
            string what = $"across {(own ? "an own" : "an enemy")} {View.Ship(over).Class.Name} in {takes:0} s: {most:0} m off while it runs, {late:0} m off a quarter of a second after it, {hop:0} m in one picture, bow {bow:0} degrees a second, gone in {gone}, its way dark in {dark}"; GD.Print($"     {what}"); Check("the ghost runs with the pointer across a ship", most < 60 && gone == 0, what); Check("its way does not go out", dark == 0, what); Check("it is back under the pointer when that ship is behind it", late < 60, what); Check("its bow does not flip there", bow < 420, what);
        }
        Over(at, 9000, 0); foreach (int i in Wait(0.3f)) yield return i; for (int k = 0; k < 6; k++) { Hit(Key.Escape); var p = FreeSpot(); To(p); foreach (int i in Wait(0.6f)) yield return i; Hit(_c.KeyOf(big)); float was = float.NaN, most = 0; for (int n = 0; n < 40; n++) { yield return 0; var g = _c.GhostNow; if (g == default) continue; if (!float.IsNaN(was)) most = Math.Max(most, Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(was), Mathf.DegToRad(g.Nose)))) / Dt); was = g.Nose; } Check("the first bow turns, it does not flip", !float.IsNaN(was) && most < 420, $"{k}: {most:0} degrees a second"); }
        _ctrl = true; Hit(Key.A); _ctrl = false; To((a + b) / 2 + new Vector2(130, 0)); foreach (int i in Wait(1)) yield return i;
        {
            var before = _c.GhostsNow.ToDictionary(g => g.Ship, g => (g.At, g.Nose, Hand: _c.FieldAt(_at), When: 1)); var sent = new Queue<Vector2>(); var asks = new List<double>(); float hop = 0, bow = 0, whole = 4, back = 0; string kind = ""; int turned = -99; for (int n = 1; n < whole / Dt; n++) { float t = n * Dt / whole * Mathf.Tau; To((a + b) / 2 + new Vector2(MathF.Cos(t), MathF.Sin(t)) * 130); sent.Enqueue(_at); yield return 0; if (sent.Count < 2) continue; var now = _c.FieldAt(sent.Dequeue()); asks.Add(_c.Asking); if (kind != _c.Placing) (kind, turned) = (_c.Placing, n); bool same = n - turned > 0.3f / Dt; /* upon another ship it is another order, and they go to other places: fast, but they go */ foreach (var g in _c.GhostsNow) { if (before.TryGetValue(g.Ship, out var o) && n - o.When < 0.35f / Dt /* one that was gone for longer, because the pointer was upon that ship, comes as a new one */) { int since = Math.Max(1, n - o.When); float went = (g.At.DistanceTo(o.At) - now.DistanceTo(o.Hand)) / since; if (same) hop = Math.Max(hop, went); else back = Math.Max(back, went); bow = Math.Max(bow, Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(o.Nose), Mathf.DegToRad(g.Nose)))) / Dt / since); } before[g.Ship] = (g.At, g.Nose, now, n); } }
            asks.Sort(); string what = $"{_c.Chosen.Count} ships at once: {hop:0} m in one picture at most, {back:0} right after the pointer came upon a ship or left it, bows {bow:0} degrees a second, question and lines {asks.Average():0.00} ms, 95 of 100 {asks[asks.Count * 95 / 100]:0.00}"; GD.Print($"     {what}"); Check("all ghosts at once: none jumps", hop < length * 0.35f, what); Check("and no bow flips", bow < 420, what);
        }
    }
    float Tall1 => Size.Y / 1080f;
}
