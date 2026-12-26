using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The checks of order 152, time to decide: --space-trial dying setup=what-the-hand-left seeds=1,2 [part=stops|off|twice|watched|told] [shots=DIR]
public partial class SpaceFilm
{
    int _asked1, _late1, _quiet1, _spared; // stops; stops that came later because of an order; none because of one; ships that nothing could be done for
    IEnumerable<int> Dyings()
    {
        string part = Opt("part", ""), setup = _c.Setup; var seeds = Opt("seeds", "1").Split(',').Select(ulong.Parse).ToArray(); foreach (ulong seed in seeds)
        {
            if (part is "" or "stops") foreach (int i in StopsFor(setup, seed)) yield return i; if (part is "off") foreach (int i in NeverStops(setup, seed, true)) yield return i; if (part is "both") foreach (int i in OneForBoth(setup, seed)) yield return i; if (part is "watched") foreach (int i in NeverStops(setup, seed, false)) yield return i; if (part is "" or "twice") foreach (int i in Twice(setup, seed)) yield return i; if (part is "first") foreach (int i in WhoGoesFirst(setup, seed)) yield return i; if (part is "told" && (_late1 == 0 || _quiet1 == 0)) foreach (int i in Told1(setup, seed)) yield return i; // as many battles as it takes
        }
        if (part is "first") { GD.Print($"     {setup}: the enemy was named {_named} times, went first {_right1} times; not named {_asked1 - _named} times, went first all the same {_spared} times"); Check("it stopped for somebody", _asked1 > 0, setup); Check("who is said to go first goes first two times of three at the least", _named < 3 || _right1 * 3 >= _named * 2, $"{setup}: {_right1} of {_named}"); }
        if (part is "both") Check("it stopped for both, an enemy in sight and a dying ship", _asked1 > 0 && _spared > 0, $"{setup}: {_asked1}, {_spared}");
        if (part is "told") Check("both were tried", _late1 > 0 && _quiet1 > 0, $"{setup}: {_late1}, {_quiet1}");
        if (part is "" or "stops") Check("a big ship was dying and the battle stopped for it", _asked1 > 0, $"{setup}: {_asked1}"); // a trial in which nothing happens has tried nothing
    }
    int _named, _right1; // stops that named an enemy that goes first; those in which it did
    /// <summary>"Your Edict is dying, 29 s left, the Barricade 12 s": whether that came true when nobody does anything about it, `part=first`. Never an own ship among those who are on it (the Admiral, 26 December, 17:28).</summary>
    IEnumerable<int> WhoGoesFirst(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, false)) yield return i; _c.StopsForDying = true; if (_c.Paused) Hit(Key.Space); var told = new List<(int Me, int Foe, int On, float At, float Mine, float Its)>(); var lives = new Dictionary<int, List<(int Tick, long Hull, long Shield)>>(); while (View.Result == null && _c.Clock < 400)
        {
            yield return 0; foreach (var s in View.Ships) { if (!lives.TryGetValue(s.Id, out var l)) lives[s.Id] = l = new(); if (l.Count == 0 || l[^1].Tick < View.Tick) l.Add((View.Tick, s.Hull, s.Shield)); } if (!_c.Paused) continue; if (_c.DyingOnes.Count == 0) { Hit(Key.Space); continue; } foreach (int i in Wait(1.4f)) yield return i; int me = _c.DyingOnes[0], foe = _c.DyingOnes.Count == 1 ? _c.GoesFirst(me) : -1; var on = _c.OnIt1(me); string where = $"seed {seed}, {_c.Clock:0} s, {_c.Log.Ships[me].Class}";
            Check("nobody of one's own is on it", on.All(o => View.Ship(o) is { } s && s.Side != _c.Side), $"{where}: {string.Join(", ", on.Select(o => _c.Log.Ships[o].Class))}"); string its = foe < 0 ? "" : $", the {_c.Log.Ships[foe].Class} {Math.Max(1, Mathf.RoundToInt(_c.StillFor(foe)))} s. ";
            Check("the words name the enemy that goes first, and nobody else", foe < 0 ? !_c.WaitsSays.Contains(" s left, the ") && !_c.Helps.Contains("goes first") : _c.WaitsSays.Contains(its) && _c.Helps.StartsWith($"The {_c.Log.Ships[foe].Class} goes first if both fight on."), $"{where}: {_c.WaitsSays} / {_c.Helps}"); if (on.Length > 0 && lives.TryGetValue(on[0], out var life)) GD.Print($"     {where}: the {_c.Log.Ships[on[0]].Class} has {life[^1].Hull * 100 / View.Ship(on[0]).Class.HullMilli} of 100, shield {life[^1].Shield / 1000}; by the last 6, 10, 15 and 20 s it lasts {string.Join(", ", new[] { 60, 100, 150, 200 }.Select(w => { var then = life.First(x => x.Tick >= View.Tick - w); long lost = then.Hull - life[^1].Hull; return lost <= 0 ? "ever" : $"{life[^1].Hull * (w / 10f) / lost:0}"; }))} s"); told.Add((me, foe, on.Length > 0 ? on[0] : -1, _c.Clock, _c.StillFor(me), foe < 0 ? 0 : _c.StillFor(foe))); if (foe >= 0) foreach (int i in Keep($"first-{seed}-{told.Count}")) yield return i; Hit(Key.Space); yield return 0;
        }
        float Dead(int ship) => ship < 0 ? 1e9f : _c.Log.Deaths.Where(d => d.Ship == ship).Select(d => d.At).DefaultIfEmpty(1e9f).Min(); foreach (var (me, foe, on, at, mine, its) in told)
        {
            _asked1++; float i = Dead(me), it = Dead(foe >= 0 ? foe : on); if (foe >= 0) { if (it < 1e8f || i < 1e8f) _named++; /* neither of them: it says nothing */ if (it < i) _right1++; } else if (it < i) _spared++; GD.Print($"     seed {seed}, {at:0} s: the {_c.Log.Ships[me].Class} had {mine:0} s left, {(foe < 0 ? "nobody was said to go first" : $"the {_c.Log.Ships[foe].Class} {its:0} s")}; it died after {Said(i)}, {(on < 0 && foe < 0 ? "nobody on it" : $"the {_c.Log.Ships[foe >= 0 ? foe : on].Class} after {Said(it)}")}"); string Said(float t) => t >= 1e8f ? "never" : $"{t - at:0} s";
        }
    }
    readonly Dictionary<int, List<(int Tick, long Hull)>> _left1 = new();
    /// <summary>Less than a third of its hull, or it loses the rest within half a minute: worked out here once more, out of nothing but what the player's side sees. To be asked in every step.</summary>
    bool Low(int ship)
    {
        if (View.Ship(ship) is not { Class.Small: false } s) return false; if (!_left1.TryGetValue(ship, out var l)) _left1[ship] = l = new(); l.Add((View.Tick, s.Hull)); while (l.Count > 1 && l[1].Tick <= View.Tick - 60) l.RemoveAt(0); long lost = l[0].Hull - s.Hull; return lost > 0 && (s.Hull * 100 < s.Class.HullMilli * 33 || s.Hull * 100 < s.Class.HullMilli * 80 && s.Hull * 6 <= lost * 30);
    }

    /// <summary>So many seconds it lasts, as fast as it lost its hull in the last six; asked after <see cref="Low"/>.</summary>
    float Rest1(int ship) => View.Ship(ship) is { } s && _left1.TryGetValue(ship, out var l) && l[0].Hull > s.Hull ? s.Hull * 6f / (l[0].Hull - s.Hull) : float.PositiveInfinity;

    /// <summary>Both kinds of stops in one battle, as a player has them: the space bar is never answered with the next stop in the same moment, and a stop for a dying ship has three seconds of peace behind it (played on 26 December: twice within one second).</summary>
    IEnumerable<int> OneForBoth(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, true)) yield return i; _c.StopsForDying = true; if (_c.Paused) Hit(Key.Space); float last = -99; bool died = false; string was = ""; while (View.Result == null && _c.Clock < 330)
        {
            yield return 0; if (!_c.Paused) continue; foreach (int i in Wait(0.4f)) yield return i; bool dies = _c.WaitsSays.Contains(" dying"); if (dies) _asked1++; else _spared++; Check("no second stop in the same moment", _c.Clock - last > (died && !dies ? 2.9f : 0.5f), $"seed {seed}: \"{was}\" at {last:0.0} s, \"{_c.WaitsSays}\" at {_c.Clock:0.0} s"); (last, died, was) = (_c.Clock, dies, _c.WaitsSays); Hit(Key.Space); yield return 0;
        }
        GD.Print($"     seed {seed}: so far {_asked1} stops for a dying ship, {_spared} for an enemy in sight");
    }

    /// <summary>A battle that the simple leader fights for the player, until somebody is dying: then a hand helps with one of the three buttons, and it goes on.</summary>
    IEnumerable<int> StopsFor(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, false)) yield return i; _left1.Clear(); _c.StopsForDying = true; if (_c.Paused) Hit(Key.Space); var told = new HashSet<int>(); int stops = 0; float last = -99; while (View.Result == null && _c.Clock < 330)
        {
            yield return 0; var low = Mine().Where(i => Low(i) && !told.Contains(i)).ToArray(); if (low.Length == 0) { Check("it stops for nothing else", !_c.Paused, $"seed {seed}, {_c.Clock:0.0} s: {_c.WaitsSays}"); if (_c.Paused) Hit(Key.Space); continue; }
            bool Asked(int i, float least) => View.Ship(i).Order?.Kind != Rules.SpaceOrderKind.Retreat && Rest1(i) >= least; bool due = stops < 3 && _c.Clock - last >= 20.1f && low.Any(i => Asked(i, 4.5f)), may = stops < 3 && _c.Clock - last > 19.8f && low.Any(i => Asked(i, 3.5f)); if (!due) _spared += low.Count(i => Rest1(i) < 3.5f); string name = _c.Log.Ships[low[0]].Class; foreach (int i in low) told.Add(i); for (int i = 0; i < 4 && !_c.Paused; i++) yield return 0;
            foreach (int i in low) if (View.Ship(i) != null) Check("a line of news says it", _c.News.Any(n => n.StartsWith($"Your {_c.Log.Ships[i].Class} has ") && n.Contains(" of its hull left. ")), $"seed {seed}, {_c.Clock:0} s, the {name}: {string.Join(" / ", _c.News)}"); if (due || !may) Check("the battle stops when it is due, and only then", _c.Paused == due, $"seed {seed}, {_c.Clock:0} s, the {name}: {(due ? "due" : "not due")}, stops {stops}, last {last:0}"); if (!_c.Paused) continue;
            stops++; _asked1++; last = _c.Clock; int me = _c.DyingOnes.Count > 0 ? _c.DyingOnes[0] : -1; Check("for the ship that is dying", me >= 0 && low.Contains(me), $"seed {seed}: {me}, low {string.Join(" ", low)}"); if (me < 0) { Hit(Key.Space); continue; } foreach (int i in Helped(me, stops - 1, $"{seed}-{stops}")) yield return i; if (_c.Paused) Hit(Key.Space); yield return 0;
        }
        Check("at most three times", _c.DyingStops <= 3 && stops == _c.DyingStops, $"seed {seed}: {stops}, {_c.DyingStops}"); GD.Print($"     seed {seed}: {told.Count} big ones fell below a third, {stops} stops, {_spared} beyond help, {(View.Result == null ? "not over" : $"over after {_c.Clock:0} s")}");
    }

    IEnumerable<int> Helped(int me, int which, string at)
    {
        string name = _c.Log.Ships[me].Class; var on = _c.OnIt1(me); foreach (int i in Wait(1.6f)) yield return i; string where = $"{at}, {_c.Clock:0} s, {name}"; Check("the clock says why", _c.WaitsSays.Contains(" dying") && _c.WaitsSays.EndsWith("Space goes on"), $"{where}: {_c.WaitsSays}"); Check("it is chosen", _c.Chosen.Contains(me) && _c.Chosen.All(c => _c.DyingOnes.Contains(c)), $"{where}: {string.Join(" ", _c.Chosen)}");
        Check("it is in the free part of the picture", _c.Free(me), $"{where}: at {Spot(me)}"); var hid = View.Ships.Where(s => _c.Fires(s.Id) && new Rect2(Vector2.Zero, Size).HasPoint(Spot(s.Id)) && !_c.InPicture(s.Id)).Select(s => $"{s.Class.Name} at {Spot(s.Id)}").ToArray(); Check("nobody who fires lies under a panel", hid.Length == 0, $"{where}: {string.Join(", ", hid)}, {_c.Eye.Across:0} m across"); if (on.Length > 0) Check("and so is the one that hurts it most", _c.Free(on[0]), $"{where}: the {_c.Log.Ships[on[0]].Class} at {Spot(on[0])}, {_c.Eye.Across:0} m across"); var news = _c.News.FirstOrDefault(n => n.StartsWith($"Your {name} has ")) ?? ""; foreach (int o in on.Take(3)) Check("the news names who is on it", on.Length > 3 && o != on[0] || news.Contains(_c.Log.Ships[o].Class), $"{where}: {news}, on it {string.Join(" ", on.Select(q => _c.Log.Ships[q].Class))}");
        Check("the buttons that can help are lit", _c.Lit.Contains("Back up") && _c.Lit.All(b => b is "Back up" or "Retreat"), $"{where}: {string.Join(", ", _c.Lit)}"); bool leaves = _c.DyingOnes.Any(i => View.Ship(i) is { CannotLeave: null } d && (!SpaceCommand.Hurt(d) || !Rules.WayOut.TooLate(View, i))); Check("Retreat is lit when it still gets one of them out, and only then", _c.Lit.Contains("Retreat") == leaves, $"{where}: {string.Join(", ", _c.Lit)}"); GD.Print($"     {where}: {news} Lit: {string.Join(", ", _c.Lit)}. {_c.Helps}"); foreach (int i in Keep($"dying-{at}")) yield return i;
        int before = _c.Given, foe = _c.Worst(me); string button = new[] { "Back up", "Turn", "Retreat" }[which % 3]; if (button == "Retreat" && _c.Says("Retreat") == "not now") button = "Back up"; if (button == "Turn") { foreach (int i in Go(() => _c.ButtonAt("Turn"), 0.3f)) yield return i; yield return 0; Check("the line over the buttons says what the button does now", foe < 0 || _c.Fresh(me, foe) == null || _c.Helps.StartsWith("Turn. Its ") && _c.Helps.Contains(_c.Log.Ships[foe].Class), $"{where}: {_c.Helps}"); foreach (int i in Keep($"dying-{at}-turn")) yield return i; }
        var fresh = foe >= 0 ? _c.Fresh(me, foe) : null; if (button == "Turn") foreach (int i in Click(MouseButton.Left)) yield return i; else Hit(button == "Back up" ? Key.B : Key.R); yield return 0; if (button == "Turn" && fresh == null) { Check("no fresher side: it asks which way to look", _c.Says("Turn") == "on", where); Hit(Key.Escape); yield break; } if (button == "Back up" && foe < 0) { Check("nobody in sight: it asks where to", _c.Says("Back up") == "on", where); Hit(Key.Escape); yield break; }
        Check("one press gives the order", _c.Given > before, $"{where}, {button}: {_c.Given - before}, refused \"{_c.Refused}\""); Check("then the light is out", _c.Lit.Length == 0, $"{where}: {string.Join(", ", _c.Lit)}"); _c.Led = false; if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.4f)) yield return i; if (View.Ship(me) is not { } s) { _c.Led = true; yield break; }
        var o1 = s.Order; Vector2 mine = Flat1(s), its = foe >= 0 && View.Ship(foe) is { } f ? Flat1(f) : mine + Vector2.Up; float away = Mathf.RadToDeg((mine - its).Angle()), looks = Rules.SpaceMath.Direction((long)(its.X - mine.X), (long)(its.Y - mine.Y)) / 1e6f; static float Off(float a, float b) => MathF.Abs(Mathf.Wrap(a - b, -180, 180)); switch (button)
        {
            case "Back up": Check("it backs away from the one that hurts it most", o1 is { Kind: Rules.SpaceOrderKind.Back } && o1.Points.Length == 1 && new Vector2(o1.Points[0].X / 1000f, o1.Points[0].Y / 1000f) is var p && p.DistanceTo(its) > mine.DistanceTo(its) + 300 && Math.Abs(p.DistanceTo(mine) - 3000) < 900 && Off(Mathf.RadToDeg((p - mine).Angle()), away) <= 95, $"{where}: {o1?.Kind} to {(o1 is { Points.Length: > 0 } ? $"{o1.Points[0]}" : "nowhere")}, ship {mine}, enemy {its}"); Check("bow to it", o1?.Facing is { } a1 && Off(a1 / 1e6f, looks) < 40, $"{where}: {o1?.Facing / 1e6f:0} for {looks:0}"); break;
            case "Turn": float turned = fresh switch { Rules.GunArc.Bow => 0, Rules.GunArc.Starboard => 90, Rules.GunArc.Stern => 180, _ => 270 }; Check("its fresh side goes to the one that hurts it most", o1 is { Kind: Rules.SpaceOrderKind.Move, Facing: { } b1 } && Off(b1 / 1e6f + turned, looks) < 15, $"{where}: {o1?.Kind} {o1?.Facing / 1e6f:0}, side {fresh}, enemy at {looks:0}"); break;
            default: Check("it leaves", o1?.Kind == Rules.SpaceOrderKind.Retreat, $"{where}: {o1?.Kind}"); break;
        }
        GD.Print($"     {where}, {button}: {_c.RowSays(me)}"); foreach (int i in Wait(4)) { yield return i; foreach (int m in Mine()) Low(m); } foreach (int i in Keep($"dying-{at}-then")) yield return i; _c.Led = true; static Vector2 Flat1(Rules.ShipView s) => new(s.Motion.Xmm / 1000f, s.Motion.Ymm / 1000f);
    }

    /// <summary>Switched off on the "?" page, or in a battle that one only watches: it never stops, and the news says it all the same.</summary>
    IEnumerable<int> NeverStops(string setup, ulong seed, bool off)
    {
        foreach (int i in Fresh(setup, seed, true, false)) yield return i; _left1.Clear(); _c.StopsForDying = true; if (off) { _c.ToggleControls(); for (int i = 0; i < 3; i++) yield return 0; var box = _c.FindChildren("*", "CheckBox", true, false).OfType<CheckBox>().FirstOrDefault(b => b.Text == "A big ship of yours is dying"); Check("the switch is on the page, and on", box is { ButtonPressed: true }, "it is not"); if (box == null) yield break; foreach (int i in Go(() => box.GetGlobalRect().GetCenter(), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; Check("a click turns it off", !box.ButtonPressed, "still on"); foreach (int i in Keep("dying-page")) yield return i; _c.ToggleControls(); yield return 0; } else { RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, Watching = true, StopsAtContact = false, StopsForDying = true, ByHand = Dt, Led = true, Seed = seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; }
        for (int k = 0; k < 3 && _c.Paused; k++) { Hit(Key.Space); yield return 0; yield return 0; yield return 0; } var told = new HashSet<int>(); while (View.Result == null && _c.Clock < 480) { yield return 0; if (_c.Paused) { Check("it never stops", false, $"seed {seed}, {_c.Clock:0} s: {_c.WaitsSays}"); Hit(Key.Space); } foreach (int s in Mine().Where(i => Low(i) && !told.Contains(i)).ToArray()) { told.Add(s); if (!off) continue; for (int i = 0; i < 4; i++) yield return 0; if (View.Ship(s) != null) Check("the news says it all the same", _c.News.Any(n => n.StartsWith($"Your {_c.Log.Ships[s].Class} has ")), $"seed {seed}: {string.Join(" / ", _c.News)}"); } }
        Check("a big ship was dying in it", told.Count > 0, $"seed {seed}"); Check("no stop", _c.DyingStops == 0, $"seed {seed}: {_c.DyingStops}");
    }

    /// <summary>A ship that was ordered a moment before it falls below a third (found while playing Among the Dead: that Rake was lost without a word): the stop comes five seconds after that order. Ordered again when it is dying already: the player has decided, no stop.</summary>
    IEnumerable<int> Told1(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, false)) yield return i; _left1.Clear(); _c.StopsForDying = true; if (_c.Paused) Hit(Key.Space); var done = new HashSet<int>(); float last = -99; while (View.Result == null && _c.Clock < 330 && done.Count < 4)
        {
            yield return 0; if (_c.Paused) { last = _c.Clock; done.UnionWith(_c.DyingOnes); Hit(Key.Space); } int me = Mine().Where(i => !done.Contains(i) && View.Ship(i) is { Class.Small: false } s && s.Hull * 100 < s.Class.HullMilli * 97 && _c.OnIt1(i).Length > 0).DefaultIfEmpty(-1).First(); if (me < 0) { foreach (int m in Mine()) Low(m); continue; }
            string how = $"seed {seed}, {_c.Log.Ships[me].Class}"; bool again = _late1 > _quiet1; float told = -99, low = -1, stop = -1, rest = float.PositiveInfinity; bool asked = false, still = false; int stops = _c.DyingStops; done.Add(me); while (View.Ship(me) != null && View.Result == null && _c.Clock < 330) // a stop order every three seconds until it is dying
            {
                foreach (int m in Mine()) { bool l = Low(m); if (m == me && l && low < 0) { low = _c.Clock; if (again) foreach (int i in Order()) yield return i; } } if (low >= 0 && !asked && _c.Clock - told >= 5) { asked = true; rest = Rest1(me); still = Low(me); } if (low < 0 && _c.Clock - told >= 3) foreach (int i in Order()) yield return i; yield return 0;
                if (_c.DyingStops > stops) { if (_c.DyingOnes.Contains(me)) { stop = _c.Clock; break; } stops = _c.DyingStops; last = _c.Clock; Hit(Key.Space); } if (low >= 0 && _c.Clock - low > 9) break;
                IEnumerable<int> Order() { told = _c.Clock; if (_c.Chosen.Count != 1 || _c.Chosen[0] != me) foreach (int i in Choose(me)) yield return i; int g = _c.Given; Hit(Key.X); yield return 0; if (_c.Given == g) Check("the order is given", false, how); }
            }
            if (low < 0 || stops >= 3 || !again && (told + 5 - last < 20.3f || rest < 4.5f || asked && !still /* it has got away in the meantime */ || stop < 0 && !asked)) { GD.Print($"     {how}: nothing to see, low at {low:0.0}, told {told:0.0}, stops {stops}, the last at {last:0.0}, {rest:0.0} s left then"); continue; } if (again) { _quiet1++; Check("ordered when it was dying: no stop", stop < 0, $"{how}: low at {low:0.0}, told {told:0.0}, stop {stop:0.0}"); } else if (View.Ship(me) != null || stop >= 0) { bool hit = _c.OnIt1(me).Length > 0; if (stop < 0 && !hit) continue; _late1++; Check("ordered just before: it stops five seconds after the order", stop >= 0 && stop - told is > 4.9f and < 7, $"{how}: low at {low:0.0}, told {told:0.0}, stop {stop:0.0}"); }
            if (stop >= 0) { last = _c.Clock; Hit(Key.Space); yield return 0; }
        }
        GD.Print($"     seed {seed}: so far {_late1} stopped a little later, {_quiet1} not at all");
    }

    /// <summary>Back up in the middle of a battle: the pointer asks where to, Escape takes it back, pressed twice it goes straight away from the enemy. With the key and with the button.</summary>
    IEnumerable<int> Twice(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, false)) yield return i; if (_c.Paused) Hit(Key.Space); while (View.Result == null && _c.Clock < 240 && !Mine().Any(i => View.Ship(i).Class.LongReachMm > 0 && _c.OnIt1(i).Length > 0)) yield return 0; var hit = Mine().Where(i => View.Ship(i).Class.LongReachMm > 0 && _c.OnIt1(i).Length > 0).ToArray(); Check("somebody is under fire", hit.Length > 0, $"seed {seed}"); if (hit.Length == 0) yield break; _c.Led = false; Hit(Key.Space);
        foreach (int me in hit.Take(3)) foreach (bool key in new[] { true, false })
        {
            string how = $"seed {seed}, {_c.Log.Ships[me].Class}, {(key ? "key" : "button")}"; if (_c.Chosen.Count > 0) Hit(Key.Escape); yield return 0; foreach (int i in Go(() => _c.RowAt(me), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; Check("chosen in the list", _c.Chosen.Count == 1 && _c.Chosen[0] == me, how); if (!key) foreach (int i in Go(() => _c.ButtonAt("Back up"), 0.2f)) yield return i; int before = _c.Given;
            foreach (int i in Press()) yield return i; Check("once: it waits for a place", _c.Given == before && _c.Says("Back up") == "on", $"{how}: {_c.Given - before}, {_c.Says("Back up")}"); foreach (int i in Go(() => Size * new Vector2(0.5f, 0.45f), 0.2f)) yield return i; yield return 0; yield return 0; Check("the pointer asks where to", _c.TagSays.StartsWith("Back up: where to?"), $"{how}: {_c.TagSays}"); if (key) foreach (int i in Keep($"twice-{seed}-{me}")) yield return i;
            Hit(Key.Escape); yield return 0; yield return 0; Check("Escape takes it back", _c.Given == before && !_c.TagSays.StartsWith("Back up") && _c.Chosen.Count == 1, $"{how}: {_c.TagSays}"); if (!key) foreach (int i in Go(() => _c.ButtonAt("Back up"), 0.2f)) yield return i; foreach (int i in Press()) yield return i; foreach (int i in Press()) yield return i; yield return 0; Check("twice: the order is given", _c.Given == before + 1, $"{how}: {_c.Given - before}, refused \"{_c.Refused}\"");
            int foe = _c.Worst(me); Hit(Key.Space); foreach (int i in Wait(0.3f)) yield return i; var o = View.Ship(me)?.Order; if (foe >= 0 && View.Ship(foe) is { } f && View.Ship(me) is { } s) { Vector2 m = new(s.Motion.Xmm / 1000f, s.Motion.Ymm / 1000f), t = new(f.Motion.Xmm / 1000f, f.Motion.Ymm / 1000f); Check("away from the one that hurts it", o is { Kind: Rules.SpaceOrderKind.Back } && new Vector2(o.Points[0].X / 1000f, o.Points[0].Y / 1000f).DistanceTo(t) > m.DistanceTo(t) + 300, $"{how}: {o?.Kind}"); } Hit(Key.Space); yield return 0;
            IEnumerable<int> Press() { if (key) { Hit(Key.B); yield return 0; } else foreach (int i in Click(MouseButton.Left)) yield return i; }
        }
    }
}
