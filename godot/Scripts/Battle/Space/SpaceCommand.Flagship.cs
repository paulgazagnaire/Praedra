using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// His flagship is lost, and nobody has asked him about it (the Admiral, 27 December, 18:39: "always once", also when it cannot be saved any more). A stop has to have an answer that counts, and here there is one, not for the flagship but for all the others: "Your flagship is lost. Fight on, or bring the others home?" It comes when the forecast has given the flagship up and less than a third of its hull is left ("is lost" over an Edict with 73 of 100 is not believed, and that one lived for another 70 seconds), and at the latest when it is gone: so there is no battle any more in which it goes without a word. The others are chosen, so R brings them home; the two lines are buttons, in the order of the question. What they say was counted (69-the-big-night/records/dying-build-33.txt).
public partial class SpaceCommand
{
    int _star = -1, _lostFlag = -1; int[] _rest1 = []; const float Sure = 1.5f, LostApart = 5; // the ship that was his flagship when the battle began; for which the battle stands now, and who is left; seconds: so long the forecast has to give it up, and so long after another stop for a dying ship
    /// <summary>For the checks: the lost flagship the battle stands for, -1: none; and who could be brought home.</summary>
    public int LostFlag => _host.Paused ? _lostFlag : -1; public int[] TheRest => _rest1;
    /// <summary>It stands for a lost flagship, and the others have not been told anything yet. Whoever is chosen: it is asked once and never again, so a click beside a ship, Escape or a look at one of them must not take the question away.</summary>
    public bool AsksRest => (LostFlag >= 0 || AsksBurnt) && _rest1.Any(i => _view.Ship(i) != null) && _rest1.All(i => _sent.GetValueOrDefault(i, -99) < _dyingSince);

    /// <summary>In every picture of the running battle. True: it has stopped for it now.</summary>
    bool LosesFlag()
    {
        if (!_host.Paused) _lostFlag = -1; if (_star < 0) _star = Flag(Side)?.Id ?? -1; if (_flagAsked || _star < 0 || !_stopsDying || !(StopsForDying ?? ByHand <= 0) || _host.Paused) return false;
        bool gone = _log.Deaths.Any(d => d.Ship == _star && d.At <= _clock); if (!gone && !(_view.Ship(_star) is { } left && Third(left) && _givenUp.TryGetValue(_star, out float since) && _real - since >= Sure) || _clock - _dyingAt < LostApart || _left || _right || MenuUp || HalfOrder && _real - _halfAt < 3) return false;
        int[] rest = [.. Own().Where(s => s.Id != _star && CanGo(s.Id) && !Retreats(s.Id)).Select(s => s.Id)]; if (rest.Length == 0 || !_view.Ships.Any(s => s.Side != Side) && !_view.Marks.Any(m => !Yours(m.Id))) return false; // nobody is left to be brought home, or nobody to fight on with
        _flagAsked = true; _lostFlag = _star; _rest1 = rest; _dyingStops++; _dyingAt = _clock; _dyingSince = _stoppedAt = _real; _host.Paused = true; _stopFor = "Your flagship is lost. "; _dyingWhy.Add((_star, "lost", _clock)); _wasChosen ??= [.. _chosen]; _askedFor = rest; AskHome(); Choose(rest); _spoken.Add((Side, Rules.AdmiralMoment.Hull)); _wishes.RemoveAll(q => q.Side == Side && !q.Grave); if (_window is { Grave: false } w && w.Side == Side) _window = null; /* "I have not missed a delivery in years. Not today either." stood beside it (the critic) */ return true;
    }

    /// <summary>How many of them the forecast of this battle lets out when they go now, -1: not known yet (it takes a moment, so it is worked out beside the picture). Each is asked for alone: with all of them on their way it says the same (69-the-big-night/records/who-gets-home.txt).</summary>
    int _homeGets = -1; int[] _homeWho = []; System.Threading.Tasks.Task<int[]> _homeAsk; public int HomeGets => _homeGets;
    void AskHome()
    {
        _homeGets = -1; _homeWho = []; _homeAsk = null; var view = _view; int[] who = _rest1; int[] All() => [.. who.Where(i => !Rules.WayOut.TooLate(view, i))]; if (ByHand > 0) HomeKnown(All()); else _homeAsk = System.Threading.Tasks.Task.Run(All);
    }

    void HomeKnown(int[] who) => (_homeWho, _homeGets) = (who, who.Length);

    /// <summary>R means all the others: they are chosen, or nobody is. With one of them chosen it sends that one, as ever.</summary>
    bool RestMeant => AsksRest && (Nobody || _chosen.ToHashSet().SetEquals(_rest1.Where(i => _view.Ship(i) != null)));

    /// <summary>The question, under the clock.</summary>
    string AsksHome() => AsksBurnt ? HomeCounts() : AsksRest ? $"Fight on, or bring the {(_rest1.Length == 1 ? $"{_log.Ships[_rest1[0]].Class}" : "others")} home?" : "";
    /// <summary>What this battle's own forecast says of going home: "four of your five can still get out"; null: it is not there yet, and the line says what was counted in others.</summary>
    string CanStill()
    {
        int all = _rest1.Length, get = Math.Min(_homeGets, all); if (get < 0) return null; if (all == 1) return get == 1 ? "it can still get out" : "it may not get out"; if (get == 0) return all == 2 ? "perhaps one of them gets out" : "few of them get out"; // whom it gives up gets away in half of the cases
        return get == all ? $"{(all == 2 ? "both" : $"all {Said(all)}")} can still get out" : $"{Said(get)} of your {Said(all)} can still get out";
    }
    /// <summary>Which of them, in the list, while the question stands and only some of them can: he may send those and fight on with the others. Counted in the same table: of 46 named 38 got out, of the 21 others 7 (the critic of 29 December: "say which").</summary>
    string OutRow(int ship) => (LostFlag >= 0 || AsksBurnt) /* as long as it stands: one of them sent home is no answer for the others */ && _homeGets > 0 && _homeGets < _rest1.Length && _rest1.Contains(ship) && !Retreats(ship) ? _homeWho.Contains(ship) ? "Can still get out" : "May not get out" : null;
    /// <summary>What comes of either, as it was counted: two lines, and both are buttons. How many such battles are still won is no number: ten of 44, but four of them are won as well when everybody goes home (No Way Out), so "one in four" promised too much (the critic).</summary>
    string[] HomeOrOn()
    {
        if (_homeAsk is { IsCompleted: true } told) { _homeAsk = null; if (told.IsCompletedSuccessfully) HomeKnown(told.Result); } if (!AsksRest) return []; if (AsksBurnt) return HomeOrStay(); var q = _screen; bool one = _rest1.Length == 1; string home = $"Bring {(one ? "it" : "them")} home", on = "Fight on"; if (q.DyingFlagHomeLives <= 0) return [on + ".", home + "."];
        string of = one ? "" : " of them", live = OutOf100(q.DyingFlagFightsLives), get = OutOf100(q.DyingFlagHomeLives), won = OutOf100(q.DyingFlagFightsWon); string lives = _homeGets == 0 ? "" /* the forecast gives them all up: "one in three of them lives" is counted over all such stops, and beside "few of them get out" it read as if staying were the safer way (the critic of 27 December) */ : $"{live}{of} {(live.StartsWith("one ") ? "lives" : "live")}, and "; if (DutyIs == Rules.SpaceTaskKind.Hold && !OnGuard && _view.TaskHeld.Ship is >= 0 and int there) lives = Duty.OneCount && there == _lostFlag ? $"{Lower1(Anew)}, {Clocked(Duty.Ready * SpaceLog.Tenth)} at {Place2}" /* it is given up, not gone yet, and they are still read to it: "Your flagship is lost. Fight on: your Jubilee needs 1:58 more" named the one that is lost */ : $"your {_log.Ships[there].Class} needs {Clocked(HoldLeft)} more at {Place2}"; /* "such a battle is seldom won" stood there 24 seconds before the last name, with a ship of his at the wreck (The Roll Call, 2:49, the critic of version 34) */ else if (EndsBy() is { Length: > 0 } clock) lives = Lower1(clock) /* nor is it counted how often a battle is won with a clock running that ends it (order 246) */; else lives += q.DyingFlagFightsWon < 33 ? "such a battle is seldom won" : $"{won} of these battles {(won.StartsWith("one ") ? "is" : "are")} still won";
        return [$"{on}: {lives}.", $"{home}: {(CanStill() is { } can ? can : $"{get}{of} {(get.StartsWith("one ") ? "gets" : "get")} away")}."];
    }
}
