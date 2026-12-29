using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// More ships than the field takes: the others wait in the Deep and come one by one (rule sheet m7-space-battle §32). One quiet line under the player's list says who waits and who is on the way;
// the one that comes takes the line and the number of the one that went. An enemy's light is seen by everybody, but nobody says how many more of them there are.
public partial class SpaceCommand
{
    const float WaitHigh = 24; // points: the line under the list

    /// <summary>It is in this battle but has not come out of the Deep yet.</summary>
    bool StillWaits(int ship) => _view.Scene.Ships[ship].Waits && _log.Arrivals.All(a => a.Ship != ship);
    /// <summary>The player has seen it come out here, and not since.</summary>
    bool CameOutHere(Rules.MarkView m) => m.Tick == 0 || _log.Arrivals.Any(a => a.Ship == m.Id && Mathf.IsEqualApprox(a.At, m.Tick * SpaceLog.Tenth));

    readonly List<(float At, int Ship)> _came = new(); // who came out last, for the news: those of one moment share a line
    /// <summary>A ship has come: its number and its line, and the news.</summary>
    void Arrived(Rules.ShipArrived a)
    {
        bool own = Yours(a.Ship) && !Watching; if (own)
        {
            int n = Array.IndexOf(_numbered, a.For); if (n < 0) _numbered = [.. _numbered, a.Ship]; else _numbered[n] = a.Ship;
            for (int g = 0; g < _groups.Length; g++) if (_groups[g] is { } kept && a.For >= 0 && kept.Contains(a.For)) _groups[g] = kept.Select(i => i == a.For ? a.Ship : i).ToArray(); // whoever led three ships with one key leads three again
        }
        _came.RemoveAll(c => _clock - c.At > 1); var with = _came.Where(c => Yours(c.Ship) == Yours(a.Ship)).Select(c => c.Ship).ToArray(); _came.Add((_clock, a.Ship)); if (with.Length > 0) _news.RemoveAll(q => with.Contains(q.Ship) && q.Text == CameOut(with, own)); Put(a.Ship, CameOut([.. with, a.Ship], own), false); if (!own && !Watching) _sighted.Add(CameOut([.. with, a.Ship], own)); // it stays as long as one that comes into sight
        if (own && !_joined && StopsAtContact && _stopsSight && _screen.StopAtFirstContact && _ready && Biggest(a.Ship)) (_joins, _joinsAt) = (a.Ship, _clock + Appears);
    }

    int _joins = -1; float _joinsAt; bool _joined; /// <summary>For the check: the ship for which the battle has stopped, or is about to.</summary>
    public int Joins { get; private set; } = -1;
    /// <summary>Worth more than every other ship the player has on the field: the one he waited for.</summary>
    bool Biggest(int ship) { int worth = _view.Data[_log.Ships[ship].Class].Worth; return Own().All(s => s.Id == ship || s.Class.Worth < worth); }
    /// <summary>In every picture until it stands there, once in a battle: his biggest ship has come out of the Deep. The battle stops, a ring closes onto it and his Admiral says so. In River of Stone the Mandate for which he sends a Bond home came with one line of news (the stones' stranger, 29 December). rule: m7-space-battle §32.2</summary>
    void Join()
    {
        if (_joins < 0 || _clock < _joinsAt) return; int ship = Joins = _joins; _joins = -1; if (_view.Ship(ship) == null || Over || _host.Paused || _meets >= 0 || _sightStop > 0 && _clock - _sightStop < AfterDying || _dyingStops > 0 && _clock - _dyingAt < AfterDying) return; /* it has just stopped, or is about to: the news is enough */
        string cls = _log.Ships[ship].Class; _joined = true; _stoppedAt = _real; _host.Paused = true; _stopFor = $"Your {cls} is here. "; _closing.TryAdd(ship, -1); _restsAt = _mouse; if (!InPicture(ship)) { ShowAll(ship); _arrives = _real + SpaceEye.Takes * 0.8f; if (!Chased) _ours = !_eye.Follows; _goal = null; _width = 0; }
        if (_admirals[Side] != "" && Flag(Side) != null) _wishes.Add(new(Side, null, $"The {cls} is here.", _real, true));
    }
    /// <summary>" Five more of theirs wait in the Deep. One comes for each that they lose.", in a fight whose line on the page says it too; in the campaign nobody tells him. rule: m7-space-battle §31.1, §32.2</summary>
    string MoreOfThem()
    {
        int more = Campaign != null || Chase != null ? 0 : _view.Scene.Ships.Count(s => s.Waits && _view.Data[s.Class].Side != Side); return more == 0 ? "" : $" {Ui.NumberWord(more, true)} more of theirs {(more == 1 ? "waits" : "wait")} in the Deep. One comes for each that they lose.";
    }
    /// <summary>" Your Mandate and Decree wait in the Deep. One comes for each ship you send home or lose.", the player's own, in a fight of the list: without it nobody learns that a ship he sends home brings another one in. rule: m7-space-battle §31.1, §32.2</summary>
    string MoreOfYours()
    {
        if (Campaign != null || Chase != null || Watching || _view.Reserve.IsDefaultOrEmpty) return ""; bool one = _view.Reserve.Length == 1; return $" Your {Counted(_view.Reserve.Select(i => _log.Ships[i].Class))} {(one ? "waits" : "wait")} in the Deep. {(one ? "It comes as soon as" : "One comes for each ship")} you send {(one ? "a ship home or lose one" : "home or lose")}.";
    }
    const float ComesLate = 65, GoneBy = 45; // seconds: who sends one home before the start has the big one there after 36 to 56; who does it at the first stop of the battle, after 79 to 110
    /// <summary>
    /// He has lost, and his biggest ship lay in the Deep until one of the others was shot, while a troop ship of his could have gone home and made room for it. River of Stone, 96 starts, everybody at the first enemy and then at the first big one: 79 won when one Bond went home before the start, 1 when none did; sent home at the first stop, about 0:50, 0 of 24 (Skies lead and the critic, 29 December). Not said when one of his had left early and only a field kept the big one out. The core speaks of the ships that died, and
    /// "four of them fired at your Mandate together" is no advice. Null: no such battle. rule: m7-space-battle §15.7, §32.2
    /// </summary>
    string Waited(Rules.SpaceResult r)
    {
        if (Watching || Campaign != null || Chase != null || Duty != null || r.Winner != 1 - Side) return null; int Worth(int i) => _view.Data[_log.Ships[i].Class].Worth;
        var own = Enumerable.Range(0, _view.Scene.Ships.Length).Where(Yours).ToArray(); int big = own.OrderByDescending(Worth).First(), troop = own.FirstOrDefault(i => !_view.Scene.Ships[i].Waits && _view.Data[_log.Ships[i].Class].Batteries.IsDefaultOrEmpty, -1); if (troop < 0 || !_view.Scene.Ships[big].Waits || own.Count(i => Worth(i) == Worth(big)) > 1) return null;
        float came = _log.Arrivals.Where(a => a.Ship == big).Select(a => a.At).DefaultIfEmpty(-1).First(); if (came is >= 0 and < ComesLate || _log.Lefts.Any(l => Yours(l.Ship) && l.At < GoneBy)) return null;
        return $"Your {_log.Ships[big].Class} {(came < 0 ? "never came out of the Deep" : $"waited in the Deep until {(int)came / 60}:{(int)came % 60:00}")}. Send a {_log.Ships[troop].Class} home before the start, and the {_log.Ships[big].Class} comes within a minute.";
    }
    /// <summary>"Your Rake has come out of the Deep. Its number is 3.", "A Rake and a Dodger have come out of the Deep."</summary>
    string CameOut(int[] ships, bool own)
    {
        string who = Counted(ships.Select(i => _log.Ships[i].Class), !own), text = $"{(own ? "Your " + who : Capital(who))} {(ships.Length == 1 ? "has" : "have")} come out of the Deep."; if (!own) return text;
        var keys = ships.Select(i => Array.IndexOf(_numbered, i)).Where(Answers).Select(n => $"{n + 1}").ToArray(); return keys.Length < ships.Length ? text : keys.Length == 1 ? $"{text} Its number is {keys[0]}." : $"{text} Their numbers are {string.Join(", ", keys[..^1])} and {keys[^1]}.";
    }

    /// <summary>"2 more wait: Rake, Dodger", when one is on its way "The Rake comes in 14 s, 1 more waits", and while a field shuts the Deep "An enemy field keeps the Rake out"; empty when nobody waits.</summary>
    public string WhoWaits()
    {
        var all = _view.Reserve; if (all.IsDefaultOrEmpty || Over) return ""; string Name(int i) => _log.Ships[i].Class; bool comes = _view.NextAt >= 0; int more = comes ? all.Length - 1 : all.Length; string rest = more == 0 ? "" : $"{more} more {(more == 1 ? "waits" : "wait")}";
        if (comes && _view.Shut) // the seconds stand still as long as any field is on, one's own too
        {
            string kept = $"{(_view.Trapped != null ? "An enemy field" : "Your field")} keeps the {Name(all[0])} out", both = rest == "" ? kept : $"{kept}, {rest}"; return SpacePane.Wide(both) <= FleetWide - 40 ? both : kept;
        }
        if (comes) return $"The {Name(all[0])} comes in {Math.Max(1, (_view.NextAt - _view.Tick + 9) / 10)} s{(rest == "" ? "" : ", " + rest)}";
        string named = $"{rest}: {string.Join(", ", all.Select(Name).GroupBy(c => c).Select(g => g.Count() == 1 ? g.Key : $"{g.Count()} {g.Key}{(g.Key.EndsWith(" II", StringComparison.Ordinal) ? "" : "s")}"))}"; return SpacePane.Wide(named) <= FleetWide - 40 ? named : rest;
    }
}
