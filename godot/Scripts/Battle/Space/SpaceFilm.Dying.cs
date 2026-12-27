using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The checks of order 152, time to decide: --space-trial dying setup=what-the-hand-left seeds=1,2 [part=stops|off|twice|watched|told|both|space] [shots=DIR]
public partial class SpaceFilm
{
    int _asked1, _late1, _quiet1, _spared; // stops; stops that came later because of an order; none because of one; ships that nothing could be done for
    IEnumerable<int> Dyings()
    {
        string part = Opt("part", ""), setup = _c.Setup; var seeds = Opt("seeds", "1").Split(',').Select(ulong.Parse).ToArray(); foreach (ulong seed in seeds)
        {
            if (part is "" or "stops") foreach (int i in StopsFor(setup, seed)) yield return i; if (part is "off") foreach (int i in NeverStops(setup, seed, true)) yield return i; if (part is "both") foreach (int i in OneForBoth(setup, seed)) yield return i; if (part is "space") foreach (int i in SpaceStops(setup, seed)) yield return i; if (part is "orders") foreach (string fight in Opt("fights", setup).Split(',')) foreach (int i in Orders1(fight, seed)) yield return i; if (part is "undone") foreach (string fight in Opt("fights", setup).Split(',')) foreach (int i in Undone1(fight, seed)) yield return i; if (part is "watched") foreach (int i in NeverStops(setup, seed, false)) yield return i; if (part is "" or "twice") foreach (int i in Twice(setup, seed)) yield return i; if (part is "told" && (_late1 == 0 || _quiet1 == 0)) foreach (int i in Told1(setup, seed)) yield return i; // as many battles as it takes
        }
        if (part is "orders") GD.Print($"DIED {_lostBig}: {string.Join(", ", _whys.OrderByDescending(w => w.Value).Select(w => $"{w.Key} {w.Value}"))}");
        if (part is "both") Check("it stopped for both, an enemy in sight and a dying ship", _asked1 > 0 && _spared > 0, $"{setup}: {_asked1}, {_spared}");
        if (part is "space") { foreach (string kind in Opt("kinds", "in sight,dying").Split(',')) Check("each kind of stop was tried", _kinds1.Contains(kind), $"{setup}: {string.Join(", ", _kinds1)}"); foreach (string way in Afters1) Check("each way to go on after a dying ship was tried", _kinds1.Contains(way), $"{setup}: {string.Join(", ", _kinds1)}"); }
        if (part is "told") Check("both were tried", _late1 > 0 && _quiet1 > 0, $"{setup}: {_late1}, {_quiet1}");
        if (part is "" or "stops") Check("a big ship was dying and the battle stopped for it", _asked1 > 0, $"{setup}: {_asked1}"); // a trial in which nothing happens has tried nothing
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

    int _lostBig; readonly Dictionary<string, int> _whys = new();
    /// <summary>Order 176, a count and no check: somebody who gives orders all the time. Every 10 to 20 seconds all his ships, or one of them, are sent at an enemy or to a place with the mouse; when the battle stops for a dying ship he only lets it go on. Then: how many of his big ships died, and which of them without the battle ever asking him.</summary>
    IEnumerable<int> Orders1(string setup, ulong seed)
    {
        _dice.Seed = seed * 100 + (ulong)F("dice", 1); foreach (int i in Fresh(setup, seed, false, false)) yield return i; _c.StopsForDying = true; if (_c.Paused) Hit(Key.Space); float next = 1; int orders = 0, row = 0; var big = Mine().Where(i => !View.Ship(i).Class.Small).ToHashSet(); while (View.Result == null && _c.Clock < 420 && Mine().Any())
        {
            if (_c.Paused) { foreach (int i in Wait(1)) yield return i; Hit(Key.Space); yield return 0; continue; } if (_c.Clock < next) { _c.Hurry(_c.Clock + 0.2f); yield return 0; continue; }
            if (Opt("hand", "") == "quick") { if (row <= 0) row = (int)Any(1, 3.99f); row--; next = _c.Clock + (row > 0 ? Any(1, 3) : Any(10, 20)); } else next = _c.Clock + Any(10, 20); if (Any(0, 1) < 0.7f) foreach (int i in All1()) yield return i; else foreach (int i in Choose(Mine().ElementAt((int)Any(0, Mine().Count() - 0.01f)))) yield return i; if (!Mine().Any() || _c.Paused) continue; Hit(Key.O); yield return 0; yield return 0; // the whole field, so that the click finds everybody
            var foes = Foes().OrderBy(f => Mine().Min(m => _c.Scene.Ships[f].Node.Position.DistanceTo(_c.Scene.Ships[m].Node.Position))).ToArray(); int foe = foes.Length == 0 ? -1 : Any(0, 1) < 0.7f ? foes[0] : foes[(int)Any(0, foes.Length - 0.01f)]; var mid = Size / 2 + new Vector2(Any(-150, 150), Any(-120, 120)); int before = _c.Given; foreach (int i in Go(() => foe >= 0 && View.Ship(foe) != null ? Spot(foe) : mid, 0.1f)) yield return i; if (Opt("hand", "") == "quick") { Mouse(MouseButton.Right, true); foreach (int i in Wait(Any(0.15f, 0.8f))) yield return i; Mouse(MouseButton.Right, false); yield return 0; } else foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; if (_c.Given > before) orders++;
        }
        int lost = 0; string how = ""; foreach (var d in _c.Log.Deaths) if (big.Contains(d.Ship)) { lost++; _lostBig++; string why = _c.DyingWhy.Where(w => w.Ship == d.Ship).Select(w => w.Why).LastOrDefault("nothing said"); _whys[why] = _whys.GetValueOrDefault(why) + 1; how += $"; {_c.Log.Ships[d.Ship].Class} {d.At:0} s {why}"; } GD.Print($"     {setup} {seed}: {orders} orders, over at {_c.Clock:0} s, {_c.DyingStops} stops, {lost} of {big.Count} big ones lost{how}");
    }

    /// <summary>The critic's probe: a dying ship is told to back up at once, and three seconds later one click sends the whole fleet at the enemy, the dying one too. Does the battle ever ask about it?</summary>
    IEnumerable<int> Undone1(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, false)) yield return i; _left1.Clear(); _c.StopsForDying = true; if (_c.Paused) Hit(Key.Space); var back = new Dictionary<int, float>(); var undone = new Dictionary<int, float>(); var asked = new Dictionary<int, float>(); var hull = new Dictionary<int, long>(); var last = new Dictionary<int, string>(); float gave = -9; while (View.Result == null && _c.Clock < 420 && Mine().Any())
        {
            yield return 0; if (_c.Paused) { foreach (int d in _c.DyingOnes) asked.TryAdd(d, _c.Clock); if (_c.DyingOnes.Count > 0 && _c.DyingOnes.Any(undone.ContainsKey)) foreach (int i in Keep($"undone-{setup}-{seed}")) yield return i; Hit(Key.Space); yield return 0; continue; }
            foreach (int m in Mine().ToArray()) { bool l = Low(m); if (l && !back.ContainsKey(m) && !asked.ContainsKey(m)) { back[m] = _c.Clock; hull[m] = View.Ship(m).Hull * 100 / View.Ship(m).Class.HullMilli; foreach (int i in Choose(m)) yield return i; if (Opt("how", "") == "past") { Hit(Key.O); foreach (int i in Wait(0.6f)) yield return i; int on = _c.Worst(m); Vector2 a = Spot(m), b = on < 0 ? a : Spot(on), to = b; for (float k = 1.8f; k < 6; k += 0.2f) { to = a + (b - a) * k; if (Clear(to) && Foes().All(f => Spot(f).DistanceTo(to) > 40)) break; } foreach (int i in Go(() => to, 0.1f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; undone[m] = -1; last[m] = $"{_c.NewestOf(m)?.Kind}, past the {(on < 0 ? "nobody" : _c.Log.Ships[on].Class)}: {_c.Scene.Ships[m].Node.Position.DistanceTo(_c.Scene.Ships[on].Node.Position):0} m away now"; break; } Hit(Key.B); yield return 0; Hit(Key.B); yield return 0; break; } }
            if (_c.Clock - gave >= 3.5f && !back.Keys.Any(b => !undone.ContainsKey(b)) && Mine().Any(m => View.Ship(m) is { Class.Small: false } h && h.Hull * 100 < h.Class.HullMilli * 97 && !asked.ContainsKey(m) && !back.ContainsKey(m))) { gave = _c.Clock; foreach (int i in All1()) yield return i; Hit(Key.X); yield return 0; continue; } // a hand that never rests: the question is always held back when it begins
            int due = back.Where(b => !undone.ContainsKey(b.Key) && _c.Clock - b.Value >= 3 && View.Ship(b.Key) != null).Select(b => b.Key).DefaultIfEmpty(-1).First(); if (due < 0) continue; undone[due] = _c.Clock;
            foreach (int i in All1()) yield return i; Hit(Key.O); yield return 0; yield return 0; int foe = Foes().OrderBy(f => _c.Scene.Ships[f].Node.Position.DistanceTo(_c.Scene.Ships[due].Node.Position)).DefaultIfEmpty(-1).First(); if (foe < 0) continue; foreach (int i in Go(() => View.Ship(foe) != null ? Spot(foe) : _at, 0.1f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; last[due] = _c.NewestOf(due)?.Kind.ToString() ?? "none";
        }
        foreach (int m in back.Keys) { var died = _c.Log.Deaths.Where(d => d.Ship == m).Select(d => d.At).DefaultIfEmpty(-1).First(); GD.Print($"     UNDONE {setup} {seed} {_c.Log.Ships[m].Class}: dying at {back[m]:0.0} s with {hull[m]} of 100, told at once, sent back in at {(undone.TryGetValue(m, out float u) ? u : -1):0.0} s ({last.GetValueOrDefault(m, "-")}), asked at {(asked.TryGetValue(m, out float q) ? q : -1):0.0}, dead at {died:0.0}; written down: {string.Join(", ", _c.DyingWhy.Where(w => w.Ship == m).Select(w => $"{w.Why} {w.At:0.0}"))}"); }
    }

    static readonly string[] Afters1 = ["nothing", "back up", "somebody else"]; readonly HashSet<string> _kinds1 = new();
    /// <summary>Order 166. The space bar in the same moment as a stop that comes by itself means "stop": for 0.7 s it starts nothing, however often it is pressed; then it is the space bar as always, and after a stop by hand it is at once. And after the stop for a dying ship whoever was chosen before is chosen again: all of them when nothing was ordered, without the dying one when that was sent back, and nobody else when the player has chosen another ship.</summary>
    IEnumerable<int> SpaceStops(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, true)) yield return i; _c.StopsForDying = _c.HoldsStop = true; if (_c.Paused) Hit(Key.Space); yield return 0; Check("before the battle the space bar starts it at once", !_c.Paused, $"seed {seed}"); foreach (int i in All1()) yield return i; int stops = 0, asked = 0; bool hand = false; while (View.Result == null && _c.Clock < 330 && Mine().Count() > 1)
        {
            var before = _c.Chosen.ToArray(); yield return 0; if (!_c.Paused)
            {
                if (hand || _c.Clock < 8) continue; hand = true; Hit(Key.Space); yield return 0; yield return 0; Check("the player stops it at once", _c.Paused, $"seed {seed}, {_c.Clock:0} s"); Hit(Key.Space); yield return 0; Check("after a stop by hand the space bar goes on at once", !_c.Paused, $"seed {seed}, {_c.Clock:0} s"); continue;
            }
            string says = _c.WaitsSays, kind = says.Contains(" dying") ? "dying" : says.Contains(" is back") ? "back" : says.Contains(" in sight") ? "in sight" : "?", how = $"seed {seed}, {_c.Clock:0} s, \"{says}\""; yield return 0; Check("the words are there in the first picture", _c.WaitsSays.EndsWith("Space goes on"), $"{how}: {_c.WaitsSays}"); _kinds1.Add(kind); float at = _c.Clock; int given = _c.Given, times = 1 + stops++ % 4; var asks = _c.DyingOnes.ToArray();
            for (int k = 0; k < times; k++) { Hit(Key.Space); foreach (int i in Wait(0.55f / times)) yield return i; Check("the space bar in the same moment does not start it again", _c.Paused && _c.Clock == at, $"{how}, press {k + 1} of {times}"); if (!_c.Paused) break; }
            foreach (int i in Wait(0.3f)) yield return i; if (kind != "dying" || asks.Length == 0) { Hit(Key.Space); yield return 0; Check("after that it is the space bar as always", !_c.Paused, how); continue; }
            string way = Afters1[asked++ % 3]; Check("the dying ship is chosen while it stands", _c.Chosen.ToHashSet().SetEquals(asks), $"{how}: {string.Join(" ", _c.Chosen)}"); int other = Mine().Where(i => !asks.Contains(i)).DefaultIfEmpty(-1).First(); if (way == "somebody else" && other >= 0) foreach (int i in Choose(other)) yield return i; if (way == "back up") { Hit(Key.B); yield return 0; if (_c.Given == given) { Hit(Key.Escape); way = "?"; } }
            _kinds1.Add(way); Hit(Key.Space); yield return 0; yield return 0; yield return 0; Check("after that it is the space bar as always", !_c.Paused, how); var now = _c.Chosen.OrderBy(i => i).ToArray(); var here = before.Where(i => View.Ship(i) != null).OrderBy(i => i); var should = way switch { "somebody else" => [other], "back up" => here.Except(asks).ToArray(), _ => here.ToArray() }; if (way != "?") Check($"then, {way}: whoever was chosen before is chosen again", now.SequenceEqual(should.Where(i => View.Ship(i) != null)), $"{how}: {string.Join(" ", now)} and not {string.Join(" ", should)}, dying {string.Join(" ", asks)}"); GD.Print($"     {how}: {kind}, {way}: chosen before {string.Join(" ", before)}, dying {string.Join(" ", asks)}, now {string.Join(" ", now)}"); foreach (int i in Keep($"space-{seed}-{stops}")) yield return i; foreach (int i in All1()) yield return i;
        }
        GD.Print($"     seed {seed}: {stops} stops, {asked} for a dying ship, over at {_c.Clock:0} s");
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

    /// <summary>A ship that was ordered a moment before it falls below a third (found while playing Among the Dead: that Rake was lost without a word): the stop comes a little later. Orders that go on while it is dying, every second and a half, hold it back for five seconds in all and no longer, and less when it would be too late then (order 176: an attack for the whole fleet 0.6 s after it began, and the flagship died without a word). Only told to back up when it is dying already has the player decided: no stop.</summary>
    string _dies1 = ""; float _since1;
    IEnumerable<int> Told1(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, false)) yield return i; _left1.Clear(); _c.StopsForDying = true; if (_c.Paused) Hit(Key.Space); var done = new HashSet<int>(); float last = -99; while (View.Result == null && _c.Clock < 330 && done.Count < 4)
        {
            yield return 0; if (_c.Paused) { last = _c.Clock; done.UnionWith(_c.DyingOnes); Hit(Key.Space); } int me = Mine().Where(i => !done.Contains(i) && View.Ship(i) is { Class.Small: false } s && s.Hull * 100 < s.Class.HullMilli * 97 && _c.OnIt1(i).Length > 0).DefaultIfEmpty(-1).First(); if (me < 0) { foreach (int m in Mine()) Low(m); continue; }
            string how = $"seed {seed}, {_c.Log.Ships[me].Class}"; bool again = _late1 > _quiet1; float told = -99, low = -1, stop = -1, rest = float.PositiveInfinity; bool asked = false, still = false; int stops = _c.DyingStops; done.Add(me); _dies1 = ""; _since1 = -1; while (View.Ship(me) != null && View.Result == null && _c.Clock < 330) // a stop order every three seconds until it is dying
            {
                foreach (int m in Mine()) { bool l = Low(m); if (m == me && l && low < 0) { low = _c.Clock; if (again) foreach (int i in Order()) yield return i; } } if (low >= 0 && !again && _c.Clock - told >= 1.5f && _c.Clock - low < 4.6f) foreach (int i in Order()) yield return i; if (low >= 0 && !asked && _c.Clock - low >= 5) { asked = true; rest = Rest1(me); still = Low(me); } if (low < 0 && _c.Clock - told >= 3) foreach (int i in Order()) yield return i; yield return 0;
                if (_c.LowSince(me) is var ls && ls != _since1) { _since1 = ls; _dies1 += $" {_c.Clock:0.0}:{(ls < 0 ? "holds" : "dies")}"; } if (_c.DyingStops > stops) { if (_c.DyingOnes.Contains(me)) { stop = _c.Clock; break; } stops = _c.DyingStops; last = _c.Clock; Hit(Key.Space); } if (low >= 0 && _c.Clock - low > 9) break;
                IEnumerable<int> Order() { told = _c.Clock; if (_c.Chosen.Count != 1 || _c.Chosen[0] != me) foreach (int i in Choose(me)) yield return i; int g = _c.Given; if (again && low >= 0) { Hit(Key.B); yield return 0; Hit(Key.B); } else Hit(Key.X); yield return 0; if (_c.Given == g) Check("the order is given", false, how); }
            }
            if (low < 0 || stops >= 3 || !again && (low + 5 - last < 20.3f || rest < 4.5f || asked && !still /* it has got away in the meantime */ || stop < 0 && !asked)) { GD.Print($"     {how}: nothing to see ({string.Join(", ", _c.DyingWhy.Where(w => w.Ship == me).Select(w => $"{w.Why} {w.At:0.0}"))}, dead at {_c.Log.Deaths.Where(d => d.Ship == me).Select(d => d.At).DefaultIfEmpty(-1).First():0.0}), low at {low:0.0}, told {told:0.0}, stops {stops}, the last at {last:0.0}, {rest:0.0} s left then"); continue; } if (again) { _quiet1++; Check("told to back up when it was dying: no stop", stop < 0, $"{how}: low at {low:0.0}, told {told:0.0}, stop {stop:0.0}"); } else if (View.Ship(me) != null || stop >= 0) { bool hit = _c.OnIt1(me).Length > 0; if (stop < 0 && !hit) continue; _late1++; Check("other orders hold it back for five seconds and no longer", stop >= 0 && stop - told >= 0.9f && stop - low < 6.5f, $"{how} ({string.Join(", ", _c.DyingWhy.Where(w => w.Ship == me).Select(w => $"{w.Why} {w.At:0.0}"))}, dying {_dies1}): low at {low:0.0}, told {told:0.0}, stop {stop:0.0}"); }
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
