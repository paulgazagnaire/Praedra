using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// His flagship is lost, and nobody has asked him about it (the Admiral, 27 December, 18:39: "always once", also when it cannot be saved any more). A stop has to have an answer that counts, and here there is one, not for the flagship but for all the others: "Your flagship is lost. Fight on, or bring the others home?" It comes when the forecast has given the flagship up and less than a third of its hull is left ("is lost" over an Edict with 73 of 100 is not believed, and that one lived for another 70 seconds), and at the latest when it is gone: so there is no battle any more in which it goes without a word. The others are chosen, so R does what the first line says; the two lines are buttons. What they say was counted (69-the-big-night/records/dying-build-33.txt).
public partial class SpaceCommand
{
    int _star = -1, _lostFlag = -1; int[] _rest1 = []; const float Sure = 1.5f, LostApart = 5; // the ship that was his flagship when the battle began; for which the battle stands now, and who is left; seconds: so long the forecast has to give it up, and so long after another stop for a dying ship
    /// <summary>For the checks: the lost flagship the battle stands for, -1: none; and who could be brought home.</summary>
    public int LostFlag => _host.Paused ? _lostFlag : -1; public int[] TheRest => _rest1;
    /// <summary>It stands for a lost flagship, and the others have not been told anything yet.</summary>
    public bool AsksRest => LostFlag >= 0 && _rest1.Any(i => _view.Ship(i) != null) && _chosen.ToHashSet().SetEquals(_rest1.Where(i => _view.Ship(i) != null)) && _rest1.All(i => _sent.GetValueOrDefault(i, -99) < _dyingSince);

    /// <summary>In every picture of the running battle. True: it has stopped for it now.</summary>
    bool LosesFlag()
    {
        if (!_host.Paused) _lostFlag = -1; if (_star < 0) _star = Flag(Side)?.Id ?? -1; if (_flagAsked || _star < 0 || !_stopsDying || !(StopsForDying ?? ByHand <= 0) || _host.Paused) return false;
        bool gone = _log.Deaths.Any(d => d.Ship == _star && d.At <= _clock); if (!gone && !(_view.Ship(_star) is { } left && Third(left) && _givenUp.TryGetValue(_star, out float since) && _real - since >= Sure) || _clock - _dyingAt < LostApart || _left || _right || MenuUp || HalfOrder && _real - _halfAt < 3) return false;
        int[] rest = [.. Own().Where(s => s.Id != _star && CanGo(s.Id) && !Retreats(s.Id)).Select(s => s.Id)]; if (rest.Length == 0 || !_view.Ships.Any(s => s.Side != Side) && !_view.Marks.Any(m => !Yours(m.Id))) return false; // nobody is left to be brought home, or nobody to fight on with
        _flagAsked = true; _lostFlag = _star; _rest1 = rest; _dyingStops++; _dyingAt = _clock; _dyingSince = _stoppedAt = _real; _host.Paused = true; _stopFor = "Your flagship is lost. "; _dyingWhy.Add((_star, "lost", _clock)); _wasChosen ??= [.. _chosen]; _askedFor = rest; Choose(rest); return true;
    }

    /// <summary>The question, under the clock.</summary>
    string AsksHome() => AsksRest ? $"Fight on, or bring the {(_rest1.Length == 1 ? $"{_log.Ships[_rest1[0]].Class}" : "others")} home?" : "";
    /// <summary>What comes of either, as it was counted: two lines, and both are buttons.</summary>
    string[] HomeOrOn()
    {
        if (!AsksRest) return []; var q = _screen; bool one = _rest1.Length == 1; string home = $"Bring {(one ? "it" : "them")} home", on = "Fight on"; if (q.DyingFlagHomeLives <= 0) return [home + ".", on + "."];
        return one ? [$"{home}: {OutOf100(q.DyingFlagHomeLives)} {(OutOf100(q.DyingFlagHomeLives).StartsWith("one ") ? "gets" : "get")} away.", $"{on}: {OutOf100(q.DyingFlagFightsWon)} of these battles {(OutOf100(q.DyingFlagFightsWon).StartsWith("one ") ? "is" : "are")} still won."] : [$"{home}: {OutOf100(q.DyingFlagHomeLives)} of them {(OutOf100(q.DyingFlagHomeLives).StartsWith("one ") ? "gets" : "get")} away.", $"{on}: {OutOf100(q.DyingFlagFightsLives)} of them {(OutOf100(q.DyingFlagFightsLives).StartsWith("one ") ? "lives" : "live")}, and {OutOf100(q.DyingFlagFightsWon)} of these battles {(OutOf100(q.DyingFlagFightsWon).StartsWith("one ") ? "is" : "are")} still won."];
    }
}
