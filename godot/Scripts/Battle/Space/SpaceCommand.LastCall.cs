using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// A big ship that will not live as long as its way out takes (the Admiral, 27 December, 10:58, "no stop for a ship that cannot get away any more, one red line with the way out in it"). Counted by the Rules lead that morning, 185 stops: of such ships 3 of 100 live when they stay and 20 when they are sent away, and the battle is won as often either way: there is next to nothing to decide, so the battle does not stand still for it. It takes none of the three stops and none of the 20 seconds between them.
public partial class SpaceCommand
{
    const float AsksAgain = 1, Holds2 = 2.5f, Hopes = 3; // seconds of the battle: how often the rules are asked about a ship; so long their answer counts; so long they have to say that it can get away before the red line goes: with every salvo the answer may change for a moment
    readonly Dictionary<int, (bool Late, float At)> _foreseen = new(); System.Threading.Tasks.Task<(int, bool)[]> _foreAsk; int[] _foreFor = []; float _foreAt;
    readonly Dictionary<int, float> _givenUp = new(), _hopes1 = new(); string _lastCall; // who has the line, and since when on the player's clock; since when the answer is a better one; the line as it stands in the corner

    /// <summary>For the checks: the ships the red line is about.</summary>
    public IReadOnlyCollection<int> GivenUp => _givenUp.Keys; /// <summary>And the line itself, null: there is none.</summary>
    public string LastCall => _lastCall;
    /// <summary>The rules' own forecast of a moment ago: sent away now it does not live long enough. rule: m7-space-battle §30.6</summary>
    public bool WillNotLast(int ship) => _foreseen.TryGetValue(ship, out var f) && f.Late && _clock - f.At < Holds2;
    /// <summary>Only a ship that can be sent away and has lost a quarter of its hull is asked about: of the others the forecast is wrong too often (order 87).</summary>
    static bool Asks1(Rules.ShipView s) => s.CannotLeave == null && Hurt(s);

    /// <summary>Asks the rules about every big ship of the player that is under fire and not far from being called dying, once a second and beside the picture: the answer has to be there before the battle stops.</summary>
    void Foresee()
    {
        void Take((int Ship, bool Late)[] all) { foreach (var (ship, late) in all) _foreseen[ship] = (late, _foreAt); }
        if (_foreAsk is { IsCompleted: true } told) { _foreAsk = null; Take(told.IsCompletedSuccessfully ? told.Result : [.. _foreFor.Select(i => (i, false))]); } if (_foreAsk != null) return;
        int[] ships = [.. Own().Where(s => !s.Class.Small && Asks1(s) && !Retreats(s.Id) && (_givenUp.ContainsKey(s.Id) || _blows1.GetValueOrDefault(s.Id)?.Any(b => _view.Tick - b.Tick <= StaysOn) == true) && (!_foreseen.TryGetValue(s.Id, out var f) || _clock - f.At >= AsksAgain)).Select(s => s.Id)]; if (ships.Length == 0) return;
        var view = _view; _foreFor = ships; _foreAt = _clock; (int, bool)[] All() => [.. ships.Select(i => (i, Rules.WayOut.TooLate(view, i)))]; if (ByHand > 0) Take(All()); else _foreAsk = System.Threading.Tasks.Task.Run(All);
    }

    /// <summary>Of those who are dying now, whoever can still get away. The others get the red line and no stop. Nobody at all as long as the answer about one of them is on its way: it comes in a moment, and with it the question is a different one.</summary>
    Rules.ShipView[] StillCan(Rules.ShipView[] low)
    {
        if (low.Any(s => Asks1(s) && !(_foreseen.TryGetValue(s.Id, out var f) && _clock - f.At < Holds2))) return [];
        foreach (var s in low) if (WillNotLast(s.Id) && !_givenUp.ContainsKey(s.Id) && StillFor(s.Id) * 1000 >= _screen.DyingLostMs && !Stays1(s.Id, _lowSince1.GetValueOrDefault(s.Id, -98))) { _givenUp[s.Id] = _real; _dyingWhy.Add((s.Id, "will not last", _clock)); }
        return [.. low.Where(s => !WillNotLast(s.Id) && !_givenUp.ContainsKey(s.Id))];
    }
    /// <summary>Its order: it has been told to get away, or the player had this one ship in his hand and gave it another order: then he knows. An order for several ships is none: a click for the whole fleet half a second after the line had come took it away for good, and the ship died without a word (as in order 176).</summary>
    bool Stays1(int ship, float since) => _alone1.GetValueOrDefault(ship, -99) >= since; readonly Dictionary<int, float> _alone1 = new(); // when a ship was last given an order by itself that does not take it away, on the player's clock
    readonly Dictionary<int, float> _lowSince1 = new(); // since when it is dying, on the player's clock: an order from before that is no answer

    /// <summary>In every picture: the line stays until the ship is dead or has been given an order, or until for three seconds it could get away after all; then the battle may still stop for it like for any other.</summary>
    void LayLastCall()
    {
        foreach (int id in _givenUp.Keys.ToArray())
        {
            if (Over || Watching || _view.Ship(id) is not { CannotLeave: null } || Retreats(id) || StillFlees(id) || Stays1(id, _givenUp[id])) { _givenUp.Remove(id); _hopes1.Remove(id); continue; }
            if (_foreseen.GetValueOrDefault(id).Late) _hopes1.Remove(id); else if (!_hopes1.TryAdd(id, _clock) && _clock - _hopes1[id] >= Hopes) { _givenUp.Remove(id); _hopes1.Remove(id); }
        }
        int at = _lastCall == null ? -1 : _news.FindIndex(n => n.Text == _lastCall); string says = LastCallSays(); if (says == null) { if (at >= 0) _news.RemoveAt(at); _lastCall = null; return; }
        int ship = _givenUp.Keys.OrderByDescending(i => _log.Ships[i].Length).ThenBy(i => i).First(); _lastCall = says; if (at >= 0) _news[at] = (ship, says, at < _news.Count ? _news[at].At : _clock, true); else Put(ship, says, true);
    }

    /// <summary>"one in five": so many of those get away all the same. rule: the count in space-screen.csv</summary>
    string OneIn => OutOf100(_screen.DyingDoomedLeavesLives);
    /// <summary>The keys that send this one ship away and no other: "Press 2, then R". R alone sends away whoever is chosen, and that is mostly all of them.</summary>
    string SendsAway(int ship, bool brief = false) { string r = TacticalLook.KeyLabel(Key.R); return _chosen.Count == 1 && _chosen[0] == ship ? $"Press {r}" : Array.IndexOf(_numbered, ship) is >= 0 and var n && Answers(n) /* not when he keeps other ships under that number */ ? brief ? $"Press {n + 1}, then {r}" : $"Press {n + 1}, then {r}" : brief ? $"Click, then {r}" /* never the key alone: that sends away whoever is chosen */ : $"Click its row, then press {r}"; }
    string LastCallSays()
    {
        int[] all = [.. _givenUp.Keys.OrderByDescending(i => _log.Ships[i].Length).ThenBy(i => i)]; if (all.Length == 0) return null; string gets = $"{OneIn} still {(OneIn.StartsWith("one ") ? "gets" : "get")} away.";
        return $"Your {Which(all[0])} will not last. {SendsAway(all[0])}: {gets}" + (all.Length == 1 ? "" : $" Nor will your {string.Join(" and your ", all[1..].Select(Which))}."); // the biggest with its keys; the others have theirs in their rows
    }
    /// <summary>And at the ship itself, for whoever watches the fight and not the corner (its critic); null: it is not about this ship.</summary>
    string ShipCall(int ship) => _givenUp.ContainsKey(ship) ? $"{Which(ship)} will not last: {(_chosen.Count == 1 && _chosen[0] == ship ? "" : "click it, ")}press {TacticalLook.KeyLabel(Key.R)}" : null; // no key of the list here: he looks at the ship; its name, because in a fight two lie side by side
    /// <summary>The same in its row of the list; null: it is not about this ship.</summary>
    string RowCall(int ship) => _givenUp.ContainsKey(ship) ? $"Will not last. {SendsAway(ship, true)}: {OneIn}" : null;
}
