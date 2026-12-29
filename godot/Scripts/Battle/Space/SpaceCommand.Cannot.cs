using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// An order that can no longer succeed calls out (the Admiral, 28 December, 22:22). In Rose Weather a Rake went on after a Decree II for a minute and a half that would have jumped long before; its row said so in the quiet colour, and nobody looked at it. One line of news for each such pair, a click on it goes to the ship, and its row stands open as that of a ship in trouble does. No stop: nothing is lost in that second.
public partial class SpaceCommand
{
    readonly Dictionary<(int Ship, int Foe), float> _cannot = new(); readonly List<(int Ship, int Foe, float At)> _called1 = new(); float _cannotAt = -9; const float CannotFor = 4, CannotEvery = 0.5f; // since when it cannot; who has called; seconds: so long without a break, and so often it is asked
    /// <summary>For the check: every call so far.</summary>
    public IReadOnlyList<(int Ship, int Foe, float At)> CannotCatch => _called1;
    /// <summary>In every picture of the running battle. "Not in reach before it has jumped" comes from the straight way (<see cref="InReach(Rules.ShipView, Rules.ShipView)"/>): nobody is there sooner, so it is no guess as long as the other one keeps running.</summary>
    void CallsOut()
    {
        if (!_ready || Watching || Over || _host.Paused || _clock - _cannotAt is >= 0 and < CannotEvery) return; _cannotAt = _clock; var now = Own().Where(s => !Retreats(s.Id)).Select(s => (Ship: s, Order: OrderOf(s.Id))).Where(p => p.Order is { Kind: Rules.SpaceOrderKind.Attack } && _view.Ship(p.Order.Target) is { } runs && InReach(p.Ship, runs) is float.NaN).Select(p => (p.Ship.Id, p.Order.Target)).ToHashSet();
        foreach (var gone in _cannot.Keys.Where(k => !now.Contains(k)).ToArray()) _cannot.Remove(gone); foreach (var pair in now.Order()) { _cannot.TryAdd(pair, _clock); if (_view.MayLetGo /* all of them run: that is said under the clock */ || _clock - _cannot[pair] < CannotFor || _called1.Any(c => (c.Ship, c.Foe) == pair)) continue; _called1.Add((pair.Id, pair.Target, _clock)); Put(pair.Id, $"Your {Which(pair.Id)} cannot catch the {_log.Ships[pair.Target].Class} any more.", false); }
    }
}
