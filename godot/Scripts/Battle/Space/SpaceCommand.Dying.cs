using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Time to decide (the Admiral's order 152): when a big ship of the player falls below a third of its hull while somebody fires at it, or loses the rest so fast that it is gone in half a minute, the battle stops, once for each ship (once more below a third for one that had more than half of its hull the first time, or that was sent back in) and at most three times. The ship is chosen, the view goes there, the news says who is on it, and the buttons that can help light up.
public partial class SpaceCommand
{
    /// <summary>The switches on the "?" page: what the battle stops for by itself.</summary>
    bool _stopsSight = true, _stopsDying = true; /// <summary>For the checks and the films, which know what comes: they have no such stop unless they ask for it.</summary>
    public bool? StopsForDying;

    readonly HashSet<int> _third = new(), _onceMore = new(), _asksLater = new(), _early1 = new(); int _dyingStops; float _dyingAt = -999, _dyingSince; int[] _dying = []; // whose third was told; who has been, or may be, asked about once more; who has waited for the 20 seconds to be over; how often it has stopped; the moment of the last stop, on the battle's clock and on the player's; the ships it stands for now
    readonly Dictionary<int, List<(int Tick, int By, long Harm)>> _blows1 = new(); // what each ship took from whom, as far as the player's side saw who fired
    const int StaysOn = 100, Lately1 = 50; const float Minds = 5; readonly Dictionary<int, float> _lowAt = new(), _toldAt = new(), _fledAt = new(), _calmAt = new(), _diesAt = new(); readonly HashSet<int> _line = new(); // ticks: whoever hit it within them is on it; so fresh a hit counts as being under fire; seconds of the battle: whoever has just ordered this ship is looking at it already; when a ship was first seen to be dying, when it was given its last order, when the last one that takes it away from there, until when it was on that way, and when it was last seen to be dying; whose line of news was written while it stood

    /// <summary>For the checks: the ships the battle stands for now, and how often it has.</summary>
    public IReadOnlyList<int> DyingOnes => _dying; public int DyingStops => _dyingStops; public int[] OnIt1(int ship) => Tormentors(ship); public Rules.GunArc? Fresh(int ship, int foe) => FreshSide(ship, foe);
    /// <summary>Whether an order takes a ship away from whoever hurts it: out of the battle, back up, or to a place that is a good deal farther from that enemy than it is now, on a way that does not lead past him.</summary>
    bool GetsAway(Rules.SpaceOrder o)
    {
        if (o.Kind is Rules.SpaceOrderKind.Retreat or Rules.SpaceOrderKind.Back) return true; if (o.Kind != Rules.SpaceOrderKind.Move || o.Points.IsDefaultOrEmpty || _view.Ship(o.Ship) is not { } s || Worst(o.Ship) is not (>= 0 and var foe)) return false;
        Vector3 it = Place(_view.Ship(foe).Motion), me = Place(s.Motion); Vector2 Flat(Vector3 p) => new(p.X, p.Z); float now = Flat(me).DistanceTo(Flat(it)); if (Flat(SpaceLog.Place(o.Points[^1].X, o.Points[^1].Y)).DistanceTo(Flat(it)) <= now + _screen.BackAwayM / 2f) return false;
        var from = Flat(me); foreach (var (x, y) in o.Points) { var to = Flat(SpaceLog.Place(x, y)); if (Between(from, to, Flat(it)) < now * 0.8f) return false; from = to; } return true; // a place behind him is far away too, but the way there leads past his guns
    }

    /// <summary>Told to get away and still on that way, or waiting for it.</summary>
    public bool StillFlees(int id) => _fledAt.TryGetValue(id, out float fled) && (PlanOf(id) != null || _awaits.Contains(id) || _newest.ContainsKey(id) || _clock - fled < 2);

    /// <summary>For the count of order 176: what became of each big ship of the player that was dying, and when.</summary>
    public IReadOnlyList<(int Ship, string Why, float At)> DyingWhy => _dyingWhy; readonly List<(int Ship, string Why, float At)> _dyingWhy = new();
    /// <summary>At the last stop for a dying ship the view has stayed where it was: they all stood free in it.</summary>
    public bool StoodFree { get; private set; }
    /// <summary>Whether it stands in the picture, whole, with nothing written over it.</summary>
    public bool Free(int ship) => Spare(Circles([ship]), Blocks(), From(_eye.Across, _eye.Turn), _eye.Look, _eye.Across, 0) >= 0;

    readonly Dictionary<int, int> _shotAt1 = new(); /// <summary>A ship, his or theirs, whose shots came in within the last ten seconds, hit or miss, and who is seen: the view does not leave it under a panel.</summary>
    public bool Fires(int ship) => _view.Ship(ship) != null && _shotAt1.TryGetValue(ship, out int at) && _view.Tick - at <= StaysOn;
    void Blow(Rules.TurnLanded l, int by)
    {
        if (by >= 0) _shotAt1[by] = l.Tick; if (l.Target < 0 || l.Target >= _log.Ships.Length || !Yours(l.Target)) return; /* a squadron has a number beyond those of the ships */ if (l.Shield + l.Hull <= 0) return; if (!_blows1.TryGetValue(l.Target, out var all)) _blows1[l.Target] = all = new(); all.RemoveAll(b => l.Tick - b.Tick > StaysOn * 2); all.Add((l.Tick, by, l.Shield + l.Hull));
    }
    /// <summary>Who hurts it, the worst first; only those the player's side sees now.</summary>
    int[] Tormentors(int ship) => _blows1.GetValueOrDefault(ship)?.Where(b => _view.Tick - b.Tick <= StaysOn && b.By >= 0 && _view.Ship(b.By) is { } who).GroupBy(b => b.By).OrderByDescending(g => g.Sum(b => b.Harm)).ThenBy(g => g.Key).Select(g => g.Key).ToArray() ?? [];
    /// <summary>A squadron that the player sees has struck it in the last seconds (QA-242).</summary>
    bool Bombed(int ship) => _blows1.GetValueOrDefault(ship)?.Any(b => _view.Tick - b.Tick <= StaysOn && _view.Fighters.Any(f => f.Id == b.By && f.Side != Side)) == true;
    /// <summary>Whom it has to get away from: who hurts it most, else the nearest enemy in sight that can shoot; -1: nobody.</summary>
    public int Worst(int ship) => Tormentors(ship) is { Length: > 0 } on ? on[0] : _view.Ships.Where(s => s.Side != Side && !s.Class.Batteries.IsDefaultOrEmpty).OrderBy(s => Apart(s.Id, ship)).ThenBy(s => s.Id).Select(s => s.Id).FirstOrDefault(-1);

    readonly Dictionary<int, List<(int Tick, long Hull)>> _hulls = new(); const int Over1 = 60; // what each big ship of the player had left in the last seconds; ticks over which its loss is counted
    void Keeps1(Rules.ShipView s) { if (!_hulls.TryGetValue(s.Id, out var l)) _hulls[s.Id] = l = [(_view.Tick, s.Hull)]; else if (l[^1].Hull != s.Hull) l.Add((_view.Tick, s.Hull)); while (l.Count > 1 && _view.Tick - l[1].Tick >= Over1) l.RemoveAt(0); }
    /// <summary>So many seconds its hull lasts when it goes on as in the last six; without an end when it loses nothing. A shell from a big gun takes much at once: less than six seconds are chance, more come too late.</summary>
    public float StillFor(int ship) => _view.Ship(ship) is { } s && _hulls.TryGetValue(ship, out var l) && l[0].Hull > s.Hull ? s.Hull / ((l[0].Hull - s.Hull) / (Over1 * SpaceLog.Tenth)) : float.PositiveInfinity;

    /// <summary>For the checks: since when a ship has been dying without a rest, -1: it is not.</summary>
    public float LowSince(int ship) => _lowAt.GetValueOrDefault(ship, -1);

    bool _flagAsked; /// <summary>For the check: whether the battle has stopped for the flagship.</summary>
    public bool FlagAsked => _flagAsked;
    /// <summary>In every picture of the running battle.</summary>
    void MindDying()
    {
        ChoiceBack(); if (_dying.Length > 0 && (!_host.Paused || Over)) _dying = []; bool met = _host.Paused && _dying.Length == 0 && _metAt >= 0 && _real - _metAt < 0.3f && _newest.Count == 0; /* it has just stopped by itself because an enemy came into sight: one stop for both, or the next one would come right after the space bar (played on 26 December: twice within a second) */ if (Watching || Over || Opening || !_begun || !_ready || _host.Paused && !met) return; foreach (var s in Own()) if (!s.Class.Small) Keeps1(s); if (StopsForDying ?? ByHand <= 0) Foresee(); if (BurnsNow() || LosesFlag()) return; float soon = met ? 1.3f : 1;
        bool dies(Rules.ShipView s) => s.Hull * 100 < s.Class.HullMilli * _screen.DyingPercent * soon || s.Hull * 100 < s.Class.HullMilli * _screen.DyingBelowPercent && StillFor(s.Id) <= _screen.DyingSeconds * soon; foreach (int id in _lowAt.Keys.ToArray()) if (_view.Ship(id) is not { } s) _lowAt.Remove(id); else if (dies(s)) _diesAt[id] = _clock; else if (_clock - _diesAt.GetValueOrDefault(id, -99) >= Minds) _lowAt.Remove(id); // it holds again, and has for five seconds: the next time is a new one. Between two heavy shells it loses nothing for a moment, and that is no rescue: the hold began anew every time
        foreach (var s in Own()) if (_early1.Contains(s.Id) && Third(s) && _onceMore.Add(s.Id)) _third.Remove(s.Id); // asked about while it had more than half of its hull: below a third the question is another one, and comes once more, never a third time (the Admiral, 27 December, 08:46)
        var low = Own().Where(s => !s.Class.Small && !_third.Contains(s.Id) && dies(s) && _blows1.GetValueOrDefault(s.Id)?.Any(b => _view.Tick - b.Tick <= Lately1) == true).OrderByDescending(s => _log.Ships[s.Id].Length).ThenBy(s => s.Id).ToArray(); if (low.Length == 0) return;
        foreach (var s in low) _lowAt.TryAdd(s.Id, _clock); float told(Rules.ShipView s) => _toldAt.GetValueOrDefault(s.Id, -99); bool decided(Rules.ShipView s) => Retreats(s.Id) || StillFlees(s.Id) && (OrderOf(s.Id)?.Kind == Rules.SpaceOrderKind.Back || _fledAt[s.Id] >= _lowAt[s.Id] || _calmAt.GetValueOrDefault(s.Id, -99) >= _fledAt[s.Id]); /* a move from before it began to die is a move like any other: nobody had told the player anything yet */ // decided is only what is on its way out of there on the player's word: an attack for the whole fleet half a second after it began to die was no decision, and the flagship died without a word (order 176); nor is a way back that the next click for all has undone, or that ended somewhere where it is still being shot at (its critic)
        foreach (var s in low.Where(decided)) { _calmAt[s.Id] = _clock; if (!_line.Add(s.Id)) continue; _dyingWhy.Add((s.Id, "decided", _clock)); PutHull(s.Id, DyingWords(s)); } // its line of news, once; it has not been asked about yet, and is when that order is taken back
        bool really(Rules.ShipView s) => !_asksLater.Contains(s.Id) && !_onceMore.Contains(s.Id) || StillFor(s.Id) <= _screen.DyingSeconds; /* a question that comes later, or for the second time, only while it really loses its hull: "still dying" is not "still below a third" */ float since(Rules.ShipView s) => _clock - Math.Max(_lowAt[s.Id], _calmAt.GetValueOrDefault(s.Id, -99)); low = low.Where(s => !decided(s)).ToArray(); if (StopsForDying ?? ByHand <= 0) low = StillCan(low); if (low.Length == 0) return; var open = low; low = low.Where(s => (_clock - told(s) >= Minds || since(s) >= Minds && _clock - told(s) >= 1 || since(s) >= Minds + 1 || _clock - told(s) >= 1 && StillFor(s.Id) * 1000 <= Minds * 1000 + _screen.DyingLostMs) && really(s)).ToArray(); if (low.Length == 0) return; /* any other order a moment ago: the player is looking at this ship, and is asked a little later, five seconds, and a sixth when an order was given in the last of them (a stop in the same moment as a click looks like the answer to the click), however many orders come, and at once when in five seconds it would be too late to help it */ var asks = low.Where(s => StillFor(s.Id) * 1000 >= _screen.DyingLostMs).ToArray(); // the others get their line of news and no stop: there is nothing left to decide
        bool flag = !_flagAsked && asks.Any(s => s.Flagship); // his flagship is asked about once, also when three others have had the three stops: a Barricade went from half of its hull to nothing in 15 seconds without a word (the critic of build 32, What the Hand Left as the Collective, 3:33)
        bool stops = _stopsDying && (StopsForDying ?? ByHand <= 0) && (_dyingStops < _screen.DyingStops || flag) && _clock - _dyingAt >= _screen.DyingApartMs / 1000f && asks.Length > 0; if (stops && (_left || _right || MenuUp || HalfOrder && _real - _halfAt < 3)) return; // a hand in the middle of an order: as soon as the button is up; and between "B" and the place it is to back up to, three seconds at most
        if (stops) { low = open.Where(s => low.Contains(s) || _clock - told(s) >= 1 && really(s) && StillFor(s.Id) * 1000 >= _screen.DyingLostMs).ToArray(); asks = low.Where(s => StillFor(s.Id) * 1000 >= _screen.DyingLostMs).ToArray(); } // it stops anyway: whoever is dying too and would only have been asked a little later comes along. Three seconds later the question would fall into the 20 seconds after this one, and the ship be lost by then
        foreach (var s in low.Reverse())
        {
            string why = !asks.Contains(s) ? "too late" : stops ? "asked" : !_stopsDying ? "switched off" : _dyingStops >= _screen.DyingStops && !(flag && s.Flagship) /* the flagship within the 20 seconds after the third stop waits like any other: it was crossed off here and never asked about (the critic) */ ? "three stops" : "another one just before"; bool waits = why is "another one just before" or "too late", first = _line.Add(s.Id);
            if (!waits) _third.Add(s.Id); else if (!_asksLater.Add(s.Id)) continue; /* the second one within 20 seconds has its line of news and is asked about when they are over, if it is still dying then (the Admiral, order 176: before, it was never asked about again, and the flagship went that way); and a ship is not crossed off by a guess: one that seemed to have less than four seconds left, below a fifth of its hull, was still there 71 seconds later and had got no stop (the critic of 27 December) */ _dyingWhy.Add((s.Id, why, _clock)); if (first || why == "asked") PutHull(s.Id, DyingWords(s));
        }
        if (!stops) return;
        _flagAsked |= flag; _dying = [.. asks.Select(s => s.Id)]; foreach (var s in asks) if (Half2(s)) _early1.Add(s.Id); _takes.Clear(); _dyingStops++; _dyingAt = _clock; _dyingSince = _stoppedAt = _real; _host.Paused = true; _stopFor = asks.Length > 1 ? $"{Few1(asks.Length)} of your ships {(asks.All(Third) ? "are dying" : asks.Any(Half2) ? "are under heavy fire" : "may be dying")}. " : DyingSays(asks[0]); _wasChosen ??= [.. _chosen]; _askedFor = _dying; Choose(_dying); ShowDying();
    }

    /// <summary>Why it stops for one ship. No seconds: "a number that is four times wrong is worse than none" (the Admiral, 27 December, 14:57). "26 s at this rate" stood over a Grudge that lived 99, and beside "Retreat takes about 55 s" and "seven in ten of them get away" it kept the critic from pressing R for a Mandate that would live. Counted before: 97 of 211 ships lived more than twice as long as the rate of their last six seconds said, 43 of them to the end. Below a third of the hull it "is" dying, above that it "may be", and with half of its hull or more it is not called dying at all: "may be dying" stood over one with 65 of 100 (08:37 and 09:14).</summary>
    string DyingSays(Rules.ShipView s)
    {
        string can = _canAgain.Contains(s.Id) && !Gone1(s.Id) && !WillNotLast(s.Id) ? ", but it can get away now" : ""; /* "will not last" stood there a moment ago */ if (Half2(s)) return $"Your {Which(s.Id)} is under heavy fire{can}. "; return $"Your {Which(s.Id)} {(Third(s) ? "is" : "may be")} dying{can}. ";
    }
    bool Third(Rules.ShipView s) => s.Hull * 100 < s.Class.HullMilli * _screen.DyingPercent; static bool Half2(Rules.ShipView s) => s.Hull * 2 >= s.Class.HullMilli; // half of its hull or more is left

    int[] _wasChosen, _askedFor = []; // who was chosen when it stopped for a dying ship, null: nothing to bring back; the ships it stopped for
    public bool HalfOrder => _backing || _turns || _holds || _strikes; float _halfAt; // the key is pressed, the place is not said yet; and the last moment when that was not so

    /// <summary>When the battle goes on, whoever was chosen before it stopped is chosen again: else the next order goes to the dying ship alone, or to nobody once it is gone (order 166). Without the one that has just been told to save itself: the next click for all would take that back. The player who has chosen others in the meantime keeps those, and one who is in the middle of an order for the dying ship ends it first.</summary>
    void ChoiceBack()
    {
        if (!HalfOrder) _halfAt = _real; if (_wasChosen == null || _host.Paused || _left || _right || MenuUp || HalfOrder) return; var was = _wasChosen; _wasChosen = null; if (Over || !_askedFor.Where(i => _view.Ship(i) != null).ToHashSet().SetEquals(_chosen)) return;
        var back = was.Where(i => _view.Ship(i) != null && !(_askedFor.Contains(i) && _sent.GetValueOrDefault(i, -99) >= _dyingSince)).ToArray(); if (back.Length > 0) Choose(back);
    }
    static string Few1(int n) => n switch { 2 => "Two", 3 => "Three", 4 => "Four", _ => n.ToString() };

    /// <summary>One line for a ship about its hull, the newest: "Your Rake (3) has half of its hull left. The Mandate II, the Decree and a Warrant are on it." stood there twice, once when it began and once when the battle stopped for it (order 223).</summary>
    void PutHull(int ship, string says) { if (Reads < 0) _news.RemoveAll(n => n.Ship == ship && !Pinned(n.Text) && n.Text.Contains("hull left")); else if (_news.Any(n => n.Ship == ship && n.Text == says)) return; Put(ship, says, true); }

    /// <summary>"Your Mandate has a third of its hull left. The Ark and a Rake are on it."</summary>
    string DyingWords(Rules.ShipView s)
    {
        int left = (int)(s.Hull * 100 / s.Class.HullMilli); var on = Tormentors(s.Id); string share = left >= 72 ? "three quarters" : left >= 60 ? "two thirds" : left >= 45 ? "half" : left >= 38 ? "40%" : left >= 29 ? "a third" : left >= 22 ? "a quarter" : left >= 17 ? "a fifth" : left >= 5 ? $"{left}%" : "next to nothing"; bool one = on.Length == 1;
        return $"Your {Which(s.Id)} has {share} of its hull left. " + (on.Length > 0 && TakenBy(s.Id).Contains("bombers") ? on.Length > 3 ? $"Bombers and {on.Length} ships are on it, the {_log.Ships[on[0]].Class} most of all." : Listed(on) is var those && those.Contains(" and ") ? $"Bombers, {char.ToLowerInvariant(those[0])}{those[1..]} are on it." : $"Bombers and {char.ToLowerInvariant(those[0])}{those[1..]} are on it." /* "The Edict is on it" stood there while 13 bombers struck, and the line of its loss said "bombers and the Edict" (the critic of build 32) */ : on.Length == 0 ? Bombed(s.Id) ? "Bombers are on it." : "Nobody sees who fires at it." : on.Length <= 3 ? $"{Listed(on)} {(one ? "is" : "are")} on it." : $"{on.Length} are on it, the {_log.Ships[on[0]].Class} most of all.");
    }

    /// <summary>The view goes there softly: the ship and whoever is on it, as wide as it is now or wider, never farther than a first sight; when they do not all go into one picture, the worst one, and then the ship alone.</summary>
    void ShowDying()
    {
        StoodFree = false; var from = (_eye.Look, _eye.Across); float most = Math.Min(Math.Max(_screen.CameraWidest, from.Across), _eye.Whole.Across); var on = _dying.SelectMany(i => Tormentors(i)).Distinct().ToArray(); int one = _dying[0], worst = Worst(one); _panels = true;
        (Vector3 Look, float Across, int Under)? Shown(int[] ships, float part = 1) // part: from nearer than now, and no wider; whoever else fires may stand outside, not under a panel: rather a wider picture
        {
            int[] others = [.. _view.Ships.Where(s => Fires(s.Id) && !ships.Contains(s.Id)).Select(s => s.Id)]; if (Meeting(ships, (from.Look, from.Across * part), part < 1 ? from.Across * part : most, others) is not { } a) return null; int under = Hidden(a); if (part == 1 && under > 0 && Meeting(ships, (from.Look, a.Across), Math.Min(Math.Max(_screen.CameraWidestBig, from.Across), _eye.Whole.Across), others) is { } b && Hidden(b) is var less && less < under) return (b.Look, b.Across, less); return (a.Look, a.Across, under);
            int Hidden((Vector3 Look, float Across) p) => Covered(Circles(others), Blocks(), From(p.Across, _eye.Turn), p.Look, p.Across);
        }
        (Vector3 Look, float Across, int Under)? Aside(int[] ships) // the last resort: these ships free and nobody who fires under a panel, wherever in the picture the fight lies then
        {
            var others = Circles([.. _view.Ships.Where(s => Fires(s.Id) && !ships.Contains(s.Id)).Select(s => s.Id)]); for (float across = most; across > most * 0.5f; across *= 0.92f) if (Best(Circles(ships), Blocks(), across, 10 * Tall, others) is { } look && Covered(others, Blocks(), From(across, _eye.Turn), look, across) == 0) return (look, across, 0); return null;
        }
        int big = Own().OrderByDescending(s => _log.Ships[s.Id].Length).ThenBy(s => s.Id).First().Id; int[] need = [.. _dying.Union(on)], fire = [.. _view.Ships.Where(s => Fires(s.Id) && !need.Contains(s.Id)).Select(s => s.Id)]; var now = From(from.Across, _eye.Turn);
        if (Spare(Circles(need), Blocks(), now, from.Look, from.Across, 0, hulls: true, names: false) >= 0 && Covered(Circles(fire), Blocks(), now, from.Look, from.Across) == 0) { StoodFree = true; _panels = false; _restsAt = _mouse; _goal = null; _width = 0; return; } // the dying ship and whoever is on it stand free in the picture already: it stays. In What the Hand Left it went from the Edict to a Decree right before its bow, the Edict lay under the list, and three seconds later the view came back
        var all = Shown([.. need.Union([big])]); if (all is null or { Under: > 0 } && Shown(need) is { } less1 && (all == null || less1.Under < all.Value.Under)) all = less1; /* with the player's biggest ship when there is room for it and nobody who fires goes under a panel for it */ if (worst >= 0 && all is null or { Under: > 0 } && Shown([one, worst]) is { } two && (all == null || two.Under < all.Value.Under)) all = two; for (float part = 0.85f; all is { Under: > 0 } && part > 0.5f; part -= 0.15f) if ((Shown(need, part) ?? (worst >= 0 ? Shown([one, worst], part) : null)) is { } near && near.Under < all.Value.Under) all = near; /* no picture is wide enough for all of them: then nearer, and whoever fires at somebody else stands outside it and not under a panel (What the Hand Left, 126 s: an Ark under the card of the dying Injunction) */ if (all is { Under: > 0 } && (Aside(need) ?? (worst >= 0 ? Aside([one, worst]) : null)) is { } aside) all = aside; all ??= Shown([one]); (Vector3 Look, float Across) to = all is { } found ? (found.Look, found.Across) : (_s.Ships[one].Flight.Place(_clock) with { Y = 0 }, Math.Min(from.Across, _screen.CameraWidest));
        _panels = false; _restsAt = _mouse; _goal = null; _width = 0; StopShows(to);
    }

    /// <summary>One rule for every stop that sends the view somewhere, for a dying ship, a wave of bombers, the place he guards, the ship he brings home: when it goes on, the view goes back to whoever had it before (<see cref="FollowsOn"/>). There were three ways: with the ship again, nobody at all, and the game (the critic of 29 December).</summary>
    void StopShows((Vector3 Look, float Across) to) { if (to.Look == _eye.Look && to.Across == _eye.Across) return; if (_eye.Follows) _wasWith = (_eye.Wanted, _clock, _real); else if (_wasWith is { } w) _wasWith = w with { At = _clock, Real = _real }; _eye.Go(look: to.Look, across: to.Across); }
    (float Across, float At, float Real)? _wasWith; // he went with a ship when the battle stopped for another one: how wide, and when that was
    /// <summary>In every picture of the running battle. He goes with a ship, the battle stops for another one that dies, and the view shows him that: when it goes on it looks there for a moment and then goes back to the ship he was with, as after a first sight (<see cref="ShowAll"/>) and after a kill. Not when his own hand has moved the view since.
    /// It stayed where the stop had put it: in The Canyon by hand from 1:34 to 2:12 the picture did not move by one pixel, his Mandate fought far to the right of its middle, and the Rake it was attacking lay under his list (the critic of 29 December).</summary>
    void FollowsOn()
    {
        if (_wasWith is not { } was || _host.Paused) return; if (!_withShip || _ours || _eye.Follows || Over || Watching || Middle() == null) { _wasWith = null; return; }
        if (_clock - was.At < LooksAfter || UnderHisHand || MenuUp || _wreck >= 0 || _burns >= 0 || _decides.Ship >= 0) return; _wasWith = null; _leanSpeed = Vector3.Zero; if (Duel() is Vector3 goal) _lean = goal + _aside; _eye.Go(across: _touchedAt > was.Real ? _eye.Wanted : was.Across, follow: Followed); /* a slide, 0 or F during the stop has ended the going with it (_withShip); nearer or wider has not, and stays as he made it */
    }

    /// <summary>It stands for a dying ship that has not been told anything yet.</summary>
    public bool Pleads => _dying.Length > 0 && _host.Paused && _chosen.Any(i => _dying.Contains(i) && _sent.GetValueOrDefault(i, -99) < _dyingSince);

    /// <summary>What can be done then, both halves of it and no advice: "Retreat: about half of them get away." and "Stay: one in five lives, but the battle is won more often." No button is lit, for neither answer is the right one (the Admiral, 27 December 07:32). Counted by the Rules lead: 647 such stops, the very same battle played on both ways (69-the-big-night/reports/rules.md, 07:40); the numbers stand in space-screen.csv. A ship that the rules' own forecast gives up has a pair of its own: "about half" stood there, and with the pointer on the button "It will hardly live that long." (the critic). Empty when none of them can leave: then StuckSays.</summary>
    public string[] Halves()
    {
        if (AsksRest) return HomeOrOn(); int[] go = Pleads ? [.. _dying.Where(i => _chosen.Contains(i) && CanGo(i))] : []; if (go.Length == 0) return [];
        if (go.All(Gone1)) return ["Retreat: with so little time left hardly one gets away.", "Stay: hardly one lives either."];
        if (_lateTold < _dyingSince) return ["Retreat.", "Stay."]; // the forecast is worked out beside the picture and comes in a moment: no number that changes under his eyes
        var q = _screen; var (away, lives, lost, won) = go.All(_tooLate.Contains) ? (q.DyingDoomedLeavesLives, q.DyingDoomedStaysLives, q.DyingDoomedLeavesWon, q.DyingDoomedStaysWon) : FewLeft(go) ? (q.DyingLeavesLives, q.DyingStaysLives, q.DyingFewLeavesWon, q.DyingFewStaysWon) : (q.DyingLeavesLives, q.DyingStaysLives, q.DyingLeavesWon, q.DyingStaysWon); string jailer = go.All(_tooLate.Contains) ? null : Jailers(); if (!go.All(_tooLate.Contains) && LongWay(go)) (away, lives) = (q.DyingFarLeavesLives, q.DyingFarStaysLives); if (jailer != null) away = q.DyingFieldLeavesLives; string get = OutOf100(away), live = OutOf100(lives);
        string clock = EndsBy(), ends = clock is null or "" ? "" : $" {clock}."; if (!Own().Any(s => !go.Contains(s.Id) && !Retreats(s.Id) && !StillFlees(s.Id))) return [$"Retreat: {get} of them {(get.StartsWith("one ") ? "gets" : "get")} away, but nobody of yours is left to fight then.", $"Stay: {live} {(live.StartsWith("one ") ? "lives" : "live")}.{ends}"]; // "the battle is won as often" over his last ship was nonsense (the critic): without it the battle is over
        if (AtPlace(go) is { } count) return [$"Retreat: {get} of them {(get.StartsWith("one ") ? "gets" : "get")} away, {count.Then}.", $"Stay: {live} {(live.StartsWith("one ") ? "lives" : "live")}. {count.Left}."];
        if (jailer != null) return [$"Retreat: {get} {(get.StartsWith("one ") ? "gets" : "get")} away, their {jailer} stops the others.", $"Stay: {live} {(live.StartsWith("one ") ? "lives" : "live")}.{ends}"]; // how the battle ends was not counted with such a ship there
        string battle = lost == 0 || won == 0 || clock != null ? "" : won - lost >= Even ? ", but the battle is won more often" : lost - won >= Even ? ", and the battle is won less often" : ", and the battle is won as often"; // 0: not counted, then nothing is said about it
        return [$"Retreat: {get} of them {(get.StartsWith("one ") ? "gets" : "get")} away.", $"Stay: {live} {(live.StartsWith("one ") ? "lives" : "live")}{battle}.{ends}"];
    }
    /// <summary>
    /// A clock runs that ends this battle, and he has to know it before he answers: "one in five lives, and the battle is won as often" stood there 20 seconds before the Mandate had the Roll Call, and only staying and shooting at it could still win
    /// (the critic of build 36, order 246). How often a battle is won was counted over whole battles; with such a clock running nobody has counted it, so these words take its place. "": it runs, and nobody knows for how long. Null: none runs, or it is still more than <see cref="ClockNear"/> seconds.
    /// </summary>
    string EndsBy()
    {
        if (Watching) return null; if (_view.Helpless is int weak) return _view.HelplessIn > 0 ? $"You {(weak == Side ? "lose" : "win")} in {(_view.HelplessIn + 9) / 10} s" : ""; // rule: m7-space-battle §15.3
        if (DutyIs == Rules.SpaceTaskKind.Hold) return _view.TaskHeld.Ship is not (>= 0 and var there) ? null : _view.TaskStops ? "" /* a guard at the place stops the clock: how such a battle ends was not counted either */ : $"You {(OnGuard ? "lose" : "win")} in {Clocked(HoldLeft)} if {(OnGuard ? "the" : "your")} {_log.Ships[there].Class} is still there"; // rule: m7-space-battle §31.9
        if (DutyIs != Rules.SpaceTaskKind.Escort || Jailer != null || _view.Trapped != null || Duty.Ships.All(Gone2)) return null; float left = FirstJump - _clock; return left > ClockNear ? null : $"{(IsConvoy ? OnGuard ? "Your convoy" : "Their convoy" : OnGuard ? $"Your {_log.Ships[Duty.Ships[0]].Class}" : Listed(Duty.Ships))} can jump {(left > 0 ? $"in {Clocked(left)}" : "now")}"; // rule: m7-space-battle §31.7
    }
    const float ClockNear = 60; // seconds: as long as a way out takes, about. Whom the battle is about jumps after that, and who dies now has a part in it
    /// <summary>The ship that is dying is the one that takes the place for him. "Seven in ten of them get away" and "the battle is won as often" stood over his Hauler, alone at the wreck and 41 seconds from the last name (The Roll Call, 2:51, the critic of version 34): the shares were counted in battles about the field, and here the count is that ship's own and goes with it. Then: what becomes of the count when it leaves; Left: how long it still has to stand there. Null: it holds nothing. rule: m7-space-battle §31.9</summary>
    (string Then, string Left)? AtPlace(int[] go)
    {
        if (DutyIs != Rules.SpaceTaskKind.Hold || OnGuard || Watching || Duty.Place is not { } at || !go.Contains(_view.TaskHeld.Ship)) return null;
        return (!Duty.OneCount && _view.TaskThere > go.Count(i => _view.Ship(i) is { } s && at.Has(s.Motion.Xmm, s.Motion.Ymm)) ? "but the next one there needs longer" : $"but {Lower1(Anew)}", $"{(go.Length == 1 ? "It" : $"Your {_log.Ships[_view.TaskHeld.Ship].Class}")} needs {Clocked(HoldLeft)} more at {Place2}");
    }
    /// <summary>One of theirs that he knows of can shut everybody in, but its field is not on: it goes on by itself as soon as somebody leaves (rule: m7-space-battle §21.2). "Retreat takes about 25 s" and "about half of them get away" stood there, and nine seconds later nobody could jump (QA-252: with such a ship 34 of 100 jump, without one 68). A Subpoena or a Snare; null: none.</summary>
    public string Jailers() => Watching ? null : _view.Ships.Where(s => s.Side != Side && s.Class.HasField && !ShotOut(s)).Select(s => s.Class.Name).Concat(_view.Marks.Where(m => !Yours(m.Id) && m.Class.HasField).Select(m => m.Class.Name)).FirstOrDefault();
    /// <summary>The way out of one of them takes so long that the shares are others: "Retreat takes more than 2 min" stood over "seven in ten of them get away" (the critic of build 33). Whoever is that far from the edge is worse off when it leaves and better off when it stays.</summary>
    public bool LongWay(int[] go) => go.Any(i => Takes1(i) >= _screen.DyingFarSeconds);
    const int Even = 8; // of 100: nearer to each other than that, two counts are the same: with about ninety stops chance alone makes a difference of eight. With two or more others 58 and 51 of 100 were won in the count of build 33 (nine battles only with the ship, three only without it), and 57 and 52 over all three counts together, 180 stops
    /// <summary>One more big ship at the most goes on fighting without these: then sending them away costs battles, with two or more it does not. Of 44 such stops 20 battles were won with the ship and 9 without it, never one the other way round; of 54 others 30 and 28 (the count of 27 December, 16:07, records/dying-build-32.txt). The critic: "let each stop say what is different this time".</summary>
    public bool FewLeft(int[] go) => Own().Count(s => !s.Class.Small && !go.Contains(s.Id) && !Retreats(s.Id) && !StillFlees(s.Id) && !(Third(s) && WillNotLast(s.Id))) <= 1;
    /// <summary>46 of 100 are "about half", 20 "one in five": a share as one says it.</summary>
    public static string OutOf100(int percent) => new[] { (5, "one in twenty"), (10, "one in ten"), (20, "one in five"), (25, "one in four"), (33, "one in three"), (40, "four in ten"), (50, "about half"), (60, "six in ten"), (70, "seven in ten"), (80, "eight in ten"), (90, "nine in ten") }.MinBy(s => Math.Abs(s.Item1 - percent)).Item2;
    /// <summary>One line instead when none of them can leave: only what can be done now. A held ship turns, but it lays out no way before it is free (rule: m7-space-battle §22.3), and one without engines takes no order but an attack (§8: "engines").</summary>
    string StuckSays()
    {
        var stuck = _dying.Where(_chosen.Contains).Select(i => _view.Ship(i)).Where(s => s != null).ToArray(); if (stuck.Length == 0) return ""; bool one = stuck.Length == 1; string it = one ? "It" : "They", them = one ? "it" : "them";
        if (stuck.All(s => s.CannotLeave == "engines")) return $"{it} can neither leave nor turn. Send the others at {(Worst(stuck[0].Id) is >= 0 and var foe ? $"the {_log.Ships[foe].Class}" : $"whoever is on {them}")}.";
        if (stuck.FirstOrDefault(s => s.HeldBy != null) is { HeldBy: int by } held) return $"The {_log.Ships[by].Class} holds {(stuck.All(s => s.HeldBy != null) ? them : $"your {Which(held.Id)}")}: no way out, and no backing up. Turn a fresh side to them.";
        return $"{it} cannot leave now. Turn a fresh side to them, or back up.";
    }

    readonly Dictionary<int, int> _takes = new(); // seconds that a retreat of each of them takes, asked once when it stops
    int Takes1(int i) { if (!_takes.TryGetValue(i, out int takes)) _takes[i] = takes = Rules.WayOut.Takes(_view, i); return takes; }
    /// <summary>Below a third of its hull, and with so little time left that no way out is short enough.</summary>
    bool Gone1(int i) => _view.Ship(i) is { } s && Third(s) && StillFor(i) * 1000 < _screen.DyingHopelessMs;
    /// <summary>The rules' forecast gives it up, or it is gone in a moment: the very question that the numbers over the buttons were counted by. "It may not make it", said by the rate of the last six seconds, stood over "about half of them get away" (the critics of build 31).</summary>
    bool Late1(int i) => Gone1(i) || _tooLate.Contains(i);
    /// <summary>The second line under the clock while it stands for a dying ship: "Retreat takes more than 2 min: it may not make it." The rules' forecast is a straight way at full speed, and a big ship is slower than that (an Edict: 150 s said, 221 needed, the critic of 27 December). So from a minute on it says only what is sure.</summary>
    public string RetreatTakes()
    {
        if (!Pleads) return ""; int[] go = [.. _dying.Where(i => _chosen.Contains(i) && CanGo(i))]; if (go.Length == 0) return _dying.Length != 1 || _view.Ship(_dying[0]) is not { } s ? "" : s.HeldBy is int by ? $"Held by the {_log.Ships[by].Class}: break its shield." : s.CannotLeave is { } why ? $"{Why(why)}: it cannot leave." : "It is held here and cannot jump."; int longest = 0, late = 0;
        foreach (int i in go) { longest = Math.Max(longest, Takes1(i)); if (Late1(i)) late++; }
        return $"Retreat takes {AboutTime(longest)}{(late == 0 ? Jailers() is { } jailer ? $", if their {jailer} lets {(go.Length == 1 ? "it" : "them")} go." : "." : go.Length == 1 ? ": it may not make it." : late == go.Length ? ": they may not make it." : ": not all may make it.")}{(_dying.Where(i => _chosen.Contains(i) && _view.Ship(i) != null && !CanGo(i)).ToArray() is [var stays, ..] ? $" Your {Which(stays)} cannot leave." : "")}"; // two are dying and one of them is held: which one, for "Retreat" sends only the other
    }
    public static string AboutTime(int seconds) => seconds >= 120 ? "more than 2 min" : seconds >= 60 ? "more than 1 min" : $"about {Math.Max(5, (seconds + 2) / 5 * 5)} s";
    /// <summary>Its jump drive works and nobody holds it.</summary>
    public bool CanGo(int ship) => _view.Ship(ship) is { CannotLeave: null } s && !KeptHere(s);

    // ---------------------------------------------------------------- straight away from whoever hurts it

    /// <summary>Each chosen ship so many kilometres straight away from whoever hurts it most, stern first, the bow stays on that one. Nobody in sight: then it is still the player who says where to.</summary>
    void BackAway()
    {
        var orders = _chosen.Select(i => (Ship: i, From: Worst(i))).Where(o => o.From >= 0).Select(o => AwayFrom(o.Ship, o.From)).ToArray(); if (orders.Length == 0) { _backing = _chosen.Count > 0; Refuse("No enemy in sight: tap where to", Pointer); return; } Give(orders); Did("back");
    }
    Rules.SpaceOrder AwayFrom(int ship, int foe)
    {
        var at = Stands(ship); Vector3 me = SpaceLog.Place(at.X, at.Y) with { Y = 0 }, it = Place(_view.Ship(foe).Motion) with { Y = 0 }; var way = me - it; way = way.LengthSquared() < 1 ? Vector3.Back : way.Normalized(); float edge = (_view.Scene.RadiusMm - _view.Data.Params.EdgeM * 1000L) / 1000f, far = _screen.BackAwayM;
        // straight away when there is room; beside a rock or at the edge a little to one side, the least first
        var to = me + way * far; for (int k = 0; k <= 12; k++) { var p = me + way.Rotated(Vector3.Up, Mathf.DegToRad((k + 1) / 2 * 15 * (k % 2 == 0 ? 1 : -1))) * far; if (p.Length() < edge && !_view.Scene.RockCircles.Any(r => Between(new(me.X, me.Z), new(p.X, p.Z), new(SpaceLog.Place(r.X, r.Y).X, SpaceLog.Place(r.X, r.Y).Z)) < (r.R + _view.Ship(ship).Class.RockRoomMm) / 1000f)) { to = p; break; } }
        var goal = SpaceLog.Mm(to); return Rules.SpaceOrder.Back(ship, goal.X, goal.Y) with { Facing = Facing(to, it) };
    }

    // ---------------------------------------------------------------- the fresh side

    /// <summary>The side with the most left to fire, and of equal ones the one that is nearest round; null when it is turned to that enemy already, or when no side is better than another.</summary>
    Rules.GunArc? FreshSide(int ship, int foe)
    {
        if (foe < 0 || _view.Ship(ship) is not { } s || s.Class.Batteries.IsDefaultOrEmpty) return null; var arcs = new[] { Rules.GunArc.Bow, Rules.GunArc.Starboard, Rules.GunArc.Port, Rules.GunArc.Stern };
        float Left(Rules.GunArc a) => s.Class.Batteries.Select((b, i) => b.Arc == a ? s.Guns[i].ShellsLeft * (b.Gun switch { Rules.GunKind.Heavy => 10f, Rules.GunKind.Pulse => 5f, _ => 1f }) : 0).Sum();
        var at = Stands(ship); float now = Degrees(s.Motion.H); float Swing(Rules.GunArc a) => MathF.Abs(Mathf.Wrap(Degrees(SideTo(ship, foe, a).Facing!.Value) - now, -180, 180)); var best = arcs.OrderByDescending(Left).ThenBy(Swing).First(); return Left(best) <= 0 || Swing(best) < 30 ? null : best;
    }
    Rules.SpaceOrder SideTo(int ship, int foe, Rules.GunArc arc)
    {
        var at = Stands(ship); int to = Facing(SpaceLog.Place(at.X, at.Y), Place(_view.Ship(foe).Motion)), off = arc switch { Rules.GunArc.Bow => 0, Rules.GunArc.Starboard => 90, Rules.GunArc.Stern => 180, _ => 270 };
        return Rules.SpaceOrder.Move(ship, at) with { Facing = (int)Mathf.PosMod(to - off * 1_000_000L, 360_000_000L) };
    }
    /// <summary>While the battle stands for a dying ship the button turns its fresh side to whoever hurts it most. Whether it did.</summary>
    bool TurnsFresh()
    {
        if (!Pleads) return false; var orders = _chosen.Where(i => _dying.Contains(i)).Select(i => (Ship: i, Foe: Worst(i))).Where(o => FreshSide(o.Ship, o.Foe) != null).Select(o => SideTo(o.Ship, o.Foe, FreshSide(o.Ship, o.Foe).Value)).ToArray(); if (orders.Length == 0) return false; Give(orders); return true;
    }

    /// <summary>What the two buttons say over the bar while the battle stands for a dying ship; null: what they always say.</summary>
    string HelpWords(string button)
    {
        if (!Pleads) return null; int me = _chosen.First(i => _dying.Contains(i)), foe = Worst(me); if (foe < 0) return null; string name = _log.Ships[foe].Class;
        return button switch
        {
            "Back up" => $"Back up. {(_screen.BackAwayM / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} km straight away from the {name}, the bow stays on it.",
            "Turn" when FreshSide(me, foe) is { } arc => $"Turn. Its {arc switch { Rules.GunArc.Bow => "bow", Rules.GunArc.Stern => "stern", Rules.GunArc.Port => "port side", _ => "starboard side" }} to the {name}: there it has the most guns left. {SwingTicks(_view.Ship(me), SideTo(me, foe, arc).Facing!.Value) / 10} s.",
            _ => null,
        };
    }
}
