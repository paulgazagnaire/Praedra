using System;
using System.Linq;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// What he came for is destroyed, and now he has to get home (order 223). "It burns. Get out" was one amber line under the clock, and in the same second the news said that two of his ships went on to the next enemy: thirty seconds later one of them was dead and the raid nearly lost
// (69-the-big-night/records/two-battles-as-a-stranger.txt). By the rule nobody goes on by itself any more (m7-space-battle §9); here the battle stops once, says what still counts, and asks. The question and its two buttons are those of the lost flagship (SpaceCommand.Flagship.cs).
public partial class SpaceCommand
{
    bool _burntAsked, _itBurns; float _burntAt = -1; const float SeesIt = 1.5f; // seconds: so long he sees it burn before the battle stops
    /// <summary>The battle stands because what he came for burns.</summary>
    public bool AsksBurnt => _itBurns && _host.Paused; /// <summary>For the check: it has stopped for that.</summary>
    public bool BurntAsked => _burntAsked;

    /// <summary>In every picture of the running battle. True: it has stopped for it now.</summary>
    bool BurnsNow()
    {
        if (!_host.Paused) _itBurns = false; if (_burntAsked || Duty == null || DutyIs != Rules.SpaceTaskKind.Raid || OnGuard || !Burnt || Raiders < Duty.Home || !StopsAtContact || !_stopsSight || _host.Paused) return false;
        if (_burntAt < 0) _burntAt = _clock; if (_clock - _burntAt < SeesIt || _left || _right || MenuUp || HalfOrder && _real - _halfAt < 3 || _dyingStops > 0 && _clock - _dyingAt < NotJustNow || _clock - _sightStop < NotJustNow) return false; // a hand is in the middle of an order, or it has only just stopped for something else
        int[] rest = [.. Own().Where(s => CanGo(s.Id) && !Retreats(s.Id)).Select(s => s.Id)]; if (rest.Length == 0) return false; // they are on their way already
        _burntAsked = _itBurns = true; _rest1 = rest; _dyingSince = _stoppedAt = _real; _dyingAt = _clock; _host.Paused = true; _stopFor = $"{Listed(Duty.Ships)} {(One ? "burns" : "burn")}. "; _wasChosen ??= [.. _chosen]; _askedFor = rest; AskHome(); Choose(rest); return true;
    }

    /// <summary>What still counts, under the clock.</summary>
    string HomeCounts() => $"Get home: {Raiders}% of your fleet is left, {Duty.Home}% must get there.";

    /// <summary>Both answers. Whether they can still get out is this battle's own forecast; how much of the fleet that would be stands there when it is less than what is left now.</summary>
    string[] HomeOrStay()
    {
        int busy = _rest1.Count(IsBusy); bool one = _rest1.Length == 1; string stay = busy == 0 ? $"Stay: {(one ? "it holds" : "they hold")} here until you give an order." : busy == _rest1.Length ? $"Stay: {(one ? "it goes on as it is" : "they go on as they are")}." : "Stay: some go on as they are, the others hold here."; if (_homeGets < 0) return ["Everybody home.", stay];
        int home = HomeShare(); return [$"{(_rest1.Length == 1 ? "Home" : "Everybody home")}: {CanStill()}{(home < Raiders ? $", {home}% of your fleet" : "")}.", stay];
    }
    /// <summary>It goes somewhere or shoots at somebody, and not at what burns now: "they hold here" stood over six that attacked a Warrant.</summary>
    bool IsBusy(int ship) => OrderOf(ship) is { Kind: not Rules.SpaceOrderKind.Escort } o && (o.Kind != Rules.SpaceOrderKind.Attack || _view.Ship(o.Target) != null);
    /// <summary>So many percent of the fleet are home when those get out of whom the forecast says so.</summary>
    int HomeShare()
    {
        long all = 0, home = 0; for (int i = 0; i < _view.Scene.Ships.Length; i++) if (_view.Data[_view.Scene.Ships[i].Class] is var c && c.Side == Side) { all += c.Cost; if (!Lost(i) && (_view.Ship(i) == null || _homeWho.Contains(i) || Retreats(i))) home += c.Cost; } return (int)(home * 100 / Math.Max(1, all));
    }
}
