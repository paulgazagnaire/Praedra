using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// A big ship that will not live as long as its way out takes (the Admiral, 27 December, 10:58, "no stop for a ship that cannot get away any more, one red line"). Counted on the finished tree of build 32, all fourteen fights, starts 1 to 6, each battle played on both ways: of 55 such ships 6 lived when they stayed and 7 when they were sent away, and 19 and 18 battles were won (69-the-big-night/records/dying-build-32.txt): there is nothing to decide, so the battle does not stand still for it, and no way out is named that is none. It takes none of the three stops and none of the 20 seconds between them.
public partial class SpaceCommand
{
    const float AsksAgain = 1, Holds2 = 2.5f, Hopes = 3, StaysOff = 6; // seconds of the battle: how often the rules are asked about a ship; so long their answer counts; so long they have to say that it can get away before the red line goes: with every salvo the answer may change for a moment; and so long the line stays away then, for "Nor will your Grudge" went and came within three seconds (the critic)
    readonly Dictionary<int, (bool Late, float At)> _foreseen = new(); System.Threading.Tasks.Task<(int, bool)[]> _foreAsk; int[] _foreFor = []; float _foreAt;
    readonly Dictionary<int, float> _givenUp = new(), _hopes1 = new(); readonly HashSet<int> _canAgain = new(); /* had the line and could get away after all: when the battle stops for it now, that is the news */ string _lastCall; // who has the line, and since when on the player's clock; since when the answer is a better one; the line as it stands in the corner

    readonly Dictionary<int, (float At, int Takes)> _saidAt = new(); readonly Dictionary<int, float> _hoped = new(); /* when the line went because it could get away after all */ readonly Dictionary<int, long> _outlived = new(); // when the line came, on the battle's clock, and how long its way out took then; who has proved it wrong, with the hull it had left: such a ship gets the line again only when half of that is gone too
    /// <summary>For the checks: the ships the red line is about.</summary>
    public IReadOnlyCollection<int> GivenUp => _givenUp.Keys; /// <summary>And the line itself, null: there is none.</summary>
    public string LastCall => _lastCall;
    /// <summary>His flagship has a question of its own (SpaceCommand.Flagship.cs), and with it the red line would say the same four times over (the critic); without anybody else to bring home there is no question, and it has the line like every other ship.</summary>
    public bool Unsaid(int ship) => ship == _star && _stopsDying && (StopsForDying ?? ByHand <= 0) && !Watching && (_flagAsked || Own().Any(s => s.Id != _star && CanGo(s.Id) && !Retreats(s.Id)));
    /// <summary>The rules' own forecast of a moment ago: sent away now it does not live long enough. rule: m7-space-battle §30.6</summary>
    public bool WillNotLast(int ship) => _foreseen.TryGetValue(ship, out var f) && f.Late && _clock - f.At < Holds2;
    /// <summary>Only a ship that can be sent away and may be called dying is asked about. Not from three quarters of the hull on, as elsewhere (order 87): of 13 dying ships between 75 and 80 of 100 that the forecast gave up none lived that stayed and 2 that were sent away (records/dying-build-32.txt), and the battle stood still for an Edict with half a minute to live and "Retreat takes more than 2 min" (the critic).</summary>
    bool Asks1(Rules.ShipView s) => s.CannotLeave == null && s.Hull * 100 < s.Class.HullMilli * Math.Max(75, _screen.DyingBelowPercent);

    /// <summary>Asks the rules about every big ship of the player that is under fire and not far from being called dying, once a second and beside the picture: the answer has to be there before the battle stops.</summary>
    void Foresee()
    {
        void Take((int Ship, bool Late)[] all) { foreach (var (ship, late) in all) _foreseen[ship] = (late, _foreAt); }
        if (_foreAsk is { IsCompleted: true } told) { _foreAsk = null; Take(told.IsCompletedSuccessfully ? told.Result : [.. _foreFor.Select(i => (i, false))]); } if (_foreAsk != null) return;
        int[] ships = [.. Own().Where(s => !s.Class.Small && Asks1(s) && !Retreats(s.Id) && (_givenUp.ContainsKey(s.Id) || _blows1.GetValueOrDefault(s.Id)?.Any(b => _view.Tick - b.Tick <= StaysOn) == true) && (!_foreseen.TryGetValue(s.Id, out var f) || _clock - f.At >= AsksAgain)).Select(s => s.Id)]; if (ships.Length == 0) return;
        var view = _view; _foreFor = ships; _foreAt = _clock; (int, bool)[] All() => [.. ships.Select(i => (i, Rules.WayOut.TooLate(view, i)))]; if (ByHand > 0) Take(All()); else _foreAsk = System.Threading.Tasks.Task.Run(All);
    }

    /// <summary>The forecast gives it up, or it is below a third of its hull and gone in ten seconds. Not one that is held or has no engines: that one has words of its own (StuckSays).</summary>
    bool Lost1(Rules.ShipView s) => WillNotLast(s.Id) || s.CannotLeave == null && Gone1(s.Id);

    /// <summary>Of those who are dying now, whoever can still get away. The others get the red line and no stop. Nobody at all as long as the answer about one of them is on its way: it comes in a moment, and with it the question is a different one.</summary>
    Rules.ShipView[] StillCan(Rules.ShipView[] low)
    {
        if (low.Any(s => Asks1(s) && !(_foreseen.TryGetValue(s.Id, out var f) && _clock - f.At < Holds2))) return [];
        foreach (var s in low) if (Lost1(s) && !_givenUp.ContainsKey(s.Id) && StillFor(s.Id) * 1000 >= _screen.DyingLostMs && !Stays1(s.Id, _real - JustTold) && (!_outlived.TryGetValue(s.Id, out long had) || s.Hull * 2 < had) && _clock - _hoped.GetValueOrDefault(s.Id, -99) >= StaysOff) { _givenUp[s.Id] = _real; _saidAt[s.Id] = (_clock, Rules.WayOut.Takes(_view, s.Id)); _dyingWhy.Add((s.Id, "will not last", _clock)); }
        return [.. low.Where(s => !Lost1(s) && !_givenUp.ContainsKey(s.Id))]; // Lost1, not only the forecast: a third of its hull or less and gone in ten seconds. The forecast of a moment ago may still let it go: "Your Shiv is dying, but it can get away now" stood over "Retreat: with so little time left hardly one gets away", and it was lost within seven seconds (the critic, What the Hand Left, 2:03)
    }
    /// <summary>Its order: it has been told to get away, or the player had this one ship in his hand and gave it another order: then he knows. An order for several ships is none: a click for the whole fleet half a second after the line had come took it away for good, and the ship died without a word (as in order 176).</summary>
    bool Stays1(int ship, float since) => _alone1.GetValueOrDefault(ship, -99) >= since; readonly Dictionary<int, float> _alone1 = new(); // when a ship was last given an order by itself that does not take it away, on the player's clock
    const float JustTold = 2; // seconds of the player's: after an order for this ship the line waits so long. An order from before it came is no answer to it: a Mandate that had just been told to stop died without a line and without a stop (River of Stone, start 1)

    /// <summary>In every picture: the line stays until the ship is dead or has been given an order, or until for three seconds it could get away after all; then the battle may still stop for it like for any other.</summary>
    void LayLastCall()
    {
        foreach (int id in _givenUp.Keys.ToArray())
        {
            if (Over || Watching || _view.Ship(id) is not { CannotLeave: null } || Retreats(id) || StillFlees(id) || Stays1(id, _givenUp[id])) { _givenUp.Remove(id); _hopes1.Remove(id); continue; }
            if (_saidAt.TryGetValue(id, out var said) && _clock - said.At >= said.Takes && StillFor(id) > _screen.DyingSeconds) { _givenUp.Remove(id); _hopes1.Remove(id); _outlived[id] = _view.Ship(id).Hull; _dyingWhy.Add((id, "outlived it", _clock)); continue; } // it has lived as long as its whole way out would have taken, and is not at its last breath: the forecast was wrong. "Your Ark (1) will not last" stood for two and a half minutes over an Ark that fought on (the critic of 27 December, in The Canyon)
            if (_foreseen.GetValueOrDefault(id).Late || Gone1(id)) _hopes1.Remove(id); else if (!_hopes1.TryAdd(id, _clock) && _clock - _hopes1[id] >= Hopes) { _givenUp.Remove(id); _hopes1.Remove(id); _canAgain.Add(id); _hoped[id] = _clock; }
        }
        int at = _lastCall == null ? -1 : _news.FindIndex(n => n.Text == _lastCall); string says = LastCallSays(); if (says == null) { if (at >= 0) _news.RemoveAt(at); _lastCall = null; return; }
        int ship = _givenUp.Keys.Where(i => !Unsaid(i)).OrderByDescending(i => _log.Ships[i].Length).ThenBy(i => i).First(); _lastCall = says; if (at >= 0) _news[at] = (ship, says, at < _news.Count ? _news[at].At : _clock, true); else { if (Reads < 0) _news.RemoveAll(n => n.Ship == ship && !Pinned(n.Text) && n.Text.Contains("hull left")); /* "Your Edict has three quarters of its hull left" stood right over it */ Put(ship, says, true); }
    }

    string LastCallSays()
    {
        int[] all = [.. _givenUp.Keys.Where(i => !Unsaid(i)).OrderByDescending(i => _log.Ships[i].Length).ThenBy(i => i)]; if (all.Length == 0) return null;
        return $"Your {Which(all[0])} will not last." + (all.Length == 1 ? "" : $" Nor will your {string.Join(" and your ", all[1..].Select(Which))}."); // no key and no way out: sent away 13 of 100 such ships lived, left alone 11, and the battle was won as often. "Press 2, then R" was a button that does nothing
    }
    /// <summary>And at the ship itself, for whoever watches the fight and not the corner (its critic); null: it is not about this ship.</summary>
    string ShipCall(int ship) => _givenUp.ContainsKey(ship) && !Unsaid(ship) ? $"{Which(ship)} will not last" : null; // its name, because in a fight two lie side by side
    /// <summary>The same in its row of the list; null: it is not about this ship.</summary>
    string RowCall(int ship) => ship == LostFlag /* the question is about it: "Shield down" in the quiet colour stood in its row, over a Decree's red "May not get out" (the critic of 29 December) */ || _givenUp.ContainsKey(ship) && (!Unsaid(ship) || _flagAsked && !AsksRest) ? "Will not last" : null;
}
