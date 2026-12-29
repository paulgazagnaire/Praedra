using System.Collections.Generic;
using System.Linq;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Who takes a ship's hull (69-the-big-night, reports/silent-powers-collective.md, 1): a Barricade was gone seconds after its shield, under two waves of torpedoes, and the battle said "guns hit" and "lost". Who loses his biggest ship reads now that bombers were near when
// the shield fell, that they are on it, and who took most of the hull.
public partial class SpaceCommand
{
    const int TookTicks = 300; const float BombersNear = 5000; const int BombersMany = 2; // what was done in the last 30 seconds counts; metres: a bomber is over the ship ten seconds later at the most; one alone is no wave
    readonly Dictionary<int, List<(int Tick, string Who, long Hull)>> _took = new();
    /// <summary>A shell or a torpedo took hull from a ship of the player's.</summary>
    void Took(Rules.TurnLanded l, int by, Rules.GunKind gun)
    {
        if (l.Hull <= 0 || l.Target < 0 || _log.IsCraft(l.Target) || !Yours(l.Target)) return; if (!_took.TryGetValue(l.Target, out var all)) _took[l.Target] = all = new(); all.RemoveAll(t => l.Tick - t.Tick > TookTicks);
        string who = gun == Rules.GunKind.Torpedo ? "bombers" : by < 0 ? "somebody out of sight" : _log.IsCraft(by) ? "squadrons" : _log.Ships.Count(o => !o.Hand && o.Class == _log.Units[by].Class) == 1 ? $"the {_log.Units[by].Class}" : SpaceDeed.Many([_log.Units[by].Class]); all.Add((l.Tick, who, l.Hull)); var key = (l.Target, gun == Rules.GunKind.Torpedo ? "torpedoes" : by < 0 ? "" : _log.IsCraft(by) ? "squadrons" : _log.Units[by].Class); var (sum, those) = _tookAll.GetValueOrDefault(key); if (those == null) those = new(); those.Add(by); _tookAll[key] = (sum + l.Hull, those); if (by >= 0 && (_log.IsCraft(by) ? BelongsTo(by) : by) is >= 0 and var foe) { _hurtFrom.TryAdd(foe, l.Tick); _tookBy[(l.Target, foe, _log.IsCraft(by))] = _tookBy.GetValueOrDefault((l.Target, foe, _log.IsCraft(by))) + l.Hull; }
    }
    readonly Dictionary<(int Ship, string Who), (long Hull, HashSet<int> By)> _tookAll = new(); // the same over the whole battle, by class of the shooter, and which ones
    /// <summary>The end card of a lost battle always says why (the Admiral, order 200): when nothing stands out, what killed the ship that was worth most, with its share of the hull: "Torpedoes took 48 of 100 of your Edict." Null: no ship of his was lost, then the task says it.</summary>
    public string WhatKilled() => _log.Deaths.Where(d => !_log.IsCraft(d.Ship) && Yours(d.Ship)).Select(d => d.Ship).Distinct().OrderByDescending(i => _view.Data[_log.Ships[i].Class].Worth).ThenBy(i => i).Select(i => Killed(i).Says).FirstOrDefault(s => s != null);
    /// <summary>
    /// One enemy, with its squadrons, did half or more of all the damage to his ships, and for a minute or longer after its first hit nothing of his, or hardly anything, fired at it: "Nothing of yours fired at the Decree II until 5:26. It destroyed five of your ships." (the Admiral, 27 December, 14:13; and the critic, whose card said "The guns of the Decree II took 53 of 100 of your Ark": a number and no reason). Null: it was not so.
    /// </summary>
    public string LeftAlone()
    {
        var foe = _tookBy.GroupBy(t => t.Key.By).Select(g => (By: g.Key, Hull: g.Sum(t => t.Value))).OrderByDescending(g => g.Hull).ThenBy(g => g.By).FirstOrDefault(); if (foe.Hull == 0 || foe.Hull * 2 < _tookAll.Values.Sum(t => t.Hull) || !_hurtFrom.TryGetValue(foe.By, out int since)) return null;
        var shots = _shotsAt.SelectMany(s => s.Value.Select(t => (Tick: t, At: s.Key == foe.By))).OrderBy(s => s.Tick).ToArray(); int until = -1; // the first time that in 20 seconds a quarter of his shots went at it: before that it was left alone
        for (int i = 0; i < shots.Length && until < 0; i++) if (shots[i].At) { int end = i, at = 0; for (; end < shots.Length && shots[end].Tick <= shots[i].Tick + AtItTicks; end++) if (shots[end].At) at++; if (at * 4 >= end - i) until = shots[i].Tick; }
        int to = until < 0 ? _view.Tick : until, before = shots.Count(s => s.At && s.Tick < to), all = shots.Count(s => s.Tick < to); if (to - since < AloneTicks || before * 100 > all * HardlyPercent) return null;
        int[] dead = [.. _log.Deaths.Where(d => !_log.IsCraft(d.Ship) && Yours(d.Ship)).Select(d => d.Ship).Distinct()], its = [.. dead.Where(i => _host.Ended is { } b ? b.Ships.FirstOrDefault(x => x.Id == i) is { } x1 && SpaceAccount.Killer(b, x1) == foe.By /* as the list of its deeds on the same card counts */ : _tookBy.Where(t => t.Key.Ship == i).GroupBy(t => t.Key.By).Select(g => (By: g.Key, Hull: g.Sum(t => t.Value))).OrderByDescending(g => g.Hull).ThenBy(g => g.By).FirstOrDefault().By == foe.By && _tookBy.Keys.Any(t => t.Ship == i))]; int had = _log.Ships.Count(s => s.Hand);
        string one = _log.Ships.Count(o => !o.Hand && o.Class == _log.Ships[foe.By].Class) == 1 ? $"the {_log.Ships[foe.By].Class}" : $"one {_log.Ships[foe.By].Class}";
        return $"{(before == 0 ? "Nothing" : "Hardly anything")} of yours fired at {one}{(until < 0 ? "" : $" until {until / 600}:{until / 10 % 60:00}")}. It {(its.Length == 0 ? "did most of the damage to your ships" : its.Length == 1 ? $"destroyed your {Which(its[0])}" : its.Length == had ? had == 2 ? "destroyed both of your ships" : $"destroyed all {Said(had)} of your ships" : $"destroyed {Said(its.Length)} of your ships")}.";
    }
    /// <summary>
    /// Why he lost, when no single mistake stands out: whom he left alone; what killed his dearest ship when that is the reason; whoever did the most damage and got few of his shots: "The Homeward did 47 of 100 of the damage to your ships. Only 29 of 100 of your shots went at it."; and only then the bare number, which gives no reason (the critic of 27 December).
    /// </summary>
    public string WhyLost()
    {
        if (LeftAlone() is { } alone) return alone; int dearest = _log.Deaths.Where(d => !_log.IsCraft(d.Ship) && Yours(d.Ship)).Select(d => d.Ship).OrderByDescending(i => _view.Data[_log.Ships[i].Class].Worth).ThenBy(i => i).DefaultIfEmpty(-1).First(); if (dearest >= 0 && Killed(dearest) is { First: true } killed) return killed.Says; return Unfought() ?? WhatKilled();
    }
    /// <summary>One enemy did a third of all the damage or more, and few of his shots went at it. Null: it was not so.</summary>
    string Unfought()
    {
        var foe = _tookBy.GroupBy(t => t.Key.By).Select(g => (By: g.Key, Hull: g.Sum(t => t.Value))).OrderByDescending(g => g.Hull).ThenBy(g => g.By).FirstOrDefault(); long all = _tookAll.Values.Sum(t => t.Hull), hull = all == 0 ? 0 : foe.Hull * 100 / all; int shots = _shotsAt.Values.Sum(s => s.Count), at = shots == 0 ? 100 : (_shotsAt.GetValueOrDefault(foe.By)?.Count ?? 0) * 100 / shots;
        if (hull < MostHull || at >= hull || at >= FewShots) return null; string who = _log.Ships.Count(o => !o.Hand && o.Class == _log.Ships[foe.By].Class) == 1 ? $"The {_log.Ships[foe.By].Class}" : $"One {_log.Ships[foe.By].Class}"; return $"{who} did {hull} of 100 of the damage to your ships. {(at < 1 ? "Hardly one" : $"Only {at} of 100")} of your shots went at it.";
    }
    const int MostHull = 35, FewShots = 40; // of 100: so much of all the damage and one enemy stands out; so many of his shots at it and he did fight it
    readonly Dictionary<int, int> _hurtFrom = new(); const int AtItTicks = 200, AloneTicks = 600; // by enemy ship: the tick in which it or a squadron of its took hull from one of his ships for the first time
    /// <summary>What killed this ship of his, and whether that is the reason to name before "four of them fired at it together" (the Admiral, 27 December, 14:13: a Homeward that nobody had fired at destroyed all three of his ships, and the card said "together"): one enemy with its squadrons did half of it or more and nothing of his, or hardly anything, had fired at it before; or torpedoes did half of it.</summary>
    (string Says, bool First) Killed(int ship)
    {
        long whole = _view.Data[_log.Ships[ship].Class].HullMilli; long Share(long hull) => System.Math.Clamp(hull * 100 / whole, 1, 100);
        var from = _tookBy.Where(t => t.Key.Ship == ship).GroupBy(t => t.Key.By).Select(g => (Foe: g.Key, Hull: g.Sum(t => t.Value), Wing: g.Where(t => t.Key.Wing).Sum(t => t.Value))).OrderByDescending(g => g.Hull).ThenBy(g => g.Foe).FirstOrDefault(); int died = _log.Deaths.Where(d => d.Ship == ship).Select(d => (int)(d.At / SpaceLog.Tenth)).DefaultIfEmpty(int.MaxValue).First();
        long ByOne() => _host.Ended is { } b && b.Ships.FirstOrDefault(s => s.Id == from.Foe) is { } it && b.Ships.FirstOrDefault(s => s.Id == ship) is { } gone && SpaceAccount.Took(b, it, gone) is > 0 and var of ? of : Share(from.Hull); /* the very number of the list below it, the shells from out of sight too */
        int Shots(IEnumerable<int> at) => at.Count(t => t < died); int atIt = from.Hull * 2 < whole ? 0 : Shots(_shotsAt.GetValueOrDefault(from.Foe) ?? []), all = Shots(_shotsAt.Values.SelectMany(s => s)); if (from.Hull * 2 >= whole && atIt * 100 <= all * HardlyPercent) return ($"{With(from.Foe, from.Hull, from.Wing)} took {ByOne()} of 100 of your {Which(ship)}. {(atIt == 0 ? "Nothing" : "Hardly anything")} of yours had fired at {(OneOf(from.Foe).StartsWith("the ") ? "it" : $"that {_log.Ships[from.Foe].Class}")}.", true);
        var by = _tookAll.Where(t => t.Key.Ship == ship).OrderByDescending(t => t.Value.Hull).ThenBy(t => t.Key.Who, System.StringComparer.Ordinal).ToArray(); if (by.Length == 0) return (null, false); long share = Share(by[0].Value.Hull); if (from.Hull > 0 && (by[0].Key.Who == "torpedoes" ? share < 50 && from.Hull > by[0].Value.Hull : from.Hull >= by[0].Value.Hull)) return ($"{With(from.Foe, from.Hull, from.Wing)} took {ByOne()} of 100 of your {Which(ship)}.", false); /* its guns alone were 37, and further down on the same card stood 63 (QA-258) */ int many = by[0].Value.By.Count; bool only = _log.Ships.Count(o => !o.Hand && o.Class == by[0].Key.Who) == 1;
        string who = by[0].Key.Who switch { "torpedoes" => "Torpedoes", "squadrons" => "The guns of their squadrons", "" => "Guns that nobody saw", var guns => $"The guns of {(only ? $"the {guns}" : many == 1 ? $"one {guns}" : $"{Said(many)} {guns}s")}" }; return ($"{who} took {share} of 100 of your {Which(ship)}.", by[0].Key.Who == "torpedoes" && share >= 50);
    }
    /// <summary>"the Rake", or "one Rake" when they had several.</summary>
    string OneOf(int foe) => $"{(_log.Ships.Count(o => !o.Hand && o.Class == _log.Ships[foe].Class) == 1 ? "the" : "one")} {_log.Ships[foe].Class}";
    /// <summary>With what one enemy did it: "The guns of the Rake", "The squadrons of one Ark", "The Barricade with its squadrons".</summary>
    string With(int foe, long hull, long wing) => wing * 20 <= hull ? $"The guns of {OneOf(foe)}" : wing * 20 >= hull * 19 ? $"The squadrons of {OneOf(foe)}" : $"{Capital(OneOf(foe))} with its squadrons";
    /// <summary>
    /// A convoy of his is lost: the reason is about the ship of it that was lost last, whoever else had to suffer. "The guns of the Rake took 83 of 100 of your Bond. Nothing of yours had fired at it." The core weighs its mistakes by damage, and a Bond has 300 of hull: in 20 of 30 lost White Lies it spoke of a warship that lived (QA-259). Null: no such battle, or the core's mistake is about that convoy.
    /// </summary>
    string ConvoyLost(Rules.SpaceResult r)
    {
        if (Watching || r.Winner != 1 - Side || r.Reason != Rules.SpaceEndReason.Task || Duty is not { } duty || DutyIs != Rules.SpaceTaskKind.Escort || duty.Side != Side) return null;
        var (at, ship) = _log.Deaths.Where(d => duty.Ships.Contains(d.Ship)).Select(d => (d.At, d.Ship)).DefaultIfEmpty((0, -1)).Last(); if (ship < 0) return null; var how = Killed(ship); if (SentOffEarly(_host.Ended.Ships[ship], duty) is { } lit) return how is { Says: { } by } ? $"{WhoOnly(by)} {lit}" : lit; // before everything else: it is his one key, and all the rest came of it
        if (LeftBeside(ship, at) is { } beside) return how is { Says: { } who } ? $"{WhoOnly(who)} {beside}" : beside; // "do the same to them" helps nobody who has a ship to save
        if (_host.Mistake is { } known && duty.Ships.Contains(known.Own) || how is not ({ } says, var first)) return null; if (first && !says.StartsWith("Torpedoes")) return says; // it says already that nobody had fired at that one
        int foe = _tookBy.Where(t => t.Key.Ship == ship).GroupBy(t => t.Key.By).OrderByDescending(g => g.Sum(t => t.Value)).ThenBy(g => g.Key).Select(g => g.Key).FirstOrDefault(-1), died = (int)(at / SpaceLog.Tenth), all = _shotsAt.Values.Sum(s => s.Count(t => t < died));
        // "The guns of two Dodgers took 68 of 100": then the shots at both of them count, and it is "them"
        bool several = foe >= 0 && says.Contains($" {_log.Ships[foe].Class}s took "); int its = foe < 0 ? 0 : (several ? _tookAll[(ship, _log.Ships[foe].Class)].By.ToArray() : [foe]).Sum(f => _shotsAt.GetValueOrDefault(f)?.Count(t => t < died) ?? 0);
        if (foe >= 0 && all > 0 && says.Contains($" {_log.Ships[foe].Class}") && its * 100 / all < FewShots) return $"{says} {(its == 0 ? "None" : $"Only {System.Math.Max(1, its * 100 / all)} of 100")} of your shots had gone at {(several ? "them" : "it")}.";
        var near = _log.Ships.Where(o => Yours(o.Id) && !duty.Ships.Contains(o.Id) && !_log.Deaths.Any(d => d.Ship == o.Id && d.At <= at)).Select(o => _s.Ships[o.Id].Flight.Place(at).DistanceTo(_s.Ships[ship].Flight.Place(at))).DefaultIfEmpty(0).Min(); return near < Afar ? says : $"{says} The nearest of your warships was {near / 1000:0} km away.";
    }
    /// <summary>Who did it, and no word more: "Hardly anything of yours had fired at that Grudge. It was 1.9 km from your Mandate" was about the Grudge, and one line too long.</summary>
    static string WhoOnly(string says) => says.IndexOf(". ", System.StringComparison.Ordinal) is > 0 and var end ? says[..(end + 1)] : says;
    /// <summary>A guarded ship that was told to leave long before its drive was ready, and that they saw by the light of it: that is the mistake, and the player made it with one key. Null: no such thing. rule: m7-space-battle §31.7</summary>
    static string SentOffEarly(Rules.SpaceShip s, Rules.SpaceTask duty) =>
        s.LitAt < 0 || s.LitSeen < LitLeast || duty.Ready - s.LitAt < EarlyTicks ? null : $"You told it to leave {(duty.Ready - s.LitAt + 300) / 600} min before its drive was ready, and its light showed it to them.";
    /// <summary>
    /// A ship to save that has no gun and was beside one of his big ships when the first shell came for it: their guns go there first, and it follows his big ship into the fight when he chooses it with the others (19.6). ● Normal, two clicks for the fleet, of 100: with the fleet 27 and 43,
    /// left alone behind 58 and 56 (White Lie, The Convoy). Null: it was alone, or it can shoot. rule: m7-space-battle §31.7
    /// </summary>
    string LeftBeside(int ship, float at)
    {
        bool Shell(SpaceLog.Shot s) => s.Gun != SpaceLog.Gun.Ciws; Godot.Vector3 Lay(int i, float t) => _s.Ships[i].Flight.Place(t) with { Y = 0 };
        if (_view.Data[_log.Ships[ship].Class].Batteries.Any(b => b.Gun != Rules.GunKind.Ciws)) return null; var first = _log.Shots.Where(s => s.At == ship && Shell(s)).OrderBy(s => s.Fired).FirstOrDefault(); float came = System.Math.Min(first?.Fired ?? at, at);
        var big = _log.Ships.Where(o => Yours(o.Id) && o.Id != ship && !_view.Data[o.Class].Small && !_log.Deaths.Any(d => d.Ship == o.Id && d.At <= came)).Select(o => (Far: (float)Lay(o.Id, came).DistanceTo(Lay(ship, came)), o.Id)).OrderBy(o => o.Far).ToArray(); if (big.Length == 0) return null;
        // the nearest one that they had fired at already: only that one brings guns along. The nearest of all may still have been whole (White Lie, all chosen and one click: the Decree beside the Bond had not a scratch, the Mandate was under fire)
        if (big.FirstOrDefault(o => o.Far <= BesideM && _log.Shots.Any(s => s.At == o.Id && Shell(s) && s.Fired < came), (Far: 0f, Id: -1)) is { Id: >= 0 } by)
            // he had left it alone and his own ship flew to it: "leave it behind" is what he did (The Convoy led as its tip says, both behind the rock on the right, one click for the warships)
            return Lay(ship, 0).DistanceTo(Lay(ship, came)) < StayedM && Lay(by.Id, 0).DistanceTo(Lay(ship, 0)) - by.Far > CameM ? $"Your {Which(by.Id)} came within {by.Far / 1000:0.0} km of it and brought their guns along: fight them farther away from it."
                : $"It was {by.Far / 1000:0.0} km from your {Which(by.Id)}, and their guns go there first: leave it behind, far from your big ships.";
        // nobody had fired at a big ship near it: they came for the Bond, for it was the first thing in their way (White Lie, put beside the ice instead of behind it). At the edge already there is no farther: White Lie led as its tip says, four of
        // five shot down and the fifth got it at 3:56, and the card told him to put it where he had put it
        if (first == null || _log.IsCraft(first.From) || _view.Scene.RadiusMm / 1000f - Lay(ship, came).Length() < AtEdgeM) return null;
        return Lay(ship, came).DistanceTo(Lay(first.From, came)) < Lay(big[0].Id, came).DistanceTo(Lay(first.From, came)) ? "It was nearer to them than your big ships: put it farther away, at the edge, behind a rock." : null;
    }
    const float BesideM = 4000, AtEdgeM = 1200, StayedM = 500, CameM = 1000; // metres. DEFAULT
    const int LitLeast = 100, EarlyTicks = 900; // seen by that light alone for 10 s; told 90 s before its drive is ready: whoever waits for the line under the clock never is
    const float Afar = 5000; // metres: no guard any more
    readonly Dictionary<(int Ship, int By, bool Wing), long> _tookBy = new(); readonly Dictionary<int, List<int>> _shotsAt = new(); const int HardlyPercent = 10; // hull taken from each of his ships by each enemy ship, with its guns or by its squadrons; when something of his fired at each enemy ship, CIWS left out; and of 100 shots so many at one of them are hardly any
    /// <summary>"bombers and the Decree": who took most of its hull, and the next one when that one did at least half as much; empty: nobody knows.</summary>
    string TakenBy(int ship)
    {
        var all = (_took.GetValueOrDefault(ship) ?? []).GroupBy(t => t.Who).Select(g => (Who: g.Key, Hull: g.Sum(t => t.Hull))).OrderByDescending(g => g.Hull).ThenBy(g => g.Who, System.StringComparer.Ordinal).ToArray();
        return all.Length == 0 ? "" : all.Length > 1 && all[1].Hull * 2 >= all[0].Hull ? $"{all[0].Who} and {all[1].Who}" : all[0].Who;
    }
    readonly Dictionary<int, int> _lostTo = new(); /// <summary>For the check: the enemy ship that the line of its loss is about, its squadrons counted with it, -1: nobody known.</summary>
    public int LostToWhom(int ship) => _lostTo.GetValueOrDefault(ship, -1);
    /// <summary>
    /// Who destroyed a ship of his, for the line of its loss: the one enemy that took the most of its hull in the whole battle, as the end card counts it (QA-264: "lost to the Decree" in the news, "Mandate, destroyed a Rake" on the card; the line knew only the last half minute),
    /// and the next one when that one did at least half as much. "bombers" is one whose squadrons did most of its share. When somebody whom nobody saw did more than all of them, what the last half minute tells.
    /// </summary>
    string LostTo(int ship)
    {
        if (_tookBy.Any(t => t.Key.Ship == ship)) _lostTo[ship] = _tookBy.Where(t => t.Key.Ship == ship).GroupBy(t => t.Key.By).OrderByDescending(g => g.Sum(t => t.Value)).ThenBy(g => g.Key).First().Key;
        var by = _tookBy.Where(t => t.Key.Ship == ship).GroupBy(t => t.Key.By).Select(g => (Foe: g.Key, Hull: g.Sum(t => t.Value), Wing: g.Where(t => t.Key.Wing).Sum(t => t.Value))).OrderByDescending(g => g.Hull).ThenBy(g => g.Foe).ToArray();
        if (by.Length == 0 || _tookAll.GetValueOrDefault((ship, "")).Hull > by.Sum(g => g.Hull)) return TakenBy(ship); long torpedoes = _tookAll.GetValueOrDefault((ship, "torpedoes")).Hull, guns = _tookAll.GetValueOrDefault((ship, "squadrons")).Hull;
        string Class((int Foe, long Hull, long Wing) g) => _log.Ships[g.Foe].Class; string Name((int Foe, long Hull, long Wing) g) => g.Wing * 2 > g.Hull ? torpedoes >= guns ? "bombers" : "squadrons" : _log.Ships.Count(o => !o.Hand && o.Class == Class(g)) == 1 ? $"the {Class(g)}" : SpaceDeed.Many([Class(g)]);
        if (by.Length < 2 || by[1].Hull * 2 < by[0].Hull) return Name(by[0]); return Name(by[0]) != Name(by[1]) ? $"{Name(by[0])} and {Name(by[1])}" : by[0].Wing * 2 > by[0].Hull ? Name(by[0]) : SpaceDeed.Many([Class(by[0]), Class(by[1])]);
    }
    /// <summary>How many enemy bombers the player sees near this ship. Whether they have torpedoes left nobody knows of an enemy's.</summary>
    int BombersBy(int ship) => _view.Ship(ship) is not { } s ? 0 : _view.Fighters.Count(f => f.Side != s.Side && f.Motion is { } m && _view.Data[f.Class.Name].Fighter is { Torpedoes: > 0 } && Place(m).DistanceTo(Place(s.Motion)) < BombersNear);
    /// <summary>Behind "shield down": the bombers that are near then. They come at once, that is what they waited for.</summary>
    string AndBombers(int ship) { int near = Yours(ship) && !Watching && !_bombs.Any(b => b.Go) /* they go for one ship then, and the red line says so: beside "Ten bombers go for your Edict" stood "Your Decree: shield down, 10 bombers near" */ ? BombersBy(ship) : 0; if (near < BombersMany || BombsTold(ship)) return ""; _said[(ship, OnIt)] = _clock; return $", {near} bombers near"; }
    const string OnIt = "bombers on it";
}
